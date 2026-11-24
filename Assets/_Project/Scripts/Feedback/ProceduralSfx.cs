using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Synthesises every sound effect at startup, so the project ships with no third-party audio.
    /// ponytail: tiny additive synth; swap in recorded SFX if the sound design matters more than zero dependencies.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int Rate = 44100;

        public static AudioClip Hit() => Make("sfx_hit", 0.12f, (t, i) =>
            Sweep(t, 950f, 220f, 0.12f) * Decay(t, 28f) * 0.9f + Noise(i) * Decay(t, 120f) * 0.6f);

        public static AudioClip SweetHit() => Make("sfx_hit_sweet", 0.22f, (t, i) =>
            Sweep(t, 1200f, 300f, 0.1f) * Decay(t, 22f) * 0.8f + Noise(i) * Decay(t, 140f) * 0.5f +
            Mathf.Sin(2f * Mathf.PI * 1760f * t) * Decay(t, 14f) * 0.25f);

        public static AudioClip Bounce() => Make("sfx_bounce", 0.06f, (t, i) =>
            Sweep(t, 420f, 180f, 0.06f) * Decay(t, 60f) + Noise(i) * Decay(t, 200f) * 0.3f);

        public static AudioClip Serve() => Make("sfx_serve", 0.16f, (t, i) =>
            Mathf.Sin(2f * Mathf.PI * 110f * t) * Decay(t, 25f) + Noise(i) * Decay(t, 40f) * 0.5f);

        public static AudioClip Net() => Make("sfx_net", 0.14f, (t, i) =>
            Mathf.Sin(2f * Mathf.PI * 85f * t) * Decay(t, 30f) * 0.8f + Noise(i) * Decay(t, 60f) * 0.25f);

        public static AudioClip Target() => Arpeggio("sfx_target", 0.07f, 1046.5f, 1318.5f, 1568f);

        public static AudioClip Golden() => Arpeggio("sfx_golden", 0.06f, 1046.5f, 1318.5f, 1568f, 2093f, 2637f);

        public static AudioClip Miss() => Make("sfx_miss", 0.3f, (t, _) =>
            Square(Sweep01(t, 320f, 110f, 0.3f)) * Decay(t, 8f) * 0.25f);

        public static AudioClip Beep() => Make("sfx_beep", 0.12f, (t, _) => Mathf.Sin(2f * Mathf.PI * 880f * t) * Decay(t, 18f));

        public static AudioClip Go() => Make("sfx_go", 0.35f, (t, _) =>
            (Mathf.Sin(2f * Mathf.PI * 1320f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1980f * t)) * Decay(t, 7f) * 0.6f);

        public static AudioClip Button() => Make("sfx_button", 0.09f, (t, _) => Sweep(t, 600f, 950f, 0.09f) * Decay(t, 25f));

        public static AudioClip Fanfare() => Arpeggio("sfx_fanfare", 0.12f, 784f, 1046.5f, 1318.5f, 1568f);

        private delegate float Sample(float time, int index);

        private static AudioClip Make(string name, float duration, Sample sample)
        {
            int count = Mathf.CeilToInt(duration * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / Rate;
                float fadeOut = Mathf.Clamp01((count - i) / (Rate * 0.005f)); // 5 ms tail, no click
                data[i] = Mathf.Clamp(sample(t, i) * fadeOut, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Arpeggio(string name, float noteLength, params float[] notes) =>
            Make(name, noteLength * notes.Length + 0.15f, (t, _) =>
            {
                int note = Mathf.Min((int)(t / noteLength), notes.Length - 1);
                float local = t - note * noteLength;
                float f = notes[note];
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * Decay(local, 9f) * 0.45f;
            });

        // Phase-correct linear chirp from f0 to f1 over `length` seconds.
        private static float Sweep(float t, float f0, float f1, float length) => Mathf.Sin(2f * Mathf.PI * Sweep01(t, f0, f1, length));

        private static float Sweep01(float t, float f0, float f1, float length)
        {
            float k = (f1 - f0) / length;
            return f0 * t + 0.5f * k * t * t;
        }

        private static float Square(float phase) => phase - Mathf.Floor(phase) < 0.5f ? 1f : -1f;

        private static float Decay(float t, float rate) => Mathf.Exp(-rate * t);

        // Deterministic white noise (hash), so clips are identical every run.
        private static float Noise(int i)
        {
            uint x = (uint)i * 747796405u + 2891336453u;
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            return ((x >> 22) ^ x) / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
