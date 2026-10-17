using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Audio;
using Perception.Level01;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class ScopedMainCgMusicChecks
    {
        static string output;
        public static readonly List<string> Results = new List<string>();
        public static IEnumerator ComicRuntime()
        {
            var cg=Object.FindObjectOfType<Level01VisionCgSequence>(true);
            var comic=Object.FindObjectOfType<Level01ComicSequence>(true);
            var music=Object.FindObjectOfType<MusicManager>();
            var senses=Object.FindObjectOfType<PlayerController>().GetComponent<SenseController>();
            senses.RestoreUnlocked(SenseKind.None);Time.timeScale=0;AudioListener.pause=true;
            Check(cg.Begin(),"第一关CG在暂停时成功启动");yield return Wait(.6f);
            Check(music.CurrentCueId=="L01_VISION_ON_loop_file" && Get<AudioSource[]>(music,"_sources").Any(a=>a.ignoreListenerPause),"CG使用第一关音乐库曲目，未解锁听觉与暂停期间仍播放");
            cg.Tick(.6f);
            var images=Get<RawImage[]>(comic,"_images");
            var people=Get<RawImage[]>(comic,"_people");
            var left=Get<RectTransform>(comic,"_pageOne");var right=Get<RectTransform>(comic,"_pageTwo");
            var invert=Get<Material>(comic,"_invertMaterial");
            Check(invert!=null && invert.shader.isSupported && !ShaderUtil.ShaderHasError(invert.shader) && images.All(i=>i.material==invert) && people.All(i=>i.material==invert),"所有漫画背景与完整人物统一反色，Shader无编译错误");
            Check(images[0].color.a>.99f && images[1].color.a<.01f && images[2].color.a<.01f && left.anchoredPosition.x<0 && !right.gameObject.activeSelf,"第一页在左半侧逐格出现");
            SaveComic(comic,"comic-left-first");
            Check(Get<Canvas>(comic,"_canvas").GetComponentsInChildren<Button>(true).Length==0,"漫画无继续、跳过按钮，不读取翻页输入");
            cg.Tick(1.5f);Check(images[1].color.a>.99f && images[2].color.a<.01f,"按时间仅揭示下一格");
            cg.Tick(4f);SaveComic(comic,"comic-left-full");
            cg.Tick(4f);cg.Tick(.6f);
            Check(comic.CurrentPage==2 && images[4].color.a>.99f && images[5].color.a<.01f && left.gameObject.activeSelf && right.gameObject.activeSelf && right.anchoredPosition.x>0,"第二页在右侧出现，保留左侧完整第一页");
            cg.Tick(3f);SaveComic(comic,"comic-spread");
            SaveComic(comic,"comic-spread-ipad",1600,1200);
            SaveComic(comic,"comic-spread-wide",2520,1080);
            Check(left.anchoredPosition.x<0 && right.anchoredPosition.x>0 && Mathf.Approximately(Get<RectTransform>(comic,"_viewport").rect.width/Get<RectTransform>(comic,"_viewport").rect.height,16f/9f),"iPad与宽屏保持16:9取景框及左右双页，不拉伸原画");
            Check(images.Skip(5).Take(8).All(i=>i.color.a>.99f && i.rectTransform.localRotation==Quaternion.identity),"第二页下格拼片一同静态显示，没有乱转");
            cg.Tick(4f);cg.Tick(.6f);SaveComic(comic,"courtyard-top");
            var page=Get<RectTransform>(comic,"_pageThree");var viewport=Get<RectTransform>(comic,"_viewport");
            float top=page.anchoredPosition.y;
            Check(comic.CurrentPage==3 && top<0 && !left.gameObject.activeSelf && !right.gameObject.activeSelf && page.localScale.x>left.localScale.x*2,"庭院单独放大，镜头从页面顶端开始");
            Check(images[13].transform.parent==people[3].transform.parent && viewport.GetComponent<RectMask2D>()!=null,"完整人物与背景同级同步平移，画面裁在横版取景框内");
            Check(Get<Image>(comic,"_background").color==Color.black,"无全屏白底或闪白");
            cg.Tick(4.4f);SaveComic(comic,"courtyard-middle");float middle=page.anchoredPosition.y;
            cg.Tick(4.6f);SaveComic(comic,"courtyard-bottom");
            Check(top<middle && middle<page.anchoredPosition.y && page.anchoredPosition.y>0 && page.localRotation==Quaternion.identity,"镜头平稳从顶到底，只纵向移动，不旋转");
            cg.Tick(.41f);
            var image=Get<RawImage>(cg,"_image");var material=image.material;var fade=Get<CanvasGroup>(comic,"_fade");
            Check(cg.CurrentStage==Level01VisionCgSequence.Stage.ComicToPortrait && fade.alpha==1 && image.enabled && material.GetFloat("_Opacity")==1,"转场首帧保留庭院，彩色拾光立绘在其下方准备完成");
            Check(!Get<ScreenTextPresenter>(cg,"_text").HasPendingMessages && !cg.RevealRequested && Time.timeScale==0,"渐变期间不提前字幕、不解锁、不恢复操作");
            cg.Tick(.55f);Check(fade.alpha>.45f && fade.alpha<.55f,"1.1秒交叉淡化中点透明度约一半");SaveBlend(cg,comic,"transition-middle");
            cg.Tick(.56f);SavePortrait(cg,"light-portrait");
            Check(cg.CurrentStage==Level01VisionCgSequence.Stage.BurstText && !Get<Canvas>(comic,"_canvas").gameObject.activeSelf && material.GetFloat("_HandsBlend")==0 && material.GetFloat("_Reveal")==0 && music.CurrentCueId=="L01_VISION_ON_loop_file","渐变结束进入原拾光立绘字幕，漫画隐藏，第一关配乐连续");
            cg.Cancel();yield return Wait(.7f);
            Check(music.CurrentCueId!="L01_VISION_ON_loop_file" && !comic.IsPlaying,"取消清理画面与音乐覆盖");
            Check(cg.Begin(),"取消后可重播");cg.Tick(9);cg.Tick(7);cg.Tick(11);cg.Tick(.55f);cg.Cancel();
            Check(!Get<Canvas>(comic,"_canvas").gameObject.activeSelf && !cg.RevealRequested,"渐变中途取消也隐藏漫画且不提交视觉");
            Time.timeScale=1;AudioListener.pause=false;yield return Wait(.2f);

        }
        // 聚焦首关回归，不运行其他关卡或保存场景。
        static double comicStarted;
        static bool comicRunning;
        public static void RunBatch()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/GitHubMerge_20261017/Project/"))throw new Exception("仅允许隔离验证工程运行。");
            var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-playtestOutput");
            output=at>=0?args[at+1]:"Logs/FirstLightChecks";Directory.CreateDirectory(output);Results.Clear();
            SaveRepository.EditorTestDirectory=Path.GetFullPath(Path.Combine(output,"Saves"));SaveSession.SelectSlot(0);SaveSession.FinishLaunch();
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            typeof(LevelFlow).GetField("_skipOpening",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(Object.FindObjectOfType<LevelFlow>(true),true);
            Time.timeScale=1;AudioListener.pause=false;comicRunning=false;comicStarted=EditorApplication.timeSinceStartup;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update+=ComicBatchTick;EditorApplication.EnterPlaymode();
        }
        static readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
        static int lastFrame = -1;
        static void ComicBatchTick()
        {
            if(EditorApplication.timeSinceStartup-comicStarted>150){ComicBatchFinish(new Exception("CG音乐验证超时"));return;}
            if(!EditorApplication.isPlaying)return;
            if(!comicRunning)
            {
                var flow=Object.FindObjectOfType<LevelFlow>();if(flow==null || flow.CurrentPhase!=LevelFlow.Phase.Playing)return;
                comicRunning=true;routines.Clear();routines.Push(FocusedComicChecks());lastFrame=-1;
            }
            if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
            try
            {
                // 仅编辑器逐帧驱动，不向游戏对象挂编辑器 MonoBehaviour。
                for(int i=0;i<64;i++)
                {
                    if(routines.Count==0){ComicBatchFinish(null);return;}
                    var current=routines.Peek();
                    if(!current.MoveNext()){routines.Pop();continue;}
                    if(current.Current is IEnumerator nested){routines.Push(nested);continue;}
                    return;
                }
                throw new Exception("验收迭代嵌套过深");
            }
            catch(Exception error){ComicBatchFinish(error);}
        }
        static IEnumerator FocusedComicChecks()
        {
            yield return ComicRuntime();
            var flow=Object.FindObjectOfType<SenseUnlockFlow>();
            var presentation=Object.FindObjectOfType<SenseUnlockPresentation>();
            var cg=Object.FindObjectOfType<Level01VisionCgSequence>();
            var comic=Object.FindObjectOfType<Level01ComicSequence>();
            var senses=Object.FindObjectOfType<PlayerController>().GetComponent<SenseController>();
            var hud=Get<Canvas[]>(presentation,"_gameplayCanvases");var originalHud=hud.Select(c=>c!=null && c.enabled).ToArray();
            var pickup=Object.FindObjectsOfType<SensePickup>(true).First(p=>p.Sense==SenseKind.Vision);
            Get<ScreenTextPresenter>(cg,"_text").ConfigureTiming(1000,.1f,.05f,0);
            senses.RestoreUnlocked(SenseKind.None);Time.timeScale=1;AudioListener.pause=false;
            int reveals=0;presentation.RevealWorld+=()=>reveals++;
            Check(flow.TryBegin(pickup,SenseKind.Vision,true),"真实拾取流程成功启动自动漫画");
            while(cg.CurrentStage!=Level01VisionCgSequence.Stage.ComicIntro)yield return null;
            while(cg.CurrentStage==Level01VisionCgSequence.Stage.ComicIntro || cg.CurrentStage==Level01VisionCgSequence.Stage.ComicToPortrait)
            {
                if(!flow.IsPresenting || Time.timeScale!=0 || hud.Any(c=>c!=null && c.enabled))throw new Exception("漫画中提前恢复操作或HUD");
                yield return null;
            }
            Check(cg.CurrentStage==Level01VisionCgSequence.Stage.BurstText && flow.IsPresenting && !senses.IsUnlocked(SenseKind.Vision) && hud.All(c=>c==null || !c.enabled),"实际自动漫画及渐变全程暂停，立绘字幕阶段继续隐藏HUD，不提前解锁");
            while(flow.IsPresenting)yield return null;
            Check(cg.FinishedNormally && presentation.FinishedNormally && reveals==1 && senses.IsUnlocked(SenseKind.Vision),"立绘之后原字幕和手图正常结束，视觉仅提交一次");
            Check(Time.timeScale==1 && !AudioListener.pause && hud.Select((c,i)=>c==null || c.enabled==originalHud[i]).All(v=>v),"全部CG结束才恢复世界与原HUD状态");
            yield return Wait(.8f);
            var music=Object.FindObjectOfType<MusicManager>();
            Check(string.IsNullOrEmpty(music.CurrentCueId) && Get<AudioSource[]>(music,"_sources").All(s=>!s.isPlaying),"CG正常完成后第一关配乐淡出停止");
            senses.RestoreUnlocked(SenseKind.None);
            Check(flow.TryBegin(pickup,SenseKind.Vision,true),"重复验收可重新开始");
            while(cg.CurrentStage!=Level01VisionCgSequence.Stage.ComicIntro)yield return null;
            presentation.Cancel();yield return null;
            Check(!flow.IsPresenting && !comic.IsPlaying && !senses.IsUnlocked(SenseKind.Vision) && Time.timeScale==1,"漫画被外层取消可恢复暂停且不错误提交感官");
            var player=Object.FindObjectOfType<PlayerController>();player.GetComponent<Health>().Revive(120);
            senses.RestoreUnlocked(SenseKind.Vision|SenseKind.Hearing|SenseKind.Touch|SenseKind.Smell);
            senses.TrySetEnabled(SenseKind.Hearing,true);
            var director=Object.FindObjectOfType<GameplayAudioDirector>();
            var respawn=Object.FindObjectOfType<PlayerRespawn>();
            var bindings=Get<Array>(director,"_rooms");
            string[] expected={"","L02_NORMAL_cue_file","BGM_L03_UNDERGROUND_SNOW","BGM_L03_UNDERGROUND_SNOW","NEW_L04_THEME"};
            for(int i=0;i<expected.Length;i++)
            {
                Check(respawn.TrySetRespawnPoint(player,Get<Transform>(bindings.GetValue(i),"_checkpoint")),"实际检查点事件切换音乐："+i);
                yield return Wait(.8f);
                Check((music.CurrentCueId??"")==expected[i],"对应关卡实际音乐正确："+i+" / "+expected[i]);
            }
            var returnPoints=Get<Transform[]>(bindings.GetValue(2),"_additionalCheckpoints");
            Check(respawn.TrySetRespawnPoint(player,returnPoints[0]),"第三关返回别名检查点提交");yield return Wait(.8f);
            Check(music.CurrentCueId=="BGM_L03_UNDERGROUND_SNOW","返回第三关后恢复地下主题音乐");
            Check(Object.FindObjectOfType<LevelProjectileActivation>()!=null,"同学新版关卡弹幕控制器保留并运行");

        }
        static void ComicBatchFinish(Exception error)
        {
            EditorApplication.update-=ComicBatchTick;
            if(error!=null){Results.Add(error.ToString());Debug.LogException(error);}
            File.WriteAllLines(Path.Combine(output,"checks.txt"),Results);
            File.WriteAllText(Path.Combine(output,"result.txt"),error==null?"PASS":"FAIL");EditorApplication.Exit(error==null?0:1);
        }
        static void SaveBlend(Level01VisionCgSequence cg,Level01ComicSequence comic,string name)
        {
            var original=Get<RawImage>(cg,"_image").GetComponentInParent<Canvas>();
            var mode=original.renderMode;var previous=original.worldCamera;float distance=original.planeDistance;
            var camera=Get<Camera>(Object.FindObjectOfType<SenseUnlockPresentation>(),"_viewCamera");
            try {original.renderMode=RenderMode.ScreenSpaceCamera;original.worldCamera=camera;original.planeDistance=2;
                File.WriteAllBytes(Path.Combine(output,name+".png"),Capture(camera,Get<Canvas>(comic,"_canvas"),1920,1080));}
            finally {original.renderMode=mode;original.worldCamera=previous;original.planeDistance=distance;}
        }
        static void SavePortrait(Level01VisionCgSequence cg,string name)
        {
            var image=Get<RawImage>(cg,"_image");var canvas=image.GetComponentInParent<Canvas>();
            var camera=Object.FindObjectOfType<SenseUnlockPresentation>();
            File.WriteAllBytes(Path.Combine(output,name+".png"),Capture(Get<Camera>(camera,"_viewCamera"),canvas,1920,1080));
        }
        static void SaveComic(Level01ComicSequence comic,string name,int width=1920,int height=1080)
        {
            var canvas=Get<Canvas>(comic,"_canvas");var go=new GameObject("QA Comic Camera",typeof(Camera));var camera=go.GetComponent<Camera>();
            camera.cullingMask=1<<5;camera.backgroundColor=Color.black;camera.clearFlags=CameraClearFlags.SolidColor;
            File.WriteAllBytes(Path.Combine(output,name+".png"),Capture(camera,canvas,width,height));Object.DestroyImmediate(go);
        }
        static byte[] Capture(Camera cam,Canvas canvas,int width,int height)
        {
            var old=RenderTexture.active;var rt=new RenderTexture(width,height,24);var target=cam.targetTexture;
            var mode=canvas!=null?canvas.renderMode:RenderMode.ScreenSpaceOverlay;var previousCamera=canvas!=null?canvas.worldCamera:null;
            float distance=canvas!=null?canvas.planeDistance:0;
            try{
                cam.targetTexture=rt;
                if(canvas!=null){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;}
                Canvas.ForceUpdateCanvases();
                if(canvas!=null){var c=Object.FindObjectOfType<Level01ComicSequence>();if(c!=null)c.Tick(0);Canvas.ForceUpdateCanvases();}
                var activeCg=Object.FindObjectOfType<Level01VisionCgSequence>();
                if(activeCg!=null && activeCg.IsPlaying)typeof(Level01VisionCgSequence).GetMethod("UpdateAspect",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(activeCg,null);
                cam.Render();RenderTexture.active=rt;
                var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                var data=image.EncodeToPNG();Object.DestroyImmediate(image);return data;
            }finally{if(canvas!=null){canvas.renderMode=mode;canvas.worldCamera=previousCamera;canvas.planeDistance=distance;}cam.targetTexture=target;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);}
        }
        static T Get<T>(object o,string field)=>(T)o.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
        static IEnumerator Wait(float seconds){double until=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<until)yield return null;}
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);Results.Add("PASS "+message);Debug.Log("PRESENTATION_REVISION: "+message);}
    }
}
