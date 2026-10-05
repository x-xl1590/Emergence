using System;
using System.Collections.Generic;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class OpeningFramingChecks
    {
        [MenuItem("Perception/验证开场视野独立性")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请退出播放模式后验证。");
            var cameraObject = new GameObject("构图检查镜头");
            var root = new GameObject("构图检查对象");
            root.SetActive(false);
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.aspect = 16f / 9f;
                camera.transform.position = new Vector3(0, 0, -10);
                var visual = root.AddComponent<OpeningSuspendedDiamond>();
                var data = new SerializedObject(visual);
                data.FindProperty("_viewCamera").objectReferenceValue = camera;
                data.FindProperty("_lineMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
                data.FindProperty("_backgroundMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningBackground.mat");
                data.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(true);
                Dictionary<string, Vector3[]> baseline = Capture(root);
                var widths = new Dictionary<string, float>();
                foreach (LineRenderer line in root.GetComponentsInChildren<LineRenderer>()) widths[line.name] = line.widthMultiplier;
                foreach (float size in new[] { 2f, 10f, 95f })
                {
                    root.SetActive(false);
                    camera.orthographicSize = size;
                    camera.aspect = 4f / 3f;
                    camera.transform.position = new Vector3(4, 6, -25);
                    root.SetActive(true);
                    var current = Capture(root);
                    foreach (var entry in baseline)
                    {
                        if (!current.TryGetValue(entry.Key, out Vector3[] points) || points.Length != entry.Value.Length)
                            throw new InvalidOperationException("图形数量随摄像机设置变化。");
                        for (int i = 0; i < points.Length; i++)
                            if (Vector3.Distance(points[i], entry.Value[i]) > 0.0001f)
                                throw new InvalidOperationException("世界顶点随摄像机设置变化：" + entry.Key);
                    }
                    foreach (LineRenderer line in root.GetComponentsInChildren<LineRenderer>())
                        if (Mathf.Abs(line.widthMultiplier - widths[line.name]) > 0.0001f)
                            throw new InvalidOperationException("线宽随摄像机设置变化：" + line.name);
                }
                Debug.Log("OPENING_FRAMING_PASS：Size 2/5/10/95、镜头位移与宽高比变化均不改变开场线条世界顶点和线宽。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static Dictionary<string, Vector3[]> Capture(GameObject root)
        {
            var result = new Dictionary<string, Vector3[]>();
            foreach (LineRenderer line in root.GetComponentsInChildren<LineRenderer>())
            {
                var points = new Vector3[line.positionCount];
                line.GetPositions(points);
                for (int i = 0; i < points.Length; i++) points[i] = line.transform.TransformPoint(points[i]);
                result.Add(line.name, points);
            }
            if (result.Count == 0) throw new InvalidOperationException("没有生成开场图形，无法验证。");
            return result;
        }
    }
}
