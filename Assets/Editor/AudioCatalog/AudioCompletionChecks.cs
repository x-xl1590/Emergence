using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Audio;
using Perception.AI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Perception.EditorAudioCatalog
{
    /// <summary>只读接线验收；不保存打开场景，不改变玩法内容。</summary>
    public static class AudioCompletionChecks
    {
        private static int _checks;
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
            _checks++;
        }
        private static UnityEngine.Object Ref(UnityEngine.Object obj, string field) => new SerializedObject(obj).FindProperty(field).objectReferenceValue;
        private static string Text(UnityEngine.Object obj, string field) => new SerializedObject(obj).FindProperty(field).stringValue;
        private static T[] All<T>() where T : Component => UnityEngine.Object.FindObjectsOfType<T>(true);

        [MenuItem("Perception/音频/检查接线（只读）")]
        public static void Run()
        {
            if (EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("请先保存当前场景；检查不会替你保存未完成的编辑。");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            var report = new List<string>();
            _checks = 0;
            try
            {
                AssetDatabase.Refresh();
                var music = AssetDatabase.LoadAssetAtPath<MusicLibrary>("Assets/Audio/Libraries/MusicLibrary.asset");
                var sfx = AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset");
                Check(music != null && sfx != null, "缺音乐/音效库");
                foreach (var group in new[] { music.Cues, sfx.Cues })
                {
                    var ids = new HashSet<string>();
                    foreach (var cue in group)
                    {
                        Check(ids.Add(cue.Id), "重复编号 " + cue.Id);
                        Check(cue.Clip != null && cue.Clip.length > 0f, "素材无法导入 " + cue.Id);
                        Check(cue.EndSeconds > cue.StartSeconds, "片段起止不合法 " + cue.Id);
                    }
                }
                CheckMusicOwnership(music);
                foreach (string scene in new[] { "GameScenes", "Start Scene", "EndingScene" })
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
                    Check(All<MusicManager>().Length == 1, scene + " 音乐管理器数量异常");
                    Check(All<SfxManager>().Length == 1, scene + " 音效管理器数量异常");
                    foreach (var m in All<MusicManager>())
                    {
                        Check(Ref(m,"_library") == music, scene + " 音乐库接错");
                        Check(Ref(m,"_primarySource") != null && Ref(m,"_secondarySource") != null && Ref(m,"_primarySource") != Ref(m,"_secondarySource"), "音乐声道缺失/复用");
                    }
                    foreach (var emitter in All<SoundEmitter>())
                    {
                        Check(Ref(emitter,"_field") != null, "缺世界声场 " + emitter.name);
                        bool resolves = Ref(emitter,"_clip") != null || (Ref(emitter,"_library") == sfx && sfx.Resolve(Text(emitter,"_cueId"))?.Clip != null);
                        // 石天使的直接循环由 Presenter 状态提供，不能误报为没有素材。
                        if (!resolves && emitter.GetComponent<DarknessWatcherPresenter>() != null)
                        {
                            var p=emitter.GetComponent<DarknessWatcherPresenter>();
                            resolves=Ref(p,"_idleClip")!=null && Ref(p,"_activeClip")!=null;
                        }
                        Check(resolves, "声源解析失败 " + emitter.name);
                    }
                    foreach (var endpoint in All<AudioCueEndpoint>())
                    {
                        var so=new SerializedObject(endpoint); string id=so.FindProperty("_cueId").stringValue;
                        Check((so.FindProperty("_music").boolValue ? music.Resolve(id) : sfx.Resolve(id))?.Clip != null,"接口缺素材 "+id);
                    }
                    if (scene=="GameScenes")
                    {
                        Check(All<PlayerFootstepAudio>().Length==1,"玩家脚步未接");
                        Check(All<SmellRevealAudio>().Length==1,"嗅觉显现未接");
                        Check(All<WatcherActivationAudio>().Length==All<DarknessWatcher>().Length,"石天使激活接口数量错误");
                        foreach(var p in All<DarknessWatcherPresenter>()) Check(Ref(p,"_idleClip")!=null && Ref(p,"_activeClip")!=null,"石天使空音频");
                        var director=All<GameplayAudioDirector>().Single();
                        var rooms=new SerializedObject(director).FindProperty("_rooms");
                        Check(rooms.GetArrayElementAtIndex(2).FindPropertyRelative("_normalCue").stringValue=="BGM_L03_UNDERGROUND_SNOW","第三关错曲");
                        Check(rooms.GetArrayElementAtIndex(3).FindPropertyRelative("_normalCue").stringValue=="BGM_L03_UNDERGROUND_SNOW","地下嗅觉迷宫错曲");
                        Check(string.IsNullOrEmpty(rooms.GetArrayElementAtIndex(0).FindPropertyRelative("_normalCue").stringValue),"第一关CG后不应续播房间曲");
                        Check(rooms.GetArrayElementAtIndex(4).FindPropertyRelative("_normalCue").stringValue=="NEW_L04_THEME","雨雪关应固定原第四关主题");
                        foreach(var activation in All<WatcherActivationAudio>()) Check(string.IsNullOrEmpty(Text(activation,"_musicCue")),"天气关石天使不应切换背景音乐");
                        var npc=new SerializedObject(All<NpcDialogueAudioFeedback>().Single()).FindProperty("_bindings");
                        Check(npc.arraySize==All<SingingNpc>().Length,"NPC 音色数量不匹配");
                        for(int i=0;i<npc.arraySize;i++) Check(npc.GetArrayElementAtIndex(i).FindPropertyRelative("_npc").objectReferenceValue!=null,"NPC 引用断开");
                    }
                    if (scene=="EndingScene") { Check(All<EndingAudioDirector>().Length==1,"结局音频未接"); Check(Text(All<EndingAudioDirector>().Single(),"_battleMusic")=="BGM06","结局弹幕战应使用Star Night 星夜主题"); }
                    report.Add(scene+": 音乐/音效管理器各1，引用解析通过");
                }
                report.Add("PASS: "+_checks+" 项素材/引用检查。未进行听感验收或完整通关。");
                File.WriteAllLines(Path.Combine(Directory.GetCurrentDirectory(),"AudioCompletionCheckResult.txt"),report);
                Debug.Log(string.Join("\n",report));
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(),"AudioCompletionCheckResult.txt"),"FAIL: "+ex);
                throw;
            }
            finally
            {
                if (previous != null && previous.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static void CheckMusicOwnership(MusicLibrary library)
        {
            var root = new GameObject("Audio test temporary");
            var a = new GameObject("Owner A"); var b = new GameObject("Owner B");
            try
            {
                var manager=root.AddComponent<MusicManager>();
                var senses=root.AddComponent<Perception.Senses.SenseController>();
                var director=root.AddComponent<GameplayAudioDirector>();
                var sm=new SerializedObject(manager);sm.FindProperty("_library").objectReferenceValue=library;sm.ApplyModifiedPropertiesWithoutUndo();
                var sd=new SerializedObject(director);sd.FindProperty("_music").objectReferenceValue=manager;sd.FindProperty("_senses").objectReferenceValue=senses;sd.ApplyModifiedPropertiesWithoutUndo();
                senses.Unlock(Perception.Senses.SenseKind.Hearing);senses.TrySetEnabled(Perception.Senses.SenseKind.Hearing,true);
                var resolve=typeof(GameplayAudioDirector).GetMethod("ResolveMusicRequest",BindingFlags.Instance|BindingFlags.NonPublic);
                Func<string> selected=()=>{var r=resolve.Invoke(director,null);return r==null?null:(string)r.GetType().GetField("Cue").GetValue(r);};
                Check(director.RequestMusic(a,"BGM_L04_ANGEL_ACTIVE",10),"有效音乐请求被拒绝");
                Check(!director.RequestMusic(b,"MISSING_TEST_CUE",99),"无效音乐被接受");
                Check(selected()=="BGM_L04_ANGEL_ACTIVE","无效请求抢走音乐");
                director.RequestMusic(b,"BGM_L03_FOX_REUNION_CG",30);
                Check(selected()=="BGM_L03_FOX_REUNION_CG","优先级排序失败");
                director.ReleaseMusic(b);Check(selected()=="BGM_L04_ANGEL_ACTIVE","释放后未恢复低优先级");
                senses.TrySetEnabled(Perception.Senses.SenseKind.Hearing,false);Check(selected()==null,"关闭听觉未门控");
                senses.TrySetEnabled(Perception.Senses.SenseKind.Hearing,true);Check(selected()=="BGM_L04_ANGEL_ACTIVE","恢复听觉丢失活动请求");
                UnityEngine.Object.DestroyImmediate(a);Check(selected()==null,"已销毁owner遗留请求");
                director.RequestMusic(b,"BGM_L04_ANGEL_ACTIVE",10);
                typeof(GameplayAudioDirector).GetMethod("OnDied",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(director,null);
                Check(selected()==null,"死亡未清理临时音乐");
            }
            finally { if(a!=null)UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
