using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Perception.UI;
using Perception.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class CreditsRevisionChecks
    {
        static string output;
        static double started;
        static bool running;
        static readonly List<string> results = new List<string>();
        public static void Run()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/Project/")) throw new Exception("仅允许隔离验证工程");
            var args = Environment.GetCommandLineArgs(); output = args[Array.IndexOf(args,"-playtestOutput")+1];Directory.CreateDirectory(output);
            SaveRepository.EditorTestDirectory = Path.Combine(output,"Saves");SaveSession.SelectSlot(0);SaveSession.FinishLaunch();
            EditorSceneManager.OpenScene("Assets/Scenes/Start Scene.unity");
            started=EditorApplication.timeSinceStartup;running=false;results.Clear();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update+=Poll;EditorApplication.EnterPlaymode();
        }
        static void Poll()
        {
            if (EditorApplication.timeSinceStartup-started>100) {Finish(new Exception("制作名单验证超时"));return;}
            if (!EditorApplication.isPlaying || running) return;
            running=true;new GameObject("Credits QA").AddComponent<RevisionCheckRunner>().Run(Checks(),Finish);
        }
        static IEnumerator Checks()
        {
            yield return null;
            var panel=Object.FindObjectOfType<CreditsPanel>();
            Check(panel!=null && !panel.IsOpen,"标题初始不打开名单");
            var icon=Get<RawImage>(panel,"_icon");
            Check(icon!=null && icon.texture==AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/AppIcon/Piror.png") && panel.Entry.targetGraphic==icon,"原游戏图标作为制作名单入口，不再显示黑色四字");
            foreach(Transform child in panel.Entry.transform) if(child.name=="Credits Lettering") Check(!child.gameObject.activeSelf,"旧入口字图已隐藏");
            Capture(panel,"title-icon",1920,1080);
            panel.Entry.onClick.Invoke();yield return null;
            Check(panel.IsOpen,"点击原按钮事件打开名单");
            var text=Get<TMP_Text>(panel,"_content");var expected=Get<string>(panel,"_credits");
            string original=File.ReadAllText(Path.Combine(Path.GetDirectoryName(output),"credits-original.txt")).Replace("\r\n","\n");
            Check(text.text==original && expected==original && text.text.Contains("UI\n阿妍") && !text.text.Contains("UI\n喝彩"),"五位成员长篇原文逐字保留，UI署名阿妍");
            var scroll=Get<ScrollRect>(panel,"_scroll");
            Check(scroll.vertical && !scroll.horizontal && scroll.viewport.GetComponent<RectMask2D>()!=null,"名单具有独立纵向阅读区域");
            Check(Get<GameObject>(panel,"_root").GetComponent<Image>().color.a==1,"名单模态不透出背后可读的标题按钮");
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1920,864),new Vector2Int(1600,1200)})
            {
                scroll.verticalNormalizedPosition=1;Capture(panel,"credits-top-"+size.x+"x"+size.y,size.x,size.y);
                yield return null;
                Check(text.rectTransform.rect.height>scroll.viewport.rect.height && text.enableWordWrapping && text.overflowMode==TextOverflowModes.Overflow,"长文完整排版并可滚动："+size);
                scroll.verticalNormalizedPosition=0;Capture(panel,"credits-bottom-"+size.x+"x"+size.y,size.x,size.y);
                yield return null;
                Check(scroll.verticalNormalizedPosition<.01f,"可读到策划署名末尾："+size);
            }
            scroll.verticalNormalizedPosition=1;
            scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-3)});
            Check(scroll.verticalNormalizedPosition<1,"鼠标滚轮确实推进名单");
            var pointer=new PointerEventData(EventSystem.current){position=new Vector2(600,400),button=PointerEventData.InputButton.Left};
            scroll.OnBeginDrag(pointer);pointer.position+=Vector2.up*120;scroll.OnDrag(pointer);scroll.OnEndDrag(pointer);
            Check(scroll.content.anchoredPosition.y>0,"原生拖拽可移动内容，支持触屏同一路径");
            Get<Button>(panel,"_close").onClick.Invoke();yield return null;
            Check(!panel.IsOpen && EventSystem.current.currentSelectedGameObject==panel.Entry.gameObject,"返回关闭名单并恢复入口焦点");
            panel.Open();yield return null;Check(scroll.verticalNormalizedPosition>.99f,"重新打开回到顶部");panel.Close();
            File.WriteAllText(Path.Combine(output,"text-audit.txt"),"名单功能文字：制作名单(4)+程序(2)+美术(2)+UI(2)+策划(2)+返回(2)=14。\n用户明确提供的署名叙述按原文完整显示，内容不删减。\n"+original);
        }
        static void Capture(CreditsPanel panel,string name,int width,int height)
        {
            var canvas=panel.Entry.GetComponentInParent<Canvas>();var previous=canvas.worldCamera;var mode=canvas.renderMode;float plane=canvas.planeDistance;
            var go=new GameObject("Credits Capture",typeof(Camera));var cam=go.GetComponent<Camera>();cam.cullingMask=1<<5;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;
            var rt=new RenderTexture(width,height,24);var old=RenderTexture.active;
            try {
                cam.targetTexture=rt;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
                Canvas.ForceUpdateCanvases();typeof(CreditsPanel).GetMethod("UpdateLayout",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,new object[]{true});Canvas.ForceUpdateCanvases();
                foreach(var graphic in canvas.GetComponentsInChildren<Graphic>()) graphic.SetAllDirty();
                Canvas.ForceUpdateCanvases();Get<TMP_Text>(panel,"_content").ForceMeshUpdate(true,true);cam.Render();RenderTexture.active=rt;
                var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);
            } finally {canvas.renderMode=mode;canvas.worldCamera=previous;canvas.planeDistance=plane;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
        static T Get<T>(object o,string field)=>(T)o.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);results.Add("PASS "+message);Debug.Log("CREDITS_REVISION: "+message);}
        static void Finish(Exception error)
        {
            EditorApplication.update-=Poll;if(error!=null){results.Add(error.ToString());Debug.LogException(error);}
            File.WriteAllLines(Path.Combine(output,"checks.txt"),results);File.WriteAllText(Path.Combine(output,"result.txt"),error==null?"PASS":"FAIL");EditorApplication.Exit(error==null?0:1);
        }
    }
}
