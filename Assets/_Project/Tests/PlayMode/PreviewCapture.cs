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
            Dictionary<string, int> prefs = SavePrefs("court", "highscore_Difficulty Normal");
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
        /// TENNIS_SESSION_DIR: one full session through the player's eyes, as a person would play it. The pedestal rises;
        /// take the racket, open HOW TO PLAY and read it, go BACK, open SETTINGS and read it, turn MUSIC down and up again,
        /// go BACK, throw a ball at COURT (clay), toss one up and hit it into the level (TENNIS_SESSION_LEVEL, default NORMAL),
        /// play the whole 60-second round, read the results, throw a ball at MENU, end back in the menu.
        /// </summary>
        // Where the eyes go when reading a panel, from its centre: How to Play's four cells, Settings' four rows and a value.
        private static readonly Vector3[] HowToSpots = { new(-0.5f, 0.3f, 0f), new(1.1f, 0.3f, 0f), new(-0.5f, -0.4f, 0f), new(1.1f, -0.4f, 0f) };
        private static readonly Vector3[] SettingsSpots =
            { new(-0.4f, 0.44f, 0f), new(-0.4f, 0.02f, 0f), new(-0.4f, -0.4f, 0f), new(-0.4f, -0.82f, 0f), new(0.8f, 0.02f, 0f) };

        [UnityTest, Timeout(900000)] // rendering every frame at 1080p runs slower than real time
        public IEnumerator CaptureFirstPersonSession()
        {
            const float maxSeconds = 170f, menuOutro = 3f;
            string dir = Environment.GetEnvironmentVariable("TENNIS_SESSION_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("Set TENNIS_SESSION_DIR to record a first-person session.");
            int savedQuality = BeginSession();
            string level = (Environment.GetEnvironmentVariable("TENNIS_SESSION_LEVEL") ?? "NORMAL").ToUpperInvariant();
            int levelIndex = Array.IndexOf(new[] { "EASY", "NORMAL", "HARD" }, level);
            Assert.IsTrue(levelIndex >= 0, $"TENNIS_SESSION_LEVEL must be EASY, NORMAL or HARD, not {level}");
            string best = $"highscore_Difficulty {level[0]}{level.Substring(1).ToLowerInvariant()}"; // GameManager.HighScoreKey
            Dictionary<string, int> prefs = SavePrefs("court", best, "music_volume", "effects_volume", "stick_sensitivity", "step_help");
            PlayerPrefs.SetInt("court", 0); // start on hard, so the COURT throw shows the switch to clay
            PlayerPrefs.SetInt(best, 0);    // so the round can end on NEW BEST
            foreach (string key in new[] { "music_volume", "effects_volume", "stick_sensitivity", "step_help" }) PlayerPrefs.DeleteKey(key); // defaults
            yield return LoadScene();

            DemoAutoPlayer player = SpawnPlayer();
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            player.Game = game;
            player.MenuAim = Find($"Target {level}");
            Transform court = Find("Target Court"), menu = Find("Target MENU");
            GameObject howToScreen = Find("How To Play").gameObject, settingsScreen = Find("Settings").gameObject;
            Transform howToPanel = Find("How To Panel"), settingsPanel = Find("Settings Panel");
            // The menu before the round, in order. Each step repeats until it has worked (a throw can miss).
            bool readHowTo = false, readSettings = false, sawChange = false;
            var menuPlan = new List<(Func<bool> done, Action act)>
            {
                (() => player.Racket.IsHeld, player.GrabRacket),
                (() => howToScreen.activeInHierarchy, () => player.Throw(Find("Target HowTo"))),
                (() => readHowTo, () => { readHowTo = true; player.Read(howToPanel, HowToSpots, 1.1f); }),
                (() => !howToScreen.activeInHierarchy, () => player.Throw(Find("Target BACK"))),
                (() => settingsScreen.activeInHierarchy, () => player.Throw(Find("Target Settings"))),
                (() => readSettings, () => { readSettings = true; player.Read(settingsPanel, SettingsSpots, 0.9f); }),
                (() => GameOptions.MusicLevel < GameOptions.VolumeSteps, () => player.Throw(Find("Target Music Down"))),
                (() => sawChange, () => { sawChange = true; player.Read(settingsPanel, new[] { new Vector3(0.8f, 0.44f, 0f) }, 0.8f); }),
                (() => GameOptions.MusicLevel == GameOptions.VolumeSteps, () => player.Throw(Find("Target Music Up"))),
                (() => !settingsScreen.activeInHierarchy, () => player.Throw(Find("Target Settings Back"))),
                (() => PlayerPrefs.GetInt("court", 0) != 0, () => player.Throw(court)),
                (() => game.Current != GameManager.State.Menu, player.Serve),
            };
            var recorder = new Recorder(dir, 1920, 1080);
            Camera eyes = MakeCamera("Capture Eyes", Vector3.zero, Vector3.forward, 62f, recorder.Target);
            eyes.transform.SetParent(player.Head, false);
            eyes.nearClipPlane = 0.05f; // the racket comes close to the face
            LogShots(player.Racket);

            int step = 2, planStep = 0; // 2 the menu plan (planStep is its next step), 3 round, 4 throw at MENU
            bool played = false;
            float resultsAt = -1f, backInMenuAt = -1f;
            for (int i = 0; i < Mathf.RoundToInt(maxSeconds * Fps); i++)
            {
                yield return null;
                float t = (float)i / Fps;
                bool ready = !player.Busy;
                if (step == 2 && ready && t > 1.5f)
                {
                    // Steps go in order and stay done: going BACK from How to Play must not count as How to Play undone.
                    while (planStep < menuPlan.Count && menuPlan[planStep].done()) planStep++;
                    if (planStep >= menuPlan.Count || game.Current != GameManager.State.Menu) step = 3;
                    else menuPlan[planStep].act();
                }
                if (step == 2 && game.Current != GameManager.State.Menu) step = 3;
                played |= game.Current == GameManager.State.Playing;
                if (resultsAt < 0f && menu.gameObject.activeInHierarchy) resultsAt = t;
                if (step == 3 && resultsAt >= 0f && t > resultsAt + 2.5f) step = 4;
                if (step == 4 && ready && game.Current == GameManager.State.Results) player.Throw(menu); // again if it missed
                if (step == 4 && backInMenuAt < 0f && game.Current == GameManager.State.Menu) backInMenuAt = t;

                recorder.Capture(eyes);
                if (backInMenuAt >= 0f && t > backInMenuAt + menuOutro) break;
            }

            // The settings throws must have changed MUSIC (down, then up again) and nothing else.
            bool settingsRestored = GameOptions.MusicLevel == GameOptions.VolumeSteps && GameOptions.EffectsLevel == GameOptions.VolumeSteps
                && GameOptions.Sensitivity == 1 && GameOptions.StepHelp;
            recorder.Finish();
            EndSession(savedQuality, prefs);
            Assert.IsTrue(settingsRestored, "a settings throw changed the wrong row");
            Assert.IsTrue(played, "the round never started");
            Assert.IsTrue(backInMenuAt >= 0f, "the session never got back to the menu");
        }

        /// <summary>TENNIS_STILLS_DIR: hand close-ups (open, holding the racket, holding a ball) to check the poses.</summary>
        [UnityTest]
        public IEnumerator CaptureHandStills()
        {
            string dir = Environment.GetEnvironmentVariable("TENNIS_STILLS_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("Set TENNIS_STILLS_DIR to render hand stills.");
            int savedQuality = BeginSession();
            yield return LoadScene();

            (Transform head, Transform right, Transform left) = FreeRig();
            Grabber rightHand = right.GetComponent<Grabber>(), leftHand = left.GetComponent<Grabber>();
            bool grabRight = false, grabLeft = false;
            rightHand.Gripping = () => grabRight;
            leftHand.Gripping = () => grabLeft;
            float z = Find("Pedestal").position.z - 0.55f;
            head.SetPositionAndRotation(new Vector3(0f, 1.6f, z), Quaternion.Euler(20f, 0f, 0f));
            Vector3 rightRest = new(0.2f, 1.2f, z + 0.38f), leftRest = new(-0.2f, 1.2f, z + 0.38f);
            Quaternion ready = Quaternion.Euler(-35f, 0f, 0f); // fist tube pointing forward and up, as at a ready stance
            right.SetPositionAndRotation(rightRest, ready);
            left.SetPositionAndRotation(leftRest, ready);
            for (int i = 0; i < 45; i++) yield return null; // pedestal up

            var recorder = new Recorder(dir, 1280, 720);
            Camera eyes = MakeCamera("Capture Eyes", Vector3.zero, Vector3.forward, 62f, recorder.Target);
            eyes.transform.SetParent(head, false);
            eyes.nearClipPlane = 0.02f;
            Camera close = MakeCamera("Capture Close", Vector3.zero, Vector3.forward, 40f, recorder.Target);
            close.nearClipPlane = 0.01f;
            void Shot(string name, Vector3 from, Vector3 at)
            {
                close.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                recorder.Still(close, name);
            }

            recorder.Still(eyes, "1_open_eyes");
            Shot("2_open_palm", right.position + new Vector3(-0.28f, 0.06f, 0.12f), right.position);

            // How to Play: open it as its target would, look at it, close it again.
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            recorder.Still(eyes, "2a_menu_eyes");
            gm.ShowHowTo(true);
            head.rotation = Quaternion.Euler(2f, 0f, 0f);
            yield return null;
            recorder.Still(eyes, "2b_howto_eyes");
            Transform howTo = Find("How To Panel");
            Shot("2c_howto_panel", howTo.position + new Vector3(0f, 0f, -2.4f), howTo.position);
            gm.ShowHowTo(false);

            // Settings: open it, look at it, change two values the way its targets would, then put them back.
            gm.ShowSettings(true);
            yield return null;
            recorder.Still(eyes, "2d_settings_eyes");
            Transform settingsPanel = Find("Settings Panel");
            Shot("2e_settings_panel", settingsPanel.position + new Vector3(0f, 0f, -3.9f), settingsPanel.position);
            var settings = UnityEngine.Object.FindAnyObjectByType<SettingsPanel>();
            settings.ChangeMusic(-2);
            settings.ToggleStepHelp();
            yield return null;
            Shot("2f_settings_changed", settingsPanel.position + new Vector3(0f, 0f, -3.9f), settingsPanel.position);
            settings.ChangeMusic(2);
            settings.ToggleStepHelp();
            gm.ShowSettings(false);
            head.rotation = Quaternion.Euler(20f, 0f, 0f);
            yield return null;

            // Take the racket off the stand, then a ball, the way a player would: hand to it, squeeze.
            var racket = UnityEngine.Object.FindAnyObjectByType<Racket>();
            right.position += racket.GripPoint - rightHand.Palm.position;
            grabRight = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            grabRight = false; // the racket stays in the hand
            TennisBall ball = TennisBall.Active.Find(b => b.CanBeGrabbed);
            left.position += ball.Body.position - leftHand.Palm.position;
            grabLeft = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            right.SetPositionAndRotation(rightRest, ready);
            left.SetPositionAndRotation(leftRest, ready);
            for (int i = 0; i < 15; i++) yield return null; // fingers settle
            Assert.IsTrue(racket.IsHeld && leftHand.Held, "the hands did not take the racket and the ball");

            recorder.Still(eyes, "3_hold_eyes");
            Shot("4_racket_palm", right.position + new Vector3(-0.28f, 0.06f, 0.12f), right.position);
            Shot("5_racket_back", right.position + new Vector3(0.25f, 0.12f, -0.1f), right.position);
            Shot("6_ball_palm", left.position + new Vector3(0.28f, 0.06f, 0.12f), leftHand.Palm.position);
            Shot("7_ball_top", left.position + new Vector3(0.05f, 0.25f, 0.2f), leftHand.Palm.position);
            Shot("8_front", new Vector3(0.7f, 1.55f, z + 1.3f), new Vector3(0f, 1.2f, z + 0.35f));
            Shot("9_sweet_spot", racket.HeadPosition - racket.transform.right * 0.45f, racket.HeadPosition);
            head.rotation = Quaternion.Euler(8f, -60f, 0f); // look over at the side stand's sponsor boards
            recorder.Still(eyes, "10_boards_side");

            // Snap step: start a round, step right, catch the fade mid-hop and the view once it has cleared.
            UnityEngine.Object.FindAnyObjectByType<GameManager>().StartGame(2); // Hard: the most wide serves
            head.rotation = Quaternion.Euler(10f, 0f, 0f);
            Transform rig = head.root;
            float rigX = rig.position.x;
            yield return null;
            recorder.Still(eyes, "11_before_step");
            UnityEngine.Object.FindAnyObjectByType<SnapStep>().Step(1);
            yield return null;
            yield return null;
            recorder.Still(eyes, "12_step_fade");
            for (int i = 0; i < 8; i++) yield return null;
            recorder.Still(eyes, "13_after_step");
            Assert.AreEqual(rigX + 1f, rig.position.x, 0.001f, "the snap step did not move the rig one step right");

            // Wait for BallBot to announce a wide serve, then show the warning as the player sees it and from behind.
            var machine = UnityEngine.Object.FindAnyObjectByType<BallMachine>();
            for (int i = 0; i < 40 * Fps && !machine.WideStrike.HasValue; i++) yield return null;
            Assert.IsTrue(machine.WideStrike.HasValue, "no wide serve in 40 s of Hard");
            for (int i = 0; i < 12; i++) yield return null; // BallBot has turned, the beep has played
            head.rotation = Quaternion.Euler(6f, 0f, 0f);
            recorder.Still(eyes, "14_wide_warning");
            Vector3 eye = head.position;
            Shot("15_wide_marker", eye + new Vector3(0f, 1.4f, -2.6f), eye + new Vector3(0f, -1.2f, 3f));

            recorder.Finish();
            EndSession(savedQuality, new Dictionary<string, int>());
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

        /// <summary>Takes the rig off tracking so a test can place the head and controllers itself.</summary>
        private static (Transform head, Transform right, Transform left) FreeRig()
        {
            Transform head = Find("Main Camera");
            Transform right = Find("Right Controller");
            Transform left = Find("Left Controller");
            DisableTracking(head);
            DisableTracking(right);
            DisableTracking(left);
            // XRI's modality manager hides untracked controllers; with no headset that would hide the racket.
            foreach (MonoBehaviour behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (behaviour.GetType().Name == "XRInputModalityManager") behaviour.enabled = false;
            right.gameObject.SetActive(true);
            left.gameObject.SetActive(true);
            return (head, right, left);
        }

        /// <summary>Frees the rig and puts the demo player on the real racket.</summary>
        private static DemoAutoPlayer SpawnPlayer()
        {
            (Transform head, Transform controller, Transform left) = FreeRig();
            var player = new GameObject("Demo Player").AddComponent<DemoAutoPlayer>();
            player.Controller = controller;
            player.LeftController = left;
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

                Still(cam, $"frame_{_index++:00000}");
            }

            /// <summary>Renders <paramref name="cam"/> once to {name}.jpg.</summary>
            public void Still(Camera cam, string name)
            {
                cam.Render();
                Graphics.Blit(Target, _ldr);
                RenderTexture.active = _ldr;
                _frame.ReadPixels(new Rect(0, 0, _ldr.width, _ldr.height), 0, 0);
                _frame.Apply(false);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(_dir, $"{name}.jpg"), _frame.EncodeToJPG(90));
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
