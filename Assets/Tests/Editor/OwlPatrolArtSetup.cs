using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>只替换巡逻怪物的图片与动画；复用原四方向驱动和巡逻预制体。</summary>
    public static class OwlPatrolArtSetup
    {
        public const string Folder = "Assets/Art/Characters/Owl";
        public const string Sheet = Folder + "/owl-walk.png";
        public const string ControllerPath = Folder + "/OwlPatrol.overrideController";
        private const string PrefabPath = "Assets/Prefabs/Enemies/PatrollingWatcher.prefab";
        private const string Shadow = "Assets/Art/Characters/Shadow/";
        private static readonly string[] Directions = { "Down", "Up", "Left", "Right" };

        [MenuItem("Perception/表现接入/巡逻怪物换成猫头鹰")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            var scene = SceneManager.GetSceneByPath(SaveSystemSetup.GameScene);
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("请先打开 GameScenes；工具不会切换或覆盖未保存场景。");
            ImportImages();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
            var controller = MakeController(sprites);
            var routes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PatrolRoute>(true)).ToArray();
            if (routes.Length == 0) throw new InvalidOperationException("当前场景没有巡逻怪物，未更换其他怪物。");
            var records = routes.Select(r => new VisualRecord(r)).ToArray();

            // 旧接线把动画组件作为场景覆盖添加。先撤销重复添加，再由巡逻预制体继承同一套组件。
            // 仅处理目标预制体的实例；保存图片尺度和已有驱动阈值，巡逻点与碰撞不参与迁移。
            foreach (var record in records)
            {
                var outer = PrefabUtility.GetOutermostPrefabInstanceRoot(record.Route);
                if (outer == null || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(outer) != PrefabPath) continue;
                var driver = record.Route.GetComponent<FourDirectionAnimator>();
                var animator = record.Renderer.GetComponent<Animator>();
                if (driver != null && PrefabUtility.IsAddedComponentOverride(driver))
                    PrefabUtility.RevertAddedComponent(driver, InteractionMode.AutomatedAction);
                if (animator != null && PrefabUtility.IsAddedComponentOverride(animator))
                    PrefabUtility.RevertAddedComponent(animator, InteractionMode.AutomatedAction);
            }

            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var route = contents.GetComponentInChildren<PatrolRoute>(true);
                if (route == null) throw new InvalidOperationException("巡逻预制体缺少 PatrolRoute。");
                ApplySkin(route, sprites["Owl_Down_0"], controller, records[0].LocalHeight, .02f, .75f);
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            foreach (var record in records)
            {
                ApplySkin(record.Route, sprites["Owl_Down_0"], controller, record.LocalHeight, record.MinimumSpeed, record.TeleportDistance);
                if (record.Route.transform.position != record.Position) throw new Exception("巡逻逻辑根位置发生变化。");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("OWL_ART_SETUP_PASS：" + routes.Length + " 个场景巡逻怪物及 PatrollingWatcher 预制体已接线，12 帧，5 FPS；原 Watcher 预制体保持独立。");
        }

        public static void BatchInstall()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/Logs/"))
                throw new InvalidOperationException("批处理仅用于隔离验证工程。");
            EditorSceneManager.OpenScene(SaveSystemSetup.GameScene);
            Install();
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) throw new IOException("猫头鹰场景接线保存失败。");
            ValidateAssets();
        }

        private sealed class VisualRecord
        {
            public PatrolRoute Route;
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public float LocalHeight, MinimumSpeed = .02f, TeleportDistance = .75f;
            public VisualRecord(PatrolRoute route)
            {
                Route = route; Position = route.transform.position;
                Renderer = FindRenderer(route);
                LocalHeight = Renderer.sprite.bounds.size.y * Mathf.Abs(Renderer.transform.localScale.y);
                var driver = route.GetComponent<FourDirectionAnimator>();
                if (driver == null) return;
                var data = new SerializedObject(driver);
                MinimumSpeed = data.FindProperty("_minimumMoveSpeed").floatValue;
                TeleportDistance = data.FindProperty("_teleportDistance").floatValue;
            }
        }

        private static SpriteRenderer FindRenderer(PatrolRoute route)
        {
            var driver = route.GetComponent<FourDirectionAnimator>();
            var renderer = driver != null && driver.VisualAnimator != null ? driver.VisualAnimator.GetComponent<SpriteRenderer>() : null;
            if (renderer == null) renderer = route.transform.Find("Body")?.GetComponent<SpriteRenderer>();
            if (renderer == null || renderer.sprite == null) throw new InvalidOperationException("巡逻怪物缺少原 Body 图片：" + route.name);
            return renderer;
        }

        private static void ApplySkin(PatrolRoute route, Sprite sprite, RuntimeAnimatorController controller,
            float height, float minimumSpeed, float teleportDistance)
        {
            var renderer = FindRenderer(route);
            var animator = renderer.GetComponent<Animator>();
            if (animator == null) animator = renderer.gameObject.AddComponent<Animator>();
            var driver = route.GetComponent<FourDirectionAnimator>();
            if (driver == null) driver = route.gameObject.AddComponent<FourDirectionAnimator>();
            Undo.RecordObjects(new Object[] { renderer, renderer.transform, animator, driver }, "巡逻猫头鹰美术接线");
            renderer.sprite = sprite; renderer.color = Color.white;
            float currentHeight = sprite.bounds.size.y * Mathf.Abs(renderer.transform.localScale.y);
            if (Mathf.Abs(currentHeight - height) > .00001f) renderer.transform.localScale *= height / currentHeight;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;
            var data = new SerializedObject(driver);
            data.FindProperty("_animator").objectReferenceValue = animator;
            data.FindProperty("_body").objectReferenceValue = route.GetComponent<Rigidbody2D>();
            data.FindProperty("_motor").objectReferenceValue = route.GetComponent<ActorMotor2D>();
            data.FindProperty("_minimumMoveSpeed").floatValue = minimumSpeed;
            data.FindProperty("_teleportDistance").floatValue = teleportDistance;
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (Object item in new Object[] { renderer, renderer.transform, animator, driver })
            {
                EditorUtility.SetDirty(item);
                if (PrefabUtility.IsPartOfPrefabInstance(item)) PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }

        private static void ImportImages()
        {
            AssetDatabase.ImportAsset(Sheet, ImportAssetOptions.ForceSynchronousImport);
            var reference = AssetDatabase.LoadAllAssetsAtPath(Shadow + "walk_black.png").OfType<Sprite>().First(s => s.name.EndsWith("down_0"));
            var importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            // 让新旧切片拥有相同的世界高度，场景中用户调好的图片缩放可直接沿用。
            importer.spritePixelsPerUnit = 416f / reference.bounds.size.y;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var factories = new SpriteDataProviderFactories(); factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var old = provider.GetSpriteRects().ToDictionary(r => r.name);
            var rects = new List<SpriteRect>();
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 3; column++)
                {
                    string name = "Owl_" + Directions[row] + "_" + column;
                    rects.Add(new SpriteRect { name = name, rect = new Rect(column * 256, (3-row)*416, 256,416),
                        alignment = SpriteAlignment.Center, pivot = new Vector2(.5f,.5f),
                        spriteID = old.TryGetValue(name, out var existing) ? existing.spriteID : GUID.Generate() });
                }
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name,r.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            const string fox = "Assets/Art/Characters/Fox/fox.png";
            AssetDatabase.ImportAsset(fox,ImportAssetOptions.ForceSynchronousImport);
            var foxImporter = (TextureImporter)AssetImporter.GetAtPath(fox);
            foxImporter.textureType = TextureImporterType.Sprite; foxImporter.spriteImportMode = SpriteImportMode.Single;
            foxImporter.alphaIsTransparency = true; foxImporter.mipmapEnabled = false;
            foxImporter.npotScale = TextureImporterNPOTScale.None; foxImporter.spritePixelsPerUnit = 256f;
            foxImporter.textureCompression = TextureImporterCompression.Uncompressed; foxImporter.SaveAndReimport();
        }

        private static AnimatorOverrideController MakeController(Dictionary<string,Sprite> sprites)
        {
            if (!AssetDatabase.IsValidFolder(Folder+"/Animations")) AssetDatabase.CreateFolder(Folder,"Animations");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ControllerPath);
            if (controller == null)
            {
                controller = new AnimatorOverrideController(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Shadow+"ShadowMonster.controller"));
                AssetDatabase.CreateAsset(controller,ControllerPath);
            }
            var overrides = new List<KeyValuePair<AnimationClip,AnimationClip>>();
            foreach (string direction in Directions)
                foreach (string mode in new[] { "Idle", "Walk" })
                {
                    string name = mode+"_"+direction;
                    var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Shadow+"Animations/"+name+".anim");
                    string path = Folder+"/Animations/"+name+".anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (clip == null)
                    {
                        clip = new AnimationClip { name = "Owl_"+name, frameRate=5f };
                        int count = mode == "Walk" ? 4 : 2;
                        var keys = Enumerable.Range(0,count).Select(i => new ObjectReferenceKeyframe {
                            time = mode == "Walk" ? i*.2f : i*.6f,
                            value = sprites["Owl_"+direction+"_"+(mode == "Walk" ? i%3 : 0)] }).ToArray();
                        AnimationUtility.SetObjectReferenceCurve(clip,new EditorCurveBinding { path="",type=typeof(SpriteRenderer),propertyName="m_Sprite" },keys);
                        var settings=AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime=true;
                        AnimationUtility.SetAnimationClipSettings(clip,settings);
                        AssetDatabase.CreateAsset(clip,path);
                    }
                    overrides.Add(new KeyValuePair<AnimationClip,AnimationClip>(source,clip));
                }
            controller.ApplyOverrides(overrides); EditorUtility.SetDirty(controller);
            return controller;
        }

        public static void ValidateAssets()
        {
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ControllerPath);
            if (controller == null || controller.overridesCount != 8) throw new Exception("猫头鹰需要八段方向动画。");
            var pairs=new List<KeyValuePair<AnimationClip,AnimationClip>>(); controller.GetOverrides(pairs);
            foreach(var pair in pairs)
            {
                if(pair.Value == null) throw new Exception("遗漏动画替换："+pair.Key.name);
                var bindings=AnimationUtility.GetObjectReferenceCurveBindings(pair.Value);
                if(bindings.Length!=1 || AnimationUtility.GetCurveBindings(pair.Value).Length!=0) throw new Exception("动画只能改 Sprite。");
                foreach(var key in AnimationUtility.GetObjectReferenceCurve(pair.Value,bindings[0]))
                    if(AssetDatabase.GetAssetPath(key.value)!=Sheet) throw new Exception("动画仍含黑影帧。");
            }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var route=prefab.GetComponentInChildren<PatrolRoute>(true);
            if(route.GetComponents<FourDirectionAnimator>().Length!=1 || route.GetComponent<FourDirectionAnimator>().VisualAnimator.runtimeAnimatorController!=controller)
                throw new Exception("预制体动画驱动重复或引用错误。");
            foreach(var item in Object.FindObjectsOfType<PatrolRoute>(true))
                if(item.gameObject.scene.path==SaveSystemSetup.GameScene && (item.GetComponents<FourDirectionAnimator>().Length!=1 || item.GetComponent<FourDirectionAnimator>().VisualAnimator.runtimeAnimatorController!=controller))
                    throw new Exception("场景巡逻动画接线错误："+item.name);
            Debug.Log("OWL_ART_ASSETS_PASS：12 帧切片、8 个纯 Sprite 动画与场景/预制体驱动唯一性通过。");
        }
    }
}
