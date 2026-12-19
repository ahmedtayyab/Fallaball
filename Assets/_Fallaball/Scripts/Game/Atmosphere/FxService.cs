using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>All gameplay feedback visuals: coin sparkles, debris, shockwave rings, Overdrive speed lines, rain. Honors Reduce Effects.</summary>
    public sealed class FxService
    {
        private readonly QuadBatch _soft, _add, _streak, _rain, _ring, _star;
        
        private readonly SettingsData _settings;
        private readonly CameraRig _camera;
        private float _speedLineAcc, _rainAcc;
        public float SpeedLineStrength;   // 0..1 set by RunController
        public float RainStrength;        // 0..1 set by AtmosphereDirector

        public FxService(MaterialLibrary mats, Transform parent, CameraRig camera, SettingsData settings)
        {
            _settings = settings; _camera = camera;
            _soft = new QuadBatch("Fx_Soft", mats.SoftCircleAlpha, 220, parent);
            _add = new QuadBatch("Fx_Add", mats.SoftCircleAdd, 160, parent);
            _ring = new QuadBatch("Fx_Ring", mats.RingAdd, 12, parent);
            _streak = new QuadBatch("Fx_SpeedLines", mats.StreakAdd, 40, parent);
            _rain = new QuadBatch("Fx_Rain", mats.StreakAlpha, 140, parent);
            _star = new QuadBatch("Fx_Stars", mats.SparkleAdd, 160, parent);
        }

        private float Scale => _settings.reduceEffects ? 0.35f : 1f;

        public void Update(float dt)
        {
            if (dt <= 0f) return;
            // Overdrive speed lines
            if (SpeedLineStrength > 0.02f && !_settings.reduceEffects)
            {
                _speedLineAcc += dt * 36f * SpeedLineStrength;
                while (_speedLineAcc >= 1f)
                {
                    _speedLineAcc -= 1f;
                    float x = Random.Range(-_camera.VisibleWidth * 0.5f, _camera.VisibleWidth * 0.5f);
                    float y = _camera.Y + Random.Range(-_camera.VisibleHeight * 0.5f, _camera.VisibleHeight * 0.5f);
                    float len = Random.Range(2.5f, 6f) * SpeedLineStrength;
                    _streak.Emit(new Vector2(x, y), Vector2.zero, Random.Range(0.06f, 0.14f), len, new Color(1f, 1f, 1f, 0.5f), Random.Range(0.12f, 0.25f), 0f, 0f, 3f);
                }
            }
            // Rain
            if (RainStrength > 0.02f)
            {
                _rainAcc += dt * 70f * RainStrength * (_settings.reduceEffects ? 0.4f : 1f);
                while (_rainAcc >= 1f)
                {
                    _rainAcc -= 1f;
                    float x = Random.Range(-_camera.VisibleWidth * 0.55f, _camera.VisibleWidth * 0.55f);
                    float y = _camera.Y + Random.Range(-_camera.VisibleHeight * 0.1f, _camera.VisibleHeight * 0.6f);
                    _rain.Emit(new Vector2(x, y), new Vector2(0f, 3f), 0.05f, Random.Range(0.8f, 1.5f), new Color(0.75f, 0.85f, 1f, 0.35f), Random.Range(0.25f, 0.5f), 0f, 0f, 4f);
                }
            }
            _soft.Update(dt); _add.Update(dt); _ring.Update(dt); _streak.Update(dt); _rain.Update(dt); _star.Update(dt);
        }

        public void ShiftWorld(float dy) { _soft.Shift(dy); _add.Shift(dy); _ring.Shift(dy); _streak.Shift(dy); _rain.Shift(dy); _star.Shift(dy); }
        public void Clear() { _soft.Clear(); _add.Clear(); _ring.Clear(); _streak.Clear(); _rain.Clear(); _star.Clear(); }

        private readonly float[] _layerAcc = new float[2];
        private readonly float[] _burst = new float[2];
        private float _orbitAngle;

        /// <summary>Per-skin particle effects that follow the ball (up to two layers). Particles get random depth around the ball (z), so with the perspective camera they pass in front of and behind it: a 2.5D look at zero extra cost. boost > 1 is the Overdrive variant.</summary>
        public void SkinEffect(BallDefinition def, Vector2 pos, float dt, float time, float fallSpeed, float boost)
        {
            if (dt <= 0f) return;
            _orbitAngle += dt * 5f;
            Layer(0, def.effect, def, pos, dt, time, fallSpeed, boost);
            Layer(1, def.effect2, def, pos, dt, time, fallSpeed, boost);
        }

        private static float Rate(BallEffect e)
        {
            switch (e)
            {
                case BallEffect.Stars: return 14f; case BallEffect.Glitter: return 22f; case BallEffect.Bubbles: return 8f; case BallEffect.Flame: return 45f;
                case BallEffect.Embers: return 22f; case BallEffect.Lightning: return 16f; case BallEffect.Rainbow: return 60f; case BallEffect.Snow: return 16f;
                case BallEffect.Petals: return 9f; case BallEffect.Vapor: return 14f; case BallEffect.Sparks: return 24f; case BallEffect.Bars: return 14f;
                case BallEffect.Rain: return 34f; case BallEffect.Ghost: return 11f; case BallEffect.Feathers: return 14f; case BallEffect.Plasma: return 24f;
                case BallEffect.Orbit: return 42f; case BallEffect.Droplets: return 14f; case BallEffect.Debris: return 12f; case BallEffect.Thrust: return 60f;
                case BallEffect.Shards: return 16f; case BallEffect.Gold: return 22f; case BallEffect.Swirl: return 30f;
                default: return 30f; // Explosive
            }
        }

        private static float ZDepth() => Random.value < 0.5f ? Random.Range(-1.4f, -0.25f) : Random.Range(0.35f, 1.1f);   // in front of / behind the ball

        private void Layer(int idx, BallEffect e, BallDefinition def, Vector2 pos, float dt, float time, float fall, float boost)
        {
            if (e == BallEffect.None) return;
            Color c1 = def.trailColor, c2 = def.accentColor.maxColorComponent < 0.15f ? def.trailColor : def.accentColor;
            _layerAcc[idx] += dt * Rate(e) * Scale * boost;
            int guard = 0;
            while (_layerAcc[idx] >= 1f && guard++ < 8)
            {
                _layerAcc[idx] -= 1f;
                Vector2 off = Random.insideUnitCircle * 0.45f; Vector2 p = pos + off;
                Vector2 up = new Vector2(Random.Range(-0.8f, 0.8f), fall * 0.35f);
                Color pick = Random.value < 0.5f ? c1 : c2; float z = ZDepth();
                switch (e)
                {
                    case BallEffect.Stars: _star.Emit(p, up * 0.6f, Random.Range(0.6f, 1.1f), Random.Range(0.6f, 1.1f), pick, Random.Range(0.5f, 0.9f), 0f, 1f, z, Random.Range(-90f, 90f)); break;
                    case BallEffect.Glitter: _star.Emit(pos + Random.insideUnitCircle * 0.75f, Vector2.zero, Random.Range(0.5f, 0.9f), Random.Range(0.5f, 0.9f), Color.Lerp(Color.white, pick, 0.5f), Random.Range(0.25f, 0.5f), 0f, 1f, z, Random.Range(-60f, 60f)); break;
                    case BallEffect.Bubbles: _ring.Emit(p, new Vector2(Random.Range(-0.6f, 0.6f), fall * 0.25f), 0.35f, 0.35f, new Color(pick.r, pick.g, pick.b, 0.8f), Random.Range(0.7f, 1.1f), 0f, 0.3f, z); break;
                    case BallEffect.Flame: _add.Emit(pos + off * 0.5f, new Vector2(Random.Range(-0.5f, 0.5f), fall * 0.5f), 0.9f, 0.9f, Color.Lerp(new Color(1f, 0.85f, 0.35f, 0.9f), new Color(1f, 0.3f, 0.1f, 0.9f), Random.value), 0.45f, 0f, 1f, z * 0.5f); break;
                    case BallEffect.Embers: _add.Emit(p, new Vector2(Random.Range(-1f, 1f), fall * 0.3f), 0.26f, 0.26f, new Color(1f, 0.6f + Random.value * 0.3f, 0.2f, 1f), Random.Range(0.5f, 0.9f), 0f, 1f, z); break;
                    case BallEffect.Lightning:
                        _streak.Emit(pos + off, Vector2.zero, 0.06f, Random.Range(0.6f, 1.3f), Color.Lerp(Color.white, c1, 0.4f), Random.Range(0.06f, 0.14f), 0f, 1f, -1f, 0f);
                        _star.Emit(p, Vector2.zero, 0.5f, 0.5f, Color.white, 0.12f, 0f, 1f, -1f); break;
                    case BallEffect.Rainbow:
                    {
                        Color h = Color.HSVToRGB(Mathf.Repeat(time * 0.9f, 1f), 0.65f, 1f); h.a = 0.85f;
                        _add.Emit(pos + new Vector2(Mathf.Sin(time * 14f) * 0.18f, -0.1f), new Vector2(0f, fall * 0.9f), 0.75f, 0.75f, h, 0.5f, 0f, 1f, 0.3f); break;
                    }
                    case BallEffect.Snow: _soft.Emit(p, new Vector2(Random.Range(-0.8f, 0.8f), fall * 0.2f), 0.3f, 0.3f, new Color(1f, 1f, 1f, 0.9f), Random.Range(0.6f, 1.1f), 0f, 0.5f, z); break;
                    case BallEffect.Petals:   // tumbling blossom petals
                        _soft.Emit(p, new Vector2(Random.Range(-1.4f, 1.4f), fall * 0.18f), 0.24f, 0.13f, Color.Lerp(c1, Color.white, Random.value * 0.5f), Random.Range(0.9f, 1.4f), -0.3f, 0.4f, z, Random.Range(-240f, 240f)); break;
                    case BallEffect.Vapor:    // large soft mist
                        _soft.Emit(pos + off, new Vector2(Random.Range(-0.4f, 0.4f), fall * 0.45f), Random.Range(0.8f, 1.3f), Random.Range(0.8f, 1.3f), new Color(c1.r, c1.g, c1.b, 0.22f), Random.Range(0.7f, 1.1f), 0f, -0.4f, z); break;
                    case BallEffect.Sparks:
                    {
                        float a = Random.value * 6.2832f, sp = Random.Range(3f, 7f);
                        _star.Emit(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp + new Vector2(0, fall * 0.3f), 0.28f, 0.28f, pick, Random.Range(0.25f, 0.5f), 0f, 1f, z, Random.Range(-200f, 200f)); break;
                    }
                    case BallEffect.Bars:     // glitch / data fragments: short horizontal bars that snap on and off
                        if (Random.value < 0.7f) _streak.Emit(pos + new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(-0.5f, 0.6f)), new Vector2(Random.Range(-1f, 1f), fall * 0.2f), Random.Range(0.35f, 0.8f), 0.07f, pick, Random.Range(0.12f, 0.3f), 0f, 0f, z);
                        else _add.Emit(pos + new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(-0.5f, 0.6f)), Vector2.zero, 0.14f, 0.14f, pick, Random.Range(0.1f, 0.2f), 0f, 0f, z);
                        break;
                    case BallEffect.Rain:
                        _rain.Emit(pos + new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(0.3f, 1.2f)), new Vector2(0f, fall * 0.4f + 1.5f), 0.05f, Random.Range(0.4f, 0.8f), new Color(0.65f, 0.8f, 1f, 0.65f), Random.Range(0.3f, 0.5f), 0f, 0f, z); break;
                    case BallEffect.Ghost:    // fading afterimage of the ball
                        _soft.Emit(pos, new Vector2(0f, fall * 0.1f), 0.95f, 0.95f, new Color(c1.r, c1.g, c1.b, 0.35f), 0.45f, 0f, -0.3f, 0.3f); break;
                    case BallEffect.Feathers:
                        _add.Emit(p, new Vector2(Random.Range(-1f, 1f), fall * 0.45f), 0.13f, 0.4f, pick, Random.Range(0.6f, 1f), 0f, 0.6f, z, Random.Range(-200f, 200f)); break;
                    case BallEffect.Plasma:
                        _add.Emit(pos + off * 0.6f, new Vector2(Random.Range(-0.8f, 0.8f), fall * 0.5f), Random.Range(0.4f, 0.8f), Random.Range(0.4f, 0.8f), new Color(c1.r, c1.g, c1.b, 0.55f), Random.Range(0.4f, 0.7f), 0f, 1f, z); break;
                    case BallEffect.Orbit:    // dust orbiting in a tilted ring: real 3D depth, passes behind and in front of the ball
                    {
                        float a = _orbitAngle + Random.value * 0.15f, R = 0.78f;
                        _star.Emit(pos + new Vector2(Mathf.Cos(a) * R, Mathf.Sin(a) * R * 0.28f), Vector2.zero, 0.2f, 0.2f, pick, 0.4f, 0f, 1f, -Mathf.Sin(a) * R * 0.9f, 0f); break;
                    }
                    case BallEffect.Droplets:
                        _soft.Emit(p, new Vector2(Random.Range(-1.4f, 1.4f), fall * 0.2f + Random.Range(1f, 3f)), 0.14f, 0.2f, new Color(c1.r, c1.g, c1.b, 0.9f), Random.Range(0.5f, 0.9f), 6f, 0.2f, z); break;
                    case BallEffect.Debris:
                        _soft.Emit(p, new Vector2(Random.Range(-2f, 2f), fall * 0.2f + Random.Range(0f, 2f)), 0.13f, 0.13f, Color.Lerp(new Color(0.25f, 0.2f, 0.22f, 1f), c2, Random.value * 0.4f), Random.Range(0.5f, 0.9f), 4f, 0.3f, z, Random.Range(-300f, 300f)); break;
                    case BallEffect.Thrust:   // twin thrusters: hot elongated plumes
                    {
                        float sx = Random.value < 0.5f ? -0.2f : 0.2f;
                        _add.Emit(pos + new Vector2(sx + Random.Range(-0.04f, 0.04f), 0.18f), new Vector2(Random.Range(-0.3f, 0.3f), fall * 0.9f + 2f), 0.2f, 0.55f, Color.Lerp(new Color(1f, 0.95f, 0.7f, 0.95f), pick, Random.value), 0.35f, 0f, 1f, -0.4f); break;
                    }
                    case BallEffect.Shards:   // crisp crystal glints
                        _star.Emit(pos + Random.insideUnitCircle * 0.8f, new Vector2(0f, fall * 0.15f), Random.Range(0.3f, 0.6f), Random.Range(0.3f, 0.6f), Color.Lerp(Color.white, Color.HSVToRGB(Random.value, 0.45f, 1f), 0.55f), Random.Range(0.2f, 0.45f), 0f, 1f, z, Random.Range(-300f, 300f)); break;
                    case BallEffect.Gold:
                        _star.Emit(pos + Random.insideUnitCircle * 0.7f, new Vector2(Random.Range(-0.5f, 0.5f), fall * 0.2f), Random.Range(0.18f, 0.35f), Random.Range(0.18f, 0.35f), Color.Lerp(new Color(1f, 0.85f, 0.3f), Color.white, Random.value * 0.4f), Random.Range(0.4f, 0.8f), 0f, 1f, z, Random.Range(-90f, 90f)); break;
                    case BallEffect.Swirl:    // debris pulled into the core along a spiral
                    {
                        float a = Random.value * 6.2832f; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var perp = new Vector2(-dir.y, dir.x);
                        _add.Emit(pos + dir * 1.35f, -dir * 2.8f + perp * 2.2f, 0.16f, 0.16f, pick, 0.5f, 0f, 0.4f, z); break;
                    }
                    default: // Explosive
                        _star.Emit(p, up + Random.insideUnitCircle * 2f, Random.Range(0.3f, 0.6f), Random.Range(0.3f, 0.6f), pick, Random.Range(0.35f, 0.7f), 0f, 1f, z, Random.Range(-200f, 200f)); break;
                }
            }
            if (e == BallEffect.Explosive || e == BallEffect.Lightning)
            {
                _burst[idx] += dt;
                if (_burst[idx] >= (e == BallEffect.Lightning ? 3.2f : 1.6f))
                {
                    _burst[idx] = 0f;
                    int n = Mathf.CeilToInt(16 * Scale);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i / (float)n * Mathf.PI * 2f; float sp = Random.Range(4f, 8f);
                        _star.Emit(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, Random.Range(0.8f, 1.4f), Random.Range(0.8f, 1.4f), i % 2 == 0 ? c1 : c2, Random.Range(0.45f, 0.75f), 0f, 1f, -1f, Random.Range(-300f, 300f));
                    }
                    _ring.Emit(pos, Vector2.zero, 0.6f, 0.6f, new Color(c1.r, c1.g, c1.b, 0.9f), 0.4f, 0f, -6f, -1f);
                }
            }
            else _burst[idx] = 0f;
        }

        public void CoinSparkle(Vector2 pos)
        {
            int n = Mathf.CeilToInt(7 * Scale);
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f; float sp = Random.Range(2f, 5f);
                _add.Emit(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, 0.35f, 0.35f, new Color(1f, 0.85f, 0.3f, 1f), 0.45f, 0f, 1f, -1f);
            }
            _add.Emit(pos, Vector2.zero, 1.1f, 1.1f, new Color(1f, 0.9f, 0.5f, 0.8f), 0.2f, 0f, 1f, -1f);
        }

        public void Debris(Vector2 pos, Color color, int count = 14, float power = 1f)
        {
            int n = Mathf.CeilToInt(count * Scale);
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f; float sp = Random.Range(2f, 8f) * power;
                var vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp;
                float size = Random.Range(0.2f, 0.5f);
                _soft.Emit(pos + Random.insideUnitCircle * 0.6f, vel, size, size, Color.Lerp(color, Color.white, Random.value * 0.4f), Random.Range(0.5f, 0.9f), 14f, 0.8f, -1.2f, Random.Range(-6f, 6f));
            }
        }

        public void Ring(Vector2 pos, Color color, float startSize = 1f, float endSize = 9f, float life = 0.45f)
        {
            // approximate expansion with a short run of growing rings (batch has per-particle linear shrink only)
            for (int i = 0; i < 4; i++)
                _ring.Emit(pos, Vector2.zero, Mathf.Lerp(startSize, endSize, (i + 1) / 4f), Mathf.Lerp(startSize, endSize, (i + 1) / 4f), new Color(color.r, color.g, color.b, 0.65f), life * (1f - i * 0.2f) * 0.5f + i * 0.02f, 0f, 0f, -1.5f);
        }

        public void ShieldBurst(Vector2 pos) { Ring(pos, new Color(0.3f, 1f, 0.9f), 1.5f, 8f, 0.4f); Debris(pos, new Color(0.35f, 0.95f, 0.9f), 18, 1.1f); }
        public void Death(Vector2 pos, Color ballColor) { Debris(pos, ballColor, 26, 1.3f); Ring(pos, Color.white, 1f, 6f, 0.35f); }
        public void Pickup(Vector2 pos, Color color) { Ring(pos, color, 0.8f, 4f, 0.35f); Debris(pos, color, 10, 0.7f); }
        public void Shockwave(Vector2 pos) { Ring(pos, new Color(1f, 0.55f, 0.85f), 2f, 16f, 0.6f); }
    }
}
