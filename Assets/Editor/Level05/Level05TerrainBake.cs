using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Level05.Editor
{
    /// <summary>第五关编辑期合图和分块烘焙；运行时只加载 Mesh，不扫描地图或生成瓦片。</summary>
    public static class Level05TerrainBake
    {
        const string ScenePath="Assets/Scenes/Game/50_Level05_StarNight.unity";
        const string Root="Assets/Art/Level05StarNight";
        const string Bake=Root+"/Baked";
        static void Need(bool value,string text){if(!value)throw new InvalidOperationException(text);}
        static T[] All<T>(Scene s)where T:Component=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
        static HashSet<Vector3Int> Cells(Tilemap map){var c=new HashSet<Vector3Int>();foreach(var p in map.cellBounds.allPositionsWithin)if(map.HasTile(p))c.Add(p);return c;}
        static bool Number(Vector3Int p)=>p.x>=743&&p.x<=776&&p.y>=-73&&p.y<=-36;
        sealed class Geometry
        {
            public readonly List<Vector3> vertices=new List<Vector3>();
            public readonly List<Vector2> uv=new List<Vector2>(), phase=new List<Vector2>();
            readonly List<int> triangles=new List<int>();
            public void Quad(Rect position,Rect tex,float seed=0)
            {
                int i=vertices.Count;
                vertices.Add(new Vector3(position.xMin,position.yMin,0));vertices.Add(new Vector3(position.xMin,position.yMax,0));
                vertices.Add(new Vector3(position.xMax,position.yMax,0));vertices.Add(new Vector3(position.xMax,position.yMin,0));
                uv.Add(new Vector2(tex.xMin,tex.yMin));uv.Add(new Vector2(tex.xMin,tex.yMax));uv.Add(new Vector2(tex.xMax,tex.yMax));uv.Add(new Vector2(tex.xMax,tex.yMin));
                for(int n=0;n<4;n++)phase.Add(new Vector2(seed,0));
                triangles.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            public Mesh Save(string name)
            {
                var mesh=new Mesh{name=name};if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,phase);
                mesh.SetColors(Enumerable.Repeat((Color32)Color.white,vertices.Count).ToArray());
                mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
                // 星尘顶点在 GPU 内有少量漂移，额外边界避免边缘裁切。
                var b=mesh.bounds;b.Expand(.1f);mesh.bounds=b;
                AssetDatabase.CreateAsset(mesh,Bake+"/"+name+".asset");return mesh;
            }
        }
        static Texture2D Texture(string path,int width,int height,Color32[] pixels,bool repeat)
        {
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Default;importer.npotScale=TextureImporterNPOTScale.None;
            importer.maxTextureSize=2048;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.filterMode=FilterMode.Bilinear;
            importer.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Color32[] Read(string path)
        {
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);t.LoadImage(File.ReadAllBytes(path));
            Need(t.width==256&&t.height==256,"源瓦片尺寸变化 "+path);var pixels=t.GetPixels32();UnityEngine.Object.DestroyImmediate(t);return pixels;
        }
        static Material MakeMaterial(string name,Material source,Texture2D texture)
        {
            var material=new Material(source){name=name};material.mainTexture=texture;
            AssetDatabase.CreateAsset(material,Bake+"/"+name+".mat");return material;
        }
        static MeshRenderer Render(Transform parent,string name,Geometry g,Material material,int order,Vector3 offset)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.transform.localPosition=offset;
            go.GetComponent<MeshFilter>().sharedMesh=g.Save(name);
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.sortingOrder=order;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return renderer;
        }
        public static void Apply(string output)
        {
            Scene previous=SceneManager.GetActiveScene();Scene s=SceneManager.GetSceneByPath(ScenePath);bool opened=!s.IsValid()||!s.isLoaded;
            Need(opened||!s.isDirty,"第五关有未保存工作");if(opened)s=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                Need(!All<Transform>(s).Any(t=>t.name=="Level05 Baked Terrain"),"已经烘焙，停止重复生成");
                var wall=All<Tilemap>(s).Single(t=>t.name=="Walls (1)");var ground=All<Tilemap>(s).Single(t=>t.name=="Level05 Ground");
                var oldDisplay=All<Tilemap>(s).Single(t=>t.name=="Level05 Walls Display");var group=All<WorldVisualGroup>(s).Single();
                var original=Cells(wall);Need(original.Count==3078,"原墙格基线变化");
                var hidden=new HashSet<Vector3Int>(original.Where(Number));Need(hidden.Count==61,"数字格数量不符，停止错误隐藏");
                var visible=new HashSet<Vector3Int>(original.Except(hidden));var floorCells=Cells(ground);
                File.Copy(ScenePath,Path.Combine(output,"BeforeBake.unity"),true);
                var originals=All<Component>(s).Where(c=>c!=null&&c!=group&&c!=wall.transform.parent&&c.gameObject!=ground.gameObject&&c.gameObject!=oldDisplay.gameObject).ToDictionary(c=>c,c=>EditorJsonUtility.ToJson(c));
                Directory.CreateDirectory(Bake);AssetDatabase.Refresh();
                var gp=new Color32[1024*1024];var wp=new Color32[1040*1040];
                for(int i=0;i<16;i++)
                {
                    var pixels=Read(Root+"/Ground/L05_ground_"+i.ToString("D2")+".png");int gx=(i%4)*256,gy=((4-i/4)%4)*256;
                    for(int y=0;y<256;y++)Array.Copy(pixels,y*256,gp,(gy+y)*1024+gx,256);
                    pixels=Read(Root+"/Wall/L05_wall_m"+i.ToString("X")+".png");int wx=(i%4)*260,wy=(i/4)*260;
                    for(int y=0;y<260;y++)for(int x=0;x<260;x++)wp[(wy+y)*1040+wx+x]=pixels[Mathf.Clamp(y-2,0,255)*256+Mathf.Clamp(x-2,0,255)];
                }
                var source=wall.GetComponent<TilemapRenderer>().sharedMaterial;
                var groundMat=MakeMaterial("Level05GroundMerged",source,Texture(Bake+"/Level05GroundPattern.png",1024,1024,gp,true));
                var wallMat=MakeMaterial("Level05WallsMerged",source,Texture(Bake+"/Level05WallAtlas.png",1040,1040,wp,false));
                var root=new GameObject("Level05 Baked Terrain").transform;root.SetParent(wall.transform.parent,false);
                var renderers=new List<Renderer>();int groundQuads=0,wallQuads=0;
                foreach(var chunk in floorCells.GroupBy(p=>new Vector2Int(Mathf.FloorToInt(p.x/16f),Mathf.FloorToInt(p.y/16f))).OrderBy(g=>g.Key.y).ThenBy(g=>g.Key.x))
                {
                    var remaining=new HashSet<Vector3Int>(chunk);var geometry=new Geometry();int bx=chunk.Key.x*16,by=chunk.Key.y*16;
                    for(int y=by;y<by+16;y++)for(int x=bx;x<bx+16;x++)
                    {
                        if(!remaining.Contains(new Vector3Int(x,y,0)))continue;
                        int width=1;while(x+width<bx+16&&remaining.Contains(new Vector3Int(x+width,y,0)))width++;
                        int height=1;bool extend=true;
                        while(y+height<by+16&&extend)
                        {for(int n=0;n<width;n++)if(!remaining.Contains(new Vector3Int(x+n,y+height,0))){extend=false;break;}if(extend)height++;}
                        for(int yy=y;yy<y+height;yy++)for(int xx=x;xx<x+width;xx++)remaining.Remove(new Vector3Int(xx,yy,0));
                        geometry.Quad(new Rect((x-bx)*.25f,(y-by)*.25f,width*.25f,height*.25f),new Rect(x/4f,y/4f,width/4f,height/4f));groundQuads++;
                    }
                    renderers.Add(Render(root,"Level05Ground_"+chunk.Key.x+"_"+chunk.Key.y,geometry,groundMat,-10,new Vector3(bx*.25f,by*.25f,0)));
                }
                var candidates=new HashSet<Vector3Int>();foreach(var p in visible){candidates.Add(p);candidates.Add(p+Vector3Int.up);candidates.Add(p+Vector3Int.right);candidates.Add(p+Vector3Int.up+Vector3Int.right);}
                foreach(var chunk in candidates.GroupBy(p=>new Vector2Int(Mathf.FloorToInt(p.x/16f),Mathf.FloorToInt(p.y/16f))).OrderBy(g=>g.Key.y).ThenBy(g=>g.Key.x))
                {
                    var geometry=new Geometry();int bx=chunk.Key.x*16,by=chunk.Key.y*16;
                    foreach(var p in chunk.OrderBy(p=>p.y).ThenBy(p=>p.x))
                    {
                        int mask=(visible.Contains(p+Vector3Int.left)?1:0)|(visible.Contains(p)?2:0)|(visible.Contains(p+Vector3Int.left+Vector3Int.down)?4:0)|(visible.Contains(p+Vector3Int.down)?8:0);
                        Need(mask!=0,"空墙格进入烘焙");
                        geometry.Quad(new Rect((p.x-bx)*.25f-.125f,(p.y-by)*.25f-.125f,.25f,.25f),new Rect(((mask%4)*260+2)/1040f,((mask/4)*260+2)/1040f,256/1040f,256/1040f));wallQuads++;
                    }
                    renderers.Add(Render(root,"Level05Wall_"+chunk.Key.x+"_"+chunk.Key.y,geometry,wallMat,0,new Vector3(bx*.25f,by*.25f,0)));
                }
                // 星尘只分布在普通可走地面，数字房不加装饰，避免给气味谜题错误提示。
                var stars=new Geometry();var random=new System.Random(505);var walk=floorCells.Where(p=>!original.Contains(p)&&!Number(p)).OrderBy(p=>p.y).ThenBy(p=>p.x).ToArray();
                for(int i=0;i<260;i++)
                {
                    var p=walk[random.Next(walk.Length)];float size=.035f+(float)random.NextDouble()*.04f;
                    stars.Quad(new Rect((p.x+.5f)*.25f-size/2,(p.y+.5f)*.25f-size/2,size,size),new Rect(0,0,1,1),(float)random.NextDouble()*40);
                }
                var shader=Shader.Find("Perception/Level05/StarDust");Need(shader!=null,"星尘 Shader 未导入");
                var starMat=new Material(shader){name="Level05StarDust"};AssetDatabase.CreateAsset(starMat,Bake+"/Level05StarDust.mat");
                renderers.Add(Render(root,"Level05StarDust",stars,starMat,-5,Vector3.zero));
                var feedback=root.gameObject.AddComponent<Level05HiddenNumberFeedback>();var sf=new SerializedObject(feedback);
                sf.FindProperty("_probe").objectReferenceValue=All<WallContactProbe>(s).Single();sf.FindProperty("_walls").objectReferenceValue=wall.GetComponent<WallOutline>();
                sf.FindProperty("_contactLine").objectReferenceValue=new SerializedObject(wall.GetComponent<WallContactPresenter>()).FindProperty("_line").objectReferenceValue;
                var bounds=sf.FindProperty("_numberBounds");bounds.arraySize=4;
                var ranges=new[]{new RectInt(747,-45,3,7),new RectInt(768,-45,6,8),new RectInt(746,-69,4,7),new RectInt(768,-69,5,7)};
                for(int i=0;i<ranges.Length;i++){var r=ranges[i];var a=wall.CellToWorld(new Vector3Int(r.xMin,r.yMin,0));bounds.GetArrayElementAtIndex(i).rectValue=new Rect(a.x-.02f,a.y-.02f,r.width*.25f+.04f,r.height*.25f+.04f);}
                sf.ApplyModifiedPropertiesWithoutUndo();
                var so=new SerializedObject(group);var array=so.FindProperty("_renderers");
                var oldRenderers=new[]{ground.GetComponent<TilemapRenderer>(),oldDisplay.GetComponent<TilemapRenderer>()};
                for(int i=array.arraySize-1;i>=0;i--)if(oldRenderers.Contains(array.GetArrayElementAtIndex(i).objectReferenceValue as TilemapRenderer))
                {array.GetArrayElementAtIndex(i).objectReferenceValue=null;array.DeleteArrayElementAtIndex(i);}
                foreach(var r in renderers){int i=array.arraySize;array.InsertArrayElementAtIndex(i);array.GetArrayElementAtIndex(i).objectReferenceValue=r;}
                so.ApplyModifiedPropertiesWithoutUndo();
                UnityEngine.Object.DestroyImmediate(ground.gameObject);UnityEngine.Object.DestroyImmediate(oldDisplay.gameObject);
                foreach(var pair in originals)Need(EditorJsonUtility.ToJson(pair.Key)==pair.Value,"原玩法数据变化 "+pair.Key.name+"/"+pair.Key.GetType().Name);
                Need(Cells(wall).SetEquals(original)&&root.GetComponentsInChildren<Collider2D>(true).Length==0,"原碰撞变化");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"保存失败");
                File.WriteAllText(Path.Combine(output,"bake_PASS.txt"),"Original wall cells unchanged: 3078; hidden number cells excluded from appearance: 61\nGround quads="+groundQuads+" (was 17925); wall quads="+wallQuads+"; renderers="+renderers.Count+"; terrain textures=2; stars=260 GPU quads\nNo runtime terrain generation. Original physics, mechanisms, entities and parameters unchanged.\n");
            }
            finally {if(opened&&s.IsValid()&&s.isLoaded)EditorSceneManager.CloseScene(s,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}
