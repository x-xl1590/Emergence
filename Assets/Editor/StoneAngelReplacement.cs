using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Perception.AI;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Perception.EditorTools
{
    [InitializeOnLoad]
    public static class StoneAngelReplacement
    {
        private const string Art="Assets/Art/Characters/StoneAngel/";
        private const string ScenePath="Assets/Scenes/GameScenes.unity";
        private static readonly List<string> Results=new List<string>();
        private static readonly List<string> Errors=new List<string>();
        private static double _started;
        private static int _step;
        private static Sprite _pausedSprite;
        private static Animator _animator;
        static StoneAngelReplacement(){EditorApplication.playModeStateChanged+=State;}
        private static void Check(bool condition,string message)
        {if(!condition)throw new Exception(message);Results.Add("PASS "+message);}
        private static Sprite[] Frames()=>Enumerable.Range(0,13).Select(i=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+"StoneAngel_"+i.ToString("00")+".png")).ToArray();
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("仅允许隔离批处理工程");
            foreach(int i in Enumerable.Range(0,13))
            {
                string path=Art+"StoneAngel_"+i.ToString("00")+".png";
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=557f/1.375f;importer.spritePivot=Vector2.one*.5f;
                var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;settings.spriteAlignment=(int)SpriteAlignment.Center;importer.SetTextureSettings(settings);
                importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.npotScale=TextureImporterNPOTScale.None;
                importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
                importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=1024;
                importer.SaveAndReimport();
            }
            var frames=Frames();Check(frames.All(s=>s!=null),"13 sprites imported");
            Check(frames.All(s=>Mathf.Abs(s.bounds.size.y-1.375f)<.0001f),"original sprite height and transform scale preserved");
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Art+"StoneAngel_Loop.anim");
            bool newClip=clip==null;if(newClip)clip=new AnimationClip();clip.name="StoneAngel_Loop";clip.frameRate=12.5f;
            // Unity 的离散 Sprite 曲线自动保留最后一帧的 1/FPS，不额外追加首帧。
            var keys=Enumerable.Range(0,13).Select(i=>new ObjectReferenceKeyframe {time=i*.08f,value=frames[i]}).ToArray();
            AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),keys);
            var clipSettings=AnimationUtility.GetAnimationClipSettings(clip);clipSettings.loopTime=true;clipSettings.startTime=0;clipSettings.stopTime=1.04f;AnimationUtility.SetAnimationClipSettings(clip,clipSettings);
            if(newClip)AssetDatabase.CreateAsset(clip,Art+"StoneAngel_Loop.anim");else EditorUtility.SetDirty(clip);
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(Art+"StoneAngel.controller");
            if(controller==null)
            {
                controller=AnimatorController.CreateAnimatorControllerAtPath(Art+"StoneAngel.controller");
                controller.AddParameter("IsMoving",AnimatorControllerParameterType.Bool);controller.AddParameter("FacingX",AnimatorControllerParameterType.Float);controller.AddParameter("FacingY",AnimatorControllerParameterType.Float);
                var state=controller.layers[0].stateMachine.AddState("原 GIF 循环");state.motion=clip;controller.layers[0].stateMachine.defaultState=state;
            }
            AssetDatabase.SaveAssets();
            string controllerGuid=AssetDatabase.AssetPathToGUID(Art+"StoneAngel.controller");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(frames[0],out string spriteGuid,out long spriteId);
            string scene=File.ReadAllText(ScenePath);int edits=0;
            // 只修改两只已确认的场景实例，不保存整张场景或改共享影兽控制器。
            foreach(string id in new[]{"800571411","199719601"})
            {
                string pattern=@"(?m)^--- !u!95 &"+id+@"\r?\n.*?(?=^--- !u!|\z)";
                scene=Regex.Replace(scene,pattern,m=>{edits++;return Regex.Replace(m.Value,@"m_Controller: \{[^\r\n]+\}","m_Controller: {fileID: 9100000, guid: "+controllerGuid+", type: 2}");},RegexOptions.Singleline);
            }
            foreach(string id in new[]{"432942133","603488690"})
            {
                string pattern=@"(?m)^--- !u!1001 &"+id+@"\r?\n.*?(?=^--- !u!|\z)";
                scene=Regex.Replace(scene,pattern,m=>
                {
                    int matches=0;var result=Regex.Replace(m.Value,@"(propertyPath: m_Sprite\r?\n      value: *\r?\n      objectReference: )\{[^\r\n]+\}",s=>{matches++;return s.Groups[1].Value+"{fileID: "+spriteId+", guid: "+spriteGuid+", type: 3}";});
                    if(matches!=1)throw new Exception("实例 Sprite 覆盖数量异常: "+id);edits++;return result;
                },RegexOptions.Singleline);
            }
            Check(edits==4,"only two renderer sprite references and two animator controllers patched");
            File.WriteAllText(ScenePath,scene,new System.Text.UTF8Encoding(false));AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(ScenePath);
            var watchers=Object.FindObjectsOfType<DarknessWatcher>(true);Check(watchers.Length==2,"both confirmed stone angels found in actual scene");
            foreach(var watcher in watchers)
            {
                var animator=watcher.GetComponentInChildren<Animator>(true);var sprite=animator.GetComponent<SpriteRenderer>();
                Check(animator.runtimeAnimatorController==controller&&sprite.sprite==frames[0],"actual scene wired: "+watcher.transform.parent.name);
                Check(watcher.GetComponent<FourDirectionAnimator>().VisualAnimator==animator,"existing motion-to-animation wiring retained");
                Check(Mathf.Abs(sprite.bounds.size.y-.225f)<.0001f,"world sprite bounds retain .225 units");
                Shot(sprite,frames[0],"stone-angel-unity-first");Shot(sprite,frames[8],"stone-angel-unity-stretch");
            }
            Check(Mathf.Abs(clip.length-1.04f)<.0001f,"clip period equals source GIF 1.04 seconds; actual="+clip.length);
            SessionState.SetString("StoneAngelSetup",string.Join("\n",Results));SessionState.SetBool("StoneAngelProbe",true);EditorApplication.isPlaying=true;
        }
        private static void Shot(SpriteRenderer source,Sprite sprite,string name)
        {
            var go=new GameObject("石天使渲染检查");go.layer=31;var r=go.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sharedMaterial=source.sharedMaterial;r.color=Color.white;
            var cameraObject=new GameObject("Preview Camera");var camera=cameraObject.AddComponent<Camera>();camera.cullingMask=1<<31;
            camera.orthographic=true;camera.orthographicSize=.9f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.18f,.24f);camera.transform.position=new Vector3(0,0,-10);
            var rt=new RenderTexture(720,720,24);camera.targetTexture=rt;camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            var image=new Texture2D(720,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,720,720),0,0);image.Apply();File.WriteAllBytes("../"+name+".png",image.EncodeToPNG());
            RenderTexture.active=previous;Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(go);Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);
        }
        private static void State(PlayModeStateChange state)
        {
            if(!SessionState.GetBool("StoneAngelProbe",false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){Results.Clear();Results.Add(SessionState.GetString("StoneAngelSetup",""));_started=EditorApplication.timeSinceStartup;_step=0;Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("StoneAngelProbe",false);EditorApplication.Exit(SessionState.GetBool("StoneAngelPass",false)?0:1);}
        }
        private static void Log(string m,string st,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)Errors.Add(m+"\n"+st);}
        private static void Tick()
        {
            if(EditorApplication.timeSinceStartup-_started<1.5)return;
            try
            {
                if(_step==0)
                {
                    var frames=Frames();var watchers=Object.FindObjectsOfType<DarknessWatcher>(true);
                    foreach(var watcher in watchers)
                    {
                        var animator=watcher.GetComponentInChildren<Animator>(true);var image=animator.GetComponent<SpriteRenderer>();
                        for(int i=0;i<13;i++){animator.Play(0,0,(i*.08f+.001f)/1.04f);animator.Update(0);Check(image.sprite==frames[i],"runtime source frame "+i+" on "+watcher.transform.parent.name);}
                        animator.Play(0,0,1.0001f);animator.Update(0);Check(image.sprite==frames[0],"runtime loop returns to frame zero");
                        Check(animator.updateMode==AnimatorUpdateMode.Normal&&animator.cullingMode==AnimatorCullingMode.AlwaysAnimate,"existing pause and hidden-animation policy retained");
                        _animator=animator;
                    }
                    Time.timeScale=0;_pausedSprite=_animator.GetComponent<SpriteRenderer>().sprite;_step=1;_started=EditorApplication.timeSinceStartup;return;
                }
                Check(_animator.GetComponent<SpriteRenderer>().sprite==_pausedSprite,"animation freezes with world pause");
            }
            catch(Exception e){Errors.Add(e.ToString());}
            Time.timeScale=1;EditorApplication.update-=Tick;Application.logMessageReceived-=Log;
            File.WriteAllLines("../stone-angel-validation.txt",Results.Concat(Errors));SessionState.SetBool("StoneAngelPass",Errors.Count==0);EditorApplication.isPlaying=false;
        }
    }
}
