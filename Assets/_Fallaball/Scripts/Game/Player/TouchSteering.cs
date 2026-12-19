using Fallaball.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fallaball.Game
{
    /// <summary>
    /// Relative one-finger drag: the ball follows the finger's horizontal movement, so you can steer from anywhere on the screen
    /// without covering the ball. The first touch in the top strip (pause button area) is ignored. Mouse and A/D keys work in the editor.
    /// </summary>
    public sealed class TouchSteering
    {
        private readonly MovementTuning _m;
        private readonly SettingsData _settings;
        private bool _ignoreThisPress;
        public float TargetX { get; private set; }

        public TouchSteering(MovementTuning movement, SettingsData settings) { _m = movement; _settings = settings; }

        public void Begin(float currentX) { TargetX = currentX; }

        public void Update(float dt)
        {
            float limit = _m.fieldHalfWidth;
            float worldPerPixel = _m.fieldHalfWidth * 2f * _m.dragGain * _settings.sensitivity / Mathf.Max(1, Screen.width);
            float deltaPx = 0f;

            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed)
            {
                var touch = ts.primaryTouch;
                if (touch.press.wasPressedThisFrame) _ignoreThisPress = touch.position.ReadValue().y > Screen.height * 0.9f;
                if (!_ignoreThisPress) deltaPx = touch.delta.ReadValue().x;
            }
            else if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame) _ignoreThisPress = Mouse.current.position.ReadValue().y > Screen.height * 0.9f;
                if (!_ignoreThisPress) deltaPx = Mouse.current.delta.ReadValue().x;
            }

            float key = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) key -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) key += 1f;
            }

            TargetX = Mathf.Clamp(TargetX + deltaPx * worldPerPixel + key * _m.maxLateralSpeed * 0.8f * dt, -limit, limit);
        }

        /// <summary>Used by tests / autoplay to steer without real input.</summary>
        public void SetTarget(float x) { TargetX = Mathf.Clamp(x, -_m.fieldHalfWidth, _m.fieldHalfWidth); }
    }
}
