using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Perception.Flow;
using Perception.Player;

namespace Perception.Level05.Editor
{
    // 仅编辑器临时采样，不随游戏发布，不保存运行时对象。
    [InitializeOnLoad]
    public static class Level05EntryDiagnostics
    {
        const string Key="Level05Entry.";
        const string Fifth="Assets/Scenes/Game/50_Level05_StarNight.unity";
        const string Output="C:/Users/hecai65647/Desktop/5人聚光灯/output/Level05Polish";
        [Serializable] class Setup { public SceneSetup[] scenes; }
        static Level05EntryDiagnostics(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string stage=SessionState.GetString(Key+"stage","");
            try
            {
                if(stage=="")
                {
                    if(!File.Exists("Level05Entry.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;
                    for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new Exception("Unsaved scene");
                    SessionState.SetBool(Key+"additive",File.ReadAllText("Level05Entry.request").Trim()=="additive"); File.Delete("Level05Entry.request");
                    SessionState.SetString(Key+"setup",JsonUtility.ToJson(new Setup{scenes=EditorSceneManager.GetSceneManagerSetup()}));
                    EditorSceneManager.OpenScene("Assets/Scenes/Game/30_Level03_UndergroundRain.unity");
                    var scene=SceneManager.GetActiveScene();
                    var text=new StringBuilder();
                    foreach(var c in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Component>(true)))
                        if(c!=null&&(c is Perception.AI.EnemyBrain||c is Perception.World.PasswordTerminal||c is Perception.World.DualPlateCharge||c is Perception.World.Door))
                            text.AppendLine(c.GetType().Name+" "+c.name+" "+c.transform.position+"\n"+EditorJsonUtility.ToJson(c));
                    File.WriteAllText(Output+"/Inventory.txt",text.ToString());
                    SessionState.SetString(Key+"stage","enter");EditorApplication.EnterPlaymode();return;
                }
                if(stage=="enter")
                {
                    if(!EditorApplication.isPlaying||UnityEngine.Object.FindObjectOfType<PlayerSceneJumpTester>()==null)return;
                    Application.runInBackground=true;
                    ProfilerDriver.ClearAllFrames();ProfilerDriver.enabled=true;
                    SessionState.SetFloat(Key+"at",(float)EditorApplication.timeSinceStartup+2);
                    SessionState.SetString(Key+"stage","reload");return;
                }
                if(stage=="reload")
                {
                    if(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"at",0))return;
                    SessionState.SetInt(Key+"first",ProfilerDriver.lastFrameIndex);
                    GameSessionState.Capture(UnityEngine.Object.FindObjectOfType<Perception.Senses.SenseController>(),UnityEngine.Object.FindObjectOfType<Perception.World.Health>()); if(SessionState.GetBool(Key+"additive",false)) Level05EntryTransition.Begin(); else UnityEngine.Object.FindObjectOfType<SceneFlowController>().LoadScene(GameSceneId.Level05StarNight);
                    SessionState.SetFloat(Key+"at",(float)EditorApplication.timeSinceStartup+2);
                    SessionState.SetString(Key+"stage","capture");return;
                }
                if(stage=="capture")
                {
                    if(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"at",0))return;
                    ProfilerDriver.enabled=false;
                    var text=new StringBuilder();
                    for(int f=Math.Max(ProfilerDriver.firstFrameIndex,SessionState.GetInt(Key+"first",0));f<=ProfilerDriver.lastFrameIndex;f++)
                    using(var data=ProfilerDriver.GetRawFrameDataView(f,0))
                    {
                        if(!data.valid)continue;
                        for(int s=0;s<data.sampleCount;s++)
                        {
                            float ms=data.GetSampleTimeMs(s);
                            if(ms>2)text.AppendLine(f+"\t"+ms.ToString("F3")+"\t"+data.GetSampleName(s));
                        }
                    }
                    File.WriteAllText(Output+(SessionState.GetBool(Key+"additive",false)?"/AdditiveSamples.tsv":"/ThirdEntrySamples.tsv"),text.ToString());
                    SessionState.SetString(Key+"stage","stop");EditorApplication.ExitPlaymode();return;
                }
                if(stage=="stop"&&!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(SessionState.GetString(Key+"setup","")).scenes);
                    SessionState.SetString(Key+"stage","");File.WriteAllText(Output+"/Entry_DONE.txt","Captured CPU samples across real fifth scene reload.");
                }
            }
            catch(Exception e){File.WriteAllText(Output+"/Entry_ERROR.txt",e.ToString());SessionState.SetString(Key+"stage","");ProfilerDriver.enabled=false;}
        }
    }
}


