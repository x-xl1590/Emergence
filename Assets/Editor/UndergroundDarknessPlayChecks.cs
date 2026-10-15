using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perception.World;
using Perception.Senses;
using Perception.Player;
using Object=UnityEngine.Object;
namespace Perception.EditorTools
{
 [InitializeOnLoad]
 public static class UndergroundDarknessPlayChecks
 {
  static double next; static int step; static UndergroundDarkness mask; static Transform player; static SenseController senses;
  static UndergroundDarknessPlayChecks(){EditorApplication.playModeStateChanged+=State;}
  public static void Run(){if(!Application.isBatchMode||!Application.dataPath.Contains("Playtest_20261015"))throw new Exception("隔离验证");EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");SessionState.SetBool("UndergroundProbe",true);EditorApplication.isPlaying=true;}
  static void State(PlayModeStateChange s){if(!SessionState.GetBool("UndergroundProbe",false))return;if(s==PlayModeStateChange.EnteredPlayMode){next=EditorApplication.timeSinceStartup+1;step=0;EditorApplication.update+=Tick;}if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("UndergroundProbe",false);EditorApplication.Exit(SessionState.GetBool("UndergroundPass",false)?0:1);}}
  static void Check(bool c,string m){if(!c)throw new Exception(m);File.AppendAllText("../underground-play-validation.txt","PASS "+m+"\n");}
  static void Move(Vector3 p){player.position=p;var r=player.GetComponent<Rigidbody2D>();if(r!=null){r.position=p;r.velocity=Vector2.zero;}}
  static void Tick()
  {
   if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.5;
   try{
    if(step==0){File.WriteAllText("../underground-play-validation.txt","");
     foreach(var b in Object.FindObjectsOfType<MonoBehaviour>(true))if(b.GetType().Namespace=="Perception.Opening"||b.GetType().Name=="LevelFlow")b.enabled=false;
     foreach(var t in Object.FindObjectsOfType<Transform>(true))if(t.name=="World")t.gameObject.SetActive(true);
     Time.timeScale=0;mask=Object.FindObjectsOfType<UndergroundDarkness>(true).Single();var so=new SerializedObject(mask);player=(Transform)so.FindProperty("_player").objectReferenceValue;senses=player.GetComponent<SenseController>();senses.Unlock(SenseKind.Vision);senses.TrySetEnabled(SenseKind.Vision,true);Move(new Vector3(78,64,0));step++;return;}
    if(step==1){Check(mask.IsDark,"PlayMode: active inside after real Awake/LateUpdate");senses.Unlock(SenseKind.Smell);senses.TrySetEnabled(SenseKind.Smell,true);step++;return;}
    if(step==2){var smell=player.GetComponent<SmellPresenter>();Check(smell!=null&&smell.enabled&&senses.IsEnabled(SenseKind.Smell),"PlayMode: smell remains enabled in darkness");senses.TrySetEnabled(SenseKind.Vision,false);step++;return;}
    if(step==3){Check(!mask.IsDark,"PlayMode: vision off clears mask");senses.TrySetEnabled(SenseKind.Vision,true);Move(Vector3.zero);step++;return;}
    if(step==4){Check(!mask.IsDark,"PlayMode: outside teleport clears mask");Move(new Vector3(78,64,0));step++;return;}
    if(step==5){Check(mask.IsDark,"PlayMode: returning inside restores mask");mask.enabled=false;Check(!mask.IsDark,"PlayMode: OnDisable clears mask immediately");mask.enabled=true;step++;return;}
    Check(mask.IsDark,"PlayMode: re-enable reuses mask without duplicate renderers");Check(mask.GetComponentsInChildren<MeshRenderer>().Count(r=>r.name=="Underground vision mask")==1,"PlayMode: single mask instance");SessionState.SetBool("UndergroundPass",true);
   }catch(Exception e){File.AppendAllText("../underground-play-validation.txt",e.ToString());SessionState.SetBool("UndergroundPass",false);}
   Time.timeScale=1;EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
  }
 }
}
