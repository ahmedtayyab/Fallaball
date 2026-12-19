using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Fixed-capacity pool of simple particles drawn as ONE mesh / one draw call (CPU-simulated, allocation free).
    /// Used for sparkles, debris, rain, speed lines. Cheaper and easier to budget than many ParticleSystems on low-end phones.
    /// </summary>
    public sealed class QuadBatch
    {
        private struct P { public Vector2 Pos, Vel; public float W, H, Life, MaxLife, Gravity, Shrink, Rot, Spin; public Color Color; public float Z; }

        private readonly P[] _p;
        private readonly Mesh _mesh;
        private readonly Vector3[] _verts;
        private readonly Color[] _cols;
        private readonly int _cap;
        private int _next;
        public readonly GameObject Object;
        public int Capacity => _cap;
        public int ActiveCount { get; private set; }

        public QuadBatch(string name, Material material, int capacity, Transform parent, int sortingOrder = 0)
        {
            _cap = capacity; _p = new P[capacity];
            _verts = new Vector3[capacity * 4]; _cols = new Color[capacity * 4];
            var uv = new Vector2[capacity * 4]; var tris = new int[capacity * 6];
            for (int i = 0; i < capacity; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(0, 1); uv[i * 4 + 3] = new Vector2(1, 1);
                int t = i * 6, v = i * 4;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v + 2; tris[t + 4] = v + 3; tris[t + 5] = v + 1;
            }
            _mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            _mesh.MarkDynamic();
            _mesh.vertices = _verts; _mesh.uv = uv; _mesh.colors = _cols; _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            Object = new GameObject(name);
            Object.transform.SetParent(parent, false);
            Object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = Object.AddComponent<MeshRenderer>();
            r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingOrder = sortingOrder;
        }

        public void Emit(Vector2 pos, Vector2 vel, float w, float h, Color color, float life, float gravity = 0f, float shrink = 1f, float z = -1f, float spin = 0f)
        {
            ref P p = ref _p[_next];
            _next = (_next + 1) % _cap;
            p.Pos = pos; p.Vel = vel; p.W = w; p.H = h; p.Color = color; p.Life = p.MaxLife = life; p.Gravity = gravity; p.Shrink = shrink; p.Z = z; p.Spin = spin; p.Rot = 0f;
        }

        public void Shift(float dy) { for (int i = 0; i < _cap; i++) _p[i].Pos.y += dy; }

        public void Clear() { for (int i = 0; i < _cap; i++) _p[i].Life = 0f; Update(0f); }

        public void Update(float dt)
        {
            int active = 0;
            for (int i = 0; i < _cap; i++)
            {
                ref P p = ref _p[i];
                int v = i * 4;
                if (p.Life <= 0f) { _verts[v] = _verts[v + 1] = _verts[v + 2] = _verts[v + 3] = Vector3.zero; continue; }
                p.Life -= dt;
                if (p.Life <= 0f) { _verts[v] = _verts[v + 1] = _verts[v + 2] = _verts[v + 3] = Vector3.zero; continue; }
                active++;
                p.Vel.y -= p.Gravity * dt;
                p.Pos += p.Vel * dt; p.Rot += p.Spin * dt;
                float k = p.Life / p.MaxLife;
                float s = Mathf.Lerp(1f, k, p.Shrink);
                float hw = p.W * 0.5f * s, hh = p.H * 0.5f * s;
                float c = Mathf.Cos(p.Rot), sn = Mathf.Sin(p.Rot);
                Vector2 ax = new Vector2(c * hw, sn * hw), ay = new Vector2(-sn * hh, c * hh);
                _verts[v] = new Vector3(p.Pos.x - ax.x - ay.x, p.Pos.y - ax.y - ay.y, p.Z);
                _verts[v + 1] = new Vector3(p.Pos.x + ax.x - ay.x, p.Pos.y + ax.y - ay.y, p.Z);
                _verts[v + 2] = new Vector3(p.Pos.x - ax.x + ay.x, p.Pos.y - ax.y + ay.y, p.Z);
                _verts[v + 3] = new Vector3(p.Pos.x + ax.x + ay.x, p.Pos.y + ax.y + ay.y, p.Z);
                Color col = p.Color; col.a *= Mathf.Clamp01(k * 2.2f);
                _cols[v] = _cols[v + 1] = _cols[v + 2] = _cols[v + 3] = col;
            }
            ActiveCount = active;
            if (active == 0 && dt > 0f && _wasEmpty) return;
            _wasEmpty = active == 0;
            _mesh.vertices = _verts; _mesh.colors = _cols;
        }
        private bool _wasEmpty;
    }
}
