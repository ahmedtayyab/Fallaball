using System.Collections.Generic;
using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    public enum Voice { Overdrive, Shield, SecondChance, Revive, NewBest, LevelUp }

    public enum Sfx { Click, Coin, Shield, Heart, Overdrive, ShieldBreak, Smash, Death, Revive, LevelUp, Buy }

    /// <summary>Plays synthesised SFX through a small source pool and crossfades two music layers by run intensity.</summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const int SourceCount = 8;
        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private AudioSource[] _sources;
        private AudioSource _calm, _drive, _peak;
        private int _next;
        private SettingsData _settings;
        private float _intensity, _targetIntensity;

        public void Initialize(SettingsData settings)
        {
            _settings = settings;
            _clips[Sfx.Click] = Synth.Click(); _clips[Sfx.Coin] = Synth.Coin(); _clips[Sfx.Shield] = Synth.Shield(); _clips[Sfx.Heart] = Synth.Heart();
            _clips[Sfx.Overdrive] = Synth.Overdrive(); _clips[Sfx.ShieldBreak] = Synth.ShieldBreak(); _clips[Sfx.Smash] = Synth.Smash();
            _clips[Sfx.Death] = Synth.Death(); _clips[Sfx.Revive] = Synth.Revive(); _clips[Sfx.LevelUp] = Synth.LevelUp(); _clips[Sfx.Buy] = Synth.Buy();

            _sources = new AudioSource[SourceCount];
            for (int i = 0; i < SourceCount; i++) _sources[i] = NewSource(false);
            _calm = NewSource(true); _calm.clip = Synth.MusicCalm();
            _drive = NewSource(true); _drive.clip = Synth.MusicDrive();
            _peak = NewSource(true); _peak.clip = Synth.MusicPeak();
            double start = AudioSettings.dspTime + 0.2; // start layers on the same sample so they stay in sync
            _calm.PlayScheduled(start); _drive.PlayScheduled(start); _peak.PlayScheduled(start);
            ApplyVolumes();
        }

        private AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            return s;
        }

        private readonly Dictionary<Voice, AudioClip> _voices = new Dictionary<Voice, AudioClip>();
        private AudioSource _voiceSource;

        /// <summary>Announcer line (Resources/Voice/*.wav). Silent when the player turned voice-overs off or the clip is missing.</summary>
        public void Say(Voice v)
        {
            if (_settings == null || !_settings.voiceOvers) return;
            if (!_voices.TryGetValue(v, out var clip)) { clip = Resources.Load<AudioClip>("Voice/" + v.ToString().ToLowerInvariant()); _voices[v] = clip; }
            if (clip == null) return;
            if (_voiceSource == null) { _voiceSource = NewSource(false); }
            _voiceSource.clip = clip; _voiceSource.volume = Mathf.Clamp01(_settings.sfxVolume * 1.15f); _voiceSource.Play();
        }

        private readonly Dictionary<(SkinSound, bool), AudioClip> _skinClips = new Dictionary<(SkinSound, bool), AudioClip>();

        /// <summary>Plays the equipped skin's audio flavour on top of the normal sound. big = longer Overdrive accent.</summary>
        public void PlaySkin(SkinSound sound, bool big = false, float volume = 1f, float pitch = 1f)
        {
            if (_settings == null || sound == SkinSound.None) return;
            if (!_skinClips.TryGetValue((sound, big), out var clip)) { clip = SkinSynth.Build(sound, big); _skinClips[(sound, big)] = clip; }
            var s = _sources[_next]; _next = (_next + 1) % SourceCount;
            s.pitch = pitch; s.clip = clip; s.volume = _settings.sfxVolume * volume; s.Play();
        }

        public void Play(Sfx sfx, float pitch = 1f, float volume = 1f)
        {
            if (_settings == null || !_clips.TryGetValue(sfx, out var clip)) return;
            var s = _sources[_next]; _next = (_next + 1) % SourceCount;
            s.pitch = pitch; s.clip = clip; s.volume = _settings.sfxVolume * volume;
            s.Play();
        }

        /// <summary>0 = relaxed, 1 = Overdrive. Smoothly crossfades the drive layer.</summary>
        public void SetIntensity(float value) { _targetIntensity = Mathf.Clamp01(value); _targetPeak = 0f; _targetTempo = 0f; }

        /// <summary>Music follows progress: the drive layer fades in over the first 1200 m, the peak layer from 900 m to 2400 m, and the whole mix speeds up by up to 14% by 3000 m. Overdrive adds a burst on top.</summary>
        public void SetRun(float depth, float overdrive)
        {
            _targetIntensity = Mathf.Clamp01(Mathf.Max(overdrive, Mathf.InverseLerp(0f, 1200f, depth) * 0.85f));
            _targetPeak = Mathf.Clamp01(Mathf.Max(overdrive * 0.7f, Mathf.InverseLerp(900f, 2400f, depth)));
            _targetTempo = Mathf.Clamp01(depth / 3000f);
        }
        private float _targetPeak, _peakLevel, _targetTempo, _tempo;

        public void ApplyVolumes() => Update();

        private void Update()
        {
            if (_settings == null) return;
            _intensity = Mathf.MoveTowards(_intensity, _targetIntensity, Time.unscaledDeltaTime * 0.6f);
            _calm.volume = _settings.musicVolume * Mathf.Lerp(0.8f, 0.6f, _intensity);
            _drive.volume = _settings.musicVolume * _intensity * 0.85f;
            _peakLevel = Mathf.MoveTowards(_peakLevel, _targetPeak, Time.unscaledDeltaTime * 0.3f);
            _peak.volume = _settings.musicVolume * _peakLevel * 0.8f;
            _tempo = Mathf.MoveTowards(_tempo, _targetTempo, Time.unscaledDeltaTime * 0.05f);
            float pitch = 1f + 0.14f * _tempo;
            _calm.pitch = pitch; _drive.pitch = pitch; _peak.pitch = pitch;
        }
    }
}
