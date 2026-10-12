using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Level04.Editor
{
    /// <summary>只接入第四关表现与本关弹幕；原墙格和公共玩法组件保持不变。</summary>
    [InitializeOnLoad]
    public static class Level04RainIntegration
    {
        private const string ScenePath = "Assets/Scenes/Game/40_Level04_Ocean.unity";
        private const string Art = "Assets/Art/Level04Rain";
        private const string Request = "Level04RainIntegration.request.txt";
        private static double _next;
        private static bool _busy;
        private static Material _material;
        static Level04RainIntegration() { EditorApplication.update += Poll; }
        public static void RunBatch()
        {
            try
            {
                string output = Path.GetFullPath("../Verification");
                Directory.CreateDirectory(output);
                Apply(output);
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static void Set(UnityEngine.Object o, string name, UnityEngine.Object value)
        {
            var s = new SerializedObject(o); s.FindProperty(name).objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Vector(UnityEngine.Object o, string name, Vector2 value)
        {
            var s = new SerializedObject(o); s.FindProperty(name).vector2Value = value; s.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Sprite Sprite(string stem) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/Textures/L04_" + stem + ".png");
        private static HashSet<Vector3Int> Cells(Tilemap map)
        {
            var cells = new HashSet<Vector3Int>();
            foreach (var p in map.cellBounds.allPositionsWithin) if (map.HasTile(p)) cells.Add(p);
            return cells;
        }
        private static void Poll()
        {
            if (_busy || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(Request)) return;
            string output = File.ReadAllText(Request).Trim();
            File.Move(Request, Request + ".processing." + DateTime.Now.ToString("HHmmss"));
            _busy = true;
            try { Directory.CreateDirectory(output); Apply(output); }
            catch (Exception e) { File.WriteAllText(Path.Combine(output, "ERROR.txt"), e.ToString()); Debug.LogException(e); }
            finally { _busy = false; }
        }
        private static Tile Tile(string stem, Color color)
        {
            string path = Art + "/Tiles/" + stem + (color == Color.white ? "" : "_sage") + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile != null) return tile;
            tile = ScriptableObject.CreateInstance<Tile>(); tile.sprite = Sprite(stem); tile.color = color; tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
            if (color == Color.white) tile.transform = Matrix4x4.Scale(new Vector3(2, 2, 1));
            AssetDatabase.CreateAsset(tile, path); return tile;
        }
        private static SpriteRenderer Decoration(Transform parent, string stem, Vector3 position, Vector2 size)
        {
            var go = new GameObject("L04 " + stem, typeof(SpriteRenderer)); go.transform.SetParent(parent, false); go.transform.position = position;
            var r = go.GetComponent<SpriteRenderer>(); r.sprite = Sprite(stem); r.sharedMaterial = _material; r.sortingOrder = 1;
            r.transform.localScale = new Vector3(size.x / r.sprite.bounds.size.x, size.y / r.sprite.bounds.size.y, 1);
            return r;
        }
        private static Tilemap Map(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)); go.transform.SetParent(parent, false);
            var r = go.GetComponent<TilemapRenderer>(); r.sharedMaterial = _material; r.sortingOrder = order;
            return go.GetComponent<Tilemap>();
        }
        private static void Apply(string output)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            Need(!scene.isDirty, "第四关存在未保存修改，停止以保护用户编辑。");
            Need(!All<Transform>(scene).Any(t => t.name == "Level04 Rain Art"), "第四关已经接入，拒绝重复叠加。");
            var wall = All<Tilemap>(scene).Single(t => t.name == "Walls (1)");
            var group = All<WorldVisualGroup>(scene).Single();
            var player = All<PlayerController>(scene).Single();
            var cells = Cells(wall);
            Need(cells.Count == 9350, "原墙格基线变化，请先核对地图。");
            Need(wall.GetComponentInParent<Grid>().cellSize == new Vector3(.25f, .25f, 1), "原网格不再是0.25。");
            var colliderBefore = All<Collider2D>(scene).ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            File.Copy(ScenePath, Path.Combine(output, "BeforeApply.unity"), false);
            File.Copy(ScenePath + ".meta", Path.Combine(output, "BeforeApply.unity.meta"), false);
            foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.spritePixelsPerUnit = 1024;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Bilinear;
                if (Path.GetFileName(path).StartsWith("L04_floor_")) { importer.alphaSource = TextureImporterAlphaSource.None; importer.alphaIsTransparency = false; }
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            Directory.CreateDirectory(Art + "/Tiles"); Directory.CreateDirectory(Art + "/Prefabs"); AssetDatabase.Refresh();
            _material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(_material, Art + "/Level04_Unlit.mat");
            var root = new GameObject("Level04 Rain Art"); SceneManager.MoveGameObjectToScene(root, scene);
            var ground = Map(wall.transform.parent, "Level04 Cream Ground", -10);
            var canopy = Map(wall.transform.parent, "Level04 Sage Beds", -1);
            var groundTiles = new[] { Tile("floor_plain", Color.white), Tile("floor_wet", Color.white), Tile("floor_cracked", Color.white), Tile("floor_puddle", Color.white) };
            var sage = Tile("floor_plain", new Color(.43f, .57f, .40f, 1));
            int floorCount = 0;
            for (int y = -129; y <= 20; y++) for (int x = 492; x <= 616; x++)
            {
                var p = new Vector3Int(x, y, 0); int hash = Mathf.Abs(x * 31 + y * 73);
                if (x % 2 == 0 && (y + 129) % 2 == 0) { ground.SetTile(p, groundTiles[hash % 97 == 0 ? 3 : hash % 43 == 0 ? 2 : hash % 13 == 0 ? 1 : 0]); floorCount++; }
                if (cells.Contains(p)) canopy.SetTile(p, sage);
            }
            // 原墙体是16个实心矩形园圃。沿实际边界铺绿篱，绝不替换物理占格。
            var remaining = new HashSet<Vector3Int>(cells);
            int beds = 0;
            var dirs = new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
            while (remaining.Count > 0)
            {
                var seed = remaining.First(); remaining.Remove(seed); var queue = new Queue<Vector3Int>(); queue.Enqueue(seed);
                int minX = seed.x, maxX = seed.x, minY = seed.y, maxY = seed.y;
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue(); minX = Math.Min(minX,p.x); maxX = Math.Max(maxX,p.x); minY = Math.Min(minY,p.y); maxY = Math.Max(maxY,p.y);
                    foreach(var d in dirs) if(remaining.Remove(p+d)) queue.Enqueue(p+d);
                }
                beds++;
                Vector3 lo = wall.CellToWorld(new Vector3Int(minX,minY,0)); Vector3 hi = wall.CellToWorld(new Vector3Int(maxX+1,maxY+1,0));
                int nx = Mathf.CeilToInt(hi.x-lo.x), ny = Mathf.CeilToInt(hi.y-lo.y);
                float dx = (hi.x-lo.x)/nx, dy = (hi.y-lo.y)/ny;
                for(int i=0;i<nx;i++)
                {
                    Decoration(root.transform,"hedge_horizontal",new Vector3(lo.x+(i+.5f)*dx,lo.y+.32f),new Vector2(dx*1.1f,.7f));
                    Decoration(root.transform,"hedge_horizontal",new Vector3(lo.x+(i+.5f)*dx,hi.y-.32f),new Vector2(dx*1.1f,.7f));
                }
                for(int i=1;i<ny-1;i++) foreach(float x in new[]{lo.x+.2f,hi.x-.2f})
                    Decoration(root.transform,"hedge_vertical",new Vector3(x,lo.y+(i+.5f)*dy),new Vector2(.55f,dy*1.15f));
                foreach(float x in new[]{lo.x+.35f,hi.x-.35f}) foreach(float y in new[]{lo.y+.35f,hi.y-.35f})
                    Decoration(root.transform,"planter",new Vector3(x,y),new Vector2(.65f,.65f));
            }
            wall.GetComponent<TilemapRenderer>().enabled = false;
            var additions = new List<Renderer>(); additions.Add(ground.GetComponent<Renderer>()); additions.Add(canopy.GetComponent<Renderer>());
            additions.AddRange(root.GetComponentsInChildren<Renderer>(true));
            var so = new SerializedObject(group); var array = so.FindProperty("_renderers");
            foreach(var r in additions) { int index=array.arraySize++; array.GetArrayElementAtIndex(index).objectReferenceValue=r; } so.ApplyModifiedPropertiesWithoutUndo();

            // 专属预制体复用原多命中扫掠、触觉伤害与碎散，不修改共享预制体。
            MakeEmitter(scene,root.transform,group,"rain",wall.CellToWorld(new Vector3Int(554,-85,0))+new Vector3(.125f,-.3f,0),new Vector2(.065f,.24f),new Vector2(1.9f,2.4f));
            MakeEmitter(scene,root.transform,group,"snow",wall.CellToWorld(new Vector3Int(554,-47,0))+new Vector3(.125f,-.3f,0),new Vector2(.13f,.13f),new Vector2(.65f,.95f));
            var petals = new GameObject("Level04 Harmless Petals",typeof(Level04PetalDrift)); petals.transform.SetParent(root.transform); petals.transform.position=wall.CellToWorld(new Vector3Int(554,-5,0))+new Vector3(.125f,-1.4f,0);
            var drift=petals.GetComponent<Level04PetalDrift>();Set(drift,"_world",group);Set(drift,"_material",_material);
            var ds=new SerializedObject(drift);var sprites=ds.FindProperty("_sprites");sprites.arraySize=2;sprites.GetArrayElementAtIndex(0).objectReferenceValue=Sprite("petal_a");sprites.GetArrayElementAtIndex(1).objectReferenceValue=Sprite("petal_b");ds.ApplyModifiedPropertiesWithoutUndo();
            foreach(float x in new[]{140.7f,145.1f})
            {
                var box=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/PushableBox.prefab"),scene);
                box.name="Level04 Rain Shelter Crate";box.transform.SetParent(root.transform);box.transform.position=new Vector3(x,-3.3f);
                Set(box.GetComponent<PushableBox>(),"_worldVisuals",group);
                var r=box.GetComponentInChildren<SpriteRenderer>();r.sprite=Sprite("crate");r.color=Color.white;r.sharedMaterial=_material;r.transform.localScale=Vector3.one*.64f/r.sprite.bounds.size.x;
            }
            var pickup=new GameObject("Level04 Touch Pickup",typeof(CircleCollider2D),typeof(SensePickup));pickup.transform.SetParent(root.transform);pickup.transform.position=new Vector3(142.8f,-3.45f);
            var trigger=pickup.GetComponent<CircleCollider2D>();trigger.isTrigger=true;trigger.radius=.22f;
            var ps=new SerializedObject(pickup.GetComponent<SensePickup>());ps.FindProperty("_sense").intValue=(int)SenseKind.Touch;ps.ApplyModifiedPropertiesWithoutUndo();
            Decoration(pickup.transform,"plate_on",pickup.transform.position,new Vector2(.42f,.42f));
            Need(cells.SetEquals(Cells(wall)),"原墙格被意外改变。");
            foreach(var pair in colliderBefore) Need(EditorJsonUtility.ToJson(pair.Key)==pair.Value,"原Collider配置发生变化："+pair.Key.name);
            EditorSceneManager.MarkSceneDirty(scene); Need(EditorSceneManager.SaveScene(scene),"保存失败"); AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(output,"APPLIED.txt"),"Scene: "+ScenePath+"\nOriginal wall cells: "+cells.Count+" (unchanged)\nOriginal colliders: "+colliderBefore.Count+" (unchanged)\nGround cells: "+floorCount+"\nGarden beds: "+beds+"\nRain and snow emitters: 2\nHarmless petals: 1\nShelter crates: 2\nTouch pickup: 1\n",Encoding.UTF8);
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
        private static void MakeEmitter(Scene scene,Transform root,WorldVisualGroup world,string kind,Vector3 position,Vector2 size,Vector2 speed)
        {
            string source="Assets/Prefabs/World/AmbientProjectile.prefab";string path=Art+"/Prefabs/Level04_"+kind+".prefab";
            AssetDatabase.CopyAsset(source,path);var prefab=PrefabUtility.LoadPrefabContents(path);
            var visual=prefab.GetComponent<AmbientProjectileVisual>();Vector(visual,"_dimensions",size);Vector(visual,"_initialAngleRange",kind=="rain"?Vector2.zero:new Vector2(0,360));
            var vs=new SerializedObject(visual);vs.FindProperty("_swayAmplitude").floatValue=kind=="rain"?0:.025f;vs.ApplyModifiedPropertiesWithoutUndo();
            var renderer=prefab.GetComponentInChildren<SpriteRenderer>();renderer.sprite=Sprite(kind+"_a");renderer.sharedMaterial=_material;renderer.color=Color.white;
            var projectile=new SerializedObject(prefab.GetComponent<AmbientProjectile>());projectile.FindProperty("_hitRadius").floatValue=kind=="rain"?.025f:.04f;projectile.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefab,path);PrefabUtility.UnloadPrefabContents(prefab);
            var go=new GameObject("Level04 "+kind+" Emitter",typeof(AmbientProjectileEmitter));go.transform.SetParent(root);go.transform.position=position;
            var emitter=go.GetComponent<AmbientProjectileEmitter>();Set(emitter,"_prefab",AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<AmbientProjectile>());Set(emitter,"_worldVisuals",world);
            Vector(emitter,"_areaSize",new Vector2(29,.1f));Vector(emitter,"_speedRange",speed);Vector(emitter,"_intervalRange",new Vector2(.035f,.065f));Vector(emitter,"_spinRange",kind=="rain"?Vector2.zero:new Vector2(-25,25));
            var e=new SerializedObject(emitter);e.FindProperty("_minSpawnSeparation").floatValue=.28f;e.FindProperty("_lifetime").floatValue=3.5f;e.FindProperty("_maxAlive").intValue=80;e.FindProperty("_tint").colorValue=Color.white;
            var a=e.FindProperty("_sprites");a.arraySize=2;a.GetArrayElementAtIndex(0).objectReferenceValue=Sprite(kind+"_a");a.GetArrayElementAtIndex(1).objectReferenceValue=Sprite(kind+"_b");e.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}


