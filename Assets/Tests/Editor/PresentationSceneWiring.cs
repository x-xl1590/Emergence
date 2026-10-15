using System;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static partial class PresentationIntegrationSetup
    {
        private const string UiPath = "Assets/Art/UI/EmergenceV18/";

        // 旧入口保留兼容，统一使用机关内部的 Visual，避免再次恢复分离美术结构。
        [MenuItem("Perception/表现接入/第二关压力板复用庭院美术")]
        public static void WireSecondLevelPlate() => MechanismVisualOrganizer.Organize();

        [MenuItem("Perception/整理/普通移动怪物图片匹配主角高度")]
        public static void MatchMovingEnemyHeight()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出 Play 后调整场景图片。");
            var scene = SceneManager.GetSceneByPath(SaveSystemSetup.GameScene);
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes。");
            var appearance = All<PlayerAppearance>(scene).Single();
            var settings = new SerializedObject(appearance);
            var playerImage = (SpriteRenderer)settings.FindProperty("_renderer").objectReferenceValue;
            if (playerImage == null || playerImage.sprite == null) throw new InvalidOperationException("主角图片未配置。");
            // 取运行时 PlayerAppearance 实际应用的尺寸，不使用菱形或碰撞箱大小。
            float targetHeight = playerImage.sprite.bounds.size.y * settings.FindProperty("_spriteScale").floatValue *
                Mathf.Abs(playerImage.transform.parent.lossyScale.y);
            var images = All<EnemyBrain>(scene)
                .Where(e => e.GetComponent<ActorMotor2D>() != null && e.GetComponent<ActorMotor2D>().MoveSpeed > 0f &&
                    e.GetComponent<DarknessWatcher>() == null && e.GetComponentInChildren<PropAppearance>(true) == null)
                .Select(e => e.GetComponent<FourDirectionAnimator>()?.VisualAnimator?.GetComponent<SpriteRenderer>())
                .Where(r => r != null && r.sprite != null).ToArray();
            if (images.Length == 0) throw new InvalidOperationException("没有可调整的普通移动怪物图片。");
            Directory.CreateDirectory(ReportDir);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存当前场景失败。");
            File.Copy(scene.path, ReportDir + "/GameScenes-before-enemy-size-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity");
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("普通移动怪物匹配主角图片高度");
            foreach (var image in images)
            {
                float height = image.sprite.bounds.size.y * Mathf.Abs(image.transform.lossyScale.y);
                if (height <= 0.0001f) throw new InvalidOperationException("怪物图片高度无效：" + image.name);
                Undo.RecordObject(image.transform, "等比调整怪物图片");
                image.transform.localScale *= targetHeight / height;
                PrefabUtility.RecordPrefabInstancePropertyModifications(image.transform);
                float actual = image.sprite.bounds.size.y * Mathf.Abs(image.transform.lossyScale.y);
                if (Mathf.Abs(actual - targetHeight) > 0.0001f) throw new InvalidOperationException("图片尺寸验证失败。");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("怪物尺寸保存失败。");
            File.WriteAllText(ReportDir + "/enemy-size.txt", "PASS count=" + images.Length + " height=" + targetHeight + "\n" +
                string.Join("\n", images.Select(r => PathOf(r.transform) + " scale=" + r.transform.localScale)));
            Debug.Log("ENEMY_SIZE_PASS：" + images.Length + " 个普通/巡逻怪物图片已匹配主角高度 " + targetHeight + "，碰撞与根缩放不变。");
        }
        private static Sprite UiSprite(string name) => AssetDatabase.FindAssets(name + " t:Sprite", new[] { UiPath.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p) == name)
            .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).FirstOrDefault();

        private static void WireAudio(Scene scene)
        {
            var root = All<Transform>(scene).Where(t => t.name == "Presentation Audio").Select(t => t.gameObject).FirstOrDefault();
            if (root == null) { root = new GameObject("Presentation Audio"); SceneManager.MoveGameObjectToScene(root, scene); }
            var musicObject = Child(root, "Music");
            var sfxObject = Child(root, "SFX");
            var music = GetOrAdd<MusicManager>(musicObject);
            var sfx = GetOrAdd<SfxManager>(sfxObject);
            var musicLibrary = AssetDatabase.LoadAssetAtPath<MusicLibrary>("Assets/Audio/Libraries/MusicLibrary.asset");
            var sfxLibrary = AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset");
            GameSet(music, "_library", musicLibrary); GameSet(sfx, "_library", sfxLibrary);
            foreach (string name in new[] { "Primary", "Secondary" })
            {
                var go = Child(musicObject, name);
                var source = GetOrAdd<AudioSource>(go); source.playOnAwake = false;
                GameSet(music, name == "Primary" ? "_primarySource" : "_secondarySource", source);
            }
            ConfigureGameplay(scene, music, sfx, musicLibrary, sfxLibrary);
            var director = root.GetComponent<GameplayAudioDirector>();
            var player = All<PlayerController>(scene).FirstOrDefault();
            if (player != null)
            {
                var npc = GetOrAdd<NpcDialogueAudioFeedback>(root);
                GameSet(npc, "_director", director); GameSet(npc, "_sfx", sfx);
                GameSet(npc, "_interaction", player.GetComponent<InteractionController>());
                var risk = GetOrAdd<HearingRiskAudioFeedback>(root);
                GameSet(risk, "_director", director); GameSet(risk, "_sfx", sfx);
                GameSet(risk, "_load", player.GetComponent<HearingNoiseLoad>());
                GameSet(risk, "_health", player.GetComponent<Health>());
                foreach (var panel in All<PasswordPanel>(scene))
                {
                    var feedback = GetOrAdd<PasswordAudioFeedback>(panel.gameObject);
                    GameSet(feedback, "_panel", panel); GameSet(feedback, "_director", director); GameSet(feedback, "_sfx", sfx);
                }
            }
            else
            {
                var canvas = All<Canvas>(scene).First(c => c.isRootCanvas);
                GameSet(director, "_titleOverlay", canvas.gameObject);
                foreach (var button in All<Button>(scene))
                {
                    var feedback = GetOrAdd<UiAudioFeedback>(button.gameObject);
                    GameSet(feedback, "_director", director); GameSet(feedback, "_sfx", sfx);
                    GameSetBool(feedback, "_independentOfHearing", true);
                }
            }
            // 原背景声源保留对象和素材，仅交由新的音乐管理器播放，避免双重配乐。
            foreach (var old in All<Transform>(scene).Where(t => t.name == "Background Music").Select(t => t.gameObject))
                if (old.TryGetComponent<AudioSource>(out var source)) { source.playOnAwake = false; source.enabled = false; }
        }
        private static GameObject Child(GameObject parent, string name)
        {
            var existing = parent.transform.Find(name);
            if (existing != null) return existing.gameObject;
            var child = new GameObject(name); child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static void SkinUi(Scene scene)
        {
            foreach (var sense in All<SenseToggleButton>(scene))
            {
                var data = new SerializedObject(sense);
                string kind = ((SenseKind)data.FindProperty("_kind").intValue).ToString().ToLowerInvariant();
                var button = data.FindProperty("_button").objectReferenceValue as Button;
                var off = UiSprite("sense_" + kind + "_off"); var on = UiSprite("sense_" + kind + "_on");
                if (off == null || on == null || button == null) throw new Exception("感官皮肤缺失：" + kind);
                data.FindProperty("_offSprite").objectReferenceValue = off;
                data.FindProperty("_onSprite").objectReferenceValue = on;
                data.ApplyModifiedPropertiesWithoutUndo();
                button.image.sprite = off;
                button.spriteState = new SpriteState { highlightedSprite = UiSprite("sense_" + kind + "_focused"), pressedSprite = UiSprite("sense_" + kind + "_pressed"), selectedSprite = off };
            }
            foreach (var button in All<Button>(scene))
            {
                if (button.GetComponentInParent<SenseToggleButton>(true) != null || button.image == null) continue;
                if (button.name == "Pause Button") { button.image.sprite = UiSprite("PauseIcon"); button.image.color = Color.white; continue; }
                button.image.sprite = UiSprite("Button_Normal"); button.image.type = Image.Type.Sliced; button.image.color = Color.white;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = UiSprite("Button_Highlighted"), pressedSprite = UiSprite("Button_Pressed"), selectedSprite = UiSprite("Button_Highlighted") };
                foreach (var label in button.GetComponentsInChildren<TMP_Text>(true)) label.color = new Color(0.96f, 0.9f, 0.73f);
            }
            foreach (var image in All<Image>(scene))
            {
                string skin = image.name == "NPC Dialogue" ? "Panel_Dialogue" :
                    new[] { "Pause Panel", "Password Panel", "SettingPanel", "Save Slots", "Save Confirmation" }.Contains(image.name) ? "Panel_Pause" : null;
                if (skin == null) continue;
                image.sprite = UiSprite(skin); image.type = Image.Type.Sliced; image.color = Color.white;
            }
            if (scene.path == SaveSystemSetup.TitleScene)
            {
                var canvas = All<Canvas>(scene).First(c => c.isRootCanvas);
                var backdrop = Decoration(canvas.transform, "Presentation Backdrop");
                backdrop.transform.SetAsFirstSibling(); backdrop.color = new Color(0.035f, 0.045f, 0.055f, 1);
                backdrop.rectTransform.anchorMin = Vector2.zero; backdrop.rectTransform.anchorMax = Vector2.one;
                backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
                var title = Decoration(canvas.transform, "Presentation Title"); title.sprite = UiSprite("Title_Game"); title.preserveAspect = true;
                title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.85f);
                title.rectTransform.sizeDelta = new Vector2(640, 140); title.rectTransform.anchoredPosition = Vector2.zero;
                title.transform.SetSiblingIndex(1);
            }
        }
        private static Image Decoration(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing.GetComponent<Image>();
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>(); image.raycastTarget = false;
            return image;
        }

        private static void SkinEnemies(Scene scene)
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Characters/Shadow/ShadowMonster.controller");
            var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/Shadow/walk_black.png").OfType<Sprite>().First(s => s.name.EndsWith("down_0"));
            foreach (var enemy in All<EnemyBrain>(scene))
            {
                // 巡逻怪物已有独立原画，重新接入通用表现时也保留它的动画资源。
                var visualController = enemy.GetComponent<PatrolRoute>() != null
                    ? AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OwlPatrolArtSetup.ControllerPath) : null;
                var visualSprite = visualController != null
                    ? AssetDatabase.LoadAllAssetsAtPath(OwlPatrolArtSetup.Sheet).OfType<Sprite>().First(s => s.name == "Owl_Down_0") : sprite;
                var renderer = enemy.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault();
                if (renderer == null) continue;
                float height = renderer.sprite != null ? renderer.sprite.bounds.size.y : 1f;
                renderer.sprite = visualSprite; renderer.color = Color.white;
                renderer.transform.localScale *= height / visualSprite.bounds.size.y;
                var animator = GetOrAdd<Animator>(renderer.gameObject); animator.runtimeAnimatorController = visualController != null ? visualController : controller;
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var driver = GetOrAdd<FourDirectionAnimator>(enemy.gameObject);
                GameSet(driver, "_body", enemy.GetComponent<Rigidbody2D>()); GameSet(driver, "_motor", enemy.GetComponent<ActorMotor2D>());
                GameSet(driver, "_animator", animator);
            }
        }
    }
}
