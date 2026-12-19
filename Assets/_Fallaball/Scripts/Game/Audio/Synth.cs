using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Original audio, synthesised at startup (no downloaded audio = no licensing risk, tiny APK).
    /// SFX are short bell/sweep/noise recipes; music is a seamless 16 s generative loop in two layers (calm + drive).
    /// </summary>
    public static class Synth
    {
        public const int Rate = 22050;
        private const float TwoPi = Mathf.PI * 2f;

        internal static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        internal static void Mix(float[] dst, float[] src, float startSec, float gain, bool wrap = false)
        {
            int start = Mathf.RoundToInt(startSec * Rate);
            for (int i = 0; i < src.Length; i++)
            {
                int j = start + i;
                if (j >= dst.Length) { if (!wrap) break; j %= dst.Length; }
                dst[j] += src[i] * gain;
            }
        }

        internal static float[] Bell(float freq, float dur, float decay = 5f)
        {
            var b = Buf(dur);
            float[] partials = { 1f, 2.01f, 3.76f, 5.4f };
            float[] amps = { 1f, 0.45f, 0.22f, 0.1f };
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int p = 0; p < partials.Length; p++) s += Mathf.Sin(TwoPi * freq * partials[p] * t) * amps[p] * Mathf.Exp(-t * decay * (1f + p * 0.7f));
                float attack = Mathf.Clamp01(t / 0.004f);
                b[i] = s * attack * 0.5f;
            }
            return b;
        }

        internal static float[] Sweep(float f0, float f1, float dur, float decay = 3f, float noiseMix = 0f)
        {
            var b = Buf(dur);
            float phase = 0f; var rng = new System.Random(5);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate, k = t / dur;
                float f = Mathf.Lerp(f0, f1, k);
                phase += TwoPi * f / Rate;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * decay);
                float n = ((float)rng.NextDouble() * 2f - 1f) * noiseMix;
                b[i] = (Mathf.Sin(phase) * (1f - noiseMix) + n) * env;
            }
            return b;
        }

        internal static float[] Noise(float dur, float decay, float lowpass, int seed = 1)
        {
            var b = Buf(dur); var rng = new System.Random(seed); float lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * lowpass;
                b[i] = lp * Mathf.Exp(-t * decay) * Mathf.Clamp01(t / 0.003f);
            }
            return b;
        }

        public static AudioClip Clip(string name, float[] data, bool loop = false)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -0.98f, 0.98f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------ SFX
        /// <summary>Clean tone with a hard 2 ms attack (crisp transient), exponential decay, optional triangle / square colour.</summary>
        internal static float[] Tone(float freq, float dur, float decay, float tri = 0f, float sq = 0f, float vibrato = 0f)
        {
            var b = Buf(dur);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float ph = freq * (t + vibrato * 0.0008f * Mathf.Sin(t * 40f));
                float sine = Mathf.Sin(TwoPi * ph);
                float triw = 2f * Mathf.Abs(2f * (ph - Mathf.Floor(ph + 0.5f))) - 1f;
                float sqw = Mathf.Sign(sine) * 0.5f;
                b[i] = (sine * (1f - tri - sq) + triw * tri + sqw * sq) * Mathf.Exp(-t * decay) * Mathf.Clamp01(t / 0.002f);
            }
            return b;
        }

        internal static float[] Tick(float dur = 0.012f, float gain = 1f) { var b = Noise(dur, 260f, 0.95f, 21); for (int i = 0; i < b.Length; i++) b[i] *= gain; return b; }

        public static AudioClip Click() { var b = Buf(0.07f); Mix(b, Tone(1500f, 0.07f, 70f, 0.3f), 0f, 0.5f); Mix(b, Tick(), 0f, 0.35f); return Clip("click", b); }

        /// <summary>Coin: bright but gentle two-note "ting" (G5 then C6), a tiny click transient, soft second partial.</summary>
        public static AudioClip Coin()
        {
            var b = Buf(0.2f);
            Mix(b, Tone(784f, 0.1f, 26f, 0.15f), 0f, 0.55f); Mix(b, Tone(1568f, 0.08f, 40f), 0f, 0.12f);
            Mix(b, Tone(1046.5f, 0.18f, 18f, 0.15f), 0.05f, 0.6f); Mix(b, Tone(2093f, 0.12f, 34f), 0.05f, 0.1f);
            Mix(b, Tick(0.008f), 0f, 0.18f);
            return Clip("coin", b);
        }

        /// <summary>Shield: airy rising glass-chime triplet over a short shimmer sweep.</summary>
        public static AudioClip Shield()
        {
            var b = Buf(0.7f);
            float[] n = { 659.25f, 830.6f, 987.8f, 1318.5f };
            for (int i = 0; i < n.Length; i++) Mix(b, Bell(n[i], 0.5f, 6f), i * 0.06f, 0.5f);
            Mix(b, Sweep(500f, 1800f, 0.35f, 6f, 0.12f), 0f, 0.18f);
            return Clip("shield", b);
        }

        /// <summary>Second chance: warm two-step "heartbeat" thump followed by a hopeful rising pair.</summary>
        public static AudioClip Heart()
        {
            var b = Buf(0.8f);
            Mix(b, Sweep(140f, 70f, 0.14f, 16f), 0f, 0.7f); Mix(b, Sweep(140f, 70f, 0.14f, 16f), 0.16f, 0.55f);
            Mix(b, Tone(587.33f, 0.4f, 7f, 0.25f), 0.3f, 0.5f); Mix(b, Tone(880f, 0.5f, 6f, 0.25f), 0.42f, 0.5f);
            return Clip("heart", b);
        }

        /// <summary>Overdrive: rising turbo whoosh with a bright power stab at the top.</summary>
        public static AudioClip Overdrive()
        {
            var b = Buf(1.0f);
            Mix(b, Sweep(120f, 1600f, 0.7f, 2.2f), 0f, 0.4f);
            Mix(b, Sweep(240f, 3200f, 0.7f, 2.4f, 0.1f), 0f, 0.15f);
            var whoosh = Noise(0.8f, 2.6f, 0.2f, 3); for (int i = 0; i < whoosh.Length; i++) whoosh[i] *= Mathf.Clamp01(i / (Rate * 0.5f)); Mix(b, whoosh, 0f, 0.5f);
            Mix(b, Tone(523.25f, 0.4f, 6f, 0f, 0.35f), 0.55f, 0.28f); Mix(b, Tone(783.99f, 0.4f, 6f, 0f, 0.35f), 0.55f, 0.24f); Mix(b, Tone(1046.5f, 0.4f, 6f, 0f, 0.35f), 0.55f, 0.2f);
            return Clip("overdrive", b);
        }

        /// <summary>Shield break: sharp glassy crack + falling shards.</summary>
        public static AudioClip ShieldBreak()
        {
            var b = Buf(0.6f);
            Mix(b, Tick(0.02f), 0f, 0.8f); Mix(b, Noise(0.25f, 14f, 0.8f, 9), 0f, 0.4f);
            float[] f = { 3200f, 2500f, 3800f, 2100f, 2900f, 1800f };
            for (int i = 0; i < f.Length; i++) Mix(b, Tone(f[i], 0.2f, 22f + i * 2f, 0.1f), 0.01f + i * 0.045f, 0.22f);
            Mix(b, Sweep(900f, 300f, 0.3f, 10f), 0f, 0.3f);
            return Clip("shieldbreak", b);
        }

        /// <summary>Crate smash: wood knock + crunchy low-passed debris.</summary>
        public static AudioClip Smash()
        {
            var b = Buf(0.45f);
            Mix(b, Sweep(190f, 60f, 0.2f, 14f), 0f, 0.75f);
            Mix(b, Tick(0.015f), 0f, 0.7f);
            Mix(b, Noise(0.3f, 11f, 0.45f, 4), 0.01f, 0.7f); Mix(b, Noise(0.2f, 16f, 0.6f, 8), 0.07f, 0.45f); Mix(b, Noise(0.15f, 20f, 0.7f, 12), 0.12f, 0.3f);
            return Clip("smash", b);
        }

        /// <summary>Death: heavy hit, falling wail, sub drop.</summary>
        public static AudioClip Death()
        {
            var b = Buf(0.9f);
            Mix(b, Tick(0.02f), 0f, 0.7f); Mix(b, Noise(0.35f, 10f, 0.4f, 6), 0f, 0.6f);
            Mix(b, Sweep(520f, 90f, 0.8f, 3f, 0.04f), 0.02f, 0.5f);
            Mix(b, Sweep(90f, 38f, 0.7f, 4f), 0.02f, 0.75f);
            return Clip("death", b);
        }

        public static AudioClip Revive()
        {
            var b = Buf(1.3f); float[] n = { 392f, 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < n.Length; i++) Mix(b, Tone(n[i], 0.6f, 5f, 0.3f), 0.05f + i * 0.09f, 0.45f);
            Mix(b, Sweep(200f, 900f, 0.5f, 4f), 0f, 0.2f);
            return Clip("revive", b);
        }

        public static AudioClip LevelUp()
        {
            var b = Buf(1.2f); float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
            for (int i = 0; i < n.Length; i++) { Mix(b, Tone(n[i], 0.5f, 6f, 0.25f), i * 0.08f, 0.4f); Mix(b, Bell(n[i] * 2f, 0.4f, 8f), i * 0.08f, 0.15f); }
            Mix(b, Tone(1046.5f, 0.7f, 3.5f, 0f, 0.3f), 0.4f, 0.2f);
            return Clip("levelup", b);
        }

        public static AudioClip Buy()
        {
            var b = Buf(0.5f);
            Mix(b, Tick(0.01f), 0f, 0.4f); Mix(b, Tone(1318.5f, 0.12f, 30f, 0.2f), 0.02f, 0.5f); Mix(b, Tone(1760f, 0.3f, 12f, 0.2f), 0.09f, 0.5f); Mix(b, Tone(2637f, 0.25f, 16f), 0.09f, 0.12f);
            return Clip("buy", b);
        }

        // ------------------------------------------------------------ music (seamless 12.8 s loop, 150 bpm, A minor: Am - F - C - G)
        private static readonly float[][] Chords =
        {
            new[] { 110.00f, 130.81f, 164.81f },  // Am  (A2 C3 E3)
            new[] { 87.31f, 110.00f, 130.81f },   // F   (F2 A2 C3)
            new[] { 130.81f, 164.81f, 196.00f },  // C   (C3 E3 G3)
            new[] { 98.00f, 123.47f, 146.83f }    // G   (G2 B2 D3)
        };
        public const float MusicSeconds = 12.8f;
        private const float Beat = 0.4f;

        /// <summary>Plucked, slightly detuned saw-ish voice: punchy and bright without being shrill.</summary>
        private static float[] Pluck(float freq, float dur, float decay, int harmonics, float brightDecay)
        {
            var b = Buf(dur);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int h = 1; h <= harmonics; h++)
                    s += (Mathf.Sin(TwoPi * freq * h * t) + 0.6f * Mathf.Sin(TwoPi * freq * 1.006f * h * t)) / h * Mathf.Exp(-t * brightDecay * (h - 1));
                b[i] = s * Mathf.Exp(-t * decay) * Mathf.Clamp01(t / 0.003f) * 0.45f;
            }
            return b;
        }

        private static readonly int[] ArpPattern = { 0, 1, 2, 1, 2, 1, 0, 1 };
        private static readonly int[] Melody = { 2, -1, 1, 2, -1, 2, 1, 0 }; // chord-tone indices per 8th note, -1 = rest

        /// <summary>Always-on groove: kick on every beat, off-beat hats, rolling 8th-note bass and a bright arpeggio.</summary>
        public static AudioClip MusicCalm()
        {
            var b = Buf(MusicSeconds);
            for (int beat = 0; beat < 32; beat++)
            {
                float t0 = beat * Beat;
                Mix(b, Sweep(150f, 45f, 0.2f, 12f), t0, 0.55f, true);                                    // kick
                Mix(b, Noise(0.05f, 70f, 0.9f, beat + 11), t0 + Beat * 0.5f, 0.16f, true);              // off-beat hat
            }
            for (int step = 0; step < 64; step++)
            {
                var chord = Chords[step / 16];
                float t0 = step * Beat * 0.5f;
                Mix(b, Pluck(chord[0], 0.24f, 9f, 6, 10f), t0, step % 2 == 0 ? 0.55f : 0.38f, true);     // bass
                if (step % 16 < 16) Mix(b, Pluck(chord[ArpPattern[step % 8]] * 4f, 0.28f, 7f, 5, 6f), t0, 0.3f, true); // arp
            }
            return Clip("music_calm", b, true);
        }

        /// <summary>Intensity layer, faded in as depth grows: snare, 16th hats, melody hook and an octave-up pulse.</summary>
        public static AudioClip MusicDrive()
        {
            var b = Buf(MusicSeconds);
            for (int beat = 0; beat < 32; beat++)
            {
                float t0 = beat * Beat;
                if (beat % 2 == 1) { Mix(b, Noise(0.14f, 22f, 0.55f, beat + 3), t0, 0.5f, true); Mix(b, Sweep(220f, 160f, 0.1f, 18f, 0.15f), t0, 0.35f, true); } // snare
                for (int k = 0; k < 4; k++) Mix(b, Noise(0.03f, 120f, 0.95f, beat * 4 + k), t0 + k * Beat * 0.25f, k % 2 == 0 ? 0.09f : 0.14f, true);      // 16th hats
            }
            for (int step = 0; step < 64; step++)
            {
                var chord = Chords[step / 16];
                int m = Melody[step % 8];
                if (m >= 0 && (step / 8) % 2 == 1) Mix(b, Pluck(chord[m] * 8f, 0.3f, 6f, 4, 5f), step * Beat * 0.5f, 0.3f, true);  // hook on alternate bars
                Mix(b, Pluck(chord[0] * 2f, 0.16f, 14f, 4, 12f), step * Beat * 0.5f, 0.22f, true);                                  // octave-up pulse
            }
            return Clip("music_drive", b, true);
        }

        /// <summary>Peak layer for deep runs: extra off-beat kick, rolling 16th lead arpeggio two octaves up and a sub-bass pulse.</summary>
        public static AudioClip MusicPeak()
        {
            var b = Buf(MusicSeconds);
            for (int beat = 0; beat < 32; beat++)
            {
                float t0 = beat * Beat;
                Mix(b, Sweep(170f, 48f, 0.16f, 14f), t0 + Beat * 0.5f, 0.42f, true);          // off-beat kick: four-on-the-floor becomes driving
                Mix(b, Noise(0.22f, 12f, 0.75f, beat + 5), t0 + Beat * 0.5f, 0.1f, true);    // open-hat swish
            }
            for (int step = 0; step < 64; step++)
            {
                var chord = Chords[step / 16];
                float t0 = step * Beat * 0.5f;
                for (int k = 0; k < 2; k++)
                    Mix(b, Pluck(chord[(step * 2 + k) % 3] * 8f, 0.12f, 16f, 3, 8f), t0 + k * Beat * 0.25f, 0.16f, true);  // 16th lead roll
                Mix(b, Pluck(chord[0] * 0.5f, 0.2f, 5f, 3, 14f), t0, 0.5f, true);                                          // sub pulse
            }
            return Clip("music_peak", b, true);
        }
    }
}
