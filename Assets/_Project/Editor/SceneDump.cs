using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TennisArcade.Editor
{
    /// <summary>
    /// Writes every GameObject in the game scene with its world pose and every serialized component value to a
    /// sorted text file (TENNIS_DUMP), so two builds of the scene can be compared with a plain diff.
    /// </summary>
    public static class SceneDump
    {
        private static readonly HashSet<string> Skip = new()
        {
            "m_GameObject", "m_PrefabInstance", "m_CorrespondingSourceObject", "m_PrefabAsset", "m_ObjectHideFlags",
            "m_EditorHideFlags", "m_EditorClassIdentifier", "m_FileID", "m_PathID",
        };

        public static void Dump()
        {
            string outPath = Environment.GetEnvironmentVariable("TENNIS_DUMP");
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/TennisArcade.unity");
            var lines = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects()) Walk(root.transform, lines);
            lines.Sort(StringComparer.Ordinal);
            File.WriteAllLines(outPath, lines);
            Debug.Log($"[SceneDump] {lines.Count} lines to {outPath}");
        }

        private static void Walk(Transform t, List<string> lines)
        {
            string path = PathOf(t);
            GameObject go = t.gameObject;
            lines.Add($"{path} | active={go.activeSelf} layer={go.layer} pos={F(t.position)} rot={F(t.rotation.eulerAngles)} scale={F(t.lossyScale)}");
            foreach (Component c in go.GetComponents<Component>())
            {
                if (!c)
                {
                    lines.Add($"{path} | MISSING SCRIPT");
                    continue;
                }
                if (c is Transform) continue;
                string type = c.GetType().Name;
                var so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                var sb = new StringBuilder();
                bool enter = true;
                while (it.Next(enter))
                {
                    enter = true;
                    if (Skip.Contains(it.name))
                    {
                        enter = false;
                        continue;
                    }
                    string value = Value(it);
                    if (value != null) sb.Append(' ').Append(it.propertyPath).Append('=').Append(value);
                }
                lines.Add($"{path} | {type}{sb}");
            }
            foreach (Transform child in t) Walk(child, lines);
        }

        private static string Value(SerializedProperty p) => p.propertyType switch
        {
            SerializedPropertyType.Integer => p.longValue.ToString(CultureInfo.InvariantCulture),
            SerializedPropertyType.Boolean => p.boolValue ? "1" : "0",
            SerializedPropertyType.Float => p.floatValue.ToString("0.####", CultureInfo.InvariantCulture),
            SerializedPropertyType.String => p.stringValue.Replace("\n", "\\n"),
            SerializedPropertyType.Color => F(p.colorValue),
            SerializedPropertyType.Enum => p.enumValueIndex.ToString(CultureInfo.InvariantCulture),
            SerializedPropertyType.Vector2 => F(p.vector2Value),
            SerializedPropertyType.Vector3 => F(p.vector3Value),
            SerializedPropertyType.Vector4 => F(p.vector4Value),
            SerializedPropertyType.Quaternion => F(p.quaternionValue.eulerAngles),
            SerializedPropertyType.ObjectReference => Ref(p.objectReferenceValue),
            _ => null,
        };

        private static string Ref(UnityEngine.Object o)
        {
            if (!o) return "null";
            if (o is Component c) return $"{PathOf(c.transform)}:{c.GetType().Name}";
            if (o is GameObject g && g.scene.IsValid()) return PathOf(g.transform);
            return $"{AssetDatabase.GetAssetPath(o)}:{o.name}";
        }

        private static string PathOf(Transform t) => t.parent ? $"{PathOf(t.parent)}/{t.name}" : t.name;

        private static string F(Vector2 v) => $"({R(v.x)},{R(v.y)})";
        private static string F(Vector3 v) => $"({R(v.x)},{R(v.y)},{R(v.z)})";
        private static string F(Vector4 v) => $"({R(v.x)},{R(v.y)},{R(v.z)},{R(v.w)})";
        private static string F(Color c) => $"({R(c.r)},{R(c.g)},{R(c.b)},{R(c.a)})";
        private static string R(float f) => (Mathf.Abs(f) < 0.00005f ? 0f : f).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
