using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TennisArcade.Editor
{
    /// <summary>
    /// Builds the whole game scene from primitives so it is reproducible from code and reviewable in a diff.
    /// Tools ▸ Tennis Arcade ▸ Build Scene  (re-run any time; it overwrites the scene and updates the assets).
    /// </summary>
    public static partial class SceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/TennisArcade.unity";
        private const string XrOriginPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        private const string WindowsBuildPath = "Builds/Windows/TargetRush.exe";
        private const float PlayerZ = -12.6f;

        [MenuItem("Tools/Tennis Arcade/Build Scene", priority = 0)]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (string folder in new[] { "Materials", "Settings", "Scenes", "Physics", "Meshes", "Textures" })
                EnsureFolder($"{Root}/{folder}");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            DifficultySettings[] difficulties = CreateDifficulties();

            BuildLighting();
            (Renderer courtRenderer, Renderer apronRenderer) = BuildCourt();
            Crowd crowd = BuildStadium();
            BuildBallKids();
            var music = new GameObject("Music").AddComponent<MusicDirector>();
            (Transform head, Transform rightHand, Transform leftHand) = BuildRig();
            head.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Racket racket = BuildRacket(rightHand, leftHand);
            FeedbackHub feedback = BuildFeedback(head);
            TargetManager targets = BuildTargets();
            TennisBall ballTemplate = BuildBallTemplate();
            BallMachine machine = BuildBallBot(ballTemplate, head, racket, targets, feedback);
            (Hud hud, TMP_Text highScores, Transform scoreAnchor) = BuildHud();
            Set(feedback, "scoreTarget", scoreAnchor);
            Grabber[] hands = BuildHands(racket, rightHand, leftHand);
            Pedestal pedestal = BuildPedestal(racket, ballTemplate, feedback);

            var game = new GameObject("Game").AddComponent<GameManager>();
            (GameObject menu, MenuTarget courtTarget) = BuildMenu(game, feedback, difficulties);
            GameObject results = BuildResults(game, feedback);
            Set(game, "howToRoot", BuildHowTo(game, feedback));

            Set(game, "surfaces", CreateSurfaces());
            Set(game, "courtRenderer", courtRenderer);
            Set(game, "apronRenderer", apronRenderer);
            Set(game, "courtTarget", courtTarget);
            Set(game, "pedestal", pedestal);
            Set(game, "hands", hands);
            Set(hud, "highScoreText", highScores);
            Set(game, "difficulties", difficulties);
            Set(game, "machine", machine);
            Set(game, "targets", targets);
            Set(game, "racket", racket);
            Set(game, "feedback", feedback);
            Set(game, "hud", hud);
            Set(game, "menuRoot", menu);
            Set(game, "resultsRoot", results);
            Set(game, "music", music);
            Set(game, "crowd", crowd);
            BuildSnapStep(head, game, racket, hands);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[TennisArcade] Scene built: {ScenePath}");
        }

        [MenuItem("Tools/Tennis Arcade/Build Windows (PC VR)", priority = 20)]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) BuildScene();
            // ponytail: Mono needs no extra Hub module and is plenty for this prototype; switch to IL2CPP once
            // "Windows Build Support (IL2CPP)" is installed if you want the faster backend.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.enableFrameTimingStats = true; // CPU/GPU ms for FrameTimeLog in Player.log
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WindowsBuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[TennisArcade] Windows build {report.summary.result}: {Path.GetFullPath(WindowsBuildPath)} " +
                      $"({report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors)");
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(WindowsBuildPath);
        }

        // ---------------------------------------------------------------- world

        private static void BuildLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.88f, 0.72f); // late-afternoon warmth
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(70f, -35f, 0f); // high enough that the roofs shade the stands, not the court

            RenderSettings.skybox = SkyMat();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.5f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.28f, 0.25f);
            RenderSettings.sun = sun;
            BuildPostFx();
        }

        /// <summary>Light grade and HDR bloom so lamps, targets, orbs and BallBot's eyes glow. Kept cheap for VR.</summary>
        private static void BuildPostFx()
        {
            foreach (string quality in new[] { "Quality", "Performance" })
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"Assets/Settings/Project Configuration/{quality} URP Config.asset");
                if (!urp) continue;
                urp.supportsHDR = true; // bloom only picks up colours brighter than 1 with HDR on
                if (quality == "Quality") urp.shadowDistance = 40f; // shadows over the whole stadium, not the first 10 m
                EditorUtility.SetDirty(urp);
            }

            const string path = Root + "/Settings/Post FX.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            Bloom bloom = Override<Bloom>(profile);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.55f);
            ColorAdjustments grade = Override<ColorAdjustments>(profile);
            grade.postExposure.Override(0.35f); // Neutral tonemapping darkens whites; win it back
            grade.contrast.Override(10f);
            grade.saturation.Override(8f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Post FX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(true);
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            return component;
        }

        private static (Renderer court, Renderer apron) BuildCourt()
        {
            Transform env = new GameObject("Environment").transform;
            // A soft noise breaks up the flat colour so the surfaces read as painted courts, not plastic.
            Texture2D noise = ArtFactory.Noise("Surface Noise", 256, 6f, 0.8f);
            Prim(PrimitiveType.Plane, "Ground", env, new Vector3(0f, -0.012f, 0f), new Vector3(10f, 1f, 10f),
                Textured(Mat("Ground", new Color(0.16f, 0.34f, 0.22f)), noise, new Vector2(20f, 20f)));
            GameObject apron = Prim(PrimitiveType.Cube, "Apron", env, new Vector3(0f, -0.006f, 0f), new Vector3(18f, 0.01f, 36f),
                Textured(Mat("Apron", new Color(0.18f, 0.42f, 0.36f)), noise, new Vector2(6f, 12f)));
            GameObject court = Prim(PrimitiveType.Cube, "Court", env, new Vector3(0f, -0.004f, 0f), new Vector3(2f * Court.DoublesHalfWidth, 0.01f, 2f * Court.HalfLength),
                Textured(Mat("Court", new Color(0.16f, 0.34f, 0.62f)), noise, new Vector2(4f, 8f)));

            Material line = Mat("Line", Color.white, unlit: true);
            const float w = 0.05f, y = 0.003f, h = 0.004f;
            float len = 2f * Court.HalfLength;
            foreach (float z in new[] { -Court.HalfLength, Court.HalfLength })
                Prim(PrimitiveType.Cube, "Baseline", env, new Vector3(0f, y, z), new Vector3(2f * Court.DoublesHalfWidth + w, h, w), line);
            foreach (float x in new[] { -Court.DoublesHalfWidth, Court.DoublesHalfWidth, -Court.SinglesHalfWidth, Court.SinglesHalfWidth })
                Prim(PrimitiveType.Cube, "Sideline", env, new Vector3(x, y, 0f), new Vector3(w, h, len), line);
            foreach (float z in new[] { -Court.ServiceLineZ, Court.ServiceLineZ })
                Prim(PrimitiveType.Cube, "Service Line", env, new Vector3(0f, y, z), new Vector3(2f * Court.SinglesHalfWidth, h, w), line);
            Prim(PrimitiveType.Cube, "Center Service Line", env, new Vector3(0f, y, 0f), new Vector3(w, h, 2f * Court.ServiceLineZ), line);
            // Painted logo behind BallBot's baseline, readable from the player's spot.
            Text("Court Logo", env, new Vector3(0f, 0.004f, 12.85f), "TARGET RUSH", 8f, new Color(1f, 1f, 1f, 0.5f), 9f, 1.1f)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Net: the only court piece with a collider (5 cm deep so a fast ball cannot skip it).
            Transform net = new GameObject("Net").transform;
            net.SetParent(env, false);
            Material post = Mat("Net Post", new Color(0.12f, 0.14f, 0.16f));
            foreach (float x in new[] { -Court.NetHalfWidth, Court.NetHalfWidth })
                Prim(PrimitiveType.Cylinder, "Post", net, new Vector3(x, Court.NetHeightPost / 2f, 0f), new Vector3(0.08f, Court.NetHeightPost / 2f, 0.08f), post);
            var netCollider = new GameObject("Net Collider").AddComponent<BoxCollider>();
            netCollider.transform.SetParent(net, false);
            netCollider.transform.localPosition = new Vector3(0f, Court.NetHeightCenter / 2f, 0f);
            netCollider.size = new Vector3(2f * Court.NetHalfWidth, Court.NetHeightCenter, 0.1f);

            // A see-through mesh of thin strands: a solid panel would hide the whole near half of the target court.
            Material strand = Mat("Net Strand", new Color(0.05f, 0.06f, 0.08f), unlit: true);
            for (float sy = 0.1f; sy < Court.NetHeightCenter; sy += 0.12f)
                Prim(PrimitiveType.Cube, "Strand H", net, new Vector3(0f, sy, 0f), new Vector3(2f * Court.NetHalfWidth, 0.008f, 0.008f), strand, castShadows: false);
            for (float x = -Court.NetHalfWidth + 0.25f; x < Court.NetHalfWidth; x += 0.25f)
                Prim(PrimitiveType.Cube, "Strand V", net, new Vector3(x, Court.NetHeightCenter / 2f, 0f), new Vector3(0.008f, Court.NetHeightCenter, 0.008f), strand, castShadows: false);
            Prim(PrimitiveType.Cube, "Net Tape", net, new Vector3(0f, Court.NetHeightCenter + 0.03f, 0f), new Vector3(2f * Court.NetHalfWidth, 0.06f, 0.03f), line);

            // Player spot marker so people know where to stand.
            Prim(PrimitiveType.Cylinder, "Stand Here", env, new Vector3(0f, 0.004f, PlayerZ), new Vector3(0.6f, 0.002f, 0.6f), Mat("Stand Marker", new Color(1f, 0.85f, 0.25f), unlit: true));
            return (court.GetComponent<Renderer>(), apron.GetComponent<Renderer>());
        }

        /// <summary>Two ball kids crouched beside the net posts, one per half of the court width.</summary>
        private static void BuildBallKids()
        {
            Material shirt = Mat("Ball Kid Shirt", new Color(0.35f, 0.3f, 0.85f));
            Material cap = Mat("Ball Kid Cap", new Color(1f, 0.55f, 0.15f));
            Material skin = Mat("Ball Kid Skin", new Color(0.85f, 0.65f, 0.5f));
            foreach (float side in new[] { -1f, 1f })
            {
                var kid = new GameObject(side < 0 ? "Ball Kid L" : "Ball Kid R");
                kid.transform.SetPositionAndRotation(new Vector3(side * 7.2f, 0f, 0.4f), Quaternion.LookRotation(new Vector3(-side, 0f, 0f)));
                Transform body = new GameObject("Body").transform;
                body.SetParent(kid.transform, false);
                Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.5f, 0f), new Vector3(0.34f, 0.45f, 0.3f), shirt);
                Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.08f, 0f), Vector3.one * 0.24f, skin);
                Prim(PrimitiveType.Cylinder, "Cap", body, new Vector3(0f, 1.18f, 0f), new Vector3(0.25f, 0.04f, 0.25f), cap);
                Prim(PrimitiveType.Cube, "Visor", body, new Vector3(0f, 1.16f, 0.15f), new Vector3(0.2f, 0.02f, 0.12f), cap);
                var ballKid = kid.AddComponent<BallKid>();
                Set(ballKid, "side", side);
                Set(ballKid, "body", body);
            }
        }

        /// <summary>The court surfaces, in menu order. The values are only the starting values for a missing asset.</summary>
        private static CourtSurface[] CreateSurfaces() => new[]
        {
            Surface("Hard", new Color(0.16f, 0.34f, 0.62f), new Color(0.18f, 0.42f, 0.36f), 0.75f, 0.85f, Color.clear),
            Surface("Clay", new Color(0.76f, 0.38f, 0.22f), new Color(0.68f, 0.33f, 0.2f), 0.82f, 0.72f, new Color(0.72f, 0.42f, 0.28f)),
            Surface("Grass", new Color(0.33f, 0.62f, 0.3f), new Color(0.27f, 0.52f, 0.25f), 0.70f, 0.92f, Color.clear),
        };

        /// <summary>
        /// Loads the court asset, or creates it with these starting values when it does not exist yet. An existing asset
        /// is never overwritten: once created, the asset (edited in the Inspector) is the source of truth.
        /// </summary>
        private static CourtSurface Surface(string name, Color court, Color apron, float restitution, float friction, Color dust)
        {
            string path = $"{Root}/Settings/Court {name}.asset";
            var s = AssetDatabase.LoadAssetAtPath<CourtSurface>(path);
            if (s) return s;
            s = ScriptableObject.CreateInstance<CourtSurface>();
            s.displayName = name;
            s.courtColor = court;
            s.apronColor = apron;
            s.restitution = restitution;
            s.friction = friction;
            s.dustColor = dust;
            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        private static (Transform head, Transform right, Transform left) BuildRig()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrOriginPath);
            if (!prefab) throw new FileNotFoundException("XR Origin prefab missing. Import XRI Starter Assets 3.5.1.", XrOriginPath);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, PlayerZ), Quaternion.identity);

            // No locomotion at all: the ball always comes to the player (comfort + scope).
            Transform locomotion = Find(rig.transform, "Locomotion");
            if (locomotion) locomotion.gameObject.SetActive(false);
            Transform right = Find(rig.transform, "Right Controller");
            Transform left = Find(rig.transform, "Left Controller");
            if (!right || !left) throw new MissingReferenceException("XR Origin has no Right/Left Controller children.");
            foreach (Transform hand in new[] { right, left })
                foreach (Transform child in hand)
                    child.gameObject.SetActive(false); // rays, poke and teleport interactors are not used
            return (Find(rig.transform, "Main Camera"), right, left);
        }

        private static Racket BuildRacket(Transform rightHand, Transform leftHand)
        {
            var racketGo = new GameObject("Racket");
            racketGo.transform.SetParent(rightHand, false);
            Transform t = racketGo.transform;
            Material frame = Mat("Racket Frame", new Color(0.95f, 0.3f, 0.25f));
            Material strings = Mat("Racket Strings", new Color(0.92f, 0.95f, 0.85f), unlit: true);
            Material grip = Mat("Racket Grip", new Color(0.12f, 0.12f, 0.14f));
            var head = new GameObject("Head").transform;
            head.SetParent(t, false);

            // Racket.fbx: butt at origin, long axis Unity +Y, strings in the YZ plane. Turned so the handle runs
            // along +Z and the hand sits 8 cm up the grip; strings centre is 0.506 m from the butt.
            GameObject model = Model("Racket", t, new Vector3(0f, 0f, -0.08f), Quaternion.Euler(90f, 0f, 0f),
                ("MainPlastic", frame), ("Thread", strings), ("Handle", grip));
            if (model)
            {
                head.localPosition = new Vector3(0f, 0f, 0.426f);
            }
            else
            {
                Prim(PrimitiveType.Cylinder, "Grip", t, new Vector3(0f, 0f, 0.09f), new Vector3(0.034f, 0.13f, 0.034f), grip, rotation: Quaternion.Euler(90f, 0f, 0f));
                Prim(PrimitiveType.Cylinder, "Throat", t, new Vector3(0f, 0f, 0.25f), new Vector3(0.022f, 0.04f, 0.022f), frame, rotation: Quaternion.Euler(90f, 0f, 0f));
                head.localPosition = new Vector3(0f, 0f, 0.45f);
                // Cylinder axis turned onto local X: X = face normal, Y = head width, Z = head length.
                Quaternion faceUp = Quaternion.Euler(0f, 0f, 90f);
                Prim(PrimitiveType.Cylinder, "Frame", head, Vector3.zero, new Vector3(0.32f, 0.016f, 0.38f), frame, rotation: faceUp);
                Prim(PrimitiveType.Cylinder, "Strings", head, Vector3.zero, new Vector3(0.28f, 0.018f, 0.34f), strings, rotation: faceUp);
            }
            // As thin as the strings and see-through: a hint of where to aim, not a disc sitting on the face.
            Prim(PrimitiveType.Cylinder, "Sweet Spot", head, Vector3.zero, new Vector3(0.08f, 0.001f, 0.08f),
                SeeThrough(Mat("Racket Sweet Spot", new Color(1f, 0.85f, 0.25f, 0.3f), unlit: true), additive: false),
                rotation: Quaternion.Euler(0f, 0f, 90f));

            // Swing trail from the tip of the head; Racket turns emission on only during fast swings.
            var trailGo = new GameObject("Swing Trail");
            trailGo.transform.SetParent(head, false);
            trailGo.transform.localPosition = new Vector3(0f, 0f, 0.17f);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.time = 0.16f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.02f;
            trail.emitting = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = ParticleMat("Swing Trail Vertex");
            trail.startColor = new Color(0.75f, 0.95f, 1f, 1f);
            trail.endColor = new Color(0.3f, 0.6f, 1f, 0f);

            var racket = racketGo.AddComponent<Racket>();
            Set(racket, "swingTrail", trail);
            Set(racket, "rightHandAnchor", rightHand);
            Set(racket, "leftHandAnchor", leftHand);
            Set(racket, "head", head);
            if (model)
            {
                Set(racket, "headHalfWidth", 0.14f);  // model strings ±0.127 m plus frame
                Set(racket, "headHalfLength", 0.18f); // model strings ±0.17 m plus frame
            }
            return racket;
        }

        private static TennisBall BuildBallTemplate()
        {
            GameObject ball = Prim(PrimitiveType.Sphere, "Ball Template", null, new Vector3(0f, -5f, 0f), Vector3.one * 0.09f,
                Mat("Ball", new Color(0.85f, 1f, 0.2f)), keepCollider: true, castShadows: false);
            ball.GetComponent<SphereCollider>().sharedMaterial = PhysicsMat();
            // TennisBall.fbx is a 1 m sphere, so under the 0.09 scale it matches the collider exactly.
            if (Model("TennisBall", ball.transform, Vector3.zero, Quaternion.identity,
                    ("JAUNE", Mat("Ball", new Color(0.85f, 1f, 0.2f))), ("BLANC", Mat("Ball Seam", Color.white))))
                ball.GetComponent<MeshRenderer>().enabled = false;

            var body = ball.AddComponent<Rigidbody>();
            body.mass = 0.057f;
            body.linearDamping = 0f;
            body.angularDamping = 0.3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject shadow = Prim(PrimitiveType.Cylinder, "Blob Shadow", ball.transform, Vector3.zero, Vector3.one,
                Mat("Ball Shadow", new Color(0.04f, 0.07f, 0.06f), unlit: true), castShadows: false);

            var trail = ball.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.startWidth = 0.07f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = ParticleMat("Ball Trail Vertex"); // vertex colours, so the trail can turn hot during a combo
            trail.startColor = TennisBall.NormalTrail;
            trail.endColor = new Color(TennisBall.NormalTrail.r, TennisBall.NormalTrail.g, TennisBall.NormalTrail.b, 0f);

            var tennisBall = ball.AddComponent<TennisBall>();
            Set(tennisBall, "blobShadow", shadow.transform);
            Set(tennisBall, "trail", trail);
            ball.SetActive(false);
            return tennisBall;
        }

        private static BallMachine BuildBallBot(TennisBall ballTemplate, Transform head, Racket racket, TargetManager targets, FeedbackHub feedback)
        {
            Transform bot = new GameObject("BallBot").transform;
            bot.SetPositionAndRotation(new Vector3(0f, 0f, 11.2f), Quaternion.Euler(0f, 180f, 0f));
            bot.localScale = Vector3.one * 1.4f; // reads as a character from 24 m away, not a prop

            Material white = Mat("Bot White", new Color(0.92f, 0.93f, 0.95f));
            Material orange = Mat("Bot Orange", new Color(1f, 0.55f, 0.15f));
            Material dark = Mat("Bot Dark", new Color(0.1f, 0.11f, 0.13f));
            Material eyeMat = Mat("Bot Eye", new Color(0.2f, 0.9f, 1f) * 2.5f, unlit: true);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(bot, false);
            Renderer leftEye, rightEye;
            Transform barrel;

            // BallBot.fbx: a four-legged turret, feet at origin, 1.7 m tall, barrels toward +Z.
            GameObject model = Model("BallBot", bot, Vector3.zero, Quaternion.identity,
                ("Gral_Metal", orange), ("Black", dark), ("Light", Mat("Bot Visor", new Color(0.05f, 0.15f, 0.2f), unlit: true)));
            if (model)
            {
                var body = bot.gameObject.AddComponent<CapsuleCollider>(); // balls that hit the bot bounce off it
                body.center = new Vector3(0f, 1.1f, 0f);
                body.radius = 0.55f;
                body.height = 1.6f;
                leftEye = Prim(PrimitiveType.Sphere, "Eye L", bot, new Vector3(-0.11f, 1.32f, 0.47f), Vector3.one * 0.12f, eyeMat).GetComponent<Renderer>();
                rightEye = Prim(PrimitiveType.Sphere, "Eye R", bot, new Vector3(0.11f, 1.32f, 0.47f), Vector3.one * 0.12f, eyeMat).GetComponent<Renderer>();
                muzzle.localPosition = new Vector3(0f, 1.22f, 1.4f);
                barrel = model.transform; // the whole turret squashes on each shot
            }
            else
            {
                Prim(PrimitiveType.Cylinder, "Base", bot, new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.15f, 0.9f), dark, keepCollider: true);
                Prim(PrimitiveType.Capsule, "Body", bot, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.55f, 0.6f), white, keepCollider: true);
                Prim(PrimitiveType.Sphere, "Head", bot, new Vector3(0f, 1.55f, 0f), new Vector3(0.6f, 0.5f, 0.55f), orange);
                Prim(PrimitiveType.Cube, "Visor", bot, new Vector3(0f, 1.58f, 0.25f), new Vector3(0.46f, 0.18f, 0.06f), dark);
                leftEye = Prim(PrimitiveType.Sphere, "Eye L", bot, new Vector3(-0.1f, 1.58f, 0.29f), Vector3.one * 0.09f, eyeMat).GetComponent<Renderer>();
                rightEye = Prim(PrimitiveType.Sphere, "Eye R", bot, new Vector3(0.1f, 1.58f, 0.29f), Vector3.one * 0.09f, eyeMat).GetComponent<Renderer>();
                Prim(PrimitiveType.Cylinder, "Antenna", bot, new Vector3(0f, 1.9f, 0f), new Vector3(0.02f, 0.12f, 0.02f), dark);
                Prim(PrimitiveType.Sphere, "Antenna Tip", bot, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.07f, Mat("Bot Red", new Color(1f, 0.25f, 0.25f), unlit: true));
                barrel = Prim(PrimitiveType.Cylinder, "Barrel", bot, new Vector3(0f, 1.1f, 0.42f), new Vector3(0.22f, 0.22f, 0.22f), orange, rotation: Quaternion.Euler(90f, 0f, 0f)).transform;
                muzzle.localPosition = new Vector3(0f, 1.1f, 0.72f);
            }

            var machine = bot.gameObject.AddComponent<BallMachine>();
            Set(machine, "ballTemplate", ballTemplate);
            Set(machine, "muzzle", muzzle);
            Set(machine, "barrel", barrel);
            Set(machine, "eyes", new[] { leftEye, rightEye });
            const float eyeGlow = 2.5f; // HDR so the eyes bloom, most of all on the serve telegraph
            Set(machine, "eyeIdle", new Color(0.2f, 0.9f, 1f) * eyeGlow);
            Set(machine, "eyeTelegraph", new Color(1f, 0.85f, 0.1f) * eyeGlow);
            Set(machine, "eyeHurt", new Color(1f, 0.25f, 0.25f) * eyeGlow);
            Set(machine, "eyeHappy", new Color(0.4f, 1f, 0.4f) * eyeGlow);
            Set(machine, "playerHead", head);
            Set(machine, "racket", racket);
            Set(machine, "targets", targets);
            Set(machine, "feedback", feedback);
            Set(machine, "eyeWide", new Color(1f, 0.45f, 0.1f) * eyeGlow);

            // Wide-serve marker (BallMachine moves it): a pulsing disc where the ball will arrive, beside the player and
            // out of view while they watch BallBot, so a glowing lane runs from it toward the net, in view.
            Transform marker = new GameObject("Wide Serve Marker").transform;
            Material glow = SeeThrough(Mat("Wide Marker", new Color(1f, 0.45f, 0.1f, 0.55f) * 1.6f, unlit: true), additive: true);
            Prim(PrimitiveType.Cylinder, "Disc", marker, new Vector3(0f, 0.008f, 0f), new Vector3(0.7f, 0.004f, 0.7f), glow, castShadows: false);
            Prim(PrimitiveType.Cube, "Lane", marker, new Vector3(0f, 0.008f, 3.3f), new Vector3(0.14f, 0.004f, 6f), glow, castShadows: false);
            Set(machine, "wideMarker", marker);

            // Step cue: chevrons in the player's eye-line toward the lane, one per step needed, and a how-to line
            // for the first few wide serves.
            Transform cueRoot = new GameObject("Step Cue").transform;
            var chevrons = new Transform[3];
            const float arm = 0.18f; // half the chevron's height; it points along +X
            for (int i = 0; i < chevrons.Length; i++)
            {
                chevrons[i] = new GameObject($"Chevron {i}").transform;
                chevrons[i].SetParent(cueRoot, false);
                foreach (float s in new[] { 1f, -1f })
                    Prim(PrimitiveType.Cube, "Arm", chevrons[i], new Vector3(0f, 0f, s * arm), new Vector3(arm * 2.83f, 0.004f, 0.09f),
                        glow, castShadows: false, rotation: Quaternion.Euler(0f, 45f * s, 0f));
            }
            TextMeshPro hint = Text("Step Hint", cueRoot, Vector3.zero, "FLICK THE STICK RIGHT TO STEP >>", 1.4f, new Color(1f, 0.7f, 0.35f), 4.5f, 0.4f);
            var cue = cueRoot.gameObject.AddComponent<StepCue>();
            Set(cue, "machine", machine);
            Set(cue, "playerHead", head);
            Set(cue, "chevrons", chevrons);
            Set(cue, "hint", hint);
            return machine;
        }

        private static TargetManager BuildTargets()
        {
            Transform root = new GameObject("Targets").transform;
            Material white = Mat("Target Ring", Color.white, unlit: true);
            Mesh band = ArtFactory.GlowBand();
            (float radius, int points, Color color, Vector3 pos)[] discs =
            {
                (1.1f, 10, new Color(0.25f, 0.65f, 1f), new Vector3(-2f, 0.002f, 8f)),
                (0.75f, 25, new Color(1f, 0.6f, 0.15f), new Vector3(2f, 0.002f, 6f)),
                (0.45f, 50, new Color(1f, 0.25f, 0.35f), new Vector3(0f, 0.002f, 10f)),
            };

            var floor = new Target[discs.Length];
            for (int i = 0; i < discs.Length; i++)
            {
                var (radius, points, color, pos) = discs[i];
                Transform t = new GameObject($"Floor Target {points}").transform;
                t.SetParent(root, false);
                t.localPosition = pos;
                Material mat = Mat($"Target {points}", color * 1.1f, unlit: true);
                Prim(PrimitiveType.Cylinder, "Disc", t, Vector3.zero, new Vector3(2f * radius, 0.002f, 2f * radius), mat, castShadows: false);
                Prim(PrimitiveType.Cylinder, "Ring", t, new Vector3(0f, 0.0005f, 0f), new Vector3(1.3f * radius, 0.002f, 1.3f * radius), white, castShadows: false);
                Prim(PrimitiveType.Cylinder, "Bull", t, new Vector3(0f, 0.001f, 0f), new Vector3(1.0f * radius, 0.002f, 1.0f * radius), mat, castShadows: false);
                // A low glowing wall around the disc and a standing number: flat discs vanish at a 20 m grazing angle.
                var glow = new GameObject("Glow");
                glow.transform.SetParent(t, false);
                glow.transform.localScale = new Vector3(2f * radius, 0.45f, 2f * radius);
                glow.AddComponent<MeshFilter>().sharedMesh = band;
                var glowRenderer = glow.AddComponent<MeshRenderer>();
                glowRenderer.sharedMaterial = GlowMat($"Target Glow {points}", color * 1.6f);
                glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                TextMeshPro label = Text("Points", t, new Vector3(0f, 0.75f, 0f), points.ToString(), 4f, Color.white, 2f, 1f);
                label.outlineWidth = 0.25f;
                label.outlineColor = new Color32(0, 0, 0, 220);
                floor[i] = TargetComponent(t.gameObject, false, false, points, radius, color);
                Set(floor[i], "pulse", glow.transform);
            }

            var orbs = new Target[3];
            for (int i = 0; i < orbs.Length; i++)
                orbs[i] = Orb(root, $"Orb {i}", 0.3f, 30, new Color(0.85f, 0.35f, 1f), false);
            Target golden = Orb(root, "Golden Orb", 0.35f, 50, new Color(1f, 0.8f, 0.15f), true);

            var manager = root.gameObject.AddComponent<TargetManager>();
            Set(manager, "floorTargets", floor);
            Set(manager, "floatingTargets", orbs);
            Set(manager, "goldenTarget", golden);
            return manager;
        }

        private static Target Orb(Transform parent, string name, float radius, int points, Color color, bool golden)
        {
            GameObject orb = Prim(PrimitiveType.Sphere, name, parent, new Vector3(0f, 2f, 6f), Vector3.one * (2f * radius),
                Mat(golden ? "Orb Golden" : "Orb", color, emission: color * (golden ? 1.2f : 0.7f)), keepCollider: true);
            orb.GetComponent<SphereCollider>().isTrigger = true;
            var body = orb.AddComponent<Rigidbody>();
            body.isKinematic = true;
            Prim(PrimitiveType.Cylinder, "Halo", orb.transform, Vector3.zero, new Vector3(1.5f, 0.01f, 1.5f), Mat("Orb Halo", Color.white, unlit: true), castShadows: false);
            Target target = TargetComponent(orb, true, golden, points, radius, color);
            orb.SetActive(false);
            return target;
        }

        private static Target TargetComponent(GameObject go, bool floating, bool golden, int points, float radius, Color color)
        {
            var target = go.AddComponent<Target>();
            Set(target, "floating", floating);
            Set(target, "golden", golden);
            Set(target, "points", points);
            Set(target, "radius", radius);
            Set(target, "color", color);
            return target;
        }

        // ---------------------------------------------------------------- feedback & UI

        private static FeedbackHub BuildFeedback(Transform head)
        {
            Transform root = new GameObject("Feedback").transform;
            Material particle = ParticleMat();
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            ParticleSystem burst = Particles("Target Burst", root, particle, cube, 2.5f, 6f, 0.09f, 0.9f, 0.8f);
            ParticleSystem sparks = Particles("Hit Sparks", root, particle, cube, 1.5f, 4.5f, 0.03f, 0.4f, 0.2f);
            ParticleSystem dust = Particles("Clay Dust", root, particle, cube, 0.3f, 1.2f, 0.07f, 0.7f, -0.05f);
            GameObject flash = Prim(PrimitiveType.Sphere, "Impact Flash", root, Vector3.zero, Vector3.one, Mat("Flash", Color.white, unlit: true), castShadows: false);
            flash.SetActive(false);

            TextMeshPro popup = Text("Popup Template", root, Vector3.zero, "+10", 3f, Color.white, 4f, 1f);
            popup.outlineWidth = 0.2f;
            popup.outlineColor = new Color32(0, 0, 0, 200);
            var popupComponent = popup.gameObject.AddComponent<ScorePopup>();
            popup.gameObject.SetActive(false);

            var hub = root.gameObject.AddComponent<FeedbackHub>();
            Set(hub, "burst", burst);
            Set(hub, "sparks", sparks);
            Set(hub, "dust", dust);
            Set(hub, "flashTemplate", flash.GetComponent<Renderer>());
            Set(hub, "popupTemplate", popupComponent);
            Set(hub, "viewer", head);
            return hub;
        }

        private static (Hud hud, TMP_Text highScores, Transform scoreAnchor) BuildHud()
        {
            var hud = new GameObject("Hud").AddComponent<Hud>();
            // The score lives on the stadium's big screen (built by BuildStadium), so nothing floats over the court.
            Vector3 screenFront = BigScreen + new Vector3(0f, 0f, -0.15f);
            TextMeshPro title = Text("Big Screen Title", hud.transform, screenFront + new Vector3(0f, 0.45f, 0f), "TARGET RUSH", 16f, new Color(1f, 0.85f, 0.25f),
                BigScreenSize.x - 1f, 2.2f);
            // Best scores under the title, hidden with it while a round shows the live score.
            TextMeshPro highScores = Text("High Scores", title.transform, new Vector3(0f, -1.55f, 0f), "", 6f, new Color(0.8f, 0.9f, 1f), BigScreenSize.x - 1f, 0.8f);
            Transform board = new GameObject("Scoreboard").transform;
            board.SetParent(hud.transform, false);
            board.localPosition = screenFront;
            var label = new Color(1f, 0.8f, 0.3f);
            Text("Score Label", board, new Vector3(-2.3f, 1.3f, 0f), "SCORE", 6f, label, 8.6f, 0.7f);
            Text("Time Label", board, new Vector3(4.5f, 1.3f, 0f), "TIME LEFT", 6f, label, 4.2f, 0.7f);
            TextMeshPro score = Text("Score", board, new Vector3(-2.3f, 0.05f, 0f), "0", 20f, Color.white, 8.6f, 2.2f);
            TextMeshPro time = Text("Time", board, new Vector3(4.5f, 0.05f, 0f), "1:00", 14f, Color.white, 4.2f, 1.6f);
            TextMeshPro combo = Text("Combo", board, new Vector3(0f, -1.4f, 0f), "", 7.5f, new Color(0.55f, 0.95f, 1f), 13f, 0.8f);
            Prim(PrimitiveType.Cube, "Divider", board, new Vector3(2.2f, 0.25f, 0.05f), new Vector3(0.08f, 2.4f, 0.02f),
                Mat("Board Rim Gold", new Color(1f, 0.75f, 0.2f) * 1.4f, unlit: true), castShadows: false);

            TextMeshPro message = Text("Message", hud.transform, new Vector3(0f, 1.8f, PlayerZ + 3.2f), "", 2.6f, Color.white, 4f, 1f);
            message.outlineWidth = 0.15f;
            message.gameObject.SetActive(false);
            // Results card sits a little high, so the RETRY / MENU targets show under it from the player's eyes.
            TextMeshPro results = Text("Results", hud.transform, new Vector3(0f, 2.13f, PlayerZ + 2.6f), "", 1.2f, Color.white, 4f, 2f);
            results.textWrappingMode = TextWrappingModes.Normal;
            results.gameObject.SetActive(false);

            // Three result "stars" (spinning gems) in the gap the results text leaves under the score.
            Material gem = Mat("Star", Color.white, unlit: true);
            Mesh starMesh = ArtFactory.Star();
            var stars = new Renderer[3];
            for (int i = 0; i < stars.Length; i++)
            {
                GameObject star = Prim(PrimitiveType.Cube, $"Star {i + 1}", hud.transform, new Vector3(-0.32f + 0.32f * i, 2.04f, PlayerZ + 2.58f),
                    Vector3.one * 0.2f, gem, castShadows: false);
                star.GetComponent<MeshFilter>().sharedMesh = starMesh;
                stars[i] = star.GetComponent<Renderer>();
            }
            Set(hud, "stars", stars);
            // Dark backing card so the far scoreboard never shows through the results text.
            GameObject panel = Framed("Results Panel", hud.transform, new Vector3(0f, 2.1f, PlayerZ + 2.7f), new Vector3(2.4f, 1.3f, 0.04f), 0.18f,
                Mat("Results Panel", new Color(0.04f, 0.06f, 0.14f)), Mat("Board Rim Cyan", new Color(0.2f, 0.85f, 1f) * 1.4f, unlit: true), 0.05f, castShadows: false);
            panel.SetActive(false);
            Set(hud, "resultsPanel", panel);

            Set(hud, "scoreboard", board.gameObject);
            Set(hud, "idleScreen", title.gameObject);
            Set(hud, "scoreText", score);
            Set(hud, "timeText", time);
            Set(hud, "comboText", combo);
            Set(hud, "messageText", message);
            Set(hud, "resultsText", results);
            board.gameObject.SetActive(false);
            return (hud, highScores, score.transform);
        }

        // Menu targets float 4 m out over the player's side of the court: far enough to need a real throw or shot,
        // low enough to stay under the big screen from the player's eyes.
        private const float MenuTargetDistance = 4f;

        private static (GameObject menu, MenuTarget courtTarget) BuildMenu(GameManager game, FeedbackHub feedback, DifficultySettings[] difficulties)
        {
            var menu = new GameObject("Menu");
            menu.transform.position = new Vector3(0f, 0f, PlayerZ);
            // No title or best scores here: the big screen shows both in the menu. The pedestal says what to do.

            // One target per difficulty, labelled and coloured from its asset. The row is laid out for three.
            for (int i = 0; i < difficulties.Length; i++)
            {
                string label = difficulties[i].displayName.ToUpperInvariant();
                var position = new Vector3((i - 1) * 1.4f, i == 1 ? 1.35f : 1.2f, MenuTargetDistance);
                MenuTarget target = MenuTargetAt(label, menu.transform, position, 0.48f, label, difficulties[i].color, feedback);
                UnityEventTools.AddIntPersistentListener(target.onHit, game.StartGame, i);
            }

            MenuTarget court = MenuTargetAt("Court", menu.transform, new Vector3(2.7f, 0.8f, MenuTargetDistance), 0.38f, "COURT\nHARD",
                new Color(0.85f, 0.6f, 0.4f), feedback);
            UnityEventTools.AddPersistentListener(court.onHit, game.CycleCourt);
            MenuTarget howTo = MenuTargetAt("HowTo", menu.transform, new Vector3(-2.7f, 0.8f, MenuTargetDistance), 0.38f, "HOW TO\nPLAY",
                new Color(0.3f, 0.85f, 1f), feedback);
            UnityEventTools.AddBoolPersistentListener(howTo.onHit, game.ShowHowTo, true);
            return (menu, court);
        }

        private const string ControllerModel = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Models/UniversalController.fbx";

        /// <summary>
        /// How to Play: a panel in the menu targets' place, one cell per control with a picture (the XRI sample's
        /// generic controller with that control lit up, or the racket) and what it does. BACK, beside it, closes it.
        /// </summary>
        private static GameObject BuildHowTo(GameManager game, FeedbackHub feedback)
        {
            var root = new GameObject("How To Play");
            root.transform.position = new Vector3(0f, 0f, PlayerZ);
            const float z = 3.2f; // nearer than the targets, so the small print reads
            Transform panel = Framed("How To Panel", root.transform, new Vector3(0f, 1.95f, z), new Vector3(3.3f, 1.9f, 0.04f), 0.16f,
                Mat("Results Panel", new Color(0.04f, 0.06f, 0.14f)), Mat("Board Rim Cyan", new Color(0.2f, 0.85f, 1f) * 1.4f, unlit: true),
                0.05f, castShadows: false).transform;
            var gold = new Color(1f, 0.85f, 0.25f);
            var ink = new Color(0.85f, 0.93f, 1f);
            Text("Title", panel, new Vector3(0f, 0.76f, -0.04f), "HOW TO PLAY", 2.2f, gold, 2.6f, 0.3f);
            Text("Subtitle", panel, new Vector3(0f, 0.58f, -0.04f), "In the menu, throw a ball at a target or hit it there with the racket", 0.75f, ink, 3f, 0.15f);

            Material body = Mat("HowTo Controller", new Color(0.55f, 0.58f, 0.65f));
            Material lit = Mat("HowTo Highlight", new Color(1f, 0.55f, 0.15f) * 2.2f, unlit: true);
            var controller = AssetDatabase.LoadAssetAtPath<GameObject>(ControllerModel);
            // The sample controller points its tip along -Z, buttons on top (+Y), trigger under the tip, grip on the left.
            Quaternion top = Quaternion.AngleAxis(25f, Vector3.up) * Quaternion.AngleAxis(-15f, Vector3.right) * Quaternion.LookRotation(Vector3.down, Vector3.back);
            Quaternion side = Quaternion.AngleAxis(20f, Vector3.up) * Quaternion.LookRotation(new Vector3(-0.766f, -0.643f, 0f), new Vector3(-0.643f, 0.766f, 0f));
            (string title, string text, string[] parts, Quaternion view)[] cells =
            {
                ("GRIP or TRIGGER", "Take the racket: it stays\nin your hand. Hold a ball,\nlet go to throw it.", new[] { "Trigger", "Bumper" }, side),
                ("SWING", "Hit the ball onto targets.\nSwing faster for more pace.\nAim with the sweet spot.", null, Quaternion.identity),
                ("THUMBSTICK", "In a round, flick left or\nright to step 1 m. Follow\nthe orange lane and arrows.", new[] { "ThumbStick", "ThumbStick_Base" }, top),
                ("B or Y", "Back to the menu,\nat any time.", new[] { "Button_B" }, top),
            };
            const float pictureScale = 3.5f;
            var modelCentre = new Vector3(0f, -0.034f, 0.027f); // bounds centre of the sample controller
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = new Vector3(i % 2 == 0 ? -0.82f : 0.82f, i < 2 ? 0.16f : -0.5f, -0.05f);
                Vector3 picture = cell + new Vector3(-0.5f, -0.04f, -0.08f);
                if (cells[i].parts == null)
                {
                    Quaternion tilt = Quaternion.Euler(0f, 0f, -30f) * Quaternion.Euler(0f, 90f, 0f);
                    GameObject racket = Model("Racket", panel, picture - tilt * new Vector3(0f, 0.2f, 0f), tilt,
                        ("MainPlastic", Mat("Racket Frame", new Color(0.95f, 0.3f, 0.25f))),
                        ("Thread", Mat("Racket Strings", new Color(0.92f, 0.95f, 0.85f), unlit: true)),
                        ("Handle", Mat("Racket Grip", new Color(0.12f, 0.12f, 0.14f))));
                    if (racket)
                    {
                        racket.transform.localScale = Vector3.one * 0.58f;
                        foreach (Renderer renderer in racket.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                else if (controller)
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(controller, panel);
                    model.transform.SetLocalPositionAndRotation(picture - cells[i].view * (modelCentre * pictureScale), cells[i].view);
                    model.transform.localScale = Vector3.one * pictureScale;
                    foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                    {
                        renderer.sharedMaterial = System.Array.IndexOf(cells[i].parts, renderer.name) >= 0 ? lit : body;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                TextMeshPro title = Text($"{cells[i].title} Title", panel, cell + new Vector3(0.36f, 0.2f, 0f), cells[i].title, 1.15f, gold, 1.1f, 0.15f);
                title.alignment = TextAlignmentOptions.Left;
                TextMeshPro text = Text($"{cells[i].title} Text", panel, cell + new Vector3(0.36f, -0.08f, 0f), cells[i].text, 0.68f, ink, 1.1f, 0.36f);
                text.alignment = TextAlignmentOptions.TopLeft;
            }

            MenuTarget back = MenuTargetAt("BACK", root.transform, new Vector3(2.05f, 1.25f, z), 0.32f, "BACK", new Color(0.3f, 0.6f, 1f), feedback);
            UnityEventTools.AddBoolPersistentListener(back.onHit, game.ShowHowTo, false);
            root.SetActive(false);
            return root;
        }

        private static GameObject BuildResults(GameManager game, FeedbackHub feedback)
        {
            var results = new GameObject("Results Menu");
            results.transform.position = new Vector3(0f, 0f, PlayerZ);
            // Low, under the results card from the player's eyes.
            MenuTarget retry = MenuTargetAt("RETRY", results.transform, new Vector3(-1.1f, 0.9f, MenuTargetDistance), 0.42f, "RETRY",
                new Color(0.4f, 0.95f, 0.45f), feedback);
            UnityEventTools.AddPersistentListener(retry.onHit, game.Retry);
            MenuTarget menu = MenuTargetAt("MENU", results.transform, new Vector3(1.1f, 0.9f, MenuTargetDistance), 0.42f, "MENU",
                new Color(0.3f, 0.6f, 1f), feedback);
            UnityEventTools.AddPersistentListener(menu.onHit, game.GoToMenu);
            results.SetActive(false);
            return results;
        }

        /// <summary>Round target facing the player: a coloured disc with a white ring and a glowing rim, the label on top, and a ball trigger around it.</summary>
        private static MenuTarget MenuTargetAt(string name, Transform parent, Vector3 localPos, float radius, string label, Color color, FeedbackHub feedback)
        {
            var root = new GameObject($"Target {name}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = radius * 1.1f; // a ball clipping the rim still counts

            Transform face = new GameObject("Face").transform;
            face.SetParent(root.transform, false);
            FlatLayer("Rim", face, SavedFlat("Menu Target Rim", ArtFactory.FlatArc(0.94f, 1.08f, 0f, 360f)), radius,
                Mat($"Menu Target {name} Rim", color * 1.8f, unlit: true), 0f); // HDR, so it blooms
            FlatLayer("Fill", face, SavedFlat("Menu Target Disc", ArtFactory.FlatDisc(1f)), radius, Mat($"Menu Target {name}", color, unlit: true), -0.004f);
            FlatLayer("Ring", face, SavedFlat("Menu Target Ring", ArtFactory.FlatArc(0.78f, 0.88f, 0f, 360f)), radius,
                Mat("Menu Target White", new Color(0.95f, 0.96f, 1f), unlit: true), -0.008f);
            // Shrinks to fit inside the white ring; dark lettering on the bright discs, white on the darker ones.
            bool bright = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b > 0.6f;
            TextMeshPro text = Text("Label", face, new Vector3(0f, 0f, -0.02f), label, radius * 4.4f, bright ? new Color(0.06f, 0.08f, 0.2f) : Color.white,
                radius * 1.45f, radius * 1.2f);
            text.enableAutoSizing = true;
            text.fontSizeMin = radius;
            text.fontSizeMax = radius * 4.4f;
            if (!bright)
            {
                text.outlineWidth = 0.25f;
                text.outlineColor = new Color32(10, 12, 30, 255);
            }

            var target = root.AddComponent<MenuTarget>();
            Set(target, "face", face);
            Set(target, "label", text);
            Set(target, "feedback", feedback);
            Set(target, "color", color);
            return target;
        }

        private static void FlatLayer(string name, Transform parent, Mesh mesh, float scale, Material mat, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Mesh SavedFlat(string name, Mesh mesh)
        {
            mesh.name = name;
            return ArtFactory.SaveMesh(mesh);
        }

        /// <summary>
        /// Snap step on the rig, with the black shell round the head it fades across each hop. The stand marker rides
        /// with the rig, so it always shows the middle of the player's space.
        /// </summary>
        private static void BuildSnapStep(Transform head, GameManager game, Racket racket, Grabber[] hands)
        {
            Transform rig = head.root;
            Material black = SeeThrough(Mat("Step Fade", new Color(0f, 0f, 0f, 0f), unlit: true), additive: false);
            black.SetFloat("_Cull", (float)CullMode.Off);   // seen from inside
            black.renderQueue = (int)RenderQueue.Overlay; // over the hologram hands and particles too
            GameObject shell = Prim(PrimitiveType.Sphere, "Step Fade", head, Vector3.zero, Vector3.one * 0.2f, black, castShadows: false);

            var snap = rig.gameObject.AddComponent<SnapStep>();
            Set(snap, "rig", rig);
            Set(snap, "fade", shell.GetComponent<Renderer>());
            Set(snap, "game", game);
            Set(snap, "racket", racket);
            Set(snap, "hands", hands);
            GameObject.Find("Stand Here").transform.SetParent(rig, true);
        }

        private const string HandModels = "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models";

        /// <summary>
        /// A grabber and a posed hand mesh on each controller, with a palm point where a held ball sits.
        /// The XR Hands sample hand is modelled flat: fingers +Z, back of the hand +Y, little finger +X on the right hand.
        /// The controller's grip pose runs +Z along the tube of the closed fingers (little finger to thumb), +X to the
        /// player's right, +Y back toward the wrist; so the hand turns fingers onto -Y and the back of the hand onto the
        /// outside, and sits so the closed fingers wrap the racket handle on the controller's Z axis.
        /// </summary>
        private static Grabber[] BuildHands(Racket racket, Transform right, Transform left)
        {
            var hands = new Grabber[2];
            Transform[] controllers = { right, left };
            Material hologram = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Hand Hologram.mat");
            if (!hologram)
            {
                hologram = new Material(Shader.Find("TennisArcade/Hologram Hand"));
                AssetDatabase.CreateAsset(hologram, $"{Root}/Materials/Hand Hologram.mat");
            }
            for (int i = 0; i < 2; i++)
            {
                bool isLeft = i == 1;
                float side = isLeft ? -1f : 1f;
                hands[i] = controllers[i].gameObject.AddComponent<Grabber>();
                Set(hands[i], "left", isLeft);
                Set(hands[i], "racket", racket);

                Transform palm = new GameObject("Palm").transform;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{HandModels}/{(isLeft ? "Left" : "Right")}Hand.fbx");
                if (asset)
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, controllers[i]);
                    model.name = isLeft ? "Left Hand Model" : "Right Hand Model";
                    model.transform.SetLocalPositionAndRotation(new Vector3(0.028f * side, 0.012f, 0.008f),
                        Quaternion.LookRotation(Vector3.down, isLeft ? Vector3.left : Vector3.right));
                    foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        skin.sharedMaterial = hologram;
                        skin.shadowCastingMode = ShadowCastingMode.Off; // light, not flesh
                    }
                    Set(model.AddComponent<HandVisual>(), "grabber", hands[i]);
                    // Held ball: 5.5 cm out of the palm (ball radius plus palm skin), a little toward the fingers.
                    palm.SetParent(model.transform, false);
                    palm.localPosition = new Vector3(0f, -0.056f, -0.012f);
                    palm.SetParent(controllers[i], true);
                }
                else
                {
                    Debug.LogWarning($"[TennisArcade] {HandModels} missing (import the XR Hands HandVisualizer sample): no hand meshes.");
                    palm.SetParent(controllers[i], false);
                    palm.localPosition = new Vector3(0f, -0.03f, 0.06f);
                }
                Set(hands[i], "palm", palm);
            }
            return hands;
        }

        /// <summary>
        /// The menu stand half a metre in front of the player: a column with light rings and a tray that carries the
        /// racket (hovering, handle toward the player) and a ball. Pedestal raises it out of the floor.
        /// </summary>
        private static Pedestal BuildPedestal(Racket racket, TennisBall ballTemplate, FeedbackHub feedback)
        {
            const float top = 0.95f;
            Transform root = new GameObject("Pedestal").transform;
            root.position = new Vector3(0f, 0f, PlayerZ + 0.55f);
            Transform lift = new GameObject("Lift").transform;
            lift.SetParent(root, false);
            Material metal = Mat("Pedestal Metal", new Color(0.13f, 0.15f, 0.22f));
            Material glow = Mat("Pedestal Glow", new Color(0.2f, 0.85f, 1f) * 2f, unlit: true); // HDR, so it blooms

            Prim(PrimitiveType.Cylinder, "Base", lift, new Vector3(0f, 0.04f, 0f), new Vector3(0.42f, 0.04f, 0.42f), metal);
            Prim(PrimitiveType.Cylinder, "Column", lift, new Vector3(0f, top / 2f, 0f), new Vector3(0.14f, top / 2f, 0.14f), metal);
            foreach (float y in new[] { 0.3f, 0.55f, 0.8f })
                Prim(PrimitiveType.Cylinder, "Light Ring", lift, new Vector3(0f, y, 0f), new Vector3(0.16f, 0.006f, 0.16f), glow, castShadows: false);
            GameObject tray = Framed("Tray", lift, new Vector3(0f, top, 0f), new Vector3(0.56f, 0.62f, 0.05f), 0.08f, metal, glow, 0.015f);
            tray.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lay the panel flat; its rim shows around the edge below
            Prim(PrimitiveType.Cylinder, "Ball Cup", lift, new Vector3(-0.14f, top + 0.03f, -0.1f), new Vector3(0.09f, 0.008f, 0.09f), glow, castShadows: false);

            Transform ballSlot = new GameObject("Ball Slot").transform;
            ballSlot.SetParent(lift, false);
            ballSlot.localPosition = new Vector3(-0.14f, top + 0.08f, -0.1f);
            // Racket hovers over the tray, handle toward the player's hand, strings up.
            Transform racketSlot = new GameObject("Racket Slot").transform;
            racketSlot.SetParent(lift, false);
            racketSlot.SetLocalPositionAndRotation(new Vector3(0.13f, top + 0.2f, -0.24f), Quaternion.LookRotation(new Vector3(0f, -0.25f, 1f), Vector3.left));
            racket.transform.SetParent(racketSlot, false);
            racket.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            GameObject floorGlow = new GameObject("Floor Glow");
            floorGlow.transform.SetParent(root, false);
            floorGlow.transform.localScale = Vector3.zero;
            FlatLayer("Ring", floorGlow.transform, SavedFlat("Pedestal Floor Ring", ArtFactory.FlatArc(0.34f, 0.4f, 0f, 360f)), 1f, glow, 0f);
            floorGlow.transform.GetChild(0).SetLocalPositionAndRotation(new Vector3(0f, 0.006f, 0f), Quaternion.Euler(90f, 0f, 0f));

            TextMeshPro hint = Text("Hint", lift, new Vector3(0f, top + 0.3f, 0.32f), "GRAB THE RACKET", 0.55f, new Color(0.75f, 0.95f, 1f), 1.2f, 0.3f);
            hint.outlineWidth = 0.2f;
            hint.outlineColor = new Color32(10, 12, 30, 255);

            var pedestal = root.gameObject.AddComponent<Pedestal>();
            Set(pedestal, "lift", lift);
            Set(pedestal, "floorGlow", floorGlow.transform);
            Set(pedestal, "ballSlot", ballSlot);
            Set(pedestal, "racketSlot", racketSlot);
            Set(pedestal, "racket", racket);
            Set(pedestal, "ballTemplate", ballTemplate);
            Set(pedestal, "feedback", feedback);
            Set(pedestal, "hint", hint);
            return pedestal;
        }

        // ---------------------------------------------------------------- assets

        /// <summary>The game's difficulties, in menu order. The values are only the starting values for a missing asset.</summary>
        private static DifficultySettings[] CreateDifficulties()
        {
            return new[]
            {
                Difficulty("Easy", new Color(0.4f, 0.95f, 0.45f), 3.0f, new Vector2(1.25f, 1.4f), 0f, 0.1f, 1f, 0.25f, new Vector2(1.2f, 1.8f), 0.6f, 1, false, new[] { 120, 280, 450 }),
                Difficulty("Normal", new Color(1f, 0.8f, 0.2f), 2.4f, new Vector2(1.0f, 1.15f), 0.25f, 0.2f, 2f, 0.4f, new Vector2(1.4f, 2.4f), 0.35f, 2, false, new[] { 150, 350, 600 }),
                Difficulty("Hard", new Color(1f, 0.35f, 0.3f), 1.9f, new Vector2(0.8f, 0.95f), 0.5f, 0.3f, 3f, 0.55f, new Vector2(1.6f, 2.8f), 0.15f, 3, true, new[] { 200, 450, 800 }),
            };
        }

        /// <summary>
        /// Loads the difficulty asset, or creates it with these starting values when it does not exist yet. An existing
        /// asset is never overwritten: once created, the asset (edited in the Inspector) is the source of truth.
        /// </summary>
        private static DifficultySettings Difficulty(string name, Color color, float interval, Vector2 preBounce, float backhand,
            float jitter, float slide, float wide, Vector2 wideDistance, float assist, int orbs, bool moving, int[] stars)
        {
            string path = $"{Root}/Settings/Difficulty {name}.asset";
            var d = AssetDatabase.LoadAssetAtPath<DifficultySettings>(path);
            if (d) return d;
            d = ScriptableObject.CreateInstance<DifficultySettings>();
            d.displayName = name;
            d.color = color;
            d.roundSeconds = 60f;
            d.serveInterval = interval;
            d.preBounceTime = preBounce;
            d.backhandChance = backhand;
            d.sideJitter = jitter;
            d.robotSlideRange = slide;
            d.wideChance = wide;
            d.wideDistance = wideDistance;
            d.aimAssist = assist;
            d.floatingTargets = orbs;
            d.movingTargets = moving;
            d.starScores = stars;
            AssetDatabase.CreateAsset(d, path);
            return d;
        }

        private static Material Mat(string name, Color color, bool unlit = false, Color? emission = null)
        {
            string path = $"{Root}/Materials/{name}.mat";
            Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            if (!unlit)
            {
                mat.SetFloat("_Smoothness", 0.25f);
                if (emission.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Textured(Material mat, Texture texture, Vector2 tiling)
        {
            mat.SetTexture("_BaseMap", texture);
            mat.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Additive, double-sided, vertex-alpha material for the target glow bands.</summary>
        private static Material GlowMat(string name, Color color)
        {
            Material mat = ParticleMat(name);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            return SeeThrough(mat, additive: true);
        }

        /// <summary>Makes a URP material see-through: alpha-blended (alpha from its colour), or additive for glows.</summary>
        private static Material SeeThrough(Material mat, bool additive)
        {
            var dst = additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)dst);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)dst);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CrowdMat(string name, Color color)
        {
            Material mat = Mat($"Crowd {name}", color);
            mat.enableInstancing = true; // hundreds of spectators share a handful of materials
            return mat;
        }

        private static Material SkyMat()
        {
            const string path = Root + "/Materials/Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_SunSize", 0.05f);
            mat.SetFloat("_AtmosphereThickness", 0.9f); // thinner air keeps the sky blue instead of olive under the grade
            mat.SetColor("_SkyTint", new Color(0.42f, 0.58f, 0.95f));
            mat.SetColor("_GroundColor", new Color(0.32f, 0.3f, 0.3f));
            mat.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ParticleMat(string name = "Particle")
        {
            string path = $"{Root}/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PhysicsMaterial PhysicsMat()
        {
            const string path = Root + "/Physics/Ball.physicMaterial";
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (!mat)
            {
                mat = new PhysicsMaterial("Ball");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.bounciness = 0.3f;
            mat.dynamicFriction = 0.3f;
            mat.staticFriction = 0.3f;
            mat.bounceCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>
        /// Places Assets/_Project/Models/{name}.fbx (Sketchfab models prepared in Blender) and swaps its imported
        /// materials for project URP materials by name prefix. Returns null when the file is missing, so the
        /// caller falls back to primitives.
        /// </summary>
        private static GameObject Model(string name, Transform parent, Vector3 localPos, Quaternion localRot,
            params (string prefix, Material material)[] remap)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Models/{name}.fbx");
            if (!asset) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = $"{name} Model";
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    foreach (var (prefix, material) in remap)
                        if (mats[i] && mats[i].name.StartsWith(prefix)) mats[i] = material;
                renderer.sharedMaterials = mats;
                Debug.Log($"[TennisArcade] model {name}: bounds {renderer.bounds.size} centre {renderer.bounds.center - parent.position}");
            }
            return go;
        }

        /// <summary>Rounded panel on a slightly larger glowing rim. Returns the root that holds both.</summary>
        private static GameObject Framed(string name, Transform parent, Vector3 localPos, Vector3 size, float radius, Material fill, Material rim,
            float rimWidth, bool castShadows = true)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            Slab("Fill", root.transform, Vector3.zero, size, radius, fill, castShadows);
            var rimSize = new Vector3(size.x + 2f * rimWidth, size.y + 2f * rimWidth, size.z * 0.6f);
            Slab("Rim", root.transform, new Vector3(0f, 0f, size.z * 0.3f), rimSize, radius + rimWidth, rim, false);
            return root;
        }

        private static GameObject Slab(string name, Transform parent, Vector3 localPos, Vector3 size, float radius, Material mat, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = ArtFactory.RoundedSlab(size.x, size.y, size.z, radius);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
            bool keepCollider = false, bool castShadows = true, Quaternion? rotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, rotation ?? Quaternion.identity);
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static TextMeshPro Text(string name, Transform parent, Vector3 localPos, string text, float size, Color color, float width, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            return tmp;
        }

        private static ParticleSystem Particles(string name, Transform parent, Material mat, Mesh mesh, float speedMin, float speedMax,
            float size, float lifetime, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogError($"[TennisArcade] {target.GetType().Name}.{field} not found");
                return;
            }
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case Object[] array:
                    p.arraySize = array.Length;
                    for (int i = 0; i < array.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                    break;
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case Color c: p.colorValue = c; break;
                case Vector3 v: p.vector3Value = v; break;
                default: Debug.LogError($"[TennisArcade] unsupported value for {field}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = Find(child, name);
                if (found) return found;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
