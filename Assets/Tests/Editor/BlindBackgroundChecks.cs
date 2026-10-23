using System;
using System.IO;
using System.Reflection;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在隔离工程真实渲染，复现背景先更新、镜头后移动造成的漏边。</summary>
    public static class BlindBackgroundChecks
    {
        private const string Output = "Logs/BlindBackground";

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("只允许在隔离工程执行，不切换用户场景。");
            Directory.CreateDirectory(Output);
            int exit = 0;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                OpeningFramingChecks.Run();
                CheckRendering();
                File.WriteAllText(Output + "/result.txt", "BLIND_BACKGROUND_PASS：复现旧顺序蓝边；修复后上下左右/对角镜头移动、变焦、横竖比例、镜头旋转、宿主缩放旋转、重复启停，真实 URP 渲染均无蓝色边缘；开场世界构图回归通过。");
            }
            catch (Exception error)
            {
                exit = 1;
                File.WriteAllText(Output + "/result.txt", error.ToString());
                Debug.LogException(error);
            }
            EditorApplication.Exit(exit);
        }

        private static void CheckRendering()
        {
            var cameraRoot = new GameObject("背景回归镜头");
            var root = new GameObject("背景回归对象");
            root.SetActive(false);
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2f;
            camera.aspect = 1.6f;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.blue;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            cameraRoot.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var visual = root.AddComponent<OpeningSuspendedDiamond>();
            var data = new SerializedObject(visual);
            data.FindProperty("_viewCamera").objectReferenceValue = camera;
            data.FindProperty("_lineMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            data.FindProperty("_backgroundMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningBackground.mat");
            data.FindProperty("_fillDiamondBackground").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            var target = new RenderTexture(640, 400, 24);
            target.Create();
            var method = typeof(OpeningSuspendedDiamond).GetMethod("OnBeginCameraRendering", BindingFlags.NonPublic | BindingFlags.Instance);
            var sync = (Action<ScriptableRenderContext, Camera>)Delegate.CreateDelegate(typeof(Action<ScriptableRenderContext, Camera>), visual, method);
            try
            {
                root.SetActive(true);
                // 暂时移除渲染前同步，精确模拟修复前同一帧的先后顺序。
                RenderPipelineManager.beginCameraRendering -= sync;
                camera.transform.position += Vector3.right * .12f;
                if (Capture(camera, target, "before") == 0) throw new Exception("未复现旧代码蓝边，回归条件无效。");
                RenderPipelineManager.beginCameraRendering += sync;
                if (Capture(camera, target, "after") != 0) throw new Exception("修复后仍出现蓝色像素。");
                Vector3[] steps = { Vector3.left, Vector3.right, Vector3.up, Vector3.down, new Vector3(15, -20, 0) };
                for (int i = 0; i < steps.Length; i++)
                {
                    // 不调用视觉 LateUpdate：验证最终镜头变化仍能在实际绘制前被捕获。
                    camera.transform.position += steps[i];
                    camera.orthographicSize = i % 2 == 0 ? 2f : 35f;
                    camera.aspect = i % 2 == 0 ? .6f : 2.4f;
                    camera.transform.rotation = Quaternion.Euler(0, 0, i * 7f);
                    root.transform.localScale = new Vector3(1.4f, .8f, 1);
                    root.transform.rotation = Quaternion.Euler(0, 0, 13f);
                    if (Capture(camera, target, null) != 0) throw new Exception("镜头变化时漏底：" + i);
                }
                for (int i = 0; i < 3; i++)
                {
                    root.SetActive(false);
                    root.SetActive(true);
                    camera.transform.position += Vector3.up * 2f;
                    if (Capture(camera, target, null) != 0) throw new Exception("重复启停后漏底。");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(cameraRoot);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static int Capture(Camera camera, RenderTexture target, string name)
        {
            var previous = RenderTexture.active;
            bool async = ShaderUtil.allowAsyncCompilation;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                if (name != null) File.WriteAllBytes(Output + "/" + name + ".png", image.EncodeToPNG());
                int blue = 0;
                foreach (var pixel in image.GetPixels32())
                    if (pixel.b > 200 && pixel.r < 30 && pixel.g < 30) blue++;
                return blue;
            }
            finally
            {
                RenderTexture.active = previous;
                ShaderUtil.allowAsyncCompilation = async;
                Object.DestroyImmediate(image);
            }
        }
    }
}
