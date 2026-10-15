using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>已接线主场景的隔离 Play Mode 回归；存档与截图只写入验证工程 Logs。</summary>
    public static class DialogueUpgradeChecks
    {
        private const string ScenePath = "Assets/Scenes/GameScenes.unity";
        private const string ReportDirectory = "Logs/DialogueChecks";
        private static readonly List<string> Errors = new List<string>();
        private static double _started;
        private static bool _running, _finished;
        private static LevelFlow _level;
        private static DialogueFlow _flow;
        private static SingingNpc _editedNpc;
        private static DialogueLine[] _originalNpcLines;

        public static void InstallAndRunBatch()
        {
            if (!Application.isBatchMode || Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/').Equals("D:/GAMES/Emergence/Assets", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("仅允许隔离工程接线并运行检查。");
            DialogueUpgradeSetup.BatchInstall();
            RunBatch();
        }

        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅允许隔离工程批处理运行。");
            string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
            if (string.Equals(assets, "D:/GAMES/Emergence/Assets", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("请在隔离工程中运行，不能在玩家正式工程执行此回归。");

            Directory.CreateDirectory(ReportDirectory);
            SaveRepository.EditorTestDirectory = Path.GetFullPath(Path.Combine(ReportDirectory, "Saves"));
            SaveSession.SelectSlot(0);
            SaveSession.FinishLaunch();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Errors.Clear();
            Application.logMessageReceived += OnLog;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _level = Object.FindObjectOfType<LevelFlow>(true);
            Check(_level != null, "正式场景没有 LevelFlow");
            Set(_level, "_skipOpening", true);
            _started = EditorApplication.timeSinceStartup;
            _running = _finished = false;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (_finished) return;
            if (EditorApplication.timeSinceStartup - _started > 120d)
            {
                Finish(new TimeoutException("对话升级回归超过 120 秒。"));
                return;
            }
            if (!EditorApplication.isPlaying || _running) return;
            _level = Object.FindObjectOfType<LevelFlow>();
            if (_level == null || _level.CurrentPhase != LevelFlow.Phase.Playing) return;
            _running = true;
            SaveSession.SelectSlot(0);
            _level.StartCoroutine(Guard(Checks()));
        }

        private static IEnumerator Guard(IEnumerator steps)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(steps);
            while (stack.Count > 0 && !_finished)
            {
                IEnumerator current = stack.Peek();
                bool next;
                try { next = current.MoveNext(); }
                catch (Exception error) { Finish(error); yield break; }
                if (!next) { stack.Pop(); continue; }
                if (current.Current is IEnumerator nested && !(nested is CustomYieldInstruction)) stack.Push(nested);
                else yield return current.Current;
            }
            if (!_finished) Finish(null);
        }

        private static IEnumerator Checks()
        {
            yield return null;
            _flow = Object.FindObjectOfType<DialogueFlow>();
            var view = Object.FindObjectOfType<NpcDialogueView>();
            var player = Object.FindObjectOfType<PlayerController>();
            var pause = Object.FindObjectOfType<PauseMenuController>();
            var save = Object.FindObjectOfType<GameSaveController>();
            var region = Object.FindObjectsOfType<DialogueTrigger>()
                .FirstOrDefault(item => Get<DialogueCameraSequence>(item, "_camera") != null);
            Check(_flow != null && view != null && player != null && pause != null && save != null && region != null,
                "主场景对话、UI、玩家、存档或第一关镜头区域接线缺失");
            var senses = player.GetComponent<SenseController>();
            var health = player.GetComponent<Health>();
            var body = player.GetComponent<Rigidbody2D>();
            var playerCollider = player.GetComponents<Collider2D>().First(c => !c.isTrigger);
            health.Revive(999f);
            var sequence = Get<DialogueCameraSequence>(region, "_camera");
            var camera = Get<Camera>(sequence, "_viewCamera");
            var follow = Get<PlayerCameraFollow>(sequence, "_cameraFollow");
            var focus = Get<Transform>(sequence, "_focus");
            var trigger = region.GetComponent<BoxCollider2D>();
            var dialogueRoot = Get<GameObject>(view, "_dialogueRoot");
            var playerImage = Get<Image>(view, "_playerPortrait");
            var npcImage = Get<Image>(view, "_npcPortrait");
            var label = Get<TMP_Text>(view, "_line");
            var nameLabel = Get<TMP_Text>(view, "_speakerName");
            var canvases = Get<Canvas[]>(_flow, "_hideDuringDialogue");
            bool[] canvasStates = canvases.Select(c => c != null && c.enabled).ToArray();
            Check(camera != null && follow != null && focus != null && trigger.isTrigger &&
                dialogueRoot != null && playerImage != null && npcImage != null && label != null && nameLabel != null,
                "镜头、立绘或文本引用缺失");
            Check(SaveSession.Slot == 0 && !region.IsCompleted, "新游戏带有已完成区域或绑定旧存档槽");
            senses.TrySetEnabled(SenseKind.Vision, false);
            Vector2 regionPosition = trigger.bounds.center;
            Move(body, regionPosition);
            follow.SnapToTarget();
            yield return new WaitForSecondsRealtime(.2f);
            Check(playerCollider.Distance(trigger).isOverlapped && !_flow.IsPlaying && !region.IsCompleted,
                "闭眼进入真实触发器时播放了剧情或消耗首次状态");

            Time.timeScale = .75f;
            AudioListener.pause = false;
            Vector3 initialCamera = camera.transform.position;
            float initialSize = camera.orthographicSize;
            bool initialFollow = follow.enabled;
            senses.Unlock(SenseKind.Vision);
            Check(senses.TrySetEnabled(SenseKind.Vision, true), "无法开启视觉");
            yield return WaitFor(() => _flow.IsPlaying, "留在区域内开启视觉没有自动播放");
            Check(Time.timeScale == 0f && AudioListener.pause && !region.IsCompleted, "演出未持有暂停或过早完成区域");
            Check(!follow.enabled, "Timeline 演出没有交出常规相机跟随");
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvasStates[i]) Check(!canvases[i].enabled, "演出未隐藏指定 HUD Canvas");
            Check(!_flow.TryBeginRegion(region, new[] { new DialogueLine(DialogueSpeaker.Player, "重复") }, null, true),
                "忙碌时接受第二次对话");
            float pausedWorldTime = Time.time;
            Set(view, "_charactersPerSecond", 8f);
            yield return WaitFor(() => _flow.IsReading, "Timeline 到达目标后没有开始独白", 6f);
            Check(sequence.IsHolding && !region.IsCompleted, "镜头未等待玩家阅读");
            Vector3 target = focus.position + (Vector3)Get<Vector2>(sequence, "_focusOffset");
            target.z = initialCamera.z;
            Check(Vector3.Distance(camera.transform.position, target) < .025f &&
                Mathf.Abs(camera.orthographicSize - Get<float>(sequence, "_focusSize")) < .025f &&
                Vector3.Distance(camera.transform.position, initialCamera) > .1f, "Timeline 没有实际移动至六怪物构图");
            Check(playerImage.gameObject.activeSelf && playerImage.preserveAspect && !npcImage.gameObject.activeSelf,
                "主角独白未显示完整左侧立绘或错误显示 NPC");
            int beforeLetters = label.maxVisibleCharacters;
            Vector3 heldCamera = camera.transform.position;
            yield return new WaitForSecondsRealtime(1f);
            Check(Mathf.Approximately(Time.time, pausedWorldTime) && camera.transform.position == heldCamera && sequence.IsHolding,
                "阅读期间世界时间或镜头继续推进");
            Check(label.maxVisibleCharacters > beforeLetters, "世界暂停时打字机未继续");
            pause.HandleEscape();
            view.Close();
            Check(_flow.IsReading && !pause.IsOpen && !region.IsCompleted, "Esc 或关闭按钮跳过了区域对话");
            senses.Unlock(SenseKind.Hearing);
            senses.TrySetEnabled(SenseKind.Hearing, true);
            senses.TrySetEnabled(SenseKind.Hearing, false);
            Check(_flow.IsReading, "关闭听觉错误取消了只要求视觉的独白");
            yield return Capture("region.png");
            yield return FinishLines(_flow, view);
            yield return WaitFor(() => !_flow.IsPlaying, "区域独白后镜头没有正常返回", 6f);
            Check(region.IsCompleted && Mathf.Approximately(Time.timeScale, .75f) && !AudioListener.pause,
                "区域结束没有标记完成或没有恢复原暂停状态");
            Check(Vector3.Distance(camera.transform.position, initialCamera) < .035f &&
                Mathf.Abs(camera.orthographicSize - initialSize) < .001f && follow.enabled == initialFollow,
                "返回后相机位置、缩放或跟随没有恢复");
            Check(!view.IsVisible, "对话结束后 UI 仍显示");
            CheckCanvasStates(canvases, canvasStates);
            Debug.Log("DIALOGUE_REGION_PASS：闭眼留区开眼、暂停、Timeline 等待/返回、无 Esc 跳过、听觉独立与 HUD 恢复。");

            Check(save.SaveToSlot(1), "完成区域无法保存至隔离槽一：" + save.LastMessage);
            Check(SaveRepository.Local.TryRead(1, out SaveData saved, out string readError), "读取隔离存档失败：" + readError);
            var identity = region.GetComponent<SaveIdentity>();
            Check(identity != null && saved.Objects.Any(item => item.Id == identity.Id && item.DialogueCompleted),
                "区域完成结果未写入稳定 SaveIdentity");
            Check(!JsonUtility.FromJson<SavedWorldObject>("{\"Id\":\"legacy\",\"DoorUnlocked\":true}").DialogueCompleted,
                "旧存档无 DialogueCompleted 字段时未默认为未完成");
            Move(body, regionPosition + Vector2.right * (trigger.bounds.extents.x + 2f));
            yield return new WaitForSecondsRealtime(.12f);
            Move(body, regionPosition);
            yield return new WaitForSecondsRealtime(.2f);
            Check(!_flow.IsPlaying && region.IsCompleted, "完成后再次进入重复播放");
            // 重新走存档控制器的载入路径，而非只验证 JSON 有字段。
            SaveSession.SelectSlot(0);
            Set(region, "<IsCompleted>k__BackingField", false);
            object[] restoreArguments = { saved, null };
            var restore = typeof(GameSaveController).GetMethod("Restore", BindingFlags.Instance | BindingFlags.NonPublic);
            Check((bool)restore.Invoke(save, restoreArguments) && region.IsCompleted,
                "继续游戏没有还原区域完成结果：" + restoreArguments[1]);
            senses.TrySetEnabled(SenseKind.Vision, true);
            health.Revive(999f);
            Debug.Log("DIALOGUE_SAVE_PASS：完成状态写入并通过实际载入路径还原、旧字段兼容、重复进入不播放。");

            // 用临时区域复查取消与组件禁用；不复用已消耗的正式区域，也不写入正式场景。
            var temporaryObject = new GameObject("Dialogue checks temporary region");
            temporaryObject.SetActive(false);
            temporaryObject.transform.position = new Vector3(10000f, 10000f);
            temporaryObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var temporary = temporaryObject.AddComponent<DialogueTrigger>();
            Set(temporary, "_flow", _flow);
            temporaryObject.SetActive(true);
            Check(!temporary.IsCompleted, "新区域错误继承了已完成状态");
            var sample = new[] { new DialogueLine(DialogueSpeaker.Player, "取消验证") };
            Time.timeScale = .6f;
            AudioListener.pause = true;
            Vector3 cancelCamera = camera.transform.position;
            float cancelSize = camera.orthographicSize;
            Check(_flow.TryBeginRegion(temporary, sample, sequence, true), "取消测试无法发起");
            yield return new WaitForSecondsRealtime(.3f);
            _flow.Cancel();
            Check(!temporary.IsCompleted && !_flow.IsPlaying && Mathf.Approximately(Time.timeScale, .6f) && AudioListener.pause,
                "取消消耗区域或未恢复原 true 音频暂停");
            Check(Vector3.Distance(camera.transform.position, cancelCamera) < .001f &&
                Mathf.Abs(camera.orthographicSize - cancelSize) < .001f && follow.enabled == initialFollow,
                "取消后相机未恢复");
            CheckCanvasStates(canvases, canvasStates);
            Check(_flow.TryBeginRegion(temporary, sample, null, false), "禁用测试无法发起");
            _flow.enabled = false;
            Check(!_flow.IsPlaying && !temporary.IsCompleted && Mathf.Approximately(Time.timeScale, .6f) &&
                AudioListener.pause && !view.IsVisible, "禁用流程遗留暂停、UI 或完成标记");
            _flow.enabled = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Object.Destroy(temporaryObject);
            yield return null;
            Debug.Log("DIALOGUE_CANCEL_PASS：中途取消、组件禁用、相机和既有音频暂停恢复。");

            _editedNpc = Object.FindObjectsOfType<SingingNpc>().FirstOrDefault(n => n.Portrait != null);
            Check(_editedNpc != null, "正式 NPC 未配置右侧立绘");
            _originalNpcLines = Get<DialogueLine[]>(_editedNpc, "_lines");
            Set(_editedNpc, "_lines", new[]
            {
                new DialogueLine(DialogueSpeaker.Player, "主角回应"),
                new DialogueLine(DialogueSpeaker.Npc, "NPC回答")
            });
            senses.TrySetEnabled(SenseKind.Hearing, true);
            var song = _editedNpc.GetComponent<SoundEmitter>();
            Check(song.IsLooping, "NPC 交谈前歌声未循环");
            Check(_flow.TryBeginNpc(_editedNpc), "无法开始 NPC 对话");
            Check(_editedNpc.IsTalking && !song.IsLooping && _flow.CurrentSpeakerIsPlayer &&
                playerImage.gameObject.activeSelf && npcImage.gameObject.activeSelf && playerImage.preserveAspect &&
                playerImage.color.r > npcImage.color.r && nameLabel.text == Get<string>(_flow, "_playerName"),
                "主角回应时双立绘、高亮、名字或 NPC 停歌不正确");
            Check(!_flow.TryBeginNpc(_editedNpc), "NPC 会话中允许重复发起");
            yield return new WaitForSecondsRealtime(.25f);
            view.CompleteLine();
            yield return null;
            view.Continue();
            Check(_flow.IsReading && !_flow.CurrentSpeakerIsPlayer && _flow.CurrentLineText == "NPC回答" &&
                npcImage.color.r > playerImage.color.r && nameLabel.text == _editedNpc.DisplayName,
                "继续按钮未切换至 NPC 回答与右侧高亮");
            yield return new WaitForSecondsRealtime(.25f);
            yield return Capture("npc.png");
            yield return FinishLines(_flow, view);
            yield return WaitFor(() => !_flow.IsPlaying, "NPC 完成后没有淡出并释放暂停");
            Check(!_editedNpc.IsTalking && song.IsLooping && Time.timeScale == 1f && !AudioListener.pause && !view.IsVisible,
                "NPC 对话结束没有恢复歌唱、操作或隐藏 UI");
            Set(_editedNpc, "_lines", _originalNpcLines);
            _editedNpc = null;
            CheckCanvasStates(canvases, canvasStates);
            Debug.Log("DIALOGUE_NPC_PASS：双向台词、完整立绘、高亮切换、开始停歌/结束恢复、无镜头淡出。");
        }

        private static IEnumerator FinishLines(DialogueFlow flow, NpcDialogueView view)
        {
            int guard = 0;
            while (flow.IsReading)
            {
                Check(++guard <= 30, "区域台词未在合理句数内结束");
                view.CompleteLine();
                yield return null;
                flow.Advance();
                yield return null;
            }
        }

        private static IEnumerator Capture(string filename)
        {
            string path = Path.GetFullPath(Path.Combine(ReportDirectory, filename));
            // 批处理没有可供 ScreenCapture 读取的 Game 窗口；临时将 Overlay 放进相机渲染请求。
            var camera = Camera.main;
            var canvases = Object.FindObjectsOfType<Canvas>().Where(c => c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var oldCameras = canvases.Select(c => c.worldCamera).ToArray();
            var oldDistances = canvases.Select(c => c.planeDistance).ToArray();
            float aspect = camera.aspect;
            bool asynchronousShaders = ShaderUtil.allowAsyncCompilation;
            var target = new RenderTexture(1280, 720, 24);
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                // 批处理首帧不能把尚在异步编译的 TMP 材质占位色当作最终画面。
                ShaderUtil.allowAsyncCompilation = false;
                camera.aspect = 1280f / 720f;
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 1f + i * .01f;
                }
                foreach (var label in Object.FindObjectsOfType<TMP_Text>())
                {
                    label.SetAllDirty();
                    label.ForceMeshUpdate(true);
                }
                Canvas.ForceUpdateCanvases();
                foreach (var label in Object.FindObjectsOfType<TextMeshProUGUI>())
                {
                    var material = label.fontSharedMaterial;
                    var rendering = label.canvasRenderer.materialCount > 0 ? label.canvasRenderer.GetMaterial() : null;
                    Debug.Log("DIALOGUE_FONT_DIAGNOSTIC " + label.name + " font=" + label.font.name +
                        " material=" + material.name + " shader=" + material.shader.name +
                        " supported=" + material.shader.isSupported + " passes=" + material.passCount +
                        " atlas=" + material.mainTexture + " renderingShader=" + (rendering != null ? rendering.shader.name : "null") +
                        " channels=" + label.canvas.additionalShaderChannels);
                    foreach (var message in ShaderUtil.GetShaderMessages(material.shader))
                        Debug.Log("DIALOGUE_SHADER_DIAGNOSTIC " + message.severity + " " + message.message);
                }
                target.Create();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                if (image != null) Object.Destroy(image);
                target.Release();
                Object.Destroy(target);
                camera.aspect = aspect;
                ShaderUtil.allowAsyncCompilation = asynchronousShaders;
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                    canvases[i].worldCamera = oldCameras[i];
                    canvases[i].planeDistance = oldDistances[i];
                }
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message, float seconds = 4f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Check(condition(), message);
        }

        private static void CheckCanvasStates(Canvas[] canvases, bool[] states)
        {
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null) Check(canvases[i].enabled == states[i], "HUD Canvas 没有恢复其原始显隐");
        }

        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.position = position;
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            Physics2D.SyncTransforms();
        }

        private static T Get<T>(object target, string name) => (T)Field(target, name).GetValue(target);
        private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
        private static FieldInfo Field(object target, string name) => target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(target.GetType().Name, name);
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("对话升级检查失败：" + message);
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Errors.Add(message + "\n" + stack);
        }

        private static void Finish(Exception error)
        {
            if (_finished) return;
            _finished = true;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            if (_flow != null) _flow.Cancel();
            if (_editedNpc != null) Set(_editedNpc, "_lines", _originalNpcLines);
            SaveSession.SelectSlot(0);
            // 保留测试目录直至退出，避免 OnApplicationQuit 写入玩家正式存档位置。
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (error == null && Errors.Count > 0) error = new Exception("Console 出现错误：\n" + string.Join("\n", Errors));
            string report = error == null ? "DIALOGUE_UPGRADE_CHECKS_PASS：真实区域、视觉许可、暂停与恢复、Timeline 往返、持久完成标记、NPC 双立绘及交谈停歌验证通过。" : error.ToString();
            File.WriteAllText(Path.Combine(ReportDirectory, "checks.txt"), report);
            if (error == null) Debug.Log(report); else Debug.LogError(report);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
