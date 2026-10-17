using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.AI;
using Perception.Audio;
using Perception.Ending;
using Perception.Level01;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>隔离工程内验证实际音乐声部、关卡归属和雪人定位声音；不保存场景与玩家设置。</summary>
    public static class MusicRoutingChecks
    {
        static string output;
        static double started;
        static bool running;
        static readonly List<string> results=new List<string>();
        static BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
        static T Get<T>(object o,string field)=>(T)o.GetType().GetField(field,Flags).GetValue(o);
        static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
        static void Invoke(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Flags).Invoke(o,args);
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);results.Add("PASS "+message);Debug.Log("MUSIC_ROUTING: "+message);}
        static IEnumerator Wait(float seconds){double until=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<until)yield return null;}
        public static void RunBatch()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/Playtest_20261015/Project/"))throw new Exception("仅允许隔离验证工程运行。");
            var args=Environment.GetCommandLineArgs();output=args[Array.IndexOf(args,"-playtestOutput")+1];Directory.CreateDirectory(output);
            results.Clear();
            SaveRepository.EditorTestDirectory=Path.GetFullPath(Path.Combine(output,"Saves"));SaveSession.SelectSlot(0);SaveSession.FinishLaunch();
            foreach(string scene in new[]{"EndingScene","Level05_Starfield_Prototype"})
            {
                EditorSceneManager.OpenScene("Assets/Scenes/"+scene+".unity");
                var audio=Object.FindObjectOfType<EndingAudioDirector>(true);
                Check(audio!=null && Get<string>(audio,"_battleMusic")=="BGM06",scene+" 最终弹幕战挂Star Night 星夜主题");
            }
            EditorSceneManager.OpenScene("Assets/Scenes/GameScenes.unity");Set(Object.FindObjectOfType<LevelFlow>(true),"_skipOpening",true);
            Time.timeScale=1;AudioListener.pause=false;started=EditorApplication.timeSinceStartup;running=false;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(EditorApplication.timeSinceStartup-started>180){Finish(new Exception("音乐验证超时"));return;}
            if(running || !EditorApplication.isPlaying)return;
            var flow=Object.FindObjectOfType<LevelFlow>();if(flow==null || flow.CurrentPhase!=LevelFlow.Phase.Playing)return;
            running=true;var runner=new GameObject("Music Routing Check Runner").AddComponent<RevisionCheckRunner>();Object.DontDestroyOnLoad(runner.gameObject);runner.Run(Checks(),Finish);
        }
        static IEnumerator Checks()
        {
            // 仅修改当前测试进程缓存，不写 PlayerPrefs。
            typeof(AudioPreferences).GetField("_loaded",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
            typeof(AudioPreferences).GetField("_music",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,1f);
            typeof(AudioPreferences).GetField("_effects",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,1f);
            var director=Object.FindObjectOfType<GameplayAudioDirector>();var music=Object.FindObjectOfType<MusicManager>();
            var player=Object.FindObjectOfType<PlayerController>();var senses=player.GetComponent<SenseController>();var respawn=Object.FindObjectOfType<PlayerRespawn>();
            var body=player.GetComponent<Rigidbody2D>();player.GetComponent<PlayerInputReader>().enabled=false;player.GetComponent<ActorMotor2D>().enabled=false;
            player.GetComponent<Health>().Revive(999);
            var rooms=director.RoomBindings;Check(rooms.Count==5,"保留五个既有地图区域，未改变传送/场景结构");
            senses.RestoreUnlocked(SenseKind.All);foreach(var sense in new[]{SenseKind.Vision,SenseKind.Hearing,SenseKind.Touch,SenseKind.Smell})senses.TrySetEnabled(sense,true);
            Check(respawn.TrySetRespawnPoint(player,rooms[0].Checkpoint),"进入首关检查点");
            yield return Wait(.8f);Check(string.IsNullOrEmpty(music.CurrentCueId),"首关普通探索没有背景音乐");
            var cg=Object.FindObjectOfType<Level01VisionCgSequence>();Get<ScreenTextPresenter>(cg,"_text").ConfigureTiming(1000,.02f,.02f,0);
            Time.timeScale=0;AudioListener.pause=true;Check(cg.Begin(),"首关CG启动");yield return Wait(.5f);
            Check(music.CurrentCueId=="L01_VISION_ON_loop_file" && Get<AudioSource[]>(music,"_sources").Any(a=>a.isPlaying),"CG内实际音乐声部播放第一关曲目");
            cg.Tick(9);cg.Tick(7);cg.Tick(11);cg.Tick(1.2f);yield return Wait(.3f);cg.Tick(.01f);cg.Tick(1);cg.Tick(1);yield return Wait(.2f);cg.Tick(2);cg.Tick(3);
            Check(cg.FinishedNormally,"CG原立绘/手图/字幕完成");Time.timeScale=1;AudioListener.pause=false;
            yield return Wait(.85f);Check(string.IsNullOrEmpty(music.CurrentCueId) && Get<AudioSource[]>(music,"_sources").All(a=>!a.isPlaying),"CG结束后两个音乐声部均停止，不续播房间曲");cg.Cancel();
            senses.TrySetEnabled(SenseKind.Vision,false);yield return Wait(.1f);senses.TrySetEnabled(SenseKind.Vision,true);yield return Wait(.1f);
            Check(string.IsNullOrEmpty(music.CurrentCueId),"CG后切视觉不重新启动音乐");
            foreach(int room in new[]{2,3})
            {
                Check(respawn.TrySetRespawnPoint(player,rooms[room].Checkpoint),"进入第三关区域 "+room);yield return Wait(.8f);
                Check(music.CurrentCueId=="BGM_L03_UNDERGROUND_SNOW","狐狸/地下迷宫共用第三关主题 "+room);
            }
            var extra=Object.FindObjectsOfType<Transform>(true).Single(t=>t.name=="Player Respawn Point" && t.parent!=null && t.parent.name=="respawn (2)");
            Check(respawn.TrySetRespawnPoint(player,extra),"登记出洞后的额外检查点");yield return Wait(.1f);
            Check(music.CurrentCueId=="BGM_L03_UNDERGROUND_SNOW","出洞额外检查点保持第三关配乐，不回落首关静音");
            Check(respawn.TrySetRespawnPoint(player,rooms[4].Checkpoint),"进入实际雨雪地图");yield return Wait(.8f);
            Check(music.CurrentCueId=="NEW_L04_THEME","雨关使用原第四关主题");
            var active=Get<AudioSource[]>(music,"_sources").Single(a=>a.isPlaying);float last=active.time;
            var weather=Object.FindObjectOfType<PressurePlateWeather>();var charge=Get<DualPlateCharge>(weather,"_source");
            var plateA=Get<PressurePlate>(charge,"_plateA");var plateB=Get<PressurePlate>(charge,"_plateB");
            Time.timeScale=0; // 固定物理暂停，仅注入压板状态并让原天气组件读取。
            for(int state=0;state<3;state++)
            {
                senses.TrySetEnabled(SenseKind.Touch,state%2==0);senses.TrySetEnabled(SenseKind.Vision,state%2!=0);
                Set(plateA,"<IsPressed>k__BackingField",state>=1);Set(plateB,"<IsPressed>k__BackingField",state>=2);
                yield return Wait(.15f);
                Check(weather.CurrentWeather==state && music.CurrentCueId=="NEW_L04_THEME" && active.time>last,"压板状态驱动雨雪/星芒天气与触觉、视觉切换不换曲或重头播放 "+state);last=active.time;
            }
            Time.timeScale=1;
            foreach(var angel in Object.FindObjectsOfType<WatcherActivationAudio>())
            {Invoke(angel,"Changed",true);yield return Wait(.1f);Check(music.CurrentCueId=="NEW_L04_THEME","石天使激活保留同一BGM");Invoke(angel,"Changed",false);}
            senses.TrySetEnabled(SenseKind.Hearing,false);yield return Wait(.8f);Check(string.IsNullOrEmpty(music.CurrentCueId),"关闭听觉仍按原规则静音");
            senses.TrySetEnabled(SenseKind.Hearing,true);yield return Wait(.8f);Check(music.CurrentCueId=="NEW_L04_THEME","重新开启听觉仍是同一首雨关曲");
            var chant=AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset").Resolve("NPC_SNOWMAN_CHANT");
            Check(Mathf.Approximately(chant.Volume,.85f),"雪人共同吟唱增益0.85，相比0.5提高4.61dB");
            var singers=Object.FindObjectsOfType<SingingNpc>().Where(n=>n.transform.position.x>49 && n.transform.position.x<78 && n.transform.position.y<32).ToArray();
            Check(singers.Length==4,"雪原四位雪人均保留");
            var field=Object.FindObjectOfType<SoundField>();var sensor=player.GetComponent<HearingSensor>();var heard=new List<HeardSound>();
            Check(respawn.TrySetRespawnPoint(player,rooms[1].Checkpoint),"回到雪原检查点");
            foreach(var singer in singers)
            {
                var emitter=singer.GetComponent<SoundEmitter>();float radius=Get<float>(emitter,"_radius");
                body.position=(Vector2)singer.transform.position+Vector2.down*1.5f;body.transform.position=body.position;Physics2D.SyncTransforms();yield return Wait(.1f);
                sensor.Collect(heard);var near=heard.Single(h=>h.Sound.SourceId==emitter.SourceId);
                Check(near.Sound.Clip==chant.Clip && Mathf.Approximately(near.Sound.PlaybackGain,.85f) && emitter.IsLooping,"实际雪人循环声源接统一吟唱增益："+singer.name);
                body.position=(Vector2)singer.transform.position+Vector2.down*(radius*.75f);body.transform.position=body.position;Physics2D.SyncTransforms();yield return null;sensor.Collect(heard);
                Check(heard.Single(h=>h.Sound.SourceId==emitter.SourceId).Strength<near.Strength,"声音仍随距离减弱，方向线索不变");
            }
            senses.TrySetEnabled(SenseKind.Hearing,false);yield return null;sensor.Collect(heard);Check(heard.Count==0,"关闭听觉后雪人声音线索消失");
            // 实际结局场景进入 Fighting 后检查真实声部。
            UnityEngine.SceneManagement.SceneManager.LoadScene("EndingScene");yield return null;
            var battle=Object.FindObjectOfType<EndingBattle>();var audio=Object.FindObjectOfType<EndingAudioDirector>();
            foreach(var presenter in Object.FindObjectsOfType<ScreenTextPresenter>())presenter.ConfigureTiming(1000,.01f,.01f,0);
            while(battle.CurrentPhase!=EndingBattle.Phase.Fighting)yield return null;
            yield return Wait(.6f);music=Get<MusicManager>(audio,"_music");
            Check(music.CurrentCueId=="BGM06" && Get<AudioSource[]>(music,"_sources").Any(a=>a.isPlaying),"结局真实弹幕战播放Star Night 星夜主题");
        }
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;if(error!=null){results.Add(error.ToString());Debug.LogException(error);}
            File.WriteAllLines(Path.Combine(output,"checks.txt"),results);File.WriteAllText(Path.Combine(output,"result.txt"),error==null?"PASS":"FAIL");EditorApplication.Exit(error==null?0:1);
        }
    }
}
