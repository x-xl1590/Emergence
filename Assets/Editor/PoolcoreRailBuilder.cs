using System;
using System.Collections.Generic;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.Editor
{
    // 编辑期生成参考图左下池沿的细管扶手；不增加碰撞或运行时逻辑。
    public static class PoolcoreRailBuilder
    {
        private const string ObjectName = "09 Pool Edge Rail - Decoration";
        private const string MeshPath = "Assets/Art/PoolcoreLevel01/PoolEdgeRail.asset";
        private static readonly List<Vector3> Vertices = new List<Vector3>();
        private static readonly List<Color> Colors = new List<Color>();
        private static readonly List<int> Triangles = new List<int>();
        private static readonly Vector2[] Path =
        {
            new Vector2(-10.25f, -5.83f), new Vector2(-7.65f, -5.83f),
            new Vector2(-7.65f, -6.75f), new Vector2(-7.05f, -6.75f),
            new Vector2(-7.05f, -7.55f), new Vector2(-6.25f, -7.55f),
            new Vector2(-6.25f, -9.25f), new Vector2(-4.40f, -9.25f),
            new Vector2(-4.40f, -9.75f)
        };

        [MenuItem("Perception/池核第一关/添加参考池沿栏杆")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请先退出 Play Mode。");
            var root = GameObject.Find("World/Room Grid/Poolcore Level 01");
            if (root == null) throw new InvalidOperationException("先拼装第一关池核瓦片。");
            var group = root.GetComponentInParent<WorldVisualGroup>();
            var existing = root.transform.Find(ObjectName);
            GameObject go;
            if (existing == null)
            {
                go = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
            }
            else go = existing.gameObject;
            // 网格自身带平移；扶手顶点采用世界坐标，避免跟随 Grid 二次偏移。
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Vertices.Clear(); Colors.Clear(); Triangles.Clear();
            Color shadow = new Color(0.08f, 0.16f, 0.16f, 0.22f);
            Color dark = new Color(0.055f, 0.085f, 0.080f, 1f);
            Color middle = new Color(0.12f, 0.16f, 0.145f, 1f);
            Color light = new Color(0.32f, 0.36f, 0.29f, 1f);
            var rounded = RoundPath();
            for (int i = 0; i < rounded.Count - 1; i++)
                Strip(rounded[i] + new Vector2(0.06f, -0.29f), rounded[i + 1] + new Vector2(0.06f, -0.29f), 0.08f, shadow);
            // 稀疏竖柱先画，再让顶管覆盖接点，保持栏杆通透。
            for (int i = 0; i < Path.Length - 1; i++)
            {
                float length = Vector2.Distance(Path[i], Path[i + 1]);
                int count = Mathf.Max(1, Mathf.CeilToInt(length / 0.56f));
                for (int j = 0; j < count; j++)
                {
                    Vector2 top = Vector2.Lerp(Path[i], Path[i + 1], j / (float)count);
                    Vector2 bottom = top + Vector2.down * 0.27f;
                    Strip(top, bottom, 0.052f, dark);
                    Strip(top + Vector2.left * 0.012f, bottom + Vector2.left * 0.012f, 0.014f, light);
                    Disc(bottom, 0.042f, middle);
                }
            }
            Strip(Path[Path.Length - 1], Path[Path.Length - 1] + Vector2.down * 0.27f, 0.052f, dark);
            for (int i = 0; i < rounded.Count - 1; i++)
            {
                Strip(rounded[i], rounded[i + 1], 0.078f, dark);
                Strip(rounded[i] + Vector2.up * 0.017f, rounded[i + 1] + Vector2.up * 0.017f, 0.027f, middle);
                Strip(rounded[i] + Vector2.up * 0.027f, rounded[i + 1] + Vector2.up * 0.027f, 0.009f, light);
            }
            foreach (Vector2 p in rounded) Disc(p, 0.039f, dark);
            // 接缝小圆点上补高光，圆弯不会出现方形豁口。
            foreach (Vector2 p in rounded) Disc(p + Vector2.up * 0.018f, 0.014f, middle);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null) { mesh = new Mesh { name = "Pool Edge Rail" }; AssetDatabase.CreateAsset(mesh, MeshPath); }
            mesh.Clear(); mesh.SetVertices(Vertices); mesh.SetColors(Colors); mesh.SetTriangles(Triangles, 0);
            mesh.SetUVs(0, Enumerable.Repeat(new Vector2(0.5f, 0.5f), Vertices.Count).ToList());
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = root.transform.Find("01 Ceramic Floor").GetComponent<Renderer>().sharedMaterial;
            renderer.sortingOrder = 4;
            var data = new SerializedObject(group);
            var list = data.FindProperty("_renderers");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++) found |= list.GetArrayElementAtIndex(i).objectReferenceValue == renderer;
            if (!found) { int i = list.arraySize; list.InsertArrayElementAtIndex(i); list.GetArrayElementAtIndex(i).objectReferenceValue = renderer; }
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("已按参考图补左下细管扶手：圆角、立柱和高光，仅第一关视觉装饰。");
        }

        private static List<Vector2> RoundPath()
        {
            var result = new List<Vector2> { Path[0] };
            for (int i = 1; i < Path.Length - 1; i++)
            {
                Vector2 p = Path[i], before = p + (Path[i - 1] - p).normalized * 0.10f;
                Vector2 after = p + (Path[i + 1] - p).normalized * 0.10f;
                result.Add(before);
                for (int k = 1; k <= 6; k++)
                {
                    float t = k / 6f;
                    result.Add((1f - t) * (1f - t) * before + 2f * (1f - t) * t * p + t * t * after);
                }
            }
            result.Add(Path[Path.Length - 1]);
            return result;
        }

        private static void Strip(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 n = new Vector2(-(b - a).y, (b - a).x).normalized * width * 0.5f;
            int start = Vertices.Count;
            Vertices.Add(a - n); Vertices.Add(a + n); Vertices.Add(b + n); Vertices.Add(b - n);
            for (int i = 0; i < 4; i++) Colors.Add(color);
            Triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        private static void Disc(Vector2 center, float radius, Color color)
        {
            int start = Vertices.Count; Vertices.Add(center); Colors.Add(color);
            for (int i = 0; i <= 12; i++)
            {
                float angle = i * Mathf.PI * 2f / 12f;
                Vertices.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius); Colors.Add(color);
                if (i > 0) Triangles.AddRange(new[] { start, start + i, start + i + 1 });
            }
        }
    }
}
