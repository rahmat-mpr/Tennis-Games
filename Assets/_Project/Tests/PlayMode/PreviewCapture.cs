using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TennisArcade.Capture
{
    /// <summary>
    /// Records a preview of a Normal round as JPG frames, driven by <see cref="DemoAutoPlayer"/>.
    /// Skipped unless TENNIS_CAPTURE_DIR is set, so it never runs with the normal test suite.
    /// Encode afterwards: ffmpeg -framerate 30 -i frame_%05d.jpg -pix_fmt yuv420p preview.mp4
    /// </summary>
    public class PreviewCapture
    {
        private const int Fps = 30;
        private const float Seconds = 36f;
        private const float RoundSeconds = 20f; // shortened round so the preview shows the full end sequence

        [UnityTest]
        public IEnumerator CaptureNormalRound()
        {
            string dir = Environment.GetEnvironmentVariable("TENNIS_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("Set TENNIS_CAPTURE_DIR to record a preview.");
            Directory.CreateDirectory(dir);
            LogAssert.ignoreFailingMessages = true; // no headset: OpenXR logs init errors
            // Render like the Windows build, which defaults to the top quality level (HDR, long shadows).
            int savedQuality = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);

            SceneManager.LoadScene("TennisArcade");
            yield return null;
            yield return null;

            Time.captureFramerate = Fps;
            Time.fixedDeltaTime = 1f / 60f;

            Transform head = Find("Main Camera");
            Transform controller = Find("Right Controller");
            DisableTracking(head);
            DisableTracking(controller);
            // XRI's modality manager hides untracked controllers; with no headset that would hide the racket.
            foreach (MonoBehaviour behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (behaviour.GetType().Name == "XRInputModalityManager") behaviour.enabled = false;
            controller.gameObject.SetActive(true);

            var player = new GameObject("Demo Player").AddComponent<DemoAutoPlayer>();
            player.Controller = controller;
            player.Head = head;
            player.Racket = UnityEngine.Object.FindAnyObjectByType<Racket>();

            // URP renders straight into a camera's target texture format, so an 8-bit target would mean no HDR and no bloom.
            // Render HDR, then blit into an sRGB 8-bit texture for the JPG.
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4 };
            var ldr = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var frame = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            Camera wide = MakeCamera("Capture Wide", new Vector3(0f, 3.2f, -17.5f), new Vector3(0f, 0.8f, 2f), 55f, rt);
            Camera shoulder = MakeCamera("Capture Shoulder", new Vector3(-0.9f, 2.0f, -14.6f), new Vector3(0.4f, 0.9f, -3f), 62f, rt);
            Camera results = MakeCamera("Capture Results", new Vector3(0f, 1.75f, -13.3f), new Vector3(0f, 1.85f, -10f), 60f, rt);

            yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            int savedCourt = PlayerPrefs.GetInt("court", 0);
            game.CycleCourt(); // Hard → Clay, to show the surface change and clay dust
            TennisBall.Resolved += (ball, outcome) =>
                Debug.Log($"[Capture] {outcome.Kind} at {outcome.Position} points={outcome.BasePoints} target={(outcome.Target ? outcome.Target.name : "-")}");
            player.Racket.BallHit += (ball, contact, speed, sweet) =>
                Debug.Log($"[Capture] hit at {contact} swing={speed:F1} out={ball.Body.linearVelocity} sweet={sweet} assist={player.Racket.AimAssist} provider={player.Racket.AssistPointProvider != null}");
            game.StartGame(1);
            FieldInfo roundEnd = typeof(GameManager).GetField("_roundEndsAt", BindingFlags.Instance | BindingFlags.NonPublic);
            bool shortened = false;
            int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            var audio = new List<float>();
            AudioRenderer.Start(); // offline audio capture, locked to captureFramerate

            int total = Mathf.RoundToInt(Seconds * Fps);
            for (int i = 0; i < total; i++)
            {
                yield return null;
                int sampleFrames = AudioRenderer.GetSampleCountForCaptureFrame();
                using (var chunk = new NativeArray<float>(sampleFrames * channels, Allocator.Temp))
                {
                    AudioRenderer.Render(chunk);
                    audio.AddRange(chunk);
                }
                if (!shortened && game.Current == GameManager.State.Playing)
                {
                    roundEnd.SetValue(game, Time.time + RoundSeconds);
                    shortened = true;
                }
                Camera cam = game.Current is GameManager.State.Ending or GameManager.State.Results ? results
                    : i < 3 * Fps ? wide : shoulder;
                cam.Render();
                Graphics.Blit(rt, ldr);
                RenderTexture.active = ldr;
                frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                frame.Apply(false);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, $"frame_{i:00000}.jpg"), frame.EncodeToJPG(90));
            }

            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            PlayerPrefs.SetInt("court", savedCourt);
            QualitySettings.SetQualityLevel(savedQuality, true);
            WriteWav(Path.Combine(dir, "audio.wav"), audio, channels, AudioSettings.outputSampleRate);
            Debug.Log($"[TennisArcade] Preview frames + audio.wav written to {dir} ({audio.Count / channels} sample frames)");
        }

        private static void WriteWav(string path, List<float> samples, int channels, int rate)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float s in samples) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * short.MaxValue));
        }

        private static Camera MakeCamera(string name, Vector3 position, Vector3 lookAt, float fov, RenderTexture target)
        {
            var cam = new GameObject(name).AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
            cam.fieldOfView = fov;
            cam.targetTexture = target;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            cam.enabled = false; // rendered manually
            return cam;
        }

        // TrackedPoseDriver would snap the transforms back to a (missing) device pose.
        private static void DisableTracking(Transform t)
        {
            foreach (MonoBehaviour behaviour in t.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name.Contains("TrackedPoseDriver")) behaviour.enabled = false;
        }

        private static Transform Find(string name)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            throw new InvalidOperationException($"{name} not found in scene");
        }
    }
}
