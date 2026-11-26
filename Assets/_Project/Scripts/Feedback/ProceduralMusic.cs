using System;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Generates a 4-bar loop (A minor, 112 BPM) as four equal-length stems: pad, bass, drums, lead.
    /// Stems share a sample count so they stay locked when started with the same PlayScheduled time.
    /// Note tails that run past the end wrap to the start, so the loop is seamless.
    /// ponytail: tiny event synth, no mixer or middleware; swap for authored music if the budget allows.
    /// </summary>
    public static class ProceduralMusic
    {
        public const int Rate = 44100;
        public const int Bpm = 112;
        private const int Beats = 16;
        private static readonly int SamplesPerBeat = Rate * 60 / Bpm; // 23625, exact
        public static int LoopSamples => SamplesPerBeat * Beats;

        // Am - F - C - G, one chord per bar.
        private static readonly float[] BassRoots = { 110f, 87.31f, 130.81f, 98f };
        private static readonly float[][] Chords =
        {
            new[] { 440f, 523.25f, 659.25f },
            new[] { 349.23f, 440f, 523.25f },
            new[] { 261.63f, 329.63f, 392f },
            new[] { 392f, 493.88f, 587.33f },
        };

        public static AudioClip Pad()
        {
            float[] buf = new float[LoopSamples];
            int bar = SamplesPerBeat * 4;
            for (int b = 0; b < 4; b++)
                foreach (float f in Chords[b])
                    AddNote(buf, b * bar, bar + SamplesPerBeat / 2, t =>
                    {
                        float env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((bar / (float)Rate + 0.25f - t) / 0.5f);
                        float tremolo = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t);
                        return (Sine(f, t) + 0.35f * Sine(f * 2f, t) + 0.15f * Sine(f * 0.5f, t)) * env * tremolo * 0.09f;
                    });
            return ToClip("music_pad", buf);
        }

        public static AudioClip Bass()
        {
            float[] buf = new float[LoopSamples];
            int eighth = SamplesPerBeat / 2;
            for (int i = 0; i < Beats * 2; i++)
            {
                float f = BassRoots[i / 8] * (i % 2 == 1 ? 2f : 1f);
                AddNote(buf, i * eighth, eighth, t =>
                    (Sine(f, t) + 0.3f * SoftSquare(f, t)) * Mathf.Exp(-7f * t) * 0.32f);
            }
            return ToClip("music_bass", buf);
        }

        public static AudioClip Drums()
        {
            float[] buf = new float[LoopSamples];
            int eighth = SamplesPerBeat / 2;
            for (int beat = 0; beat < Beats; beat++)
            {
                int start = beat * SamplesPerBeat;
                AddNote(buf, start, SamplesPerBeat / 2, t =>   // kick, four on the floor
                    Mathf.Sin(2f * Mathf.PI * (45f * t + 75f * (1f - Mathf.Exp(-25f * t)) / 25f)) * Mathf.Exp(-14f * t) * 0.75f);
                if (beat % 4 == 1 || beat % 4 == 3)
                    AddNote(buf, start, SamplesPerBeat / 2, (t, i) =>   // snare on 2 and 4
                        Noise(i) * Mathf.Exp(-18f * t) * 0.28f + Sine(190f, t) * Mathf.Exp(-30f * t) * 0.15f);
            }
            for (int i = 0; i < Beats * 2; i++)
            {
                float level = i % 2 == 1 ? 0.09f : 0.05f; // off-beat hats a bit louder
                AddNote(buf, i * eighth, eighth, (t, n) => (Noise(n) - Noise(n + 1)) * 0.5f * Mathf.Exp(-55f * t) * level);
            }
            return ToClip("music_drums", buf);
        }

        public static AudioClip Lead()
        {
            float[] buf = new float[LoopSamples];
            int sixteenth = SamplesPerBeat / 4;
            int[] pattern = { 0, 1, 2, 1, 2, 0, 1, 2 };
            for (int i = 0; i < Beats * 4; i++)
            {
                float f = Chords[i / 16][pattern[i % pattern.Length]] * 2f;
                AddNote(buf, i * sixteenth, sixteenth * 2, t =>
                    (Sine(f, t) + 0.33f * Sine(f * 3f, t)) * Mathf.Exp(-12f * t) * 0.07f);
            }
            return ToClip("music_lead", buf);
        }

        private static void AddNote(float[] buf, int start, int length, Func<float, float> synth) =>
            AddNote(buf, start, length, (t, _) => synth(t));

        private static void AddNote(float[] buf, int start, int length, Func<float, int, float> synth)
        {
            for (int i = 0; i < length; i++)
                buf[(start + i) % buf.Length] += synth((float)i / Rate, start + i);
        }

        private static AudioClip ToClip(string name, float[] buf)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Clamp(buf[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(name, buf.Length, 1, Rate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);

        private static float SoftSquare(float f, float t) => Mathf.Clamp(Sine(f, t) * 3f, -1f, 1f);

        private static float Noise(int i) => ProceduralSfx.Noise(i);
    }
}
