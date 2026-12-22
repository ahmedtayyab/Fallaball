#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using Fallaball.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fallaball.Game
{
    /// <summary>
    /// Developer console (backtick key, or a 4-finger tap on device). Compiled ONLY into the editor and Development builds:
    /// release builds contain none of this code, so players can never open it.
    /// </summary>
    public sealed class DebugConsole : MonoBehaviour
    {
        private GameBootstrap _g;
        private bool _open;
        private Rect _window = new Rect(20, 120, 520, 900);
        private int _timeIdx = -1, _weatherIdx = -1;

        public void Bind(GameBootstrap g) { _g = g; }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.backquoteKey.wasPressedThisFrame) _open = !_open;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                int down = 0;
                foreach (var t in ts.touches) if (t.press.isPressed) down++;
                if (down >= 4 && ts.touches[3].press.wasPressedThisFrame) _open = !_open;
            }
        }

        private void OnGUI()
        {
            if (_g == null) return;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.width / 700f));
            GUI.Label(new Rect(8, 4, 400, 24), $"FPS {_g.Perf.AverageFps:F0}  worst {_g.Perf.WorstFrameMs:F0} ms  depth {(int)_g.Run.Depth}");
            if (!_open) return;
            _window = GUI.Window(7, _window, Draw, "Fallaball debug (dev build only)");
        }

        private void Draw(int id)
        {
            var run = _g.Run;
            GUILayout.Label($"state {run.State}  speed {run.FallSpeed:F1} u/s  coins {run.Coins}");
            run.Invincible = GUILayout.Toggle(run.Invincible, "Invincible");
            run.Autopilot = GUILayout.Toggle(run.Autopilot, "Autopilot");
            if (GUILayout.Button("+1000 coins")) { _g.Save.coins += 1000; }
            if (GUILayout.Button("Overdrive")) run.PowerUps?.Collect(PowerUpKind.Overdrive);
            if (GUILayout.Button("Shield")) { run.PowerUps?.Collect(PowerUpKind.Shield); run.Ball.SetShield(true); }
            if (GUILayout.Button("Second Chance")) run.PowerUps?.Collect(PowerUpKind.SecondChance);
            if (GUILayout.Button("Next time of day"))
            {
                _timeIdx = (_timeIdx + 1) % 6;
                _g.Atmosphere.Force((TimeOfDay)_timeIdx, null);
            }
            if (GUILayout.Button("Next weather"))
            {
                _weatherIdx = (_weatherIdx + 1) % 5;
                _g.Atmosphere.Force(null, (WeatherKind)_weatherIdx);
            }
            if (GUILayout.Button("Release forced atmosphere")) _g.Atmosphere.Force(null, null);
            GUILayout.Label($"obstacle objects in use {run.World.ObstacleObjectsInUse}   chunks generated {run.World.TotalChunksGenerated}");
            GUILayout.Label($"origin shift {run.World.OriginShift:F0}   ball y {run.Ball.Position.y:F1}");
            GUI.DragWindow();
        }
    }

    /// <summary>
    /// Scripted playthrough used for visual verification: launch a Development build with
    /// "-fbshots &lt;folder&gt;" and it walks through every screen and weather, saving screenshots, then quits.
    /// </summary>
    public sealed class AutomationRunner : MonoBehaviour
    {
        private GameBootstrap _g;
        public void Bind(GameBootstrap g)
        {
            _g = g;
            string dir = Arg("-fbshots");
            if (!string.IsNullOrEmpty(dir)) StartCoroutine(Script(dir));
        }

        private static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        private IEnumerator Shot(string dir, string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        private IEnumerator Script(string dir)
        {
            Directory.CreateDirectory(dir);
            var run = _g.Run;
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot(dir, "00_splash");
            yield return new WaitForSecondsRealtime(3f);
            _g.GoToMenu();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(dir, "01_menu");

            _g.Save.coins = Mathf.Max(_g.Save.coins, 1500);
            _g.Ui.RefreshStore(d => (d.unlockKind == UnlockKind.Coins ? d.unlockValue.ToString("N0") + " coins" : "EQUIP", true, d.unlockKind == UnlockKind.Coins ? Pal.Coral : Pal.Teal));
            _g.Ui.Show("Store"); yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "02_store");
            var sr = FindFirstObjectByType<UnityEngine.UI.ScrollRect>();
            if (sr != null) foreach (var pos in new[] { 0.0f, 0.06f, 0.12f, 0.18f, 0.24f, 0.3f }) { sr.verticalNormalizedPosition = pos; yield return new WaitForSecondsRealtime(0.7f); yield return Shot(dir, "02b_store_" + (int)(pos * 100)); }
            var cfgBalls = GameConfig.Load();
            _g.Ui.ShowPopup(new PopupSpec { Badge = "EPIC", Title = "SATURN", Ball = cfgBalls.FindBall("saturn"), Accent = MaterialLibrary.Hex("#B36BFF"), Body = "Buy for <color=#FFD95A>22,000 coins</color>?\nRing dust trail", PrimaryLabel = "BUY", SecondaryLabel = "LATER" });
            yield return new WaitForSecondsRealtime(0.8f); yield return Shot(dir, "02c_popup_buy");
            _g.Ui.ShowPopup(new PopupSpec { Badge = "NEW BALL", Title = "UNLOCKED!", Ball = cfgBalls.FindBall("inferno"), Accent = Pal.Sun, Celebrate = true, Body = "<color=#FFD95A>Inferno</color> is yours and equipped.", PrimaryLabel = "NICE!" });
            yield return new WaitForSecondsRealtime(0.8f); yield return Shot(dir, "02d_popup_unlocked");
            _g.Ui.ShowSeasonInfo(new[] { cfgBalls.FindBall("champion"), cfgBalls.FindBall("podium"), cfgBalls.FindBall("elite"), cfgBalls.FindBall("contender") });
            yield return new WaitForSecondsRealtime(0.8f); yield return Shot(dir, "02e_popup_season");
            _g.Ui.ShowPopup(new PopupSpec { Badge = "LOCKED  -  MYTHIC", Title = "BLACK HOLE", Ball = cfgBalls.FindBall("blackhole"), Accent = MaterialLibrary.Hex("#FF5A8A"), Body = "<b>Unlock requirements</b>\n<color=#FFD95A>Level: 8 / 30</color>\n<color=#FFD95A>Best depth (m): 1,073 / 4,000</color>\n<color=#FFD95A>Coins collected: 6,210 / 20,000</color>\nThen buy for <color=#FFD95A>150,000 coins</color>.", PrimaryLabel = "OK", SecondaryLabel = "TRY IT" });
            yield return new WaitForSecondsRealtime(1.0f); yield return Shot(dir, "02f_popup_mythic");
            yield return new WaitForSecondsRealtime(0.2f);
            _g.Ui.ShowPopup(new PopupSpec { Badge = "VERSION 0.2.0", Title = "NEW UPDATE!", Accent = Pal.Teal, Celebrate = true, Body = "Friends leaderboards, notifications and fixes.", PrimaryLabel = "UPDATE", SecondaryLabel = "LATER" });
            yield return new WaitForSecondsRealtime(0.8f); yield return Shot(dir, "02g_popup_update");
            _g.Ui.Show("Settings"); yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "03_settings");

            // Layout check only: sample rows below are fabricated for the screenshot and exist only in this dev-build script.
            var sample = new LeaderboardEntry[12];
            string[] names = { "Skylar", "NovaFox", "pixel_pete", "Zed", "MiraMoon", "ByteBear", "Orbit", "Jules", "KiteRunner", "Ash", "Wren", "Tuck" };
            string[] balls = { "champion", "podium", "elite", "panda", "disco", "astro", "sunset", "nova", "crystal", "court", "candy", "signature" };
            for (int i = 0; i < sample.Length; i++) sample[i] = new LeaderboardEntry { rank = i + 1, id = "x" + i, name = names[i], score = 24000 - i * 1700, depth = 9000 - i * 600, equipped_ball = balls[i], level = 40 - i * 3 };
            _g.Ui.OpenRanks(true); _g.Ui.PopulateRanks(sample, "x3", "", "YOUR RANK #4  ·  Gold");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot(dir, "03b_ranks");
            _g.Ui.OpenRanks(false, true); _g.Ui.SetFriendCode("A1B2C3D4"); _g.Ui.PopulateRanks(new[] { sample[0], sample[3], sample[6] }, "x3", "", "#2 AMONG FRIENDS  ·  Gold");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot(dir, "03b2_ranks_friends");
            _g.Ui.ShowProfile(new PublicProfile { id = "x0", name = "Skylar", best_score = 24000, best_depth = 9000, level = 40, total_runs = 312, equipped_ball = "champion", owned_balls = new[] { "signature", "candy", "panda", "disco", "sunset", "champion", "podium" } }, false, null, true);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot(dir, "03c_profile");
            _g.Ui.ShowProfile(new PublicProfile { id = "me", name = "Player1234", best_score = 2750, best_depth = 1500, level = 6, total_runs = 14, equipped_ball = "signature", owned_balls = new[] { "signature" } }, true, null);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot(dir, "03d_profile_me");
            _g.Ui.ShowDaily(_g.Save, _g.Today); _g.Ui.Show("Daily");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot(dir, "03e_daily");

            _g.GoToMenu();
            run.Autopilot = true;
            _g.StartRunFromMenu();
            run.Autopilot = true;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot(dir, "04_run_start");
            yield return new WaitForSecondsRealtime(9f);
            yield return Shot(dir, "05_run_day");

            run.PowerUps.Collect(PowerUpKind.Overdrive);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Shot(dir, "06_overdrive");
            yield return new WaitForSecondsRealtime(4.5f);
            run.PowerUps.Collect(PowerUpKind.Shield); run.Ball.SetShield(true);
            run.PowerUps.Collect(PowerUpKind.SecondChance);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "07_shield");

            var combos = new (TimeOfDay t, WeatherKind w, string n)[]
            {
                (TimeOfDay.Night, WeatherKind.Clear, "08_night"), (TimeOfDay.Day, WeatherKind.Rain, "09_rain"),
                (TimeOfDay.Golden, WeatherKind.Fog, "10_fog"), (TimeOfDay.Night, WeatherKind.Aurora, "11_aurora"),
                (TimeOfDay.Sunset, WeatherKind.Cloudy, "12_sunset")
            };
            foreach (var c in combos)
            {
                _g.Atmosphere.Force(c.t, c.w);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot(dir, c.n);
            }
            _g.Atmosphere.Force(null, null);
            foreach (var id in new[] { "sakura","toxic","disco","glitch","storm","frostbite","neon","starship","saturn","phantom","ocean","meteor","yinyang","inferno","thunder","cyber","phoenix","prism","royale","aurora","dragon","blackhole","solar","galaxy","diamond" })
            {
                run.SetBallSkin(GameConfig.Load().FindBall(id));
                yield return new WaitForSecondsRealtime(1.3f);
                foreach (var bc in FindObjectsByType<BallController>(FindObjectsSortMode.None)) bc.SetShield(false);
                yield return new WaitForSecondsRealtime(0.15f);
                yield return Shot(dir, "skin_" + id);
            }
            run.Autopilot = false;
            float t0 = Time.realtimeSinceStartup;
            while (run.State != RunState.Ended && Time.realtimeSinceStartup - t0 < 40f) yield return null;
            yield return new WaitForSecondsRealtime(1.6f);
            if (run.State != RunState.Ended)
            {   // layout check only: sample numbers, dev-build script
                _g.Ui.Show("Results");
                _g.Ui.ShowResults(new RunResult { DepthMeters = 1284, CoinsCollected = 212, PowerUpsCollected = 6, Score = 4210, CoinsEarned = 318, XpEarned = 240, NewBestDepth = true, PreviousBestDepth = 1073 }, default(LevelProgress), 0.4f);
                yield return new WaitForSecondsRealtime(1.8f);
            }
            yield return Shot(dir, "13_results");
            File.WriteAllText(Path.Combine(dir, "done.txt"), $"ok depth={(int)run.Depth} coins={run.Coins} shifts={run.World.OriginShift}");
            Application.Quit(0);
        }
    }
}
#endif
