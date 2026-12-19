using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Audio signatures for premium skins, synthesised from the same primitives as the rest of the SFX (no downloaded audio).
    /// Each SkinSound has a short pickup flavour layered under the normal coin sound, and a longer accent played when Overdrive starts.
    /// </summary>
    public static class SkinSynth
    {
        public static AudioClip Build(SkinSound s, bool big)
        {
            float len = big ? 0.9f : 0.26f;
            var b = Synth.Buf(len);
            var rnd = new System.Random((int)s * 31 + (big ? 7 : 1));
            switch (s)
            {
                case SkinSound.Crackle:
                    Synth.Mix(b, Synth.Sweep(big ? 70f : 220f, big ? 220f : 120f, big ? 0.5f : 0.1f, big ? 3f : 18f, 0.25f), 0f, 0.5f);
                    for (int i = 0; i < (big ? 9 : 3); i++) Synth.Mix(b, Synth.Noise(0.035f, 60f, 0.55f, 3 + i), (float)rnd.NextDouble() * (big ? 0.5f : 0.1f), 0.5f);
                    Synth.Mix(b, Synth.Bell(big ? 440f : 660f, big ? 0.6f : 0.18f, big ? 4f : 14f), 0.02f, 0.28f); break;
                case SkinSound.Zap:
                    for (int i = 0; i < (big ? 3 : 1); i++)
                    {
                        float t0 = i * 0.2f;
                        Synth.Mix(b, Synth.Sweep(2800f, 260f, 0.14f, 14f, 0.35f), t0, 0.5f);
                        Synth.Mix(b, Synth.Tone(1900f, 0.05f, 40f, 0f, 0.8f), t0, 0.18f);
                        Synth.Mix(b, Synth.Noise(0.03f, 80f, 0.9f, 4 + i), t0, 0.45f);
                    }
                    if (big) Synth.Mix(b, Synth.Sweep(90f, 50f, 0.6f, 4f), 0f, 0.4f); break;
                case SkinSound.Glass:
                {
                    float[] n = { 1760f, 2349f, 2793f, 3520f };
                    int cnt = big ? 4 : 2;
                    for (int i = 0; i < cnt; i++) Synth.Mix(b, Synth.Bell(n[i], big ? 0.7f : 0.22f, big ? 5f : 12f), i * (big ? 0.07f : 0.04f), 0.32f);
                    Synth.Mix(b, Synth.Tick(0.006f), 0f, 0.15f); break;
                }
                case SkinSound.Bubble:
                    for (int i = 0; i < (big ? 6 : 2); i++)
                    {
                        float f0 = 300f + (float)rnd.NextDouble() * 300f;
                        Synth.Mix(b, Synth.Sweep(f0, f0 * 2.6f, 0.09f, 30f), i * (big ? 0.11f : 0.06f), 0.45f);
                    }
                    break;
                case SkinSound.Digital:
                {
                    float[] n = { 880f, 1320f, 1760f, 1320f, 2640f, 1760f, 3520f };
                    int cnt = big ? 7 : 3;
                    for (int i = 0; i < cnt; i++) Synth.Mix(b, Synth.Tone(n[i], 0.045f, 30f, 0f, 0.9f), i * 0.035f, 0.22f);
                    Synth.Mix(b, Synth.Noise(0.02f, 120f, 0.95f, 9), 0f, 0.25f);
                    if (big) Synth.Mix(b, Synth.Sweep(200f, 2400f, 0.4f, 3f, 0.3f), 0.1f, 0.2f); break;
                }
                case SkinSound.Magic:
                {
                    float[] n = { 784f, 988f, 1319f, 1568f, 1976f, 2637f };
                    int cnt = big ? 6 : 3;
                    for (int i = 0; i < cnt; i++) { Synth.Mix(b, Synth.Bell(n[i], big ? 0.5f : 0.2f, big ? 6f : 12f), i * (big ? 0.08f : 0.05f), 0.3f); Synth.Mix(b, Synth.Bell(n[i] * 1.005f, big ? 0.5f : 0.2f, big ? 6f : 12f), i * (big ? 0.08f : 0.05f), 0.15f); }
                    break;
                }
                case SkinSound.Gold:
                    Synth.Mix(b, Synth.Bell(2093f, big ? 0.7f : 0.25f, big ? 4f : 9f), 0f, 0.3f); Synth.Mix(b, Synth.Bell(3136f, big ? 0.6f : 0.2f, 8f), 0.03f, 0.25f);
                    if (big) for (int i = 0; i < 5; i++) Synth.Mix(b, Synth.Bell(2349f + i * 260f, 0.3f, 10f), 0.1f + i * 0.07f, 0.2f);
                    Synth.Mix(b, Synth.Tick(0.007f), 0f, 0.2f); break;
                case SkinSound.Swell:
                    Synth.Mix(b, Synth.Sweep(big ? 60f : 110f, big ? 180f : 70f, big ? 0.8f : 0.2f, big ? 2f : 10f), 0f, 0.55f);
                    Synth.Mix(b, Synth.Bell(big ? 330f : 880f, big ? 0.8f : 0.2f, big ? 3f : 12f), big ? 0.3f : 0.02f, 0.22f); break;
                case SkinSound.Thrust:
                {
                    var w = Synth.Noise(big ? 0.8f : 0.2f, big ? 3f : 14f, 0.25f, 5); for (int i = 0; i < w.Length; i++) w[i] *= big ? Mathf.Clamp01(i / (Synth.Rate * 0.3f)) : 1f;
                    Synth.Mix(b, w, 0f, 0.55f); Synth.Mix(b, Synth.Sweep(180f, big ? 420f : 140f, big ? 0.7f : 0.15f, 4f), 0f, 0.3f); break;
                }
                case SkinSound.Gong:
                    Synth.Mix(b, Synth.Bell(big ? 196f : 392f, big ? 0.9f : 0.26f, big ? 2.5f : 8f), 0f, 0.45f); Synth.Mix(b, Synth.Bell(big ? 294f : 588f, big ? 0.8f : 0.2f, big ? 3f : 10f), 0.04f, 0.3f); break;
            }
            return Synth.Clip("skin_" + s + (big ? "_big" : ""), b);
        }
    }
}
