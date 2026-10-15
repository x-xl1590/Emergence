using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Perception.Starfield;
/// <summary>仅编辑器导航；测试入口仍调用原挑战 Enter，保留引导与返回流程。</summary>
public static class Level05StandaloneMenu
{
 const string ScenePath="Assets/Scenes/Level05_Starfield_Prototype.unity";
 [MenuItem("Perception/第五关/打开独立测试关卡")]
 public static void Open(){if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("先停止 Play，再打开独立第五关。");return;}if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
 [MenuItem("Perception/第五关/Play中测试冰台第三关")]
 public static void Third()=>Enter(3);
 [MenuItem("Perception/第五关/Play中测试冰台第五关")]
 public static void Fifth()=>Enter(5);
 static void Enter(int id){var scene=SceneManager.GetSceneByPath(ScenePath);if(!EditorApplication.isPlaying||!scene.IsValid()||!scene.isLoaded){Debug.LogWarning("打开独立第五关并 Play，出生引导结束后再测试。");return;}var all=scene.GetRootGameObjects();var course=all.SelectMany(g=>g.GetComponentsInChildren<StarfieldCourse>(true)).Single();var challenge=all.SelectMany(g=>g.GetComponentsInChildren<StarfieldIceChallenge>(true)).Single(c=>c.LevelId==id);if(!challenge.Enter(course.Player,course.Player.transform.position))Debug.LogWarning("请先结束到达引导、暂停或当前挑战，再进入冰台测试。");}
}
