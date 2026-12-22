using System;
using Fallaball.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fallaball.Game
{
    /// <summary>Content of a modal pop-up (purchase confirmation, unlock celebration, reward info, locked-item hints).</summary>
    public sealed class PopupSpec
    {
        public string Title = "", Body = "", Badge = "";
        public BallDefinition Ball;            // big animated preview (optional)
        public BallDefinition[] Row;           // small preview row, e.g. season reward balls (optional)
        public Color Accent = Pal.Teal;
        public string PrimaryLabel = "OK"; public Action Primary;
        public string SecondaryLabel; public Action Secondary;
        public bool Celebrate;                 // burst of sparkles behind the ball
    }

    /// <summary>Modal pop-up system and game-style animated text helpers.</summary>
    public sealed partial class UiManager
    {
        private RectTransform _popupRoot, _popupCard;
        private CanvasGroup _popupGroup;
        private float _popupAge = -1f;
        private bool _popupClosing;

        public BallPreviewStage Stage; private bool _stageShown;
        public bool PopupVisible => _popupRoot != null && _popupRoot.gameObject.activeSelf;

        /// <summary>Game-friendly text: thick dark outline, vertical colour gradient and bold italics. Cheap (one material instance per label).</summary>
        public static void Stylize(TextMeshProUGUI t, Color fill, float outline = 0.22f, bool italic = false)
        {
            var top = Color.Lerp(fill, Color.white, 0.55f);
            t.enableVertexGradient = true; t.colorGradient = new VertexGradient(top, top, fill, fill); t.color = Color.white;
            if (italic) t.fontStyle |= FontStyles.Italic;
            // TextMeshPro only has a material once the label is enabled; HUD labels are built under hidden screens, so apply the outline on enable.
            if (t.isActiveAndEnabled) ApplyOutline(t, outline);
            else { var a = t.GetComponent<OutlineOnEnable>() ?? t.gameObject.AddComponent<OutlineOnEnable>(); a.Width = outline; }
        }

        private static void ApplyOutline(TextMeshProUGUI t, float width)
        {
            t.outlineWidth = width; t.outlineColor = new Color32(22, 28, 82, 255);
        }

        private sealed class OutlineOnEnable : MonoBehaviour
        {
            public float Width;
            private void OnEnable() { var t = GetComponent<TextMeshProUGUI>(); if (t != null) { ApplyOutline(t, Width); Destroy(this); } }
        }

        private static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; x -= 1f; return 1f + c3 * x * x * x + c1 * x * x; }

        private Sprite BallSprite(BallDefinition def)
        {
            if (!_ballSprites.TryGetValue(def.id, out var sp)) { sp = ProceduralTextures.ToSprite(ProceduralTextures.BallSprite(def, 220)); _ballSprites[def.id] = sp; }
            return sp;
        }

        public void ShowPopup(PopupSpec spec)
        {
            if (_popupRoot == null)
            {
                _popupRoot = _kit.Rect("Popup", _safe); UiKit.Stretch(_popupRoot);
                _popupGroup = _popupRoot.gameObject.AddComponent<CanvasGroup>();
            }
            if (_stageShown) { Stage?.Hide(); _stageShown = false; }
            for (int i = _popupRoot.childCount - 1; i >= 0; i--) Destroy(_popupRoot.GetChild(i).gameObject);
            _popupRoot.SetAsLastSibling(); _popupRoot.gameObject.SetActive(true);
            _popupAge = 0f; _popupClosing = false; _popupGroup.alpha = 0f;

            var scrim = _kit.Panel(_popupRoot, "Scrim", new Color(0.03f, 0.06f, 0.2f, 0.72f), false); UiKit.FullBleed(scrim.rectTransform); scrim.raycastTarget = true;
            float h = 900f;
            var card = _kit.Panel(_popupRoot, "Card", new Color(0.08f, 0.15f, 0.4f, 0.98f)); UiKit.Ink(card, 4.5f);
            UiKit.Place(card.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, h));
            _popupCard = card.rectTransform;
            var strip = _kit.Panel(card.rectTransform, "Accent", spec.Accent); strip.sprite = _kit.Circle;
            UiKit.Place(strip.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -6), new Vector2(240, 16));

            float y = -70f;
            if (!string.IsNullOrEmpty(spec.Badge))
            {
                var b = _kit.Panel(card.rectTransform, "Badge", spec.Accent); b.sprite = _kit.Circle; UiKit.Ink(b, 3f);
                UiKit.Place(b.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(360, 56));
                var bt = _kit.Text(b.rectTransform, spec.Badge, 32, Color.white); UiKit.Stretch(bt.rectTransform); Stylize(bt, Color.white, 0.2f);
                y = -118f;
            }
            var title = _kit.Text(card.rectTransform, spec.Title, 78, Color.white, name: "Title"); Stylize(title, Color.white, 0.24f, true);
            UiKit.Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 10), new Vector2(840, 110));
            y -= 130f;

            if (spec.Ball != null)
            {
                var fx = _kit.Rect("Fx", card.rectTransform);
                UiKit.Place(fx, new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, y - 140), new Vector2(10, 10));
                var halo = _kit.Panel(fx, "Halo", new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, 0.25f)); halo.sprite = _kit.Disc; halo.type = Image.Type.Simple;
                UiKit.Place(halo.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(330, 330));
                var ball = _kit.Panel(fx, "Ball", Color.white, false); ball.sprite = BallSprite(spec.Ball); ball.type = Image.Type.Simple; ball.preserveAspect = true;
                UiKit.Place(ball.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(240, 240));
                if (Stage != null)
                {   // real 3D ball (same material, ring and glow as gameplay) that can be dragged to spin
                    Stage.Show(spec.Ball); _stageShown = true;
                    var raw = new GameObject("Preview3D", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    raw.transform.SetParent(fx, false); raw.texture = Stage.Texture; raw.raycastTarget = true;
                    UiKit.Place(raw.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(330, 330));
                    raw.gameObject.AddComponent<PreviewDrag>().Stage = Stage;
                    ball.gameObject.SetActive(false);
                }
                if (_sparkSprite == null) _sparkSprite = ProceduralTextures.ToSprite(ProceduralTextures.Sparkle());
                var effect = spec.Celebrate && spec.Ball.effect == BallEffect.None ? BallEffect.Stars : spec.Ball.effect;
                fx.gameObject.AddComponent<UiBallFx>().Setup(ball.rectTransform, spec.Celebrate ? BallEffect.Explosive : effect, _kit.Disc, _sparkSprite, 120f, spec.Celebrate ? spec.Accent : spec.Ball.trailColor, 3, spec.Ball.accentColor, false);
                if (!spec.Celebrate && spec.Ball.effect2 != BallEffect.None) fx.gameObject.AddComponent<UiBallFx>().Setup(ball.rectTransform, spec.Ball.effect2, _kit.Disc, _sparkSprite, 120f, spec.Ball.trailColor, 8, spec.Ball.accentColor, false);
                y -= 310f;
            }
            if (spec.Row != null)
            {
                int n = spec.Row.Length; float step = 190f, x0 = -(n - 1) * step * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    var ic = _kit.Panel(card.rectTransform, "R" + i, Color.white, false); ic.sprite = BallSprite(spec.Row[i]); ic.type = Image.Type.Simple; ic.preserveAspect = true;
                    UiKit.Place(ic.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(x0 + i * step, y), new Vector2(130, 130));
                }
                y -= 170f;
            }
            if (!string.IsNullOrEmpty(spec.Body))
            {
                var body = _kit.Text(card.rectTransform, spec.Body, 36, new Color(0.88f, 0.93f, 1f), TextAlignmentOptions.Top, false);
                body.textWrappingMode = TextWrappingModes.Normal; body.richText = true;
                int lines = 0;
                foreach (var seg in System.Text.RegularExpressions.Regex.Replace(spec.Body, "<[^>]+>", "").Split('\n')) lines += Mathf.Max(1, Mathf.CeilToInt(seg.Length / 34f));
                float bodyH = lines * 46f + 10f;
                UiKit.Place(body.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y), new Vector2(780, bodyH));
                y -= bodyH;
            }
            // size the card to its content: header + body + button row
            h = -y + 128f + 50f + 44f;
            card.rectTransform.sizeDelta = new Vector2(900, h);
            bool two = !string.IsNullOrEmpty(spec.SecondaryLabel);
            var primary = _kit.Button(card.rectTransform, spec.PrimaryLabel, new Vector2(two ? 400 : 560, 128), spec.Accent, spec.Accent * 0.7f, Color.white, () => ClosePopup(spec.Primary), 52);
            UiKit.Place((RectTransform)primary.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(two ? 190 : 0, 50), new Vector2(two ? 400 : 560, 128));
            Stylize(primary.GetComponentInChildren<TextMeshProUGUI>(), Color.white, 0.2f);
            if (two)
            {
                var sec = _kit.Button(card.rectTransform, spec.SecondaryLabel, new Vector2(300, 128), Lilac, LilacDark, Color.white, () => ClosePopup(spec.Secondary), 44);
                UiKit.Place((RectTransform)sec.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(-250, 50), new Vector2(300, 128));
            }
            _popupCard.localScale = Vector3.one * 0.5f;
            _audioPopup?.Invoke();
        }

        public event Action SeasonInfoClicked;
        public event Action _audioPopup;

        private void ClosePopup(Action then)
        {
            if (_popupClosing) return;
            _popupClosing = true; _popupAge = 0f; _popupAfter = then;
        }
        private Action _popupAfter;

        private void TickPopup(float dt)
        {
            if (_popupRoot == null || !_popupRoot.gameObject.activeSelf || _popupAge < 0f) return;
            _popupAge += dt; if (_stageShown) Stage?.Update(dt);
            if (!_popupClosing)
            {
                float k = Mathf.Clamp01(_popupAge / 0.38f);
                _popupGroup.alpha = Mathf.Clamp01(_popupAge * 8f);
                _popupCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(k));
            }
            else
            {
                float k = Mathf.Clamp01(_popupAge / 0.18f);
                _popupGroup.alpha = 1f - k; _popupCard.localScale = Vector3.one * Mathf.Lerp(1f, 0.85f, k);
                if (k >= 1f) { if (_stageShown) { Stage?.Hide(); _stageShown = false; } _popupRoot.gameObject.SetActive(false); _popupAge = -1f; var a = _popupAfter; _popupAfter = null; a?.Invoke(); }
            }
        }

        public void ShowSeasonInfo(BallDefinition[] rewardBalls)
        {
            ShowPopup(new PopupSpec
            {
                Badge = "WEEKLY", Title = "SEASON REWARDS", Accent = Pal.Orange, Row = rewardBalls,
                Body = "Every week the leaderboard resets. Finish high to win an exclusive ball plus bonus coins:\n\n" +
                       "<color=#FFD95A>#1</color>  Champion + 2,000 coins\n<color=#FFD95A>Top 3</color>  Podium + 1,200\n<color=#FFD95A>Top 10</color>  Elite + 600\n<color=#FFD95A>Top 100</color>  Contender + 250\n\n" +
                       "Rewards arrive when the next week starts.",
                PrimaryLabel = "GOT IT"
            });
        }
    }
}
