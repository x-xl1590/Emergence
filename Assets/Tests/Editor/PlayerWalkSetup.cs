using System;
using System.IO;
using System.Linq;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class PlayerWalkSetup
    {
        public const string Folder = "Assets/Art/PlayerAnimation";
        public const string Sheet = Folder + "/PlayerWalk.png";
        public const string Controller = Folder + "/PlayerWalk.controller";
        private static readonly string[] Directions = { "Down", "Up", "Left", "Right" };

        [MenuItem("Perception/人物/接入四方向行走动画")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出 Play。");
            if (!EditorSceneManager.SaveOpenScenes()) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != SaveSystemSetup.GameScene)
                EditorSceneManager.OpenScene(SaveSystemSetup.GameScene);
            var player = Object.FindObjectOfType<PlayerController>(true);
            var appearance = player.GetComponent<PlayerAppearance>();
            var serialized = new SerializedObject(appearance);
            var oldSprite = serialized.FindProperty("_visionSprite").objectReferenceValue as Sprite;
            if (oldSprite == null) throw new InvalidOperationException("需要当前人物图片作为尺寸基准。");
            float oldHeight = oldSprite.bounds.size.y;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "PlayerAnimation");
            if (!File.Exists(Sheet)) File.Copy("Assets/Art/人物行走/walk.png", Sheet);
            AssetDatabase.ImportAsset(Sheet, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 1408f / oldHeight;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(rect => rect.name);
            var frames = new SpriteRect[16];
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                    frames[row * 4 + col] = new SpriteRect
                    {
                        name = Directions[row] + "_" + col,
                        rect = new Rect(col * 1024, (3 - row) * 1408, 1024, 1408),
                        alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f),
                        spriteID = existing.TryGetValue(Directions[row] + "_" + col, out var previous) ? previous.spriteID : GUID.Generate()
                    };
            provider.SetSpriteRects(frames);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                frames.Select(frame => new SpriteNameFileIdPair(frame.name, frame.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
                controller.AddParameter("Direction", AnimatorControllerParameterType.Int);
                controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
                var machine = controller.layers[0].stateMachine;
                for (int direction = 0; direction < 4; direction++)
                {
                    for (int moving = 0; moving <= 1; moving++)
                    {
                        string stateName = (moving == 1 ? "Walk" : "Idle") + Directions[direction];
                        var clip = new AnimationClip { name = stateName, frameRate = 5 };
                        var keys = new ObjectReferenceKeyframe[moving == 1 ? 5 : 2];
                        for (int frame = 0; frame < keys.Length; frame++)
                            keys[frame] = new ObjectReferenceKeyframe { time = frame * 0.2f, value = sprites[Directions[direction] + "_" + (moving == 1 ? frame % 4 : 0)] };
                        AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
                        var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true;
                        AnimationUtility.SetAnimationClipSettings(clip, settings);
                        AssetDatabase.CreateAsset(clip, Folder + "/" + stateName + ".anim");
                        var state = machine.AddState(stateName, new Vector3(direction * 230, moving * 110, 0));
                        state.motion = clip; state.writeDefaultValues = false;
                        var transition = machine.AddAnyStateTransition(state);
                        transition.hasExitTime = false; transition.duration = 0; transition.canTransitionToSelf = false;
                        transition.AddCondition(AnimatorConditionMode.Equals, direction, "Direction");
                        transition.AddCondition(moving == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, "Walking");
                        if (direction == 0 && moving == 0) machine.defaultState = state;
                    }
                }
            }
            var child = player.transform.Find("Character Sprite");
            if (child == null) { child = new GameObject("Character Sprite").transform; child.SetParent(player.transform, false); }
            var renderer = child.GetComponent<SpriteRenderer>(); if (renderer == null) renderer = child.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprites["Down_0"];
            renderer.sortingOrder = 12;
            var material = serialized.FindProperty("_spriteMaterial").objectReferenceValue as Material;
            if (material != null) renderer.sharedMaterial = material;
            float scale = serialized.FindProperty("_spriteScale").floatValue;
            child.localScale = Vector3.one * scale;
            child.localPosition = serialized.FindProperty("_spriteOffset").vector2Value;
            var animator = child.GetComponent<Animator>(); if (animator == null) animator = child.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            serialized.FindProperty("_renderer").objectReferenceValue = renderer;
            serialized.FindProperty("_visionSprite").objectReferenceValue = sprites["Down_0"];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var driver = player.GetComponent<PlayerWalkAnimator>(); if (driver == null) driver = player.gameObject.AddComponent<PlayerWalkAnimator>();
            var driverData = new SerializedObject(driver);
            driverData.FindProperty("_motor").objectReferenceValue = player.GetComponent<ActorMotor2D>();
            driverData.FindProperty("_respawn").objectReferenceValue = Object.FindObjectOfType<PlayerRespawn>(true);
            driverData.FindProperty("_animator").objectReferenceValue = animator; driverData.ApplyModifiedPropertiesWithoutUndo();
            if (Mathf.Abs(renderer.sprite.bounds.size.y - oldHeight) > 0.001f) throw new Exception("角色图片尺寸校验失败。");
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player.gameObject;
            Debug.Log("PLAYER_WALK_SETUP_PASS：16 帧、8 个动画状态与主场景已接入；保持图片高度 " + oldHeight * scale + "，碰撞箱未改。");
        }
    }
}
