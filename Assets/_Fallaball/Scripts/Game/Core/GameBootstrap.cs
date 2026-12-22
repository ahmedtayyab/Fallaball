using System;
using System.IO;
using Fallaball.Core;
using UnityEngine;
using Random = UnityEngine.Random;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fallaball.Game
{
    /// <summary>
    /// Composition root. The single scene only contains this component; everything else is created here in dependency order,
    /// so the object graph is explicit and easy to read top-to-bottom. It also hosts the top-level flow (menu / run / results / store).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        private GameConfig _cfg;
        private SaveService _saveService;
        private SaveData _save;
        private MaterialLibrary _mats;
        private CameraRig _camera;
        private FxService _fx;
        private AudioService _audio;
        private RunController _run;
        private UiManager _ui;
        private PerformanceMonitor _perf;
        private TouchSteering _steering;
        private BallController _ball;
        private AtmosphereDirector _atmosphere;
        private PostFx _post;
        private WorldGenerator _world;
        private bool _autoLow;
        private string _previousScreen = "Menu";
        private int _runCounter;
        private OnlineService _online;
        private string _profileFrom = "Menu";
        public int DayOverride = -1; // debug/test: simulate another calendar day
        public OnlineService Online => _online;

        public RunController Run => _run;
        public SaveData Save => _save;
        public UiManager Ui => _ui;
        public AtmosphereDirector Atmosphere => _atmosphere;
        public AudioService Audio => _audio;
        public CameraRig Camera => _camera;
        public PerformanceMonitor Perf => _perf;
        public static GameBootstrap Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _cfg = GameConfig.Load();
            if (_cfg == null) { enabled = false; return; }
            Application.runInBackground = false;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = Screen.autorotateToPortraitUpsideDown = false;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _saveService = new SaveService(new FileSaveStore(Application.persistentDataPath));
            _saveService.Load();
            _save = _saveService.Data;
            _online = new GameObject("Online").AddComponent<OnlineService>();
            _online.Initialize(_save);
            Missions.Refresh(_save, Today);

            _mats = new MaterialLibrary(_cfg);

            var camGo = Camera_Existing();
            _camera = camGo.GetComponent<CameraRig>() ?? camGo.AddComponent<CameraRig>();
            _camera.Build(_cfg.tuning.movement, _save.settings);

            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(38f, -28f, 0f);

            var worldRoot = new GameObject("World").transform;
            _fx = new FxService(_mats, worldRoot, _camera, _save.settings);
            _atmosphere = new AtmosphereDirector(_cfg, _mats, _camera, _fx, light, worldRoot);
            _post = new PostFx(_camera.Camera, worldRoot);

            var audioGo = new GameObject("Audio");
            _audio = audioGo.AddComponent<AudioService>();
            _audio.Initialize(_save.settings);

            _world = new WorldGenerator(_cfg.tuning, _mats, worldRoot);
            var ballGo = new GameObject("Ball");
            _ball = ballGo.AddComponent<BallController>();
            _ball.Build(_cfg.tuning.movement, _mats);
            _steering = new TouchSteering(_cfg.tuning.movement, _save.settings);

            _run = new GameObject("Run").AddComponent<RunController>();
            _run.Initialize(_cfg, _save, _world, _ball, _camera, _steering, _fx, _audio, _mats, _atmosphere);

            _ui = new GameObject("UI").AddComponent<UiManager>();
            _ui.Build(_cfg, _save, () => _audio.Play(Sfx.Click)); _ui.Stage = new BallPreviewStage(_mats, _camera.Camera);
            WireUi();
            WireSocial();
            WireAccount();

            _perf = new PerformanceMonitor();
            _perf.SustainedSlow += OnSustainedSlow;
            _run.RunEnded += OnRunEnded;
            _run.CoinPicked += p =>
            {
                if (_run.AttractMode) return;
                // merge rapid pickups into one "+N" so streaks do not pile unreadable text on the ball
                _coinBurst++;
                if (Time.unscaledTime < _nextCoinFloat) return;
                _nextCoinFloat = Time.unscaledTime + 0.3f;
                _ui.FloatText(_camera.Camera.WorldToScreenPoint(new Vector3(p.x, p.y, 0f)), "+" + _coinBurst, Pal.Sun);
                _coinBurst = 0;
            };
            Atmosphere.ZoneEntered += (idx, name) => { if (!_run.AttractMode) _ui.Toast("ENTERING  " + name.ToUpper(), Pal.Sun); };
            _run.PowerUpCollected += kind => _ui.Toast(RunController.Describe(kind) + "!", kind == PowerUpKind.Overdrive ? Pal.Orange : kind == PowerUpKind.Shield ? Pal.Teal : Pal.Pink);

            ApplySettings();
            RefreshUnlocks();
            _run.SetBallSkin(_cfg.FindBall(_save.equippedBall));
            GoToMenu();
            _ui.Show("Splash");
            StartCoroutine(SplashThenMenu());
            CheckSeasonReward();
            CheckForUpdate();
            _online.SyncBest(ok => { if (ok) { _save.bestSynced = true; _saveService.Save(); } });
            Notifications.Sync(_save, _online, Today);

            if (_saveService.RecoveredFromCorruption) Debug.LogWarning("Fallaball: save file was damaged; recovered from backup/defaults.");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gameObject.AddComponent<DebugConsole>().Bind(this);
            gameObject.AddComponent<AutomationRunner>().Bind(this);
#endif
        }

        // ------------------------------------------------------------------ social / engagement

        public int Today => DayOverride >= 0 ? DayOverride : (int)(DateTime.Now.Date - new DateTime(1970, 1, 1)).TotalDays;

        private bool DailyAttention()
        {
            if (DailyRewards.CanClaim(_save, Today)) return true;
            for (int i = 0; i < 3; i++) if (Missions.IsComplete(_save, Today, i) && !_save.missionClaimed[i]) return true;
            return false;
        }

        private void WireSocial()
        {
            _ui.RanksClicked += () => OpenRanks(true, false);
            _ui.BoardSelected += w => OpenRanks(w, _ui.FriendsBoardSelected);
            _ui.ScopeSelected += f => OpenRanks(_ui.WeeklyBoardSelected, f);
            _ui.NotificationsEnabled += () => { Notifications.AskPermissionOnce(_save); _saveService.Save(); };
            _ui.CopyFriendCodeClicked += () =>
            {
                if (string.IsNullOrEmpty(_friendCode)) return;
                GUIUtility.systemCopyBuffer = _friendCode; _ui.Toast("Friend code copied", Pal.Teal);
            };
            _ui.AddFriendSubmitted += OnAddFriend;
            _ui.RemoveFriendClicked += id => _online.RemoveFriend(id, ok =>
            {
                if (!ok) { _ui.Toast("Could not remove friend", Pal.Coral); return; }
                _friendIds.Remove(id); _ui.Toast("Friend removed", Pal.Teal);
                if (_ui.Current == "Profile") OpenRanks(_ui.WeeklyBoardSelected, _ui.FriendsBoardSelected);
            });
            _ui.DailyClicked += OpenDaily;
            _ui.ProfileClicked += () => { _profileFrom = "Menu"; ShowMyProfile(); };
            _ui.PlayerClicked += OnPlayerClicked;
            _ui.ClaimDailyClicked += () =>
            {
                int coins = DailyRewards.Claim(_save, Today);
                if (coins > 0) { _audio.Play(Sfx.Buy); _ui.Toast("+" + coins + " coins", Pal.Sun); Notifications.AskPermissionOnce(_save); _saveService.Save(); }
                _ui.ShowDaily(_save, Today);
            };
            _ui.ClaimMissionClicked += i =>
            {
                int coins = Missions.Claim(_save, Today, i);
                if (coins > 0) { _audio.Play(Sfx.Buy); _saveService.Save(); }
                _ui.ShowDaily(_save, Today);
            };
            _ui.ProfileAccountClicked += () =>
            {
                if (_save.googleLinked) { AskLogOut(); return; }
                if (_online.GoogleAvailable) { _online.StartGoogleSignIn(); return; }
                CopyPlayerId();
            };
            _ui.CopyIdClicked += CopyPlayerId;
            _ui.RenameSubmitted += name =>
            {
                name = (name ?? "").Trim();
                if (name.Length < 3 || name.Length > 16) { _ui.Toast("Name: 3-16 letters/numbers", Pal.Coral); return; }
                _online.Rename(name, (ok, err) =>
                {
                    if (ok) { _saveService.Save(); _ui.Toast("Name saved", Pal.Teal); ShowMyProfile(); }
                    else _ui.Toast(err == "name_taken" ? "Name already taken" : "Could not save name", Pal.Coral);
                });
            };
        }

        private void CopyPlayerId()
        {
            if (string.IsNullOrEmpty(_friendCode)) return;
            GUIUtility.systemCopyBuffer = _friendCode; _ui.Toast("Player ID copied", Pal.Teal);
        }

        private void OnBack()
        {
            switch (_ui.Current)
            {
                case "Profile": if (_profileFrom == "Ranks") OpenRanks(_ui.WeeklyBoardSelected, _ui.FriendsBoardSelected); else GoToMenu(); break;
                case "Store": case "Settings": if (_previousScreen == "Results") _ui.Show("Results"); else GoToMenu(); break;
                default: GoToMenu(); break;
            }
        }

        private void OpenDaily() { _previousScreen = "Menu"; _ui.ShowDaily(_save, Today); _ui.Show("Daily"); }

        private PublicProfile MyProfile() => new PublicProfile
        {
            id = _save.playerId, name = _save.playerName, best_score = _save.bestScore, best_depth = _save.bestDepth, level = _save.level,
            total_runs = _save.totalRuns, equipped_ball = _save.equippedBall, owned_balls = _save.ownedBalls.ToArray()
        };

        private void ShowMyProfile()
        {
            bool google = _online.GoogleAvailable && !_save.googleLinked;
            _ui.SetProfileAccount(_friendCode, google, _save.googleLinked);
            _ui.ShowProfile(MyProfile(), true, null);
            if (string.IsNullOrEmpty(_friendCode) && _online.Configured)
                _online.FetchFriendCode(code => { _friendCode = code; _ui.SetProfileAccount(code, google, _save.googleLinked); });
        }

        private string _friendCode;
        private readonly System.Collections.Generic.HashSet<string> _friendIds = new System.Collections.Generic.HashSet<string>();
        private int _ranksRequest;

        private void OpenRanks(bool weekly, bool friends)
        {
            _ui.OpenRanks(weekly, friends);
            _ui.SetFriendCode(_friendCode);
            int request = ++_ranksRequest; // a slow reply for a tab the player has left must not overwrite the current one
            bool Stale() => request != _ranksRequest || _ui.Current != "Ranks";
            string myLine = "You: " + Ranks.NameOf(_save.bestScore) + "  ·  best " + _save.bestScore.ToString("N0");
            if (!_online.Configured)
            {
                _ui.PopulateRanks(null, _save.playerId, "The online leaderboard isn't connected yet.\nKeep playing: your rank tier and best score are saved and will be submitted once it goes live.", myLine);
                return;
            }
            const string unreachable = "Can't reach the leaderboard.\nCheck your connection.";
            if (friends)
            {
                if (string.IsNullOrEmpty(_friendCode))
                    _online.FetchFriendCode(code => { _friendCode = code; _ui.SetFriendCode(code); });
                _online.FetchFriendsTop(weekly, entries =>
                {
                    if (Stale()) return;
                    string line = myLine;
                    if (entries != null)
                    {
                        _friendIds.Clear();
                        foreach (var e in entries)
                        {
                            if (e.id == _save.playerId) line = "#" + e.rank + " AMONG FRIENDS  ·  " + Ranks.NameOf(_save.bestScore);
                            else _friendIds.Add(e.id);
                        }
                        if (_friendIds.Count == 0) line = "Share your code to add friends";
                    }
                    _ui.PopulateRanks(entries, _save.playerId, unreachable, line);
                });
            }
            else
            {
                _online.FetchTop(weekly, 50, entries =>
                {
                    if (Stale()) return;
                    _ui.PopulateRanks(entries, _save.playerId, unreachable, myLine);
                    if (entries != null) _online.FetchMyRank(weekly, rank => { if (!Stale() && rank > 0) _ui.PopulateRanks(entries, _save.playerId, "", "YOUR RANK #" + rank + "  ·  " + Ranks.NameOf(_save.bestScore)); });
                });
            }
            CheckSeasonReward();
        }

        private void OnAddFriend(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (!_online.Configured) { _ui.Toast("Leaderboard not connected yet", Pal.Coral); return; }
            if (code.Length != 8) { _ui.Toast("Codes are 8 characters", Pal.Coral); return; }
            _online.AddFriend(code, (ok, info) =>
            {
                if (ok)
                {
                    _ui.ClearFriendInput(); _ui.Toast(info + " added!", Pal.Teal);
                    Notifications.AskPermissionOnce(_save); _saveService.Save();
                    if (_ui.Current == "Ranks") OpenRanks(_ui.WeeklyBoardSelected, true);
                    return;
                }
                _ui.Toast(info == "not_found" ? "No player has that code" : info == "self" ? "That's your own code" :
                          info == "already" ? "Already friends" : info == "full" ? "Friend list is full" : "Could not add friend", Pal.Coral);
            });
        }

        private void OnPlayerClicked(string id)
        {
            _profileFrom = "Ranks";
            if (id == _save.playerId) { ShowMyProfile(); return; }
            _online.FetchProfile(id, p => { if (p != null) _ui.ShowProfile(p, false, null, _friendIds.Contains(p.id)); else _ui.Toast("Profile unavailable", Pal.Coral); });
        }

        /// <summary>Weekly prizes: when a new week starts, last week's final rank decides the exclusive skin + coin bonus (claimed once per week).</summary>
        private void CheckSeasonReward()
        {
            if (!_online.Configured) return;
            _online.FetchLastWeek((week, rank) =>
            {
                if (week == null || rank <= 0 || _save.claimedSeasons.Contains(week)) return;
                string ballId = SeasonRewards.BallForRank(rank);
                _save.claimedSeasons.Add(week);
                _save.coins += SeasonRewards.BonusCoinsForRank(rank);
                if (ballId != null && !_save.ownedBalls.Contains(ballId)) _save.ownedBalls.Add(ballId);
                _saveService.Save();
                _audio.Play(Sfx.LevelUp);
                var rewardBall = ballId == null ? null : System.Array.Find(_cfg.balls, b => b.id == ballId);
                _ui.ShowPopup(new PopupSpec
                {
                    Badge = "LAST WEEK  #" + rank, Title = "SEASON REWARD", Accent = Pal.Orange, Ball = rewardBall, Celebrate = true,
                    Body = (rewardBall != null ? "You earned the exclusive <color=#FFD95A>" + rewardBall.displayName + "</color> ball and " : "You earned ") + SeasonRewards.BonusCoinsForRank(rank).ToString("N0") + " bonus coins!",
                    PrimaryLabel = "AWESOME"
                });
            });
        }

        private System.Collections.IEnumerator SplashThenMenu()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            if (_ui.Current == "Splash")
            {
                if (DailyRewards.CanClaim(_save, Today) && !Application.isBatchMode) OpenDaily(); else _ui.Show("Menu");
            }
        }

        private static GameObject Camera_Existing()
        {
            var cam = UnityEngine.Camera.main;
            if (cam != null) return cam.gameObject;
            var go = new GameObject("Main Camera");
            go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            return go;
        }

        private void WireUi()
        {
            _ui.PlayClicked += StartRunFromMenu;
            _ui.PauseClicked += PauseRun;
            _ui.ResumeClicked += ResumeRun;
            _ui.RestartClicked += StartRunFromMenu;
            _ui.HomeClicked += GoToMenu;
            _ui.StoreClicked += () => OpenScreen("Store");
            _ui.SettingsClicked += () => OpenScreen("Settings");
            _ui.BackClicked += OnBack;
            _ui.BallActionClicked += OnBallAction;
            _ui.SeasonInfoClicked += ShowSeasonInfo;
            _ui.SettingsChanged += () => { ApplySettings(); _saveService.Save(); Notifications.Sync(_save, _online, Today); };
        }

        // ------------------------------------------------------------------ flow

        public void GoToMenu()
        {
            Time.timeScale = 1f;
            _run.ReturnToMenu(Random.Range(1, int.MaxValue));
            _ui.RefreshMenu(_run.Progression);
            _ui.SetDailyBadge(DailyAttention());
            _ui.ShowTutorial(false);
            _ui.Show("Menu");
        }

        private void OpenScreen(string screen)
        {
            _previousScreen = _ui.Current;
            if (screen == "Store") _ui.RefreshStore(StoreState);
            _ui.Show(screen);
        }

        public void StartRunFromMenu()
        {
            Time.timeScale = 1f;
            _runCounter++;
            _run.StartRun(Random.Range(1, int.MaxValue));
            _ui.ResetHud();
            _ui.Show("Hud");
            _ui.ShowTutorial(!_save.tutorialDone);
            _perf.BeginRun();
        }

        private void PauseRun()
        {
            if (_run.State != RunState.Playing) return;
            _run.Pause();
            _ui.Show("Pause");
        }

        private void ResumeRun()
        {
            _run.Resume();
            _steering.Begin(_ball.Position.x);
            _ui.Show("Hud");
        }

        private void OnRunEnded(RunResult r)
        {
            int need = _run.Progression.XpForLevel(_save.level);
            float fracBefore = need > 0 ? (float)_save.xpIntoLevel / need : 1f;
            int tierBefore = Ranks.TierOf(_save.bestScore);
            bool newBest = _save.bestScore > 0 && r.Score > _save.bestScore;
            _save.coins += r.CoinsEarned;
            _save.totalPowerUps += r.PowerUpsCollected;
            Missions.Report(_save, Today, r);
            _save.lastRunUtcTicks = DateTime.UtcNow.Ticks;
            _save.totalRuns++; _save.totalCoinsCollected += r.CoinsCollected;
            _save.bestDepth = Mathf.Max(_save.bestDepth, r.DepthMeters);
            _save.bestScore = Mathf.Max(_save.bestScore, r.Score);
            var progress = _run.Progression.AddXp(_save.level, _save.xpIntoLevel, r.XpEarned);
            _save.level = progress.Level; _save.xpIntoLevel = progress.XpIntoLevel; _save.coins += progress.RewardCoins;
            _save.tutorialDone = true;
            RefreshUnlocks();
            _saveService.Save();
            _perf.EndRun(r.DepthMeters, TierName(), Application.targetFrameRate);
            _ui.ShowTutorial(false);
            if (_trial != null) { _trial = null; _run.SetBallSkin(_cfg.FindBall(_save.equippedBall)); }
            _ui.ShowResults(r, progress, fracBefore);
            int tierAfter = Ranks.TierOf(_save.bestScore);
            if (tierAfter > tierBefore) _ui.SetResultsRank("RANK UP!  " + Ranks.Names[tierAfter].ToUpper(), Pal.Orange);
            else _ui.SetResultsRank(Ranks.NameOf(_save.bestScore) + "  ·  " + _save.bestScore.ToString("N0") + " / " + Ranks.NextThreshold(_save.bestScore).ToString("N0"), new Color(0.72f, 0.8f, 1f));
            _online.SubmitRun(r, _run.RunTime, _save.level);
            _online.UploadSave();
            _previousScreen = "Results";
            if (progress.LevelsGained > 0) { _audio.Play(Sfx.LevelUp); _audio.Say(Voice.LevelUp); }
            else if (newBest) _audio.Say(Voice.NewBest);
        }

        private void Update()
        {
            if (_post != null && _atmosphere != null) _post.Update(Time.unscaledDeltaTime, _run != null ? _run.OverdriveVisual : 0f, _atmosphere.Current.Night);
            float dt = Time.unscaledDeltaTime;
            if (_run.State == RunState.Playing || _run.State == RunState.Dying) _perf.Sample(dt, Application.targetFrameRate);
            if (_run.State == RunState.Playing && !_run.AttractMode)
            {
                _ui.UpdateHud(_run);
                if (_trial != null)
                {
                    _trialLeft -= dt;
                    if (_trialLeft <= 0f) { _trial = null; _run.SetBallSkin(_cfg.FindBall(_save.equippedBall)); _ui.Toast("TRIAL OVER", Pal.Coral); }
                }
                if (_ui.TutorialVisible && (_run.RunTime > 7f || _run.Depth > 60)) { _ui.ShowTutorial(false); _save.tutorialDone = true; }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) HandleBack();
        }

        private void HandleBack()
        {
            switch (_ui.Current)
            {
                case "Hud": PauseRun(); break;
                case "Pause": ResumeRun(); break;
                case "Store": case "Settings": GoToMenu(); break;
                case "Ranks": case "Profile": OnBack(); break;
                case "Results": GoToMenu(); break;
                case "Account": break; // needs a choice
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _run != null && _run.State == RunState.Playing && !_run.AttractMode) PauseRun();
            if (paused && _saveService != null) { _saveService.Save(); if (_online != null) _online.UploadSave(); }
            if (_online != null) Notifications.Sync(_save, _online, Today);
            if (!paused && _online != null && Time.realtimeSinceStartup - _updateCheckedAt > 6 * 3600f) CheckForUpdate();
        }

        // ------------------------------------------------------------------ updates

        private ReleaseInfo _release;
        private UpdateKind _updateKind;
        private float _updateCheckedAt;

        private void CheckForUpdate()
        {
            _updateCheckedAt = Time.realtimeSinceStartup;
            if (!_online.Configured) return;
            _online.FetchRelease(Application.platform == RuntimePlatform.Android ? "android" : "windows", release =>
            {
                var kind = UpdatePolicy.Decide(Application.version, release);
                if (kind == UpdateKind.None || UpdateUrl(release) == null) return;
                bool alreadyWaiting = _updateKind != UpdateKind.None;
                _release = release; _updateKind = kind;
                if (!alreadyWaiting) StartCoroutine(ShowUpdateWhenIdle());
            });
        }

        /// <summary>Where UPDATE goes: the announced link, or the game's own Play Store page for Play installs.</summary>
        private static string UpdateUrl(ReleaseInfo release)
        {
            var url = release.url ?? "";
            if (url.StartsWith("https://") || url.StartsWith("market://")) return url;
            return Application.platform == RuntimePlatform.Android && Application.installerName == "com.android.vending" ? "market://details?id=" + Application.identifier : null;
        }

        /// <summary>Waits for a calm moment (menu, nothing else popped up). A required update comes back until it is installed.</summary>
        private System.Collections.IEnumerator ShowUpdateWhenIdle()
        {
            var wait = new WaitForSecondsRealtime(0.5f);
            while (_updateKind != UpdateKind.None)
            {
                yield return wait;
                if (_ui.PopupVisible || (_ui.Current != "Menu" && _ui.Current != "Daily")) continue;
                bool required = _updateKind == UpdateKind.Required;
                string url = UpdateUrl(_release);
                _ui.ShowPopup(new PopupSpec
                {
                    Badge = "VERSION " + _release.latest, Title = required ? "UPDATE NEEDED" : "NEW UPDATE!", Accent = Pal.Teal, Celebrate = !required,
                    Body = string.IsNullOrEmpty(_release.notes) ? "A new version of Fallaball is ready." : _release.notes,
                    PrimaryLabel = "UPDATE", Primary = () => Application.OpenURL(url),
                    SecondaryLabel = required ? null : "LATER"
                });
                if (!required) _updateKind = UpdateKind.None;
            }
        }

        private int _coinBurst; private float _nextCoinFloat;
        private void OnApplicationQuit() { _saveService?.Save(); }

        // ------------------------------------------------------------------ store

        private (string label, bool enabled, Color color) StoreState(BallDefinition d)
        {
            bool owned = _save.ownedBalls.Contains(d.id);
            if (owned)
            {
                bool eq = _save.equippedBall == d.id;
                return (eq ? "EQUIPPED" : "EQUIP", !eq, eq ? Pal.InkSoft : Pal.Teal);
            }
            switch (d.unlockKind)
            {
                case UnlockKind.Coins:
                    if (d.HasGates && !GatesMet(d, null)) return ("LOCKED", true, MaterialLibrary.Hex("#8E94C4"));
                    return (d.unlockValue.ToString("N0") + " coins", true, _save.coins >= d.unlockValue ? Pal.Coral : MaterialLibrary.Hex("#8E94C4"));
                case UnlockKind.Level: return ("LEVEL " + d.unlockValue, true, MaterialLibrary.Hex("#8E94C4"));
                case UnlockKind.Depth: return (d.unlockValue.ToString("N0") + " m", true, MaterialLibrary.Hex("#8E94C4"));
                case UnlockKind.Reward: return ("SEASON REWARD", true, MaterialLibrary.Hex("#B36BFF"));
            }
            return ("LOCKED", false, MaterialLibrary.Hex("#A5ABD6"));
        }

        private void ShowSeasonInfo()
        {
            var row = new System.Collections.Generic.List<BallDefinition>();
            foreach (var id in new[] { SeasonRewards.Champion, SeasonRewards.Podium, SeasonRewards.Elite, SeasonRewards.Contender })
            { var b = System.Array.Find(_cfg.balls, x => x.id == id); if (b != null) row.Add(b); }
            _ui.ShowSeasonInfo(row.ToArray());
        }

        /// <summary>Lifetime-stat gates for premium skins (level, depth, coins collected, power-ups, runs). Returns the lines to show and whether all are met.</summary>
        private bool GatesMet(BallDefinition d, System.Text.StringBuilder lines)
        {
            bool all = true;
            void Row(string label, long have, long need, string fmt = "N0")
            {
                if (need <= 0) return;
                bool ok = have >= need; all &= ok;
                lines?.Append(ok ? "<color=#8DF5B0>" : "<color=#FFD95A>").Append(label).Append(": ").Append(Mathf.Min((float)have, need).ToString(fmt)).Append(" / ").Append(need.ToString(fmt)).Append("</color>\n");
            }
            Row("Level", _save.level, d.requireLevel);
            Row("Best depth (m)", _save.bestDepth, d.requireDepth);
            Row("Coins collected", _save.totalCoinsCollected, d.requireTotalCoins);
            Row("Power-ups grabbed", _save.totalPowerUps, d.requirePowerUps);
            Row("Runs played", _save.totalRuns, d.requireRuns);
            return all;
        }

        private BallDefinition _trial;
        private float _trialLeft;
        private const float TrialSeconds = 20f;   // a short demo, not a free run: owning the skin is still the point

        private void TryBall(BallDefinition d)
        {
            _trial = d; _trialLeft = TrialSeconds; _run.SetBallSkin(d);
            _audio.PlaySkin(d.sound, false, 0.9f);
            _ui.Show("Menu");
            _ui.Toast("20 SEC TRIAL", Pal.Sun);
        }

        private void OnBallAction(BallDefinition d)
        {
            bool owned = _save.ownedBalls.Contains(d.id);
            if (owned) { EquipBall(d); return; }
            _audio.PlaySkin(d.sound, false, 0.8f);
            var accent = UiManager.RarityColor(d.rarity);
            string badge = d.rarity.ToString().ToUpperInvariant();
            string perks = d.trailName + " trail";
            Action tryIt = () => TryBall(d);
            switch (d.unlockKind)
            {
                case UnlockKind.Reward: ShowSeasonInfo(); return;
                case UnlockKind.Level:
                    _ui.ShowPopup(new PopupSpec { Badge = "LOCKED  -  " + badge, Title = d.displayName.ToUpperInvariant(), Ball = d, Accent = accent, Body = "Reach <color=#FFD95A>level " + d.unlockValue + "</color> to unlock.\nYou are level " + _save.level + ".", PrimaryLabel = "OK", SecondaryLabel = "TRY IT", Secondary = tryIt });
                    return;
                case UnlockKind.Depth:
                    _ui.ShowPopup(new PopupSpec { Badge = "LOCKED  -  " + badge, Title = d.displayName.ToUpperInvariant(), Ball = d, Accent = accent, Body = "Fall <color=#FFD95A>" + d.unlockValue.ToString("N0") + " m</color> in a single run to unlock.\nYour best is " + _save.bestDepth.ToString("N0") + " m.", PrimaryLabel = "OK", SecondaryLabel = "TRY IT", Secondary = tryIt });
                    return;
            }
            var sb = new System.Text.StringBuilder();
            bool gates = GatesMet(d, sb);
            if (!gates)
            {
                _ui.ShowPopup(new PopupSpec { Badge = "LOCKED  -  " + badge, Title = d.displayName.ToUpperInvariant(), Ball = d, Accent = accent, Body = "<b>Unlock requirements</b>\n" + sb + "Then buy for <color=#FFD95A>" + d.unlockValue.ToString("N0") + " coins</color>.", PrimaryLabel = "OK", SecondaryLabel = "TRY IT", Secondary = tryIt });
                return;
            }
            if (_save.coins < d.unlockValue)
            {
                _ui.ShowPopup(new PopupSpec { Badge = badge, Title = d.displayName.ToUpperInvariant(), Ball = d, Accent = accent, Body = "You need <color=#FFD95A>" + (d.unlockValue - _save.coins).ToString("N0") + " more coins</color>.\n" + perks, PrimaryLabel = "OK", SecondaryLabel = "TRY IT", Secondary = tryIt });
                return;
            }
            _ui.ShowPopup(new PopupSpec
            {
                Badge = badge, Title = d.displayName.ToUpperInvariant(), Ball = d, Accent = accent,
                Body = "Buy for <color=#FFD95A>" + d.unlockValue.ToString("N0") + " coins</color>?\n" + perks,
                PrimaryLabel = "BUY", SecondaryLabel = "LATER",
                Primary = () =>
                {
                    if (_save.coins < d.unlockValue || _save.ownedBalls.Contains(d.id)) return;
                    _save.coins -= d.unlockValue; _save.ownedBalls.Add(d.id);
                    _audio.Play(Sfx.Buy); _audio.Say(Voice.NewBest); _audio.PlaySkin(d.sound, true, 0.9f);
                    EquipBall(d);
                    _ui.ShowPopup(new PopupSpec { Badge = d.rarity == Rarity.Common ? "NEW BALL" : badge + " UNLOCKED", Title = "UNLOCKED!", Ball = d, Accent = accent, Celebrate = true, Body = "<color=#FFD95A>" + d.displayName + "</color> is yours and equipped.", PrimaryLabel = "NICE!" });
                }
            });
        }

        private void EquipBall(BallDefinition d)
        {
            _save.equippedBall = d.id; _trial = null;
            _run.SetBallSkin(d); _audio.PlaySkin(d.sound, false, 0.8f);
            _saveService.Save();
            _ui.RefreshStore(StoreState);
        }

        /// <summary>Level / depth unlocks are granted automatically the moment the requirement is met.</summary>
        private void RefreshUnlocks()
        {
            foreach (var d in _cfg.balls)
            {
                if (_save.ownedBalls.Contains(d.id)) continue;
                bool unlocked = d.unlockKind == UnlockKind.Starter
                                || (d.unlockKind == UnlockKind.Level && _save.level >= d.unlockValue)
                                || (d.unlockKind == UnlockKind.Depth && _save.bestDepth >= d.unlockValue);
                if (unlocked) _save.ownedBalls.Add(d.id);
            }
        }

        // ------------------------------------------------------------------ settings / graphics

        public void ApplySettings()
        {
            var s = _save.settings;
            Haptics.Enabled = s.haptics;
            _audio.ApplyVolumes();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Clamp(s.targetFps, 30, 120);
            ApplyGraphicsTier();
        }

        private int EffectiveTier()
        {
            int t = _save.settings.graphicsTier; // 0 auto, 1 low, 2 high
            if (t != 0) return t;
            if (_autoLow) return 1;
            // Measured on the test phone (Xiaomi M2007J20CG): High ran ~50 fps, Low ~58 fps. Auto starts on Balanced
            // (no MSAA, slightly lower render scale, bloom kept) and drops to Low if frames stay under budget.
            return 3;
        }

        private string TierName() { int t = EffectiveTier(); return t == 1 ? "low" : t == 3 ? "balanced" : "high"; }

        private void ApplyGraphicsTier()
        {
            int tier = EffectiveTier();
            bool low = tier == 1;
            _post?.SetEnabled(!low && !_save.settings.reduceEffects);
            float scale = tier == 1 ? 0.75f : tier == 3 ? 0.85f : 1f;
            if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = scale;
                urp.msaaSampleCount = tier == 2 ? 2 : 1;
            }
        }

        private void OnSustainedSlow()
        {
            if (_save.settings.graphicsTier != 0 || _autoLow) return;
            _autoLow = true;
            ApplyGraphicsTier();
            _perf.ResetSlow();
            Debug.Log("Fallaball: Auto quality dropped to Low after sustained slow frames.");
        }
    }
}
