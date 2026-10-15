using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace Perception.EditorTests {
[InitializeOnLoad] public static class TilemapEditingAssist {
 const string Dir="Logs/TilemapEditing";
 static TilemapEditingAssist(){EditorApplication.update+=Poll;}
 static Tilemap[] Maps()=>SceneManager.GetSceneByPath("Assets/Scenes/GameScenes.unity").GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Tilemap>(true)).ToArray();
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Dir+"/apply.request"))return;File.Delete(Dir+"/apply.request");try{Clean();TilemapPaintPanel.Open();}catch(Exception e){File.WriteAllText(Dir+"/error.txt",e.ToString());Debug.LogException(e);}}
 [MenuItem("Perception/瓦片/选中图层作为笔刷目标")]
 public static void Target(){var g=Selection.activeGameObject;if(g&&g.scene.IsValid()&&g.GetComponent<Tilemap>())GridPaintingState.scenePaintTarget=g;}
 static bool Same(Tilemap a,Tilemap b){if(a.transform.localToWorldMatrix!=b.transform.localToWorldMatrix||a.cellBounds!=b.cellBounds||a.color!=b.color||a.tileAnchor!=b.tileAnchor||a.orientation!=b.orientation||a.orientationMatrix!=b.orientationMatrix||a.animationFrameRate!=b.animationFrameRate||a.gameObject.activeSelf!=b.gameObject.activeSelf)return false;var ar=a.GetComponent<TilemapRenderer>();var br=b.GetComponent<TilemapRenderer>();if(!ar||!br||ar.enabled!=br.enabled||ar.sortingLayerID!=br.sortingLayerID||ar.sortingOrder!=br.sortingOrder||!ar.sharedMaterials.SequenceEqual(br.sharedMaterials))return false;foreach(var p in a.cellBounds.allPositionsWithin)if(a.GetTile(p)!=b.GetTile(p)||a.GetColor(p)!=b.GetColor(p)||a.GetTransformMatrix(p)!=b.GetTransformMatrix(p)||a.GetTileFlags(p)!=b.GetTileFlags(p))return false;return true;}
 [MenuItem("Perception/瓦片/清理安全空层与完全重叠副本")]
 public static void Clean(){if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请停止 Play");Directory.CreateDirectory(Dir);var maps=Maps();var scene=maps.First().gameObject.scene;var components=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Component>(true)).Where(c=>c).ToArray();var remove=new System.Collections.Generic.List<Tilemap>();var report=new StringBuilder();foreach(var m in maps){bool pure=m.transform.childCount==0&&m.GetComponents<Component>().All(c=>c is Transform||c is Tilemap||c is TilemapRenderer)&&!m.GetComponentInParent<Animator>()&&!PrefabUtility.IsPartOfPrefabInstance(m);bool empty=m.GetUsedTilesCount()==0;var original=maps.FirstOrDefault(a=>a!=m&&m.name==a.name+" (1)");bool duplicate=original&&Same(m,original);report.AppendLine(m.name+" empty="+empty+" exactDuplicate="+duplicate+" position="+m.transform.position);if(!pure||(!empty&&!duplicate))continue;bool referenced=false;foreach(var c in components){if(c.gameObject==m.gameObject||c is Transform)continue;using(var so=new SerializedObject(c)){var p=so.GetIterator();while(p.Next(true)){if(p.propertyType!=SerializedPropertyType.ObjectReference)continue;var o=p.objectReferenceValue;if(o!=m.gameObject&&!(o is Component co&&co.gameObject==m.gameObject))continue;if(c.GetType().Name=="WorldVisualGroup"&&p.propertyPath.StartsWith("_renderers.Array.data["))continue;referenced=true;report.AppendLine("KEEP reference "+c.name+"/"+p.propertyPath);}}}if(!referenced)remove.Add(m);}
 if(remove.Count>0){string backup=Dir+"/GameScenes-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity";if(!EditorSceneManager.SaveScene(scene,backup,true))throw new IOException("备份失败");var kept=components.Where(c=>!remove.Any(m=>m.gameObject==c.gameObject)).ToArray();var snapshots=kept.ToDictionary(c=>c,c=>EditorJsonUtility.ToJson(c));Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("清理无用途瓦片层");try{foreach(var c in kept.Where(c=>c.GetType().Name=="WorldVisualGroup")){using(var so=new SerializedObject(c)){var p=so.FindProperty("_renderers");if(p==null)continue;for(int i=p.arraySize-1;i>=0;i--){var r=p.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;if(r&&remove.Any(m=>m.gameObject==r.gameObject)){p.GetArrayElementAtIndex(i).objectReferenceValue=null;p.DeleteArrayElementAtIndex(i);}}so.ApplyModifiedProperties();snapshots[c]=EditorJsonUtility.ToJson(c);}}foreach(var m in remove){report.AppendLine("REMOVED "+m.name);Undo.DestroyObjectImmediate(m.gameObject);}foreach(var pair in snapshots)if(!pair.Key||EditorJsonUtility.ToJson(pair.Key)!=pair.Value)throw new Exception("保留组件意外改变："+pair.Key);EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("保存失败");Undo.CollapseUndoOperations(group);report.AppendLine("Backup="+backup+"; retained component serialization unchanged");}catch{Undo.RevertAllDownToGroup(group);throw;}}
 report.AppendLine("RESULT "+maps.Length+" -> "+(maps.Length-remove.Count));File.WriteAllText(Dir+"/result.txt",report.ToString());}
}
public class TilemapPaintPanel:EditorWindow {
 int level;Vector2 scroll;
 [MenuItem("Perception/瓦片/按关卡绘制")]
 public static void Open(){GetWindow<TilemapPaintPanel>("关卡瓦片").Show();}
 void OnGUI(){level=GUILayout.Toolbar(level,new[]{"一","二","三","四","五"});EditorGUILayout.HelpBox("点击图层即设为笔刷目标。地面可能被草地、树冠等上层遮住。",MessageType.Info);var target=GridPaintingState.scenePaintTarget;EditorGUILayout.LabelField("正在绘制",target?target.name:"未选择");scroll=EditorGUILayout.BeginScrollView(scroll);var maps=Resources.FindObjectsOfTypeAll<Tilemap>().Where(m=>m.gameObject.scene.path=="Assets/Scenes/GameScenes.unity"&&m.name.StartsWith("L0"+(level+1)+"_")).OrderByDescending(m=>m.GetComponent<TilemapRenderer>()?m.GetComponent<TilemapRenderer>().sortingOrder:0);using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){foreach(var m in maps){if(GUILayout.Button(m.name+(target==m.gameObject?"  ← 当前":""),GUILayout.Height(28))){Selection.activeGameObject=m.gameObject;GridPaintingState.scenePaintTarget=m.gameObject;EditorGUIUtility.PingObject(m.gameObject);}}}EditorGUILayout.EndScrollView();EditorGUILayout.HelpBox("美术层不改变碰撞。碰撞墙保留独立编辑。",MessageType.None);}
 void OnSelectionChange(){Repaint();}
}
}
