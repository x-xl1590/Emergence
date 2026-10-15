using System;
using System.Linq;
using Perception.Player;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Starfield.EditorTools
{
    public static class StarfieldIceUpgrade
    {
        [Serializable] private class Cell { public int row, col, kind; }
        [Serializable] private class Map { public Cell[] cells; }
        private static Transform _root;
        private static PlayerController _player;
        private static PlayerRespawn _respawn;
        public static Vector3 Pos(float col, float row) => new Vector3((col-34)*.75f+.375f, (68-row)*.75f-41.625f, 0);
        private static void Set(Object o, string n, object v) => StarfieldMechanismUpgrade.Set(o,n,v);
        private static Transform Point(string name, float col, float row)
        { var g=new GameObject(name);g.transform.SetParent(_root);g.transform.position=Pos(col,row);return g.transform; }
        private static StarfieldIceChallenge Challenge(int id, float col, float row)
        {
            var g=Point("冰台挑战_小游戏第"+id+"关",col,row).gameObject;
            var c=g.AddComponent<StarfieldIceChallenge>();
            Set(c,"_levelId",id);Set(c,"_player",_player);Set(c,"_respawn",_respawn);
            Set(c,"_successPoint",Point("小游戏"+id+"_成功落点",col,row));return c;
        }
        private static void Portal(string name,StarfieldIceChallenge challenge,float col,float row,float cancelCol,float cancelRow,Transform returnPoint=null)
        {
            var g=Point(name,col,row).gameObject;
            var box=g.AddComponent<BoxCollider2D>();box.isTrigger=true;box.size=new Vector2(.9f,.6f);
            var portal=g.AddComponent<StarfieldIcePortal>();Set(portal,"_challenge",challenge);Set(portal,"_respawn",_respawn);
            Set(portal,"_cancelPoint",Point(name+"_退出落点",cancelCol,cancelRow));Set(portal,"_returnPoint",returnPoint);
            var art=new GameObject("冰台入口光纹");art.transform.SetParent(g.transform,false);
            var image=art.AddComponent<SpriteRenderer>();image.sprite=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Level05StarNight/Props/L05_plate_on.png").OfType<Sprite>().First();
            image.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Starfield/StarfieldUnlit.mat");image.sortingOrder=6;
            image.color=challenge.LevelId==3?new Color(.55f,.85f,1f):new Color(.85f,.65f,1f);
            art.transform.localScale=Vector3.one*(.7f/image.sprite.bounds.size.x);
        }
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("Only isolated batch project");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);
            var exploration=scene.GetRootGameObjects().Single(g=>g.name.StartsWith("Exploration_"));
            if(exploration.GetComponentsInChildren<StarfieldIceChallenge>(true).Length!=0)throw new Exception("Already installed");
            _player=exploration.GetComponentInChildren<PlayerController>(true);_respawn=exploration.GetComponentInChildren<PlayerRespawn>(true);
            var memory=exploration.GetComponentInChildren<StarfieldIceMemory>(true);_root=memory.transform;
            memory.enabled=false;
            var first=Challenge(3,18,34);var second=Challenge(5,27,34);
            Portal("冰台一入口_第三关",first,10,42.6f,10,44);
            Portal("冰台二入口_第五关",second,19,42.6f,19,44);
            Portal("箱区前往冰台二",second,23,34,21,34);
            Portal("箱区返回",first,16,34,18,34,Point("箱区返程落点",10,44));
            var gate=exploration.GetComponentsInChildren<StarfieldOneWayGate>(true).Single(g=>g.name=="左路单向门");
            Set(gate,"_requiredChallenge",second);
            // Decorative authored ice now represents the two board interiors; block bypass paths.
            var map=JsonUtility.FromJson<Map>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Starfield/Map.json").text);
            var collision=exploration.GetComponentsInChildren<Tilemap>(true).Single(t=>t.name=="L05_碰撞");
            TileBase solid=null;foreach(var cell in collision.cellBounds.allPositionsWithin){solid=collision.GetTile(cell);if(solid!=null)break;}
            if(solid==null)throw new Exception("Missing solid tile");
            foreach(var cell in map.cells.Where(c=>c.col>=7&&c.col<=25&&c.row>=30&&c.row<=42&&c.kind!=1))
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)collision.SetTile(collision.WorldToCell(Pos(cell.col,cell.row)+new Vector3(x*.25f,y*.25f)),solid);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            System.IO.File.WriteAllText("../starfield-ice-upgrade.txt","PASS: two challenges IDs 3/5; four portal pads; old ice memory disabled; left gate requires puzzle 5.\n");
            StarfieldIceProbe.Run();
        }
    }
}
