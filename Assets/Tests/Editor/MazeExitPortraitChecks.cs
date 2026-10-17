using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.BuildTools;
using Perception.Ending;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>真实主场景的嗅觉迷宫出口与结局资格回归；不写玩家存档、不保存场景。</summary>
    public static class MazeExitPortraitChecks
    {
        private static string _out;
        private static double _started;
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static readonly List<string> Results = new List<string>();
        private static int _missingCount;
        private static bool _playing;
        private static readonly Vector3 ExitPosition = new Vector3(147f, 16.82f);

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Playtest_20261015/Project/"))
                throw new Exception("仅允许隔离验证工程运行。");
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-playtestOutput");
            _out = at >= 0 ? args[at + 1] : "Logs/MazeExitPortraitChecks";
            Directory.CreateDirectory(_out);
            SaveRepository.EditorTestDirectory = Path.GetFullPath(Path.Combine(_out, "Saves"));
            SaveSession.SelectSlot(0); SaveSession.FinishLaunch();
            PresentationRevisionChecks.Art(_out);
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity", OpenSceneMode.Single);
            Set(Object.FindObjectOfType<LevelFlow>(true), "_skipOpening", true);
            Time.timeScale = 1; AudioListener.pause = false;
            _started = EditorApplication.timeSinceStartup; _playing = false; _missingCount = 0;
            Results.Clear(); Steps.Clear();
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 220) throw new Exception("回归超时。");
                if (!EditorApplication.isPlaying) return;
                if (!_playing)
                {
                    var flow = Object.FindObjectOfType<LevelFlow>();
                    if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                    _playing = true;
                    var runner = new GameObject("Revision Check Runner").AddComponent<RevisionCheckRunner>();
                    Object.DontDestroyOnLoad(runner.gameObject);
                    runner.Run(Checks(), Finish);
                }
            }
            catch (Exception e) { Finish(e); }
        }

        private static IEnumerator Checks()
        {
            yield return Wait(.2f);
            yield return PresentationRevisionChecks.Runtime();
            var player = Object.FindObjectOfType<PlayerController>();
            var body = player.GetComponent<Rigidbody2D>();
            var health = player.GetComponent<Health>();
            var senses = player.GetComponent<SenseController>();
            var collider = player.GetComponents<Collider2D>().First(c => !c.isTrigger);
            var respawn = Object.FindObjectOfType<PlayerRespawn>();
            player.GetComponent<PlayerInputReader>().enabled = false; health.Revive(999f);
            player.GetComponent<ActorMotor2D>().enabled = false;
            var oldGate = Object.FindObjectsOfType<EndingEntrance>(true).Single(e => Vector3.Distance(e.transform.position, ExitPosition) < .01f);
            var mazeExit = oldGate.GetComponent<LevelEnd>();
            var destination = Get<Transform>(mazeExit, "_destination");
            var hints = Get<ScreenTextPresenter>(oldGate, "_hints");
            hints.Clear(); hints.ConfigureTiming(1000, .02f, .02f, 0);
            hints.MessageBegan += (text, priority) => { if (text.Contains("建立更多联系")) _missingCount++; };
            Check(!oldGate.enabled && mazeExit.enabled && Vector2.Distance(destination.position, new Vector2(72.2f,62.4f)) < .02f,
                "嗅觉迷宫恢复原 LevelEnd 和安全落点；误接结局组件停用");
            var finalGate = Object.FindObjectsOfType<EndingEntrance>().Single(e => e.isActiveAndEnabled);
            Check(finalGate != oldGate && finalGate.transform.position.x > 190, "真正结局入口保留在雨关后");
            senses.RestoreUnlocked(SenseKind.Vision | SenseKind.Hearing);
            Check(!mazeExit.CanExit(senses), "未解锁嗅觉时地下迷宫出口保持关闭");
            var previousCheckpoint=respawn.CurrentRespawnPoint;
            Move(body,new Vector2(146.65f,16.82f));
            yield return Wait(.15f);
            Check(respawn.CurrentRespawnPoint==previousCheckpoint && !respawn.IsTransitioning, "无嗅觉真实进入触发器不会离开迷宫");
            Move(body,new Vector2(145.75f,16.82f));yield return Wait(.15f);
            senses.RestoreUnlocked(SenseKind.Vision | SenseKind.Hearing | SenseKind.Smell);
            Check(mazeExit.CanExit(senses), "解锁嗅觉后满足迷宫出口条件，不要求触觉");
            foreach (var kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Smell }) senses.TrySetEnabled(kind, true);
            Check(!senses.IsUnlocked(SenseKind.Touch), "复现尚未去雨关获得触觉的进度");

            // 禁用 MonoBehaviour 也会收到 Unity 的物理消息：直接发送用于稳定回归这个边界。
            oldGate.SendMessage("OnTriggerEnter2D", collider);
            Check(_missingCount == 0, "禁用的错误结局入口不再显示提示");
            Move(body, new Vector2(145.75f,16.82f));
            yield return Wait(.15f);
            double until = EditorApplication.timeSinceStartup + 12;
            while (respawn.CurrentRespawnPoint != destination && EditorApplication.timeSinceStartup < until)
            {
                if (!respawn.IsTransitioning) body.MovePosition(Vector2.MoveTowards(body.position, new Vector2(146.65f,16.82f), .055f));
                float fixedTime = Time.fixedTime;
                do { yield return null; } while (Mathf.Approximately(Time.fixedTime, fixedTime) && !respawn.IsTransitioning && respawn.CurrentRespawnPoint != destination);
            }
            File.WriteAllText(Path.Combine(_out,"transfer-state.txt"),"pos="+body.position+" dest="+destination.position+" checkpoint="+respawn.CurrentRespawnPoint.name+" transition="+respawn.IsTransitioning+" timescale="+Time.timeScale+" overlap="+collider.Distance(mazeExit.Trigger).isOverlapped+" body="+body.simulated+" player="+player.isActiveAndEnabled);
            yield return Wait(.2f);
            Check(respawn.CurrentRespawnPoint == destination && Vector2.Distance(body.position, destination.position) < .1f,
                "原玩家真实碰撞出口后离开迷宫并移交检查点");
            Check(_missingCount == 0 && !senses.IsUnlocked(SenseKind.Touch) && SceneManager.GetActiveScene().name == "GameScenes",
                "无需后续触觉即可出迷宫，未误入结局、没有联系不足提示");
            finalGate.SendMessage("OnTriggerEnter2D", collider);
            Check(_missingCount == 0, "第三关位置收到远处入口的旧回调不会触发提示");

            CapturePortraits();
            var finalHints = Get<ScreenTextPresenter>(finalGate, "_hints"); finalHints.Clear();
            Move(body, finalGate.transform.position);
            finalGate.SendMessage("OnTriggerEnter2D", collider);
            Check(_missingCount == 1 && !finalGate.CanEnter(senses), "真正结局在缺触觉时仍正常拒绝");
            yield return Wait(.3f);
            finalHints.Clear();
            for (int i = 0; i < 20; i++) finalGate.SendMessage("OnTriggerEnter2D", collider);
            yield return Wait(.2f);
            Check(_missingCount == 1 && !finalHints.HasPendingMessages, "重复进入回调不会堆积同一句提示");

            Move(body, finalGate.transform.position + Vector3.down * 2);
            senses.RestoreUnlocked(SenseKind.All);
            foreach (var kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell }) senses.TrySetEnabled(kind, false);
            Check(finalGate.CanEnter(senses) && senses.Enabled == SenseKind.None, "结局资格只看已解锁，不要求四感官开启");
            yield return Wait(.15f);
            var checkpoint = Get<Transform>(finalGate, "_checkpoint");
            Move(body, finalGate.transform.position);
            finalGate.SendMessage("OnTriggerEnter2D", collider);
            Check(respawn.CurrentRespawnPoint == checkpoint, "真正结局入口继续提交原检查点");
            until = EditorApplication.timeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != "EndingScene" && EditorApplication.timeSinceStartup < until) yield return null;
            Check(SceneManager.GetActiveScene().name == "EndingScene", "满足条件后实际进入独立结局场景");
            Check(SaveSession.Slot == 0, "验证未选择或覆盖玩家存档");
        }

        private static void CapturePortraits()
        {
            var view = Object.FindObjectOfType<NpcDialogueView>();
            var portraits = PortraitAtlasOptimizer.Portraits.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
            var report = portraits.Select(s => s.name + " texture=" + s.texture.width + "x" + s.texture.height + " format=" + s.texture.format + " bounds=" + s.bounds.size).ToArray();
            File.WriteAllLines(Path.Combine(_out,"portrait-runtime.txt"), report);
            var viewCamera = Camera.main;
            var canvas = Get<Image>(view,"_playerPortrait").GetComponentInParent<Canvas>();
            if (canvas == null) canvas = Get<GameObject>(view,"_dialogueRoot").GetComponentInParent<Canvas>();
            var previousMode = canvas.renderMode; var previousCamera = canvas.worldCamera; var previousPlane = canvas.planeDistance;
            var previousTarget = viewCamera.targetTexture; var previousActive = RenderTexture.active;
            var target = new RenderTexture(1920,1080,24); target.Create();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = viewCamera; canvas.planeDistance = 1f;
            viewCamera.targetTexture = target;
            for (int i = 1; i <= 2; i++)
            {
                view.ShowLine(new DialogueLine(DialogueSpeaker.Player,"立绘压缩预览"),"主角",portraits[0],"歌者",portraits[i],false);
                view.CompleteLine(); Get<CanvasGroup>(view,"_panelGroup").alpha = 1f;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(viewCamera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                var image = new Texture2D(1920,1080,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1920,1080),0,0); image.Apply();
                File.WriteAllBytes(Path.Combine(_out,"portrait-"+i+".png"),image.EncodeToPNG()); Object.DestroyImmediate(image);
                var playerImage=Get<Image>(view,"_playerPortrait"); var npcImage=Get<Image>(view,"_npcPortrait");
                Check(playerImage.sprite == portraits[0] && npcImage.sprite == portraits[i] && playerImage.preserveAspect && npcImage.preserveAspect,
                    "对话立绘引用、完整人物比例保留："+portraits[i].name);
            }
            view.HideDialogue(); viewCamera.targetTexture = previousTarget; RenderTexture.active = previousActive;
            canvas.renderMode = previousMode; canvas.worldCamera = previousCamera; canvas.planeDistance = previousPlane;
            target.Release(); Object.DestroyImmediate(target);
        }

        private static IEnumerator Wait(float seconds)
        { double until = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < until) yield return null; }
        private static void Move(Rigidbody2D body, Vector2 p)
        { body.velocity = Vector2.zero; body.position = p; body.transform.position = new Vector3(p.x,p.y,0); Physics2D.SyncTransforms(); }
        private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
        private static void Set(object o, string field, object value) => o.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(o,value);
        private static void Check(bool condition, string message)
        { if (!condition) throw new Exception(message); Results.Add("PASS " + message); Debug.Log("MAZE_PORTRAIT_CHECK: "+message); }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (error != null) { Results.Add(error.ToString()); Debug.LogException(error); }
            File.WriteAllLines(Path.Combine(_out,"checks.txt"),PresentationRevisionChecks.Results.Concat(Results));
            File.WriteAllText(Path.Combine(_out,"result.txt"),error == null ? "PASS" : "FAIL");
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
    public sealed class RevisionCheckRunner : MonoBehaviour
    {
        public void Run(IEnumerator steps, Action<Exception> done) => StartCoroutine(Guard(steps, done, true));
        private IEnumerator Guard(IEnumerator steps, Action<Exception> done, bool root)
        {
            while(true)
            {
                bool next; object current;
                try { next=steps.MoveNext(); current=next?steps.Current:null; }
                catch(Exception ex) { done(ex); yield break; }
                if(!next)break;
                if(current is IEnumerator nested)yield return Guard(nested,done,false);
                else yield return current;
            }
            if(root)done(null);
        }
    }
}
