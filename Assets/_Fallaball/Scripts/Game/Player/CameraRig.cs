using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Perspective portrait camera (narrow FOV, so the field still reads as 2.5D while platforms show real depth and the backdrop parallaxes naturally). Keeps the ball in the upper-middle of the screen (about 38% from the top) so players see
    /// what is coming, eases into a slightly lower framing during Overdrive and supports small, setting-aware shake.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private const float BallScreenFractionFromTop = 0.38f;
        private const float MinOrthoSize = 8f;
        private const float WidthMargin = 0.9f;

        private Camera _cam;
        private MovementTuning _m;
        private SettingsData _settings;
        private float _overdrive, _overdriveTarget, _yVelocity, _shakeAmp, _shakeTime, _shakeDuration, _extraOffset;
        private float _currentY, _size = MinOrthoSize;
        private const float Fov = 32f;

        public Camera Camera => _cam;
        public float VisibleHeight => _size * 2f;
        /// <summary>Distance from the camera to the gameplay plane (z = 0).</summary>
        public float Distance => _size / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
        public float VisibleWidth => VisibleHeight * _cam.aspect;
        public float Y => _currentY;

        public void Build(MovementTuning movement, SettingsData settings)
        {
            _m = movement; _settings = settings;
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = gameObject.AddComponent<Camera>();
            _cam.orthographic = false; _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 1f; _cam.farClipPlane = 220f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.55f, 0.8f, 1f);
            transform.position = new Vector3(0f, 0f, -30f); RefreshSizeEarly();
            transform.rotation = Quaternion.identity;
            if (!gameObject.CompareTag("MainCamera")) gameObject.tag = "MainCamera";
            RefreshSize();
        }

        private void RefreshSizeEarly() { RefreshSize(); transform.position = new Vector3(0f, 0f, -Distance); }

        private void RefreshSize()
        {
            float aspect = Mathf.Max(0.2f, (float)Screen.width / Mathf.Max(1, Screen.height));
            float fitWidth = (_m.fieldHalfWidth * 2f + WidthMargin) / aspect * 0.5f;
            _size = Mathf.Max(MinOrthoSize, fitWidth) * (1f + 0.045f * _overdrive);
            _cam.fieldOfView = Fov;
        }

        public void SetOverdrive(float target) { _overdriveTarget = Mathf.Clamp01(target); }
        public void Shake(float amplitude, float duration)
        {
            if (_settings.reduceShake || _settings.reduceEffects) return;
            _shakeAmp = amplitude; _shakeDuration = duration; _shakeTime = duration;
        }

        public void Snap(float ballY)
        {
            _overdrive = _overdriveTarget = 0f;
            RefreshSize();
            _currentY = TargetY(ballY);
            _yVelocity = 0f;
            Apply(0f);
        }

        public void ShiftWorld(float deltaY) { _currentY += deltaY; Apply(0f); }

        private float TargetY(float ballY) => ballY - (0.5f - BallScreenFractionFromTop) * VisibleHeight - _extraOffset;

        public void Follow(float ballY, float dt)
        {
            _overdrive = Mathf.MoveTowards(_overdrive, _overdriveTarget, dt * 2.5f);
            RefreshSize();
            _extraOffset = Mathf.Lerp(0f, VisibleHeight * 0.05f, _overdrive); // ball sits a little higher while speeding: "pulled along" feel
            _currentY = Mathf.SmoothDamp(_currentY, TargetY(ballY), ref _yVelocity, 0.08f, Mathf.Infinity, dt);
            Apply(dt);
        }

        private void Apply(float dt)
        {
            float sx = 0f, sy = 0f;
            if (_shakeTime > 0f)
            {
                _shakeTime -= Mathf.Max(dt, Time.unscaledDeltaTime);
                float k = Mathf.Clamp01(_shakeTime / Mathf.Max(0.01f, _shakeDuration));
                sx = (Mathf.PerlinNoise(Time.unscaledTime * 40f, 0f) - 0.5f) * 2f * _shakeAmp * k;
                sy = (Mathf.PerlinNoise(0f, Time.unscaledTime * 40f) - 0.5f) * 2f * _shakeAmp * k;
            }
            transform.position = new Vector3(sx, _currentY + sy, -Distance);
        }
    }
}
