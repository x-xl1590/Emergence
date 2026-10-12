using System;
using System.Linq;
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

namespace Perception.Editor
{
    /// <summary>将原始动画接入主场景的死亡、字幕和视觉流程；重复安装复用同一覆盖层。</summary>
    public static class RespawnEyeOpeningSetup
    {
        public const string ClipPath = "Assets/Art.v4/Eye/open/Eye_Open.anim";
        public const string RootName = "Respawn Eye Opening";

        public static RespawnEyeOpening Install(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || EditorApplication.isPlaying)
                throw new InvalidOperationException("请在已加载场景的编辑状态安装睁眼动画。");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (clip == null) throw new InvalidOperationException("请先导入用户 An_EyeOpen_1.unitypackage。");
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single(item =>
                item.type == typeof(SpriteRenderer) && item.propertyName == "m_Sprite" && item.path == "");
            var frames = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            if (frames.Length != 26 || frames.Any(item => !(item.value is Sprite sprite) ||
                !AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Art.v4/Eye/open/", StringComparison.Ordinal)))
                throw new InvalidOperationException("原睁眼动画的 26 张 Sprite 引用不完整，不能安装空白眼睑。");
            var player = FindOne<PlayerController>(scene);
            var deathText = FindOne<DeathTextRelay>(scene);
            var deathSerialized = new SerializedObject(deathText);
            var presenter = deathSerialized.FindProperty("_presenter").objectReferenceValue as ScreenTextPresenter;
            var respawn = deathSerialized.FindProperty("_respawn").objectReferenceValue as PlayerRespawn;
            if (presenter == null) throw new InvalidOperationException("死亡字幕没有接线。");
            if (respawn == null || new SerializedObject(respawn).FindProperty("_player").objectReferenceValue != player)
                throw new InvalidOperationException("死亡字幕没有指向该玩家的原重生流程。");

            var root = scene.GetRootGameObjects().SingleOrDefault(item => item.name == RootName);
            if (root == null)
            {
                root = new GameObject(RootName, typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, scene);
            }
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = GetOrAdd<Canvas>(root);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32700;
            var scaler = GetOrAdd<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var imageTransform = root.transform.Find("Eye Overlay");
            if (imageTransform == null)
            {
                var imageObject = new GameObject("Eye Overlay", typeof(RectTransform));
                imageObject.transform.SetParent(root.transform, false);
                imageTransform = imageObject.transform;
            }
            imageTransform.gameObject.layer = root.layer;
            var image = GetOrAdd<Image>(imageTransform.gameObject);
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image.color = Color.white;
            image.preserveAspect = false;
            image.useSpriteMesh = false;
            image.raycastTarget = false;
            image.enabled = false;
            image.sprite = null;
            var presentation = GetOrAdd<RespawnEyeOpening>(root);
            var serialized = new SerializedObject(presentation);
            Set(serialized, "_health", player.GetComponent<Health>());
            Set(serialized, "_respawn", respawn);
            Set(serialized, "_senses", player.GetComponent<SenseController>());
            Set(serialized, "_deathText", deathText);
            Set(serialized, "_presenter", presenter);
            Set(serialized, "_eyeImage", image);
            Set(serialized, "_eyeOpenClip", clip);
            var sprites = serialized.FindProperty("_frameSprites");
            var times = serialized.FindProperty("_frameTimes");
            sprites.arraySize = times.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                sprites.GetArrayElementAtIndex(i).objectReferenceValue = frames[i].value;
                times.GetArrayElementAtIndex(i).floatValue = frames[i].time;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presentation);
            EditorSceneManager.MarkSceneDirty(scene);
            return presentation;
        }

        private static T FindOne<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true)).Single();

        private static T GetOrAdd<T>(GameObject target) where T : Component
            => target.TryGetComponent<T>(out var component) ? component : target.AddComponent<T>();

        private static void Set(SerializedObject target, string property, Object value)
        {
            if (value == null) throw new InvalidOperationException("睁眼动画引用为空：" + property);
            target.FindProperty(property).objectReferenceValue = value;
        }
    }
}
