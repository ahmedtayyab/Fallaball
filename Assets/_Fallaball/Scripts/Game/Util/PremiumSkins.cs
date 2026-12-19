using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Procedural surface painters for the premium collection. Each takes equirect (u,v) (face at u=.5,v=.5, v up) and returns a colour.
    /// Everything is generated once per skin at startup (256x128), so there are no texture downloads and no extra draw calls.
    /// </summary>
    public static class PremiumSkins
    {
        private static float H(float x, float y) { float s = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return s - Mathf.Floor(s); }
        private static float VN(float x, float y)
        {
            float xi = Mathf.Floor(x), yi = Mathf.Floor(y), xf = x - xi, yf = y - yi;
            xf = xf * xf * (3f - 2f * xf); yf = yf * yf * (3f - 2f * yf);
            return Mathf.Lerp(Mathf.Lerp(H(xi, yi), H(xi + 1, yi), xf), Mathf.Lerp(H(xi, yi + 1), H(xi + 1, yi + 1), xf), yf);
        }
        private static float Fbm(float x, float y) => VN(x, y) * 0.55f + VN(x * 2.1f, y * 2.1f) * 0.3f + VN(x * 4.3f, y * 4.3f) * 0.15f;
        /// <summary>Wrapped-in-u fbm so the texture tiles seamlessly around the ball.</summary>
        private static float Fw(float u, float v, float f)
        {
            float a = Fbm(u * f, v * f), b = Fbm((u - 1f) * f, v * f);
            return Mathf.Lerp(b, a, u);
        }
        /// <summary>Voronoi on a periodic grid. Returns F1 distance, edge (F2-F1) and cell id hash.</summary>
        private static void Vor(float u, float v, int nx, int ny, out float f1, out float edge, out float id)
        {
            float x = u * nx, y = v * ny; int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            f1 = 9f; float f2 = 9f; id = 0f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int cx = xi + i, cy = yi + j; int wx = ((cx % nx) + nx) % nx;
                    float px = cx + H(wx, cy) , py = cy + H(wx + 17f, cy + 3f);
                    float dx = px - x, dy = (py - y) * 1.0f; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = H(wx + 5f, cy + 9f); } else if (d < f2) f2 = d;
                }
            edge = f2 - f1;
        }
        private static float Dist(float u, float v, float cu, float cv) { float dx = (u - cu) * 2f, dy = v - cv; return Mathf.Sqrt(dx * dx + dy * dy); }
        private static Color Hx(string hex) => MaterialLibrary.Hex(hex);
        private static Color Add(Color a, Color b, float k) => new Color(a.r + b.r * k, a.g + b.g * k, a.b + b.b * k, 1f);
        private static Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, Mathf.Clamp01(k));
        private static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        public static bool TryColor(BallDefinition d, float u, float v, out Color c)
        {
            c = d.baseColor; Color a = d.accentColor;
            float dx = (u - 0.5f) * 2f, dy = v - 0.5f; float r = Mathf.Sqrt(dx * dx + dy * dy);
            switch (d.pattern)
            {
                case BallPattern.Sakura:
                {
                    c = Mix(Hx("#FFB7D2"), Hx("#F58DB5"), 1f - v);
                    float branch = Mathf.Abs(v - (0.30f + 0.06f * Mathf.Sin(u * 6.283f * 2f + 1f)));
                    if (branch < 0.012f) c = Hx("#8B4B5E");
                    for (int i = 0; i < 9; i++)
                    {
                        float cu = Mathf.Repeat(0.06f + i * 0.113f, 1f), cv = 0.28f + H(i, 3f) * 0.5f, sc = 0.055f + H(i, 7f) * 0.03f;
                        float ex = (u - cu) * 2f; ex -= Mathf.Round(ex / 2f) * 2f; float ey = v - cv;
                        float rr = Mathf.Sqrt(ex * ex + ey * ey), ang = Mathf.Atan2(ey, ex) + i;
                        float petal = sc * (0.62f + 0.38f * Mathf.Abs(Mathf.Cos(2.5f * ang)));
                        if (rr < petal) c = Mix(Hx("#FFF1F6"), Hx("#FFC3D8"), rr / petal * 0.7f);
                        if (rr < sc * 0.2f) c = Hx("#F2B94E");
                    }
                    return true;
                }
                case BallPattern.Toxic:
                {
                    float surf = 0.52f + 0.03f * Mathf.Sin(u * 6.283f * 3f);
                    c = Mix(Hx("#D7FF9C"), Hx("#6FD34A"), 1f - v);                // glass
                    if (v < surf)
                    {
                        float depth = (surf - v) / surf;
                        c = Mix(Hx("#39F04A"), Hx("#0E7A2C"), depth);
                        if (Mathf.Abs(v - surf) < 0.012f) c = Hx("#EFFFD8");
                        for (int i = 0; i < 10; i++)
                        {
                            float bu = H(i, 1f), bv = H(i, 5f) * surf * 0.9f, br = 0.025f + H(i, 9f) * 0.025f;
                            float bx = (u - bu) * 2f; bx -= Mathf.Round(bx / 2f) * 2f; float dd = Mathf.Sqrt(bx * bx + (v - bv) * (v - bv));
                            if (dd < br) c = Mix(c, Hx("#EFFFD8"), 0.35f);
                            if (dd < br && dd > br * 0.75f) c = Hx("#F4FFE6");
                        }
                    }
                    return true;
                }
                case BallPattern.Mirror:
                {
                    int tx = 18, ty = 9; float gx = u * tx, gy = v * ty; int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
                    float h = H(ix, iy), fx = gx - ix, fy = gy - iy;
                    string[] pal = { "#FF6BD6", "#6BD6FF", "#FFE36B", "#9B6BFF", "#6BFFB0", "#FF8F6B" };
                    Color t = Hx(pal[Mathf.FloorToInt(h * pal.Length) % pal.Length]);
                    float shade = 0.45f + 0.55f * H(ix + 3, iy + 8);
                    c = Mix(Hx("#8A90C8"), t, 0.55f) * shade + new Color(0.18f, 0.18f, 0.25f) * (1f - shade); c.a = 1f;
                    float lx = Mathf.Min(fx, 1f - fx), ly = Mathf.Min(fy, 1f - fy);
                    if (Mathf.Min(lx, ly) < 0.07f) c = Hx("#2A2F5C");
                    if (fx > 0.2f && fx < 0.45f && fy > 0.55f && fy < 0.8f) c = Mix(c, Color.white, 0.5f);
                    return true;
                }
                case BallPattern.Glitch:
                {
                    c = Mix(Hx("#2B3050"), Hx("#0A0C1E"), 1f - v);
                    int band = Mathf.FloorToInt(v * 26f); float hb = H(band, 4f), off = (H(band, 8f) - 0.5f) * 0.18f;
                    float uu = Mathf.Repeat(u + off, 1f);
                    if (hb > 0.62f && uu > 0.15f && uu < 0.85f) c = hb > 0.82f ? Hx("#00F0FF") : Hx("#FF2BD6");
                    if (hb > 0.9f && uu > 0.4f && uu < 0.62f) c = Color.white;
                    if (Mathf.Repeat(v * 64f, 1f) < 0.25f) c *= 0.82f; c.a = 1f;
                    float blk = H(Mathf.Floor(u * 22f), Mathf.Floor(v * 11f));
                    if (blk > 0.93f) c = Mix(c, Hx("#00F0FF"), 0.7f);
                    return true;
                }
                case BallPattern.Storm:
                {
                    c = Mix(Hx("#A6ABD8"), Hx("#4A4E86"), 1f - v);
                    float n = Fw(u, v, 5f); c = Mix(c, Hx("#D7DBF6"), Sm(0.52f, 0.8f, n) * 0.6f);
                    if (v < 0.35f) c = Mix(c, Hx("#2C2F5E"), 0.5f);
                    float bolt = Mathf.Abs(dx - 0.02f * Mathf.Sign(Mathf.Sin((dy + 0.5f) * 22f)) - (dy * -0.08f));
                    if (dy > -0.32f && dy < 0.14f && bolt < 0.02f) c = Hx("#FFE66B");
                    if (dy > -0.32f && dy < 0.14f && bolt < 0.05f) c = Add(c, Hx("#FFE66B"), 0.25f);
                    return true;
                }
                case BallPattern.Frostbite:
                {
                    float f1, e, id; Vor(u, v, 8, 5, out f1, out e, out id);
                    c = Mix(Hx("#F3FDFF"), Hx("#7FCBF2"), id * 0.8f);
                    c = Mix(c, Hx("#2F78D0"), (1f - v) * 0.45f);
                    if (e < 0.07f) c = Mix(c, Color.white, 0.9f);
                    c = Mix(c, Color.white, Sm(0.8f, 1f, Mathf.Max(v, 1f - v) * 1f) * 0.5f * Fw(u, v, 9f));
                    return true;
                }
                case BallPattern.Neon:
                {
                    c = Mix(Hx("#262B63"), Hx("#07091F"), 1f - v);
                    float[] cv = { 0.30f, 0.5f, 0.70f };
                    for (int i = 0; i < 3; i++)
                    {
                        float dd = Mathf.Abs(v - (cv[i] + 0.045f * Mathf.Sin(u * 6.283f * 2f + i * 2f)));
                        Color s = i == 1 ? Hx("#FF2BD6") : Hx("#00F0FF");
                        c = Add(c, s, Mathf.Exp(-dd * 70f) * 1.1f);
                        if (dd < 0.011f) c = Mix(c, Color.white, 0.75f);
                    }
                    return true;
                }
                case BallPattern.Starship:
                {
                    c = Mix(Hx("#FFFFFF"), Hx("#AEB6DA"), 1f - v);
                    if (v < 0.3f) c = Mix(Hx("#FF8A2B"), Hx("#E8392F"), v * 3f);
                    if (v > 0.66f && v < 0.72f) c = Hx("#E8392F");
                    float pl = Mathf.Abs(Mathf.Repeat(u * 10f, 1f) - 0.5f); if (pl > 0.47f && v > 0.3f) c = Mix(c, Hx("#6B739E"), 0.6f);
                    if (Mathf.Abs(dx) < 0.3f && dy > -0.02f && dy < 0.3f && ((dx * dx) / 0.07f + ((dy - 0.14f) * (dy - 0.14f)) / 0.04f) < 1f)
                        c = Mix(Hx("#1E3F95"), Hx("#7FD0FF"), Sm(-0.1f, 0.3f, dy - dx * 0.4f));
                    if (Mathf.Abs(dx + 0.12f) < 0.03f && dy > 0.12f && dy < 0.24f) c = Color.white;
                    return true;
                }
                case BallPattern.Phantom:
                {
                    float rim = Mathf.Abs(dy) * 1.6f;
                    c = Mix(Hx("#F4FFFF"), Hx("#7CD3F2"), rim);
                    c = Mix(c, Hx("#CFF6FF"), Sm(0.6f, 0.2f, r) * 0.9f);
                    float w = Fw(u * 3f, v * 3f, 2f); c = Mix(c, Hx("#9ADFF7"), Sm(0.5f, 0.8f, w) * 0.4f);
                    if (Dist(u, v, 0.455f, 0.58f) < 0.05f || Dist(u, v, 0.545f, 0.58f) < 0.05f) c = Hx("#1E3E5A");
                    if (Dist(u, v, 0.5f, 0.45f) < 0.045f && dy < -0.02f) c = Hx("#1E3E5A");
                    return true;
                }
                case BallPattern.Ocean:
                {
                    float surf = 0.56f + 0.04f * Mathf.Sin(u * 6.283f * 3f) + 0.015f * Mathf.Sin(u * 6.283f * 7f);
                    c = Mix(Hx("#E4FCFF"), Hx("#8FE0F2"), 1f - v);
                    if (v < surf)
                    {
                        float depth = (surf - v) / surf; c = Mix(Hx("#35C2E8"), Hx("#0B3F9A"), depth);
                        float rip = Mathf.Sin(v * 60f + u * 40f); if (rip > 0.92f) c = Mix(c, Hx("#B9F3FF"), 0.45f);
                        if (Mathf.Abs(v - surf) < 0.014f) c = Hx("#EFFFFF");
                        for (int i = 0; i < 7; i++) { float bx = (u - H(i, 2f)) * 2f; bx -= Mathf.Round(bx / 2f) * 2f; float by = H(i, 6f) * surf; float dd = Mathf.Sqrt(bx * bx + (v - by) * (v - by)); if (dd < 0.03f && dd > 0.02f) c = Hx("#EFFFFF"); }
                    }
                    return true;
                }
                case BallPattern.Meteor:
                {
                    float n = Fw(u, v, 6f); c = Mix(Hx("#8E7F8A"), Hx("#2A222C"), n * 1.2f);
                    for (int i = 0; i < 6; i++) { float cd = Dist(u, v, H(i, 1f), 0.2f + H(i, 4f) * 0.6f); float cr = 0.05f + H(i, 7f) * 0.05f; if (cd < cr) c = Mix(c, Hx("#150F18"), 0.8f - cd / cr * 0.4f); }
                    float heat = Sm(0.32f, 0.0f, v);                                   // leading (bottom) edge is hottest
                    float ridge = Mathf.Abs(Fw(u, v, 7f) - 0.5f);
                    if (ridge < 0.03f && v < 0.55f) c = Mix(c, Hx("#FF7A1F"), 0.8f);
                    c = Add(c, Hx("#FF6A1F"), heat * (0.5f + n * 0.7f));
                    return true;
                }
                case BallPattern.YinYang:
                {
                    c = Hx("#1C1E30"); float R = 0.42f;
                    if (r < R + 0.02f) c = Hx("#C9CCE0");
                    if (r < R)
                    {
                        bool black = dx > 0f; if (Mathf.Sqrt(dx * dx + (dy + R / 2f) * (dy + R / 2f)) < R / 2f) black = false; if (Mathf.Sqrt(dx * dx + (dy - R / 2f) * (dy - R / 2f)) < R / 2f) black = true;
                        // y axis in texture is up, flip so the symbol reads naturally
                        black = dx > 0f; float tu = Mathf.Sqrt(dx * dx + (dy - R / 2f) * (dy - R / 2f)), bt = Mathf.Sqrt(dx * dx + (dy + R / 2f) * (dy + R / 2f));
                        if (tu < R / 2f) black = false; if (bt < R / 2f) black = true;
                        if (tu < R / 7f) black = true; if (bt < R / 7f) black = false;
                        c = black ? Hx("#0E1020") : Hx("#F7F8FF");
                    }
                    return true;
                }
                case BallPattern.Inferno:
                {
                    c = Mix(Hx("#4A2E32"), Hx("#0C0607"), 1f - Fw(u, v, 5f) * 1.2f);
                    float ridge = Mathf.Abs(Fw(u, v, 4.5f) - 0.5f), r2 = Mathf.Abs(Fw(u + 0.3f, v * 1.1f, 7f) - 0.5f);
                    float lava = Mathf.Max(1f - ridge / 0.04f, (1f - r2 / 0.025f) * 0.8f); lava = Mathf.Clamp01(lava);
                    c = Mix(c, Mix(Hx("#FF5A12"), Hx("#FFE08A"), lava * lava), lava);
                    c = Add(c, Hx("#FF5A12"), Mathf.Clamp01(1f - ridge / 0.12f) * 0.25f);
                    return true;
                }
                case BallPattern.Thunder:
                {
                    c = Mix(Hx("#3A4A84"), Hx("#070A1E"), 1f - Fw(u, v, 4f) * 1.1f);
                    float r1 = Mathf.Abs(Fw(u, v, 5f) - 0.5f), r2 = Mathf.Abs(Fw(u * 1.3f + 0.4f, v * 1.2f, 8f) - 0.5f);
                    float vein = Mathf.Clamp01(Mathf.Max(1f - r1 / 0.03f, 1f - r2 / 0.02f));
                    c = Mix(c, Mix(Hx("#2FA8FF"), Hx("#E6F8FF"), vein * vein), vein);
                    c = Add(c, Hx("#2FA8FF"), Mathf.Clamp01(1f - r1 / 0.1f) * 0.3f);
                    return true;
                }
                case BallPattern.Cyber:
                {
                    c = Mix(Hx("#C7CEE6"), Hx("#59628A"), 1f - v * 0.9f);
                    float px = Mathf.Repeat(u * 8f, 1f), py = Mathf.Repeat(v * 4f, 1f);
                    float seam = Mathf.Min(Mathf.Min(px, 1f - px) * 0.5f, Mathf.Min(py, 1f - py) * 0.5f);
                    if (seam < 0.012f) c = Hx("#0B0F22");
                    else if (seam < 0.026f) c = Mix(Hx("#4FFFD0"), c, Sm(0.012f, 0.026f, seam));
                    int cell = Mathf.FloorToInt(u * 8f) + Mathf.FloorToInt(v * 4f) * 8;
                    c *= 0.82f + 0.3f * H(cell, 2f);
                    if (r < 0.14f) c = Hx("#0B0F22"); if (r < 0.1f) c = Mix(Hx("#0F6E5C"), Hx("#4FFFD0"), 1f - r / 0.1f);
                    if (r < 0.14f && r > 0.1f) c = Hx("#4FFFD0");
                    c.a = 1f; return true;
                }
                case BallPattern.Phoenix:
                {
                    c = Mix(Hx("#FFD23F"), Hx("#C4161C"), 1f - v);
                    float row = Mathf.Floor(v * 9f); float cu2 = Mathf.Repeat(u * 12f + (row % 2f) * 0.5f, 1f) - 0.5f, cv2 = Mathf.Repeat(v * 9f, 1f);
                    float feather = Mathf.Abs(cu2) * 1.6f + (1f - cv2) * 0.5f;
                    if (feather > 0.62f) c = Mix(c, Hx("#7A0E16"), 0.55f);
                    if (Mathf.Abs(cu2) < 0.03f && cv2 > 0.1f) c = Mix(c, Hx("#FFF0A0"), 0.6f);
                    if (Dist(u, v, 0.455f, 0.5f) < 0.045f || Dist(u, v, 0.545f, 0.5f) < 0.045f) c = Hx("#1A1015");
                    if (Dist(u, v, 0.462f, 0.515f) < 0.015f || Dist(u, v, 0.552f, 0.515f) < 0.015f) c = Color.white;
                    if (v > 0.38f && v < 0.47f && Mathf.Abs(dx) * 2.4f < (0.47f - v) * 1.3f + 0.012f) c = Hx("#FFB02E");
                    return true;
                }
                case BallPattern.Prism:
                {
                    float f1, e, id; Vor(u, v, 9, 5, out f1, out e, out id);
                    c = Color.HSVToRGB(Mathf.Repeat(id * 1.4f + u * 0.6f, 1f), 0.42f, 1f);
                    c *= 0.78f + 0.3f * H(id * 99f, 3f); c.a = 1f;
                    if (e < 0.06f) c = Mix(c, Color.white, 0.9f);
                    return true;
                }
                case BallPattern.Royale:
                {
                    c = Mix(Hx("#FFE79A"), Hx("#C98A18"), 1f - v);
                    float ring = Mathf.Abs(r - 0.32f); if (ring < 0.012f) c = Hx("#8A5A0C");
                    float ring2 = Mathf.Abs(r - 0.38f); if (ring2 < 0.006f) c = Hx("#FFF3C2");
                    // crown
                    float cx = dx, cy = dy;
                    if (cy > -0.14f && cy < 0.14f)
                    {
                        float topY = 0.04f + 0.1f * Mathf.Abs(Mathf.Sin((cx * 2.6f + 0.5f) * Mathf.PI * 1.5f)) * (1f - Mathf.Abs(cx) * 1.5f);
                        if (Mathf.Abs(cx) < 0.22f && cy > -0.1f && cy < topY) c = Hx("#FFF6CC");
                        if (Mathf.Abs(cx) < 0.22f && cy > -0.14f && cy < -0.1f) c = Hx("#FFF6CC");
                        if (Mathf.Abs(cx) < 0.225f && (cy > -0.145f && cy < -0.095f) && (Mathf.Abs(cy + 0.12f) > 0.02f)) c = Hx("#8A5A0C");
                    }
                    float fil = Mathf.Sin(u * 6.283f * 14f) * 0.5f + 0.5f; if (v < 0.22f && fil > 0.8f) c = Hx("#8A5A0C");
                    if (v > 0.8f) c = Mix(c, Hx("#FFF3C2"), 0.4f);
                    return true;
                }
                case BallPattern.Aurora:
                {
                    c = Mix(Hx("#14295F"), Hx("#050A22"), 1f - v);
                    float w1 = v - (0.55f + 0.1f * Mathf.Sin(u * 6.283f * 2f)), w2 = v - (0.38f + 0.08f * Mathf.Sin(u * 6.283f * 3f + 2f)), w3 = v - (0.7f + 0.06f * Mathf.Sin(u * 6.283f * 4f + 1f));
                    c = Add(c, Hx("#3CFFA8"), Mathf.Exp(-w1 * w1 * 260f) * 0.95f);
                    c = Add(c, Hx("#3AA8FF"), Mathf.Exp(-w2 * w2 * 300f) * 0.8f);
                    c = Add(c, Hx("#B06BFF"), Mathf.Exp(-w3 * w3 * 400f) * 0.8f);
                    if (H(Mathf.Floor(u * 70f), Mathf.Floor(v * 40f)) > 0.985f) c = Color.white;
                    return true;
                }
                case BallPattern.Dragon:
                {
                    float f1, e, id; Vor(u, v, 14, 7, out f1, out e, out id);
                    c = Mix(Hx("#2FA395"), Hx("#0C3040"), id * 0.9f); c = Mix(c, Hx("#7FE0C8"), Sm(0.5f, 0f, f1) * 0.3f);
                    if (e < 0.07f) c = Hx("#06222C");
                    float ridge = Mathf.Abs(Fw(u, v, 4f) - 0.5f); float cr = Mathf.Clamp01(1f - ridge / 0.022f);
                    c = Mix(c, Mix(Hx("#FF6A1F"), Hx("#FFE08A"), cr), cr);
                    return true;
                }
                case BallPattern.BlackHole:
                {
                    c = Mix(Hx("#16161F"), Hx("#000000"), 1f - v * 0.5f);
                    float sw = Fw(u * 2f, v * 2f, 3f); c = Add(c, Hx("#5B2A9E"), Sm(0.55f, 0.9f, sw) * 0.35f);
                    float disc = Mathf.Abs(v - 0.5f); c = Add(c, Hx("#FF9A2E"), Mathf.Exp(-disc * disc * 900f) * 0.55f);
                    return true;
                }
                case BallPattern.Solar:
                {
                    float f1, e, id; Vor(u, v, 14, 7, out f1, out e, out id);
                    c = Mix(Hx("#FFE27A"), Hx("#FF7A1F"), id * 0.9f);
                    c = Mix(c, Hx("#FFF7C4"), Sm(0.45f, 0f, f1) * 0.5f);
                    if (e < 0.08f) c = Mix(c, Hx("#E8531F"), 0.7f);
                    float n = Fw(u, v, 3f); if (n > 0.62f && Dist(u, v, 0.5f, 0.5f) > 0.12f) c = Mix(c, Hx("#8A2E0E"), 0.7f);
                    c.a = 1f; return true;
                }
                case BallPattern.Galaxy:
                {
                    c = Mix(Hx("#251F63"), Hx("#05061A"), 1f - v);
                    float ang = Mathf.Atan2(dy, dx), arm = Mathf.Sin(ang * 2f + Mathf.Log(r + 0.02f) * 5f) * 0.5f + 0.5f;
                    float body = Sm(0.45f, 0.0f, r) * Mathf.Pow(arm, 2f);
                    c = Add(c, Mix(Hx("#8F5BFF"), Hx("#4FC3FF"), r * 2f), body * 1.1f);
                    c = Add(c, Hx("#FFEAF6"), Sm(0.12f, 0.0f, r) * 0.9f);
                    if (H(Mathf.Floor(u * 90f), Mathf.Floor(v * 50f)) > 0.975f) c = Color.white;
                    c = Add(c, Hx("#FF6BD6"), Sm(0.6f, 0.9f, Fw(u + 0.3f, v, 4f)) * 0.18f);
                    return true;
                }
                case BallPattern.Diamond:
                {
                    float f1, e, id; Vor(u, v, 10, 5, out f1, out e, out id);
                    c = Mix(Hx("#EAF8FF"), Hx("#8EC6F2"), id); c *= 0.8f + 0.35f * H(id * 55f, 1f); c.a = 1f;
                    c = Mix(c, Hx("#FFFFFF"), Sm(0.35f, 0.0f, f1) * 0.5f);
                    if (e < 0.05f) c = Color.white;
                    return true;
                }
            }
            return false;
        }
    }
}
