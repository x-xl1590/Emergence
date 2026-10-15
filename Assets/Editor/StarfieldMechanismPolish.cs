using System;
using System.IO;
using System.Linq;
using Perception.World;
using Perception.Player;
using Perception.Ending;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Perception.Starfield.EditorTools
{
    public static class StarfieldMechanismPolish
    {
        static void Set(Object o,string f,object v)=>StarfieldMechanismUpgrade.Set(o,f,v);
        static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/"))throw new Exception("隔离工程专用");
            var scene=EditorSceneManager.OpenScene(StarfieldSceneBuilder.ScenePath);
            var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            var finale=all.First(t=>t.name=="Finale_180秒三阶段");var exploration=all.First(t=>t.name=="Exploration_星野机关");
            var waves=finale.GetComponent<StarfieldFinalWaves>();
            var shadow=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/Shadow/walk_black.png").OfType<Sprite>().OrderBy(s=>s.name).First();Set(waves,"_shadowSprite",shadow);
            foreach(var emitter in exploration.GetComponentsInChildren<StarfieldWeatherEmitter>(true))
            {
                string type=emitter.name.StartsWith("E1")?"Star":emitter.name.StartsWith("雪")?"Snow":emitter.name.StartsWith("花")?"Petal":"Rain";
                string path="Assets/Data/Starfield/"+type+"Projectile.prefab";
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(asset==null)
                {
                    var copy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/AmbientProjectile.prefab"));copy.name=type+"Projectile";
                    var visual=copy.GetComponent<AmbientProjectileVisual>();Set(visual,"_dimensions",type=="Rain"?new Vector2(.07f,.24f):type=="Star"?new Vector2(.15f,.24f):new Vector2(.15f,.15f));Set(visual,"_initialAngleRange",type=="Rain"||type=="Star"?Vector2.zero:new Vector2(0,360));
                    asset=PrefabUtility.SaveAsPrefabAsset(copy,path);Object.DestroyImmediate(copy);
                }
                emitter.Prefab=asset.GetComponent<AmbientProjectile>();EditorUtility.SetDirty(emitter);
            }
            foreach(var source in exploration.GetComponentsInChildren<SoundEmitter>(true).Where(s=>s.name=="A1_声源"||s.name=="A2_声源"))Set(source,"_radius",14f);
            var view=finale.GetComponentInChildren<EndingView>(true);Set(view,"_deathDescription","");Set(view,"_chooseHeading","舍弃感官");Set(view,"_chooseDescription","不可恢复");Set(view,"_confirmDescription","");
            var battle=finale.GetComponentInChildren<EndingBattle>(true);
            var canvasObject=new GameObject("终局准备规则",typeof(Canvas),typeof(CanvasScaler));canvasObject.transform.SetParent(finale,false);var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
            var scaler=canvasObject.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var labelObject=new GameObject("规则",typeof(RectTransform),typeof(TextMeshProUGUI));labelObject.transform.SetParent(canvasObject.transform,false);var label=labelObject.GetComponent<TextMeshProUGUI>();label.font=finale.GetComponentsInChildren<TMP_Text>(true).First(t=>t.font!=null).font;label.fontSize=32;label.text="坚持三阶段，失败可舍弃感官";label.alignment=TextAlignmentOptions.Center;label.color=new Color(1,.88f,.61f);label.raycastTarget=false;label.rectTransform.anchorMin=new Vector2(.1f,.76f);label.rectTransform.anchorMax=new Vector2(.9f,.86f);label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            var prep=canvasObject.AddComponent<StarfieldPreparation>();Set(prep,"_battle",battle);Set(prep,"_label",label);
            File.WriteAllLines("../starfield-renderer-audit.txt",all.SelectMany(t=>t.GetComponents<Renderer>()).Where(r=>r.enabled).Select(r=>PathOf(r.transform)+" active="+r.gameObject.activeInHierarchy+" pos="+r.transform.position+" sprite="+(r is SpriteRenderer sr?AssetDatabase.GetAssetPath(sr.sprite):r.GetType().Name)));
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Debug.Log("STARFIELD_POLISH_PASS");EditorApplication.Exit(0);
        }
    }
}