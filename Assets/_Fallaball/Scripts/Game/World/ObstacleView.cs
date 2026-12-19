using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>Visual + collision shape of one hazard. Pooled; Setup() re-targets it to a new spec.</summary>
    public sealed class ObstacleView : MonoBehaviour
    {
        private Transform _body, _lip, _capA, _capB, _chev;
        private MeshRenderer _chevRenderer;
        private MeshRenderer _bodyRenderer, _lipRenderer;
        private MaterialLibrary _mats;

        public ObstacleSpec Spec { get; private set; }
        public float ChunkTopY { get; set; }
        public bool Alive { get; private set; }
        public bool IsAnimated => Spec.Kind == ObstacleKind.Mover || Spec.Kind == ObstacleKind.Rotor || Spec.Kind == ObstacleKind.Gate;

        public static ObstacleView Create(MaterialLibrary mats)
        {
            var go = new GameObject("Obstacle");
            var view = go.AddComponent<ObstacleView>();
            view._mats = mats;
            view._body = NewPart(go.transform, "Body", out view._bodyRenderer);
            view._lip = NewPart(go.transform, "Lip", out view._lipRenderer);
            view._capA = NewPart(go.transform, "CapA", out var capR); capR.sharedMaterial = mats.Steel;
            view._capB = NewPart(go.transform, "CapB", out var capR2); capR2.sharedMaterial = mats.Steel;
            view._chev = NewPart(go.transform, "Chevrons", out view._chevRenderer); view._chevRenderer.sharedMaterial = mats.Chevron;
            view._chev.GetComponent<MeshFilter>().sharedMesh = MeshFactory.Quad;
            return view;
        }

        private static Transform NewPart(Transform parent, string name, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cube;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        public void Setup(in ObstacleSpec spec, float chunkTopY)
        {
            Spec = spec; ChunkTopY = chunkTopY; Alive = true;
            float depth = spec.Kind == ObstacleKind.Rotor ? 0.9f : 1.1f;
            _body.localScale = new Vector3(spec.Width, spec.Height, depth);
            bool hazard = spec.Kind == ObstacleKind.Mover || spec.Kind == ObstacleKind.Rotor || spec.Kind == ObstacleKind.Gate;
            bool mover = spec.Kind == ObstacleKind.Mover;
            _bodyRenderer.sharedMaterial = mover ? _mats.Steel : hazard ? _mats.Hazard : spec.Kind == ObstacleKind.Breakable ? _mats.Crate : _mats.Stone;
            _capA.gameObject.SetActive(mover); _capB.gameObject.SetActive(mover); _chev.gameObject.SetActive(mover);
            if (mover)
            {
                var capScale = new Vector3(0.26f, spec.Height * 1.3f, depth * 1.15f);
                _capA.localScale = _capB.localScale = capScale;
                _capA.localPosition = new Vector3(-spec.Width * 0.5f, 0, 0); _capB.localPosition = new Vector3(spec.Width * 0.5f, 0, 0);
                _chev.localScale = new Vector3(spec.Width * 0.8f, spec.Height * 0.6f, 1f); _chev.localPosition = new Vector3(0, 0, -depth * 0.5f - 0.02f);
            }
            bool lip = !hazard;
            _lip.gameObject.SetActive(lip);
            if (lip)
            {
                _lip.localScale = new Vector3(spec.Width + 0.14f, 0.26f, depth + 0.16f);
                _lip.localPosition = new Vector3(0, spec.Height * 0.5f, 0);
                _lipRenderer.sharedMaterial = spec.Kind == ObstacleKind.Breakable ? _mats.CrateTop : _mats.StoneTop;
            }
            Tick(0f);
        }

        /// <summary>World-space collision box at the given run time.</summary>
        public Box WorldBox(float time)
        {
            Box b = Spec.BoxAt(time);
            b.Center.y += ChunkTopY;
            return b;
        }

        public void Tick(float time)
        {
            Box b = WorldBox(time);
            transform.localPosition = new Vector3(b.Center.x, b.Center.y, 0f);
            transform.localRotation = Quaternion.Euler(0, 0, b.RotationDeg);
        }

        public void Smash() { Alive = false; }
    }
}
