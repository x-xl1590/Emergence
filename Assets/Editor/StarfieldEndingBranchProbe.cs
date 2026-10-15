using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Perception.Ending;
using Perception.Senses;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    [InitializeOnLoad]
    public static class StarfieldEndingBranchProbe
    {
        static EndingBattle battle;static StarfieldFinalWaves waves;static int step;static double next;static readonly List<string> checks=new List<string>(),errors=new List<string>();
        static StarfieldEndingBranchProbe(){EditorApplication.playModeStateChanged+=State;}
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("仅隔离批处理验收");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);var roots=scene.GetRootGameObjects();roots.First(g=>g.name=="Exploration_星野机关").SetActive(false);var end=roots.First(g=>g.name=="Finale_180秒三阶段");
            var b=end.GetComponentInChildren<EndingBattle>(true);StarfieldMechanismUpgrade.Set(b,"_preparationSeconds",0f);StarfieldMechanismUpgrade.Set(b,"_retryPreparationSeconds",0f);StarfieldMechanismUpgrade.Set(b,"_symbols",null);StarfieldMechanismUpgrade.Set(b,"_deathWait",.01f);
            end.SetActive(true);SessionState.SetBool("EndingBranchProbe",true);EditorApplication.isPlaying=true;
        }
        static void State(PlayModeStateChange s)
        {
            if(!SessionState.GetBool("EndingBranchProbe",false))return;
            if(s==PlayModeStateChange.EnteredPlayMode){step=0;next=EditorApplication.timeSinceStartup+3;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
            if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("EndingBranchProbe",false);EditorApplication.Exit(errors.Count==0?0:1);}
        }
        static void Log(string s,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)errors.Add(s+stack);}
        static void Check(bool good,string text){if(!good)throw new Exception(text);checks.Add("PASS "+text);}
        static void Tick()
        {
            if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;
            try
            {
                switch(step)
                {
                    case 0:battle=Object.FindObjectOfType<EndingBattle>();waves=Object.FindObjectOfType<StarfieldFinalWaves>();Check(battle.CanTakeHits,"isolated finale starts");battle.Health.ProtectFor(10000);StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",30f);break;
                    case 1:Check(waves.EmittedCount==99,"all channels populated before abandonment");battle.Health.TryEndLife();break;
                    case 2:Check(battle.CurrentPhase==EndingBattle.Phase.Choosing,"actual death choice");battle.Abandon(SenseKind.Vision);break;
                    case 3:Check((battle.Retained&SenseKind.Vision)==0&&battle.CanTakeHits,"vision irreversibly relinquished and combat resumed");Check(Object.FindObjectsOfType<StarfieldFinalEnemy>().Length==0&&Object.FindObjectsOfType<EndingProjectile>().All(s=>s.Kind!=SenseKind.Vision),"vision projectiles and both enemies removed");Check(Object.FindObjectsOfType<EndingProjectile>().Any(s=>s.Kind!=SenseKind.Vision),"other channel projectiles survive choice");battle.Health.ProtectFor(10000);StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",30f);break;
                    case 4:Check(Object.FindObjectsOfType<EndingProjectile>().All(s=>s.Kind!=SenseKind.Vision)&&Object.FindObjectsOfType<StarfieldFinalEnemy>().Length==0,"future waves honor abandoned vision");battle.Health.TryEndLife();break;
                    case 5:battle.Abandon(SenseKind.Hearing);break;
                    case 6:Check((battle.Retained&SenseKind.Hearing)==0&&Object.FindObjectsOfType<EndingProjectile>().All(s=>s.Kind!=SenseKind.Hearing),"hearing abandonment removes tracking channel");battle.Health.TryEndLife();break;
                    case 7:battle.Abandon(SenseKind.Touch);break;
                    case 8:Check(battle.Retained==SenseKind.Smell,"only smell retained");battle.Health.TryEndLife();break;
                    case 9:battle.Abandon(SenseKind.Smell);break;
                    case 10:Check(battle.Retained==SenseKind.None&&battle.CurrentPhase==EndingBattle.Phase.EmptyWalk,"all senses abandoned enters no-self walk");Check(Object.FindObjectsOfType<EndingProjectile>().Length==0&&Object.FindObjectsOfType<StarfieldFinalEnemy>().Length==0,"no hazards survive no-self branch");next=EditorApplication.timeSinceStartup+3.5;step++;return;
                    case 11:Check(battle.CurrentPhase==EndingBattle.Phase.Cinematic,"no-self walk reaches existing cinematic");Finish();return;
                }
                step++;next=EditorApplication.timeSinceStartup+.6;
            }
            catch(Exception e){errors.Add(e.ToString());Finish();}
        }
        static void Finish(){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;File.WriteAllLines("../starfield-ending-branches.txt",checks.Concat(errors.Select(e=>"ERROR "+e)));Time.timeScale=1;EditorApplication.isPlaying=false;}
    }
}