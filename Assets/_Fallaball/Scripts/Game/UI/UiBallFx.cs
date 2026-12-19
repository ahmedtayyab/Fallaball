using Fallaball.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Fallaball.Game
{
    /// <summary>
    /// Animated preview of a ball skin effect inside a UI card: the ball gently bobs and tilts while a small pool of UI particles
    /// plays that skin's effect (orbiting stars, rising bubbles, flames, lightning flashes, falling snow...). Allocation-free after Setup.
    /// </summary>
    public sealed class UiBallFx : MonoBehaviour
    {
        private struct P { public RectTransform Rt; public Image Img; public float Phase, Speed, Size, Seed; }

        private P[] _p = new P[0];
        private BallEffect _fx;
        private RectTransform _ball;
        private Vector2 _ballHome;
        private float _r, _seed;
        private Color _accent, _accent2;

        public void Setup(RectTransform ball, BallEffect fx, Sprite dot, Sprite spark, float ballRadius, Color accent, int seed, Color? accent2 = null, bool moveBall = true)
        {
            _ball = moveBall ? ball : null; _ballHome = ball.anchoredPosition; _fx = fx; _r = ballRadius; _accent = accent; _accent2 = accent2 ?? accent; _seed = seed * 1.7f;
            int n = fx == BallEffect.None ? 0 : (fx == BallEffect.Glitter || fx == BallEffect.Rainbow || fx == BallEffect.Snow || fx == BallEffect.Orbit || fx == BallEffect.Rain) ? 14 : 10;
            _p = new P[n];
            var rng = new System.Random(seed * 7919 + 13);
            bool useSpark = fx == BallEffect.Stars || fx == BallEffect.Glitter || fx == BallEffect.Explosive || fx == BallEffect.Sparks || fx == BallEffect.Shards || fx == BallEffect.Gold || fx == BallEffect.Orbit || fx == BallEffect.Lightning;
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("fx" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                var img = go.GetComponent<Image>(); img.sprite = useSpark ? spark : dot; img.raycastTarget = false;
                float rs() => (float)rng.NextDouble();
                _p[i] = new P { Rt = (RectTransform)go.transform, Img = img, Phase = i / (float)n + rs() * 0.05f, Speed = 0.35f + rs() * 0.35f, Size = 14f + rs() * 20f, Seed = rs() };
            }
        }

        private static Color Hue(float h, float a) { var c = Color.HSVToRGB(Mathf.Repeat(h, 1f), 0.75f, 1f); c.a = a; return c; }

        private void Update()
        {
            float t = Time.unscaledTime;
            if (_ball != null)
            {
                _ball.anchoredPosition = _ballHome + new Vector2(0f, Mathf.Sin(t * 2f + _seed) * 6f);
                _ball.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.3f + _seed) * 4f);
            }
            for (int i = 0; i < _p.Length; i++)
            {
                var p = _p[i]; float k = Mathf.Repeat(t * p.Speed + p.Phase, 1f);
                Vector2 pos = Vector2.zero; float scale = 1f, alpha = 1f, rot = 0f; Color col = Color.white; float w = p.Size, h = p.Size;
                switch (_fx)
                {
                    case BallEffect.Stars:
                    {
                        float a = p.Phase * 6.2832f + t * 0.8f;
                        float rad = _r + 26f + Mathf.Sin(t * 2f + p.Phase * 9f) * 10f;
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.9f) * rad;
                        scale = 0.65f + 0.45f * Mathf.Sin(t * 4f + p.Phase * 11f); rot = t * 50f; col = new Color(1f, 0.88f, 0.3f);
                        w = h = 34f; break;
                    }
                    case BallEffect.Glitter:
                    {
                        float a = p.Seed * 6.2832f; float rad = _r * (0.35f + 1.0f * Mathf.Repeat(p.Seed * 7.3f, 1f));
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                        float tw = Mathf.Sin(k * Mathf.PI); alpha = tw * tw; scale = 0.4f + tw * 0.9f; rot = k * 90f;
                        col = i % 3 == 0 ? new Color(1f, 1f, 1f) : i % 3 == 1 ? new Color(1f, 0.7f, 0.95f) : new Color(0.6f, 0.95f, 1f);
                        w = h = 30f; break;
                    }
                    case BallEffect.Bubbles:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 1.7f + Mathf.Sin(k * 9f + p.Seed * 6f) * 9f, -_r * 0.9f + k * _r * 2.3f);
                        scale = 0.5f + k * 0.6f; alpha = (1f - k * k * k) * 0.85f; col = new Color(0.72f, 0.92f, 1f); break;
                    case BallEffect.Flame:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 0.9f * (1f - k), _r * 0.35f + k * _r * 1.15f);
                        scale = 1.3f * (1f - k * 0.85f); alpha = 1f - k * 0.5f; col = Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.25f, 0.08f), k); w = h = p.Size * 1.3f; break;
                    case BallEffect.Embers:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 1.3f + Mathf.Sin(k * 7f + p.Seed * 9f) * 12f, _r * 0.2f + k * _r * 1.4f);
                        scale = 0.45f * (1f - k * 0.6f); alpha = 1f - k * k; col = Color.Lerp(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.3f, 0.1f), k); break;
                    case BallEffect.Lightning:
                    {
                        float cyc = t * (1.6f + p.Seed) + p.Phase * 5f; float f = Mathf.Repeat(cyc, 1f); int id = Mathf.FloorToInt(cyc);
                        float a = (p.Seed * 91f + id * 2.399f) * 6.2832f;
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (_r + 8f); rot = a * Mathf.Rad2Deg + 90f;
                        alpha = f < 0.22f ? 1f - f * 3f : 0f; col = new Color(0.7f, 0.95f, 1f); w = 7f; h = 46f; break;
                    }
                    case BallEffect.Rainbow:
                        pos = new Vector2(Mathf.Sin(k * 7f + p.Phase * 6f) * 14f, _r * 0.4f + k * _r * 1.3f);
                        scale = 1f - k * 0.5f; alpha = 1f - k * 0.7f; col = Hue(k * 1.2f + t * 0.4f, 1f); w = h = 26f; break;
                    case BallEffect.Snow:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 2.5f + Mathf.Sin(k * 6f + p.Seed * 8f) * 10f, _r * 1.2f - k * _r * 2.6f);
                        scale = 0.35f + p.Seed * 0.3f; alpha = Mathf.Sin(k * Mathf.PI); col = Color.white; break;
                    case BallEffect.Petals:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 2.2f + Mathf.Sin(k * 8f + p.Seed * 9f) * 20f, _r * 1.2f - k * _r * 2.5f);
                        scale = 0.6f + p.Seed * 0.4f; alpha = Mathf.Sin(k * Mathf.PI); rot = k * 400f * (p.Seed - 0.4f); col = Color.Lerp(_accent, Color.white, p.Seed * 0.5f); w = 30f; h = 17f; break;
                    case BallEffect.Vapor:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 1.2f, _r * 0.1f + k * _r * 1.3f); scale = 1.4f + k * 1.4f; alpha = (1f - k) * 0.28f; col = _accent; w = h = 60f; break;
                    case BallEffect.Sparks:
                    {
                        float a = p.Seed * 6.2832f * 5f + i; pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (_r * (0.9f + k * 0.8f));
                        scale = 0.9f - k * 0.7f; alpha = 1f - k; rot = a * 57f; col = i % 2 == 0 ? _accent : _accent2; w = h = 26f; break;
                    }
                    case BallEffect.Bars:
                    {
                        float step = Mathf.Floor(t * 7f + p.Seed * 11f); float rr = Mathf.Abs(Mathf.Sin(step * 12.9f + i));
                        pos = new Vector2((rr - 0.5f) * _r * 2.2f, (Mathf.Abs(Mathf.Sin(step * 78.2f + i * 3f)) - 0.5f) * _r * 1.8f);
                        alpha = Mathf.Repeat(t * 7f + p.Seed * 11f, 1f) < 0.55f ? 0.95f : 0f; col = i % 2 == 0 ? _accent : _accent2; w = 46f + rr * 40f; h = 9f; break;
                    }
                    case BallEffect.Rain:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 2.2f, _r * 1.3f - k * _r * 2.8f); alpha = 0.8f; col = new Color(0.65f, 0.82f, 1f); w = 6f; h = 34f; break;
                    case BallEffect.Ghost:
                        pos = new Vector2(Mathf.Sin(k * 6f + p.Seed * 9f) * _r * 0.35f, k * _r * 0.8f); scale = 1.1f + k * 0.5f; alpha = (1f - k) * 0.35f; col = _accent; w = h = _r * 1.8f; break;
                    case BallEffect.Feathers:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 1.3f + Mathf.Sin(k * 6f + p.Seed * 9f) * 16f, _r * 0.3f + k * _r * 1.3f);
                        scale = 1f - k * 0.5f; alpha = 1f - k * k; rot = Mathf.Sin(k * 6f + p.Seed * 9f) * 35f + 8f; col = i % 2 == 0 ? _accent : _accent2; w = 16f; h = 46f; break;
                    case BallEffect.Plasma:
                        pos = new Vector2((p.Seed - 0.5f) * _r * 1.2f, _r * 0.2f + k * _r * 1.1f); scale = 1.2f - k * 0.5f; alpha = (1f - k) * 0.6f; col = _accent; w = h = 46f; break;
                    case BallEffect.Orbit:
                    {
                        float a = p.Phase * 6.2832f + t * 1.6f; float R = _r * 1.35f;
                        pos = new Vector2(Mathf.Cos(a) * R, Mathf.Sin(a) * R * 0.3f); float depth = Mathf.Sin(a);   // sin<0 = behind the ball
                        scale = 0.55f + 0.35f * (depth * 0.5f + 0.5f); alpha = depth < 0f ? 0.55f : 1f; col = i % 2 == 0 ? _accent : _accent2; w = h = 22f;
                        if (depth < 0f) p.Rt.SetAsFirstSibling(); else p.Rt.SetAsLastSibling(); break;
                    }
                    case BallEffect.Droplets:
                    {
                        float ph = k * 1.0f; pos = new Vector2((p.Seed - 0.5f) * _r * 1.8f * ph, _r * 0.3f + (ph * 2f - ph * ph * 2.6f) * _r * 1.2f);
                        scale = 0.6f; alpha = 1f - k * k; col = _accent; w = 16f; h = 22f; break;
                    }
                    case BallEffect.Debris:
                    {
                        float a = p.Seed * 6.2832f + i; pos = new Vector2(Mathf.Cos(a) * k * _r * 1.3f, Mathf.Sin(a) * k * _r * 0.9f - k * k * _r * 0.8f);
                        scale = 0.6f * (1f - k * 0.5f); alpha = 1f - k * k; col = Color.Lerp(new Color(0.3f, 0.25f, 0.28f), _accent2, p.Seed * 0.4f); rot = k * 300f; break;
                    }
                    case BallEffect.Thrust:
                        pos = new Vector2((i % 2 == 0 ? -1f : 1f) * _r * 0.4f + (p.Seed - 0.5f) * 10f, _r * 0.45f + k * _r * 1.1f); scale = 1f - k * 0.6f; alpha = 1f - k * 0.6f;
                        col = Color.Lerp(new Color(1f, 0.95f, 0.7f), _accent, k); w = 20f; h = 56f; break;
                    case BallEffect.Shards:
                    {
                        float a = p.Seed * 6.2832f * 7f + i; float rad = _r * (0.5f + 0.9f * Mathf.Repeat(p.Seed * 5.3f, 1f)); float tw = Mathf.Sin(k * Mathf.PI);
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad; scale = 0.3f + tw * 0.8f; alpha = tw; rot = k * 160f; col = Color.Lerp(Color.white, Hue(p.Seed + t * 0.2f, 1f), 0.45f); w = h = 32f; break;
                    }
                    case BallEffect.Gold:
                    {
                        float a = p.Seed * 6.2832f; float rad = _r * (0.4f + 0.9f * Mathf.Repeat(p.Seed * 7.1f, 1f)); float tw = Mathf.Sin(k * Mathf.PI);
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad + new Vector2(0, k * 14f); scale = 0.3f + tw * 0.6f; alpha = tw; rot = k * 90f; col = Color.Lerp(new Color(1f, 0.85f, 0.3f), Color.white, p.Seed * 0.5f); w = h = 28f; break;
                    }
                    case BallEffect.Swirl:
                    {
                        float a = p.Seed * 6.2832f + (1f - k) * 4f; float rad = _r * (0.5f + k * 1.1f);
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * rad; scale = 0.4f + k * 0.4f; alpha = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) * 0.5f; col = i % 2 == 0 ? _accent : _accent2; w = h = 20f; break;
                    }
                    case BallEffect.Explosive:
                    {
                        float kk = Mathf.Repeat(t * (0.7f + p.Seed * 0.3f) + p.Phase, 1f); float a = p.Seed * 6.2832f * 3.1f + i;
                        pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (_r * (0.85f + kk * 0.75f));
                        scale = 1.2f - kk * 0.8f; alpha = 1f - kk * kk; rot = a * 57f;
                        col = Color.Lerp(new Color(1f, 0.95f, 0.4f), new Color(1f, 0.3f, 0.1f), kk); w = h = 34f; break;
                    }
                }
                col.a = alpha; p.Img.color = col;
                p.Rt.anchoredPosition = pos; p.Rt.sizeDelta = new Vector2(w, h); p.Rt.localScale = Vector3.one * scale; p.Rt.localRotation = Quaternion.Euler(0, 0, rot);
            }
        }
    }
}
