using System.Collections.Generic;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>Shared meshes (created once). Everything in Fallaball is built from a handful of low-poly meshes.</summary>
    public static class MeshFactory
    {
        private static Mesh _cube, _sphere, _quad, _island, _fullscreen;

        public static Mesh Cube => _cube != null ? _cube : _cube = Builtin(PrimitiveType.Cube);
        public static Mesh Sphere => _sphere != null ? _sphere : _sphere = Builtin(PrimitiveType.Sphere);

        private static Mesh Builtin(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
            return mesh;
        }

        private static Mesh _coin;
        /// <summary>Minted coin: unit radius, +-1 thick along Z, chamfered rim, planar UVs on both faces (for an embossed texture), face towards -Z.</summary>
        public static Mesh Coin
        {
            get
            {
                if (_coin != null) return _coin;
                const int n = 28; var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                // rings: (radius, z, normalXY, normalZ)  front face (z=-1), chamfer, side, chamfer, back face
                float[] rr = { 0f, 0.86f, 1f, 1f, 0.86f, 0f };
                float[] zz = { -1f, -1f, -0.7f, 0.7f, 1f, 1f };
                Vector2[] nn = { new Vector2(0, -1), new Vector2(0.45f, -0.9f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.45f, 0.9f), new Vector2(0, 1) };
                for (int r = 0; r < rr.Length; r++)
                    for (int i = 0; i <= n; i++)
                    {
                        float a = i / (float)n * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        v.Add(new Vector3(c * rr[r], s * rr[r], zz[r]));
                        var nv = new Vector3(c * nn[r].x, s * nn[r].x, nn[r].y).normalized; nr.Add(nv);
                        bool front = r <= 1, back = r >= 4; float rad = Mathf.Min(1f, rr[r]);
                        uv.Add(front || back ? new Vector2(0.5f + c * rad * 0.5f * (back ? -1f : 1f), 0.5f + s * rad * 0.5f) : new Vector2(i / (float)n, 0.02f));
                    }
                for (int r = 0; r < rr.Length - 1; r++)
                    for (int i = 0; i < n; i++)
                    {
                        int a = r * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                        tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
                    }
                _coin = new Mesh { name = "FB_Coin" };
                _coin.SetVertices(v); _coin.SetNormals(nr); _coin.SetUVs(0, uv); _coin.SetTriangles(tri, 0);
                var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; _coin.colors = cols;
                _coin.RecalculateBounds();
                return _coin;
            }
        }

        /// <summary>Unit quad facing -Z with UVs (0..1).</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "FB_Quad" };
                _quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
                _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                _quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                _quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        /// <summary>Quad with enormous bounds so it is never frustum-culled (used by the full-screen sky shader).</summary>
        public static Mesh FullScreen
        {
            get
            {
                if (_fullscreen != null) return _fullscreen;
                _fullscreen = Object.Instantiate(Quad);
                _fullscreen.name = "FB_FullScreen";
                _fullscreen.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                return _fullscreen;
            }
        }

        /// <summary>Floating island: flat grassy top disc + inverted rocky cone (lathe), 10 segments.</summary>
        public static Mesh Island
        {
            get
            {
                if (_island != null) return _island;
                const int seg = 10;
                var v = new System.Collections.Generic.List<Vector3>();
                var c = new System.Collections.Generic.List<Color>();
                var t = new System.Collections.Generic.List<int>();
                // profile rings (radius, y, colour)
                (float r, float y, Color col)[] ring =
                {
                    (0.0f, 0.12f, new Color(.55f, .85f, .5f)), (0.95f, 0.10f, new Color(.55f, .85f, .5f)),
                    (1.0f, 0.0f, new Color(.45f, .7f, .4f)), (0.9f, -0.18f, new Color(.78f, .66f, .5f)),
                    (0.5f, -0.75f, new Color(.66f, .55f, .42f)), (0.0f, -1.2f, new Color(.58f, .48f, .38f))
                };
                for (int i = 0; i < ring.Length; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        float a = s / (float)seg * Mathf.PI * 2f;
                        float jitter = i > 1 && i < ring.Length - 1 ? 1f + 0.08f * Mathf.Sin(s * 2.3f + i) : 1f;
                        v.Add(new Vector3(Mathf.Cos(a) * ring[i].r * jitter, ring[i].y, Mathf.Sin(a) * ring[i].r * jitter));
                        c.Add(ring[i].col);
                    }
                for (int i = 0; i < ring.Length - 1; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = i * seg + s, b = i * seg + (s + 1) % seg, a2 = (i + 1) * seg + s, b2 = (i + 1) * seg + (s + 1) % seg;
                        t.AddRange(new[] { a, a2, b, b, a2, b2 });
                    }
                _island = new Mesh { name = "FB_Island" };
                _island.SetVertices(v); _island.SetColors(c); _island.SetTriangles(t, 0);
                _island.RecalculateNormals(); _island.RecalculateBounds();
                return _island;
            }
        }
    }
}
