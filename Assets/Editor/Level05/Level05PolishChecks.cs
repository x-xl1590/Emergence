using System;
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

namespace Perception.Level05.Editor
{
    [InitializeOnLoad]
    public static class Level05PolishChecks
    {
        const string Key="Level05PolishTest.";
        const string Output="C:/Users/hecai65647/Desktop/5人聚光灯/output/Level05Polish";
        [Serializable] class Setup{public SceneSetup[] scenes;}
        static Level05PolishChecks(){EditorApplication.update+=Tick;}
        static T[] All<T>()where T:Component=>SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
        static T One<T>()where T:Component=>All<T>().Single();
        static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Log(string message)=>File.AppendAllText(Output+"/GameplayChecks.txt",DateTime.Now+" "+message+"\n");
        static void Stage(string value,float seconds=0){SessionState.SetString(Key+"stage",value);SessionState.SetFloat(Key+"at",(float)EditorApplication.timeSinceStartup+seconds);SessionState.SetFloat(Key+"deadline",(float)EditorApplication.timeSinceStartup+90);}
        static void Move(Transform t,Vector2 point){var body=t.GetComponent<Rigidbody2D>();if(body!=null){body.position=point;body.velocity=Vector2.zero;}t.position=new Vector3(point.x,point.y,t.position.z);Physics2D.SyncTransforms();}
        static void UnlockPassword(){var p=One<PasswordTerminal>();string code=new SerializedObject(p).FindProperty("_password").stringValue;for(int i=0;i<4;i++)p.StepDigit(i,code[i]-'0'-p.GetDigit(i));Need(p.TryUnlock(),"正确密码未解锁");}
        static void Capture(string name,Vector3 position,float size)
        {
            var camera=Camera.main;One<PlayerCameraFollow>().enabled=false;camera.transform.position=new Vector3(position.x,position.y,-10);camera.orthographicSize=size;
            var rt=new RenderTexture(1280,800,24);var old=RenderTexture.active;var target=camera.targetTexture;rt.Create();
            try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Output+"/"+name+".png",image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{camera.targetTexture=target;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
        }
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string stage=SessionState.GetString(Key+"stage","");
            try
            {
                if(stage=="")
                {
                    if(!File.Exists("Level05PolishChecks.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;
                    File.Delete("Level05PolishChecks.request");for(int i=0;i<SceneManager.sceneCount;i++)Need(!SceneManager.GetSceneAt(i).isDirty,"存在未保存场景");
                    SessionState.SetString(Key+"setup",JsonUtility.ToJson(new Setup{scenes=EditorSceneManager.GetSceneManagerSetup()}));
                    EditorSceneManager.OpenScene(GameSceneCatalog.GetPath(GameSceneId.Level03UndergroundRain));Stage("enter");EditorApplication.EnterPlaymode();return;
                }
                if(stage=="stop")
                {
                    if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                    EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(SessionState.GetString(Key+"setup","")).scenes);SessionState.SetString(Key+"stage","");return;
                }
                Need(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"deadline",0),"测试超时 "+stage);
                if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"at",0))return;
                if(stage=="enter")
                {
                    if(All<PlayerSceneJumpTester>().Length!=1||!One<PlayerSceneJumpTester>().IsReady)return;
                    Application.runInBackground=true; One<SenseController>().TrySetEnabled(SenseKind.Vision,false); GameSessionState.Capture(One<SenseController>(),One<Health>()); Level05EntryTransition.Begin();Stage("transfer",.5f);return;
                }
                if(stage=="transfer") { if(Level05EntryTransition.IsRunning)return; Need(SceneManager.sceneCount==1 && One<SceneFlowController>().SceneId==GameSceneId.Level05StarNight && All<PlayerController>().Length==1,"分阶段加载未收敛为单场景单玩家"); Need(!One<SenseController>().IsEnabled(SenseKind.Vision),"携带关闭的视觉状态丢失"); Log("PASS staged third-to-fifth: exactly one scene/player/flow, preserved Vision-off snapshot."); One<Health>().TryApplyDamage(One<Health>().CurrentHealth); Stage("death",2);return; } if(stage=="death") {Need(!One<Health>().IsDead && Vector2.Distance(One<PlayerController>().transform.position,new Vector2(191.9f,-2.5f))<.1f,"分阶段加载后死亡重生异常");Log("PASS actual lethal damage and respawn after staged entry.");One<SenseController>().TrySetEnabled(SenseKind.Vision,true);Stage("eyes",.5f);return;} if(stage=="eyes") {if(!One<SenseController>().IsEnabled(SenseKind.Vision))return; Stage("locked",.5f);return;} if(stage=="locked")
                {
                    Need(!One<Level05CompletionGate>().IsReady&&!One<SceneExit>().GetComponent<BoxCollider2D>().enabled,"初始出口未锁定");
                    Need(All<Level05EnemyFloat>().Length==4,"石天使数量错误");Need(!One<PasswordTerminal>().TryUnlock(),"错误密码解锁");
                    Move(One<PlayerController>().transform,One<Level05CompletionGate>().transform.position);Stage("lockedOverlap",.2f);return;
                }
                if(stage=="lockedOverlap")
                {
                    Need(SceneManager.GetActiveScene().path==GameSceneCatalog.GetPath(GameSceneId.Level05StarNight),"未完成机关就进入结局");
                    UnlockPassword();Stage("passwordOnly",.1f);return;
                }
                if(stage=="passwordOnly")
                {
                    Need(!One<Level05CompletionGate>().IsReady&&!One<SceneExit>().GetComponent<BoxCollider2D>().enabled,"只有密码就解锁出口");Log("PASS wrong password, neither complete, and password-only all block actual exit overlap.");
                    Capture("Gate_PasswordOnly",One<Level05CompletionGate>().transform.position,2);
                    // 第二轮以蓄力先完成，验证 AND 条件的另一半；只重载第五关，不保存 Play 修改。
                    One<PlayerSceneJumpTester>().ReloadCurrentScene();Stage("reload",1);return;
                }
                if(stage=="reload")
                {
                    if(All<PlayerSceneJumpTester>().Length!=1||!One<PlayerSceneJumpTester>().IsReady)return;
                    Need(!One<PasswordTerminal>().IsUnlocked,"重进未清空机关状态");
                    var charge=One<DualPlateCharge>();var so=new SerializedObject(charge);
                    var plates=new[]{(PressurePlate)so.FindProperty("_plateA").objectReferenceValue,(PressurePlate)so.FindProperty("_plateB").objectReferenceValue};
                    var boxes=All<PushableBox>();Need(boxes.Length>=2,"缺少原箱子");
                    for(int i=0;i<2;i++)Move(boxes[i].transform,plates[i].GetComponent<BoxCollider2D>().bounds.center);
                    var senses=One<SenseController>();senses.Unlock(SenseKind.Touch);senses.TrySetEnabled(SenseKind.Touch,true);
                    Move(One<PlayerController>().transform,charge.GetComponent<BoxCollider2D>().bounds.center);Stage("charge",6);return;
                }
                if(stage=="charge")
                {
                    Need(One<DualPlateCharge>().IsCompleted,"真实双箱压板+触觉未完成蓄力");Need(!One<Level05CompletionGate>().IsReady,"只蓄力就解锁出口");
                    Log("PASS two original boxes physically press original plates; player Touch charges original mechanism; charge-only exit stays locked.");
                    UnlockPassword();Stage("ready",.2f);return;
                }
                if(stage=="ready")
                {
                    Need(One<Level05CompletionGate>().IsReady&&One<SceneExit>().GetComponent<BoxCollider2D>().enabled,"双完成未开放出口");
                    Capture("Gate_Ready",One<Level05CompletionGate>().transform.position,2);
                    Need(One<SenseController>().IsEnabled(SenseKind.Vision) && All<Level05EnemyFloat>().All(v=>v.GetComponent<SpriteRenderer>().enabled),"开启视觉时石天使不可见"); Capture("StoneAngels",new Vector3(204.3f,81,0),2.0f);
                    One<SenseController>().TrySetEnabled(SenseKind.Vision,false);
                    Need(All<Level05EnemyFloat>().All(v=>!v.GetComponent<SpriteRenderer>().enabled),"关视觉仍显示石天使");
                    One<SenseController>().TrySetEnabled(SenseKind.Vision,true);
                    Log("PASS both completed; stone angel visibility follows original VisionLink.");
                    Move(One<PlayerController>().transform,One<Level05CompletionGate>().transform.position);Stage("ending",.5f);return;
                }
                if(stage=="ending")
                {
                    if(SceneManager.GetActiveScene().path!=GameSceneCatalog.GetPath(GameSceneId.Ending))return;
                    Need(All<SceneFlowController>().Length==1,"结局流程对象数量异常");Log("PASS actual player overlap -> SceneExit -> SceneFlowController -> 60_Ending. Ending presentation remains existing skeleton.");
                    File.WriteAllText(Output+"/Gameplay_PASS.txt","PASS actual mechanisms, both order conditions, enemy vision visibility, physical ending trigger.");Stage("stop");EditorApplication.ExitPlaymode();
                }
            }
            catch(Exception e){File.WriteAllText(Output+"/Gameplay_ERROR.txt",stage+"\n"+e);Stage("stop");if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();}
        }
    }
}


