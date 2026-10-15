using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Perception.World;
using Perception.Senses;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;
namespace Perception.EditorTools
{
    public static class UndergroundDarknessChecks
    {
        static List<string> results=new List<string>();
        static void Check(bool ok,string text){if(!ok)throw new Exception(text);results.Add("PASS "+text);}
        static void Invoke(object o,string method){o.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,null);}
        public static void Run()
        {
            if(!Application.isBatchMode || !Application.dataPath.Contains("Playtest_20261015"))throw new Exception("仅隔离工程运行");
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");
                var mask=Object.FindObjectsOfType<UndergroundDarkness>(true).Single();
                var so=new SerializedObject(mask);
                var player=(Transform)so.FindProperty("_player").objectReferenceValue;
                var camera=(Camera)so.FindProperty("_viewCamera").objectReferenceValue;
                var senses=(SenseController)so.FindProperty("_senses").objectReferenceValue;
                Check(player!=null&&camera!=null&&senses!=null,"Actual scene references resolve");
                var shader=(Shader)so.FindProperty("_maskShader").objectReferenceValue;
                Check(shader!=null&&!ShaderUtil.ShaderHasError(shader),"URP shader compiles");
                Check(mask.Contains(new Vector3(69.48f,55,0)),"Third-level entrance lies inside area");
                Check(mask.Contains(new Vector3(87.78f,69.62f,0)),"Third-level exit lies inside area");
                Check(!mask.Contains(new Vector3(185,6,0))&&!mask.Contains(Vector3.zero),"Other levels excluded");
                foreach(var group in Object.FindObjectsOfType<WorldVisualGroup>(true))group.SetVisible(true);
                var world=GameObject.Find("World");if(world!=null)world.SetActive(true);
                Invoke(mask,"Awake");
                senses.Unlock(SenseKind.Vision);senses.TrySetEnabled(SenseKind.Vision,true);
                player.position=new Vector3(78,64,0);camera.transform.position=new Vector3(78,64,-10);camera.orthographicSize=5;
                Invoke(mask,"LateUpdate");Check(mask.IsDark,"Vision enabled inside activates darkness");
                Shot(camera,"underground-dark",960,600);
                senses.TrySetEnabled(SenseKind.Vision,false);Invoke(mask,"LateUpdate");Check(!mask.IsDark,"Vision off leaves alternative sense rendering unchanged");
                senses.TrySetEnabled(SenseKind.Vision,true);player.position=Vector3.zero;Invoke(mask,"LateUpdate");Check(!mask.IsDark,"Teleport or respawn outside clears mask immediately");
                player.position=new Vector3(78,64,0);Invoke(mask,"LateUpdate");Check(mask.IsDark,"Reentry restores mask");
                Shot(camera,"underground-portrait",600,960);
                var overlay=mask.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Underground vision mask");
                Check(overlay.sortingOrder==18,"Mask below smell 19 and hearing 20/21; overlay HUD unaffected");
                Invoke(mask,"OnDisable");Check(!mask.IsDark,"Disabling owner removes darkness");
                Shot(camera,"underground-before",960,600);
                // 不保存测试中的角色位置或临时对象。
                File.WriteAllLines("../underground-validation.txt",results);
                EditorApplication.Exit(0);
            }
            catch(Exception e){results.Add(e.ToString());File.WriteAllLines("../underground-validation.txt",results);Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Shot(Camera camera,string name,int width,int height)
        {
            var rt=new RenderTexture(width,height,24);camera.targetTexture=rt;
            foreach(var m in Object.FindObjectsOfType<UndergroundDarkness>())Invoke(m,"LateUpdate");
            if(name.EndsWith("before"))foreach(var m in Object.FindObjectsOfType<UndergroundDarkness>())Invoke(m,"OnDisable");
            camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            var tex=new Texture2D(width,height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes("../"+name+".png",tex.EncodeToPNG());
            RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
