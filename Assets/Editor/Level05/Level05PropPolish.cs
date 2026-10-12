using System;
using System.IO;
using System.Linq;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Level05.Editor
{
    [InitializeOnLoad]
    public static class Level05PropPolish
    {
        const string Root="Assets/Art/Level05StarNight/Props/";
        const string Output="C:/Users/hecai65647/Desktop/5人聚光灯/output/Level05Polish";
        static Level05PropPolish(){EditorApplication.update+=Tick;}
        static T[] All<T>(Scene s)where T:Component=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
        static Sprite Load(string name)
        {
            string path=Root+name+".png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=256;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=512;importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static SpriteRenderer Replace(SpriteRenderer old,Sprite sprite,SerializedProperty renderers)
        {
            var go=new GameObject("Level05 "+sprite.name);go.transform.SetParent(old.transform,false);
            var next=go.AddComponent<SpriteRenderer>();next.sprite=sprite;next.sharedMaterial=old.sharedMaterial;
            next.sortingLayerID=old.sortingLayerID;next.sortingOrder=old.sortingOrder;next.color=Color.white;
            var before=old.sprite.bounds.size;var after=sprite.bounds.size;
            go.transform.localScale=new Vector3(before.x/after.x,before.y/after.y,1);old.enabled=false;
            int i=renderers.arraySize;renderers.InsertArrayElementAtIndex(i);renderers.GetArrayElementAtIndex(i).objectReferenceValue=next;return next;
        }
        static void Fit(Scene scene)
        {
            foreach(var image in All<SpriteRenderer>(scene).Where(r=>r.name.StartsWith("Level05 L05_")))
            {
                Rect rect;
                switch(image.sprite.name){case "L05_crate":rect=new Rect(76,77,125,148);break;case "L05_plate_off":rect=new Rect(46,73,168,153);break;case "L05_console_blank":rect=new Rect(26,176,439,260);break;case "L05_gate_closed":rect=new Rect(85,68,385,377);break;default:continue;}
                var old=image.transform.parent.GetComponent<SpriteRenderer>();if(old==null||old.sprite==null)continue;
                float ppu=image.sprite.pixelsPerUnit;var size=old.sprite.bounds.size;
                image.transform.localScale=new Vector3(size.x/(rect.width/ppu),size.y/(rect.height/ppu),1);
                Vector2 center=new Vector2(rect.center.x-image.sprite.pivot.x,image.sprite.rect.height-rect.center.y-image.sprite.pivot.y)/ppu;
                image.transform.localPosition=old.sprite.bounds.center-new Vector3(center.x*image.transform.localScale.x,center.y*image.transform.localScale.y,0);
            }
        }
        static void Tick()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Level05Props.request"))return;
            File.Delete("Level05Props.request");var previous=SceneManager.GetActiveScene();var path="Assets/Scenes/Game/50_Level05_StarNight.unity";
            var scene=SceneManager.GetSceneByPath(path);bool opened=!scene.IsValid()||!scene.isLoaded;
            try
            {
                if(!opened&&scene.isDirty)throw new Exception("第五关有未保存编辑");
                if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                if(All<Transform>(scene).Any(t=>t.name=="Level05 L05_crate")){Fit(scene);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText(Output+"/VisualFit_PASS.txt","Opaque artwork fitted to original visual footprint; colliders unchanged.");return;}
                var crate=Load("L05_crate");var plate=Load("L05_plate_off");var console=Load("L05_console_blank");var door=Load("L05_gate_closed");
                var group=new SerializedObject(All<WorldVisualGroup>(scene).Single());var renderers=group.FindProperty("_renderers");
                foreach(var box in All<PushableBox>(scene))Replace(box.GetComponentsInChildren<SpriteRenderer>(true).First(r=>r.sprite!=null&&r.enabled),crate,renderers);
                foreach(var p in All<PressurePlate>(scene))
                {
                    var so=new SerializedObject(p);var old=(SpriteRenderer)so.FindProperty("_visual").objectReferenceValue;
                    so.FindProperty("_visual").objectReferenceValue=Replace(old,plate,renderers);
                    so.FindProperty("_releasedColor").colorValue=Color.white;so.FindProperty("_pressedColor").colorValue=new Color(1,.86f,.5f,1);so.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach(var d in All<Door>(scene))
                {
                    var so=new SerializedObject(d);var old=(SpriteRenderer)so.FindProperty("_visual").objectReferenceValue;
                    so.FindProperty("_visual").objectReferenceValue=Replace(old,door,renderers);so.ApplyModifiedPropertiesWithoutUndo();
                }
                var terminal=All<PasswordTerminal>(scene).Single();Replace(terminal.GetComponentsInChildren<SpriteRenderer>(true).First(r=>r.sprite!=null&&r.enabled),console,renderers);
                // 新图的透明边距比旧方块大，只补偿显示尺寸，不改敌人身体或碰撞尺度。
                foreach(var visual in All<Level05EnemyFloat>(scene))visual.transform.localScale*=1.6f;
                group.ApplyModifiedPropertiesWithoutUndo();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                File.WriteAllText(Output+"/Props_PASS.txt","Original crates, three plates, three door visuals and password console use Level05 art. Collider/logic unchanged. Enemy visual padding compensated.");
            }
            catch(Exception e){File.WriteAllText(Output+"/Props_ERROR.txt",e.ToString());}
            finally{if(opened&&scene.IsValid())EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}

