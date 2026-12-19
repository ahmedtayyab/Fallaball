using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Renders the world's mood: sky gradient, directional light, ambient, parallax clouds + floating islands, fog and rain.
    /// The "what is the weather at time t" decision is pure and deterministic (Core.AtmosphereModel); this class only presents it.
    /// </summary>
    public sealed class AtmosphereDirector
    {
        private struct Prop { public Transform T; public float Parallax, BaseY, X, Drift, Wrap; }

        private readonly MaterialLibrary _mats;
        private readonly CameraRig _camera;
        private readonly FxService _fx;
        private readonly Light _light;
        private readonly Transform _root;
        private readonly Transform _fog;
        private readonly MeshRenderer _skyRenderer, _fogRenderer;
        private readonly AtmosphereTuning _tuning;
        private AtmosphereModel _model;
        private readonly Prop[] _clouds, _islands;
        private readonly MeshRenderer[] _cloudRenderers;
        private float _time;
        public AtmosphereState Current { get; private set; }
        public double Depth { get; set; }

        // Depth biomes: the world's colours change every 450 m and cross-fade over the last 40% of each zone.
        private struct Biome { public Color Grass, Stone, Island; }
        private static readonly Biome[] Biomes =
        {
            new Biome { Grass = MaterialLibrary.Hex("#4FE3C0"), Stone = MaterialLibrary.Hex("#F2CD9C"), Island = MaterialLibrary.Hex("#5E86D2") },   // Meadow
            new Biome { Grass = MaterialLibrary.Hex("#F0A850"), Stone = MaterialLibrary.Hex("#EBCDA4"), Island = MaterialLibrary.Hex("#FFD9A0") },   // Autumn
            new Biome { Grass = MaterialLibrary.Hex("#D6F1FF"), Stone = MaterialLibrary.Hex("#DCE8F6"), Island = MaterialLibrary.Hex("#D0E6FF") },   // Frost
            new Biome { Grass = MaterialLibrary.Hex("#FF9FC8"), Stone = MaterialLibrary.Hex("#F8DCE8"), Island = MaterialLibrary.Hex("#FFC8E0") },   // Blossom
            new Biome { Grass = MaterialLibrary.Hex("#3FD4B4"), Stone = MaterialLibrary.Hex("#D2EADB"), Island = MaterialLibrary.Hex("#A8F0D8") }     // Lagoon
        };
        public int ZoneIndex { get; private set; }
        public string ZoneName => AtmosphereModel.Zones[ZoneIndex].Name;
        public event System.Action<int, string> ZoneEntered;
        private int _lastZone;

        private void ApplyBiome(AtmosphereState s, int from, int to, float blend)
        {
            var a = Biomes[from % Biomes.Length]; var b = Biomes[to % Biomes.Length];
            Color grass = Color.Lerp(a.Grass, b.Grass, blend), stone = Color.Lerp(a.Stone, b.Stone, blend), isl = Color.Lerp(a.Island, b.Island, blend);
            Tint(_mats.StoneTop, grass); Tint(_mats.Stone, stone);
            Color haze = Color.Lerp(s.SkyBottom, Color.white, 0.4f);
            for (int k = 0; k < _islandMats.Length; k++) _islandMats[k].SetColor("_BaseColor", Color.Lerp(isl, haze, 0.12f + k * 0.07f));
        }

        private static void Tint(Material m, Color c) { m.SetColor("_BaseColor", c); m.SetColor("_RimColor", Color.Lerp(c, Color.white, 0.55f)); }
        private Material[] _islandMats;

        public AtmosphereDirector(GameConfig cfg, MaterialLibrary mats, CameraRig camera, FxService fx, Light light, Transform parent)
        {
            _mats = mats; _camera = camera; _fx = fx; _light = light; _tuning = cfg.tuning.atmosphere;
            _root = new GameObject("Atmosphere").transform; _root.SetParent(parent, false);

            var sky = new GameObject("Sky");
            sky.transform.SetParent(camera.transform, false);
            sky.AddComponent<MeshFilter>().sharedMesh = MeshFactory.FullScreen;
            _skyRenderer = sky.AddComponent<MeshRenderer>(); _skyRenderer.sharedMaterial = mats.Sky;
            _skyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var fog = new GameObject("Fog");
            fog.transform.SetParent(_root, false);
            fog.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad;
            _fogRenderer = fog.AddComponent<MeshRenderer>(); _fogRenderer.sharedMaterial = new Material(mats.FlatAlpha) { name = "FogMat" };
            _fog = fog.transform;

            _islands = new Prop[9]; _islandMats = new Material[9];
            for (int i = 0; i < _islands.Length; i++)
            {
                var go = new GameObject("Island" + i);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Island;
                _islandMats[i] = new Material(mats.Island); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _islandMats[i]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float depth = 8f + i * 5f;
                float k = (camera.Distance + depth) / camera.Distance; // perspective compensation: keeps the designed on-screen size
                float scale = Random.Range(1.3f, 2.6f) * k;
                go.transform.localScale = new Vector3(scale, scale, scale * 0.5f);
                go.transform.rotation = Quaternion.Euler(-12f, Random.Range(0f, 360f), 0f);
                _islands[i] = new Prop { T = go.transform, Parallax = 1f, X = (i % 2 == 0 ? -1f : 1f) * Random.Range(3.2f, 7f) * k, BaseY = i * 11f, Wrap = 80f };
                go.transform.position = new Vector3(0, 0, depth);
            }

            _clouds = new Prop[6]; _cloudRenderers = new MeshRenderer[6];
            for (int i = 0; i < _clouds.Length; i++)
            {
                var go = new GameObject("Cloud" + i);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(mats.CloudAlpha); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _cloudRenderers[i] = r;
                float ck = (camera.Distance + 14f + i) / camera.Distance;
                float scale = Random.Range(5f, 9f) * ck;
                go.transform.localScale = new Vector3(scale, scale * 0.5f, 1f);
                _clouds[i] = new Prop { T = go.transform, Parallax = 1f, X = Random.Range(-6f, 6f) * ck, BaseY = i * 14f, Drift = Random.Range(0.1f, 0.35f) * (i % 2 == 0 ? 1 : -1), Wrap = 90f };
                go.transform.position = new Vector3(0, 0, 14f + i);
            }
        }

        public void Begin(int seed, bool forceClear = false)
        {
            _model = new AtmosphereModel(_tuning, seed);
            _time = 0f; _lastZone = 0; ZoneIndex = 0;
        }

        public void Force(TimeOfDay? time, WeatherKind? weather) { if (_model != null) { _model.ForcedTime = time; _model.ForcedWeather = weather; } }

        public void Update(float dt, float cameraY)
        {
            if (_model == null) return;
            _time += dt;
            var s = _model.EvaluateAtDepth(Depth, out int zone, out int bFrom, out int bTo, out float bBlend);
            Current = s;
            ZoneIndex = zone;
            if (zone != _lastZone) { _lastZone = zone; if (Depth > 50) ZoneEntered?.Invoke(zone, AtmosphereModel.Zones[zone].Name); }

            _mats.Sky.SetColor("_Top", s.SkyTop); _mats.Sky.SetColor("_Mid", s.SkyMid); _mats.Sky.SetColor("_Bottom", s.SkyBottom);
            _mats.Sky.SetFloat("_Night", s.Night); _mats.Sky.SetFloat("_Aurora", s.Aurora);
            _camera.Camera.backgroundColor = s.SkyMid;

            _light.color = s.Light; _light.intensity = s.LightIntensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(s.SkyMid, Color.white, 0.35f) * Mathf.Lerp(0.55f, 0.28f, s.Night);

            float cy = cameraY;
            float fogK = (_camera.Distance + 6f) / _camera.Distance;
            _fog.position = new Vector3(0f, cy, 6f);
            _fog.localScale = new Vector3(_camera.VisibleWidth * 1.3f * fogK, _camera.VisibleHeight * 1.3f * fogK, 1f);
            Color fogColor = Color.Lerp(s.SkyBottom, Color.white, 0.45f);
            fogColor.a = Mathf.Max(0.08f, Mathf.Min(s.Fog, _tuning.maxFog)); // constant light haze = depth, weather fog sits on top
            _fogRenderer.sharedMaterial.SetColor("_Color", fogColor);
            _fogRenderer.enabled = fogColor.a > 0.01f;

            for (int i = 0; i < _islands.Length; i++)
            {
                var p = _islands[i];
                float y = Wrap(p.BaseY + cy * (1f - p.Parallax), cy, p.Wrap);
                p.T.position = new Vector3(p.X, y, p.T.position.z);
            }
            for (int i = 0; i < _clouds.Length; i++)
            {
                var p = _clouds[i];
                p.X += p.Drift * dt; _clouds[i].X = Mathf.Repeat(p.X + 16f, 32f) - 16f;
                float y = Wrap(p.BaseY + cy * (1f - p.Parallax), cy, p.Wrap);
                p.T.position = new Vector3(_clouds[i].X, y, p.T.position.z);
                Color c = Color.Lerp(Color.white, s.Cloud, 0.92f); c.a = Mathf.Clamp01(0.4f + s.CloudCover * 0.5f) * 0.85f;
                _cloudRenderers[i].sharedMaterial.SetColor("_Color", c);
            }
            ApplyBiome(s, bFrom, bTo, bBlend);
            _fx.RainStrength = s.Rain;
        }

        /// <summary>Keeps a parallax prop within a window around the camera by wrapping its world Y.</summary>
        private static float Wrap(float y, float cameraY, float wrap) => cameraY + Mathf.Repeat(y - cameraY + wrap * 0.5f, wrap) - wrap * 0.5f;
    }
}
