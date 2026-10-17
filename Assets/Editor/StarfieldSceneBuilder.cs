using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using Perception.UI;
using Perception.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    /// <summary>仅在隔离工程生成独立场景；源 GameScenes 始终不保存。</summary>
    public static class StarfieldSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Level05_Starfield_Prototype.unity";
        [Serializable] public class Cell { public int row,col,kind; public string mark,fill; }
        [Serializable] public class MapData { public Cell[] cells; }
        static Transform root;
        static Material material;
        static WorldVisualGroup world;
        static PlayerController player;
        static ScreenTextPresenter narration;
        static Vector3 Pos(int col,int row) => new Vector3((col-34)*.75f,(68-row)*.75f,0);
        static GameObject Item(string name,Vector3 pos) { var g=new GameObject(name);g.transform.SetParent(root);g.transform.position=pos;return g; }
        static T Find<T>() where T:Component => Object.FindObjectsOfType<T>(true).First();
        static void Set(Object obj,string field,object value)
        {
            var f=obj.GetType().GetField(field,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance);
            if(f==null) throw new Exception(obj.GetType().Name+"."+field);
            f.SetValue(obj,value); EditorUtility.SetDirty(obj);
        }
        static T Asset<T>(string path) where T:Object { var a=AssetDatabase.LoadAssetAtPath<T>(path);if(a==null)throw new Exception("缺少资源 "+path);return a; }
        static Sprite Sprite(string path)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First();
        static Tilemap MakeMap(string name,Transform parent,int order)
        {
            var g=new GameObject(name,typeof(Tilemap),typeof(TilemapRenderer));g.transform.SetParent(parent,false);
            var r=g.GetComponent<TilemapRenderer>();r.sharedMaterial=material;r.sortingOrder=order;
            string brush=name=="L05_地面"?"StarfieldGround":name=="L05_墙体"?"StarfieldWalls":null;
            if(brush!=null){var selected=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Level05Brush20261017/"+brush+".mat");if(selected!=null)r.sharedMaterial=selected;}
            return g.GetComponent<Tilemap>();
        }
        public static void Build()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/")) throw new Exception("只允许隔离工程批处理。");
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            player=Find<PlayerController>();world=Find<WorldVisualGroup>();
            narration=Object.FindObjectsOfType<ScreenTextPresenter>(true).First(x=>x.name=="Screen Text");
            // 旧内容留在禁用根下，保留玩家、UI 的既有序列化引用，避免误改原场景。
            foreach(var oldMap in world.GetComponentsInChildren<Tilemap>(true)) oldMap.ClearAllTiles();
            foreach(Transform t in world.transform) t.gameObject.SetActive(false);
            foreach(var r in scene.GetRootGameObjects()) if(r.name.StartsWith("40_")||r.name.StartsWith("90_"))r.SetActive(false);
            foreach(var save in Object.FindObjectsOfType<GameSaveController>(true))Object.DestroyImmediate(save);
            foreach(var c in Object.FindObjectsOfType<OpeningTextCues>(true))c.enabled=false;
            foreach(var g in Object.FindObjectsOfType<Transform>(true))
                if(g.name=="Save Slots"||g.name=="Save Confirmation"||g.name=="Save Status") g.gameObject.SetActive(false);
            Set(Find<LevelFlow>(),"_skipOpening",true);
            Set(player.GetComponent<SenseController>(),"_initialUnlocked",SenseKind.All);
            Set(player.GetComponent<SenseController>(),"_initialEnabled",SenseKind.Vision|SenseKind.Touch);
            player.transform.position=Pos(34,68);
            var camera=Find<PlayerCameraFollow>();camera.transform.position=player.transform.position+Vector3.back*10;
            camera.GetComponent<Camera>().orthographicSize=4.2f;
            camera.GetComponent<Camera>().backgroundColor=new Color(.035f,.06f,.12f);
            camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;
            world.transform.position=Vector3.zero;
            root=new GameObject("L05_星野_独立地图").transform;root.SetParent(world.transform,false);
            material=new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            const string matPath="Assets/Data/Starfield/StarfieldUnlit.mat";
            if(File.Exists(matPath))material=Asset<Material>(matPath);else AssetDatabase.CreateAsset(material,matPath);
            var grid=Item("Grid_025",Vector3.one*(-.375f)).AddComponent<Grid>();grid.transform.position=new Vector3(-.375f,-.375f,0);grid.cellSize=new Vector3(.25f,.25f,1);
            var floor=MakeMap("L05_地面",grid.transform,-20);
            var ice=MakeMap("L05_记忆冰台",grid.transform,-19);
            var walls=MakeMap("L05_墙体",grid.transform,-10);
            var collision=MakeMap("L05_碰撞",grid.transform,-100);collision.GetComponent<TilemapRenderer>().enabled=false;
            var solid=ScriptableObject.CreateInstance<Tile>();solid.colliderType=Tile.ColliderType.Grid;
            const string solidPath="Assets/Data/Starfield/Collision.asset";
            if(File.Exists(solidPath))solid=Asset<Tile>(solidPath);else AssetDatabase.CreateAsset(solid,solidPath);
            var grounds=Enumerable.Range(0,16).Select(i=>Asset<Tile>("Assets/Art/Level05StarNight/Tilemap/Tiles/L05_地面_"+i.ToString("00")+".asset")).ToArray();
            var wall=Asset<Tile>("Assets/Art/Level05Editable/Tiles/L05_wall_mF.asset");
            var map=JsonUtility.FromJson<MapData>(File.ReadAllText("Assets/Data/Starfield/Map.json"));
            var index=map.cells.ToDictionary(c=>(c.col,c.row));
            foreach(var c in map.cells)
            {
                bool pit=c.col>=7&&c.col<=25&&c.row>=30&&c.row<=42;
                bool edge=c.kind==0 && new[]{(-1,0),(1,0),(0,-1),(0,1),(-1,-1),(-1,1),(1,-1),(1,1)}.Any(d=>index.TryGetValue((c.col+d.Item1,c.row+d.Item2),out var n)&&n.kind>0);
                for(int x=0;x<3;x++)for(int y=0;y<3;y++)
                {
                    var pos=new Vector3Int((c.col-34)*3+x,(68-c.row)*3+y,0);
                    if(c.kind>0)
                    {
                        int variation=((pos.y%4+4)%4)*4+(pos.x%4+4)%4;
                        var target=c.kind==2?ice:floor;target.SetTile(pos,grounds[variation]);
                        if(c.kind==2){target.SetTileFlags(pos,TileFlags.None);target.SetColor(pos,new Color(.65f,.86f,1f));}
                    }
                    else if(edge&&!pit){collision.SetTile(pos,solid);walls.SetTile(pos,wall);}
                }
            }
            var body=collision.gameObject.AddComponent<Rigidbody2D>();body.bodyType=RigidbodyType2D.Static;
            collision.gameObject.AddComponent<TilemapCollider2D>().usedByComposite=true;
            collision.gameObject.AddComponent<CompositeCollider2D>().geometryType=CompositeCollider2D.GeometryType.Polygons;
            collision.gameObject.layer=LayerMask.NameToLayer("VisionBlocker");
            var respawn=Find<PlayerRespawn>();
            var spawn=Item("SP_出生",Pos(34,68)).transform;Set(respawn,"_respawnPoint",spawn);
            var course=Item("Course_独立试玩",Vector3.zero).AddComponent<StarfieldCourse>();course.Player=player;course.CameraFollow=camera;course.Narration=narration;
            var memory=root.gameObject.AddComponent<StarfieldIceMemory>();memory.Player=player;memory.Floor=floor;memory.Ice=ice;
            memory.Area=new Rect(Pos(7,42)-Vector3.one*.375f,new Vector2(19*.75f,13*.75f));
            Set(Find<ScentTrail>(),"_lifetime",240f);Set(Find<ScentTrail>(),"_capacity",2048);
            var sources=new List<SoundEmitter>();
            foreach(var c in map.cells.Where(x=>!string.IsNullOrEmpty(x.mark)))
            {
                Vector3 position=Pos(c.col,c.row);
                if(c.mark.StartsWith("C")&&c.mark.Length==2)
                {
                    var g=Item(c.mark+"_检查点",position);var t=g.AddComponent<BoxCollider2D>();t.isTrigger=true;t.size=new Vector2(2.2f,1.3f);
                    var dest=Item(c.mark+"_重生位置",position).transform;
                    var checkpoint=g.AddComponent<RespawnPointTrigger>();Set(checkpoint,"_respawn",respawn);Set(checkpoint,"_destination",dest);
                    Mark(g,new Color(.55f,.86f,.86f,.8f),.35f);
                }
                else if(c.mark=="核")
                {
                    var template=Object.FindObjectsOfType<PushableBox>(true).First(b=>b.transform.parent != root && b.transform.position.x > 180f); var box=Object.Instantiate(template.gameObject);box.name="星核箱_"+c.col+"_"+c.row;box.transform.SetParent(root);box.transform.position=position;
                    Set(box.GetComponent<PushableBox>(),"_worldVisuals",world); foreach(var renderer in box.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sharedMaterial=material;
                }
                else if(c.mark=="EN")
                {
                    var enemy=(GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Assets/Prefabs/Enemies/Watcher.prefab"));enemy.name="影兽_"+c.col+"_"+c.row;enemy.transform.SetParent(root);enemy.transform.position=position;
                    Set(enemy.GetComponent<VisionLink>(),"_observer",player.GetComponent<VisionSensor>());
                    var target=enemy.AddComponent<StarfieldShadowTarget>();target.Player=player;target.Observer=player.GetComponent<VisionSensor>();Set(enemy.GetComponent<EnemyBrain>(),"_targetSource",target);
                    Set(enemy.GetComponent<ActorMotor2D>(),"_moveSpeed",.75f);
                }
                else if(c.mark=="S1"||c.mark=="S2")
                {
                    var scent=Item(c.mark+"_气味",position).AddComponent<ScentMarker>();
                    Set(scent,"_hint",c.mark=="S1"?"熟悉的气味，停留在冰面上。":"另一条路上，铁锈的气味渐渐散去。");
                    Set(scent,"_color",c.mark=="S1"?new Color(.6f,.83f,.74f,.5f):new Color(.75f,.4f,.36f,.5f));
                }
                else if(c.mark=="A1"||c.mark=="A2")
                {
                    var sound=Item(c.mark+"_声源",position).AddComponent<SoundEmitter>();Set(sound,"_field",Find<SoundField>());
                    Set(sound,"_library",Asset<Perception.Audio.SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset")); Set(sound,"_cueId",c.mark=="A1"?"EXISTING_NPC_SONG":"FOX_MALE_CHUCKLE_B");
                    var clips=AssetDatabase.FindAssets(c.mark=="A1"?"EXISTING_NPC_SONG t:AudioClip":"FOX_MALE_CHUCKLE t:AudioClip");
                    if(clips.Length>0)Set(sound,"_clip",Asset<AudioClip>(AssetDatabase.GUIDToAssetPath(clips[0])));
                    sources.Add(sound);
                }
                else if(c.mark=="09")
                {
                    var g=Item("09_进入原版180秒终局",position);var trigger=g.AddComponent<BoxCollider2D>();trigger.isTrigger=true;trigger.size=new Vector2(3f,1.3f);
                    var exit=g.AddComponent<StarfieldFinalEntrance>();
                }
                else if(c.mark.StartsWith("E"))Mark(Item(c.mark+"_终局发射位",position),new Color(.7f,.73f,1f,.8f),.3f);
                else if(c.mark=="D1"||c.mark=="D2")Mark(Item(c.mark+"_终局门框",position+Vector3.right*1.1f),new Color(.8f,.7f,.43f,.7f),.3f);
                else if(c.mark.Length==2 && c.mark[0]=='0')
                {
                    var g=Item(c.mark+"_空间触发区",position);g.AddComponent<BoxCollider2D>().isTrigger=true;
                    var cue=g.AddComponent<ScreenTextCue>();Set(cue,"_presenter",narration);
                    Set(cue,"_text",c.mark=="03"?"冰面会记住你的脚步。闭上眼，闻一闻来时的路。":c.mark=="06"?"雨、雪和花瓣沿着星光落下。":c.mark=="02"?"两条路，都通向同一片星野。":"");
                    Set(g.AddComponent<ScreenTextTrigger>(),"_cue",cue);
                }
            }
            course.Sources=sources.ToArray();
            ConfigureMenu(course);
            var leftGate=Gate("左路单向门",25,34,Vector2.right);
            var rightGate=Gate("右路单向门",46,34,Vector2.left);
            foreach(int row in new[]{23,26}) { var g=Item("终局门_"+row,Pos(33,row)+Vector3.right*.375f); var barrier=g.AddComponent<BoxCollider2D>();barrier.size=new Vector2(3f,.18f);var final=g.AddComponent<StarfieldFinalGate>();final.Routes=new[]{leftGate,rightGate};final.Barrier=barrier;final.Image=Mark(g,new Color(.75f,.8f,.95f,.8f),.6f); }
            // Excel 的蓝、紫、黄填充是独立天气机关，不是空白墙格。
            foreach(var c in map.cells.Where(c=>c.fill=="FF00B0F0"||c.fill=="FF7030A0"||c.fill=="FFFFFF00"))
            {
                bool snow=c.fill=="FF7030A0",petal=c.fill=="FFFFFF00";
                var g=Item(petal?"花瓣_1秒":snow?"雪_3.5秒":"雨_2秒",Pos(c.col,c.row));
                var weather=g.AddComponent<StarfieldWeatherEmitter>();weather.Player=player;weather.World=world;
                weather.Prefab=Asset<GameObject>("Assets/Prefabs/World/AmbientProjectile.prefab").GetComponent<AmbientProjectile>();
                weather.Sprite=Sprite("Assets/Art/Level04Rain/Textures/L04_"+(petal?"petal":snow?"snow":"rain")+"_a.png");
                weather.Interval=petal?1f:snow?3.5f:2f;weather.Harmless=petal;
                Mark(g,petal?new Color(1,.85f,.4f):snow?new Color(.7f,.45f,1):new Color(.3f,.8f,1),.3f);
            }
            Set(world,"_renderers",root.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray());
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("保存失败");
            Validate();
            Debug.Log("STARFIELD_BUILD_PASS");
            EditorApplication.Exit(0);
        }
        static SpriteRenderer Mark(GameObject g,Color color,float size)
        {
            var child=new GameObject("Visual",typeof(SpriteRenderer));child.transform.SetParent(g.transform,false);
            var r=child.GetComponent<SpriteRenderer>();r.sprite=Asset<Tile>("Assets/Art/Level05Editable/Tiles/L05_ground_00.asset").sprite;
            r.sharedMaterial=material;r.color=color;r.sortingOrder=5;
            child.transform.localScale=Vector3.one*(size/r.sprite.bounds.size.x);return r;
        }
        static StarfieldOneWayGate Gate(string name,int col,int row,Vector2 direction)
        {
            var g=Item(name,Pos(col,row));var b=g.AddComponent<BoxCollider2D>();b.size=new Vector2(.18f,2.2f);
            var gate=g.AddComponent<StarfieldOneWayGate>();gate.Player=player;gate.Barrier=b;gate.AllowedDirection=direction;gate.Image=Mark(g,new Color(.75f,.8f,.95f,.8f),.7f); return gate;
        }
                static void ConfigureMenu(StarfieldCourse course)
        {
            foreach(var button in Object.FindObjectsOfType<UnityEngine.UI.Button>(true))
                for(int i=button.onClick.GetPersistentEventCount()-1;i>=0;i--)
                {
                    string method=button.onClick.GetPersistentMethodName(i);
                    if(method=="SaveGame") button.gameObject.SetActive(false);
                    if(method=="ReturnToTitle")
                    {
                        UnityEditor.Events.UnityEventTools.RemovePersistentListener(button.onClick,i);
                        UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,course.ReturnToTitle);
                    }
                }
        }
        public static void PolishAndProbe()
        {
            EditorSceneManager.OpenScene(ScenePath);
            ConfigureMenu(Find<StarfieldCourse>());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            StarfieldPlayProbe.Run();
        }
        public static void Validate()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            var missing=all.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if(missing!=0)throw new Exception("缺失脚本 "+missing);
            var map=all.Single(t=>t.name=="L05_星野_独立地图");
            if(map.GetComponentsInChildren<PushableBox>().Length!=2)throw new Exception("箱子数错误");
            if(map.GetComponentsInChildren<RespawnPointTrigger>().Length!=3)throw new Exception("检查点数错误");
            if(map.GetComponentsInChildren<StarfieldShadowTarget>().Length!=5)throw new Exception("影兽数错误");
            if(map.GetComponentsInChildren<StarfieldOneWayGate>().Length!=2)throw new Exception("单向门数错误");
            if(map.GetComponentsInChildren<StarfieldWeatherEmitter>().Length!=8)throw new Exception("天气机关数错误");
            var ending=EditorSceneManager.OpenScene("Assets/Scenes/EndingScene.unity",OpenSceneMode.Additive);
            var battle=ending.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Perception.Ending.EndingBattle>(true)).Single();
            using(var data=new SerializedObject(battle))
            {
                var seconds=data.FindProperty("_segmentSeconds");
                if(seconds.arraySize!=3||Enumerable.Range(0,3).Any(i=>Mathf.Abs(seconds.GetArrayElementAtIndex(i).floatValue-60f)>.01f))throw new Exception("结局非180秒三阶段");
            }
            EditorSceneManager.CloseScene(ending,true);
            File.WriteAllLines("../starfield-dependencies.txt", AssetDatabase.GetDependencies(ScenePath,true));
            File.WriteAllText("../starfield-validation.txt","PASS: scene serialized; no missing scripts; 2 boxes; 3 checkpoints; 5 shadows; 2 one-way gates; 8 weather emitters; existing ending 60+60+60 seconds.\n");
        }
    }
}
