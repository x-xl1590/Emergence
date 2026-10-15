using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Perception.Player;
using Perception.World;
using Perception.Senses;
using Perception.AI;
using Perception.Ending;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    [InitializeOnLoad]
    public static class StarfieldMechanismProbe
    {
        static int step;static double next,started;static PlayerController player;static EndingBattle battle;static StarfieldFinalWaves waves;static StarfieldRegion region;
        static int before;static readonly List<string> results=new List<string>(),errors=new List<string>();
        static StarfieldMechanismProbe(){EditorApplication.playModeStateChanged+=State;}
        public static void Run(){if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("仅隔离批处理验收");EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);SessionState.SetBool("MechanismProbe",true);EditorApplication.isPlaying=true;}
        static void State(PlayModeStateChange state)
        {
            if(!SessionState.GetBool("MechanismProbe",false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){step=0;started=EditorApplication.timeSinceStartup;next=started+9;Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("MechanismProbe",false);if(errors.Count==0&&SessionState.GetBool("StarfieldChainBranches",false)){SessionState.SetBool("StarfieldChainBranches",false);EditorApplication.delayCall+=StarfieldEndingBranchProbe.Run;}else EditorApplication.Exit(errors.Count==0?0:1);}
        }
        static void Log(string m,string st,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(m+"\n"+st);}
        static void Check(bool good,string label){if(!good)throw new Exception(label);results.Add("PASS "+label);}
        static T Field<T>(Object o,string name)=>(T)o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(o);
        static GameObject Named(string n)=>Object.FindObjectsOfType<Transform>(true).First(t=>t.name==n).gameObject;
        static void Move(Vector3 pos){player.GetComponent<Rigidbody2D>().position=pos;player.transform.position=pos;Physics2D.SyncTransforms();}
        static void Visit(string name){region=Named(name).GetComponent<StarfieldRegion>();Move(region.transform.position);}
        static void Wait(float seconds){next=EditorApplication.timeSinceStartup+seconds;}
        static void Capture(string name,Vector3 position,float size,int width=1280,int height=720)
        {
            var cam=Object.FindObjectsOfType<Camera>().First(c=>c.enabled);var old=cam.transform.position;float zoom=cam.orthographicSize;var oldTarget=cam.targetTexture;
            var rt=new RenderTexture(width,height,24);cam.targetTexture=rt;cam.transform.position=position;cam.orthographicSize=size;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            var tex=new Texture2D(width,height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes("../"+name+".png",tex.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=oldTarget;cam.transform.position=old;cam.orthographicSize=zoom;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;
            try
            {
                if(EditorApplication.timeSinceStartup-started>160)throw new Exception("Probe timeout");
                switch(step)
                {
                    case 0:
                        player=Object.FindObjectOfType<PlayerController>();Check(player.isActiveAndEnabled,"opening restores input after seven seconds");
                        Check(Named("01_空间触发区").GetComponent<StarfieldRegion>().Completed,"01 actual spawn trigger completed");
                        Check(Object.FindObjectsOfType<StarfieldWeatherEmitter>().Length==9,"nine functioning weather emitters including E1");
                        Check(Object.FindObjectsOfType<EnemyBrain>().Where(e=>e.name.StartsWith("影兽_")).All(e=>!e.enabled),"shadow enemies wait for 06 warning");
                        player.GetComponent<Health>().ProtectFor(10000);Capture("starfield-mechanisms-overview",new Vector3(.375f,-17.625f,-10),28,1440,1600);
                        Visit("02_空间触发区");Wait(4);break;
                    case 1:
                        Check(region.Completed&&player.enabled,"02 camera tour restores input");Check(Object.FindObjectOfType<PlayerRespawn>().CurrentRespawnPoint.name=="C1_重生位置","02 binds C1");Visit("03_空间触发区");Wait(.4f);break;
                    case 2:
                        Check(region.Completed&&Object.FindObjectsOfType<SoundEmitter>().Where(s=>s.name=="A1_声源"||s.name=="A2_声源").All(s=>s.IsLooping),"03 activates both real sound sources");Visit("04_空间触发区");before=player.GetComponent<Health>().CurrentHealth;Wait(2);break;
                    case 3:
                        Check(region.Completed&&!region.GetComponentInChildren<SpriteRenderer>().enabled,"04 false gate dissolves");Check(region.GetComponent<BoxCollider2D>().isTrigger&&player.GetComponent<Health>().CurrentHealth==before,"04 stays passable and harmless");
                        Check(Named("S1_气味").GetComponent<ScentMarker>().PointCount>1&&Named("S2_气味").GetComponent<ScentMarker>().PointCount==1,"S1 path and S2 diffuse point differ");
                        Visit("06_空间触发区");Wait(4.5f);break;
                    case 4:
                        Check(region.Completed&&Object.FindObjectsOfType<EnemyBrain>().Where(e=>e.name.StartsWith("影兽_")).All(e=>e.enabled),"06 activates shadows after warning and grace");
                        Visit("07_空间触发区");Wait(.4f);break;
                    case 5:
                        var bridge=Named("E1_星雨桥_向西").GetComponent<StarfieldWeatherEmitter>();Check(bridge.Harmless&&!bridge.enabled&&bridge.EmittedCount>=7&&bridge.Direction==Vector2.left,"07 previews harmless east-to-west bridge wave");Wait(7);break;
                    case 6:
                        bridge=Named("E1_星雨桥_向西").GetComponent<StarfieldWeatherEmitter>();Check(region.Completed&&!bridge.Harmless&&bridge.enabled,"07 arms bridge after preview and gap");Capture("starfield-mechanisms-bridge",bridge.transform.position+Vector3.left*4+Vector3.back*10,4.2f);
                        Visit("C2_检查点");Wait(.4f);break;
                    case 7:
                        Check(Object.FindObjectOfType<PlayerRespawn>().CurrentRespawnPoint.name=="C2_重生位置","C2 checkpoint works");
                        // The left route is puzzle-gated (covered by StarfieldIceProbe); exercise the independent right route here.
                        var gate=Object.FindObjectsOfType<StarfieldOneWayGate>().First(g=>g.name.StartsWith("右"));Move(gate.transform.position+Vector3.right*.8f);Wait(.4f);break;
                    case 8:
                        Check(Object.FindObjectsOfType<StarfieldFinalGate>().All(g=>g.IsOpen&&!g.Barrier.enabled),"route completion unlocks D1 and D2");Move(Named("09_进入星野180秒终局").transform.position);Wait(.5f);break;
                    case 9:
                        battle=Object.FindObjectOfType<EndingBattle>();waves=Object.FindObjectOfType<StarfieldFinalWaves>();Check(battle!=null&&waves!=null,"09 activates embedded finale");Check(!Named("Exploration_星野机关").activeSelf,"exploration is suspended");Check(Object.FindObjectsOfType<PlayerRespawn>(true).Any(r=>r.CurrentRespawnPoint!=null&&r.CurrentRespawnPoint.name=="C3_重生位置"),"09 commits C3 before finale");Check(battle.StageCount==3&&battle.StageDuration==60&&battle.CurrentPhase==EndingBattle.Phase.Intro,"three 60-second stages and preparation lock");Wait(8.5f);break;
                    case 10:
                        Check(battle.CurrentPhase==EndingBattle.Phase.Fighting,"first preparation finishes");battle.Health.ProtectFor(10000);Check(Mathf.Abs(battle.HalfWidth-11.25f)<.01f&&Mathf.Abs(battle.HalfHeight-7.5f)<.01f,"arena fits spreadsheet bounds");
                        StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",10f);Wait(.3f);break;
                    case 11:
                        Check(waves.InitialCount==30&&waves.EmittedCount==30,"ten-second wave emits exactly thirty");StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",20f);Wait(.3f);break;
                    case 12:
                        Check(waves.TwentyFired&&waves.EmittedCount==65&&Object.FindObjectsOfType<StarfieldHoming>().Length==5,"twenty-second wave adds thirty and five homing");StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",30f);Wait(1.5f);break;
                    case 13:
                        Check(waves.ThirtyFired&&waves.EmittedCount==99&&Object.FindObjectsOfType<StarfieldFinalEnemy>().Length==2,"thirty-second wave adds thirty plus four homing and two enemies");
                        Check(Object.FindObjectsOfType<EndingProjectile>().Select(s=>s.Kind).Distinct().Count()==4,"four sense channels actually present");
                        Capture("starfield-mechanisms-finale",new Vector3(0,0,-10),9);
                        var angel=Object.FindObjectsOfType<StarfieldFinalEnemy>().First(e=>e.name.StartsWith("石像"));player=battle.PlayerBody.GetComponent<PlayerController>();player.enabled=false;battle.PlayerBody.position=angel.transform.position+(Vector3.up*2);player.transform.position=battle.PlayerBody.position;player.GetComponent<ActorMotor2D>().Face(Vector2.down);Wait(.3f);break;
                    case 14:
                        angel=Object.FindObjectsOfType<StarfieldFinalEnemy>().First(e=>e.name.StartsWith("石像"));Check(angel.Watching&&angel.GetComponent<Rigidbody2D>().velocity.sqrMagnitude<.001f,"stone angel stops when gazed at");player.GetComponent<ActorMotor2D>().Face(Vector2.up);Wait(.3f);break;
                    case 15:
                        angel=Object.FindObjectsOfType<StarfieldFinalEnemy>().First(e=>e.name.StartsWith("石像"));Check(!angel.Watching&&angel.GetComponent<Rigidbody2D>().velocity.sqrMagnitude>.01f,"stone angel follows when gaze turns away");
                        var homing=Object.FindObjectsOfType<StarfieldHoming>().First();homing.transform.position=battle.PlayerBody.position+Vector2.right*2.8f;Wait(.3f);break;
                    case 16:
                        Check(Object.FindObjectsOfType<StarfieldHoming>().Any(h=>h.Triggered&&h.TrackingSeconds>0),"homing starts inside three meters");
                        before=Object.FindObjectsOfType<EndingProjectile>().Length;battle.Health.TryEndLife();Wait(.9f);break;
                    case 17:
                        Check(battle.CurrentPhase==EndingBattle.Phase.Choosing,"death opens existing choice menu");Check(Object.FindObjectsOfType<EndingProjectile>().Length==before,"death freezes and preserves all existing projectiles");battle.ContinueAfterDeath();Check(battle.CurrentPhase==EndingBattle.Phase.Intro,"retry starts preparation");Wait(3.4f);break;
                    case 18:
                        Check(battle.CurrentPhase==EndingBattle.Phase.Fighting&&battle.StageElapsed<1f&&battle.ContinueCount==1,"retry resets only current stage after three seconds");
                        battle.Health.ProtectFor(10000);StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",60f);Wait(.3f);break;
                    case 19:
                        Check(battle.Segment==1&&battle.StageElapsed<1,"second stage begins without changing scene");StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",60f);Wait(.3f);break;
                    case 20:
                        Check(battle.Segment==2,"third stage begins");StarfieldMechanismUpgrade.Set(battle,"_stageElapsed",60f);Wait(.5f);break;
                    case 21:
                        Check(battle.CurrentPhase==EndingBattle.Phase.Ascent,"full-sense course completion enters true ending ascent");Check(Object.FindObjectsOfType<StarfieldFinalEnemy>().Length==0,"ending clears pursuing enemies");Finish();return;
                }
                step++;
            }
            catch(Exception e){errors.Add(e.ToString());Finish();}
        }
        static void Finish(){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;File.WriteAllLines("../starfield-mechanism-playtest.txt",results.Concat(errors.Select(e=>"ERROR "+e)));Debug.Log("MECHANISM_PROBE "+results.Count+" checks; "+errors.Count+" errors");Time.timeScale=1;EditorApplication.isPlaying=false;}
    }
}
