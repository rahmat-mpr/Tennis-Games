using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TennisArcade.Editor
{
    /// <summary>
    /// The stadium: a seating bowl that wraps the court (risers, seats, aisles with stairs and handrails), parapets
    /// with LED sponsor boards, cantilever roofs with a ribbon board and floodlights, suites, a big screen, the umpire
    /// chair and player benches. All static pieces are merged per material at the end, so the whole stadium is a
    /// handful of draw calls; only the crowd stays separate because it moves.
    /// </summary>
    public static partial class SceneBuilder
    {
        private const int StandRows = 6;
        private const float RowDepth = 0.85f, RowRise = 0.45f, FirstRowHeight = 0.55f;
        private const float SideFront = 8.4f;    // |x| of the side parapets
        private const float BackFront = 14f;     // z of the parapet behind BallBot
        private const float NearFront = -15.4f;  // z of the parapet behind the player (3 m behind the stand marker)
        private const float RoofHeight = 8.6f;
        private const float SeatSpacing = 0.75f;
        private const float Outer = StandRows * RowDepth; // depth of a stand from parapet to back wall

        // Big screen on the back wall: above the top row's heads, below the end roof's beams.
        private static readonly Vector3 BigScreen = new(0f, 6.2f, BackFront + Outer);
        private static readonly Vector2 BigScreenSize = new(14f, 3.8f);

        private static readonly float[] SideAisles = { -9f, -3f, 3f, 9f };
        private static readonly float[] EndAisles = { -4.5f, 4.5f };

        private static Crowd BuildStadium()
        {
            Transform root = new GameObject("Stadium").transform;
            Transform structure = new GameObject("Structure").transform;
            structure.SetParent(root, false);
            var rng = new System.Random(42); // same crowd every build

            Material[] concrete = { Mat("Concrete", new Color(0.55f, 0.57f, 0.6f)), Mat("Concrete Dark", new Color(0.45f, 0.47f, 0.51f)) };
            Material stairs = Mat("Concrete Stairs", new Color(0.7f, 0.71f, 0.72f));
            Material seatMat = Mat("Seat", new Color(0.12f, 0.28f, 0.68f));
            Material housing = Mat("Board Housing", new Color(0.06f, 0.07f, 0.09f));
            Material metal = Mat("Rail", new Color(0.78f, 0.8f, 0.84f));
            Material wall = Mat("Wall", new Color(0.1f, 0.13f, 0.25f));
            Material roof = Mat("Roof", new Color(0.9f, 0.91f, 0.93f));
            Material beam = Mat("Roof Beam", new Color(0.32f, 0.34f, 0.38f));
            Material lamp = Mat("Floodlight", new Color(1f, 0.97f, 0.85f) * 3f, unlit: true); // HDR, so it blooms
            Material suite = Mat("Suite Glass", new Color(0.08f, 0.16f, 0.26f), emission: new Color(0.35f, 0.27f, 0.15f));
            Texture2D[] logos = SponsorArt.Bake();
            var sponsors = new Material[logos.Length];
            for (int i = 0; i < logos.Length; i++)
                sponsors[i] = Textured(Mat($"Sponsor {logos[i].name}", Color.white * 1.15f, unlit: true), logos[i], Vector2.one); // LED: a touch of glow
            int nextSponsor = 0;
            Material NextSponsor() => sponsors[nextSponsor++ % sponsors.Length];

            Transform people = new GameObject("Crowd").transform;
            people.SetParent(root, false);
            var spectators = new List<Transform>();
            var leftArms = new List<Transform>();
            var rightArms = new List<Transform>();
            Material[] shirts =
            {
                CrowdMat("Shirt Red", new Color(0.9f, 0.25f, 0.25f)), CrowdMat("Shirt Blue", new Color(0.25f, 0.45f, 0.95f)),
                CrowdMat("Shirt Yellow", new Color(1f, 0.82f, 0.25f)), CrowdMat("Shirt Green", new Color(0.3f, 0.8f, 0.4f)),
                CrowdMat("Shirt White", new Color(0.92f, 0.92f, 0.95f)), CrowdMat("Shirt Purple", new Color(0.6f, 0.35f, 0.9f)),
            };
            Material[] skins =
            {
                CrowdMat("Skin Light", new Color(0.96f, 0.8f, 0.68f)), CrowdMat("Skin Mid", new Color(0.8f, 0.6f, 0.44f)),
                CrowdMat("Skin Dark", new Color(0.45f, 0.32f, 0.24f)),
            };

            // One seat; most get a spectator, fewer towards the back rows (a full house would cost too many renderers).
            void Seat(Vector3 treadTop, Vector3 facing, int row)
            {
                Quaternion rotation = Quaternion.LookRotation(facing);
                Prim(PrimitiveType.Cube, "Seat", structure, treadTop + rotation * new Vector3(0f, 0.05f, 0f), new Vector3(0.44f, 0.1f, 0.4f), seatMat, rotation: rotation);
                Prim(PrimitiveType.Cube, "Seat Back", structure, treadTop + rotation * new Vector3(0f, 0.28f, -0.2f), new Vector3(0.44f, 0.46f, 0.06f), seatMat, rotation: rotation);
                double fill = 0.9 - 0.08 * row;
                if (rng.NextDouble() > fill) return;

                Transform p = new GameObject("Spectator").transform;
                p.SetParent(people, false);
                p.SetLocalPositionAndRotation(treadTop + Vector3.up * 0.06f, rotation);
                Material shirt = shirts[rng.Next(shirts.Length)];
                Prim(PrimitiveType.Capsule, "Body", p, new Vector3(0f, 0.42f, 0f), new Vector3(0.45f, 0.42f, 0.45f), shirt, castShadows: false);
                Prim(PrimitiveType.Sphere, "Head", p, new Vector3(0f, 0.98f, 0f), Vector3.one * 0.26f, skins[rng.Next(skins.Length)], castShadows: false);
                // Arms on shoulder pivots: Crowd raises and waves them when the crowd cheers.
                foreach (float s in new[] { -1f, 1f })
                {
                    Transform shoulder = new GameObject(s < 0 ? "Arm L" : "Arm R").transform;
                    shoulder.SetParent(p, false);
                    shoulder.localPosition = new Vector3(0.25f * s, 0.66f, 0f);
                    Prim(PrimitiveType.Capsule, "Arm", shoulder, new Vector3(0f, -0.2f, 0f), new Vector3(0.12f, 0.22f, 0.12f), shirt, castShadows: false);
                    (s < 0 ? leftArms : rightArms).Add(shoulder);
                }
                if (rng.NextDouble() < 0.3) // caps in team colours
                    Prim(PrimitiveType.Cylinder, "Cap", p, new Vector3(0f, 1.09f, 0f), new Vector3(0.25f, 0.03f, 0.25f), shirts[rng.Next(shirts.Length)], castShadows: false);
                spectators.Add(p);
            }

            static bool InAisle(float v, float[] aisles)
            {
                foreach (float a in aisles)
                    if (Mathf.Abs(v - a) < 0.6f) return true;
                return false;
            }

            // ---- seating bowl: every row wraps the court; side rows run between the end rows and meet them at the corners
            for (int r = 0; r < StandRows; r++)
            {
                float h = FirstRowHeight + r * RowRise;
                float inset = r * RowDepth + RowDepth / 2f;
                float sideX = SideFront + inset, backZ = BackFront + inset, nearZ = NearFront - inset;
                Material riser = concrete[r % 2];

                foreach (float side in new[] { -1f, 1f })
                {
                    Prim(PrimitiveType.Cube, "Riser", structure, new Vector3(side * sideX, h / 2f, (backZ + nearZ) / 2f),
                        new Vector3(RowDepth, h, backZ - nearZ + RowDepth), riser);
                    for (float z = nearZ + 0.7f; z <= backZ - 0.7f; z += SeatSpacing)
                        if (!InAisle(z, SideAisles)) Seat(new Vector3(side * sideX, h, z), new Vector3(-side, 0f, 0f), r);
                }
                foreach (float z in new[] { backZ, nearZ })
                {
                    Prim(PrimitiveType.Cube, "Riser", structure, new Vector3(0f, h / 2f, z), new Vector3(2f * sideX - RowDepth, h, RowDepth), riser);
                    var facing = new Vector3(0f, 0f, z > 0f ? -1f : 1f);
                    for (float x = -sideX + 0.7f; x <= sideX - 0.7f; x += SeatSpacing)
                        if (!InAisle(x, EndAisles)) Seat(new Vector3(x, h, z), facing, r);
                }

                // Aisle stairs: a half step in the back half of each row (except the top one).
                if (r == StandRows - 1) continue;
                float stepH = h + RowRise / 2f;
                foreach (float side in new[] { -1f, 1f })
                    foreach (float z in SideAisles)
                        Prim(PrimitiveType.Cube, "Step", structure, new Vector3(side * (sideX + RowDepth / 4f), stepH / 2f, z), new Vector3(RowDepth / 2f, stepH, 1.1f), stairs);
                foreach (float z in new[] { backZ, nearZ })
                    foreach (float x in EndAisles)
                        Prim(PrimitiveType.Cube, "Step", structure, new Vector3(x, stepH / 2f, z + Mathf.Sign(z) * RowDepth / 4f), new Vector3(1.1f, stepH, RowDepth / 2f), stairs);
            }

            // Handrails up the middle of every aisle.
            float topH = FirstRowHeight + (StandRows - 1) * RowRise + 0.9f;
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in SideAisles)
                    Rail(structure, new Vector3(side * SideFront, FirstRowHeight + 0.9f, z), new Vector3(side * (SideFront + Outer), topH, z), metal);
            foreach (float zFront in new[] { BackFront, NearFront })
                foreach (float x in EndAisles)
                    Rail(structure, new Vector3(x, FirstRowHeight + 0.9f, zFront), new Vector3(x, topH, zFront + Mathf.Sign(zFront) * Outer), metal);

            // ---- parapets: the LED sponsor boards that ring the court, like at a real tournament
            const float parapetH = 1.1f, boardH = 0.8f, boardW = 3.2f;
            float sideLength = BackFront - NearFront;
            foreach (float side in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Parapet", structure, new Vector3(side * (SideFront - 0.15f), parapetH / 2f, (BackFront + NearFront) / 2f),
                    new Vector3(0.3f, parapetH, sideLength), housing);
                for (float z = NearFront + 2f; z <= BackFront - 2f; z += boardW + 0.2f)
                    Prim(PrimitiveType.Quad, "LED Board", structure, new Vector3(side * (SideFront - 0.31f), parapetH / 2f, z), new Vector3(boardW, boardH, 1f),
                        NextSponsor(), castShadows: false, rotation: Quaternion.Euler(0f, 90f * side, 0f));
            }
            foreach (float zFront in new[] { BackFront, NearFront })
            {
                float s = Mathf.Sign(zFront);
                Prim(PrimitiveType.Cube, "Parapet", structure, new Vector3(0f, parapetH / 2f, zFront - s * 0.15f), new Vector3(2f * SideFront, parapetH, 0.3f), housing);
                for (float x = -SideFront + 2.1f; x <= SideFront - 2.1f; x += boardW + 0.2f)
                    Prim(PrimitiveType.Quad, "LED Board", structure, new Vector3(x, parapetH / 2f, zFront - s * 0.31f), new Vector3(boardW, boardH, 1f),
                        NextSponsor(), castShadows: false, rotation: Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f));
            }

            // ---- walls behind the top rows, with a strip of lit suites along the sides and the near end
            float wallX = SideFront + Outer + 0.3f, wallBack = BackFront + Outer + 0.3f, wallNear = NearFront - Outer - 0.3f;
            foreach (float side in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Wall", structure, new Vector3(side * wallX, RoofHeight / 2f, (wallBack + wallNear) / 2f), new Vector3(0.3f, RoofHeight, wallBack - wallNear), wall);
                Prim(PrimitiveType.Cube, "Suites", structure, new Vector3(side * (wallX - 0.17f), 4.9f, (BackFront + NearFront) / 2f), new Vector3(0.05f, 1.3f, sideLength), suite);
                for (float z = NearFront; z <= BackFront; z += 2.5f)
                    Prim(PrimitiveType.Cube, "Mullion", structure, new Vector3(side * (wallX - 0.2f), 4.9f, z), new Vector3(0.06f, 1.4f, 0.12f), beam);
            }
            Prim(PrimitiveType.Cube, "Wall", structure, new Vector3(0f, RoofHeight / 2f, wallBack), new Vector3(2f * wallX, RoofHeight, 0.3f), wall);
            Prim(PrimitiveType.Cube, "Wall", structure, new Vector3(0f, RoofHeight / 2f, wallNear), new Vector3(2f * wallX, RoofHeight, 0.3f), wall);
            Prim(PrimitiveType.Cube, "Suites", structure, new Vector3(0f, 4.9f, wallNear + 0.17f), new Vector3(2f * SideFront, 1.3f, 0.05f), suite);

            // Big screen over the stand behind BallBot: the Hud shows the title or the live score on it.
            Framed("Big Screen", structure, BigScreen, new Vector3(BigScreenSize.x, BigScreenSize.y, 0.2f), 0.4f,
                Mat("Title Board", new Color(0.05f, 0.07f, 0.16f)), Mat("Board Rim Gold", new Color(1f, 0.75f, 0.2f) * 1.4f, unlit: true), 0.12f);

            // ---- cantilever roofs over the stands: deck, beams and struts, a ribbon board and floodlights on the front edge
            const float roofDepth = Outer + 1.2f, fasciaH = 1.0f;
            float roofSpanZ = wallBack - wallNear, roofSpanX = 2f * wallX;
            foreach (float side in new[] { -1f, 1f })
            {
                float front = SideFront - 0.6f;
                Prim(PrimitiveType.Cube, "Roof", structure, new Vector3(side * (front + roofDepth / 2f), RoofHeight, (wallBack + wallNear) / 2f), new Vector3(roofDepth, 0.25f, roofSpanZ), roof);
                // Fascias form one ring: each side runs only between the end fascias, so the corners meet instead of crossing.
                Fascia(new Vector3(side * front, RoofHeight - fasciaH / 2f, (BackFront + NearFront) / 2f), new Vector3(0.3f, fasciaH, sideLength - 0.9f), Quaternion.Euler(0f, 90f * side, 0f));
                for (float z = wallNear + 2f; z <= wallBack - 2f; z += 5f)
                {
                    Prim(PrimitiveType.Cube, "Beam", structure, new Vector3(side * (front + roofDepth / 2f), RoofHeight - 0.25f, z), new Vector3(roofDepth, 0.3f, 0.2f), beam);
                    Rail(structure, new Vector3(side * wallX, 5.8f, z), new Vector3(side * (front + roofDepth * 0.45f), RoofHeight - 0.35f, z), beam, 0.14f);
                }
            }
            foreach (float zFront in new[] { BackFront, NearFront })
            {
                float s = Mathf.Sign(zFront), front = zFront - s * 0.6f;
                Prim(PrimitiveType.Cube, "Roof", structure, new Vector3(0f, RoofHeight + 0.02f, front + s * roofDepth / 2f), new Vector3(roofSpanX, 0.25f, roofDepth), roof);
                Fascia(new Vector3(0f, RoofHeight - fasciaH / 2f + 0.02f, front), new Vector3(2f * SideFront - 0.9f, fasciaH, 0.3f), Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f));
                for (float x = -wallX + 2f; x <= wallX - 2f; x += 5f)
                    Prim(PrimitiveType.Cube, "Beam", structure, new Vector3(x, RoofHeight - 0.23f, front + s * roofDepth / 2f), new Vector3(0.2f, 0.3f, roofDepth), beam);
            }

            // Fascia: a dark band with ribbon-board logos facing the court and a row of floodlights under it.
            void Fascia(Vector3 centre, Vector3 size, Quaternion facing)
            {
                Prim(PrimitiveType.Cube, "Fascia", structure, centre, size, housing);
                float length = Mathf.Max(size.x, size.z);
                Vector3 along = facing * Vector3.right, toCourt = facing * Vector3.back;
                // Centred row that stops short of both ends, so no board runs into the crossing fascia at a corner.
                int count = Mathf.FloorToInt((length - 1f) / 3.1f);
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = centre + along * ((i - (count - 1) / 2f) * 3.1f);
                    Prim(PrimitiveType.Quad, "Ribbon Board", structure, p + toCourt * 0.16f, new Vector3(2.8f, 0.7f, 1f), NextSponsor(), castShadows: false, rotation: facing);
                    Prim(PrimitiveType.Cube, "Floodlight", structure, p + toCourt * 0.1f + Vector3.down * 0.65f, new Vector3(0.9f, 0.18f, 0.35f), lamp,
                        castShadows: false, rotation: facing * Quaternion.Euler(-35f, 0f, 0f));
                }
            }

            BuildCourtFurniture(structure);
            CombineStatic(structure, "Stadium");

            var crowd = people.gameObject.AddComponent<Crowd>();
            Set(crowd, "spectators", spectators.ToArray());
            Set(crowd, "leftArms", leftArms.ToArray());
            Set(crowd, "rightArms", rightArms.ToArray());
            return crowd;
        }

        /// <summary>Umpire's chair beside the net post and the two players' benches across the court.</summary>
        private static void BuildCourtFurniture(Transform parent)
        {
            Material frame = Mat("Chair Frame", new Color(0.12f, 0.35f, 0.25f));
            Material wood = Mat("Bench Seat", new Color(0.92f, 0.92f, 0.94f));
            Material shade = Mat("Umbrella", new Color(0.12f, 0.35f, 0.25f));

            // Umpire chair: four legs, a platform with a seat and backrest, and a ladder.
            var chair = new Vector3(7.6f, 0f, -0.5f);
            foreach (float dx in new[] { -0.3f, 0.3f })
                foreach (float dz in new[] { -0.3f, 0.3f })
                    Prim(PrimitiveType.Cube, "Chair Leg", parent, chair + new Vector3(dx, 0.9f, dz), new Vector3(0.06f, 1.8f, 0.06f), frame);
            Prim(PrimitiveType.Cube, "Chair Platform", parent, chair + new Vector3(0f, 1.8f, 0f), new Vector3(0.75f, 0.08f, 0.75f), frame);
            Prim(PrimitiveType.Cube, "Chair Seat", parent, chair + new Vector3(0.05f, 2.15f, 0f), new Vector3(0.5f, 0.08f, 0.5f), wood);
            Prim(PrimitiveType.Cube, "Chair Back", parent, chair + new Vector3(0.3f, 2.45f, 0f), new Vector3(0.06f, 0.6f, 0.5f), wood);
            for (float y = 0.3f; y < 1.8f; y += 0.3f)
                Prim(PrimitiveType.Cube, "Ladder Rung", parent, chair + new Vector3(0.4f, y, 0f), new Vector3(0.04f, 0.04f, 0.5f), frame);

            // Benches with a sun umbrella, on the far side from the umpire.
            foreach (float z in new[] { -2.6f, 2.6f })
            {
                var bench = new Vector3(-7.6f, 0f, z);
                Prim(PrimitiveType.Cube, "Bench Seat", parent, bench + new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.08f, 1.6f), wood);
                Prim(PrimitiveType.Cube, "Bench Back", parent, bench + new Vector3(-0.22f, 0.75f, 0f), new Vector3(0.06f, 0.55f, 1.6f), wood);
                foreach (float dz in new[] { -0.7f, 0.7f })
                    Prim(PrimitiveType.Cube, "Bench Leg", parent, bench + new Vector3(0f, 0.22f, dz), new Vector3(0.45f, 0.44f, 0.06f), frame);
                Prim(PrimitiveType.Cylinder, "Umbrella Pole", parent, bench + new Vector3(0.1f, 1.1f, 0f), new Vector3(0.04f, 1.1f, 0.04f), frame);
                Prim(PrimitiveType.Cylinder, "Umbrella", parent, bench + new Vector3(0.1f, 2.2f, 0f), new Vector3(1.8f, 0.06f, 1.8f), shade);
            }
        }

        /// <summary>A round bar from <paramref name="a"/> to <paramref name="b"/> (handrails, roof struts).</summary>
        private static void Rail(Transform parent, Vector3 a, Vector3 b, Material mat, float thickness = 0.05f)
        {
            Vector3 d = b - a;
            Prim(PrimitiveType.Cylinder, "Rail", parent, (a + b) / 2f, new Vector3(thickness, d.magnitude / 2f, thickness), mat,
                rotation: Quaternion.FromToRotation(Vector3.up, d));
        }

        /// <summary>
        /// Merges every renderer under <paramref name="root"/> into one mesh per material and shadow mode, saved as
        /// assets. Thousands of seats, steps and boards become a few draw calls (VR budget).
        /// </summary>
        private static void CombineStatic(Transform root, string name)
        {
            var groups = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var key = (renderer.sharedMaterial, renderer.shadowCastingMode);
                if (!groups.TryGetValue(key, out List<CombineInstance> list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = filter.sharedMesh, transform = toRoot * renderer.transform.localToWorldMatrix });
            }
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);

            foreach (((Material material, ShadowCastingMode shadows), List<CombineInstance> list) in groups)
            {
                var mesh = new Mesh { name = $"{name} {material.name}{(shadows == ShadowCastingMode.Off ? " NoShadow" : "")}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = ArtFactory.SaveMesh(mesh);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
            }
        }
    }
}
