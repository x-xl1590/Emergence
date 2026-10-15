using System;
using System.IO;
using System.Linq;
using Perception.Audio;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static partial class PresentationIntegrationSetup
    {
        public static void Verify()
        {
            var scene = SceneManager.GetSceneByPath(SaveSystemSetup.GameScene);
            Check(scene.IsValid() && scene.isLoaded, "GameScenes 已加载");
            var imported = All<Transform>(scene).Single(r => r.name == "Integrated Presentation").gameObject;
            Check(imported.transform.IsChildOf(All<WorldVisualGroup>(scene).Single().transform), "美术层沿用原开场世界显隐");
            Check(imported.GetComponentsInChildren<Collider2D>(true).Length == 0, "美术层没有新增碰撞体");
            Check(imported.GetComponentsInChildren<Rigidbody2D>(true).Length == 0, "美术层没有刚体");
            Check(All<WallContactPresenter>(scene).Length > 0, "撞墙金线仍由原组件管理");
            var missing = All<Transform>(scene).Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0).ToArray();
            Check(missing.Length == 0, "没有 Missing Script：" + string.Join(",", missing.Select(PathOf)));
            foreach (var renderer in imported.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.gameObject.activeInHierarchy || !renderer.enabled) continue;
                Check(renderer.sharedMaterials.All(m => m != null && m.shader != null && m.shader.isSupported), "材质完整：" + PathOf(renderer.transform));
                if (renderer is MeshRenderer) Check(renderer.GetComponent<MeshFilter>()?.sharedMesh != null, "网格完整：" + renderer.name);
            }
            // 检查新表现的所有场景对象引用都已改回本地对象，不能留在临时源场景。
            foreach (var component in All<MonoBehaviour>(scene))
            {
                if (component == null) continue;
                var data = new SerializedObject(component); var p = data.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object reference = p.objectReferenceValue;
                    if (reference == null) { Check(p.objectReferenceInstanceIDValue == 0, "断开的引用：" + component.name + "/" + p.propertyPath); continue; }
                    GameObject go = reference is GameObject g ? g : reference is Component c ? c.gameObject : null;
                    if (go != null && go.scene.IsValid()) Check(go.scene == scene, "跨临时场景引用：" + component.name + "/" + p.propertyPath);
                }
            }
            var music = All<MusicManager>(scene).Single(); var sfx = All<SfxManager>(scene).Single();
            Check(music.Library != null && sfx.Library != null, "音频库已接线");
            foreach (var cue in music.Library.Cues.Concat(sfx.Library.Cues)) Check(cue.Clip != null, "音频缺失：" + cue.Id);
            var driver = All<PlayerWalkAnimator>(scene).Single();
            Check(new SerializedObject(driver).FindProperty("_respawn").objectReferenceValue != null, "动画已接传送修订号");
            File.WriteAllText(ReportDir + "/verified.txt", "PASS：场景脚本、材质、网格、音频库、跨场景引用、表现层无碰撞、动画引用。\n美术 Renderer=" + imported.GetComponentsInChildren<Renderer>(true).Length);
            Debug.Log("PRESENTATION_CHECKS_PASS：场景资源与接线检查通过。");
        }
        private static void Check(bool valid, string label) { if (!valid) throw new Exception("PRESENTATION_CHECKS_FAIL：" + label); }

        // 隔离预览场景，只检查死亡表现与重试标记，不读取存档、不修改当前地图。
        [MenuItem("Perception/检查/死亡听觉与重试提示")]
        public static void VerifyDeathFeedback()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("请退出 Play 后检查。");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var clip = AudioClip.Create("Silent check", 44100, 1, 44100, false);
            var musicLibrary = ScriptableObject.CreateInstance<MusicLibrary>();
            var sfxLibrary = ScriptableObject.CreateInstance<SfxLibrary>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Action<object, string, object> set = (o, n, v) => o.GetType().GetField(n, flags).SetValue(o, v);
            Action<object, string> call = (o, n) => o.GetType().GetMethod(n, flags).Invoke(o, null);
            try
            {
                set(musicLibrary, "_cues", new System.Collections.Generic.List<AudioCue> { new AudioCue("NEW_DEATH_BGM", clip) });
                set(sfxLibrary, "_cues", new System.Collections.Generic.List<AudioCue> { new AudioCue("DEATH_TEXT_APPEAR", clip) });
                for (int mode = 0; mode < 4; mode++)
                {
                    var root = new GameObject("Death feedback check");
                    SceneManager.MoveGameObjectToScene(root, scene);
                    var player = root.AddComponent<PlayerController>();
                    var health = root.AddComponent<Health>();
                    var senses = root.GetComponent<Perception.Senses.SenseController>();
                    var respawn = root.AddComponent<PlayerRespawn>();
                    set(respawn, "_health", health); set(respawn, "_player", player);
                    set(respawn, "_body", root.GetComponent<Rigidbody2D>()); set(respawn, "_respawnPoint", root.transform);
                    var music = root.AddComponent<MusicManager>();
                    set(music, "_library", musicLibrary);
                    set(music, "_primarySource", root.AddComponent<AudioSource>());
                    set(music, "_secondarySource", root.AddComponent<AudioSource>());
                    call(music, "Awake");
                    var sfx = root.AddComponent<SfxManager>(); set(sfx, "_library", sfxLibrary);
                    var director = root.AddComponent<GameplayAudioDirector>();
                    set(director, "_music", music); set(director, "_sfx", sfx);
                    set(director, "_senses", senses); set(director, "_respawn", respawn);
                    var labelObject = new GameObject("Label", typeof(RectTransform));
                    labelObject.transform.SetParent(root.transform);
                    var label = labelObject.AddComponent<TMPro.TextMeshProUGUI>();
                    label.font = TMPro.TMP_Settings.defaultFontAsset;
                    var presenter = root.AddComponent<Perception.UI.ScreenTextPresenter>(); set(presenter, "_label", label);
                    var relay = root.AddComponent<Perception.UI.DeathTextRelay>();
                    set(relay, "_presenter", presenter); set(relay, "_respawn", respawn); set(relay, "_defaultDeathText", "CHECK");
                    presenter.MessageBegan += (text, priority) => director.GetType().GetMethod("OnMessage", flags).Invoke(director, new object[] { text, priority });
                    if (mode > 0) senses.Unlock(Perception.Senses.SenseKind.Hearing);
                    if (mode >= 2) senses.TrySetEnabled(Perception.Senses.SenseKind.Hearing, true);
                    bool retry = mode == 3;
                    health.Died += () =>
                    {
                        Check(respawn.IsRetrying == retry, "同步死亡事件可识别重试");
                        call(director, "OnDied");
                        // 模拟现有重生流程关闭感官，字幕音效仍使用死亡前许可。
                        senses.TrySetEnabled(Perception.Senses.SenseKind.Hearing, false);
                        call(relay, "OnDied");
                    };
                    Check(retry ? respawn.TryRetry() : health.TryApplyDamage(health.CurrentHealth), "死亡/重试成功");
                    Check(!respawn.IsRetrying, "重试标记不残留");
                    Check(presenter.IsShowing == !retry, "重试无字幕，真实死亡保留字幕");
                    Check((music.CurrentCueId == "NEW_DEATH_BGM") == (mode == 2), "死亡音乐遵守听觉与重试条件");
                    Check(sfx.ActiveVoiceCount == (mode == 2 ? 1 : 0), "死亡字幕音效遵守听觉与重试条件");
                    Object.DestroyImmediate(root);
                }
                File.WriteAllText(ReportDir + "/death-feedback.txt", "PASS：未解锁/关闭听觉死亡静音；开启听觉死亡音乐和字幕音效；重试无死亡字幕音乐音效，事件标记无残留。隔离编辑器检查，未测试实际碰撞。");
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(clip); Object.DestroyImmediate(musicLibrary); Object.DestroyImmediate(sfxLibrary);
            }
        }
    }
}
