using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perception.World;

// 本次素材替换的编辑器工具，不参与运行时，不修改共用 Prefab。
[InitializeOnLoad]
public static class Level0405HanddrawnBoxSetup
{
    const string Out = "C:/Users/hecai65647/Desktop/5人聚光灯/output/HanddrawnBox/";
    const string Art = "Assets/Art/HanddrawnBox/Level0405_Box.png";
    static double nextInspection;
    static Level0405HanddrawnBoxSetup() { EditorApplication.update += Tick; }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<nextInspection||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        nextInspection=EditorApplication.timeSinceStartup+3;
        if(Boxes().Length==0)return;
        Inspect();
        if(File.Exists(Out+"apply.request"))
        {
            File.Delete(Out+"apply.request");
            try{Apply();}catch(Exception e){File.WriteAllText(Out+"APPLY_FAIL.txt",e.ToString());Debug.LogException(e);}
        }
    }
    static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name : t.name;
    static PushableBox[] Boxes() => UnityEngine.Object.FindObjectsOfType<PushableBox>(true).Where(b=>b.gameObject.scene.path=="Assets/Scenes/GameScenes.unity").ToArray();
    static bool Target(PushableBox b) => PathOf(b.transform).Split('/').Any(n=>n.StartsWith("L04")||n.StartsWith("L05"));
    [MenuItem("Perception/美术/检查第四第五关箱子")]
    public static void Inspect()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating){EditorApplication.delayCall+=Inspect;return;}
        var report = new StringBuilder("playing="+EditorApplication.isPlaying+"\n");
        foreach(var b in Boxes())
        {
            report.AppendLine((Target(b)?"TARGET ":"KEEP ")+PathOf(b.transform)+" pos="+b.transform.position+" dirty="+b.gameObject.scene.isDirty);
            foreach(var r in b.GetComponentsInChildren<SpriteRenderer>(true))report.AppendLine("  "+PathOf(r.transform)+" sprite="+AssetDatabase.GetAssetPath(r.sprite)+" color="+r.color+" scale="+r.transform.localScale+" size="+(r.sprite?r.sprite.bounds.size.ToString():"null"));
        }
        File.WriteAllText(Out+"inspection.txt",report.ToString());
        var props=new StringBuilder();
        foreach(var r in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>(true).Where(r=>r.gameObject.scene.path=="Assets/Scenes/GameScenes.unity"))
        {var p=PathOf(r.transform); if(p.Contains("L04")||p.Contains("40_Level04"))props.AppendLine(p+" sprite="+AssetDatabase.GetAssetPath(r.sprite)+" color="+r.color+" pos="+r.transform.position);}
        File.WriteAllText(Out+"level04-sprites.txt",props.ToString());
    }
    [MenuItem("Perception/美术/替换第四第五关手绘箱子")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先结束 Play");
        var targets=Boxes().Where(Target).ToArray();
        if(targets.Length==0)throw new InvalidOperationException("当前未打开完整 GameScenes 或未找到四五关箱子");
        foreach(var b in targets)
            if(b.GetComponentsInChildren<SpriteRenderer>(true).Count(r=>r.enabled&&r.color.a>0.01f)!=1)
                throw new InvalidOperationException("需要核对可见外观层："+PathOf(b.transform));
        var importer=(TextureImporter)AssetImporter.GetAtPath(Art);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Bilinear;
        importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.spritePixelsPerUnit=1420;
        importer.spritesheet=new[]{new SpriteMetaData{name="Level0405_HanddrawnBox",rect=new Rect(605,177,710,729),alignment=9,pivot=new Vector2(.5f,.5f)}};
        importer.SaveAndReimport();
        var sprite=AssetDatabase.LoadAllAssetsAtPath(Art).OfType<Sprite>().Single();
        var report=new StringBuilder();
        foreach(var b in targets)
        {
            var r=b.GetComponentsInChildren<SpriteRenderer>(true).Single(v=>v.enabled&&v.color.a>0.01f);
            if(r.transform==b.transform)throw new InvalidOperationException("外观与物理共根，停止修改");
            var col=b.GetComponent<BoxCollider2D>();var body=b.GetComponent<Rigidbody2D>();
            string before=EditorJsonUtility.ToJson(col)+EditorJsonUtility.ToJson(body)+EditorJsonUtility.ToJson(b)+EditorJsonUtility.ToJson(b.transform);
            Undo.RecordObjects(new UnityEngine.Object[]{r,r.transform},"替换四五关手绘箱子");
            r.sprite=sprite;r.color=Color.white;r.drawMode=SpriteDrawMode.Simple;
            float worldWidth=col.size.x*Mathf.Abs(b.transform.lossyScale.x);
            float scale=worldWidth/sprite.bounds.size.x;
            var parentScale=r.transform.parent.lossyScale;
            r.transform.localScale=new Vector3(scale/Mathf.Abs(parentScale.x),scale/Mathf.Abs(parentScale.y),r.transform.localScale.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);PrefabUtility.RecordPrefabInstancePropertyModifications(r.transform);
            string after=EditorJsonUtility.ToJson(col)+EditorJsonUtility.ToJson(body)+EditorJsonUtility.ToJson(b)+EditorJsonUtility.ToJson(b.transform);
            if(before!=after)throw new InvalidOperationException("箱子逻辑或物理发生变化");
            EditorSceneManager.MarkSceneDirty(b.gameObject.scene);
            report.AppendLine("PASS "+PathOf(b.transform)+"：原逻辑/碰撞/刚体/根变换一致；替换 Sprite、白色 tint 和外观缩放");
        }
        if(!EditorSceneManager.SaveScene(targets[0].gameObject.scene))throw new Exception("场景保存失败");
        AssetDatabase.SaveAssets();File.WriteAllText(Out+"APPLY_PASS.txt",report.ToString());
        Selection.activeGameObject=targets.Last().gameObject;
        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(targets.Last().transform.position,new Vector3(4,4,1)),false);
        Inspect();
    }
}
