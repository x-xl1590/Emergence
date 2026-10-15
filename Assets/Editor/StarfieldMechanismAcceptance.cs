using System;
using System.IO;
using System.Linq;
using Perception.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Perception.Starfield.EditorTools
{
    public static class StarfieldMechanismAcceptance
    {
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("隔离工程专用");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);var roots=scene.GetRootGameObjects();var end=roots.First(g=>g.name=="Finale_180秒三阶段");var explore=roots.First(g=>g.name=="Exploration_星野机关");
            var entrance=explore.GetComponentInChildren<StarfieldFinalEntrance>(true);StarfieldMechanismUpgrade.Set(entrance,"_respawn",explore.GetComponentInChildren<PlayerRespawn>(true));StarfieldMechanismUpgrade.Set(entrance,"_checkpoint",explore.GetComponentsInChildren<Transform>(true).First(t=>t.name=="C3_重生位置"));
            var visible=end.GetComponent<StarfieldMechanismVisual>();
            var renderers=end.GetComponentsInChildren<Renderer>(true).Where(r=>{var t=r.transform;while(t.parent!=end.transform&&t.parent!=null)t=t.parent;return t.name.StartsWith("Arena_")||t.name.StartsWith("战斗封门_")||t.name.StartsWith("EX_")||t.name.EndsWith("_实际发射器");}).ToArray();
            StarfieldMechanismUpgrade.Set(visible,"_world",renderers);StarfieldMechanismUpgrade.Set(visible,"_on",AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Level05StarNight/Props/L05_plate_on.png").OfType<Sprite>().First());StarfieldMechanismUpgrade.Set(visible,"_off",AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Level05StarNight/Props/L05_plate_off.png").OfType<Sprite>().First());
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllLines("../starfield-mechanism-dependencies.txt",AssetDatabase.GetDependencies(StarfieldSceneBuilder.ScenePath,true));
            SessionState.SetBool("StarfieldChainBranches",true);StarfieldMechanismProbe.Run();
        }
    }
}