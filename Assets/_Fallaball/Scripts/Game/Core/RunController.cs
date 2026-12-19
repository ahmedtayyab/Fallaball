using System;
using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    public enum RunState { Menu, Playing, Paused, Dying, Ended }

    /// <summary>
    /// Owns one run from start to game over: fixed-step simulation, collisions, power-ups, pickups, floating origin, scoring.
    /// Views (HUD, menus) subscribe to its events and never mutate the simulation.
    /// </summary>
    public sealed class RunController : MonoBehaviour
    {
        public GameConfig Config { get; private set; }
        public RunState State { get; private set; } = RunState.Menu;
        public bool AttractMode { get; private set; }

        public double Depth { get; private set; }
        public float RunTime { get; private set; }
        public int Coins { get; private set; }
        public int PowerUpsCollected { get; private set; }
        public float FallSpeed { get; private set; }
        public PowerUpState PowerUps { get; private set; }
        public RunResult LastResult { get; private set; }
        public WorldGenerator World => _world;
        public BallController Ball => _ball;
        public bool Autopilot;
        /// <summary>Debug/testing only: hits are ignored.</summary>
        public bool Invincible;

        public event Action RunStarted;
        public event Action<RunResult> RunEnded;
        public event Action<int> CoinsChanged;
        /// <summary>Raised with the world position of each collected coin (UI uses it for floating score text).</summary>
        public event Action<Vector2> CoinPicked;
        public event Action<PowerUpKind> PowerUpCollected;
        public event Action<PowerUpKind> PowerUpEnded;
        public event Action<HitOutcome> HitResolved;

        private WorldGenerator _world;
        private BallController _ball;
        private CameraRig _camera;
        private TouchSteering _steering;
        private FxService _fx;
        private BallDefinition _skin;
        private AudioService _audio;
        private DifficultyModel _difficulty;
        private ProgressionService _progression;
        private SaveData _save;
        private MaterialLibrary _mats;
        private AtmosphereDirector _atmosphere;
        public float OverdriveVisual => _overdriveVisual;
        private float _accumulator, _dyingTimer, _overdriveVisual;
        private int _seed;
        private Color _ballColor = Color.white;

        public ProgressionService Progression => _progression;
        public DifficultyModel Difficulty => _difficulty;
        public float Overdrive01 => _overdriveVisual;

        public void Initialize(GameConfig cfg, SaveData save, WorldGenerator world, BallController ball, CameraRig camera, TouchSteering steering,
                               FxService fx, AudioService audio, MaterialLibrary mats, AtmosphereDirector atmosphere)
        {
            Config = cfg; _save = save; _world = world; _ball = ball; _camera = camera; _steering = steering; _fx = fx; _audio = audio; _mats = mats; _atmosphere = atmosphere;
            _difficulty = new DifficultyModel(cfg.tuning);
            _progression = new ProgressionService(cfg.tuning.economy);
            _world.ObstacleDestroyed += OnObstacleDestroyed;
        }

        public void SetBallSkin(BallDefinition def)
        {
            _ball.SetSkin(def);
            _ballColor = def.trailColor; _skin = def;
        }

        /// <summary>Starts a new run. Attract mode is the autopiloted background shown behind the menu.</summary>
        public void StartRun(int seed, bool attract = false)
        {
            _seed = seed; AttractMode = attract;
            PowerUps = new PowerUpState(Config.tuning.powerUps);
            PowerUps.Expired += OnPowerUpExpired;
            Depth = 0; RunTime = 0; Coins = 0; PowerUpsCollected = 0; _accumulator = 0f; _overdriveVisual = 0f;
            _world.SpawnCollectibles = !attract;
            _world.Begin(seed);
            _atmosphere.Begin(seed); _atmosphere.Depth = 0;
            _ball.ResetTo(new Vector2(0f, 0f));
            _steering.Begin(0f); _steering.SetTarget(0f);
            _camera.Snap(0f);
            _fx.Clear();
            _world.Tick(0f, 0f);
            FallSpeed = _difficulty.FallSpeed(0);
            State = RunState.Playing;
            _audio.SetIntensity(0f);
            if (!attract) RunStarted?.Invoke();
        }

        public void ReturnToMenu(int seed) { StartRun(seed, true); State = RunState.Menu; }

        public void Pause() { if (State == RunState.Playing && !AttractMode) State = RunState.Paused; }
        public void Resume() { if (State == RunState.Paused) State = RunState.Playing; }

        private void Update()
        {
            if (State == RunState.Menu || State == RunState.Playing || State == RunState.Dying)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f); // clamp hitches so a stall can never teleport the ball through hazards
                if (State == RunState.Dying) TickDying(dt);
                else Simulate(dt);
                _atmosphere.Depth = Depth; _atmosphere.Update(dt, _camera.Y);
                _fx.SpeedLineStrength = _overdriveVisual;
                if (_skin != null && State == RunState.Playing && !AttractMode) _fx.SkinEffect(_skin, _ball.Position, dt, RunTime, FallSpeed, PowerUps != null && PowerUps.IsOverdrive ? 1.8f : 1f);
                _fx.Update(dt);
            }
            else if (State == RunState.Paused || State == RunState.Ended)
            {
                _fx.Update(0f);
            }
        }

        private void Simulate(float dt)
        {
            var m = Config.tuning.movement;
            _accumulator += dt;
            int guard = 0;
            while (_accumulator >= m.fixedStep && guard++ < 24)
            {
                _accumulator -= m.fixedStep;
                Step(m.fixedStep);
                if (State != RunState.Playing && State != RunState.Menu) break;
            }
            _camera.SetOverdrive(PowerUps.IsOverdrive ? PowerUps.SpeedMultiplier() > 1.2f ? 1f : 0.5f : 0f);
            _camera.Follow(_ball.Position.y, dt);
            _overdriveVisual = Mathf.MoveTowards(_overdriveVisual, PowerUps.IsOverdrive ? Mathf.InverseLerp(1f, Config.tuning.powerUps.overdriveSpeedMultiplier, PowerUps.SpeedMultiplier()) : 0f, dt * 3f);
            _ball.SetOverdrive(PowerUps.IsOverdrive, 0.5f + _overdriveVisual);
            if (AttractMode) _audio.SetIntensity(0f); else _audio.SetRun((float)Depth, _overdriveVisual);
        }

        private void Step(float dt)
        {
            RunTime += dt;
            PowerUps.Tick(dt);
            if (Autopilot || AttractMode) _steering.SetTarget(AutopilotTarget());
            else _steering.Update(dt);

            FallSpeed = _difficulty.FallSpeed(Depth) * PowerUps.SpeedMultiplier();
            Vector2 prev = _ball.Step(dt, _steering.TargetX, FallSpeed);
            Depth += FallSpeed * dt / Config.tuning.world.unitsPerMeter;

            _world.Tick(_ball.Position.y, RunTime);

            if (!AttractMode)
            {
                CollectThings();
                if (_world.TestHazards(prev, _ball.Position, _ball.HitRadius, RunTime, out var hit)) HandleHit(hit);
            }
            else
            {
                _world.CollectCoins(_ball.Position, _ball.VisualRadius + 0.35f, null);
                if (_world.TestHazards(prev, _ball.Position, _ball.HitRadius, RunTime, out var h2)) _world.DestroyObstacle(h2, RunTime); // attract-mode ball just smashes through
            }

            if (_world.TryShiftOrigin(_ball.Position.y, out float delta))
            {
                _ball.ShiftWorld(delta); _camera.ShiftWorld(delta); _fx.ShiftWorld(delta);
            }
        }

        private void CollectThings()
        {
            _world.CollectCoins(_ball.Position, _ball.VisualRadius + 0.35f, pos =>
            {
                Coins++; _fx.CoinSparkle(pos); CoinPicked?.Invoke(pos);
                _audio.Play(Sfx.Coin, 1f + Mathf.Min(0.12f, Coins * 0.004f), 0.45f);
                if (_skin != null && !AttractMode && Coins % 2 == 0) _audio.PlaySkin(_skin.sound, false, 0.4f, 1f + Mathf.Min(0.12f, Coins * 0.003f));
                Haptics.Light();
                CoinsChanged?.Invoke(Coins);
            });
            if (_world.CollectPickup(_ball.Position, _ball.VisualRadius, out var kind, out var where))
            {
                if (PowerUps.Collect(kind))
                {
                    PowerUpsCollected++;
                    _fx.Pickup(where, kind == PowerUpKind.Overdrive ? new Color(1f, .6f, .2f) : kind == PowerUpKind.Shield ? new Color(.2f, .85f, .75f) : new Color(.95f, .4f, .65f));
                    if (kind == PowerUpKind.Overdrive && _skin != null) _audio.PlaySkin(_skin.sound, true, 0.55f);
                    _audio.Play(kind == PowerUpKind.Overdrive ? Sfx.Overdrive : kind == PowerUpKind.Shield ? Sfx.Shield : Sfx.Heart);
                    _audio.Say(kind == PowerUpKind.Overdrive ? Voice.Overdrive : kind == PowerUpKind.Shield ? Voice.Shield : Voice.SecondChance);
                    if (kind == PowerUpKind.Shield) _ball.SetShield(true);
                    _ball.Pulse(0.3f);
                    Haptics.Medium();
                    PowerUpCollected?.Invoke(kind);
                }
            }
        }

        private void HandleHit(ObstacleView hit)
        {
            if (Invincible) return;
            if (PowerUps.IsOverdrive)
            {
                _world.DestroyObstacle(hit, RunTime);
                _camera.Shake(0.18f, 0.18f);
                Haptics.Light();
                return;
            }
            var outcome = PowerUps.ResolveHit();
            switch (outcome)
            {
                case HitOutcome.Ignored: break;
                case HitOutcome.ShieldConsumed:
                    _world.DestroyObstacle(hit, RunTime);
                    _ball.SetShield(false);
                    _fx.ShieldBurst(_ball.Position);
                    _audio.Play(Sfx.ShieldBreak);
                    _camera.Shake(0.3f, 0.25f); Haptics.Medium();
                    break;
                case HitOutcome.SecondChanceUsed:
                    _world.ClearHazardsNear(_ball.Position, 9f, RunTime);
                    _fx.Shockwave(_ball.Position);
                    _audio.Play(Sfx.Revive); _audio.Say(Voice.Revive);
                    _ball.Pulse(0.5f);
                    _camera.Shake(0.4f, 0.4f); Haptics.Heavy();
                    break;
                case HitOutcome.Fatal:
                    Die();
                    break;
            }
            HitResolved?.Invoke(outcome);
        }

        private void Die()
        {
            State = RunState.Dying; _dyingTimer = 0f;
            _ball.SetVisible(false); _ball.SetShield(false); _ball.SetOverdrive(false);
            _fx.Death(_ball.Position, _ballColor);
            _audio.Play(Sfx.Death);
            _audio.SetIntensity(0f);
            _camera.Shake(0.6f, 0.45f);
            Haptics.Heavy();
        }

        private void TickDying(float dt)
        {
            _dyingTimer += dt;
            _camera.Follow(_ball.Position.y, dt);
            if (_dyingTimer >= 0.85f) FinishRun();
        }

        private void FinishRun()
        {
            var r = _progression.CalculateRun(Depth, Coins, PowerUpsCollected, _save.bestDepth);
            LastResult = r;
            State = RunState.Ended;
            RunEnded?.Invoke(r);
        }

        private void OnPowerUpExpired(PowerUpKind kind)
        {
            if (kind == PowerUpKind.Shield) _ball.SetShield(false);
            if (kind == PowerUpKind.Overdrive) _ball.SetOverdrive(false);
            PowerUpEnded?.Invoke(kind);
        }

        private void OnObstacleDestroyed(Vector2 pos, ObstacleSpec spec)
        {
            bool crate = spec.Kind == ObstacleKind.Breakable;
            _fx.Debris(pos, crate ? MaterialLibrary.Hex("#F2C27A") : MaterialLibrary.Hex("#FF8070"), crate ? 16 : 10);
            _audio.Play(Sfx.Smash, UnityEngine.Random.Range(0.9f, 1.1f), AttractMode ? 0f : 0.8f);
            if (crate) _camera.Shake(0.12f, 0.12f);
        }

        /// <summary>Simple bot: aim for the centre of the next guaranteed lane below the ball. Used for the menu background, demos and tests.</summary>
        private float AutopilotTarget()
        {
            float best = float.MaxValue, target = 0f;
            foreach (var chunk in _world.Chunks)
                foreach (var row in chunk.Spec.Rows)
                {
                    float y = chunk.TopY - row.Y;
                    float dy = _ball.Position.y - y;
                    if (dy > -0.5f && dy < best) { best = dy; target = row.Center; }
                }
            return target;
        }

        /// <summary>Power-up descriptions for UI.</summary>
        public static string Describe(PowerUpKind kind)
        {
            switch (kind)
            {
                case PowerUpKind.Overdrive: return "OVERDRIVE";
                case PowerUpKind.Shield: return "SHIELD";
                case PowerUpKind.SecondChance: return "SECOND CHANCE";
            }
            return "";
        }
    }
}
