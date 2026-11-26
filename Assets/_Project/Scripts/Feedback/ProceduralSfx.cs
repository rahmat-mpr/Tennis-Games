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

        // ---- Player ----

        /// <summary>Racket cutting the air: noise through a band that sweeps up and back down.</summary>
        public static AudioClip Whoosh()
        {
            float lp = 0f, lp2 = 0f;
            const float length = 0.28f;
            return Make("sfx_whoosh", length, (t, i) =>
            {
                float k = t / length;
                float cutoff = 0.04f + 0.25f * Mathf.Sin(Mathf.PI * k); // filter opens mid-swing
                lp += cutoff * (Noise(i) - lp);
                lp2 += 0.02f * (lp - lp2);
                return (lp - lp2) * Mathf.Sin(Mathf.PI * k) * 1.4f;
            });
        }

        /// <summary>
        /// Effort grunt ("hah!" / "akh!"): a falling glottal buzz through two vowel formants plus breath.
        /// pitch &gt; 1 gives a higher voice, so a few variants avoid the machine-gun repeat.
        /// </summary>
        public static AudioClip Grunt(float pitch, float vowelShift)
        {
            var f1 = new Resonator(750f * vowelShift, 0.985f);
            var f2 = new Resonator(1250f * vowelShift, 0.98f);
            float phase = 0f;
            const float length = 0.34f;
            return Make($"sfx_grunt_{pitch:0.00}", length, (t, i) =>
            {
                float f0 = (175f - 60f * t / length) * pitch;
                phase += f0 / Rate;
                float buzz = 2f * (phase - Mathf.Floor(phase)) - 1f; // sawtooth glottal source
                float source = buzz * 0.6f + Noise(i) * 0.25f;
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-6f * t);
                return (f1.Process(source) * 0.9f + f2.Process(source) * 0.6f) * env * 0.12f;
            });
        }

        /// <summary>Umpire's pea whistle: a high tone trilled by the rolling pea.</summary>
        public static AudioClip Whistle() => Make("sfx_whistle", 0.8f, (t, _) =>
        {
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.8f - t) / 0.1f);
            float trill = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 32f * t);
            float f = 2900f + 60f * Mathf.Sin(2f * Mathf.PI * 32f * t);
            return Mathf.Sin(2f * Mathf.PI * f * t) * trill * env * 0.5f;
        });

        /// <summary>Two-pole resonant band-pass, enough for a vowel formant.</summary>
        private sealed class Resonator
        {
            private readonly float _a1, _a2, _gain;
            private float _y1, _y2;

            public Resonator(float frequency, float r)
            {
                _a1 = 2f * r * Mathf.Cos(2f * Mathf.PI * frequency / Rate);
                _a2 = -r * r;
                _gain = 1f - r;
            }

            public float Process(float x)
            {
                float y = _gain * x + _a1 * _y1 + _a2 * _y2;
                _y2 = _y1;
                _y1 = y;
                return y * 8f;
            }
        }

        // ---- Crowd ----

        /// <summary>Seamless 4 s murmur: low-passed noise with slow swells; the tail is cross-faded into the head.</summary>
        public static AudioClip CrowdMurmur()
        {
            const float seconds = 4f, fade = 0.5f;
            int n = (int)(seconds * Rate), f = (int)(fade * Rate);
            var raw = new float[n + f];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = (float)i / Rate;
                lp += 0.08f * (Noise(i) - lp);
                lp2 += 0.08f * (lp - lp2);
                float swell = 0.7f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t) + 0.1f * Mathf.Sin(2f * Mathf.PI * 1.3f * t);
                raw[i] = lp2 * swell * 3.5f;
            }
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < f) v = Mathf.Lerp(raw[n + i], v, (float)i / f);
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            return ToClip("sfx_crowd_murmur", data);
        }

        /// <summary>Crowd roar: band-limited noise swell, a few "whoo" voices and a burst of claps.</summary>
        public static AudioClip Cheer()
        {
            float lp = 0f, hp = 0f;
            return Make("sfx_crowd_cheer", 2.4f, (t, i) =>
            {
                float env = Mathf.Clamp01(t / 0.2f) * Mathf.Exp(-1.3f * Mathf.Max(0f, t - 0.3f));
                lp += 0.25f * (Noise(i) - lp);
                hp += 0.02f * (lp - hp);
                float roar = (lp - hp) * 1.6f;
                float whoo = 0f;
                for (int v = 0; v < 4; v++)
                {
                    float f = 380f + v * 70f + 120f * Mathf.Clamp01(t / 0.6f);
                    whoo += Mathf.Sin(2f * Mathf.PI * f * t + 6f * Mathf.Sin(2f * Mathf.PI * (5f + v) * t));
                }
                return (roar + whoo * 0.04f) * env + Claps(t, i, 18f) * env * 0.6f;
            });
        }

        /// <summary>Disappointed "aww": detuned voices sliding down under soft noise.</summary>
        public static AudioClip Aww()
        {
            float lp = 0f;
            return Make("sfx_crowd_aww", 1.4f, (t, i) =>
            {
                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-2.2f * t);
                lp += 0.12f * (Noise(i) - lp);
                float voices = 0f;
                for (int v = 0; v < 5; v++)
                {
                    float f = (330f + v * 23f) * Mathf.Lerp(1f, 0.68f, Mathf.Clamp01(t / 1.1f));
                    voices += Mathf.Sin(2f * Mathf.PI * f * t);
                }
                return (voices * 0.07f + lp * 0.8f) * env;
            });
        }

        /// <summary>Short polite applause.</summary>
        public static AudioClip Applause() => Make("sfx_crowd_applause", 1.3f, (t, i) => Claps(t, i, 14f) * Mathf.Exp(-1.8f * t) * 0.7f);

        // Random hand claps: each 25 ms window may hold one 8 ms noise burst.
        private static float Claps(float t, int i, float perSecond)
        {
            const float window = 0.025f;
            int slot = (int)(t / window);
            if (Noise(slot * 7919 + 13) * 0.5f + 0.5f > perSecond * window) return 0f;
            float local = t - slot * window;
            return local < 0.008f ? Noise(i) * Mathf.Exp(-local * 400f) : 0f;
        }

        private static AudioClip ToClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Deterministic white noise (hash), so clips are identical every run.
        internal static float Noise(int i)
        {
            uint x = (uint)i * 747796405u + 2891336453u;
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            return ((x >> 22) ^ x) / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
