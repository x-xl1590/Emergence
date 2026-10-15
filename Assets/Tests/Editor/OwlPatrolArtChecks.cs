using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Perception.AI;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离验证新拖出的预制体实际四向行走、停步与暂停，不改玩家场景。</summary>
    public static class OwlPatrolArtChecks
    {
        private static readonly string[] Names = { "Down", "Up", "Left", "Right" };
        private static readonly Vector2[] Directions = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly List<string> Errors = new List<string>();
        private static int _stage, _direction;
        private static double _started, _until;
        private static FourDirectionAnimator _driver;
        private static ActorMotor2D _motor;
        private static SpriteRenderer _renderer;
        private static Camera _camera;
        private static Sprite _pausedSprite;
        private static Vector2 _pausedPosition;

        public static void RunBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/Logs/"))
                throw new InvalidOperationException("只能在隔离验证工程运行。");
            EditorSceneManager.OpenScene(SaveSystemSetup.GameScene);
            OwlPatrolArtSetup.ValidateAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/PatrollingWatcher.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            root.name = "Owl Animation Probe";
            // 验证动画只由真实运动驱动，不让巡逻与测试输入同时写移动意图。
            root.GetComponentInChildren<EnemyBrain>().enabled=false;
            root.GetComponentInChildren<VisionLink>().enabled=false;
            var camera = new GameObject("Art Camera",typeof(Camera)).GetComponent<Camera>();
            camera.orthographic=true; camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.09f,.12f,.13f,1f);
            Time.timeScale=1f;
            _stage=0; _direction=0; Errors.Clear();
            _started=EditorApplication.timeSinceStartup;
            Application.logMessageReceived+=OnLog;
            EditorApplication.update+=Tick;
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                double now=EditorApplication.timeSinceStartup;
                if(now-_started>60) throw new Exception("猫头鹰动画回归超时。");
                if(!EditorApplication.isPlaying) return;
                if(_stage==0)
                {
                    _driver=Object.FindObjectOfType<FourDirectionAnimator>();
                    _motor=_driver.GetComponent<ActorMotor2D>();
                    _renderer=_driver.VisualAnimator.GetComponent<SpriteRenderer>();
                    _camera=Object.FindObjectOfType<Camera>();
                    _renderer.enabled=true;
                    _renderer.sharedMaterial=new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
                    Directory.CreateDirectory("Logs/OwlArtChecks");
                    BeginDirection(now);
                }
                if(_stage==1)
                {
                    if(_renderer.sprite.name.StartsWith("Owl_"+Names[_direction]+"_")) Seen.Add(_renderer.sprite.name);
                    if(now<_until) return;
                    Check(_driver.IsMoving && _driver.FacingDirection==Directions[_direction],"真实移动方向未驱动动画");
                    Check(Seen.Count==3,"方向 "+Names[_direction]+" 未播放全部三帧："+string.Join(",",Seen));
                    Capture(Names[_direction]);
                    _motor.Stop(); _until=now+.3d; _stage=2;
                }
                else if(_stage==2 && now>=_until)
                {
                    Check(!_driver.IsMoving && _renderer.sprite.name=="Owl_"+Names[_direction]+"_0","停步没有保留当前方向首帧");
                    if(++_direction<4) BeginDirection(now);
                    else
                    {
                        _motor.SetMoveIntent(Vector2.down); _until=now+.3d; _stage=3;
                    }
                }
                else if(_stage==3 && now>=_until)
                {
                    Time.timeScale=0f; _pausedSprite=_renderer.sprite;
                    _pausedPosition=_driver.GetComponent<Rigidbody2D>().position;
                    _until=now+.3d; _stage=4;
                }
                else if(_stage==4 && now>=_until)
                {
                    Check(_renderer.sprite==_pausedSprite && _driver.GetComponent<Rigidbody2D>().position==_pausedPosition,"暂停期间仍切帧或移动");
                    Finish(null);
                }
            }
            catch(Exception error) { Finish(error); }
        }

        private static void BeginDirection(double now)
        {
            Seen.Clear(); _motor.SetMoveIntent(Directions[_direction]); _until=now+.9d; _stage=1;
        }

        private static void Capture(string name)
        {
            _camera.transform.position=_renderer.bounds.center+Vector3.back*10f;
            _camera.orthographicSize=_renderer.bounds.size.y*.57f;
            _camera.aspect=1f;
            var target=new RenderTexture(512,512,24); target.Create();
            var previous=RenderTexture.active;
            bool asyncCompilation=ShaderUtil.allowAsyncCompilation;
            Texture2D image=null;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(_camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination=target });
                RenderTexture.active=target;
                image=new Texture2D(512,512,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,512,512),0,0); image.Apply();
                File.WriteAllBytes("Logs/OwlArtChecks/"+name+".png",image.EncodeToPNG());
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=asyncCompilation;
                RenderTexture.active=previous; target.Release(); Object.Destroy(target);
                if(image!=null) Object.Destroy(image);
            }
        }

        private static void Check(bool value,string message) { if(!value) throw new Exception(message); }
        private static void OnLog(string message,string stack,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) Errors.Add(message);
        }
        private static void Finish(Exception error)
        {
            EditorApplication.update-=Tick; Application.logMessageReceived-=OnLog;
            Time.timeScale=1f;
            if(error==null && Errors.Count>0) error=new Exception(string.Join("\n",Errors));
            string result=error==null ? "OWL_ART_PLAY_PASS：新拖出预制体四方向均播放三帧，停步首帧、暂停冻结和原驱动通过。" : error.ToString();
            Directory.CreateDirectory("Logs/OwlArtChecks"); File.WriteAllText("Logs/OwlArtChecks/result.txt",result);
            if(error==null) Debug.Log(result); else Debug.LogError(result);
            EditorApplication.Exit(error==null ? 0 : 1);
        }
    }
}
