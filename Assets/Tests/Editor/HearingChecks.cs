using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>在隔离工程验证主场景接线、听觉与对话生命周期，不将测试参数保存到场景。</summary>
    public static class HearingChecks
    {
        private static double _started;
        private static int _stage;
        private static float _expiry;
        private static SoundEmitter _probe;
        private static readonly List<HeardSound> Heard = new List<HeardSound>();

        public static void RunBatch()
        {
            HearingSetup.InstallBatch();
            var data = new SerializedObject(Object.FindObjectOfType<LevelFlow>());
            data.FindProperty("_skipOpening").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            _started = EditorApplication.timeSinceStartup;
            _stage = 0;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 60) throw new Exception("听觉验证超时，阶段 " + _stage);
                if (!EditorApplication.isPlaying) return;
                var flow = Object.FindObjectOfType<LevelFlow>();
                if (flow == null || flow.CurrentPhase != LevelFlow.Phase.Playing) return;
                var player = Object.FindObjectOfType<PlayerController>();
                var senses = player.GetComponent<SenseController>();
                var sensor = player.GetComponent<HearingSensor>();
                var presenter = player.GetComponent<HearingPresenter>();
                var interaction = player.GetComponent<InteractionController>();
                var field = Object.FindObjectOfType<SoundField>();
                var npc = Object.FindObjectOfType<SingingNpc>();
                var song = npc.GetComponent<SoundEmitter>();
                var body = player.GetComponent<Rigidbody2D>();
                switch (_stage)
                {
                    case 0:
                        player.GetComponent<PlayerInputReader>().enabled = false;
                        Check(!senses.IsUnlocked(SenseKind.Hearing) && !senses.TryToggle(SenseKind.Hearing), "未获得不能开启");
                        sensor.Collect(Heard);
                        Check(Heard.Count == 0 && song.IsLooping && Find(field, song.SourceId).Loop, "未获得时听不到，NPC 仍唱歌");
                        // 场景允许后续配置真实音频；空引用行为使用下方独立测试声源验证。
                        foreach (var pickup in Object.FindObjectsOfType<SensePickup>())
                            if (new SerializedObject(pickup).FindProperty("_sense").intValue == (int)SenseKind.Hearing) Move(body, pickup.transform.position);
                        _stage++;
                        break;
                    case 1:
                        if (!senses.IsEnabled(SenseKind.Hearing)) return;
                        Check(senses.IsUnlocked(SenseKind.Hearing), "实际碰撞拾取后解锁并开启");
                        CheckMechanisms(field, body);
                        Move(body, new Vector2(1000, 1000));
                        npc.transform.position = new Vector3(1020, 1000, 0);
                        song.SendMessage("LateUpdate");
                        _probe = new GameObject("测试声源", typeof(SoundEmitter)).GetComponent<SoundEmitter>();
                        Set(_probe, "_field", field);
                        Set(_probe, "_radius", 8f);
                        _probe.transform.position = new Vector3(1002, 1000);
                        _probe.StartLoop();
                        sensor.Collect(Heard);
                        float near = FindHeard(_probe.SourceId).Strength;
                        Check(FindHeard(_probe.SourceId).Direction.x > 0.99f, "右侧方位");
                        presenter.SendMessage("LateUpdate");
                        CheckCue(player, 1f);
                        var wall = new GameObject("测试隔墙", typeof(BoxCollider2D));
                        wall.layer = LayerMask.NameToLayer("VisionBlocker");
                        wall.transform.position = new Vector3(1001, 1000);
                        Physics2D.SyncTransforms();
                        sensor.Collect(Heard);
                        Check(Mathf.Approximately(FindHeard(_probe.SourceId).Strength, near), "隔墙不减弱音量");
                        Object.DestroyImmediate(wall);
                        _probe.transform.position = new Vector3(1006, 1000);
                        _probe.SendMessage("LateUpdate");
                        sensor.Collect(Heard);
                        Check(FindHeard(_probe.SourceId).Strength < near, "远处声音更弱");
                        _probe.transform.position = new Vector3(998, 1000);
                        _probe.SendMessage("LateUpdate");
                        presenter.SendMessage("LateUpdate");
                        CheckCue(player, -1f);
                        _probe.transform.position = new Vector3(1010, 1000);
                        _probe.SendMessage("LateUpdate");
                        sensor.Collect(Heard);
                        Check(Heard.Count == 0, "超范围听不到");
                        _probe.transform.position = new Vector3(1002, 1000);
                        _probe.SendMessage("LateUpdate");
                        for (int i = 0; i < 10; i++)
                        {
                            senses.TrySetEnabled(SenseKind.Hearing, false);
                            foreach (var audio in player.GetComponentsInChildren<AudioSource>()) Check(audio.clip == null && !audio.isPlaying, "关闭立即清理音频");
                            foreach (var line in player.GetComponentsInChildren<LineRenderer>())
                                if (line.name.StartsWith("Hearing Cue")) Check(!line.enabled, "关闭立即清理提示");
                            Check(Find(field, _probe.SourceId).Loop, "关闭听觉不停止世界声源");
                            senses.TrySetEnabled(SenseKind.Hearing, true);
                            presenter.SendMessage("LateUpdate");
                        }
                        _probe.Stop();
                        Set(_probe, "_duration", 0.12f);
                        _probe.EmitOnce();
                        senses.TrySetEnabled(SenseKind.Hearing, false);
                        _expiry = Time.time + 0.2f;
                        _stage++;
                        break;
                    case 2:
                        if (Time.time < _expiry) return;
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        sensor.Collect(Heard);
                        foreach (var heard in Heard) Check(heard.Sound.SourceId != _probe.SourceId, "重新开启不重播已过期事件");
                        npc.transform.position = new Vector3(1000.7f, 1000);
                        Physics2D.SyncTransforms();
                        interaction.HandleInput(true, false);
                        Check(interaction.IsTalking && npc.IsTalking && !song.IsLooping, "近处按 E 对话并停歌");
                        player.SendMessage("Update");
                        player.GetComponent<ActorMotor2D>().SendMessage("FixedUpdate");
                        Check(body.velocity.sqrMagnitude < 0.001f, "对话期间停止移动");
                        for (int i = 0; i < npc.LineCount; i++) interaction.HandleInput(true, false);
                        Check(!interaction.IsTalking && song.IsLooping, "末句后结束并恢复唱歌");
                        interaction.HandleInput(true, false);
                        interaction.HandleInput(false, true);
                        Check(!interaction.IsTalking && song.IsLooping, "Esc 结束并恢复唱歌");
                        interaction.HandleInput(true, false);
                        senses.TrySetEnabled(SenseKind.Hearing, false);
                        Check(interaction.IsTalking && interaction.CurrentLine == SingingNpc.UnheardDialogue, "关闭听觉改显省略号");
                        interaction.HandleInput(true, false);
                        Check(!interaction.IsTalking && song.IsLooping, "省略号继续后退出");
                        interaction.HandleInput(true, false);
                        Check(interaction.IsTalking && interaction.CurrentLine == SingingNpc.UnheardDialogue, "已获得但关闭仍能交谈");
                        interaction.HandleInput(true, false);
                        senses.TrySetEnabled(SenseKind.Hearing, true);
                        interaction.HandleInput(true, false);
                        Move(body, new Vector2(998, 1000));
                        interaction.SendMessage("Update");
                        Check(!interaction.IsTalking && song.IsLooping, "离开范围退出对话");
                        Move(body, new Vector2(1000, 1000));
                        interaction.HandleInput(true, false);
                        npc.gameObject.SetActive(false);
                        interaction.SendMessage("Update");
                        Check(!interaction.IsTalking, "NPC 禁用不会留下对话锁");
                        npc.gameObject.SetActive(true);
                        interaction.HandleInput(true, false);
                        Check(interaction.IsTalking, "NPC 重新启用后可再次交谈");
                        Check(player.GetComponent<Health>().TryApplyDamage(player.GetComponent<Health>().CurrentHealth), "测试对话中死亡");
                        Check(!interaction.IsTalking && song.IsLooping && !senses.IsEnabled(SenseKind.Hearing), "死亡解除对话，保留世界歌声并关闭玩家听觉");
                        _stage++;
                        break;
                    case 3:
                        if (flow.GetComponent<PlayerRespawn>().IsRespawning) return;
                        Check(senses.IsUnlocked(SenseKind.Hearing) && !senses.IsEnabled(SenseKind.Hearing) && player.enabled, "复活保留听觉解锁且默认关闭");
                        Debug.Log("HEARING_PASS：主场景拾取、距离方向、无墙体衰减、空音频提示、切换清理、过期事件、机关独立发声、NPC 对话与死亡复活通过。");
                        EditorApplication.update -= Tick;
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
            }
        }

        private static void CheckMechanisms(SoundField field, Rigidbody2D body)
        {
            var plate = Object.FindObjectOfType<PressurePlate>();
            var door = (Door)new SerializedObject(plate).FindProperty("_door").objectReferenceValue;
            Check(plate.GetComponent<MechanismSoundRelay>() != null && door.GetComponent<MechanismSoundRelay>() != null, "既有机关接线");
            Move(body, new Vector2(1000, 1000));
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Move(body, plate.transform.position);
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Check(plate.IsPressed && door.IsOpen, "实际玩家踩板开门");
            var first = Find(field, plate.GetComponent<SoundEmitter>().SourceId);
            var second = Find(field, door.GetComponent<SoundEmitter>().SourceId);
            Check(Vector2.Distance(first.Position, second.Position) > 0.1f, "机关与门具有各自声源位置");
            for (int i = 0; i < 5; i++) { plate.SendMessage("FixedUpdate"); door.SendMessage("FixedUpdate"); }
            Check(first.Sequence == Find(field, first.SourceId).Sequence && second.Sequence == Find(field, second.SourceId).Sequence, "保持占用不逐帧重复发声");
            Move(body, new Vector2(1000, 1000));
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Move(body, plate.transform.position);
            plate.SendMessage("FixedUpdate");
            door.SendMessage("FixedUpdate");
            Check(Find(field, first.SourceId).Sequence > first.Sequence && Find(field, second.SourceId).Sequence > second.Sequence, "再次触发有新声音");
        }

        private static void CheckCue(PlayerController player, float pan)
        {
            bool found = false;
            foreach (var line in player.GetComponentsInChildren<LineRenderer>())
                if (line.name.StartsWith("Hearing Cue") && line.enabled)
                {
                    var audio = line.GetComponent<AudioSource>();
                    Check(audio.clip == null && audio.volume > 0 && Mathf.Abs(audio.panStereo - pan) < 0.01f, "空引用仍设置左右声道与远近强度");
                    Check(Mathf.Sign(line.GetPosition(4).x - player.transform.position.x) == Mathf.Sign(pan), "弧线指向声源");
                    found = true;
                }
            Check(found, "空音频仍可看见方向弧线");
        }
        private static SoundEvent Find(SoundField field, int id)
        {
            foreach (var sound in field.Events) if (sound.SourceId == id) return sound;
            throw new Exception("缺少声源 " + id);
        }
        private static HeardSound FindHeard(int id)
        {
            foreach (var heard in Heard) if (heard.Sound.SourceId == id) return heard;
            throw new Exception("未听到声源 " + id);
        }
        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Set(Object target, string field, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Move(Rigidbody2D body, Vector2 position)
        {
            body.velocity = Vector2.zero;
            body.position = position;
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            Physics2D.SyncTransforms();
        }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("听觉验证失败：" + message);
        }
    }
}
