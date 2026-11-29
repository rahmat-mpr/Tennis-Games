using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TennisArcade.Editor
{
    /// <summary>
    /// Bakes the made-up sponsor logos to PNGs (Assets/_Project/Textures/Sponsors) with an off-screen camera: a flat
    /// icon plus the brand name on a brand colour. Fictional brands only, so there is no trademark or licence issue.
    /// Replace a PNG with real artwork any time; the boards just use whatever image is there after a rebuild.
    /// </summary>
    internal static class SponsorArt
    {
        private const string Folder = "Assets/_Project/Textures/Sponsors";
        private const int Width = 1024, Height = 256; // 4:1, the shape of an LED board panel

        private static readonly Color White = Color.white;
        private static readonly Color Navy = new(0.06f, 0.1f, 0.25f);

        private readonly struct Brand
        {
            public readonly string Name;
            public readonly Color Background, Text;
            public readonly bool Italic;
            public readonly Action<Painter> Icon;

            public Brand(string name, Color background, Color text, bool italic, Action<Painter> icon)
            {
                Name = name;
                Background = background;
                Text = text;
                Italic = italic;
                Icon = icon;
            }
        }

        private static readonly Brand[] Brands =
        {
            new("ACE COLA", new Color(0.85f, 0.1f, 0.15f), White, true, p =>
            {
                p.Shape(ArtFactory.FlatDisc(0.38f), White);
                p.Shape(ArtFactory.FlatDisc(0.3f), new Color(0.85f, 0.1f, 0.15f));
                p.Shape(ArtFactory.FlatStar(5, 0.21f, 0.09f), White);
            }),
            new("TOPSPIN TEA", new Color(0.05f, 0.5f, 0.3f), new Color(1f, 0.96f, 0.65f), false, p =>
            {
                p.Shape(ArtFactory.FlatDisc(0.38f), new Color(0.85f, 0.95f, 0.25f));
                p.Shape(ArtFactory.FlatArc(0.375f, 0.42f, -42f, 42f), White, new Vector2(-0.55f, 0f));
                p.Shape(ArtFactory.FlatArc(0.375f, 0.42f, 138f, 222f), White, new Vector2(0.55f, 0f));
            }),
            new("RALLY FM", new Color(0.42f, 0.15f, 0.72f), White, false, p =>
            {
                p.Shape(ArtFactory.FlatDisc(0.09f), White, new Vector2(-0.22f, 0f));
                for (int i = 0; i < 3; i++)
                    p.Shape(ArtFactory.FlatArc(0.17f + 0.13f * i, 0.22f + 0.13f * i, -50f, 50f), White, new Vector2(-0.22f, 0f));
            }),
            new("NET NINJA", new Color(0.06f, 0.07f, 0.1f), new Color(0.2f, 0.9f, 1f), true, p =>
            {
                p.Shape(ArtFactory.FlatStar(4, 0.4f, 0.12f), new Color(0.2f, 0.9f, 1f));
                p.Shape(ArtFactory.FlatDisc(0.06f), new Color(0.06f, 0.07f, 0.1f));
            }),
            new("SWEET SPOT", new Color(1f, 0.5f, 0.1f), White, false, p =>
            {
                p.Shape(ArtFactory.FlatDisc(0.38f), White);
                p.Shape(ArtFactory.FlatDisc(0.28f), new Color(1f, 0.5f, 0.1f));
                p.Shape(ArtFactory.FlatDisc(0.18f), White);
                p.Shape(ArtFactory.FlatDisc(0.08f), new Color(1f, 0.5f, 0.1f));
            }),
            new("BALLBOT INC", Navy, White, false, p =>
            {
                p.Shape(ArtFactory.FlatRoundedRect(0.08f, 0.2f, 0.03f), new Color(1f, 0.55f, 0.15f), new Vector2(0f, 0.36f));
                p.Shape(ArtFactory.FlatRoundedRect(0.7f, 0.56f, 0.16f), new Color(1f, 0.55f, 0.15f), new Vector2(0f, -0.05f));
                p.Shape(ArtFactory.FlatDisc(0.08f), new Color(0.2f, 0.9f, 1f), new Vector2(-0.15f, -0.02f));
                p.Shape(ArtFactory.FlatDisc(0.08f), new Color(0.2f, 0.9f, 1f), new Vector2(0.15f, -0.02f));
            }),
            new("GAME SET", new Color(0.96f, 0.96f, 0.97f), Navy, false, p =>
            {
                p.Shape(ArtFactory.FlatArc(0.2f, 0.26f, 0f, 360f), Navy, new Vector2(0f, 0.1f), new Vector2(1f, 1.3f));
                p.Shape(ArtFactory.FlatRoundedRect(0.08f, 0.3f, 0.04f), Navy, new Vector2(0f, -0.32f));
                p.Shape(ArtFactory.FlatDisc(0.08f), new Color(0.85f, 0.95f, 0.25f), new Vector2(0.27f, -0.27f));
            }),
            new("SMASH!", new Color(1f, 0.85f, 0.1f), new Color(0.05f, 0.05f, 0.08f), true, p =>
            {
                var bolt = new Color(0.9f, 0.2f, 0.1f);
                p.Shape(ArtFactory.FlatPolygon(new(-0.3f, 0f), new(0.05f, 0f), new(0.2f, 0.45f), new(-0.15f, 0.45f)), bolt);
                p.Shape(ArtFactory.FlatPolygon(new(-0.15f, -0.48f), new(0.3f, 0.05f), new(-0.05f, 0.05f)), bolt);
            }),
        };

        /// <summary>Places shapes for one logo's icon, each new shape drawn in front of the previous one.</summary>
        private sealed class Painter
        {
            private readonly Transform _parent;
            private readonly List<Object> _garbage;
            private int _order;

            public Painter(Transform parent, List<Object> garbage)
            {
                _parent = parent;
                _garbage = garbage;
            }

            public void Shape(Mesh mesh, Color color, Vector2 offset = default, Vector2? scale = null)
            {
                var go = new GameObject("Shape");
                go.transform.SetParent(_parent, false);
                go.transform.localPosition = new Vector3(offset.x, offset.y, -0.01f * ++_order);
                Vector2 s = scale ?? Vector2.one;
                go.transform.localScale = new Vector3(s.x, s.y, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                material.SetColor("_BaseColor", color);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                _garbage.Add(mesh);
                _garbage.Add(material);
            }
        }

        private static string PathOf(Brand brand) => $"{Folder}/{brand.Name.Replace("!", "").Replace(' ', '_')}.png";

        /// <summary>Renders every brand to a PNG and returns the imported textures, in brand order.</summary>
        public static Texture2D[] Bake()
        {
            // Batch mode with -nographics has no GPU: the camera would render blank grey PNGs over the logos.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[TennisArcade] No graphics device: sponsor logos not re-baked, reusing the PNGs on disk.");
                return Array.ConvertAll(Brands, b => AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(b)));
            }
            Directory.CreateDirectory(Folder);
            var garbage = new List<Object>();
            var root = new GameObject("Sponsor Art (temporary)");
            root.transform.position = new Vector3(0f, -500f, 0f); // far below the stadium, out of everything else's way

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -5f);
            cam.orthographic = true;
            cam.orthographicSize = 0.5f; // 1 unit tall, 4 units wide at 4:1
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.enabled = false;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            var paths = new string[Brands.Length];
            for (int i = 0; i < Brands.Length; i++)
            {
                Brand brand = Brands[i];
                Transform art = new GameObject(brand.Name).transform;
                art.SetParent(root.transform, false);

                Transform icon = new GameObject("Icon").transform;
                icon.SetParent(art, false);
                icon.localPosition = new Vector3(-1.45f, 0f, 0f);
                brand.Icon(new Painter(icon, garbage));

                var text = new GameObject("Name").AddComponent<TextMeshPro>();
                text.transform.SetParent(art, false);
                text.transform.localPosition = new Vector3(0.45f, 0f, -0.1f);
                text.rectTransform.sizeDelta = new Vector2(2.8f, 0.72f);
                text.text = brand.Name;
                text.color = brand.Text;
                text.fontStyle = brand.Italic ? FontStyles.Bold | FontStyles.Italic : FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.enableAutoSizing = true;
                text.fontSizeMin = 1f;
                text.fontSizeMax = 7f;
                text.ForceMeshUpdate();

                cam.backgroundColor = brand.Background;
                cam.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                pixels.Apply();
                RenderTexture.active = null;

                paths[i] = PathOf(brand);
                File.WriteAllBytes(paths[i], pixels.EncodeToPNG());
                Object.DestroyImmediate(art.gameObject);
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(pixels);
            foreach (Object o in garbage) Object.DestroyImmediate(o);

            var textures = new Texture2D[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                AssetDatabase.ImportAsset(paths[i]);
                var importer = (TextureImporter)AssetImporter.GetAtPath(paths[i]);
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4; // boards are seen at a grazing angle
                importer.SaveAndReimport();
                textures[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(paths[i]);
            }
            return textures;
        }
    }
}
