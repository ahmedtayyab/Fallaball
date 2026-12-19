using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace Fallaball.Game
{
    /// <summary>
    /// Off-screen 3D stage that renders the real ball (same mesh, shader, material and accessories as gameplay) into a RenderTexture
    /// for the store pop-up. Players can drag to spin it. The camera only renders while a preview is shown, so it costs nothing otherwise.
    /// </summary>
    public sealed class BallPreviewStage
    {
        private readonly MaterialLibrary _mats;
        private readonly GameObject _root;
        private readonly Camera _cam;
        private readonly Transform _spinner;
        private readonly MeshRenderer _ball;
        private Transform _acc;
        private RenderTexture _rt;
        private float _yaw = 20f, _pitch = 12f, _velocity = 24f;
        private BallDefinition _def;
        private bool _drag;

        public RenderTexture Texture => _rt;

        private const int Layer = 30;
        private static void SetLayer(GameObject go) { go.layer = Layer; foreach (Transform t in go.transform) SetLayer(t.gameObject); }

        public BallPreviewStage(MaterialLibrary mats, Camera mainCamera)
        {
            _mats = mats;
            _root = new GameObject("BallPreviewStage") { hideFlags = HideFlags.DontSave };
            _root.transform.position = new Vector3(3000f, 0f, 0f);
            _rt = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "BallPreview", antiAliasing = 2 };
            var cg = new GameObject("Cam"); cg.transform.SetParent(_root.transform, false); cg.transform.localPosition = new Vector3(0, 0, -6f);
            _cam = cg.AddComponent<Camera>();
            _cam.orthographic = true; _cam.orthographicSize = 0.62f; _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 20f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.targetTexture = _rt; _cam.enabled = false; _cam.cullingMask = 1 << Layer;
            if (mainCamera != null) mainCamera.cullingMask &= ~(1 << Layer);
            var ad = _cam.GetUniversalAdditionalCameraData(); ad.renderPostProcessing = false; ad.antialiasing = AntialiasingMode.None;
            _spinner = new GameObject("Spinner").transform; _spinner.SetParent(_root.transform, false);
            var b = new GameObject("Ball"); b.transform.SetParent(_spinner, false);
            b.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere; _ball = b.AddComponent<MeshRenderer>();
            _ball.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Show(BallDefinition def)
        {
            _def = def; _ball.sharedMaterial = _mats.Ball(def);
            if (_acc != null) Object.Destroy(_acc.gameObject);
            _acc = BallController.BuildAccessoryFor(_root.transform, def, _mats, 1f);
            SetLayer(_root);
            _cam.orthographicSize = def.accessory == BallAccessory.Ring ? 1.25f : def.accessory == BallAccessory.Disc ? 1.15f : 0.62f;
            _yaw = 20f; _pitch = 12f; _velocity = 24f; _drag = false;
            _cam.enabled = true; Update(0f);
        }

        public void Hide() { _cam.enabled = false; }

        public void Drag(Vector2 delta) { _drag = true; _yaw -= delta.x * 0.45f; _pitch = Mathf.Clamp(_pitch + delta.y * 0.3f, -50f, 50f); _velocity = -delta.x * 6f; }
        public void EndDrag() { _drag = false; }

        public void Update(float dt)
        {
            if (!_cam.enabled) return;
            if (!_drag) { _yaw += _velocity * dt; _velocity = Mathf.Lerp(_velocity, 24f, dt * 1.5f); }
            _spinner.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            if (_acc != null && _def != null && _def.accessory != BallAccessory.Fins) _acc.localRotation = Quaternion.Euler(Mathf.Sin(Time.unscaledTime * 1.7f) * 6f, 0f, Mathf.Sin(Time.unscaledTime * 1.1f) * 5f);
            if (_def != null && _def.pulseSpeed > 0f) _ball.sharedMaterial.SetColor("_EmissionColor", _def.glow * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * _def.pulseSpeed)));
        }
    }

    /// <summary>Drag-to-rotate surface for the preview image.</summary>
    public sealed class PreviewDrag : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        public BallPreviewStage Stage;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) { Stage?.Drag(e.delta); }
        public void OnEndDrag(PointerEventData e) { Stage?.EndDrag(); }
    }
}
