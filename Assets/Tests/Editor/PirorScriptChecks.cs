#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Perception.UI;
using Perception.World;
using Perception.Ending;
using Perception.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>正式剧本回归：交错死因、菜单重复打开、原文及序列化场景接线。</summary>
    public static class PirorScriptChecks
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static int _failures;
        private static void Check(bool ok,string name)
        { Report.AppendLine((ok ? "PASS " : "FAIL ")+name); if(!ok)_failures++; }
        private static string Out => Environment.GetCommandLineArgs().SkipWhile(x=>x!="-playtestOutput").Skip(1).First();
        public static void Run()
        {
            try
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                // 死亡字幕恢复为当前检查点配置；真实 Died/字幕回归使用 DeathTextRestorePlayChecks。
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Watcher.prefab");
                Check(new SerializedObject(prefab.GetComponent<ContactAttack>()).FindProperty("_damageSource").intValue==2,"Watcher prefab explicitly tags Shadow");
                foreach(string path in new[]{"Assets/Scenes/GameScenes.unity","Assets/Scenes/EndingScene.unity","Assets/Scenes/Level05_Starfield_Prototype.unity"})
                {
                    EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
                    Check(Object.FindObjectsOfType<Health>(true).Any(h=>h.MaxHealth==5),path+" preserves five health");
                    foreach(var hint in Object.FindObjectsOfType<RespawnHint>(true))
                    {
                        ulong id=GlobalObjectId.GetGlobalObjectIdSlow(hint).targetObjectId;
                        string expected=null;
                        switch(id)
                        {
                            case 4753608UL: expected="当你看见时，你也将被看见"; break;
                            case 363961003UL: expected="黑暗中有不能被直视的威胁，一旦移开视线，它便会苏醒"; break;
                            case 819465818UL: expected="这并非正确的道路，风雪吞没一切，灰色的雪覆盖了你的整个身躯。"; break;
                            case 1280853455UL: case 1803080278UL: expected="仔细思考，或许应该只依靠听觉"; break;
                            case 521232175UL: case 1557322337UL: expected=""; break;
                        }
                        if(expected!=null)Check(hint.DeathText==expected,path+" restored checkpoint quote "+id);
                    }
                    foreach(var relay in Object.FindObjectsOfType<DeathTextRelay>(true))
                    {
                        var so=new SerializedObject(relay);
                        Check(so.FindProperty("_health").objectReferenceValue!=null&&so.FindProperty("_presenter").objectReferenceValue!=null,path+" death presenter wired");
                    }
                    foreach(var view in Object.FindObjectsOfType<EndingView>(true))
                    {
                        var so=new SerializedObject(view);
                        Check(so.FindProperty("_partialDescription").stringValue=="你迷失在布满夜色的海洋，等待她下一次的召唤",path+" partial ending original");
                        Check(so.FindProperty("_noneDescription").stringValue=="你迷失在布满夜色的海洋，等待她下一次的召唤",path+" none ending original");
                        var partial = view.PlayEnding(EndingBattle.Outcome.Partial, Perception.Senses.SenseKind.Vision);
                        partial.MoveNext(); partial.MoveNext();
                        string queuedText=(string)partial.Current.GetType().GetField("text",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(partial.Current);
                        Check(queuedText=="你迷失在布满夜色的海洋，等待她下一次的召唤",path+" partial ending does not play birth narration");
                    }
                    foreach(var npc in Object.FindObjectsOfType<SingingNpc>(true))
                    {
                        if(!path.Contains("GameScenes"))continue;
                        Check(npc.LineCount>0,path+" NPC nonempty "+npc.name);
                        for(int i=0;i<npc.LineCount;i++)Report.AppendLine("NPC "+npc.name+" "+npc.GetLine(i));
                    }
                }
                Check(PlayerSettings.productName=="piror","Product name piror");
                var build=EditorBuildSettings.scenes.Where(s=>s.enabled).ToArray();
                Check(build.Length==3&&build[0].path.EndsWith("Start Scene.unity")&&build[1].path.EndsWith("GameScenes.unity")&&build[2].path.EndsWith("EndingScene.unity"),"Original three-scene game flow preserved");
            }
            catch(Exception error){_failures++;Report.AppendLine(error.ToString());Debug.LogException(error);}
            finally
            {
                Directory.CreateDirectory(Out);File.WriteAllText(Path.Combine(Out,"script-checks.txt"),Report+"Failures: "+_failures+"\n");
                EditorApplication.Exit(_failures==0?0:1);
            }
        }
    }
}
#endif
