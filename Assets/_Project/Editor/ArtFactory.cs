using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TennisArcade.Editor
{
    /// <summary>
    /// Procedural meshes and textures for the scene builder: rounded panels and buttons, star badges, glow bands and
    /// a subtle surface noise. Saved as assets and updated in place, so GUIDs stay stable across rebuilds.
    /// </summary>
    internal static class ArtFactory
    {
        private const string MeshFolder = "Assets/_Project/Meshes";
        private const string TextureFolder = "Assets/_Project/Textures";

        /// <summary>
        /// Rounded slab that fills a unit cube, so a transform scale of (w, h, d) gives true circular corners of
        /// radius <paramref name="radius"/>. The front face looks toward -Z. Unit bounds, so the transform scale sets the size.
        /// </summary>
        public static Mesh RoundedSlab(float w, float h, float d, float radius, int segments = 6)
        {
            radius = Mathf.Min(radius, 0.5f * Mathf.Min(w, h));
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            Vector2[] centres =
            {
                new(w / 2f - radius, h / 2f - radius), new(-w / 2f + radius, h / 2f - radius),
                new(-w / 2f + radius, -h / 2f + radius), new(w / 2f - radius, -h / 2f + radius),
            };
            for (int c = 0; c < 4; c++)
                for (int s = 0; s <= segments; s++)
                {
                    float a = (c + s / (float)segments) * Mathf.PI / 2f; // counter-clockwise from +X
                    var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    outline.Add(centres[c] + n * radius);
                    normals.Add(n);
                }

            Mesh mesh = Extrude($"Slab {w:0.##}x{h:0.##}x{d:0.##} r{radius:0.##}", outline, normals, d);
            // Squash to a unit cube; normals scale by the size so they come back right after the transform scale.
            var size = new Vector3(w, h, d);
            Vector3[] v = mesh.vertices, nrm = mesh.normals;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = new Vector3(v[i].x / w, v[i].y / h, v[i].z / d);
                nrm[i] = Vector3.Scale(nrm[i], size).normalized;
            }
            mesh.vertices = v;
            mesh.normals = nrm;
            mesh.RecalculateBounds();
            return Save(mesh);
        }

        /// <summary>Five-point star, 1 m across, 0.2 m thick, facing -Z.</summary>
        public static Mesh Star()
        {
            var outline = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? 0.5f : 0.22f;
                outline.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return Save(Extrude("Star", outline, null, 0.2f));
        }

        /// <summary>Open cylinder band (radius 0.5, height 1), opaque at the bottom and fading out at the top.</summary>
        public static Mesh GlowBand(int segments = 48)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var p = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                verts.Add(p);
                verts.Add(p + Vector3.up);
                colors.Add(Color.white);
                colors.Add(new Color(1f, 1f, 1f, 0f));
                if (i == segments) break;
                int b = i * 2;
                tris.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 });
            }
            var mesh = new Mesh { name = "Glow Band" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return Save(mesh);
        }

        /// <summary>Tileable grayscale noise (values <paramref name="min"/>..1) to break up flat-coloured surfaces.</summary>
        public static Texture2D Noise(string name, int size, float scale, float min)
        {
            string path = $"{TextureFolder}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    // Two octaves on a torus so the texture tiles without seams.
                    float n = 0.65f * TileNoise(u, v, scale) + 0.35f * TileNoise(u, v, scale * 4f);
                    float g = Mathf.Lerp(min, 1f, n);
                    tex.SetPixel(x, y, new Color(g, g, g));
                }
            Directory.CreateDirectory(TextureFolder);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float TileNoise(float u, float v, float scale)
        {
            float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
            float r = scale / (Mathf.PI * 2f);
            // Sample 2D Perlin on two circles combined: periodic in u and v.
            return Mathf.Clamp01(0.5f * (Mathf.PerlinNoise(r * Mathf.Cos(a) + 100f, r * Mathf.Sin(a) + 100f) +
                                         Mathf.PerlinNoise(r * Mathf.Cos(b) + 37f, r * Mathf.Sin(b) + 59f)));
        }

        /// <summary>
        /// Extrudes a counter-clockwise outline along Z (front face at -depth/2). With <paramref name="smoothNormals"/>
        /// the sides use one normal per outline point (round edges); without, flat normals per edge (sharp edges).
        /// </summary>
        private static Mesh Extrude(string name, List<Vector2> outline, List<Vector2> smoothNormals, float depth)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float zf = -depth / 2f, zb = depth / 2f;
            int n = outline.Count;

            // Caps: fan from the centre (outlines here are star-shaped around it).
            foreach ((float z, Vector3 normal, bool front) in new[] { (zf, Vector3.back, true), (zb, Vector3.forward, false) })
            {
                int centre = verts.Count;
                verts.Add(new Vector3(0f, 0f, z));
                normals.Add(normal);
                foreach (Vector2 p in outline)
                {
                    verts.Add(new Vector3(p.x, p.y, z));
                    normals.Add(normal);
                }
                for (int i = 0; i < n; i++)
                {
                    int a = centre + 1 + i, b = centre + 1 + (i + 1) % n;
                    if (front) tris.AddRange(new[] { centre, b, a });
                    else tris.AddRange(new[] { centre, a, b });
                }
            }

            // Sides.
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 edge = outline[j] - outline[i];
                var flat = new Vector3(edge.y, -edge.x, 0f).normalized;
                Vector3 ni = smoothNormals != null ? (Vector3)smoothNormals[i] : flat;
                Vector3 nj = smoothNormals != null ? (Vector3)smoothNormals[j] : flat;
                int s = verts.Count;
                verts.Add(new Vector3(outline[i].x, outline[i].y, zf));
                verts.Add(new Vector3(outline[j].x, outline[j].y, zf));
                verts.Add(new Vector3(outline[i].x, outline[i].y, zb));
                verts.Add(new Vector3(outline[j].x, outline[j].y, zb));
                normals.AddRange(new[] { ni, nj, ni, nj });
                tris.AddRange(new[] { s, s + 1, s + 2, s + 1, s + 3, s + 2 });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------ flat 2D shapes (facing -Z, z = 0), not saved

        /// <summary>Ring segment between two radii; inner 0 gives a pie slice, 0..360 a full disc or ring.</summary>
        public static Mesh FlatArc(float inner, float outer, float fromDeg, float toDeg, int segments = 48)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(d * inner);
                verts.Add(d * outer);
                if (i == segments) break;
                int b = i * 2;
                tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            return Flat(verts, tris);
        }

        public static Mesh FlatDisc(float radius) => FlatArc(0f, radius, 0f, 360f);

        /// <summary>Convex polygon from counter-clockwise points.</summary>
        public static Mesh FlatPolygon(params Vector2[] points)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (Vector2 p in points) verts.Add(p);
            for (int i = 1; i < points.Length - 1; i++) tris.AddRange(new[] { 0, i + 1, i });
            return Flat(verts, tris);
        }

        public static Mesh FlatStar(int points, float outer, float inner)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            int n = points * 2;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / points;
                verts.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (i % 2 == 0 ? outer : inner));
                tris.AddRange(new[] { 0, 1 + (i + 1) % n, 1 + i });
            }
            return Flat(verts, tris);
        }

        public static Mesh FlatRoundedRect(float w, float h, float radius)
        {
            var outline = new List<Vector2>();
            radius = Mathf.Min(radius, 0.5f * Mathf.Min(w, h));
            Vector2[] centres =
            {
                new(w / 2f - radius, h / 2f - radius), new(-w / 2f + radius, h / 2f - radius),
                new(-w / 2f + radius, -h / 2f + radius), new(w / 2f - radius, -h / 2f + radius),
            };
            for (int c = 0; c < 4; c++)
                for (int s = 0; s <= 6; s++)
                {
                    float a = (c + s / 6f) * Mathf.PI / 2f;
                    outline.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            return FlatPolygon(outline.ToArray());
        }

        private static Mesh Flat(List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Saves a generated mesh (e.g. a combined stadium piece) as an asset named after the mesh.</summary>
        public static Mesh SaveMesh(Mesh mesh) => Save(mesh);

        /// <summary>Writes the mesh into an existing asset of the same name (keeps its GUID) or creates one.</summary>
        private static Mesh Save(Mesh mesh)
        {
            Directory.CreateDirectory(MeshFolder);
            string path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing); // all channels (UVs, colours, index format), same GUID
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
    }
}
