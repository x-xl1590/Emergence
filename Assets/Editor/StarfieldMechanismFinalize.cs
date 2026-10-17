using System;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    public static class StarfieldMechanismFinalize
    {
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("隔离工程专用");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);
            var exploration=scene.GetRootGameObjects().First(g=>g.name=="Exploration_星野机关");var finale=scene.GetRootGameObjects().First(g=>g.name=="Finale_180秒三阶段");
            StarfieldMechanismUpgrade.Set(exploration.GetComponentInChildren<StarfieldCourse>(true),"_retiredOpening",exploration.GetComponentsInChildren<OpeningSuspendedDiamond>(true));
            var shadow=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/Shadow/walk_black.png").OfType<Sprite>().OrderBy(s=>s.name).First();
            var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Characters/Shadow/ShadowMonster.controller");
            StarfieldMechanismUpgrade.Set(finale.GetComponent<StarfieldFinalWaves>(),"_shadowController",controller);
            var appearance=exploration.GetComponentInChildren<Perception.Player.PlayerAppearance>(true);
            var playerData=new SerializedObject(appearance);
            var playerVisual=(SpriteRenderer)playerData.FindProperty("_renderer").objectReferenceValue;
            float playerHeight=playerVisual.sprite.bounds.size.y*playerData.FindProperty("_spriteScale").floatValue*Mathf.Abs(playerVisual.transform.parent.lossyScale.y);
            StarfieldMechanismUpgrade.Set(finale.GetComponent<StarfieldFinalWaves>(),"_playerVisual",playerVisual);
            foreach(var target in exploration.GetComponentsInChildren<StarfieldShadowTarget>(true))
            {
                var image=target.GetComponentInChildren<SpriteRenderer>(true);image.sprite=shadow;image.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Starfield/StarfieldUnlit.mat");image.color=Color.white;image.transform.name="Character Sprite";image.transform.localScale=Vector3.one*playerHeight/Mathf.Max(.01f,shadow.bounds.size.y*Mathf.Abs(image.transform.parent.lossyScale.y));
                var animator=image.gameObject.AddComponent<Animator>();animator.runtimeAnimatorController=controller;target.gameObject.AddComponent<FourDirectionAnimator>().Configure(animator);
            }
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllLines("../starfield-mechanism-dependencies.txt",AssetDatabase.GetDependencies(StarfieldSceneBuilder.ScenePath,true));
            StarfieldMechanismProbe.Run();
        }
    }
}