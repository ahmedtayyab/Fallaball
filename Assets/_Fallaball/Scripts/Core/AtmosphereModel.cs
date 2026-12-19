using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fallaball.Core
{
    public enum TimeOfDay { Morning, Day, Golden, Sunset, Night, Sunrise }
    public enum WeatherKind { Clear, Cloudy, Fog, Rain, Aurora }

    [Serializable]
    public sealed class AtmosphereTuning
    {
        public float secondsPerPhase = 70f;
        public float transitionSeconds = 32f;
        public float weatherMinSeconds = 45f;
        public float weatherMaxSeconds = 90f;
        public float clearOpeningSeconds = 60f;
        [Tooltip("Fog never exceeds this so lanes stay readable.")] public float maxFog = 0.3f;
        [Tooltip("Rain overlay strength cap.")] public float maxRainDim = 0.18f;
        public TimeOfDay startTime = TimeOfDay.Day;
        public float weightClear = 0.45f, weightCloudy = 0.25f, weightFog = 0.12f, weightRain = 0.15f, weightAurora = 0.03f;
    }

    public struct AtmosphereState
    {
        public Color SkyTop, SkyMid, SkyBottom, Cloud, Light;
        public float LightIntensity, Fog, Rain, Aurora, CloudCover, Night;
        public TimeOfDay Time;
        public WeatherKind Weather;
    }

    /// <summary>
    /// Time of day and weather are two independent, deterministic schedules (function of run time + seed) that are blended
    /// smoothly. Both can be forced for debugging. Nothing here knows about Unity rendering.
    /// </summary>
    public sealed class AtmosphereModel
    {
        private struct Palette { public Color Top, Mid, Bottom, Cloud, Light; public float Intensity, Night; }
        private struct WeatherLook { public float Cloud, Fog, Rain, Aurora; }
        private struct Segment { public float Start, Duration; public WeatherKind Kind; }

        private static readonly Palette[] Palettes =
        {
            P("#FFB39A", "#FFE0C2", "#CDEBFF", "#FFF0E6", "#FFE6CC", 0.95f, 0f),   // Morning
            P("#0B2A78", "#1A55B8", "#2F86D8", "#4E86D6", "#FFF3DA", 0.95f, 0f),   // Day
            P("#FF9F55", "#FFD28A", "#FFF0C8", "#FFF1D0", "#FFCF8C", 1.00f, 0f),   // Golden hour
            P("#4E48C4", "#E8668A", "#FFB27A", "#FFCDBD", "#FF9A80", 0.85f, 0.35f),// Sunset
            P("#090D2B", "#1B2766", "#3A47A0", "#4F5BB0", "#8D98FF", 0.60f, 1f),   // Night
            P("#6A98E6", "#FFB4A6", "#FFE2B2", "#FFEBDD", "#FFC6B8", 0.90f, 0.3f)  // Sunrise
        };

        private readonly AtmosphereTuning _a;
        private readonly SeededRandom _rng;
        private readonly List<Segment> _schedule = new List<Segment>();
        public TimeOfDay? ForcedTime;
        public WeatherKind? ForcedWeather;

        public AtmosphereModel(AtmosphereTuning tuning, int seed)
        {
            _a = tuning;
            _rng = new SeededRandom(SeededRandom.Mix(seed, 0x5EED));
        }

        public AtmosphereState Evaluate(float t)
        {
            var s = new AtmosphereState();

            // ---- time of day
            Palette p;
            if (ForcedTime.HasValue) { p = Palettes[(int)ForcedTime.Value]; s.Time = ForcedTime.Value; }
            else
            {
                float phase = Mathf.Max(1f, _a.secondsPerPhase);
                int index = ((int)(t / phase) + (int)_a.startTime) % Palettes.Length;
                float into = t % phase;
                float blend = TransitionBlend(into, phase, _a.transitionSeconds);
                p = Lerp(Palettes[index], Palettes[(index + 1) % Palettes.Length], blend);
                s.Time = (TimeOfDay)(blend > 0.5f ? (index + 1) % Palettes.Length : index);
            }
            s.SkyTop = p.Top; s.SkyMid = p.Mid; s.SkyBottom = p.Bottom; s.Cloud = p.Cloud; s.Light = p.Light;
            s.LightIntensity = p.Intensity; s.Night = p.Night;

            // ---- weather
            WeatherLook look;
            if (ForcedWeather.HasValue) { look = Look(ForcedWeather.Value); s.Weather = ForcedWeather.Value; }
            else
            {
                EnsureSchedule(t + _a.weatherMaxSeconds);
                int i = FindSegment(t);
                var seg = _schedule[i];
                float blend = TransitionBlend(t - seg.Start, seg.Duration, _a.transitionSeconds);
                look = LerpLook(Look(seg.Kind), Look(_schedule[i + 1].Kind), blend);
                s.Weather = blend > 0.5f ? _schedule[i + 1].Kind : seg.Kind;
            }
            s.CloudCover = look.Cloud;
            s.Fog = Mathf.Min(look.Fog, _a.maxFog);
            s.Rain = look.Rain;
            s.Aurora = look.Aurora * s.Night; // aurora only shows at night
            return s;
        }

        // ---- Depth zones: the world follows a fixed, readable journey. Every ZoneLength metres the scene moves to the next zone
        // (time of day + weather + colour theme change together) and cross-fades over ZoneBlend metres either side of the border.
        public struct Zone { public string Name; public TimeOfDay Time; public WeatherKind Weather; public int Biome; }
        public const float ZoneLength = 400f, ZoneBlend = 60f;
        public static readonly Zone[] Zones =
        {
            new Zone { Name = "Sky Gardens",   Time = TimeOfDay.Day,     Weather = WeatherKind.Clear,  Biome = 0 },
            new Zone { Name = "Golden Orchard", Time = TimeOfDay.Golden,  Weather = WeatherKind.Cloudy, Biome = 1 },
            new Zone { Name = "Blossom Dusk",   Time = TimeOfDay.Sunset,  Weather = WeatherKind.Clear,  Biome = 3 },
            new Zone { Name = "Frost Night",    Time = TimeOfDay.Night,   Weather = WeatherKind.Aurora, Biome = 2 },
            new Zone { Name = "Lagoon Dawn",    Time = TimeOfDay.Sunrise, Weather = WeatherKind.Rain,   Biome = 4 }
        };

        /// <summary>Which zone the run is in, and how far (0-1) the scene has moved towards the next zone's look.</summary>
        public static void ZoneAt(double depth, out int zone, out float toNext)
        {
            double d = System.Math.Max(0.0, depth) + ZoneBlend;
            long k = (long)System.Math.Floor(d / ZoneLength);
            double rel = d - k * ZoneLength; // 0..ZoneLength; blend window is the last 2*ZoneBlend metres of the cell
            // cell k spans [k*L - B, (k+1)*L - B); inside it the transition INTO k occupies its first 2B metres
            zone = (int)(k % Zones.Length);
            toNext = 0f;
            if (k > 0 && rel < 2 * ZoneBlend) { zone = (int)((k - 1) % Zones.Length); toNext = Mathf.SmoothStep(0f, 1f, (float)(rel / (2 * ZoneBlend))); }
        }

        /// <summary>Depth-driven atmosphere. biomeFrom/biomeTo/biomeBlend describe the colour theme cross-fade.</summary>
        public AtmosphereState EvaluateAtDepth(double depth, out int zone, out int biomeFrom, out int biomeTo, out float biomeBlend)
        {
            ZoneAt(depth, out zone, out float t);
            var z0 = Zones[zone]; var z1 = Zones[(zone + 1) % Zones.Length];
            var p = Lerp(Palettes[(int)z0.Time], Palettes[(int)z1.Time], t);
            var look = LerpLook(Look(z0.Weather), Look(z1.Weather), t);
            if (ForcedTime.HasValue) p = Palettes[(int)ForcedTime.Value];
            if (ForcedWeather.HasValue) look = Look(ForcedWeather.Value);
            var s = new AtmosphereState
            {
                SkyTop = p.Top, SkyMid = p.Mid, SkyBottom = p.Bottom, Cloud = p.Cloud, Light = p.Light, LightIntensity = p.Intensity, Night = p.Night,
                Time = t > 0.5f ? z1.Time : z0.Time, Weather = t > 0.5f ? z1.Weather : z0.Weather,
                CloudCover = look.Cloud, Fog = Mathf.Min(look.Fog, _a.maxFog), Rain = look.Rain * 0.7f
            };
            s.Aurora = look.Aurora * s.Night;
            biomeFrom = z0.Biome; biomeTo = z1.Biome; biomeBlend = t;
            if (t > 0.5f) zone = (zone + 1) % Zones.Length; // reported zone flips at the midpoint of the transition
            return s;
        }

        private static float TransitionBlend(float into, float duration, float transition)
        {
            float start = duration - transition;
            return into <= start ? 0f : Mathf.SmoothStep(0f, 1f, (into - start) / Mathf.Max(0.01f, transition));
        }

        private void EnsureSchedule(float untilTime)
        {
            if (_schedule.Count == 0)
                _schedule.Add(new Segment { Start = 0f, Duration = _a.clearOpeningSeconds, Kind = WeatherKind.Clear });
            while (_schedule[_schedule.Count - 1].Start + _schedule[_schedule.Count - 1].Duration < untilTime || _schedule.Count < 2)
            {
                var last = _schedule[_schedule.Count - 1];
                _schedule.Add(new Segment
                {
                    Start = last.Start + last.Duration,
                    Duration = _rng.Range(_a.weatherMinSeconds, _a.weatherMaxSeconds),
                    Kind = PickWeather(last.Kind)
                });
            }
        }

        private WeatherKind PickWeather(WeatherKind previous)
        {
            float[] w = { _a.weightClear, _a.weightCloudy, _a.weightFog, _a.weightRain, _a.weightAurora };
            w[(int)previous] *= 0.2f; // discourage repeats
            float total = 0f;
            for (int i = 0; i < w.Length; i++) total += w[i];
            float roll = _rng.Value * total;
            for (int i = 0; i < w.Length; i++) { roll -= w[i]; if (roll <= 0f) return (WeatherKind)i; }
            return WeatherKind.Clear;
        }

        private int FindSegment(float t)
        {
            for (int i = 0; i < _schedule.Count - 1; i++)
                if (t < _schedule[i].Start + _schedule[i].Duration) return i;
            return _schedule.Count - 2;
        }

        private static WeatherLook Look(WeatherKind k)
        {
            switch (k)
            {
                case WeatherKind.Cloudy: return new WeatherLook { Cloud = 0.8f };
                case WeatherKind.Fog: return new WeatherLook { Cloud = 0.4f, Fog = 0.3f };
                case WeatherKind.Rain: return new WeatherLook { Cloud = 0.9f, Rain = 1f, Fog = 0.1f };
                case WeatherKind.Aurora: return new WeatherLook { Cloud = 0.15f, Aurora = 1f };
                default: return new WeatherLook { Cloud = 0.3f };
            }
        }

        private static WeatherLook LerpLook(WeatherLook a, WeatherLook b, float t) => new WeatherLook
        { Cloud = Mathf.Lerp(a.Cloud, b.Cloud, t), Fog = Mathf.Lerp(a.Fog, b.Fog, t), Rain = Mathf.Lerp(a.Rain, b.Rain, t), Aurora = Mathf.Lerp(a.Aurora, b.Aurora, t) };

        private static Palette Lerp(Palette a, Palette b, float t) => new Palette
        {
            Top = Color.Lerp(a.Top, b.Top, t), Mid = Color.Lerp(a.Mid, b.Mid, t), Bottom = Color.Lerp(a.Bottom, b.Bottom, t),
            Cloud = Color.Lerp(a.Cloud, b.Cloud, t), Light = Color.Lerp(a.Light, b.Light, t),
            Intensity = Mathf.Lerp(a.Intensity, b.Intensity, t), Night = Mathf.Lerp(a.Night, b.Night, t)
        };

        private static Palette P(string top, string mid, string bottom, string cloud, string light, float intensity, float night)
        {
            return new Palette { Top = C(top), Mid = C(mid), Bottom = C(bottom), Cloud = C(cloud), Light = C(light), Intensity = intensity, Night = night };
        }

        private static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
    }
}
