using System;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Flow;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Perception.Level05.Editor
{
    [InitializeOnLoad]
    public static class Level05PolishInstaller
    {
        const string Path5="Assets/Scenes/Game/50_Level05_StarNight.unity";
        const string Output="C:/Users/hecai65647/Desktop/5人聚光灯/output/Level05Polish";
        const string Art="Assets/Art/Level05StarNight/Level05StoneAngel.png";
        static Level05PolishInstaller(){EditorApplication.update+=Tick;}
        static T[] All<T>(Scene scene) where T:Component => scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
        static void Ref(UnityEngine.Object target,string name,UnityEngine.Object value){var so=new SerializedObject(target);so.FindProperty(name).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
        static LineRenderer Line(string name,Transform parent,Material material,Vector3[] points,bool loop,float width)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;line.loop=loop;
            line.positionCount=points.Length;line.SetPositions(points);line.startWidth=line.endWidth=width;line.sortingOrder=3;
            line.startColor=line.endColor=new Color(.95f,.83f,.5f,.3f);return line;
        }
        static void Tick()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Level05Polish.request"))return;
            File.Delete("Level05Polish.request");
            Scene previous=SceneManager.GetActiveScene();Scene scene=SceneManager.GetSceneByPath(Path5);bool opened=!scene.IsValid()||!scene.isLoaded;
            try
            {
                if(!opened&&scene.isDirty)throw new Exception("第五关未保存，拒绝覆盖");
                if(opened)scene=EditorSceneManager.OpenScene(Path5,OpenSceneMode.Additive);
                if(All<Level05CompletionGate>(scene).Length!=0)throw new Exception("已安装，拒绝重复");
                File.Copy(Path5,Output+"/BeforeInstall.unity",true);
                var importer=(TextureImporter)AssetImporter.GetAtPath(Art);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=1024;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
                importer.maxTextureSize=1024;importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
                Sprite sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Art);
                var group=All<WorldVisualGroup>(scene).Single();var soGroup=new SerializedObject(group);var list=soGroup.FindProperty("_renderers");
                Action<Renderer> register=r=>{int i=list.arraySize;list.InsertArrayElementAtIndex(i);list.GetArrayElementAtIndex(i).objectReferenceValue=r;};
                int enemies=0;
                foreach(var brain in All<EnemyBrain>(scene).Where(b=>b.GetComponent<DarknessWatcher>()==null))
                {
                    var old=brain.GetComponentsInChildren<SpriteRenderer>(true).First(r=>r.enabled&&r.sprite!=null);
                    var go=new GameObject("Level05 Stone Angel Visual");go.transform.SetParent(old.transform,false);
                    var image=go.AddComponent<SpriteRenderer>();image.sprite=sprite;image.sharedMaterial=old.sharedMaterial;
                    image.sortingLayerID=old.sortingLayerID;image.sortingOrder=old.sortingOrder;
                    float scale=Mathf.Max(old.sprite.bounds.size.x,old.sprite.bounds.size.y)/Mathf.Max(sprite.bounds.size.x,sprite.bounds.size.y);
                    go.transform.localScale=Vector3.one*scale;go.AddComponent<Level05EnemyFloat>();old.enabled=false;register(image);enemies++;
                }
                if(enemies!=4)throw new Exception("普通注视者数量改变");
                var charge=All<DualPlateCharge>(scene).Single();var password=All<PasswordTerminal>(scene).Single();
                var gateObject=new GameObject("Level05 Ending Gate");SceneManager.MoveGameObjectToScene(gateObject,scene);
                gateObject.transform.SetParent(group.transform,false);gateObject.transform.position=charge.transform.position+Vector3.down*1.2f;
                var trigger=gateObject.AddComponent<BoxCollider2D>();trigger.isTrigger=true;trigger.size=new Vector2(.9f,.7f);trigger.enabled=false;
                var exit=gateObject.AddComponent<SceneExit>();Ref(exit,"_flow",All<SceneFlowController>(scene).Single());
                var se=new SerializedObject(exit);se.FindProperty("_loadNextScene").boolValue=false;se.FindProperty("_targetScene").intValue=(int)GameSceneId.Ending;se.ApplyModifiedPropertiesWithoutUndo();
                var gate=gateObject.AddComponent<Level05CompletionGate>();Ref(gate,"_password",password);Ref(gate,"_charge",charge);Ref(gate,"_exitTrigger",trigger);Ref(gate,"_exit",exit);
                var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
                var circle=Enumerable.Range(0,64).Select(i=>new Vector3(Mathf.Cos(i*Mathf.PI/32)*.6f,Mathf.Sin(i*Mathf.PI/32)*.42f,0)).ToArray();
                var ring=Line("Level05 Gate Ring",gateObject.transform,material,circle,true,.025f);Ref(gate,"_ring",ring);register(ring);
                var seals=new LineRenderer[2];
                for(int i=0;i<2;i++)
                {
                    seals[i]=Line("Level05 Gate Seal "+i,gateObject.transform,material,new[]{Vector3.up*.1f,Vector3.right*.1f,Vector3.down*.1f,Vector3.left*.1f},true,.025f);
                    seals[i].transform.localPosition=new Vector3(i==0?-.22f:.22f,.65f,0);register(seals[i]);
                }
                var sg=new SerializedObject(gate);var sealProperty=sg.FindProperty("_seals");sealProperty.arraySize=2;
                for(int i=0;i<2;i++)sealProperty.GetArrayElementAtIndex(i).objectReferenceValue=seals[i];sg.ApplyModifiedPropertiesWithoutUndo();
                soGroup.ApplyModifiedPropertiesWithoutUndo();
                var wall=All<Tilemap>(scene).Single(t=>t.name=="Walls (1)");int count=0;foreach(var cell in wall.cellBounds.allPositionsWithin)if(wall.HasTile(cell))count++;
                if(count!=3078)throw new Exception("墙格基线改变");
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                File.WriteAllText(Output+"/Install_PASS.txt","Four existing normal watchers: visual children replaced, original AI/colliders retained.\nGate: "+gateObject.transform.position+"; password AND charge; SceneExit -> Ending.\n3078 wall cells retained; upper area untouched.");
            }
            catch(Exception e){File.WriteAllText(Output+"/Install_ERROR.txt",e.ToString());}
            finally{if(opened&&scene.IsValid())EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}

