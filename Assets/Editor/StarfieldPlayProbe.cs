using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    [InitializeOnLoad]
    public static class StarfieldPlayProbe
    {
        static int step;
        static float next;
        static readonly List<string> results=new List<string>();
        static readonly List<string> errors=new List<string>();
        static PlayerController player;
        static PlayerRespawn respawn;
        static StarfieldOneWayGate gate;
        static StarfieldIceMemory ice;
        static StarfieldPlayProbe(){EditorApplication.playModeStateChanged+=State;}
        public static void Run()
        {
            if(!Application.isBatchMode)throw new Exception("仅后台测试");
            EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);
            SessionState.SetBool("StarfieldProbe",true);
            EditorApplication.isPlaying=true;
        }
        static void State(PlayModeStateChange state)
        {
            if(!SessionState.GetBool("StarfieldProbe",false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {step=0;next=Time.time+3;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
            if(state==PlayModeStateChange.EnteredEditMode)
            {SessionState.SetBool("StarfieldProbe",false);EditorApplication.Exit(errors.Count==0?0:1);}
        }
        static void Log(string message,string stack,LogType type)
        {if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert) errors.Add(message+"\n"+stack);}
        static void Check(bool condition,string label){if(!condition)throw new Exception(label);results.Add("PASS "+label);}
        static Vector3 Pos(int col,int row)=>new Vector3((col-34)*.75f,(68-row)*.75f,0);
        static void Move(Vector3 p){player.GetComponent<Rigidbody2D>().position=p;player.transform.position=p;Physics2D.SyncTransforms();}
        static void Capture(string name,Vector3 position,float size,int width=1280,int height=720)
        {
            var cam=Object.FindObjectsOfType<Camera>().First(c=>c.enabled);var old=cam.transform.position;float zoom=cam.orthographicSize;var oldtarget=cam.targetTexture;
            var rt=new RenderTexture(width,height,24);cam.targetTexture=rt;cam.transform.position=position;cam.orthographicSize=size;cam.Render();
            var previous=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
            File.WriteAllBytes("../"+name+".png",texture.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=oldtarget;cam.transform.position=old;cam.orthographicSize=zoom;Object.DestroyImmediate(texture);rt.Release();Object.DestroyImmediate(rt);
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying||Time.time<next)return;
            try
            {
                if(step==0)
                {
                    player=Object.FindObjectOfType<PlayerController>();respawn=Object.FindObjectOfType<PlayerRespawn>();
                    Check(player!=null&&player.isActiveAndEnabled,"player input active");
                    Check(player.GetComponent<SenseController>().Unlocked==SenseKind.All,"four senses unlocked");
                    Check(Object.FindObjectOfType<WorldVisualGroup>().IsVisible,"world visible");
                    Check(Vector2.Distance(player.transform.position,Pos(34,68))<.2f,"spawn correct");
                    Check(Object.FindObjectsOfType<StarfieldFinalGate>().All(g=>!g.IsOpen&&g.Barrier.enabled),"final gates locked before completing a route");
                    var pause=Object.FindObjectOfType<Perception.UI.PauseMenuController>();pause.Open();Check(pause.IsOpen&&Time.timeScale==0f,"pause works");pause.Resume();Check(Time.timeScale>0f,"resume works");
                    Capture("starfield-spawn",player.transform.position+Vector3.back*10,4.2f);
                    Capture("starfield-overview",new Vector3(0,24,-10),28,1440,1600);
                    Capture("starfield-ice",Pos(16,37)+Vector3.back*10,6);
                    var checkpoint=GameObject.Find("C1_重生位置").transform;
                    Check(respawn.TrySetRespawnPoint(player,checkpoint),"checkpoint accepted");Check(respawn.TryRetry(),"retry accepted");next=Time.time+2;
                }
                else if(step==1)
                {
                    Check(!player.GetComponent<Health>().IsDead&&Vector2.Distance(player.transform.position,Pos(34,56))<.2f,"retry returns to C1");
                    var senses=player.GetComponent<SenseController>();Check(senses.Enabled==SenseKind.None,"retry closes senses");senses.TrySetEnabled(SenseKind.Vision,true);senses.TrySetEnabled(SenseKind.Touch,true);
                    gate=Object.FindObjectsOfType<StarfieldOneWayGate>().First(x=>x.name.StartsWith("左"));Move(gate.transform.position+Vector3.right*.8f);next=Time.time+.3f;
                }
                else if(step==2)
                {Check(!gate.IsOpen&&gate.Barrier.enabled,"one-way gate blocks reverse side");Move(gate.transform.position-Vector3.right*.8f);next=Time.time+.3f;}
                else if(step==3)
                {
                    Check(gate.IsOpen&&!gate.Barrier.enabled,"one-way gate opens from route side");
                    Check(Object.FindObjectsOfType<StarfieldFinalGate>().All(g=>g.IsOpen&&!g.Barrier.enabled),"one route unlocks both final gates");
                    ice=Object.FindObjectOfType<StarfieldIceMemory>();Move(Pos(7,36));next=Time.time+3;
                }
                else if(step==4)
                {
                    Check(!player.GetComponent<Health>().IsDead,"ice supports player after fading");
                    Check(ice.Ice.GetColor(ice.Ice.WorldToCell(Pos(7,36))).a<.1f,"walked ice fades");
                    Check(Object.FindObjectOfType<ScentTrail>().Samples.Count>0,"scent trail retained");
                    Move(Pos(8,38));next=Time.time+2;
                }
                else if(step==5)
                {
                    Check(!player.GetComponent<Health>().IsDead&&Vector2.Distance(player.transform.position,Pos(34,56))<.3f,"ice gap respawns at checkpoint");
                    var senses=player.GetComponent<SenseController>();senses.TrySetEnabled(SenseKind.Vision,true);
                    foreach(var brain in Object.FindObjectsOfType<Perception.AI.EnemyBrain>())brain.gameObject.SetActive(false);
                    var weather=Object.FindObjectOfType<StarfieldWeatherEmitter>();Move(Pos(56,37));next=Time.time+4;
                }
                else if(step==6)
                {
                    Check(Object.FindObjectsOfType<AmbientProjectile>().Length>0,"weather emits projectiles");
                    Capture("starfield-weather",player.transform.position+Vector3.back*10,4.2f);
                    Move(Pos(33,21));next=Time.time+3;
                }
                else if(step==7)
                {
                    Check(SceneManager.GetActiveScene().path=="Assets/Scenes/EndingScene.unity","entrance loads existing ending");
                    Check(Object.FindObjectOfType<Perception.Ending.EndingBattle>()!=null,"existing ending battle active");
                    Check(errors.Count==0,"no runtime errors");Finish();return;
                }
                step++;
            }
            catch(Exception e){errors.Add(e.ToString());Finish();}
        }
        static void Finish()
        {
            EditorApplication.update-=Tick;Application.logMessageReceived-=Log;
            File.WriteAllLines("../starfield-playtest.txt",results.Concat(errors.Select(x=>"FAIL "+x)));
            EditorApplication.isPlaying=false;
        }
    }
}
