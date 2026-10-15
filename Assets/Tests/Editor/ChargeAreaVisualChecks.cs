using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离主场景接线并在 Play Mode 检查纯表现状态，不改变原蓄力规则。</summary>
    public static class ChargeAreaVisualChecks
    {
        private static double _start;
        private static bool _tested;
        private static int _exitCode;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Run()
        {
            Level05TilemapMigration.RequireIsolated();
            Directory.CreateDirectory("Logs/ChargeOutline");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
            var snapshot = Level05TilemapMigration.Components(scene).ToDictionary(c => c,c => EditorJsonUtility.ToJson(c));
            ChargeAreaVisualSetup.Install();
            foreach (var p in snapshot) Check(p.Key != null && EditorJsonUtility.ToJson(p.Key) == p.Value,"原组件未改变："+p.Key);
            Check(EditorSceneManager.SaveScene(scene),"场景保存");
            _start=EditorApplication.timeSinceStartup;_tested=false;_exitCode=0;
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=OnState;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (_tested) return;
            try
            {
                if (EditorApplication.timeSinceStartup-_start>90) throw new Exception("Play 检查超时");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup-_start<3) return;
                var visual=Object.FindObjectOfType<ChargeAreaVisual>();
                if (visual==null) return;
                Time.timeScale=0;
                var charge=visual.GetComponent<DualPlateCharge>();
                var area=visual.GetComponent<BoxCollider2D>();
                var a=(PressurePlate)typeof(DualPlateCharge).GetField("_plateA",Private).GetValue(charge);
                var b=(PressurePlate)typeof(DualPlateCharge).GetField("_plateB",Private).GetValue(charge);
                var line=visual.GetComponentsInChildren<LineRenderer>(true).Single(l=>l.name=="Charge Area Outline");
                Action refresh=()=>typeof(ChargeAreaVisual).GetMethod("LateUpdate",Private).Invoke(visual,null);
                Action<float> progress=v=>typeof(DualPlateCharge).GetField("_progress",Private).SetValue(charge,v);
                SetPressed(a,false);SetPressed(b,false);refresh();Check(!line.enabled,"未激活隐藏");
                SetPressed(a,true);refresh();Check(!line.enabled,"单板隐藏");
                SetPressed(b,true);progress(0);refresh();Check(line.enabled,"双板激活显示");
                Color empty=line.startColor;
                Check(Vector3.Distance(line.GetPosition(0),(Vector3)(area.offset-area.size*.5f))<.00001f,"按真实 Offset 和 Size 对齐");
                Capture(visual,area,"empty");
                progress(.5f);refresh();Color half=line.startColor;
                progress(1);refresh();Color full=line.startColor;
                Check(empty.a<half.a && half.a<full.a && empty.grayscale<half.grayscale && half.grayscale<full.grayscale,"随进度单调变亮");
                Capture(visual,area,"full");
                progress(.2f);refresh();Check(line.startColor.a<half.a,"进度回退变暗");
                Color paused=line.startColor;refresh();Check(line.startColor==paused,"暂停无漂移");
                var originalSize=area.size;var originalOffset=area.offset;
                area.size=new Vector2(4,3);area.offset=new Vector2(.2f,-.4f);refresh();
                Check(Vector3.Distance(line.GetPosition(2),(Vector3)(area.offset+area.size*.5f))<.00001f,"调整区域尺寸跟随");
                area.size=originalSize;area.offset=originalOffset;
                visual.enabled=false;Check(!line.enabled,"组件禁用隐藏");
                visual.enabled=true;refresh();
                Check(visual.GetComponentsInChildren<LineRenderer>(true).Count(l=>l.name.StartsWith("Charge Area"))==2,"反复启用不重复创建");
                SetPressed(b,false);refresh();Check(!line.enabled,"板失活隐藏");
                SetPressed(b,true);charge.RestoreCompleted();refresh();Check(line.startColor==full,"恢复完成状态显示满亮度");
                area.enabled=false;refresh();Check(!line.enabled,"区域禁用隐藏");area.enabled=true;
                File.WriteAllText("Logs/ChargeOutline/result.txt","CHARGE_OUTLINE_PASS：真实主场景接线、激活/失活、进度亮度及回退、暂停、碰撞箱尺寸与偏移、禁用重启、恢复完成状态通过；原组件数据未修改。");
                _tested=true;EditorApplication.ExitPlaymode();
            }
            catch(Exception e)
            {
                _exitCode=1;_tested=true;File.WriteAllText("Logs/ChargeOutline/result.txt",e.ToString());Debug.LogException(e);
                if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); else EditorApplication.Exit(1);
            }
        }

        private static void Capture(ChargeAreaVisual visual,BoxCollider2D area,string name)
        {
            var maps=Object.FindObjectsOfType<Tilemap>(true).Where(m=>m.name=="L05_地面"||m.name=="L05_墙体外观");
            var renderers=maps.Select(m=>(Renderer)m.GetComponent<TilemapRenderer>())
                .Concat(visual.GetComponentsInChildren<LineRenderer>(true).Where(l=>l.name.StartsWith("Charge Area"))).ToArray();
            typeof(Level05TilemapChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{renderers,new Bounds(area.bounds.center,new Vector3(6,3.75f,0)),"charge-"+name});
        }

        private static void SetPressed(PressurePlate plate,bool value)=>typeof(PressurePlate).GetProperty("IsPressed").SetValue(plate,value);
        private static void Check(bool condition,string message) { if(!condition) throw new Exception(message); }
        private static void OnState(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode || !_tested) return;
            EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=OnState;
            EditorApplication.Exit(_exitCode);
        }
    }
}
