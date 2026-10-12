using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Level05.Editor
{
    public static class Level05ChunkCompaction
    {
        public static void Apply(string output)
        {
            const string path="Assets/Scenes/Game/50_Level05_StarNight.unity";
            Scene previous=SceneManager.GetActiveScene();Scene s=SceneManager.GetSceneByPath(path);bool opened=!s.IsValid()||!s.isLoaded;
            if(!opened&&s.isDirty)throw new InvalidOperationException("第五关有未保存修改");
            if(opened)s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var root=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="Level05 Baked Terrain");
                var old=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Level05Ground_")||r.name.StartsWith("Level05Wall_")).ToArray();
                if(old.Length!=203)throw new InvalidOperationException("预期 203 个待合并区块，实际 "+old.Length);
                File.Copy(path,Path.Combine(output,"BeforeCompaction.unity"),true);
                var group=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<WorldVisualGroup>(true)).Single();
                var so=new SerializedObject(group);var refs=so.FindProperty("_renderers");
                var generated=new List<MeshRenderer>();int trianglesBefore=0,trianglesAfter=0;
                foreach(var bucket in old.GroupBy(r=>new {material=r.sharedMaterial,x=Mathf.FloorToInt(r.transform.localPosition.x/16f),y=Mathf.FloorToInt(r.transform.localPosition.y/16f)}))
                {
                    string name=(bucket.First().sortingOrder==-10?"Level05Ground64_":"Level05Wall64_")+bucket.Key.x+"_"+bucket.Key.y;
                    var mesh=new Mesh{name=name};mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                    var combine=bucket.Select(r=>new CombineInstance {mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=root.worldToLocalMatrix*r.transform.localToWorldMatrix}).ToArray();
                    trianglesBefore+=combine.Sum(c=>c.mesh.triangles.Length);mesh.CombineMeshes(combine,true,true);trianglesAfter+=mesh.triangles.Length;
                    AssetDatabase.CreateAsset(mesh,"Assets/Art/Level05StarNight/Baked/"+name+".asset");
                    var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=bucket.Key.material;renderer.sortingOrder=bucket.First().sortingOrder;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                    renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;generated.Add(renderer);
                }
                if(trianglesBefore!=trianglesAfter)throw new InvalidOperationException("合并改变几何数量");
                for(int i=refs.arraySize-1;i>=0;i--)if(old.Contains(refs.GetArrayElementAtIndex(i).objectReferenceValue as MeshRenderer))
                {refs.GetArrayElementAtIndex(i).objectReferenceValue=null;refs.DeleteArrayElementAtIndex(i);}
                foreach(var r in generated){int i=refs.arraySize;refs.InsertArrayElementAtIndex(i);refs.GetArrayElementAtIndex(i).objectReferenceValue=r;}
                so.ApplyModifiedPropertiesWithoutUndo();foreach(var r in old)UnityEngine.Object.DestroyImmediate(r.gameObject);
                EditorSceneManager.MarkSceneDirty(s);if(!EditorSceneManager.SaveScene(s))throw new InvalidOperationException("保存失败");
                File.WriteAllText(Path.Combine(output,"compaction_PASS.txt"),"Terrain renderers 203 -> "+generated.Count+"; one additional star renderer. Same triangles: "+trianglesBefore+" indices. Chunks cover 64x64 logical cells (16 world units).\n");
            }
            finally{if(opened&&s.IsValid()&&s.isLoaded)EditorSceneManager.CloseScene(s,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}
