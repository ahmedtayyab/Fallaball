using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fallaball.Game
{
    /// <summary>Palette shared by every screen (mirrors the design system in docs/03).</summary>
    public static class Pal
    {
        public static readonly Color Ink = MaterialLibrary.Hex("#23284F");
        public static readonly Color InkSoft = MaterialLibrary.Hex("#5B628F");
        public static readonly Color Coral = MaterialLibrary.Hex("#FF6B5A");
        public static readonly Color CoralDark = MaterialLibrary.Hex("#D9473A");
        public static readonly Color Teal = MaterialLibrary.Hex("#2EC4B6");
        public static readonly Color TealDark = MaterialLibrary.Hex("#1E9A8E");
        public static readonly Color Sun = MaterialLibrary.Hex("#FFC933");
        public static readonly Color Pink = MaterialLibrary.Hex("#E0589B");
        public static readonly Color Orange = MaterialLibrary.Hex("#FF9A2E");
        public static readonly Color Panel = new Color(1f, 1f, 1f, 0.94f);
        public static readonly Color Scrim = new Color(0.1f, 0.12f, 0.3f, 0.55f);
        public static readonly Color Lavender = MaterialLibrary.Hex("#EDEBFF");
    }

    /// <summary>Animates a button's press scale and plays a click. Works with any Graphic as target.</summary>
    public sealed class PressableButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler
    {
        public Action OnClick;
        public bool Interactable = true;
        public Action OnClickSound;
        private float _target = 1f, _scale = 1f;
        private void Update()
        {
            _scale = Mathf.Lerp(_scale, _target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
            transform.localScale = Vector3.one * _scale;
        }
        public void OnPointerDown(PointerEventData e) { if (Interactable) _target = 0.94f; }
        public void OnPointerUp(PointerEventData e) { _target = 1f; }
        public void OnPointerExit(PointerEventData e) { _target = 1f; }
        public void OnPointerClick(PointerEventData e) { if (!Interactable) return; OnClickSound?.Invoke(); OnClick?.Invoke(); }
    }

    /// <summary>Procedural uGUI builders: every screen is constructed in code so layouts are reviewable as plain text.</summary>
    public sealed class UiKit
    {
        public readonly GameConfig Config;
        public readonly Sprite Round, Circle, Disc, Pixel;
        private readonly System.Collections.Generic.Dictionary<IconKind, Sprite> _icons = new System.Collections.Generic.Dictionary<IconKind, Sprite>();
        public Action ClickSound;

        public UiKit(GameConfig cfg)
        {
            Config = cfg;
            Round = ProceduralTextures.RoundedRect(64, 24);
            Circle = ProceduralTextures.RoundedRect(128, 64);
            Disc = ProceduralTextures.Disc(128);
            Pixel = ProceduralTextures.ToSprite(ProceduralTextures.White());
        }

        public Sprite Icon(IconKind kind)
        {
            if (!_icons.TryGetValue(kind, out var s)) { s = ProceduralTextures.ToSprite(ProceduralTextures.Icon(kind)); _icons[kind] = s; }
            return s;
        }

        public RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>For backgrounds and scrims: reaches past the safe area so nothing shows beside a camera cutout.</summary>
        public static void FullBleed(RectTransform r) => Stretch(r, -400, -400, -400, -400);

        public static void Stretch(RectTransform r, float l = 0, float b = 0, float rt = 0, float t = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t);
        }

        public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
        }

        /// <summary>Dark navy outline ("line art") around a UI graphic.</summary>
        public static void Ink(Graphic g, float dist = 4f)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.10f, 0.12f, 0.33f, 0.95f); o.effectDistance = new Vector2(dist, -dist); o.useGraphicAlpha = false;
        }

        public Image Panel(Transform parent, string name, Color color, bool rounded = true)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = rounded ? Round : Pixel; img.type = rounded ? Image.Type.Sliced : Image.Type.Simple; img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, bool heading = true, string name = "Text")
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Config.headingFont; // single rounded family (Baloo 2) keeps every label legible; body variant is only slightly lighter in weight
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            if (heading) t.fontStyle = FontStyles.Bold;
            return t;
        }

        public Image Icon(Transform parent, IconKind kind, float size, Color color)
        {
            var r = Rect("Icon_" + kind, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = Icon(kind); img.color = color; img.raycastTarget = false;
            r.sizeDelta = new Vector2(size, size);
            return img;
        }

        /// <summary>Chunky pill button with a darker "base" for depth. Returns the button root (child 0 is the face).</summary>
        public PressableButton Button(Transform parent, string label, Vector2 size, Color face, Color shadow, Color textColor, Action onClick, float fontSize = 44, IconKind? icon = null)
        {
            var root = Rect("Button_" + label, parent);
            root.sizeDelta = size;
            var baseImg = root.gameObject.AddComponent<Image>();
            baseImg.sprite = Circle; baseImg.type = Image.Type.Sliced; baseImg.color = shadow; Ink(baseImg, 3.5f);
            var hit = baseImg; hit.raycastTarget = true;
            var faceImg = Panel(root, "Face", face); faceImg.sprite = Circle;
            var fr = faceImg.rectTransform; Stretch(fr, 0, 8, 0, 0);
            float textLeft = 0f;
            if (icon.HasValue)
            {
                var ic = Icon(fr, icon.Value, size.y * 0.5f, textColor);
                Place(ic.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(size.y * 0.28f, 0), new Vector2(size.y * 0.5f, size.y * 0.5f));
                textLeft = size.y * 0.3f;
            }
            if (!string.IsNullOrEmpty(label))
            {
                var t = Text(fr, label, fontSize, textColor);
                Stretch(t.rectTransform, textLeft, 0, 0, 0);
            }
            var pb = root.gameObject.AddComponent<PressableButton>();
            pb.OnClick = onClick; pb.OnClickSound = () => ClickSound?.Invoke();
            return pb;
        }

        public PressableButton RoundIconButton(Transform parent, IconKind icon, float size, Color face, Color shadow, Action onClick)
        {
            var root = Rect("IconButton_" + icon, parent);
            root.sizeDelta = new Vector2(size, size);
            var b = root.gameObject.AddComponent<Image>(); b.sprite = Circle; b.type = Image.Type.Sliced; b.color = shadow; Ink(b, 3.5f);
            var f = Panel(root, "Face", face); f.sprite = Circle; Stretch(f.rectTransform, 0, 6, 0, 0);
            var ic = Icon(f.rectTransform, icon, size * 0.5f, Color.white);
            Place(ic.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            var pb = root.gameObject.AddComponent<PressableButton>();
            pb.OnClick = onClick; pb.OnClickSound = () => ClickSound?.Invoke();
            return pb;
        }

        public Slider Slider(Transform parent, string name, float value, Action<float> onChange, Color fill)
        {
            var root = Rect(name, parent);
            root.sizeDelta = new Vector2(520, 56);
            var bg = Panel(root, "Bg", new Color(0.35f, 0.38f, 0.65f, 0.25f)); Stretch(bg.rectTransform, 0, 18, 0, 18);
            var fillArea = Rect("FillArea", root); Stretch(fillArea, 0, 18, 0, 18);
            var fillImg = Panel(fillArea, "Fill", fill); Stretch(fillImg.rectTransform);
            var handleArea = Rect("HandleArea", root); Stretch(handleArea, 24, 0, 24, 0);
            var handle = Panel(handleArea, "Handle", Color.white); handle.sprite = Circle; handle.rectTransform.sizeDelta = new Vector2(52, 52);
            handle.raycastTarget = true;
            var shadowOutline = handle.gameObject.AddComponent<Outline>(); shadowOutline.effectColor = new Color(0, 0, 0, 0.25f); shadowOutline.effectDistance = new Vector2(2, -3);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fillImg.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.minValue = 0; s.maxValue = 1; s.SetValueWithoutNotify(value);
            fillImg.rectTransform.anchorMin = Vector2.zero; fillImg.rectTransform.anchorMax = new Vector2(value, 1);
            s.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return s;
        }

        public Toggle Toggle(Transform parent, string name, bool value, Action<bool> onChange)
        {
            var root = Rect(name, parent);
            root.sizeDelta = new Vector2(150, 76);
            var bg = Panel(root, "Bg", value ? Pal.Teal : new Color(0.6f, 0.62f, 0.8f, 0.6f)); bg.sprite = Circle; Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            var knob = Panel(root, "Knob", Color.white); knob.sprite = Circle;
            knob.rectTransform.sizeDelta = new Vector2(62, 62);
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0, .5f);
            var t = root.gameObject.AddComponent<Toggle>();
            t.targetGraphic = bg; t.transition = Selectable.Transition.None;
            Action<bool> apply = on =>
            {
                bg.color = on ? Pal.Teal : new Color(0.6f, 0.62f, 0.8f, 0.6f);
                knob.rectTransform.anchoredPosition = new Vector2(on ? 150 - 38 : 38, 0);
            };
            t.SetIsOnWithoutNotify(value); apply(value);
            t.onValueChanged.AddListener(v => { apply(v); ClickSound?.Invoke(); onChange?.Invoke(v); });
            return t;
        }
    }
}
