using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TennisArcade.Editor
{
    /// <summary>
    /// The reusable pieces live as prefabs in Prefabs/: the ball, the floor targets (a base and one variant per size), the
    /// orbs (a base and the golden variant), the menu target and BallBot. Like the data assets, a prefab is only built
    /// when it is missing. Once it exists it is the source of truth, so edits made in Prefab Mode survive Build Scene.
    /// Delete a prefab and rebuild to get the generated version back.
    /// </summary>
    public static partial class SceneBuilder
    {
        private const string PrefabFolder = Root + "/Prefabs";

        private static GameObject LoadOrCreatePrefab(string name, Func<GameObject> build)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab) return prefab;
            GameObject go = build();
            go.name = name;
            RecordOverrides(go); // a variant keeps only the changes recorded on its base instance
            prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>An instance of a base prefab, to change and save as a variant.</summary>
        private static GameObject Instance(GameObject basePrefab) => (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);

        /// <summary>Puts a prefab instance in the scene.</summary>
        private static GameObject Spawn(GameObject prefab, string name, Transform parent, Vector3 localPos, Quaternion? localRot = null)
        {
            GameObject go = Instance(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot ?? Quaternion.identity);
            return go;
        }

        /// <summary>
        /// Script changes to a prefab instance have to be recorded as overrides, or saving drops them. Runs on the whole
        /// scene once it is built, and on a variant's base instance before it is saved.
        /// </summary>
        private static void RecordOverrides(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsPartOfPrefabInstance(t)) continue;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                foreach (Component c in t.GetComponents<Component>())
                    if (c) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
        }

        private static void RecordOverrides(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects()) RecordOverrides(root);
        }

        /// <summary>Scales a part and, when given, swaps its material.</summary>
        private static void Shape(Transform part, Vector3 scale, Material mat)
        {
            part.localScale = scale;
            if (mat) part.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// A saved copy of the label font's material with an outline. TMP's outlineWidth setter makes an unsaved copy,
        /// which a scene can hold but a prefab cannot.
        /// </summary>
        private static Material OutlineMat(string name, TMP_FontAsset font, float width, Color32 color)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(font.material);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(font.material);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- ball

        /// <summary>The tennis ball: model, physics, trail and blob shadow. BallBot and the pedestal clone the scene's copy.</summary>
        private static GameObject BuildBallPrefab()
        {
            GameObject ball = Prim(PrimitiveType.Sphere, "Ball", null, Vector3.zero, Vector3.one * 0.09f,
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
            return ball;
        }

        // ---------------------------------------------------------------- targets

        /// <summary>The floor disc variant for one size, made from the "Floor Target" base the first time.</summary>
        private static GameObject FloorTargetPrefab(string size, float radius, int points, Color color)
        {
            GameObject basePrefab = LoadOrCreatePrefab("Floor Target", BuildFloorTargetBase);
            return LoadOrCreatePrefab($"Floor Target {size}", () =>
            {
                GameObject disc = Instance(basePrefab);
                ShapeFloorTarget(disc, radius, points, color, Mat($"Target {points}", color * 1.1f, unlit: true),
                    GlowMat($"Target Glow {points}", color * 1.6f));
                return disc;
            });
        }

        private static GameObject BuildFloorTargetBase()
        {
            var t = new GameObject("Floor Target").transform;
            Prim(PrimitiveType.Cylinder, "Disc", t, Vector3.zero, Vector3.one, null, castShadows: false);
            Prim(PrimitiveType.Cylinder, "Ring", t, new Vector3(0f, 0.0005f, 0f), Vector3.one, Mat("Target Ring", Color.white, unlit: true), castShadows: false);
            Prim(PrimitiveType.Cylinder, "Bull", t, new Vector3(0f, 0.001f, 0f), Vector3.one, null, castShadows: false);
            // A low glowing wall around the disc and a standing number: flat discs vanish at a 20 m grazing angle.
            var glow = new GameObject("Glow");
            glow.transform.SetParent(t, false);
            glow.AddComponent<MeshFilter>().sharedMesh = ArtFactory.GlowBand();
            glow.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            TextMeshPro label = Text("Points", t, new Vector3(0f, 0.75f, 0f), "", 4f, Color.white, 2f, 1f);
            label.fontSharedMaterial = OutlineMat("Label Outline Black", label.font, 0.25f, new Color32(0, 0, 0, 220));

            Target target = TargetComponent(t.gameObject, false, false, 0, 1f, Color.white);
            Set(target, "pulse", glow.transform);
            Set(target, "pointsLabel", label);
            ShapeFloorTarget(t.gameObject, 1f, 10, Color.white, Mat("Target Base", Color.white, unlit: true),
                GlowMat("Target Glow Base", Color.white * 1.6f));
            return t.gameObject;
        }

        /// <summary>Size, colours and points of one floor disc (TargetManager replaces the points from ScoringRules).</summary>
        private static void ShapeFloorTarget(GameObject disc, float radius, int points, Color color, Material fill, Material glow)
        {
            Transform t = disc.transform;
            Shape(t.Find("Disc"), new Vector3(2f * radius, 0.002f, 2f * radius), fill);
            Shape(t.Find("Ring"), new Vector3(1.3f * radius, 0.002f, 1.3f * radius), null);
            Shape(t.Find("Bull"), new Vector3(radius, 0.002f, radius), fill);
            Shape(t.Find("Glow"), new Vector3(2f * radius, 0.45f, 2f * radius), glow);
            t.Find("Points").GetComponent<TMP_Text>().text = points.ToString();
            var target = disc.GetComponent<Target>();
            Set(target, "points", points);
            Set(target, "radius", radius);
            Set(target, "color", color);
        }

        private static GameObject BuildOrbPrefab()
        {
            GameObject orb = Prim(PrimitiveType.Sphere, "Orb", null, Vector3.zero, Vector3.one, null, keepCollider: true);
            orb.GetComponent<SphereCollider>().isTrigger = true;
            var body = orb.AddComponent<Rigidbody>();
            body.isKinematic = true;
            Prim(PrimitiveType.Cylinder, "Halo", orb.transform, Vector3.zero, new Vector3(1.5f, 0.01f, 1.5f), Mat("Orb Halo", Color.white, unlit: true), castShadows: false);
            TargetComponent(orb, true, false, 0, 1f, Color.white);
            ShapeOrb(orb, 0.3f, 30, new Color(0.85f, 0.35f, 1f), false);
            return orb;
        }

        private static void ShapeOrb(GameObject orb, float radius, int points, Color color, bool golden)
        {
            orb.transform.localScale = Vector3.one * (2f * radius);
            orb.GetComponent<Renderer>().sharedMaterial = Mat(golden ? "Orb Golden" : "Orb", color, emission: color * (golden ? 1.2f : 0.7f));
            var target = orb.GetComponent<Target>();
            Set(target, "golden", golden);
            Set(target, "points", points);
            Set(target, "radius", radius);
            Set(target, "color", color);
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

        // ---------------------------------------------------------------- menu target

        private static GameObject BuildMenuTargetBase()
        {
            var root = new GameObject("Menu Target");
            root.AddComponent<SphereCollider>().isTrigger = true;
            Transform face = new GameObject("Face").transform;
            face.SetParent(root.transform, false);
            FlatLayer("Rim", face, SavedFlat("Menu Target Rim", ArtFactory.FlatArc(0.94f, 1.08f, 0f, 360f)), 1f, null, 0f);
            FlatLayer("Fill", face, SavedFlat("Menu Target Disc", ArtFactory.FlatDisc(1f)), 1f, null, -0.004f);
            FlatLayer("Ring", face, SavedFlat("Menu Target Ring", ArtFactory.FlatArc(0.78f, 0.88f, 0f, 360f)), 1f,
                Mat("Menu Target White", new Color(0.95f, 0.96f, 1f), unlit: true), -0.008f);
            TextMeshPro text = Text("Label", face, new Vector3(0f, 0f, -0.02f), "", 1f, Color.white, 1f, 1f);
            text.enableAutoSizing = true;

            var target = root.AddComponent<MenuTarget>();
            Set(target, "face", face);
            Set(target, "label", text);
            ShapeMenuTarget(root, "Base", 0.4f, "MENU\nTARGET", Color.white);
            return root;
        }

        /// <summary>Size, colours and label of one menu target.</summary>
        private static void ShapeMenuTarget(GameObject go, string name, float radius, string label, Color color)
        {
            go.GetComponent<SphereCollider>().radius = radius * 1.1f; // a ball clipping the rim still counts
            Transform face = go.transform.Find("Face");
            Shape(face.Find("Rim"), Vector3.one * radius, Mat($"Menu Target {name} Rim", color * 1.8f, unlit: true)); // HDR, so it blooms
            Shape(face.Find("Fill"), Vector3.one * radius, Mat($"Menu Target {name}", color, unlit: true));
            Shape(face.Find("Ring"), Vector3.one * radius, null);

            // Shrinks to fit inside the white ring; dark lettering on the bright discs, white on the darker ones.
            bool bright = MenuTarget.IsBright(color);
            var text = face.Find("Label").GetComponent<TextMeshPro>();
            text.text = label;
            float size = radius * (label.Length <= 1 ? 9f : label.Length <= 3 ? 6.5f : 4.4f); // a lone "+" or "ON" can be much bigger
            text.enableAutoSizing = false; // TMP keeps the base size only while auto-size is off
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = radius;
            text.fontSizeMax = size;
            text.color = MenuTarget.LabelColorFor(color);
            text.rectTransform.sizeDelta = new Vector2(radius * 1.45f, radius * 1.2f);
            text.fontSharedMaterial = bright ? text.font.material : OutlineMat("Label Outline Navy", text.font, 0.25f, new Color32(10, 12, 30, 255));
            Set(go.GetComponent<MenuTarget>(), "color", color);
        }

        // ---------------------------------------------------------------- BallBot

        /// <summary>BallBot's body, eyes and barrel with its BallMachine. The scene sets the references to things outside it.</summary>
        private static GameObject BuildBallBotPrefab()
        {
            Transform bot = new GameObject("BallBot").transform;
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
            Set(machine, "muzzle", muzzle);
            Set(machine, "barrel", barrel);
            Set(machine, "eyes", new[] { leftEye, rightEye });
            const float eyeGlow = 2.5f; // HDR so the eyes bloom, most of all on the serve telegraph
            Set(machine, "eyeIdle", new Color(0.2f, 0.9f, 1f) * eyeGlow);
            Set(machine, "eyeTelegraph", new Color(1f, 0.85f, 0.1f) * eyeGlow);
            Set(machine, "eyeHurt", new Color(1f, 0.25f, 0.25f) * eyeGlow);
            Set(machine, "eyeHappy", new Color(0.4f, 1f, 0.4f) * eyeGlow);
            Set(machine, "eyeWide", new Color(1f, 0.45f, 0.1f) * eyeGlow);
            return bot.gameObject;
        }
    }
}
