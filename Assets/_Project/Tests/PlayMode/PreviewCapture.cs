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
    /// Records previews as JPG frames plus audio.wav, played by <see cref="DemoAutoPlayer"/>. Each test is skipped
    /// unless its folder variable is set, so neither runs with the normal test suite.
    /// Encode afterwards: ffmpeg -framerate 30 -i frame_%05d.jpg -i audio.wav -pix_fmt yuv420p preview.mp4
    /// </summary>
    public class PreviewCapture
    {
        private const int Fps = 30;

        /// <summary>TENNIS_CAPTURE_DIR: a shortened Normal round on clay, from court-side cameras.</summary>
        [UnityTest]
        public IEnumerator CaptureNormalRound()
        {
            const float seconds = 36f, roundSeconds = 20f; // shortened round so the preview shows the full end sequence
            string dir = Environment.GetEnvironmentVariable("TENNIS_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("Set TENNIS_CAPTURE_DIR to record a preview.");
            int savedQuality = BeginSession();
            Dictionary<string, int> prefs = SavePrefs("court", "highscore_1");
            yield return LoadScene();

            DemoAutoPlayer player = SpawnPlayer();
            var recorder = new Recorder(dir, 1280, 720);
            Camera wide = MakeCamera("Capture Wide", new Vector3(0f, 3.4f, -15f), new Vector3(0f, 0.8f, 2f), 60f, recorder.Target);
            Camera shoulder = MakeCamera("Capture Shoulder", new Vector3(-0.9f, 2.0f, -14.6f), new Vector3(0.4f, 0.9f, -3f), 62f, recorder.Target);
            Camera results = MakeCamera("Capture Results", new Vector3(0f, 1.75f, -13.3f), new Vector3(0f, 1.85f, -10f), 60f, recorder.Target);

            yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            game.CycleCourt(); // Hard → Clay, to show the surface change and clay dust
            LogShots(player.Racket);
            game.StartGame(1);
            FieldInfo roundEnd = typeof(GameManager).GetField("_roundEndsAt", BindingFlags.Instance | BindingFlags.NonPublic);
            bool shortened = false;

            for (int i = 0; i < Mathf.RoundToInt(seconds * Fps); i++)
            {
                yield return null;
                if (!shortened && game.Current == GameManager.State.Playing)
                {
                    roundEnd.SetValue(game, Time.time + roundSeconds);
                    shortened = true;
                }
                recorder.Capture(game.Current is GameManager.State.Ending or GameManager.State.Results ? results
                    : i < 3 * Fps ? wide : shoulder);
            }

            recorder.Finish();
            EndSession(savedQuality, prefs);
        }

        /// <summary>
        /// TENNIS_SESSION_DIR: one full session through the player's eyes, as a person would play it. Chop COURT to
        /// clay and NORMAL in the menu, play the whole 60-second round, read the results, chop MENU, end in the menu.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureFirstPersonSession()
        {
            const float maxSeconds = 110f, menuOutro = 3f;
            string dir = Environment.GetEnvironmentVariable("TENNIS_SESSION_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("Set TENNIS_SESSION_DIR to record a first-person session.");
            int savedQuality = BeginSession();
            Dictionary<string, int> prefs = SavePrefs("court", "lefty", "highscore_1");
            PlayerPrefs.SetInt("court", 0);       // start on hard, so the COURT chop shows the switch to clay
            PlayerPrefs.SetInt("lefty", 0);
            PlayerPrefs.SetInt("highscore_1", 0); // so the round can end on NEW BEST
            yield return LoadScene();

            DemoAutoPlayer player = SpawnPlayer();
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            player.Game = game;
            Transform court = Find("Button Court"), normal = Find("Button NORMAL"), menu = Find("Button MENU");
            var recorder = new Recorder(dir, 1920, 1080);
            Camera eyes = MakeCamera("Capture Eyes", Vector3.zero, Vector3.forward, 62f, recorder.Target);
            eyes.transform.SetParent(player.Head, false);
            eyes.nearClipPlane = 0.05f; // the racket comes close to the face
            LogShots(player.Racket);

            bool choppedCourt = false, choppedNormal = false, choppedMenu = false, played = false;
            float resultsAt = -1f, backInMenuAt = -1f;
            for (int i = 0; i < Mathf.RoundToInt(maxSeconds * Fps); i++)
            {
                yield return null;
                float t = (float)i / Fps;
                if (!choppedCourt && t > 2f) { player.Chop(court); choppedCourt = true; }
                if (choppedCourt && !choppedNormal && t > 5f && !player.Busy) { player.Chop(normal); choppedNormal = true; }
                played |= game.Current == GameManager.State.Playing;
                if (resultsAt < 0f && menu.gameObject.activeInHierarchy) resultsAt = t;
                if (!choppedMenu && resultsAt >= 0f && t > resultsAt + 2.5f) { player.Chop(menu); choppedMenu = true; }
                if (choppedMenu && backInMenuAt < 0f && game.Current == GameManager.State.Menu) backInMenuAt = t;

                recorder.Capture(eyes);
                if (backInMenuAt >= 0f && t > backInMenuAt + menuOutro) break;
            }

            recorder.Finish();
            EndSession(savedQuality, prefs);
            Assert.IsTrue(played, "the round never started");
            Assert.IsTrue(backInMenuAt >= 0f, "the session never got back to the menu");
        }

        // ---------------------------------------------------------------- shared setup

        private static int BeginSession()
        {
            LogAssert.ignoreFailingMessages = true; // no headset: OpenXR logs init errors
            // Render like the Windows build, which defaults to the top quality level (HDR, long shadows).
            int saved = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            return saved;
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TennisArcade");
            yield return null;
            yield return null;
            Time.captureFramerate = Fps;
            Time.fixedDeltaTime = 1f / 60f;
        }

        private static void EndSession(int savedQuality, Dictionary<string, int> prefs)
        {
            Time.captureFramerate = 0;
            QualitySettings.SetQualityLevel(savedQuality, true);
            foreach (KeyValuePair<string, int> pref in prefs) PlayerPrefs.SetInt(pref.Key, pref.Value);
        }

        private static Dictionary<string, int> SavePrefs(params string[] keys)
        {
            var saved = new Dictionary<string, int>();
            foreach (string key in keys) saved[key] = PlayerPrefs.GetInt(key, 0);
            return saved;
        }

        /// <summary>Takes the rig off tracking and puts the demo player on the real racket.</summary>
        private static DemoAutoPlayer SpawnPlayer()
        {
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
            return player;
        }

        private static void LogShots(Racket racket)
        {
            TennisBall.Resolved += (ball, outcome) =>
                Debug.Log($"[Capture] {outcome.Kind} at {outcome.Position} points={outcome.BasePoints} target={(outcome.Target ? outcome.Target.name : "-")}");
            racket.BallHit += (ball, contact, speed, sweet) =>
                Debug.Log($"[Capture] hit at {contact} swing={speed:F1} out={ball.Body.linearVelocity} sweet={sweet}");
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

        /// <summary>Renders one camera per frame to numbered JPGs and records the game's audio offline, locked to captureFramerate.</summary>
        private sealed class Recorder
        {
            private readonly string _dir;
            private readonly RenderTexture _ldr;
            private readonly Texture2D _frame;
            private readonly List<float> _audio = new();
            private readonly int _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            private int _index;

            /// <summary>Cameras render here. URP renders straight into a camera's target format, so this is HDR (bloom works).</summary>
            public RenderTexture Target { get; }

            public Recorder(string dir, int width, int height)
            {
                _dir = dir;
                Directory.CreateDirectory(dir);
                Target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4 };
                _ldr = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                AudioRenderer.Start();
            }

            public void Capture(Camera cam)
            {
                int sampleFrames = AudioRenderer.GetSampleCountForCaptureFrame();
                using (var chunk = new NativeArray<float>(sampleFrames * _channels, Allocator.Temp))
                {
                    AudioRenderer.Render(chunk);
                    _audio.AddRange(chunk);
                }

                cam.Render();
                Graphics.Blit(Target, _ldr);
                RenderTexture.active = _ldr;
                _frame.ReadPixels(new Rect(0, 0, _ldr.width, _ldr.height), 0, 0);
                _frame.Apply(false);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(_dir, $"frame_{_index++:00000}.jpg"), _frame.EncodeToJPG(90));
            }

            public void Finish()
            {
                AudioRenderer.Stop();
                WriteWav(Path.Combine(_dir, "audio.wav"), _audio, _channels, AudioSettings.outputSampleRate);
                Debug.Log($"[TennisArcade] {_index} frames + audio.wav written to {_dir}");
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
        }
    }
}
