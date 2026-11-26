using System;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Writes CPU and GPU frame time (average and p95, in ms) to the log every 10 seconds, so a headset session can be
    /// checked against the budget (11.1 ms at 90 Hz) from Player.log. Needs Frame Timing Stats in Player Settings;
    /// without it GPU reads 0 and CPU falls back to the whole frame time.
    /// </summary>
    public class FrameTimeLog : MonoBehaviour
    {
        private const int Frames = 900; // ~10 s at 90 Hz

        private readonly float[] _cpu = new float[Frames];
        private readonly float[] _gpu = new float[Frames];
        private readonly float[] _sorted = new float[Frames];
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private int _count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(FrameTimeLog)) { hideFlags = HideFlags.HideInHierarchy };
            go.AddComponent<FrameTimeLog>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            bool hasTiming = FrameTimingManager.GetLatestTimings(1, _timing) > 0;
            _cpu[_count] = hasTiming ? (float)_timing[0].cpuFrameTime : Time.unscaledDeltaTime * 1000f;
            _gpu[_count] = hasTiming ? (float)_timing[0].gpuFrameTime : 0f;
            if (++_count < Frames) return;

            Debug.Log($"[FrameTime] CPU avg {Average(_cpu):F2} ms p95 {P95(_cpu):F2} ms | GPU avg {Average(_gpu):F2} ms p95 {P95(_gpu):F2} ms");
            _count = 0;
        }

        private static float Average(float[] values)
        {
            float sum = 0f;
            foreach (float v in values) sum += v;
            return sum / values.Length;
        }

        private float P95(float[] values)
        {
            Array.Copy(values, _sorted, Frames);
            Array.Sort(_sorted);
            return _sorted[(int)(Frames * 0.95f)];
        }
    }
}
