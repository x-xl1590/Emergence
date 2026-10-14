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
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程测试真实 E 入口及听不见时的 UI，不写正式场景或存档。</summary>
    public static class NpcUnheardDialogueChecks
    {
        private static bool _started, _finished;
        private static double _deadline;
        private const string Report = "Logs/NpcUnheardChecks";

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("请在隔离工程运行。");
            Directory.CreateDirectory(Report);
            SaveRepository.EditorTestDirectory = Path.GetFullPath(Report + "/Saves");
            SaveSession.FinishLaunch();
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            Set(Object.FindObjectOfType<LevelFlow>(true), "_skipOpening", true);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _deadline = EditorApplication.timeSinceStartup + 90d;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (_finished) return;
            if (EditorApplication.timeSinceStartup > _deadline) { Finish(new TimeoutException("NPC 检查超时。")); return; }
            if (_started || !EditorApplication.isPlaying) return;
            var level = Object.FindObjectOfType<LevelFlow>();
            if (level == null) return;
            Set(level, "_skipOpening", true);
            if (level.CurrentPhase != LevelFlow.Phase.Playing) return;
            _started = true;
            level.StartCoroutine(Guard(Checks()));
        }

        private static IEnumerator Guard(IEnumerator steps)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(steps);
            while (stack.Count > 0)
            {
                var current = stack.Peek();
                bool next;
                try { next = current.MoveNext(); }
                catch (Exception error) { Finish(error); yield break; }
                if (!next) { stack.Pop(); continue; }
                if (current.Current is IEnumerator nested && !(nested is CustomYieldInstruction)) stack.Push(nested);
                else yield return current.Current;
            }
            Finish(null);
        }

        private static IEnumerator Checks()
        {
            yield return null;
            var player = Object.FindObjectOfType<PlayerController>();
            var interaction = player.GetComponent<InteractionController>();
            var senses = player.GetComponent<SenseController>();
            var body = player.GetComponent<Rigidbody2D>();
            var flow = Object.FindObjectOfType<DialogueFlow>();
            var view = Object.FindObjectOfType<NpcDialogueView>();
            var label = Read<TMP_Text>(view, "_line");
            var npc = Object.FindObjectsOfType<SingingNpc>().First();
            var song = npc.GetComponent<SoundEmitter>();
            player.GetComponent<Health>().Revive(999f);
            body.position = new Vector2(1000f, 1000f); body.velocity = Vector2.zero;
            body.transform.position = new Vector3(1000f, 1000f);
            npc.transform.position = new Vector3(1000.6f, 1000f);
            Set(npc, "_lines", new[] { new DialogueLine(DialogueSpeaker.Npc, "原始线索"), new DialogueLine(DialogueSpeaker.Player, "我记住了。") });
            senses.RestoreUnlocked(SenseKind.None);
            Physics2D.SyncTransforms();
            interaction.SendMessage("Update");
            Debug.Log($"NPC probe: player={player.transform.position}, enabled={player.isActiveAndEnabled}, npc={npc.transform.position}, npcEnabled={npc.isActiveAndEnabled}, colliders={npc.GetComponentsInChildren<Collider2D>(true).Length}, pause={Time.timeScale}, flow={flow.IsPlaying}, prompt={interaction.Prompt}");
            Check(!string.IsNullOrEmpty(interaction.Prompt), "未获得听觉时没有 E 提示");
            interaction.HandleInput(true, false);
            Check(flow.IsReading && npc.IsTalking && !song.IsLooping && Time.timeScale == 0f, "未获得听觉无法交谈或未暂停/停歌");
            Check(flow.CurrentLineText == SingingNpc.UnheardDialogue && label.text == SingingNpc.UnheardDialogue && !flow.CurrentSpeakerIsPlayer,
                "未获得听觉泄露原台词或主角回应");
            Check(npc.GetLine(0) == "原始线索", "原始 NPC 文案被覆盖");
            yield return Complete(flow, view);
            Check(!npc.IsTalking && song.IsLooping && Time.timeScale == 1f && !AudioListener.pause, "结束未恢复歌声与暂停");

            senses.Unlock(SenseKind.Hearing);
            interaction.HandleInput(true, false);
            Check(flow.IsReading && label.text == SingingNpc.UnheardDialogue, "已获得但关闭听觉不能显示省略号");
            yield return Complete(flow, view);
            senses.TrySetEnabled(SenseKind.Hearing, true);
            interaction.HandleInput(true, false);
            Check(flow.CurrentLineText == "原始线索" && label.text == "原始线索", "开启听觉未恢复原台词");
            senses.TrySetEnabled(SenseKind.Hearing, false);
            Check(flow.IsReading && label.text == SingingNpc.UnheardDialogue, "外部关闭听觉中断对话或残留原文");
            senses.TrySetEnabled(SenseKind.Hearing, true);
            Check(label.text == "原始线索", "外部开启听觉未恢复原文");
            view.CompleteLine(); yield return null; flow.Advance();
            Check(flow.CurrentSpeakerIsPlayer && label.text == "我记住了。", "正常主角回应改变");
            view.CompleteLine(); yield return null; flow.Advance();
            yield return new WaitForSecondsRealtime(.4f);
            Check(!flow.IsPlaying, "正常会话未结束");

            senses.TrySetEnabled(SenseKind.Hearing, false);
            body.position = new Vector2(1010f, 1000f); body.transform.position = new Vector3(1010f, 1000f); Physics2D.SyncTransforms();
            interaction.HandleInput(true, false);
            Check(!flow.IsPlaying, "无听觉绕过交谈距离");
            body.position = new Vector2(1000f, 1000f); body.transform.position = new Vector3(1000f, 1000f); Physics2D.SyncTransforms();
            var blocker = new GameObject("NPC test blocker");
            int mask = Read<LayerMask>(interaction, "_interactionBlockers").value;
            Check(mask != 0, "测试缺少交互阻挡层");
            blocker.layer = Enumerable.Range(0, 32).First(i => (mask & (1 << i)) != 0);
            blocker.transform.position = new Vector3(1000.3f, 1000f);
            blocker.AddComponent<BoxCollider2D>().size = new Vector2(.1f, 2f);
            Physics2D.SyncTransforms(); interaction.HandleInput(true, false);
            Check(!flow.IsPlaying, "无听觉绕过交互遮挡");
            Object.Destroy(blocker); yield return null;

            var regionObject = new GameObject("NPC check monologue");
            regionObject.transform.position = new Vector3(2000f, 2000f);
            var region = regionObject.AddComponent<DialogueTrigger>();
            Check(flow.TryBeginRegion(region, new[] { new DialogueLine(DialogueSpeaker.Player, "自己的想法") }, null, false), "区域独白无法开始");
            Check(label.text == "自己的想法", "NPC 听觉规则错误遮蔽区域独白");
            yield return Complete(flow, view);

            // 兼容没有 DialogueFlow 的旧测试场景，仍经同一 E 入口屏蔽原文。
            Set(interaction, "_dialogueFlow", null); Physics2D.SyncTransforms();
            interaction.HandleInput(true, false);
            Check(interaction.IsTalking && interaction.CurrentLine == SingingNpc.UnheardDialogue, "旧入口没有屏蔽台词");
            interaction.HandleInput(true, false);
            Check(!interaction.IsTalking && song.IsLooping, "旧入口省略号不能结束");
            Set(interaction, "_dialogueFlow", flow);

            // 只给当前 NPC 挂可选台词，其他 NPC 与旧文案保持独立。
            var smell = npc.gameObject.AddComponent<NpcSmellDialogue>();
            var replacement = new[] { new DialogueLine(DialogueSpeaker.Npc, "嗅觉线索"), new DialogueLine(DialogueSpeaker.Player, "我闻到了。") };
            Set(smell, "_lines", replacement);
            senses.TrySetEnabled(SenseKind.Hearing, true);
            interaction.HandleInput(true, false);
            Check(label.text == "原始线索", "未获得嗅觉提前替换台词");
            flow.Cancel();

            senses.Unlock(SenseKind.Smell);
            Check(!senses.IsEnabled(SenseKind.Smell), "解锁嗅觉不应由对话强制开启");
            interaction.HandleInput(true, false);
            Check(label.text == "嗅觉线索" && !flow.CurrentSpeakerIsPlayer, "拥有但关闭嗅觉时没有替换对话");
            view.CompleteLine(); yield return null; flow.Advance();
            Check(label.text == "我闻到了。" && flow.CurrentSpeakerIsPlayer, "嗅觉版主角回应未接入");
            view.CompleteLine(); yield return null; flow.Advance();
            yield return new WaitForSecondsRealtime(.4f);
            Check(!flow.IsPlaying && Time.timeScale == 1f, "嗅觉版对话结束没有释放暂停");

            senses.TrySetEnabled(SenseKind.Smell, true);
            interaction.HandleInput(true, false);
            Check(label.text == "嗅觉线索", "开启嗅觉时没有使用替换台词");
            flow.Cancel();
            senses.TrySetEnabled(SenseKind.Hearing, false);
            interaction.HandleInput(true, false);
            Check(label.text == SingingNpc.UnheardDialogue, "拥有嗅觉绕过了无听觉省略号");
            yield return Complete(flow, view);
            senses.TrySetEnabled(SenseKind.Hearing, true);

            smell.enabled = false;
            interaction.HandleInput(true, false);
            Check(label.text == "原始线索", "禁用嗅觉台词组件未回退原文");
            flow.Cancel();
            smell.enabled = true;
            Set(smell, "_lines", new[] { new DialogueLine(DialogueSpeaker.Npc, "  "), null });
            interaction.HandleInput(true, false);
            Check(label.text == "原始线索", "空替换台词没有安全回退");
            flow.Cancel();
            Set(smell, "_lines", replacement);
            var other = Object.FindObjectsOfType<SingingNpc>().First(n => n != npc);
            Check(!other.TryGetComponent<NpcSmellDialogue>(out _) &&
                other.GetConversationLines(senses).All(line => line.Text != "嗅觉线索"), "其他 NPC 被全局替换");

            Set(interaction, "_dialogueFlow", null);
            interaction.HandleInput(true, false);
            Check(interaction.CurrentLine == "嗅觉线索", "旧入口未读取嗅觉台词");
            interaction.HandleInput(true, false);
            Check(interaction.CurrentLine == "我闻到了。", "旧入口替换台词数量错误");
            interaction.HandleInput(true, false);
            Check(!interaction.IsTalking, "旧入口嗅觉对话未结束");
            Set(interaction, "_dialogueFlow", flow);
            senses.RestoreUnlocked(SenseKind.Hearing);
            senses.TrySetEnabled(SenseKind.Hearing, true);
            interaction.HandleInput(true, false);
            Check(label.text == "原始线索" && npc.GetLine(0) == "原始线索", "嗅觉未解锁状态恢复后仍保留替换结果或覆盖原文");
            flow.Cancel();
        }

        private static IEnumerator Complete(DialogueFlow flow, NpcDialogueView view)
        {
            view.CompleteLine(); yield return null; flow.Advance();
            Check(!flow.IsReading, "听不见时应只有一句省略号");
            yield return new WaitForSecondsRealtime(.4f);
            Check(!flow.IsPlaying, "会话没有释放暂停");
        }
        private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static void Check(bool result, string message) { if (!result) throw new Exception(message); }
        private static void Finish(Exception error)
        {
            if (_finished) return;
            _finished = true;
            EditorApplication.update -= Tick;
            string result = error == null ? "NPC_DIALOGUE_PASS：无听觉省略号回归，以及嗅觉未解锁/已解锁但关闭/开启、替换回应、空/禁用回退、其他NPC独立、旧入口、状态恢复通过。" : error.ToString();
            File.WriteAllText(Report + "/result.txt", result);
            if (error == null) Debug.Log(result); else Debug.LogError(result);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
