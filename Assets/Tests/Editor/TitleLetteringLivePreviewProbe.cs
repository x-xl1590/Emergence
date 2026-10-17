#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.EditorTools
{
    /// <summary>仅编辑器：处理一次带 ID 的只读预览请求，不选择窗口、不保存或改标题场景。</summary>
    [InitializeOnLoad]
    public static class TitleLetteringLivePreviewProbe
    {
        private const string Workspace = "C:/Users/hecai65647/Desktop/5人聚光灯/output/TitleLettering_20261017";
        private const string RequestPath = Workspace + "/live-preview.request.json";
        private const string SessionKey = "Perception.TitleLettering.LivePreview.LastCompletedRequestId";
        private const string TitleScenePath = "Assets/Scenes/Start Scene.unity";
        private const string ExpectedProject = "C:/Users/hecai65647/Documents/GitHub/Emergence";
        private static readonly string[] Names = { "StartButton", "ContinueButton", "SettingButton", "ExitButton" };
        private static readonly string[] ChildNames = { "Start Lettering", "Continue Lettering", "Settings Lettering", "Exit Lettering" };
        private static readonly string[] Labels = { "开始游戏", "继续游戏", "设置", "退出游戏" };
        private static readonly string[] Methods = { "NewGame", "ContinueGame", "OpenSettings", "QuitGame" };
        private static double _nextCheck;
        private static bool _running;
        private static string _lastUnreadableRequest;

        [Serializable] public sealed class Request
        {
            public string requestId;
            public bool autoPreview;
            public string outputDirectory = Workspace + "/LiveEditor";
        }
        [Serializable] public sealed class Report
        {
            public string requestId, status, error, projectPath, titleScenePath;
            public string activeSceneBefore, activeSceneAfter, titleHashBefore, titleHashAfter;
            public bool titleWasLoaded, titleWasDirty, titleOpenedByProbe, titleClosedByProbe;
            public bool titleLoadedDuringProbe, titleDirtyBeforeRender, titleDirtyAfterRender;
            public bool activeSceneRestored, loadedSceneDirtyStatesUnchanged, titleFileUnchanged;
            public int functionalCharacters;
            public List<Item> buttons = new List<Item>();
            public List<string> previews = new List<string>();
            public List<string> notes = new List<string>();
        }
        [Serializable] public sealed class Item
        {
            public string button, label, lettering, spritePath, spriteGuid, materialPath, shader;
            public Vector2 letteringSize;
            public bool buttonFound, imageFound, spriteValid, spriteGuidValid, materialValid, shaderSupported, shaderHasError, shaderMatchesLettering;
            public bool imageActive, imageDoesNotBlockRaycasts, tmpHidden, legacyTextHidden, spriteSwapPreserved, callbackValid;
            public int callbackCount;
            public List<string> callbacks = new List<string>();
        }

        static TitleLetteringLivePreviewProbe()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_running || EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + .8;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            // 隔离副本可以编译本工具，但不能消费正式编辑器的验收请求。
            if (!string.Equals(Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/'), ExpectedProject, StringComparison.OrdinalIgnoreCase))
                return;
            if (!File.Exists(RequestPath)) return;
            Request request;
            string contents = "";
            try
            {
                contents = File.ReadAllText(RequestPath, Encoding.UTF8);
                request = JsonUtility.FromJson<Request>(contents);
                if (request == null || !request.autoPreview || string.IsNullOrWhiteSpace(request.requestId)) return;
                if (SessionState.GetBool(SessionKey + "." + RequestHash(request.requestId), false)) return;
            }
            catch (Exception error)
            {
                // 写请求时的临时半截 JSON 留待下次更新；同一损坏内容只记录一次。
                if (_lastUnreadableRequest != contents)
                {
                    _lastUnreadableRequest = contents;
                    Debug.LogWarning("标题只读预览请求未能读取，等待完整请求：" + error.Message);
                }
                return;
            }
            _running = true;
            try { Run(request); }
            finally { _running = false; }
        }

        private static void Run(Request request)
        {
            var report = new Report {
                requestId = request.requestId, status = "running", titleScenePath = TitleScenePath,
                projectPath = Path.GetFullPath(".").Replace('\\', '/'), functionalCharacters = Labels.Sum(label => label.Length)
            };
            string output = Workspace + "/LiveEditor";
            Scene previous = SceneManager.GetActiveScene();
            int previousHandle = previous.handle;
            report.activeSceneBefore = previous.path;
            Dictionary<int, bool> dirtyBefore = Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt).Where(scene => scene.isLoaded).ToDictionary(scene => scene.handle, scene => scene.isDirty);
            Scene title = default;
            bool opened = false;
            try
            {
                if (!string.IsNullOrWhiteSpace(request.outputDirectory))
                {
                    string candidate = Path.GetFullPath(request.outputDirectory).Replace('\\', '/');
                    if (!candidate.StartsWith(Workspace + "/", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("只读预览输出目录须位于本次标题素材工作目录中。");
                    output = candidate;
                }
                Directory.CreateDirectory(output);
                report.titleHashBefore = Hash(TitleScenePath);
                title = SceneManager.GetSceneByPath(TitleScenePath);
                report.titleWasLoaded = title.IsValid() && title.isLoaded;
                report.titleWasDirty = report.titleWasLoaded && title.isDirty;
                if (!report.titleWasLoaded)
                {
                    title = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Additive);
                    opened = true; report.titleOpenedByProbe = true;
                }
                report.titleLoadedDuringProbe = title.IsValid() && title.isLoaded;
                report.titleDirtyBeforeRender = title.isDirty;
                Canvas canvas = title.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                    .Single(item => item.name == "UI");
                for (int index = 0; index < Names.Length; index++)
                    report.buttons.Add(Inspect(canvas, index));
                if (report.buttons.Any(item => !IsValid(item)))
                    throw new InvalidOperationException("标题字图、Shader、隐藏标签或原按钮接线未通过只读检查；详见 buttons。");

                MethodInfo render = typeof(TitleLetteringInstaller).GetMethod("Render", BindingFlags.Static | BindingFlags.NonPublic,
                    null, new[] { typeof(Canvas), typeof(string), typeof(int), typeof(int), typeof(bool) }, null);
                if (render == null) throw new MissingMethodException("缺少已验证的 TitleLetteringInstaller.Render 方法。");
                report.previews.Add((string)render.Invoke(null, new object[] { canvas, output, 1920, 1080, false }));
                report.previews.Add((string)render.Invoke(null, new object[] { canvas, output, 1280, 720, true }));
                report.titleDirtyAfterRender = title.isDirty;
                report.notes.Add("仅检查并渲染当前正式编辑器中的标题字图；未模拟点击，不声称新游戏、存档或发布构建已验证。");
                report.notes.Add("功能字符数仅计算四个主标题按钮，原 TMP/Legacy 标签已隐藏。");
                report.status = "passed";
            }
            catch (Exception error)
            {
                report.error = (error is TargetInvocationException && error.InnerException != null ? error.InnerException : error).ToString();
                report.status = "failed";
                Debug.LogWarning("TITLE_LETTERING_LIVE_PREVIEW_FAILED：" + report.error);
            }
            finally
            {
                // 不保存，也不关闭用户本来已打开的标题；其他场景不动。
                if (opened && title.IsValid() && title.isLoaded)
                {
                    report.titleClosedByProbe = EditorSceneManager.CloseScene(title, true);
                }
                if (previous.IsValid() && previous.isLoaded && SceneManager.GetActiveScene().handle != previousHandle)
                    SceneManager.SetActiveScene(previous);
                report.activeSceneAfter = SceneManager.GetActiveScene().path;
                report.activeSceneRestored = SceneManager.GetActiveScene().handle == previousHandle;
                report.loadedSceneDirtyStatesUnchanged = dirtyBefore.All(pair =>
                {
                    Scene scene = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                        .FirstOrDefault(candidate => candidate.handle == pair.Key);
                    return scene.IsValid() && scene.isLoaded && scene.isDirty == pair.Value;
                });
                report.titleHashAfter = Hash(TitleScenePath);
                report.titleFileUnchanged = report.titleHashBefore == report.titleHashAfter;
                if (!report.activeSceneRestored || !report.loadedSceneDirtyStatesUnchanged || !report.titleFileUnchanged ||
                    (opened && !report.titleClosedByProbe))
                {
                    report.status = "failed";
                    report.notes.Add("检测到 active/dirty/磁盘状态差异，未自动清除 Dirty 或覆盖文件，交由调用者核对。");
                }
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                SessionState.SetString(SessionKey, request.requestId);
                SessionState.SetBool(SessionKey + "." + RequestHash(request.requestId), true);
                Debug.Log("TITLE_LETTERING_LIVE_PREVIEW_" + report.status.ToUpperInvariant() + "：" + Path.Combine(output, "report.json"));
            }
        }

        private static Item Inspect(Canvas canvas, int index)
        {
            var item = new Item { button = Names[index], label = Labels[index], lettering = ChildNames[index] };
            Transform root = canvas.transform.Find("Panel/" + Names[index]);
            if (root == null) return item;
            Button button = root.GetComponent<Button>();
            item.buttonFound = button != null;
            Image image = root.Find(ChildNames[index])?.GetComponent<Image>();
            item.imageFound = image != null;
            item.tmpHidden = root.GetComponentsInChildren<TMP_Text>(true).All(text => !text.isActiveAndEnabled);
            item.legacyTextHidden = root.GetComponentsInChildren<Text>(true).All(text => !text.isActiveAndEnabled);
            if (button != null)
            {
                item.spriteSwapPreserved = button.transition == Selectable.Transition.SpriteSwap && button.targetGraphic == root.GetComponent<Image>();
                item.callbackCount = button.onClick.GetPersistentEventCount();
                for (int call = 0; call < item.callbackCount; call++)
                {
                    UnityEngine.Object target = button.onClick.GetPersistentTarget(call);
                    item.callbacks.Add((target != null ? target.GetType().FullName + "@" + target.name : "null") + "." + button.onClick.GetPersistentMethodName(call));
                }
                item.callbackValid = item.callbackCount == 1 && button.onClick.GetPersistentTarget(0) != null &&
                    button.onClick.GetPersistentMethodName(0) == Methods[index];
            }
            if (image == null) return item;
            item.imageActive = image.isActiveAndEnabled;
            item.imageDoesNotBlockRaycasts = !image.raycastTarget;
            item.letteringSize = image.rectTransform.sizeDelta;
            item.spriteValid = image.sprite != null;
            if (image.sprite != null)
            {
                item.spritePath = AssetDatabase.GetAssetPath(image.sprite);
                item.spriteGuid = AssetDatabase.AssetPathToGUID(item.spritePath);
                item.spriteGuidValid = !string.IsNullOrEmpty(item.spriteGuid) && File.Exists(item.spritePath + ".meta");
            }
            Material material = image.material;
            item.materialValid = material != null && material.shader != null;
            if (item.materialValid)
            {
                item.materialPath = AssetDatabase.GetAssetPath(material);
                item.shader = material.shader.name;
                item.shaderSupported = material.shader.isSupported;
                item.shaderHasError = ShaderUtil.ShaderHasError(material.shader);
                item.shaderMatchesLettering = item.shader == (index == 0 ? "UI/Default" : "Perception/UI/Title Lettering Ink");
            }
            return item;
        }

        private static bool IsValid(Item item) => item.buttonFound && item.imageFound && item.spriteValid && item.spriteGuidValid &&
            item.materialValid && item.shaderSupported && !item.shaderHasError && item.shaderMatchesLettering && item.imageActive && item.imageDoesNotBlockRaycasts &&
            item.tmpHidden && item.legacyTextHidden && item.spriteSwapPreserved && item.callbackValid;

        private static string Hash(string path)
        {
            if (!File.Exists(path)) return "missing";
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        private static string RequestHash(string requestId)
        {
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(requestId))).Replace("-", "");
        }
    }
}
#endif
