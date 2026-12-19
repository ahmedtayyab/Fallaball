using UnityEngine;

namespace Fallaball.Game
{
    public enum IconKind { Bolt, Shield, Heart, Star, Pause, Play, Restart, Home, Store, Gear, Back, Lock, Check, Coin, Trophy }

    /// <summary>
    /// All textures are painted in code at startup (tiny memory, zero asset licensing risk, resolution independent look).
    /// Textures are created once and cached by the callers (MaterialLibrary / UiKit).
    /// </summary>
    public static class ProceduralTextures
    {
        private static Texture2D New(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp, bool mips = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips) { wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            return t;
        }

        private static Texture2D Paint(int w, int h, System.Func<float, float, Color> f, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var t = New(w, h, wrap);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ---- tileable material textures (multipliers around 1.0, tinted by the material colour)
        private static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }

        private static float PNoise(float u, float v, int period)
        {
            float x = u * period, y = v * period; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((ix % period) + period) % period, x1 = (x0 + 1) % period, y0 = ((iy % period) + period) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0), Hash(x1, y0), fx), Mathf.Lerp(Hash(x0, y1), Hash(x1, y1), fx), fy);
        }

        private static float Fbm(float u, float v, int period) => PNoise(u, v, period) * 0.55f + PNoise(u, v, period * 2) * 0.3f + PNoise(u, v, period * 4) * 0.15f;

        /// <summary>Soft stone: mottled blotches, horizontal strata, dark pebbles and a few hairline cracks.</summary>
        public static Texture2D Rock() => Paint(128, 128, (u, v) =>
        {
            float n = Fbm(u, v, 3);
            float k = 0.94f + (n - 0.5f) * 0.12f;   // very soft mottling: clean, modern ceramic feel
            return new Color(k, k, k * 1.01f, 1f);
        }, TextureWrapMode.Repeat);

        /// <summary>Grass turf: mottled green with short blade flecks (lighter) and darker clumps.</summary>
        public static Texture2D Grass() => Paint(128, 64, (u, v) =>
        {
            float k = 0.97f + (Fbm(u, v, 3) - 0.5f) * 0.1f;
            return new Color(k, k, k, 1f);
        }, TextureWrapMode.Repeat);

        /// <summary>Wooden crate planks: vertical seams, grain streaks, nail dots.</summary>
        public static Texture2D Wood() => Paint(128, 128, (u, v) =>
        {
            float seam = Mathf.Abs(Mathf.Repeat(u * 2f, 1f) - 0.5f) > 0.485f ? 0.22f : 0f;
            float grain = Mathf.Sin((v * 5f + PNoise(u, v, 3) * 2.5f) * Mathf.PI * 6f) * 0.03f;
            float nail = ((Mathf.Repeat(u * 2f, 1f) - 0.5f) * 2f);
            float nails = (Mathf.Abs(Mathf.Abs(nail) - 0.78f) < 0.03f && (Mathf.Abs(v - 0.1f) < 0.03f || Mathf.Abs(v - 0.9f) < 0.03f)) ? 0.22f : 0f;
            float k = 0.95f + (Fbm(u, v, 4) - 0.5f) * 0.2f + grain - seam - nails;
            return new Color(k, k, k, 1f);
        }, TextureWrapMode.Repeat);

        /// <summary>Four-point sparkle (additive particles).</summary>
        /// <summary>Embossed gold coin face: raised rim, inner ring and a star; light from the upper left fakes the relief in the albedo.</summary>
        public static Texture2D CoinFace(int size = 256) => Paint(size, size, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y) * 2f;
            float h = 0f;                                                   // height field 0..1
            h += Mathf.SmoothStep(0.95f, 0.88f, r) * Mathf.SmoothStep(0.74f, 0.82f, r);         // outer rim
            h += 0.7f * Mathf.SmoothStep(0.66f, 0.62f, r) * Mathf.SmoothStep(0.54f, 0.58f, r);  // inner ring
            float a = Mathf.Atan2(y, x); float star = 0.34f * (0.55f + 0.45f * Mathf.Cos(5f * (a + Mathf.PI / 2f)));
            h += Mathf.SmoothStep(star, star - 0.05f, r);                                          // 5-point star
            float hx = (x + 0.012f); float rx = Mathf.Sqrt(hx * hx + (y + 0.012f) * (y + 0.012f)) * 2f; // sample shifted towards the light for a cheap bump
            float h2 = Mathf.SmoothStep(0.95f, 0.88f, rx) * Mathf.SmoothStep(0.74f, 0.82f, rx) + 0.7f * Mathf.SmoothStep(0.66f, 0.62f, rx) * Mathf.SmoothStep(0.54f, 0.58f, rx);
            float relief = Mathf.Clamp(h - h2, -0.4f, 0.4f);
            var gold = Color.Lerp(new Color(1f, 0.74f, 0.2f), new Color(1f, 0.93f, 0.5f), Mathf.Clamp01(h));
            gold = Color.Lerp(gold, Color.white, Mathf.Max(0f, relief) * 1.4f); gold = Color.Lerp(gold, new Color(0.55f, 0.3f, 0.02f), Mathf.Max(0f, -relief) * 2.6f);
            if (r > 0.96f) gold = new Color(0.75f, 0.45f, 0.05f);
            return gold;
        });

        /// <summary>Dark steel panel with yellow direction chevrons (marks moving obstacles).</summary>
        public static Texture2D Chevrons() => Paint(128, 64, (u, v) =>
        {
            float d = Mathf.Repeat(u * 3f + Mathf.Abs(v - 0.5f) * 1.1f, 1f);
            bool on = d > 0.12f && d < 0.42f && Mathf.Abs(v - 0.5f) < 0.38f;
            return on ? new Color(1f, 0.8f, 0.2f) : new Color(0.13f, 0.16f, 0.24f);
        }, TextureWrapMode.Clamp);

        public static Texture2D Sparkle(int size = 64) => Paint(size, size, (u, v) =>
        {
            float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
            float cross = Mathf.Exp(-Mathf.Min(x, y) * 14f) * Mathf.Exp(-Mathf.Max(x, y) * 2.2f);
            float core = Mathf.Exp(-(x * x + y * y) * 22f);
            float a = Mathf.Clamp01(cross * 1.3f + core);
            return new Color(1f, 1f, 1f, a);
        });

        public static Texture2D White()
        {
            return Paint(4, 4, (u, v) => Color.white);
        }

        public static Texture2D SoftCircle(int size = 64, float power = 2f)
            => Paint(size, size, (u, v) => { float d = Mathf.Clamp01(1f - new Vector2(u - .5f, v - .5f).magnitude * 2f); return new Color(1, 1, 1, Mathf.Pow(d, power)); });

        public static Texture2D Ring(int size = 128, float thickness = 0.08f)
            => Paint(size, size, (u, v) =>
            {
                float d = new Vector2(u - .5f, v - .5f).magnitude * 2f;
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / thickness);
                return new Color(1, 1, 1, a * a);
            });

        /// <summary>Vertical streak used for speed lines and rain: bright in the middle, faded at both ends and sides.</summary>
        public static Texture2D Streak(int w = 16, int h = 256)
            => Paint(w, h, (u, v) =>
            {
                float side = 1f - Mathf.Abs(u - .5f) * 2f;
                float len = Mathf.Sin(v * Mathf.PI);
                return new Color(1, 1, 1, Mathf.Clamp01(side * side * len));
            }, TextureWrapMode.Repeat);

        public static Texture2D Vignette(int size = 128)
            => Paint(size, size, (u, v) =>
            {
                float d = new Vector2(u - .5f, v - .5f).magnitude * 2f;
                return new Color(1, 1, 1, Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(d - 0.35f) / 0.75f, 1.6f)));
            });

        public static Texture2D Cloud(int w = 128, int h = 64)
            => Paint(w, h, (u, v) =>
            {
                float a = 0f;
                a = Mathf.Max(a, Blob(u, v, .28f, .42f, .22f, .22f));
                a = Mathf.Max(a, Blob(u, v, .5f, .52f, .24f, .34f));
                a = Mathf.Max(a, Blob(u, v, .72f, .42f, .22f, .22f));
                a = Mathf.Max(a, Blob(u, v, .5f, .36f, .42f, .16f));
                return new Color(1, 1, 1, a);
            });

        private static float Blob(float u, float v, float cx, float cy, float rx, float ry)
        {
            float d = new Vector2((u - cx) / rx, (v - cy) / ry).magnitude;
            return Mathf.Clamp01((1f - d) * 3.2f);
        }

        /// <summary>9-sliceable rounded rectangle sprite (white, tinted by Image.color).</summary>
        public static Sprite RoundedRect(int size = 64, int radius = 22)
        {
            var t = Paint(size, size, (u, v) =>
            {
                float x = (u - .5f) * size, y = (v - .5f) * size, half = size * .5f;
                Vector2 q = new Vector2(Mathf.Abs(x), Mathf.Abs(y)) - new Vector2(half - radius, half - radius);
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - dist));
            });
            var s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return s;
        }

        /// <summary>Plain anti-aliased disc (no 9-slice) for masks and ball previews.</summary>
        public static Sprite Disc(int size = 128)
        {
            var t = Paint(size, size, (u, v) => new Color(1, 1, 1, Mathf.Clamp01((0.5f - new Vector2(u - .5f, v - .5f).magnitude) * size * 0.9f)));
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        }

        public static Sprite ToSprite(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f);

        // ---------------------------------------------------------------- icons

        public static Texture2D Icon(IconKind kind, int size = 96)
        {
            var px = new Color32[size * size];
            const int ss = 3; // supersampling for smooth edges
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (Inside(kind, (x + (sx + .5f) / ss) / size, (y + (sy + .5f) / ss) / size)) hit++;
                    px[y * size + x] = new Color(1, 1, 1, hit / (float)(ss * ss));
                }
            var t = New(size, size);
            t.SetPixels32(px); t.Apply(true, false); // stays readable: PickupBadge samples it
            return t;
        }

        private static bool Inside(IconKind k, float u, float v)
        {
            var p = new Vector2(u, v);
            switch (k)
            {
                case IconKind.Bolt: return Poly(p, new[] { P(.58f, .95f), P(.22f, .5f), P(.45f, .5f), P(.38f, .05f), P(.78f, .58f), P(.55f, .58f) });
                case IconKind.Shield:
                    return Poly(p, new[] { P(.5f, .95f), P(.88f, .8f), P(.88f, .5f), P(.76f, .25f), P(.5f, .06f), P(.24f, .25f), P(.12f, .5f), P(.12f, .8f) });
                case IconKind.Heart:
                    return Vector2.Distance(p, P(.32f, .66f)) < .22f || Vector2.Distance(p, P(.68f, .66f)) < .22f ||
                           Poly(p, new[] { P(.12f, .58f), P(.88f, .58f), P(.5f, .08f) });
                case IconKind.Star: return Star(p, 5, .46f, .2f);
                case IconKind.Pause: return (u > .24f && u < .42f || u > .58f && u < .76f) && v > .2f && v < .8f;
                case IconKind.Play: return Poly(p, new[] { P(.3f, .15f), P(.3f, .85f), P(.85f, .5f) });
                case IconKind.Restart:
                {
                    float d = Vector2.Distance(p, P(.5f, .5f));
                    float ang = Mathf.Atan2(v - .5f, u - .5f) * Mathf.Rad2Deg;
                    bool ring = d > .26f && d < .38f && !(ang > 20f && ang < 70f);
                    return ring || Poly(p, new[] { P(.62f, .92f), P(.62f, .64f), P(.9f, .78f) });
                }
                case IconKind.Home: return Poly(p, new[] { P(.5f, .9f), P(.92f, .5f), P(.8f, .5f), P(.8f, .1f), P(.2f, .1f), P(.2f, .5f), P(.08f, .5f) });
                case IconKind.Store: { float d = Vector2.Distance(p, P(.5f, .5f)); return d < .42f && !(Mathf.Abs(v - (.5f + .12f * Mathf.Sin(u * 6.2f))) < .05f); }
                case IconKind.Gear: { float d = Vector2.Distance(p, P(.5f, .5f)); float a = Mathf.Atan2(v - .5f, u - .5f); float r = .3f + .09f * Mathf.Sign(Mathf.Sin(a * 8f)); return d < r && d > .12f; }
                case IconKind.Back: return Poly(p, new[] { P(.62f, .9f), P(.72f, .8f), P(.42f, .5f), P(.72f, .2f), P(.62f, .1f), P(.22f, .5f) });
                case IconKind.Lock: return (u > .2f && u < .8f && v > .1f && v < .55f) || (Mathf.Abs(Vector2.Distance(p, P(.5f, .55f)) - .22f) < .06f && v > .55f);
                case IconKind.Check: return Poly(p, new[] { P(.12f, .5f), P(.24f, .38f), P(.42f, .55f), P(.78f, .2f), P(.9f, .32f), P(.42f, .8f) });
                case IconKind.Coin: return Vector2.Distance(p, P(.5f, .5f)) < .45f;
                case IconKind.Trophy: return Poly(p, new[] { P(.2f, .9f), P(.8f, .9f), P(.74f, .5f), P(.58f, .38f), P(.58f, .22f), P(.74f, .18f), P(.74f, .1f), P(.26f, .1f), P(.26f, .18f), P(.42f, .22f), P(.42f, .38f), P(.26f, .5f) });
            }
            return false;
        }

        private static Vector2 P(float x, float y) => new Vector2(x, y);

        private static bool Poly(Vector2 p, Vector2[] pts)
        {
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                if ((pts[i].y > p.y) != (pts[j].y > p.y) && p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
            return inside;
        }

        private static bool Star(Vector2 p, int points, float outer, float inner)
        {
            var c = p - P(.5f, .5f);
            float a = Mathf.Atan2(c.y, c.x) - Mathf.PI / 2f;
            float seg = Mathf.PI / points;
            float t = Mathf.Abs(Mathf.Repeat(a, seg * 2f) - seg) / seg; // 0 at tip, 1 at valley
            return c.magnitude < Mathf.Lerp(outer, inner, t);
        }

        /// <summary>Coloured disc with a white glyph: the world-space look of a collectible.</summary>
        public static Texture2D PickupBadge(IconKind kind, Color disc, int size = 128)
        {
            var icon = Icon(kind, size);
            var iconPx = icon.GetPixels32();
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size - .5f, v = (y + .5f) / size - .5f;
                    float d = Mathf.Sqrt(u * u + v * v) * 2f;
                    float a = Mathf.Clamp01((1f - d) * size * 0.25f);
                    Color baseC = Color.Lerp(disc * 1.15f, disc * .8f, Mathf.Clamp01(.5f - v)); baseC.a = a;
                    // glyph occupies the middle 62% of the disc
                    float gu = (u + .5f - .19f) / .62f, gv = (v + .5f - .19f) / .62f;
                    float ga = 0f;
                    if (gu >= 0 && gu <= 1 && gv >= 0 && gv <= 1) ga = icon.GetPixelBilinear(gu, gv).a;
                    Color c = Color.Lerp(baseC, Color.white, ga); c.a = a;
                    // dark rim
                    if (d > .88f && d < 1f) { c = Color.Lerp(c, new Color(.12f, .14f, .25f), 0.8f); c.a = a; }
                    px[y * size + x] = c;
                }
            var t = New(size, size);
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        // ---------------------------------------------------------------- ball skins

        public static Texture2D BallSkin(BallDefinition d)
        {
            const int w = 256, h = 128;
            return Paint(w, h, (u, v) => SkinColor(d, u, v), TextureWrapMode.Repeat);
        }

        /// <summary>Lit, outlined sphere picture of a skin for UI cards (orthographic projection of the skin texture, soft shading, spec glint, ink ring).</summary>
        public static Texture2D BallSprite(BallDefinition d, int size = 220)
        {
            var px = new Color32[size * size];
            float r = size * 0.5f, ring = size * 0.04f;
            var L = new Vector3(-0.45f, 0.6f, 0.66f).normalized;
            var ink = new Color(0.10f, 0.12f, 0.33f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - r) / r, ny = (y + 0.5f - r) / r, d2 = nx * nx + ny * ny;
                    float dist = Mathf.Sqrt(d2) * r, edge = Mathf.Clamp01(r - dist);
                    if (edge <= 0f) continue;
                    float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - d2));
                    float u = 0.5f + Mathf.Atan2(nx, nz) / (2f * Mathf.PI), v = 0.5f + Mathf.Asin(Mathf.Clamp(ny, -1f, 1f)) / Mathf.PI;
                    Color c = SkinColor(d, Mathf.Repeat(u, 1f), v);
                    float dif = Mathf.Clamp01(nx * L.x + ny * L.y + nz * L.z);
                    c *= 0.5f + 0.7f * dif;
                    c += Color.white * (Mathf.Pow(dif, 40f) * 0.5f + Mathf.Exp(-(((nx + 0.38f) * (nx + 0.38f)) + ((ny - 0.42f) * (ny - 0.42f))) / 0.012f) * 0.8f);
                    c += new Color(0.3f, 0.5f, 1f) * (Mathf.Pow(1f - nz, 3f) * 0.25f);
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - (r - ring - 1.5f)) / 1.5f));
                    c = Color.Lerp(c, ink, t); c.a = edge;
                    px[y * size + x] = c;
                }
            var tex = New(size, size, TextureWrapMode.Clamp, false); tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        // distance in "sphere-true" units around (cu,cv): u spans 2*pi and v spans pi, so u is doubled to keep circles round
        /// <summary>Flat annulus with soft banding, used by the 3D ring accessory (Saturn ring, black-hole accretion disc). Tinted per skin via the material colour.</summary>
        public static Texture2D PlanetRing(bool disc)
        {
            var tt = Paint(256, 256, (u, v) =>
            {
                float dx = (u - .5f) * 2f, dy = (v - .5f) * 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float inner = disc ? 0.52f : 0.6f, outer = 1f;
                if (r < inner || r > outer) return new Color(1, 1, 1, 0);
                float k = (r - inner) / (outer - inner);
                float bands = 0.6f + 0.4f * Mathf.Sin(k * 38f) * Mathf.Sin(k * 11f + 1f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.12f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - k) / 0.1f)) * bands;
                if (!disc && k > 0.55f && k < 0.62f) a *= 0.15f;                 // Cassini gap
                float hot = disc ? Mathf.Lerp(1f, 0.55f, k) : 1f;
                return new Color(hot, hot, hot, Mathf.Clamp01(a * 1.1f));
            }, TextureWrapMode.Clamp);
            return tt;
        }

        private static bool Dk(float u, float v, float cu, float cv, float r) { float dx = (u - cu) * 2f, dy = v - cv; return dx * dx + dy * dy < r * r; }

        private static Color SkinColor(BallDefinition d, float u, float v)
        {
            if (PremiumSkins.TryColor(d, u, v, out var premium)) return premium;
            Color c = d.baseColor, a = d.accentColor;
            switch (d.pattern)
            {
                case BallPattern.Chick:
                {
                    if (Ellipse(u, v, .28f, .45f, .07f, .16f, 0f) || Ellipse(u, v, .72f, .45f, .07f, .16f, 0f)) c = Color.Lerp(c, a, 0.35f);
                    if (Dk(u, v, .405f, .5f, .07f) || Dk(u, v, .595f, .5f, .07f)) c = new Color(1f, .6f, .62f);
                    if (Dk(u, v, .455f, .57f, .075f) || Dk(u, v, .545f, .57f, .075f)) c = new Color(.1f, .1f, .16f);
                    if (Dk(u, v, .462f, .59f, .025f) || Dk(u, v, .552f, .59f, .025f)) c = Color.white;
                    if (v > .42f && v < .53f && Mathf.Abs(u - .5f) * 2.4f < (v - .42f) * 1.1f + 0.012f && v > .43f) c = a;
                    if (v > .9f && Mathf.Abs(Mathf.Repeat(u * 24f, 1f) - .5f) < (v - .9f) * 5f) c = a;
                    break;
                }
                case BallPattern.Owl:
                {
                    if (Ellipse(u, v, .5f, .3f, .14f, .26f, 0f)) c = Color.Lerp(c, a, 0.55f);
                    if (Dk(u, v, .455f, .6f, .17f) || Dk(u, v, .545f, .6f, .17f)) c = Color.Lerp(c, a, 0.5f);
                    if (Dk(u, v, .455f, .6f, .13f) || Dk(u, v, .545f, .6f, .13f)) c = new Color(1f, .97f, .88f);
                    if (Dk(u, v, .455f, .6f, .07f) || Dk(u, v, .545f, .6f, .07f)) c = new Color(.08f, .07f, .1f);
                    if (Dk(u, v, .46f, .62f, .025f) || Dk(u, v, .55f, .62f, .025f)) c = Color.white;
                    if (v > .42f && v < .52f && Mathf.Abs(u - .5f) * 2.4f < (v - .42f) * 1.1f + 0.012f) c = new Color(1f, .75f, .2f);
                    if (v > .87f && Mathf.Abs(Mathf.Repeat(u * 12f, 1f) - .5f) < (v - .87f) * 5f) c = Color.Lerp(c, Color.black, 0.45f);
                    if (Mathf.Repeat(v * 9f + u * 3f, 1f) < .06f && v < .4f) c = Color.Lerp(c, Color.black, 0.15f);
                    break;
                }
                case BallPattern.Penguin:
                {
                    if (Ellipse(u, v, .5f, .38f, .16f, .3f, 0f)) c = a;
                    if (Dk(u, v, .455f, .62f, .045f) || Dk(u, v, .545f, .62f, .045f)) c = Color.white;
                    if (Dk(u, v, .46f, .62f, .022f) || Dk(u, v, .54f, .62f, .022f)) c = new Color(.05f, .05f, .08f);
                    if (v > .5f && v < .58f && Mathf.Abs(u - .5f) * 2.6f < (.58f - v) * 1.2f + 0.01f) c = new Color(1f, .62f, .15f);
                    if (Dk(u, v, .405f, .52f, .06f) || Dk(u, v, .595f, .52f, .06f)) c = Color.Lerp(c, new Color(1f, .6f, .6f), 0.5f);
                    break;
                }
                case BallPattern.Ladybug:
                {
                    if (v > .76f) c = a;
                    if (Mathf.Abs(u - .5f) < .006f && v <= .76f) c = a;
                    if (Dk(u, v, .4f, .55f, .075f) || Dk(u, v, .6f, .55f, .075f) || Dk(u, v, .36f, .33f, .07f) || Dk(u, v, .64f, .33f, .07f) || Dk(u, v, .5f, .24f, .06f)) c = a;
                    if ((Dk(u, v, .465f, .86f, .035f) || Dk(u, v, .535f, .86f, .035f))) c = Color.white;
                    break;
                }
                case BallPattern.Rocket:
                {
                    if (v > .78f) c = a;
                    if (v > .3f && v < .345f) c = a;
                    if (Ellipse(u, v, .32f, .2f, .045f, .12f, -0.35f) || Ellipse(u, v, .68f, .2f, .045f, .12f, 0.35f)) c = a;
                    if (Mathf.Abs(Mathf.Repeat(u * 8f, 1f) - .5f) < .012f && v < .78f) c = Color.Lerp(c, new Color(.6f, .65f, .8f), 0.6f);
                    if (Dk(u, v, .5f, .57f, .16f)) c = new Color(.17f, .2f, .35f);
                    if (Dk(u, v, .5f, .57f, .125f)) c = Color.Lerp(new Color(.45f, .8f, 1f), new Color(.15f, .45f, .85f), (.64f - v) * 4f);
                    if (Dk(u, v, .472f, .6f, .035f)) c = Color.white;
                    break;
                }
                case BallPattern.Planet:
                {
                    float t = Mathf.Sin(v * 26f) * 0.5f + Mathf.Sin(v * 61f + u * 6f) * 0.25f + 0.5f;
                    c = Color.Lerp(c, a, Mathf.Clamp01(t) * 0.55f);
                    break;
                }
                case BallPattern.Watermelon:
                {
                    float w = Mathf.Repeat(u * 10f + 0.12f * Mathf.Sin(v * Mathf.PI * 5f), 1f);
                    if (w < .42f) c = a; else if (w < .5f || w > .96f) c = Color.Lerp(c, a, .5f);
                    break;
                }
                case BallPattern.Orange:
                {
                    float dx = (u - .5f) * 2f, dy = v - .5f, pr = Mathf.Sqrt(dx * dx + dy * dy);
                    if (pr < .4f)
                    {
                        float ang = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * 9f;
                        c = Mathf.Repeat(ang, 1f) < .09f || Mathf.Repeat(ang, 1f) > .93f ? new Color(1f, .96f, .8f) : Color.Lerp(new Color(1f, .62f, .1f), new Color(1f, .8f, .25f), Mathf.Repeat(ang * 2f, 1f) * .5f);
                        if (pr < .04f) c = new Color(1f, .96f, .8f);
                    }
                    else if (pr < .45f) c = new Color(1f, .96f, .8f);
                    else { float n = Mathf.Abs(Mathf.Sin(u * 211f + v * 97f)); c = Color.Lerp(c, new Color(.85f, .45f, .05f), n * .25f); }
                    if (v > .9f) c = new Color(.3f, .75f, .3f);
                    break;
                }
                case BallPattern.Strawberry:
                {
                    float gu = u * 16f, gv = v * 12f; int row = Mathf.FloorToInt(gv); float cu = Mathf.Repeat(gu + (row % 2) * .5f, 1f) - .5f, cv = Mathf.Repeat(gv, 1f) - .5f;
                    if (cu * cu * 2.2f + cv * cv * 1.4f < .035f && v > .08f && v < .84f) c = a;
                    if (v > .84f || (v > .76f && Mathf.Repeat(u * 7f, 1f) < .36f)) c = new Color(.25f, .72f, .3f);
                    break;
                }
                case BallPattern.Peppermint:
                {
                    float dx = (u - .5f) * 2f, dy = v - .5f, pr = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f);
                    c = Mathf.Repeat(ang * 8f + pr * 4f, 1f) < .5f ? a : Color.white;
                    break;
                }
                case BallPattern.Donut:
                {
                    float edge = .5f + .07f * Mathf.Sin(u * Mathf.PI * 2f * 5f) + .03f * Mathf.Sin(u * Mathf.PI * 2f * 11f);
                    if (v > edge)
                    {
                        c = a;
                        float su = Mathf.Repeat(u * 22f, 1f), sv = Mathf.Repeat(v * 16f + Mathf.Floor(u * 22f) * .37f, 1f);
                        int k = Mathf.FloorToInt(u * 22f);
                        if (Mathf.Abs(su - .5f) < .09f && Mathf.Abs(sv - .5f) < .3f && (k * 7) % 3 != 0) c = k % 3 == 1 ? Color.white : k % 3 == 2 ? new Color(.3f, .85f, 1f) : new Color(1f, .9f, .3f);
                    }
                    break;
                }
                case BallPattern.Band:
                {
                    float band = 0.40f + 0.07f * Mathf.Sin(u * Mathf.PI * 2f);
                    if (Mathf.Abs(v - band) < 0.05f) c = a;
                    break;
                }
                case BallPattern.Stripes:
                    if (Mathf.Repeat(u * 8f + 0.25f * Mathf.Sin(v * Mathf.PI * 3f), 1f) < 0.38f) c = a;
                    break;
                case BallPattern.Lines:
                {
                    bool horizontal = Mathf.Abs(v - 0.5f) < 0.018f;
                    bool vertical = Mathf.Abs(Mathf.Repeat(u * 2f, 1f) - 0.5f) < 0.02f;
                    bool curveA = Mathf.Abs(Mathf.Repeat(u * 2f + 0.5f, 1f) - 0.5f - 0.26f * Mathf.Cos((v - 0.5f) * Mathf.PI) * 0.7f) < 0.02f && false;
                    float curve = Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f);
                    bool arcs = Mathf.Abs(curve - 0.25f * (1f - Mathf.Abs(v - 0.5f) * 1.2f)) < 0.015f;
                    if (horizontal || vertical || arcs || curveA) c = a;
                    break;
                }
                case BallPattern.Checker:
                {
                    int cu = (int)(u * 16f), cv = (int)(v * 8f);
                    bool alt = ((cu + cv) & 1) == 0;
                    float tint = Mathf.Abs(Mathf.Sin(cu * 12.9898f + cv * 78.233f));
                    c = alt ? Color.Lerp(c, Color.white, 0.2f + tint * 0.3f) : Color.Lerp(c, a, 0.35f + tint * 0.4f);
                    if (Mathf.Repeat(u * 16f, 1f) < 0.06f || Mathf.Repeat(v * 8f, 1f) < 0.08f) c = Color.Lerp(c, Color.black, 0.35f);
                    break;
                }
                case BallPattern.Panda:
                {
                    // face at u = 0.5: two eye patches, nose and black "arms"
                    if (Ellipse(u, v, .455f, .52f, .028f, .085f, 0.3f) || Ellipse(u, v, .545f, .52f, .028f, .085f, -0.3f)) c = a;
                    if (Ellipse(u, v, .5f, .42f, .02f, .028f, 0f)) c = a;
                    if (Ellipse(u, v, .5f - 0.28f, .5f, .07f, .22f, 0f) || Ellipse(u, v, .5f + 0.28f, .5f, .07f, .22f, 0f)) c = a;
                    if (Ellipse(u, v, .455f, .535f, .009f, .018f, 0f) || Ellipse(u, v, .545f, .535f, .009f, .018f, 0f)) c = Color.white;
                    break;
                }
                case BallPattern.Visor:
                {
                    if (v > .42f && v < .62f && Mathf.Abs(u - .5f) < .16f) c = a;
                    if (Mathf.Abs(v - .52f) < .035f && (Mathf.Abs(u - .45f) < .028f || Mathf.Abs(u - .55f) < .028f)) c = new Color(.25f, .95f, .9f);
                    if (Mathf.Abs(Mathf.Repeat(u * 6f, 1f) - .5f) < .012f) c = Color.Lerp(c, a, .5f);
                    break;
                }
                case BallPattern.Gradient:
                {
                    float n = Mathf.Sin(u * 40f + v * 6f) * 0.04f;
                    c = Color.Lerp(a, c, Mathf.Clamp01(v * 1.2f + n));
                    break;
                }
                case BallPattern.Star:
                {
                    c = Color.Lerp(a, c, Mathf.Clamp01(v * 1.1f));
                    if (Star(new Vector2((u - .5f) * 2f * .5f + .5f, v), 5, .5f, .22f) && Mathf.Abs(u - .5f) < .25f) c = a;
                    break;
                }
                case BallPattern.Cracks:
                {
                    float s = Mathf.Abs(Mathf.Sin(u * 22f + Mathf.Sin(v * 9f) * 2f));
                    if (s > 0.985f) c = a;
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - v * 1.4f) * 0.35f);
                    break;
                }
            }
            c.a = 1f;
            return c;
        }

        private static bool Ellipse(float u, float v, float cx, float cy, float rx, float ry, float rot)
        {
            float dx = u - cx, dy = v - cy;
            float c = Mathf.Cos(rot), s = Mathf.Sin(rot);
            float x = dx * c + dy * s, y = -dx * s + dy * c;
            return (x * x) / (rx * rx) + (y * y) / (ry * ry) <= 1f;
        }
    }
}
