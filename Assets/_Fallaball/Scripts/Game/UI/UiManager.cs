using System;
using System.Collections.Generic;
using Fallaball.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Fallaball.Game
{
    /// <summary>Builds and drives every screen. Pure presentation: it raises events and GameFlow decides what happens.</summary>
    public sealed partial class UiManager : MonoBehaviour
    {
        public event Action PlayClicked, PauseClicked, ResumeClicked, RestartClicked, HomeClicked, StoreClicked, SettingsClicked, BackClicked;
        public event Action NotificationsEnabled;
        public event Action<BallDefinition> BallActionClicked;
        public event Action SettingsChanged;

        private UiKit _kit;
        private GameConfig _cfg;
        private SaveData _save;
        private Canvas _canvas;
        private RectTransform _safe;
        private Rect _lastSafe;
        private readonly Dictionary<string, CanvasGroup> _screens = new Dictionary<string, CanvasGroup>();
        public string Current { get; private set; }

        // HUD
        private TextMeshProUGUI _depthText, _coinsText, _toast;
        private RectTransform _toastPlate; private CanvasGroup _toastGroup;
        private int _lastDepth = -1, _lastCoins = -1;
        private float _toastTimer;

        // Menu
        private TextMeshProUGUI _menuBest, _menuCoins, _menuLevel;
        private Image _menuXpFill;

        // Results
        private TextMeshProUGUI _resRank;
        private TextMeshProUGUI _resTitle, _resDepth, _resCoins, _resScore, _resEarned, _resLevel, _resLevelUp;
        private Image _resXpFill;
        private float _resAnim, _resXpFrom, _resXpTo;

        // Store
        private RectTransform _storeContent;
        private TextMeshProUGUI _storeCoins;
        private readonly List<GameObject> _storeCards = new List<GameObject>();
        private readonly Dictionary<string, Sprite> _ballSprites = new Dictionary<string, Sprite>();
        private Sprite _sparkSprite;

        // Settings
        private TextMeshProUGUI _tierLabel, _fpsLabel;

        // Tutorial
        private CanvasGroup _tutorial;
        private float _tutorialTimer;

        public bool TutorialVisible => _tutorial != null && _tutorial.gameObject.activeSelf;

        public void Build(GameConfig cfg, SaveData save, Action clickSound)
        {
            _cfg = cfg; _save = save;
            _kit = new UiKit(cfg) { ClickSound = clickSound };

            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.transform.SetParent(transform, false);
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();

            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 10;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = Screen.width * 1920f < Screen.height * 1080f ? 0f : 0.5f; // tall phones: never narrower than the 1080 layout

            _safe = _kit.Rect("SafeArea", cgo.transform); UiKit.Stretch(_safe);

            BuildSplash(); BuildHud(); BuildMenu(); BuildRanks(); BuildProfile(); BuildAccount(); BuildDaily(); BuildPause(); BuildResults(); BuildStore(); BuildSettings(); BuildTutorial();
            ApplySafeArea();
        }

        private void Update()
        {
            if (_safe != null && _lastSafe != Screen.safeArea) ApplySafeArea();
            TickPopup(Time.unscaledDeltaTime);
            TickPunches(Time.unscaledDeltaTime);
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                float age = ToastTime - _toastTimer;
                float pop = age < 0.26f ? Mathf.LerpUnclamped(0.25f, 1f, EaseOutBack(age / 0.26f)) : 1f + 0.04f * Mathf.Sin(age * 6f);
                float fade = Mathf.Clamp01(_toastTimer / 0.35f);
                _toastGroup.alpha = fade;
                var rt = _toastPlate;
                rt.localScale = Vector3.one * pop * Mathf.Lerp(0.92f, 1f, fade);
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(age * 26f) * 3f * Mathf.Clamp01(1f - age / 0.4f));
                rt.anchoredPosition = new Vector2(0, 470f + Mathf.Clamp01(age / 1.2f) * 40f);
            }
            else if (_toastGroup != null && _toastGroup.alpha > 0f) _toastGroup.alpha = 0f;
            if (Current == "Results" && _resAnim < 1f)
            {
                _resAnim = Mathf.Min(1f, _resAnim + Time.unscaledDeltaTime / 1.1f);
                float e = 1f - Mathf.Pow(1f - _resAnim, 3f);
                _resXpFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(_resXpFrom, _resXpTo, e), 1f);
            }
            if (_tutorial != null && _tutorial.gameObject.activeSelf)
            {
                _tutorialTimer += Time.unscaledDeltaTime;
                var hand = _tutorial.transform.Find("Hand");
                if (hand != null) ((RectTransform)hand).anchoredPosition = new Vector2(Mathf.Sin(_tutorialTimer * 2.4f) * 190f, -200f);
            }
        }

        private void ApplySafeArea()
        {
            _lastSafe = Screen.safeArea;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            _safe.anchorMin = new Vector2(_lastSafe.xMin / w, _lastSafe.yMin / h);
            _safe.anchorMax = new Vector2(_lastSafe.xMax / w, _lastSafe.yMax / h);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------ screens

        /// <summary>Shows one screen. "Pause" keeps the HUD visible underneath.</summary>
        public void Show(string screen)
        {
            Current = screen;
            if (PopupVisible) { if (_stageShown) { Stage?.Hide(); _stageShown = false; } _popupRoot.gameObject.SetActive(false); _popupAge = -1f; }
            foreach (var kv in _screens)
            {
                bool on = kv.Key == screen || (screen == "Pause" && kv.Key == "Hud");
                bool wasOn = kv.Value.gameObject.activeSelf;
                kv.Value.gameObject.SetActive(on);
                if (on && !wasOn) { kv.Value.alpha = 0f; StartCoroutine(Fade(kv.Value)); }
            }
        }

        private System.Collections.IEnumerator Fade(CanvasGroup g)
        {
            float t = 0f;
            while (t < 1f && g != null) { t += Time.unscaledDeltaTime * 6f; g.alpha = Mathf.Clamp01(t); yield return null; }
            if (g != null) g.alpha = 1f;
        }

        private RectTransform NewScreen(string name)
        {
            var r = _kit.Rect(name, _safe); UiKit.Stretch(r);
            var cg = r.gameObject.AddComponent<CanvasGroup>();
            _screens[name] = cg; r.gameObject.SetActive(false);
            return r;
        }

        private static void AddShadow(Graphic g)
        {
            var o = g.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0.1f, 0.12f, 0.3f, 0.45f); o.effectDistance = new Vector2(0, -5);
        }

        private static readonly Color Dim = new Color(0.12f, 0.15f, 0.35f, 0.45f);
        private static readonly Color Lilac = new Color(0.494f, 0.514f, 0.839f, 1f);
        private static readonly Color LilacDark = new Color(0.353f, 0.376f, 0.71f, 1f);

        private RectTransform Pill(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? color = null)
        {
            var pill = _kit.Panel(parent, name, color ?? Dim); pill.sprite = _kit.Circle;
            UiKit.Place(pill.rectTransform, anchor, anchor, pos, size);
            return pill.rectTransform;
        }

        private TextMeshProUGUI CoinCounter(Transform parent, Vector2 pos, float width, Color? bg = null)
        {
            var pill = Pill(parent, "CoinPill", new Vector2(1, 1), pos, new Vector2(width, 86), bg);
            pill.pivot = new Vector2(1, 1);
            var ic = _kit.Icon(pill, IconKind.Coin, 56, Pal.Sun);
            UiKit.Place(ic.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(22, 0), new Vector2(56, 56));
            var t = _kit.Text(pill, "0", 48, Color.white, TextAlignmentOptions.MidlineRight);
            UiKit.Place(t.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-26, 0), new Vector2(width - 110, 80));
            return t;
        }

        // -- Splash ("Built by Nexivologics")
        private void BuildSplash()
        {
            var s = NewScreen("Splash");
            var bg = _kit.Panel(s, "Bg", MaterialLibrary.Hex("#0C0E11"), false); UiKit.FullBleed(bg.rectTransform); bg.raycastTarget = true;
            // Nexivologics brand: Facet mark + wordmark (public/brand SVGs rendered to PNG), colours #FF5A1F / #ECEEF1 on #0C0E11.
            var wideTex = Resources.Load<Texture2D>("CompanyLogoWide");
            var by = _kit.Text(s, "BUILT BY", 36, new Color(0.93f, 0.94f, 0.95f, 0.6f));
            UiKit.Place(by.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(600, 50));
            if (wideTex != null)
            {
                var wide = _kit.Panel(s, "Logo", Color.white);
                wide.sprite = Sprite.Create(wideTex, new Rect(0, 0, wideTex.width, wideTex.height), new Vector2(.5f, .5f), 100f);
                wide.type = Image.Type.Simple; wide.preserveAspect = true;
                UiKit.Place(wide.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(940, 199));
            }
            else
            {
                var name = _kit.Text(s, "NEXIVOLOGICS", 90, Color.white);
                UiKit.Place(name.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(1000, 110));
            }
            var url = _kit.Text(s, "nexivologics.online", 34, new Color(1, 1, 1, 0.55f));
            UiKit.Place(url.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -90), new Vector2(900, 50));
            url.color = MaterialLibrary.Hex("#FF5A1F");
        }

        // -- HUD (reference layout: pause | depth + best + biome dots | coins; Overdrive pill; bottom boost bar + defensive badges)
        private TextMeshProUGUI _bestText, _biomeText, _odPillText, _odPct;
        private readonly Image[] _dots = new Image[5];
        private RectTransform _odPill, _odBar, _shieldBadge, _lifeBadge, _hudRoot;
        private Image _odFill, _shieldRing;
        private bool _bestAnnounced, _attractHud;
        private int _lastZone = -1, _lastBest = -1, _lastOdSecond = -1;
        private struct Floater { public TextMeshProUGUI T; public float Age; public Vector2 Origin; }
        private readonly Floater[] _floaters = new Floater[10];
        private int _nextFloater;

        private void BuildHud()
        {
            var s = NewScreen("Hud"); _hudRoot = s;
            _depthText = _kit.Text(s, "0", 168, Color.white, name: "Depth");
            UiKit.Place(_depthText.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -28), new Vector2(620, 190));
            Stylize(_depthText, Color.white, 0.2f);
            _bestText = _kit.Text(s, "", 36, new Color(0.82f, 0.9f, 1f, 0.9f), heading: false, name: "Best");
            UiKit.Place(_bestText.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -186), new Vector2(500, 46)); Stylize(_bestText, new Color(0.82f, 0.9f, 1f), 0.2f);
            _biomeText = _kit.Text(s, "", 36, Color.white, name: "Biome");
            UiKit.Place(_biomeText.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(-70, -246), new Vector2(520, 46)); Stylize(_biomeText, Color.white, 0.2f);
            _biomeText.alignment = TextAlignmentOptions.MidlineRight;
            for (int i = 0; i < _dots.Length; i++)
            {
                var d = _kit.Panel(s, "Dot" + i, Color.white); d.sprite = _kit.Disc; d.type = Image.Type.Simple;
                UiKit.Place(d.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, .5f), new Vector2(222 + i * 34, -268), new Vector2(18, 18));
                _dots[i] = d;
            }

            // Best score, biome label and dots are intentionally not shown mid-run: they competed with the depth counter.
            _bestText.gameObject.SetActive(false); _biomeText.gameObject.SetActive(false); foreach (var dd in _dots) dd.gameObject.SetActive(false);

            var pause = _kit.RoundIconButton(s, IconKind.Pause, 104, new Color(0.1f, 0.2f, 0.5f, 0.9f), new Color(0.04f, 0.09f, 0.28f, 1f), () => PauseClicked?.Invoke());
            UiKit.Place((RectTransform)pause.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -40), new Vector2(104, 104));
            ((RectTransform)pause.transform).pivot = new Vector2(0, 1);

            _coinsText = CoinCounter(s, new Vector2(-36, -52), 230, new Color(0.08f, 0.16f, 0.42f, 0.88f));

            // Overdrive pill under the biome line
            var pill = _kit.Panel(s, "OverdrivePill", MaterialLibrary.Hex("#E8433A")); pill.sprite = _kit.Circle; UiKit.Ink(pill, 3f);
            UiKit.Place(pill.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -330), new Vector2(330, 62));
            _odPillText = _kit.Text(pill.rectTransform, "OVERDRIVE 0:09", 32, Color.white); UiKit.Stretch(_odPillText.rectTransform); Stylize(_odPillText, Color.white, 0.2f);
            _odPill = pill.rectTransform; _odPill.gameObject.SetActive(false);

            // bottom-left Overdrive meter
            var bar = _kit.Panel(s, "OdBar", new Color(0.06f, 0.12f, 0.34f, 0.88f)); bar.sprite = _kit.Circle; UiKit.Ink(bar, 3f);
            UiKit.Place(bar.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 48), new Vector2(640, 76));
            var bolt = _kit.Icon(bar.rectTransform, IconKind.Bolt, 46, Pal.Orange);
            UiKit.Place(bolt.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(18, 0), new Vector2(46, 46));
            var track = _kit.Panel(bar.rectTransform, "Track", new Color(1, 1, 1, 0.16f)); track.sprite = _kit.Circle;
            UiKit.Place(track.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(78, 0), new Vector2(400, 20));
            _odFill = _kit.Panel(track.rectTransform, "Fill", Pal.Orange); _odFill.sprite = _kit.Circle; UiKit.Stretch(_odFill.rectTransform);
            _odPct = _kit.Text(bar.rectTransform, "100%", 34, Color.white, TextAlignmentOptions.MidlineRight);
            UiKit.Place(_odPct.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-22, 0), new Vector2(130, 60));
            _odBar = bar.rectTransform; _odBar.gameObject.SetActive(false);

            // bottom-right badges: shield (with remaining-time ring) and the held Second Chance heart
            _shieldBadge = MakeBadge(s, "ShieldBadge", IconKind.Shield, Pal.Teal, new Vector2(-36, 40), out _shieldRing);
            _lifeBadge = MakeBadge(s, "LifeBadge", IconKind.Heart, Pal.Pink, new Vector2(-180, 40), out _);

            // toast: centered text on a dark rounded plate so it is readable on every background
            var tbg = _kit.Panel(s, "ToastPlate", new Color(0.04f, 0.09f, 0.3f, 0.86f)); tbg.sprite = _kit.Circle; UiKit.Ink(tbg, 4f);
            UiKit.Place(tbg.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 470), new Vector2(700, 150));
            _toastPlate = tbg.rectTransform; _toastGroup = tbg.gameObject.AddComponent<CanvasGroup>(); _toastGroup.blocksRaycasts = false; _toastGroup.alpha = 0f;
            _toast = _kit.Text(tbg.rectTransform, "", 80, Color.white, TextAlignmentOptions.Center, false, name: "Toast");
            UiKit.Stretch(_toast.rectTransform); _toast.textWrappingMode = TextWrappingModes.NoWrap; _toast.alignment = TextAlignmentOptions.Center;

            for (int i = 0; i < _floaters.Length; i++)
            {
                var t = _kit.Text(s, "", 54, Pal.Sun, name: "Float" + i); Stylize(t, Pal.Sun, 0.25f, true); t.gameObject.SetActive(false);
                _floaters[i].T = t;
            }
        }

        private RectTransform MakeBadge(Transform parent, string name, IconKind icon, Color color, Vector2 pos, out Image ring)
        {
            var b = _kit.Panel(parent, name, new Color(0.06f, 0.12f, 0.34f, 0.9f)); b.sprite = _kit.Disc; b.type = Image.Type.Simple; UiKit.Ink(b, 3f);
            UiKit.Place(b.rectTransform, new Vector2(1, 0), new Vector2(1, 0), pos, new Vector2(124, 124));
            ring = _kit.Panel(b.rectTransform, "Ring", color); ring.sprite = _kit.Disc; ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = (int)Image.Origin360.Top; ring.fillClockwise = false; ring.fillAmount = 1f;
            UiKit.Stretch(ring.rectTransform, 0, 0, 0, 0);
            var inner = _kit.Panel(b.rectTransform, "Inner", new Color(0.06f, 0.14f, 0.38f, 1f)); inner.sprite = _kit.Disc; inner.type = Image.Type.Simple; UiKit.Stretch(inner.rectTransform, 9, 9, 9, 9);
            var ic = _kit.Icon(b.rectTransform, icon, 62, color); UiKit.Place(ic.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(62, 62));
            b.gameObject.SetActive(false);
            return b.rectTransform;
        }

        /// <summary>Floating "+N" that rises from a screen position and fades (pooled, no allocation).</summary>
        public void FloatText(Vector2 screenPoint, string text, Color color)
        {
            if (_hudRoot == null || !_hudRoot.gameObject.activeInHierarchy) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_hudRoot, screenPoint, null, out var local);
            ref var f = ref _floaters[_nextFloater]; _nextFloater = (_nextFloater + 1) % _floaters.Length;
            f.Age = 0.0001f; f.Origin = local + new Vector2(48, 36);
            f.T.text = text; f.T.color = Color.white; f.T.rectTransform.anchorMin = f.T.rectTransform.anchorMax = new Vector2(.5f, .5f);
            f.T.rectTransform.sizeDelta = new Vector2(200, 70); f.T.gameObject.SetActive(true);
        }

        private void TickFloaters(float dt)
        {
            for (int i = 0; i < _floaters.Length; i++)
            {
                if (_floaters[i].Age <= 0f) continue;
                _floaters[i].Age += dt; float k = _floaters[i].Age / 0.7f;
                if (k >= 1f) { _floaters[i].Age = 0f; _floaters[i].T.gameObject.SetActive(false); continue; }
                float pop = 1f + 0.35f * Mathf.Sin(Mathf.Clamp01(k * 4f) * Mathf.PI);
                var c = _floaters[i].T.color; c.a = 1f - k * k; _floaters[i].T.color = c;
                var rt = _floaters[i].T.rectTransform;
                rt.anchoredPosition = _floaters[i].Origin + new Vector2(0, 110f * (1f - Mathf.Pow(1f - k, 2f)));
                rt.localScale = Vector3.one * pop;
            }
        }

        public void UpdateHud(RunController run)
        {
            int d = (int)run.Depth;
            if (d != _lastDepth) { if (d / 100 != _lastDepth / 100 && d >= 100) _depthPunch = 1f; _lastDepth = d; _depthText.text = d.ToString("N0"); if (!_bestAnnounced && _save.bestDepth > 0 && d > _save.bestDepth && !_attractHud) { _bestAnnounced = true; Toast("NEW BEST!", Pal.Sun); } }
            int best = Mathf.Max(_save.bestDepth, d);
            if (best != _lastBest) { _lastBest = best; _bestText.text = "Best " + best.ToString("N0") + " m"; }
            if (run.Coins != _lastCoins) { if (_lastCoins >= 0) _coinPunch = 1f; _lastCoins = run.Coins; _coinsText.text = run.Coins.ToString(); }
            AtmosphereModel.ZoneAt(run.Depth, out int zone, out _);
            if (zone != _lastZone)
            {
                _lastZone = zone; _biomeText.text = AtmosphereModel.Zones[zone].Name;
                for (int i = 0; i < _dots.Length; i++) _dots[i].color = i <= zone ? Color.white : new Color(1, 1, 1, 0.3f);
            }
            TickFloaters(Time.unscaledDeltaTime);
            var p = run.PowerUps;
            if (p == null) return;
            var pu = _cfg.tuning.powerUps;
            bool od = p.IsOverdrive; float odf = p.OverdriveRemaining / Mathf.Max(0.1f, pu.overdriveDuration);
            if (_odBar.gameObject.activeSelf != od) { _odBar.gameObject.SetActive(od); _lastOdSecond = -1; }
            if (od)
            {
                int sec = Mathf.CeilToInt(p.OverdriveRemaining);
                if (sec != _lastOdSecond) { _lastOdSecond = sec; _odPct.text = (sec / 60) + ":" + (sec % 60).ToString("00"); }
                _odFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(odf), 1f);
                _odBar.localScale = Vector3.one * (1f + 0.025f * Mathf.Sin(Time.unscaledTime * 8f));
            }
            bool sh = p.HasShield; if (_shieldBadge.gameObject.activeSelf != sh) _shieldBadge.gameObject.SetActive(sh);
            if (sh) _shieldRing.fillAmount = Mathf.Clamp01(p.ShieldRemaining / Mathf.Max(0.1f, pu.shieldDuration));
            bool life = p.SecondChanceHeld; if (_lifeBadge.gameObject.activeSelf != life) _lifeBadge.gameObject.SetActive(life);
            // the Second Chance badge sits next to the shield; move it to the corner when the shield is not shown
            _lifeBadge.anchoredPosition = new Vector2(sh ? -180f : -36f, 40f);
        }

        public void ResetHud()
        {
            _lastDepth = _lastCoins = _lastBest = _lastZone = -1; _bestAnnounced = false; _toastTimer = 0f; _toast.text = ""; _toastGroup.alpha = 0f;
            _odPill.gameObject.SetActive(false); _odBar.gameObject.SetActive(false); _shieldBadge.gameObject.SetActive(false); _lifeBadge.gameObject.SetActive(false);
            for (int i = 0; i < _floaters.Length; i++) { _floaters[i].Age = 0f; _floaters[i].T.gameObject.SetActive(false); }
        }

        private const float ToastTime = 1.9f;
        public void Toast(string message, Color color)
        {
            _toast.text = message; Stylize(_toast, color, 0.25f, false); _toast.fontStyle = FontStyles.Bold;
            _toast.fontSize = 80f; _toast.ForceMeshUpdate();
            if (_toast.preferredWidth > 860f) { _toast.fontSize = 80f * 860f / _toast.preferredWidth; _toast.ForceMeshUpdate(); }
            float w = Mathf.Clamp(_toast.preferredWidth + 130f, 420f, 1000f);
            _toastPlate.sizeDelta = new Vector2(w, 150f);
            _toastGroup.alpha = 1f; _toastTimer = ToastTime;
        }

        // small "punch" scale animations for HUD counters
        private float _depthPunch, _coinPunch;
        private void TickPunches(float dt)
        {
            if (_depthText == null) return;
            _depthPunch = Mathf.MoveTowards(_depthPunch, 0f, dt * 2.5f); _coinPunch = Mathf.MoveTowards(_coinPunch, 0f, dt * 4f);
            _depthText.rectTransform.localScale = Vector3.one * (1f + 0.22f * Mathf.Sin(_depthPunch * Mathf.PI));
            _coinsText.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(_coinPunch * Mathf.PI));
        }

        // -- Menu
        private void BuildMenu()
        {
            var s = NewScreen("Menu");
            // Game logo (Resources/GameTitle.png); falls back to plain text if missing.
            var titleTex = Resources.Load<Texture2D>("GameTitle");
            if (titleTex != null)
            {
                var logo = _kit.Panel(s, "Title", Color.white);
                logo.sprite = Sprite.Create(titleTex, new Rect(0, 0, titleTex.width, titleTex.height), new Vector2(.5f, .5f), 100f);
                logo.type = Image.Type.Simple; logo.preserveAspect = true;
                UiKit.Place(logo.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -250), new Vector2(1000, 190));
            }
            else
            {
                var title = _kit.Text(s, "FALLABALL", 150, Color.white, name: "Title");
                UiKit.Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -250), new Vector2(1060, 190)); AddShadow(title);
            }
            var sub = _kit.Text(s, "ENDLESS DROP", 56, Pal.Sun, name: "Subtitle");
            UiKit.Place(sub.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0, -420), new Vector2(800, 80)); AddShadow(sub);

            var lvl = Pill(s, "LevelPill", new Vector2(0, 1), new Vector2(36, -40), new Vector2(400, 86));
            lvl.pivot = new Vector2(0, 1);
            _menuLevel = _kit.Text(lvl, "LV 1", 40, Color.white, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(_menuLevel.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(26, 0), new Vector2(150, 60));
            var bar = _kit.Panel(lvl, "XpBar", new Color(1, 1, 1, 0.2f)); bar.sprite = _kit.Circle;
            UiKit.Place(bar.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-26, 0), new Vector2(190, 22));
            _menuXpFill = _kit.Panel(bar.rectTransform, "Fill", Pal.Teal); _menuXpFill.sprite = _kit.Circle; UiKit.Stretch(_menuXpFill.rectTransform);

            _menuCoins = CoinCounter(s, new Vector2(-36, -40), 260);

            _menuBest = _kit.Text(s, "BEST 0 m", 54, Color.white, name: "Best"); AddShadow(_menuBest);
            UiKit.Place(_menuBest.rectTransform, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0, 560), new Vector2(900, 80));

            var play = _kit.Button(s, "PLAY", new Vector2(560, 170), Pal.Coral, Pal.CoralDark, Color.white, () => PlayClicked?.Invoke(), 84, IconKind.Play);
            UiKit.Place((RectTransform)play.transform, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0, 340), new Vector2(560, 170));

            MenuButton(s, "BALLS", IconKind.Store, Pal.Teal, Pal.TealDark, -345, () => StoreClicked?.Invoke());
            MenuButton(s, "RANKS", IconKind.Trophy, Pal.Orange, MaterialLibrary.Hex("#D9741A"), -115, () => RanksClicked?.Invoke());
            _dailyBadge = MenuButton(s, "DAILY", IconKind.Star, Pal.Pink, MaterialLibrary.Hex("#B53E7B"), 115, () => DailyClicked?.Invoke());
            MenuButton(s, "SETTINGS", IconKind.Gear, Lilac, LilacDark, 345, () => SettingsClicked?.Invoke());
            var lvlBtn = lvl.gameObject.AddComponent<PressableButton>(); lvl.GetComponent<Image>().raycastTarget = true;
            lvlBtn.OnClick = () => ProfileClicked?.Invoke(); lvlBtn.OnClickSound = () => _kit.ClickSound?.Invoke();
            var brand = _kit.Text(s, "A NEXIVOLOGICS GAME  ·  v" + Application.version, 26, new Color(1f, 1f, 1f, 0.7f), name: "Brand");
            UiKit.Place(brand.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(700, 36));
            _menuRank = _kit.Text(s, "", 36, Color.white, TextAlignmentOptions.MidlineLeft, name: "RankName");
            UiKit.Place(_menuRank.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(46, -138), new Vector2(500, 50)); AddShadow(_menuRank);
        }

        private Image _dailyBadge;
        private TextMeshProUGUI _menuRank;

        private Image MenuButton(RectTransform parent, string label, IconKind icon, Color face, Color shadow, float x, Action click)
        {
            var b = _kit.Button(parent, "", new Vector2(160, 160), face, shadow, Color.white, click, 40, icon);
            UiKit.Place((RectTransform)b.transform, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(x, 130), new Vector2(160, 160));
            var t = _kit.Text(parent, label, 30, Color.white, name: label + "Label"); AddShadow(t);
            UiKit.Place(t.rectTransform, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(x, 70), new Vector2(220, 44));
            var dot = _kit.Panel(b.transform, "Badge", Pal.Coral); dot.sprite = _kit.Disc; dot.type = Image.Type.Simple;
            UiKit.Place(dot.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(6, 6), new Vector2(40, 40));
            dot.gameObject.SetActive(false);
            return dot;
        }

        public void SetDailyBadge(bool on) { if (_dailyBadge != null) _dailyBadge.gameObject.SetActive(on); }

        public void RefreshMenu(ProgressionService progression)
        {
            _menuBest.text = "BEST  " + _save.bestDepth.ToString("N0") + " m";
            _menuCoins.text = _save.coins.ToString("N0");
            _menuLevel.text = "LV " + _save.level;
            _menuRank.text = Ranks.NameOf(_save.bestScore).ToUpper() + "  ·  " + _save.playerName;
            int need = progression.XpForLevel(_save.level);
            _menuXpFill.rectTransform.anchorMax = new Vector2(need > 0 ? Mathf.Clamp01((float)_save.xpIntoLevel / need) : 1f, 1f);
        }

        // -- Pause
        private void BuildPause()
        {
            var s = NewScreen("Pause");
            var scrim = _kit.Panel(s, "Scrim", Pal.Scrim, false); UiKit.FullBleed(scrim.rectTransform); scrim.raycastTarget = true;
            var panel = _kit.Panel(s, "Panel", new Color(0.07f, 0.14f, 0.38f, 0.96f)); UiKit.Ink(panel, 4f);
            UiKit.Place(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(820, 900));
            var t = _kit.Text(panel.rectTransform, "PAUSED", 100, Color.white);
            UiKit.Place(t.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(700, 130));
            var resume = _kit.Button(panel.rectTransform, "RESUME", new Vector2(600, 150), Pal.Coral, Pal.CoralDark, Color.white, () => ResumeClicked?.Invoke(), 64, IconKind.Play);
            UiKit.Place((RectTransform)resume.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 90), new Vector2(600, 150));
            var restart = _kit.Button(panel.rectTransform, "RESTART", new Vector2(600, 130), Pal.Teal, Pal.TealDark, Color.white, () => RestartClicked?.Invoke(), 54, IconKind.Restart);
            UiKit.Place((RectTransform)restart.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -90), new Vector2(600, 130));
            var home = _kit.Button(panel.rectTransform, "MENU", new Vector2(600, 130), Lilac, LilacDark, Color.white, () => HomeClicked?.Invoke(), 54, IconKind.Home);
            UiKit.Place((RectTransform)home.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -260), new Vector2(600, 130));
        }

        // -- Results
        private void BuildResults()
        {
            var s = NewScreen("Results");
            var scrim = _kit.Panel(s, "Scrim", Pal.Scrim, false); UiKit.FullBleed(scrim.rectTransform); scrim.raycastTarget = true;
            var panel = _kit.Panel(s, "Panel", new Color(0.07f, 0.14f, 0.38f, 0.96f)); UiKit.Ink(panel, 4f);
            UiKit.Place(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(900, 1260));
            _resTitle = _kit.Text(panel.rectTransform, "GAME OVER", 88, Color.white);
            UiKit.Place(_resTitle.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(820, 120));
            _resDepth = _kit.Text(panel.rectTransform, "0", 230, Pal.Coral);
            UiKit.Place(_resDepth.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -270), new Vector2(820, 240));
            var meters = _kit.Text(panel.rectTransform, "METERS", 46, new Color(0.7f, 0.8f, 1f));
            UiKit.Place(meters.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -470), new Vector2(500, 60));

            _resCoins = RowText(panel.rectTransform, "Coins collected", -520);
            _resScore = RowText(panel.rectTransform, "Score", -600);
            _resEarned = RowText(panel.rectTransform, "Coins earned", -680);

            _resLevel = _kit.Text(panel.rectTransform, "LEVEL 1", 44, Color.white, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(_resLevel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -790), new Vector2(400, 60));
            var bar = _kit.Panel(panel.rectTransform, "XpBar", new Color(0.35f, 0.38f, 0.65f, 0.2f)); bar.sprite = _kit.Circle;
            UiKit.Place(bar.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -870), new Vector2(760, 36));
            _resXpFill = _kit.Panel(bar.rectTransform, "Fill", Pal.Teal); _resXpFill.sprite = _kit.Circle; UiKit.Stretch(_resXpFill.rectTransform);
            _resRank = _kit.Text(panel.rectTransform, "", 40, new Color(0.7f, 0.8f, 1f));
            UiKit.Place(_resRank.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -1000), new Vector2(820, 60));
            _resLevelUp = _kit.Text(panel.rectTransform, "LEVEL UP!", 56, Pal.Orange);
            UiKit.Place(_resLevelUp.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -935), new Vector2(820, 80));

            var again = _kit.Button(panel.rectTransform, "AGAIN", new Vector2(440, 140), Pal.Coral, Pal.CoralDark, Color.white, () => RestartClicked?.Invoke(), 56, IconKind.Restart);
            UiKit.Place((RectTransform)again.transform, new Vector2(.5f, 0), new Vector2(.5f, 0.5f), new Vector2(-190, 95), new Vector2(440, 140));
            var home = _kit.Button(panel.rectTransform, "", new Vector2(140, 140), Lilac, LilacDark, Color.white, () => HomeClicked?.Invoke(), 40, IconKind.Home);
            UiKit.Place((RectTransform)home.transform, new Vector2(.5f, 0), new Vector2(.5f, 0.5f), new Vector2(120, 95), new Vector2(140, 140));
            var store = _kit.Button(panel.rectTransform, "", new Vector2(140, 140), Pal.Teal, Pal.TealDark, Color.white, () => StoreClicked?.Invoke(), 40, IconKind.Store);
            UiKit.Place((RectTransform)store.transform, new Vector2(.5f, 0), new Vector2(.5f, 0.5f), new Vector2(290, 95), new Vector2(140, 140));
        }

        private TextMeshProUGUI RowText(Transform parent, string label, float y)
        {
            var l = _kit.Text(parent, label, 42, new Color(0.7f, 0.8f, 1f), TextAlignmentOptions.MidlineLeft, false);
            UiKit.Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, y), new Vector2(480, 60));
            var v = _kit.Text(parent, "0", 48, Color.white, TextAlignmentOptions.MidlineRight);
            UiKit.Place(v.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, y), new Vector2(300, 60));
            return v;
        }

        public void SetResultsRank(string text, Color color) { _resRank.text = text; _resRank.color = color; }

        public void ShowResults(RunResult r, LevelProgress progress, float xpFractionBefore)
        {
            bool record = r.NewBestDepth && r.PreviousBestDepth > 0;
            _resTitle.text = record ? "NEW BEST!" : "GAME OVER";
            _resTitle.color = record ? Pal.Coral : Color.white;
            _resDepth.text = r.DepthMeters.ToString("N0");
            _resCoins.text = r.CoinsCollected.ToString();
            _resScore.text = r.Score.ToString("N0");
            _resEarned.text = "+" + r.CoinsEarned;
            _resLevel.text = "LEVEL " + progress.Level;
            _resLevelUp.gameObject.SetActive(progress.LevelsGained > 0);
            if (progress.LevelsGained > 0) _resLevelUp.text = "LEVEL UP!  +" + progress.RewardCoins + " coins";
            _resXpFrom = progress.LevelsGained > 0 ? 0f : xpFractionBefore;
            _resXpTo = progress.Fraction; _resAnim = 0f;
            _resXpFill.rectTransform.anchorMax = new Vector2(_resXpFrom, 1f);
            Show("Results");
        }

        // -- Store
        private void BuildStore()
        {
            var s = NewScreen("Store");
            var bg = _kit.Panel(s, "Bg", new Color(0.93f, 0.92f, 1f, 0.97f), false); UiKit.FullBleed(bg.rectTransform); bg.raycastTarget = true;
            var title = _kit.Text(s, "BALL STORE", 60, Pal.Ink);
            UiKit.Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(800, 120));
            var back = _kit.RoundIconButton(s, IconKind.Back, 110, Lilac, LilacDark, () => BackClicked?.Invoke());
            UiKit.Place((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -50), new Vector2(110, 110));
            ((RectTransform)back.transform).pivot = new Vector2(0, 1);
            _storeCoins = CoinCounter(s, new Vector2(-36, -62), 260, new Color(0.12f, 0.15f, 0.35f, 0.9f));

            var scrollRoot = _kit.Rect("Scroll", s); UiKit.Stretch(scrollRoot, 30, 30, 30, 230);
            var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = _kit.Rect("Viewport", scrollRoot); UiKit.Stretch(viewport);
            var vimg = viewport.gameObject.AddComponent<Image>(); vimg.color = new Color(1, 1, 1, 0.01f);
            viewport.gameObject.AddComponent<RectMask2D>();
            _storeContent = _kit.Rect("Content", viewport);
            _storeContent.anchorMin = new Vector2(0, 1); _storeContent.anchorMax = new Vector2(1, 1); _storeContent.pivot = new Vector2(.5f, 1);
            _storeContent.sizeDelta = Vector2.zero;
            var grid = _storeContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(480, 520); grid.spacing = new Vector2(30, 30); grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter; grid.padding = new RectOffset(0, 0, 10, 40);
            _storeContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = _storeContent; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
        }

        public void RefreshStore(Func<BallDefinition, (string label, bool enabled, Color color)> state)
        {
            _storeCoins.text = _save.coins.ToString("N0");
            foreach (var c in _storeCards) Destroy(c);
            _storeCards.Clear();
            foreach (var def in _cfg.balls)
            {
                var card = _kit.Panel(_storeContent, "Card_" + def.id, Color.white);
                UiKit.Ink(card, 4f);
                _storeCards.Add(card.gameObject);
                var rc = RarityColor(def.rarity);
                var strip = _kit.Panel(card.rectTransform, "Rarity", rc); strip.sprite = _kit.Circle;
                UiKit.Place(strip.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(150, 14));
                var backdrop = _kit.Panel(card.rectTransform, "Backdrop", new Color(rc.r, rc.g, rc.b, 0.22f)); backdrop.sprite = _kit.Disc; backdrop.type = Image.Type.Simple;
                UiKit.Place(backdrop.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(290, 290));
                var shadow = _kit.Panel(card.rectTransform, "Shadow", new Color(0.1f, 0.12f, 0.33f, 0.18f)); shadow.sprite = _kit.Disc; shadow.type = Image.Type.Simple;
                UiKit.Place(shadow.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -268), new Vector2(150, 22));

                if (!_ballSprites.TryGetValue(def.id, out var ballSprite)) { ballSprite = ProceduralTextures.ToSprite(ProceduralTextures.BallSprite(def, 220)); _ballSprites[def.id] = ballSprite; }
                var fxRoot = _kit.Rect("Fx", card.rectTransform);
                UiKit.Place(fxRoot, new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(10, 10));
                var ballImg = _kit.Panel(fxRoot, "Ball", Color.white, false); ballImg.sprite = ballSprite; ballImg.type = Image.Type.Simple; ballImg.preserveAspect = true;
                UiKit.Place(ballImg.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(210, 210));
                AddRing(fxRoot, def, 210f);
                if (_sparkSprite == null) _sparkSprite = ProceduralTextures.ToSprite(ProceduralTextures.Sparkle());
                var fx = fxRoot.gameObject.AddComponent<UiBallFx>();
                fx.Setup(ballImg.rectTransform, def.effect, _kit.Disc, _sparkSprite, 105f, def.trailColor, _storeCards.Count, def.accentColor);
                if (def.effect2 != BallEffect.None) fxRoot.gameObject.AddComponent<UiBallFx>().Setup(ballImg.rectTransform, def.effect2, _kit.Disc, _sparkSprite, 105f, def.trailColor, _storeCards.Count + 50, def.accentColor, false);

                var name = _kit.Text(card.rectTransform, def.displayName, 42, Pal.Ink);
                UiKit.Place(name.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -300), new Vector2(440, 52));
                var cap = _kit.Text(card.rectTransform, def.rarity == Rarity.Common || string.IsNullOrEmpty(def.trailName) ? def.rarity.ToString() : def.rarity + " · " + def.trailName, 26, new Color(0.35f, 0.38f, 0.6f), heading: false);
                UiKit.Place(cap.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -350), new Vector2(460, 34));
                var (label, enabled, color) = state(def);
                var btn = _kit.Button(card.rectTransform, label, new Vector2(400, 96), color, color * 0.75f, Color.white, () => BallActionClicked?.Invoke(def), 38);
                btn.Interactable = enabled;
                UiKit.Place((RectTransform)btn.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 28), new Vector2(400, 96));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_storeContent);
        }

        private Sprite _ringSprite, _discSprite;
        /// <summary>Ring / accretion disc for card previews: a flattened ring behind the ball plus its front half clipped by a mask, so it appears to wrap around the ball.</summary>
        private void AddRing(RectTransform root, BallDefinition def, float ballSize)
        {
            if (def.accessory != BallAccessory.Ring && def.accessory != BallAccessory.Disc) return;
            bool disc = def.accessory == BallAccessory.Disc;
            Sprite sp = disc ? (_discSprite ??= ProceduralTextures.ToSprite(ProceduralTextures.PlanetRing(true))) : (_ringSprite ??= ProceduralTextures.ToSprite(ProceduralTextures.PlanetRing(false)));
            float w = ballSize * (disc ? 1.9f : 2.1f), h = w * 0.3f;
            Color tint = disc ? def.accentColor * 1.2f : Color.Lerp(def.accentColor, Color.white, 0.2f); tint.a = 1f;
            Image Make(Transform parent, string n) { var im = _kit.Panel(parent, n, tint, false); im.sprite = sp; im.type = Image.Type.Simple; im.raycastTarget = false; return im; }
            var back = Make(root, "RingBack"); UiKit.Place(back.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(w, w)); back.rectTransform.localScale = new Vector3(1f, 0.3f, 1f);
            back.rectTransform.SetAsFirstSibling();
            var mask = _kit.Rect("RingFrontMask", root); UiKit.Place(mask, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -h * 0.25f), new Vector2(w, h * 0.5f));
            mask.gameObject.AddComponent<RectMask2D>();
            var front = Make(mask, "RingFront"); UiKit.Place(front.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, h * 0.25f), new Vector2(w, w)); front.rectTransform.localScale = new Vector3(1f, 0.3f, 1f);
        }

        public static Color RarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Rare: return MaterialLibrary.Hex("#4FA3FF");
                case Rarity.Epic: return MaterialLibrary.Hex("#B36BFF");
                case Rarity.Legendary: return MaterialLibrary.Hex("#FFB02E");
                case Rarity.Mythic: return MaterialLibrary.Hex("#FF5A8A");
            }
            return MaterialLibrary.Hex("#A5ABD6");
        }

        // -- Settings
        private void BuildSettings()
        {
            var s = NewScreen("Settings");
            var bg = _kit.Panel(s, "Bg", new Color(0.93f, 0.92f, 1f, 0.97f), false); UiKit.FullBleed(bg.rectTransform); bg.raycastTarget = true;
            var title = _kit.Text(s, "SETTINGS", 90, Pal.Ink);
            UiKit.Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(800, 120));
            var back = _kit.RoundIconButton(s, IconKind.Back, 110, Lilac, LilacDark, () => BackClicked?.Invoke());
            UiKit.Place((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -50), new Vector2(110, 110));
            ((RectTransform)back.transform).pivot = new Vector2(0, 1);

            var st = _save.settings;
            float y = -230;
            SettingRow(s, "Music", ref y, p => (RectTransform)_kit.Slider(p, "Music", st.musicVolume, v => { st.musicVolume = v; SettingsChanged?.Invoke(); }, Pal.Teal).transform);
            SettingRow(s, "Sound effects", ref y, p => (RectTransform)_kit.Slider(p, "Sfx", st.sfxVolume, v => { st.sfxVolume = v; SettingsChanged?.Invoke(); }, Pal.Teal).transform);
            SettingRow(s, "Voice announcer", ref y, p => (RectTransform)_kit.Toggle(p, "Voice", st.voiceOvers, v => { st.voiceOvers = v; SettingsChanged?.Invoke(); }).transform);
            SettingRow(s, "Sensitivity", ref y, p => (RectTransform)_kit.Slider(p, "Sens", Mathf.InverseLerp(0.5f, 1.5f, st.sensitivity), v => { st.sensitivity = Mathf.Lerp(0.5f, 1.5f, v); SettingsChanged?.Invoke(); }, Pal.Coral).transform);
            SettingRow(s, "Vibration", ref y, p => (RectTransform)_kit.Toggle(p, "Haptics", st.haptics, v => { st.haptics = v; SettingsChanged?.Invoke(); }).transform);
            SettingRow(s, "Reduce effects", ref y, p => (RectTransform)_kit.Toggle(p, "ReduceFx", st.reduceEffects, v => { st.reduceEffects = v; SettingsChanged?.Invoke(); }).transform);
            SettingRow(s, "Reduce screen shake", ref y, p => (RectTransform)_kit.Toggle(p, "ReduceShake", st.reduceShake, v => { st.reduceShake = v; SettingsChanged?.Invoke(); }).transform);
            SettingRow(s, "Notifications", ref y, p => (RectTransform)_kit.Toggle(p, "Notify", st.notifications, v => { st.notifications = v; SettingsChanged?.Invoke(); if (v) NotificationsEnabled?.Invoke(); }).transform);
            SettingRow(s, "Graphics quality", ref y, p =>
            {
                var b = _kit.Button(p, TierName(st.graphicsTier), new Vector2(260, 90), Pal.Teal, Pal.TealDark, Color.white, null, 40);
                _tierLabel = b.GetComponentInChildren<TextMeshProUGUI>();
                b.OnClick = () => { st.graphicsTier = (st.graphicsTier + 1) % 3; _tierLabel.text = TierName(st.graphicsTier); SettingsChanged?.Invoke(); };
                return (RectTransform)b.transform;
            });
            SettingRow(s, "Frame rate", ref y, p =>
            {
                var b = _kit.Button(p, st.targetFps + " FPS", new Vector2(260, 90), Pal.Teal, Pal.TealDark, Color.white, null, 40);
                _fpsLabel = b.GetComponentInChildren<TextMeshProUGUI>();
                b.OnClick = () => { st.targetFps = st.targetFps == 60 ? 30 : 60; _fpsLabel.text = st.targetFps + " FPS"; SettingsChanged?.Invoke(); };
                return (RectTransform)b.transform;
            });
            var info = _kit.Text(s, "Version " + Application.version, 34, Pal.InkSoft, TextAlignmentOptions.Center, false);
            UiKit.Place(info.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 90), new Vector2(980, 60));
        }

        private static string TierName(int t) => t == 0 ? "AUTO" : t == 1 ? "LOW" : "HIGH";

        private void SettingRow(RectTransform parent, string label, ref float y, Func<Transform, RectTransform> make)
        {
            var row = _kit.Panel(parent, "Row_" + label, Color.white);
            UiKit.Place(row.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 65), new Vector2(980, 130));
            var t = _kit.Text(row.rectTransform, label, 42, Pal.Ink, TextAlignmentOptions.MidlineLeft, false);
            UiKit.Place(t.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(40, 0), new Vector2(430, 80));
            var control = make(row.rectTransform);
            var size = control.sizeDelta;
            UiKit.Place(control, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-40, 0), size);
            control.pivot = new Vector2(1, .5f);
            y -= 150;
        }

        // -- Tutorial
        private void BuildTutorial()
        {
            var s = _kit.Rect("Tutorial", _safe); UiKit.Stretch(s);
            _tutorial = s.gameObject.AddComponent<CanvasGroup>(); _tutorial.blocksRaycasts = false; _tutorial.interactable = false;
            var t = _kit.Text(s, "DRAG TO STEER", 76, Color.white);
            UiKit.Place(t.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -420), new Vector2(1000, 110)); AddShadow(t);
            var t2 = _kit.Text(s, "Slip through the gaps. Grab coins.", 46, new Color(1, 1, 1, 0.92f), TextAlignmentOptions.Center, false);
            UiKit.Place(t2.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -520), new Vector2(1000, 70)); AddShadow(t2);
            var hand = _kit.Panel(s, "Hand", new Color(1, 1, 1, 0.7f)); hand.sprite = _kit.Circle;
            UiKit.Place(hand.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -200), new Vector2(120, 120));
            s.gameObject.SetActive(false);
        }

        public void ShowTutorial(bool on) { _tutorial.gameObject.SetActive(on); _tutorialTimer = 0f; }
    }
}
