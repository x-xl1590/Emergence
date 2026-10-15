using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Perception.Player;
using Perception.World;
using Perception.Starfield.Valdi;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    [InitializeOnLoad]
    public static class StarfieldIceProbe
    {
        private static IEnumerator _test;
        private static double _start;
        private static readonly List<string> _results=new List<string>();
        private static readonly List<string> _errors=new List<string>();
        private static PlayerController _player;
        private static int _maxText;
        static StarfieldIceProbe(){EditorApplication.playModeStateChanged+=State;}
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("Only isolated batch");
            EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);SessionState.SetBool("IceProbe",true);EditorApplication.isPlaying=true;
        }
        public static void Regression()
        {
            SessionState.SetBool("StarfieldChainBranches",true);
            StarfieldMechanismProbe.Run();
        }
        private static void State(PlayModeStateChange state)
        {
            if(!SessionState.GetBool("IceProbe",false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){_start=EditorApplication.timeSinceStartup;_test=Test();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("IceProbe",false);EditorApplication.Exit(SessionState.GetBool("IcePass",false)?0:1);}
        }
        private static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)_errors.Add(m+"\n"+stack);}
        private static void Tick()
        {
            try{if(EditorApplication.timeSinceStartup-_start>160)throw new Exception("Timeout");if(_test.MoveNext())return;}
            catch(Exception e){_errors.Add(e.ToString());}
            EditorApplication.update-=Tick;Application.logMessageReceived-=Log;
            File.WriteAllLines("../starfield-ice-playtest.txt",_results.Concat(new[]{"Max functional characters="+_maxText}).Concat(_errors));
            SessionState.SetBool("IcePass",_errors.Count==0);EditorApplication.isPlaying=false;
        }
        private static void Check(bool good,string name){if(!good)throw new Exception(name);_results.Add("PASS "+name);}
        private static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
        private static void Set(object o,string n,object v)=>o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(o,v);
        private static void Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,args);
        private static void Move(float col,float row){var pos=StarfieldIceUpgrade.Pos(col,row);_player.GetComponent<Rigidbody2D>().position=pos;_player.transform.position=pos;Physics2D.SyncTransforms();}
        private static void Audit(ValdiGame game,string state)
        {
            var text=Get<List<string>>(game,"visibleText");int count=text.Sum(t=>t.Count(c=>!char.IsWhiteSpace(c)));_maxText=Math.Max(_maxText,count);
            Check(count<=20,state+" UI "+count+"/20");
        }
        private static void Shot(ValdiGame game,string name,bool mobile)
        {
            Set(game,"mobileLayout",mobile);Set(game,"referenceSize",new Vector2(1440,mobile?720:900));Call(game,"Rebuild");
            if(mobile)Call(game,"StartLevel",game.CurrentLevelId-1,false);
            var canvas=game.GetComponentInChildren<Canvas>();var camera=Camera.main;
            if(camera==null)camera=Object.FindObjectsOfType<Camera>().First(c=>c.enabled);
            var target=camera.targetTexture;var rt=new RenderTexture(1440,mobile?720:900,24);camera.targetTexture=rt;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();Get<RectTransform>(game,"design").localScale=Vector3.one;Get<RectTransform>(game,"design").anchoredPosition=Vector2.zero;
            Canvas.ForceUpdateCanvases();
            var art=game.GetComponentsInChildren<Perception.Starfield.Valdi.Presentation.VectorGraphic>().First();var mesh=art.canvasRenderer.GetMesh();
            Check(mesh!=null&&mesh.vertexCount>0,name+" vector mesh is populated");
            camera.Render();var prev=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes("../"+name+".png",tex.EncodeToPNG());RenderTexture.active=prev;
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;camera.targetTexture=target;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);Call(game,"FitDesign");
            Audit(game,name);
        }
        private static IEnumerator Test()
        {
            while(EditorApplication.timeSinceStartup-_start<10)yield return null;
            _player=Object.FindObjectsOfType<PlayerController>().First(p=>p.enabled);
            var health=_player.GetComponent<Health>();health.ProtectFor(10000);int hp=health.CurrentHealth;
            var respawn=Object.FindObjectOfType<PlayerRespawn>();var checkpoint=respawn.CurrentRespawnPoint;
            var challenges=Object.FindObjectsOfType<StarfieldIceChallenge>();var first=challenges.Single(c=>c.LevelId==3);var second=challenges.Single(c=>c.LevelId==5);
            var gate=Object.FindObjectsOfType<StarfieldOneWayGate>().Single(g=>g.name=="左路单向门");
            Check(challenges.Length==2&&!gate.IsOpen,"two correct challenge IDs, route initially locked");
            Move(24,34);double until=EditorApplication.timeSinceStartup+.3;while(EditorApplication.timeSinceStartup<until)yield return null;
            Check(!gate.IsOpen,"walking to left gate cannot bypass puzzle 5");
            Move(10,42.6f);while(!first.Running)yield return null;
            var game=Object.FindObjectOfType<ValdiGame>();Check(game.CurrentLevelId==3&&Time.timeScale==0&&!_player.enabled,"real first portal starts level 3 and suspends exploration");
            Shot(game,"starfield-ice-third-help",false);
            Call(game,"Action","close");Call(game,"Action","pause");Audit(game,"pause");Call(game,"Action","select");yield return null;
            Check(!first.Completed&&_player.enabled&&Time.timeScale==1,"cancel restores world without completion");
            Check(Vector2.Distance(_player.transform.position,StarfieldIceUpgrade.Pos(10,44))<.1f,"cancel lands outside entrance");
            until=EditorApplication.timeSinceStartup+1.1;while(EditorApplication.timeSinceStartup<until)yield return null;
            Move(10,42.6f);while(!first.Running)yield return null;game=Object.FindObjectOfType<ValdiGame>();Call(game,"Action","close");Set(game,"moveDuration",.015f);
            Shot(game,"starfield-ice-third-board",false);
            var board=Get<BoardModel>(game,"board");Call(game,"Attempt",GridPos.Up);while(Get<bool>(game,"moving"))yield return null;
            Check(Get<bool>(game,"failed")&&board.Dead,"stepping into void fails exactly as in attached game");
            while(Get<bool>(game,"failed"))yield return null;Check(board.Moves==0&&!board.Dead,"fall resets board without changing exploration");
            foreach(char ch in "LLLLLLDDDDRD") {GridPos.TryDirection(ch,out var direction);Call(game,"Attempt",direction);while(Get<bool>(game,"moving"))yield return null;}
            Check(Get<bool>(game,"failed"),"wrong red-tile route triggers failure");Audit(game,"failure");
            while(Get<bool>(game,"failed"))yield return null;Check(board.Moves==0&&!board.Dead&&!first.Completed,"failure automatically resets only the puzzle");
            foreach(char ch in Get<List<LevelData>>(game,"levels")[2].Solution){GridPos.TryDirection(ch,out var d);Call(game,"Attempt",d);while(Get<bool>(game,"moving"))yield return null;}
            Check(board.Won&&board.Crystals.Count==0,"third board solved through normal movement");Audit(game,"third victory");Call(game,"Action","next");yield return null;
            Check(first.Completed&&!second.Completed&&_player.enabled,"third victory returns and only completes first challenge");
            Check(Vector2.Distance(_player.transform.position,StarfieldIceUpgrade.Pos(18,34))<.1f,"third victory reaches crate area");
            Move(16,34);until=EditorApplication.timeSinceStartup+.3;while(EditorApplication.timeSinceStartup<until)yield return null;
            Check(Vector2.Distance(_player.transform.position,StarfieldIceUpgrade.Pos(10,44))<.15f,"crate-area return pad works");
            Move(10,42.6f);until=EditorApplication.timeSinceStartup+.3;while(EditorApplication.timeSinceStartup<until)yield return null;
            Check(first.Completed&&!first.Running&&Vector2.Distance(_player.transform.position,StarfieldIceUpgrade.Pos(18,34))<.15f,"completed first puzzle is a reusable passage");
            Move(19,42.6f);while(!second.Running)yield return null;game=Object.FindObjectOfType<ValdiGame>();
            Check(game.CurrentLevelId==5&&Get<BoardModel>(game,"board").Shadows.Count==1,"second portal starts level 5 with its shadow");
            Call(game,"Action","close");Set(game,"moveDuration",.015f);Shot(game,"starfield-ice-fifth-mobile",true);
            Get<Dictionary<string,Button>>(game,"buttons")["up"].onClick.Invoke();while(Get<bool>(game,"moving"))yield return null;
            Check(Get<BoardModel>(game,"board").Moves==1,"mobile direction button drives original board");Call(game,"Action","reset");
            Call(game,"HandleTouchSample",41,TouchPhase.Began,new Vector2(600,300),1f,false);
            Call(game,"HandleTouchSample",41,TouchPhase.Ended,new Vector2(600,400),1f,false);while(Get<bool>(game,"moving"))yield return null;
            Check(Get<BoardModel>(game,"board").Moves==1,"mobile upward swipe drives original board");Call(game,"Action","reset");
            Call(game,"Action","help");for(int i=0;i<8;i++){Audit(game,"mobile help "+i);Call(game,"Action","help-next");}
            Call(game,"Action","pause");Audit(game,"mobile pause");Call(game,"Action","resume");
            foreach(char ch in Get<List<LevelData>>(game,"levels")[4].Solution){GridPos.TryDirection(ch,out var d);Call(game,"Attempt",d);while(Get<bool>(game,"moving"))yield return null;}
            Check(Get<BoardModel>(game,"board").Won,"fifth board solved with independent shadow movement");Audit(game,"fifth victory");Call(game,"Action","next");yield return null;
            until=EditorApplication.timeSinceStartup+.3;while(EditorApplication.timeSinceStartup<until)yield return null;
            Check(second.Completed&&gate.IsOpen&&!gate.Barrier.enabled,"fifth victory opens left route gate");
            Check(Object.FindObjectsOfType<StarfieldFinalGate>().All(g=>g.IsOpen),"route completion opens both final doors");
            Check(health.CurrentHealth==hp&&respawn.CurrentRespawnPoint==checkpoint,"health and checkpoint preserved");
            Check(_player.enabled&&Time.timeScale==1&&!AudioListener.pause&&Object.FindObjectOfType<ValdiGame>()==null,"world input/time/audio restored and minigame removed");
            Check(Object.FindObjectOfType<StarfieldIceMemory>().enabled==false,"obsolete fading-ice gameplay disabled");
        }
    }
}
