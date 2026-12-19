using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fallaball.Game
{
    /// <summary>
    /// Full-screen polish: soft bloom (coins, ball highlights and Overdrive glow), gentle vignette and a touch of colour grading.
    /// Built at runtime so no assets are required. Bloom is quarter-resolution with few iterations to stay cheap on phones and is
    /// switched off by the Low graphics tier or "Reduce effects".
    /// </summary>
    public sealed class PostFx
    {
        private readonly Volume _volume;
        private readonly Bloom _bloom;
        private readonly Vignette _vignette;
        private readonly ColorAdjustments _color;
        private float _boost, _boostTarget;
        private bool _bloomOn = true;

        public PostFx(Camera camera, Transform parent)
        {
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;

            var go = new GameObject("PostFx"); go.transform.SetParent(parent, false);
            _volume = go.AddComponent<Volume>(); _volume.isGlobal = true; _volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.name = "FallaballPostFx";
            _volume.sharedProfile = profile;

            _bloom = profile.Add<Bloom>(true);
            _bloom.threshold.Override(1.0f); _bloom.intensity.Override(0.45f); _bloom.scatter.Override(0.62f);
            _bloom.tint.Override(new Color(1f, 0.96f, 0.9f));
            _bloom.highQualityFiltering.Override(false); _bloom.downscale.Override(BloomDownscaleMode.Quarter); _bloom.maxIterations.Override(4);

            _vignette = profile.Add<Vignette>(true);
            _vignette.intensity.Override(0.3f); _vignette.smoothness.Override(0.55f); _vignette.rounded.Override(false);
            _vignette.color.Override(new Color(0.08f, 0.1f, 0.25f));

            _color = profile.Add<ColorAdjustments>(true);
            _color.postExposure.Override(0f); _color.contrast.Override(20f); _color.saturation.Override(20f);
        }

        public void SetEnabled(bool bloom) { _bloomOn = bloom; _bloom.active = bloom; }

        /// <summary>0..1: extra bloom while Overdrive is active; night scenes glow slightly more.</summary>
        public void Update(float dt, float overdrive, float night)
        {
            _boostTarget = overdrive;
            _boost = Mathf.MoveTowards(_boost, _boostTarget, dt * 2f);
            if (!_bloomOn) return;
            _bloom.intensity.value = 0.45f + 0.3f * night + 0.7f * _boost;
            _bloom.threshold.value = Mathf.Lerp(1.0f, 0.85f, night);
            _color.saturation.value = 20f + 14f * _boost;
        }
    }
}
