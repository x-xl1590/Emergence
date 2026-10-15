using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.World;
using Perception.Senses;
using Perception.UI;
using Perception.AI;
using Perception.Ending;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    public static class StarfieldMechanismUpgrade
    {
        static readonly Vector3 Shift=new Vector3(.375f,-41.625f,0);
        static Transform map;static Material material;static PlayerController player;static PlayerRespawn respawn;
        static ScreenTextPresenter text;static PlayerCameraFollow follow;static Canvas[] hud;
        public static void Set(Object o,string name,object value){var f=o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);if(f==null)throw new Exception(o.GetType()+"."+name);f.SetValue(o,value);EditorUtility.SetDirty(o);}
        static T Get<T>(Transform root) where T:Component=>root.GetComponentsInChildren<T>(true).First();
        static Transform Named(Transform root,string name)=>root.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
        static Sprite Sprite(string path)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First();
        static Vector3 Pos(int col,int row)=>new Vector3((col-34)*.75f,(68-row)*.75f,0);
        static GameObject Item(string name,Vector3 pos){var g=new GameObject(name);g.transform.SetParent(map);g.transform.position=pos;return g;}
        static SpriteRenderer Art(GameObject g,string asset,float width,float height=0)
        {
            var r=g.GetComponentInChildren<SpriteRenderer>(true);if(r==null){var visual=new GameObject("Visual");visual.transform.SetParent(g.transform,false);r=visual.AddComponent<SpriteRenderer>();}
            r.sprite=Sprite("Assets/Art/Level05StarNight/Props/"+asset+".png");r.sharedMaterial=material;r.sortingOrder=5;r.color=Color.white;
            r.transform.localScale=new Vector3(width/r.sprite.bounds.size.x,(height>0?height:width*r.sprite.bounds.size.y/r.sprite.bounds.size.x)/r.sprite.bounds.size.y,1);return r;
        }
        static StarfieldRegion Region(GameObject g,StarfieldRegion.Action action,float seconds=3)
        {
            foreach(var c in g.GetComponents<ScreenTextTrigger>())Object.DestroyImmediate(c);
            foreach(var c in g.GetComponents<ScreenTextCue>())Object.DestroyImmediate(c);
            var trigger=g.GetComponent<BoxCollider2D>();if(trigger==null)trigger=g.AddComponent<BoxCollider2D>();trigger.isTrigger=true;trigger.size=new Vector2(2.1f,1.4f);
            var r=g.AddComponent<StarfieldRegion>();Set(r,"_action",action);Set(r,"_player",player);Set(r,"_text",text);Set(r,"_respawn",respawn);Set(r,"_follow",follow);Set(r,"_hud",hud);Set(r,"_seconds",seconds);
            Set(r,"_sources",Array.Empty<SoundEmitter>());Set(r,"_enemies",Array.Empty<EnemyBrain>());Set(r,"_lookTargets",Array.Empty<Transform>());return r;
        }
        public static void Build()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("仅隔离工程可构建");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);
            if(scene.GetRootGameObjects().Any(g=>g.name=="Exploration_星野机关"))throw new Exception("已升级，勿重复位移");
            map=Object.FindObjectsOfType<Transform>(true).First(t=>t.name=="L05_星野_独立地图");
            player=Object.FindObjectsOfType<PlayerController>(true).First();respawn=Object.FindObjectsOfType<PlayerRespawn>(true).First();follow=Object.FindObjectsOfType<PlayerCameraFollow>(true).First();
            text=Object.FindObjectsOfType<ScreenTextPresenter>(true).First(t=>t.name=="Screen Text");hud=Object.FindObjectsOfType<Canvas>(true).Where(c=>!text.transform.IsChildOf(c.transform)).ToArray();
            material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Starfield/StarfieldUnlit.mat");
            var world=map.GetComponentInParent<WorldVisualGroup>();var sources=map.GetComponentsInChildren<SoundEmitter>(true);Get<StarfieldCourse>(map).Sources=Array.Empty<SoundEmitter>();
            var enemies=map.GetComponentsInChildren<EnemyBrain>(true);foreach(var e in enemies)e.enabled=false;
            foreach(var checkpoint in map.GetComponentsInChildren<RespawnPointTrigger>(true))
            {
                var r=Art(checkpoint.gameObject,"L05_plate_off",.7f);var v=checkpoint.gameObject.AddComponent<StarfieldMechanismVisual>();Set(v,"_image",r);Set(v,"_respawn",respawn);Set(v,"_destination",Named(map,checkpoint.name.Substring(0,2)+"_重生位置"));Set(v,"_off",r.sprite);Set(v,"_on",Sprite("Assets/Art/Level05StarNight/Props/L05_plate_on.png"));
            }
            foreach(var gate in map.GetComponentsInChildren<StarfieldOneWayGate>(true)){gate.Image=Art(gate.gameObject,"L05_gate_closed",.35f,2.2f);}
            foreach(var gate in map.GetComponentsInChildren<StarfieldFinalGate>(true)){gate.Image=Art(gate.gameObject,"L05_gate_closed",3f,.55f);}
            foreach(var weather in map.GetComponentsInChildren<StarfieldWeatherEmitter>(true)){var r=Art(weather.gameObject,"L05_console_blank",.65f);var v=weather.gameObject.AddComponent<StarfieldMechanismVisual>();Set(v,"_image",r);Set(v,"_emitter",weather);}
            var bridgeObject=Named(map,"E1_终局发射位").gameObject;bridgeObject.name="E1_星雨桥_向西";
            var bridge=bridgeObject.AddComponent<StarfieldWeatherEmitter>();bridge.Player=player;bridge.World=world;bridge.Prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/AmbientProjectile.prefab").GetComponent<AmbientProjectile>();bridge.Sprite=Sprite("Assets/Art/Level04Rain/Textures/L04_rain_a.png");bridge.Direction=Vector2.left;bridge.Speed=2f;bridge.Width=3f;bridge.Interval=4.5f;bridge.Harmless=true;Set(bridge,"_count",7);Set(bridge,"_lifetime",6f);Art(bridgeObject,"L05_console_blank",.8f);
            foreach(var t in map.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("E")&&t.name.EndsWith("_终局发射位")))Art(t.gameObject,t.name.StartsWith("EX")?"L05_plate_off":"L05_console_blank",.7f);
            foreach(var t in map.GetComponentsInChildren<Transform>(true).Where(t=>t.name.EndsWith("_终局门框")).ToArray())Object.DestroyImmediate(t.gameObject);
            var initial=Region(Named(map,"01_空间触发区").gameObject,StarfieldRegion.Action.Arrival,7);initial.GetComponent<BoxCollider2D>().size=new Vector2(2.3f,2.3f);
            var crossroads=Region(Named(map,"02_空间触发区").gameObject,StarfieldRegion.Action.Crossroads);Set(crossroads,"_checkpoint",Named(map,"C1_重生位置"));Set(crossroads,"_lookTargets",new[]{Named(map,"A1_声源"),Named(map,"06_空间触发区")});
            var listen=Region(Named(map,"03_空间触发区").gameObject,StarfieldRegion.Action.Listen);Set(listen,"_sources",sources);
            var falseDoor=Region(Named(map,"04_空间触发区").gameObject,StarfieldRegion.Action.FalseDoor);Set(falseDoor,"_image",Art(falseDoor.gameObject,"L05_gate_closed",1.2f));
            Region(Named(map,"05_空间触发区").gameObject,StarfieldRegion.Action.Smell);
            var warning=Region(Named(map,"06_空间触发区").gameObject,StarfieldRegion.Action.ShadowWarning,3);Set(warning,"_enemies",enemies);
            var rain=Region(Named(map,"07_空间触发区").gameObject,StarfieldRegion.Action.RainPreview,7);Set(rain,"_bridge",bridge);
            var reward=Region(Item("08_星核箱回响",Pos(52,47)),StarfieldRegion.Action.Reward);Set(reward,"_image",Art(reward.gameObject,"L05_plate_off",.6f));Set(reward,"_litSprite",Sprite("Assets/Art/Level05StarNight/Props/L05_plate_on.png"));
            var c2=Named(map,"C2_检查点");Object.DestroyImmediate(c2.GetComponent<RespawnPointTrigger>());var checkpointRegion=Region(c2.gameObject,StarfieldRegion.Action.Checkpoint);Set(checkpointRegion,"_checkpoint",Named(map,"C2_重生位置"));
            var scent=Named(map,"S1_气味").GetComponent<ScentMarker>();Set(scent,"_shape",ScentMarker.Shape.Path);Set(scent,"_path",new[]{Vector2.zero,new Vector2(0,-2),new Vector2(2,-2),new Vector2(2,-5),new Vector2(5,-5),new Vector2(5,-7)});
            var data=JsonUtility.FromJson<StarfieldSceneBuilder.MapData>(File.ReadAllText("Assets/Data/Starfield/Map.json"));
            foreach(var c in data.cells.Where(c=>c.fill=="FF92D050")){var g=Item("绿区_倾听_"+c.col+"_"+c.row,Pos(c.col,c.row));var r=Region(g,StarfieldRegion.Action.Listen);Set(r,"_sources",new[]{sources.First(s=>s.name.StartsWith("A1"))});Set(r,"_image",Art(g,"L05_plate_off",.65f));Set(r,"_litSprite",Sprite("Assets/Art/Level05StarNight/Props/L05_plate_on.png"));}
            Set(world,"_renderers",map.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray());
            var originals=scene.GetRootGameObjects();var exploration=new GameObject("Exploration_星野机关");foreach(var g in originals)g.transform.SetParent(exploration.transform,true);exploration.transform.position=Shift;
            var ice=Get<StarfieldIceMemory>(map);ice.Area=new Rect(ice.Area.position+(Vector2)Shift,ice.Area.size);
            var finale=new GameObject("Finale_180秒三阶段");finale.SetActive(false);
            var ending=EditorSceneManager.OpenScene("Assets/Scenes/EndingScene.unity",OpenSceneMode.Additive);
            foreach(var g in ending.GetRootGameObjects()){SceneManager.MoveGameObjectToScene(g,scene);g.transform.SetParent(finale.transform,true);}
            EditorSceneManager.CloseScene(ending,true);SceneManager.SetActiveScene(scene);
            var battle=Get<EndingBattle>(finale.transform);var endPlayer=Get<PlayerController>(finale.transform);var circle=endPlayer.GetComponent<CircleCollider2D>();float diameter=2*circle.radius*Mathf.Abs(circle.transform.lossyScale.x);
            Set(battle,"_widthDiameters",22.5f/diameter);Set(battle,"_heightDiameters",15f/diameter);Set(battle,"_segmentSeconds",new[]{60f,60f,60f});Set(battle,"_preparationSeconds",7f);Set(battle,"_retryPreparationSeconds",3f);
            Set(Get<EndingView>(finale.transform),"_introduction","");Get<EndingBarrage>(finale.transform).enabled=false;
            var arena=Object.Instantiate(Named(map,"Grid_025").gameObject,finale.transform);arena.name="Arena_Excel原图";arena.transform.position=Named(map,"Grid_025").position;
            var anchors=new Transform[4];string[] ids={"E2","E3","E4","E5"};
            for(int i=0;i<4;i++){var source=Named(map,ids[i]+"_终局发射位");var clone=Object.Instantiate(source.gameObject,finale.transform);clone.name=ids[i]+"_实际发射器";clone.transform.position=source.position;anchors[i]=clone.transform;}
            foreach(var gate in map.GetComponentsInChildren<StarfieldFinalGate>(true)){var copy=Object.Instantiate(gate.gameObject,finale.transform);copy.transform.position=gate.transform.position;Object.DestroyImmediate(copy.GetComponent<StarfieldFinalGate>());copy.name="战斗封门_"+gate.name;copy.GetComponent<BoxCollider2D>().enabled=true;}
            var waves=finale.AddComponent<StarfieldFinalWaves>();Set(waves,"_battle",battle);Set(waves,"_prefab",AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ending/EndingProjectile.prefab").GetComponent<EndingProjectile>());Set(waves,"_emitters",anchors);Set(waves,"_angelSprite",Sprite("Assets/Art/Level05StarNight/Level05StoneAngel.png"));Set(waves,"_shadowSprite",enemies[0].GetComponentInChildren<SpriteRenderer>(true).sprite);Set(waves,"_spriteMaterial",material);
            var exSource=Named(map,"EX_终局发射位");var ex=Object.Instantiate(exSource.gameObject,finale.transform);ex.name="EX_结局完成亮起";ex.transform.position=exSource.position;
            var visibility=finale.AddComponent<StarfieldMechanismVisual>();Set(visibility,"_ending",battle);Set(visibility,"_world",arena.GetComponentsInChildren<Renderer>(true).Concat(anchors.SelectMany(t=>t.GetComponentsInChildren<Renderer>())).ToArray());Set(visibility,"_image",ex.GetComponentInChildren<SpriteRenderer>());
            var entrance=Get<StarfieldFinalEntrance>(map);entrance.name="09_进入星野180秒终局";Set(entrance,"_endingRoot",finale);Set(entrance,"_explorationRoot",exploration);Set(entrance,"_gates",map.GetComponentsInChildren<StarfieldFinalGate>());
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            var missing=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));if(missing>0)throw new Exception("Missing scripts "+missing);
            File.WriteAllLines("../starfield-mechanism-dependencies.txt",AssetDatabase.GetDependencies(StarfieldSceneBuilder.ScenePath,true));
            File.WriteAllText("../starfield-mechanism-structure.txt","PASS: regions="+map.GetComponentsInChildren<StarfieldRegion>(true).Length+" weather="+map.GetComponentsInChildren<StarfieldWeatherEmitter>(true).Length+" finale=embedded; stages=60/60/60; missing=0\n");
            Debug.Log("STARFIELD_MECHANISMS_BUILD_PASS");EditorApplication.Exit(0);
        }
    }
}