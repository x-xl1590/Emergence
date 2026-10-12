using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.Flow;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Level05.Editor
{
    // 固定同一相机、同一窗口设置采样；不改工程质量、输入或物理设置。
    [InitializeOnLoad]
    public static class Level05Performance
    {
        const string Key = "Level05Perf.";
        const string Path5 = "Assets/Scenes/Game/50_Level05_StarNight.unity";
        [Serializable] class Setup { public SceneSetup[] scenes; }
        [Serializable] class Results
        {
            public string scope = "Unity Editor, fixed number-room camera, 120 frames; not a standalone build benchmark";
            public long sceneBytes;
            public float warmReloadSeconds, medianFrameMs, p95FrameMs, medianBatches, medianSetPass, medianDrawCalls;
            public int frames;
        }
        static readonly List<float> frames = new List<float>(), batches = new List<float>(), passes = new List<float>(), draws = new List<float>();
        static int lastFrame = -1;
        static Level05Performance() { EditorApplication.update += Update; }
        static T[] All<T>() where T:Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
        static T One<T>() where T:Component => All<T>().Single();
        static void Need(bool value,string text) { if(!value) throw new InvalidOperationException(text); }
        static void Stage(string stage) { SessionState.SetString(Key+"stage",stage); SessionState.SetFloat(Key+"deadline",(float)EditorApplication.timeSinceStartup+90); }
        public static void Begin(string output)
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"已有 Play 会话");
            for(int i=0;i<SceneManager.sceneCount;i++) Need(!SceneManager.GetSceneAt(i).isDirty,"存在未保存场景");
            Directory.CreateDirectory(output);
            SessionState.SetString(Key+"output",output);
            SessionState.SetString(Key+"setup",JsonUtility.ToJson(new Setup {scenes=EditorSceneManager.GetSceneManagerSetup()}));
            SessionState.SetBool(Key+"background",Application.runInBackground);
            EditorSceneManager.OpenScene(Path5,OpenSceneMode.Single);
            Stage("Enter"); EditorApplication.isPaused=false; EditorApplication.EnterPlaymode();
        }
        static bool IsFifth => SceneManager.GetActiveScene().path==Path5 && All<PlayerController>().Length==1 && One<PlayerSceneJumpTester>().IsReady;
        static void Update()
        {
            string stage=SessionState.GetString(Key+"stage",""); if(stage=="" || EditorApplication.isCompiling) return;
            try
            {
                if(stage=="Stop")
                {
                    if(EditorApplication.isPlayingOrWillChangePlaymode) return;
                    EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(SessionState.GetString(Key+"setup","")).scenes);
                    SessionState.SetString(Key+"stage",""); return;
                }
                Need(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"deadline",0),"性能采样超时 "+stage);
                if(stage=="Enter")
                {
                    if(!EditorApplication.isPlaying || !IsFifth) return;
                    Application.runInBackground=true;
                    SessionState.SetFloat(Key+"ready",Time.time+1); Stage("Initial"); return;
                }
                if(stage=="Initial")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0)) return;
                    var tester=One<PlayerSceneJumpTester>(); var so=new SerializedObject(tester);
                    so.FindProperty("_preservePlayerState").boolValue=false; so.ApplyModifiedPropertiesWithoutUndo();
                    SessionState.SetFloat(Key+"reload",(float)EditorApplication.timeSinceStartup);
                    SessionState.SetInt(Key+"oldScene",SceneManager.GetActiveScene().handle);
                    Stage("Reload"); tester.ReloadCurrentScene(); return;
                }
                if(stage=="Reload")
                {
                    if(!IsFifth || SceneManager.GetActiveScene().handle==SessionState.GetInt(Key+"oldScene",0)) return;
                    SessionState.SetFloat(Key+"loadSeconds",(float)EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"reload",0));
                    One<PlayerController>().enabled=false; One<PlayerController>().GetComponent<ActorMotor2D>().Stop();
                    One<PlayerCameraFollow>().enabled=false;
                    var wall=All<Tilemap>().Single(t=>t.name=="Walls (1)");
                    Vector3 p=wall.CellToWorld(new Vector3Int(760,-54,0)); p.z=-10; Camera.main.transform.position=p; Camera.main.orthographicSize=5.5f;
                    SessionState.SetFloat(Key+"ready",Time.time+2); frames.Clear();batches.Clear();passes.Clear();draws.Clear(); Stage("Warm");return;
                }
                if(stage=="Warm")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0)) return; Stage("Sample");return;
                }
                if(stage=="Sample")
                {
                    if(Time.frameCount==lastFrame) return; lastFrame=Time.frameCount;
                    frames.Add(Time.unscaledDeltaTime*1000); batches.Add(UnityStats.batches);passes.Add(UnityStats.setPassCalls);draws.Add(UnityStats.drawCalls);
                    if(frames.Count<120) return;
                    var result=new Results {sceneBytes=new FileInfo(Path5).Length,warmReloadSeconds=SessionState.GetFloat(Key+"loadSeconds",0),frames=frames.Count,
                        medianFrameMs=Percentile(frames,.5f),p95FrameMs=Percentile(frames,.95f),medianBatches=Percentile(batches,.5f),medianSetPass=Percentile(passes,.5f),medianDrawCalls=Percentile(draws,.5f)};
                    File.WriteAllText(System.IO.Path.Combine(SessionState.GetString(Key+"output",""),"Performance.json"),JsonUtility.ToJson(result,true));
                    Capture("Room_VisionOn_SmellOff");
                    // 测试数据仅在 Play 中记录短轨迹，证明其由嗅觉开关控制；不在地图预置完整数字提示。
                    var trail=One<ScentTrail>(); var wall=All<Tilemap>().Single(t=>t.name=="Walls (1)");
                    Vector2 a=wall.CellToWorld(new Vector3Int(747,-45,0));
                    for(int i=0;i<36;i++) trail.Record(a+Vector2.right*(i*.035f)+Vector2.down*.14f,Vector2.right);
                    One<SenseController>().TrySetEnabled(SenseKind.Smell,true);
                    SessionState.SetFloat(Key+"ready",Time.time+1);Stage("Smell");return;
                }
                if(stage=="Smell")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0)) return;
                    var ps=One<PlayerController>().transform.Find("Scent Smoke").GetComponent<ParticleSystem>();
                    Need(ps.particleCount>0 && ps.GetComponent<ParticleSystemRenderer>().enabled,"嗅觉开启未显示记录轨迹");
                    Capture("Room_VisionOn_SmellOn");One<SenseController>().TrySetEnabled(SenseKind.Vision,false);
                    SessionState.SetFloat(Key+"ready",Time.time+.6f); Stage("BlindSmell");return;
                }
                if(stage=="BlindSmell")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0)) return;
                    Capture("Room_VisionOff_SmellOn");One<SenseController>().TrySetEnabled(SenseKind.Smell,false);
                    SessionState.SetFloat(Key+"ready",Time.time+.6f); Stage("BothOff");return;
                }
                if(stage=="BothOff")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0)) return;
                    Need(!One<PlayerController>().transform.Find("Scent Smoke").GetComponent<ParticleSystemRenderer>().enabled,"关闭嗅觉仍有轨迹残留");
                    Capture("Room_BothOff");
                    if(All<Level05HiddenNumberFeedback>().Length==0){Finish(null);return;}
                    var wall=All<Tilemap>().Single(t=>t.name=="Walls (1)");var player=One<PlayerController>();
                    var body=player.GetComponent<Rigidbody2D>();Vector3 point=wall.GetCellCenterWorld(new Vector3Int(746,-44,0));
                    body.position=point;player.transform.position=point;body.velocity=Vector2.zero;Physics2D.SyncTransforms();
                    player.GetComponent<ActorMotor2D>().BeginMoving(Vector2.right);
                    SessionState.SetFloat(Key+"ready",Time.fixedTime+.4f);Stage("NumberContact");return;
                }
                if(stage=="NumberContact")
                {
                    if(Time.fixedTime<SessionState.GetFloat(Key+"ready",0))return;
                    One<PlayerController>().GetComponent<ActorMotor2D>().Stop();
                    Need(One<Level05HiddenNumberFeedback>().IsNumberContact,"未实际接触数字隐形墙");
                    var line=(LineRenderer)new SerializedObject(One<Level05HiddenNumberFeedback>()).FindProperty("_contactLine").objectReferenceValue;
                    Need(!line.enabled,"数字碰撞金线泄露答案");
                    File.WriteAllText(System.IO.Path.Combine(SessionState.GetString(Key+"output",""),"NumberContact_PASS.txt"),"PASS actual physics contact with invisible digit, collision retained, contact gold suppressed; smell off.");
                    One<SenseController>().TrySetEnabled(SenseKind.Vision,true);
                    var wall=All<Tilemap>().Single(t=>t.name=="Walls (1)");var point=wall.CellToWorld(new Vector3Int(790,12,0));point.z=-10;
                    Camera.main.transform.position=point;Camera.main.orthographicSize=2;
                    SessionState.SetFloat(Key+"ready",Time.time+.2f);Stage("FxA");return;
                }
                if(stage=="FxA")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0))return;
                    Capture("StarDust_FrameA");CaptureStars("StarDust_IsolatedA");SessionState.SetFloat(Key+"ready",Time.time+1.4f);Stage("FxB");return;
                }
                if(stage=="FxB")
                {
                    if(Time.time<SessionState.GetFloat(Key+"ready",0))return;
                    Capture("StarDust_FrameB");CaptureStars("StarDust_IsolatedB");Finish(null);
                }
            }
            catch(Exception e) {Finish(e.ToString());}
        }
        static void CaptureStars(string name)
        {
            var renderers=All<Renderer>();var states=renderers.Select(r=>r.forceRenderingOff).ToArray();Color background=Camera.main.backgroundColor;
            try{for(int i=0;i<renderers.Length;i++)renderers[i].forceRenderingOff=renderers[i].name!="Level05StarDust";Camera.main.backgroundColor=Color.black;Capture(name);}
            finally{for(int i=0;i<renderers.Length;i++)renderers[i].forceRenderingOff=states[i];Camera.main.backgroundColor=background;}
        }
        static float Percentile(List<float> values,float fraction) {var a=values.OrderBy(v=>v).ToArray();return a[Mathf.Min(a.Length-1,(int)(a.Length*fraction))];}
        static void Capture(string name)
        {
            var cam=Camera.main;var rt=new RenderTexture(1600,1000,24);var previous=RenderTexture.active;var target=cam.targetTexture;
            rt.Create();try {cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();File.WriteAllBytes(System.IO.Path.Combine(SessionState.GetString(Key+"output",""),name+".png"),texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);}
            finally {cam.targetTexture=target;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
        }
        static void Finish(string error)
        {
            File.WriteAllText(System.IO.Path.Combine(SessionState.GetString(Key+"output",""),error==null?"profile_PASS.txt":"profile_ERROR.txt"),error??"PASS benchmark and four vision/smell combinations; injected trail only in temporary Play session.");
            Application.runInBackground=SessionState.GetBool(Key+"background",false);Stage("Stop");EditorApplication.ExitPlaymode();
        }
    }
}
