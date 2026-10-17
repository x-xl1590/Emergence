using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Perception.Ending.Editor
{
    /// <summary>仅在 Play 副本检查计时、自然弹幕与三结局，不写玩家存档。</summary>
    public static class EndingChecks
    {
        private const string Pending = "Perception.EndingChecks";
        private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
        private static object Get(object item,string field) => item.GetType().GetField(field,Fields).GetValue(item);
        private static void Set(object item,string field,object value) => item.GetType().GetField(field,Fields).SetValue(item,value);
        private static void Check(bool condition,string message) { if (!condition) throw new Exception(message); }
        private static EndingBattle Battle => Object.FindObjectOfType<EndingBattle>();
        private static EndingView View => Object.FindObjectOfType<EndingView>();
        private static EndingBarrage Barrage => Object.FindObjectOfType<EndingBarrage>();
        private static void Click(string name) => ((Button)Get(View,name)).onClick.Invoke();
        private static IEnumerator WaitForButtonReady(Button button, string description)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((button == null || !button.gameObject.activeInHierarchy || !button.IsInteractable() ||
                (bool)Get(View, "_choicePlaying")) && Time.realtimeSinceStartup < deadline) yield return null;
            Check(button != null && button.gameObject.activeInHierarchy && button.IsInteractable() &&
                !(bool)Get(View, "_choicePlaying"), description + "未在超时前显示并允许交互");
        }
        private static IEnumerator WaitForChoiceCompletion(string description)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((bool)Get(View, "_choicePlaying") && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!(bool)Get(View, "_choicePlaying"), description + "点击演出未在超时前结束");
        }
        private static readonly SenseKind[] Kinds = { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell };
        private static readonly List<string> Observations = new List<string>();

        [MenuItem("Perception/验证/结局弹幕与三种结局")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory("Logs/Ending");
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("请先保存当前场景再运行检查。");
            SessionState.SetString(Pending+".return",SceneManager.GetActiveScene().path);
            EditorSceneManager.OpenScene(EndingSceneSetup.ScenePath);
            SessionState.SetBool(Pending,true); EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Pending+".restore",false)) return;
                SessionState.SetBool(Pending+".restore",false);
                string path = SessionState.GetString(Pending+".return","");
                if (!string.IsNullOrEmpty(path)) EditorSceneManager.OpenScene(path);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (!SessionState.GetBool(Pending,false)) return;
            SessionState.SetBool(Pending,false); SessionState.SetBool(Pending+".restore",true);
            Observations.Clear();
            SceneManager.sceneLoaded += FastScene;
            FastScene(SceneManager.GetActiveScene(),LoadSceneMode.Single);
            var host = new GameObject("Ending checks 临时").AddComponent<ScreenTextPresenter>();
            Object.DontDestroyOnLoad(host.gameObject); host.StartCoroutine(Guard(Checks()));
        }
        private static void FastScene(Scene scene,LoadSceneMode mode)
        {
            if (scene.path != EndingSceneSetup.ScenePath) return;
            var battle = Battle; var view = View;
            Set(view,"_introduction",""); Set(view,"_stageMessages",new string[0]); Set(view,"_emptyWalk",""); Set(view,"_noneDescription","");
            var text = (ScreenTextPresenter)Get(view,"_text"); Set(text,"_charactersPerSecond",9999f); Set(text,"_holdSeconds",0f); Set(text,"_fadeSeconds",0f); Set(text,"_messageGapSeconds",0f);
            Set(battle,"_deathWait",.02f); Set(battle,"_retryProtection",0f); Set(battle,"_spawnGrace",.02f); Set(battle,"_ascentSeconds",1.8f);
            Set(battle,"_emptyWalkSeconds",1f);
            var symbols = (SenseUnlockPresentation)Get(battle,"_symbols"); Set(symbols,"_drawDuration",.12f); Set(symbols,"_holdDuration",.02f); Set(symbols,"_backdropFadeIn",.02f); Set(symbols,"_backdropFadeOut",.02f);
        }
        private static IEnumerator Guard(IEnumerator steps)
        {
            Exception failure = null;
            // 手动推进嵌套步骤，使自然波次检查里的异常也能写入报告并退出批处理。
            var stack = new Stack<IEnumerator>(); stack.Push(steps);
            while (stack.Count > 0)
            {
                IEnumerator current = stack.Peek();
                bool next; try { next = current.MoveNext(); } catch(Exception ex) { failure = ex; break; }
                if (!next) { stack.Pop(); continue; }
                if (current.Current is IEnumerator nested && !(nested is CustomYieldInstruction)) { stack.Push(nested); continue; }
                yield return current.Current;
            }
            SceneManager.sceneLoaded -= FastScene; Time.timeScale = 1; AudioListener.pause = false;
            string report = (failure == null ? "ENDING_CHECKS_PASS：180秒三阶段、固定镜头与边界、极简界面/死亡停表/继续保留弹幕与发射节奏、当前阶段重试、换段保留旧弹、自然四类弹幕密度/方向、静止风险、感官伤害门控、UGUI死亡选择、倒放、五次坚持/完整通关/部分/全放弃结局及空CG。" : failure.ToString()) + "\n" + string.Join("\n",Observations);
            File.WriteAllText("Logs/Ending/checks.txt",report);
            if (failure == null) Debug.Log(report); else Debug.LogException(failure);
            if (Application.isBatchMode) { EditorApplication.Exit(failure == null ? 0 : 1); yield break; }
            EditorApplication.ExitPlaymode();
        }
        private static IEnumerator Reload()
        { yield return SceneManager.LoadSceneAsync(EndingSceneSetup.ScenePath); yield return new WaitForSecondsRealtime(1.3f); }
        private static void Die()
        { Check(Battle.CurrentPhase == EndingBattle.Phase.Fighting,"死亡前未在战斗状态"); Check(Battle.Health.TryEndLife(),"无法触发死亡"); }

        private static void Capture(string name)
        {
            var camera = Camera.main; var canvas = View.GetComponent<Canvas>();
            File.WriteAllLines("Logs/Ending/"+name+"-materials.txt", View.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t =>
                t.name + " text=" + t.text + " font=" + (t.font != null ? t.font.name : "null") +
                " shader=" + (t.fontSharedMaterial != null && t.fontSharedMaterial.shader != null ? t.fontSharedMaterial.shader.name : "null") +
                " fontShader=" + (t.font != null && t.font.material != null && t.font.material.shader != null ? t.font.material.shader.name : "null")));
            var target = new RenderTexture(1280,720,24); target.Create();
            var previous = RenderTexture.active;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
            camera.targetTexture = target;
            foreach (var label in View.GetComponentsInChildren<TMPro.TMP_Text>(true)) if (label.gameObject.activeInHierarchy) label.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases(); camera.Render();
            RenderTexture.active = target;
            var pixels = new Texture2D(1280,720,TextureFormat.RGB24,false); pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
            File.WriteAllBytes("Logs/Ending/"+name+".png",pixels.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = previous; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            target.Release(); Object.Destroy(target); Object.Destroy(pixels);
        }

        private static IEnumerator Checks()
        {
            yield return new WaitForSecondsRealtime(1.3f);
            Check(Battle.CurrentPhase == EndingBattle.Phase.Fighting && Battle.Health.CurrentHealth == Battle.Health.MaxHealth,"开局初始化失败");
            var pc = Object.FindObjectOfType<PlayerController>();
            Check(!pc.TryToggleSense(SenseKind.Vision) && Battle.Senses.Enabled == SenseKind.All,"普通按键绕过结局感官限制");
            var dummy = new GameObject("入口资格检查"); dummy.transform.position = Vector3.one * 1000f; var entrance = dummy.AddComponent<EndingEntrance>();
            Check(entrance.CanEnter(Battle.Senses),"四感官无法进入");
            Battle.Senses.RestoreUnlocked(SenseKind.Vision); Check(!entrance.CanEnter(Battle.Senses),"缺感官仍允许进入");
            Object.Destroy(dummy); Battle.Senses.RestoreUnlocked(SenseKind.All);
            foreach (SenseKind k in new[]{SenseKind.Vision,SenseKind.Hearing,SenseKind.Touch,SenseKind.Smell}) Battle.Senses.TrySetEnabled(k,true);
            float[] durations = (float[])Get(Battle,"_segmentSeconds");
            Check(Battle.StageCount==3 && durations.Length==3 && durations.All(seconds=>Mathf.Approximately(seconds,60f)),"场景未配置为三个60秒阶段");
            Check(Mathf.Approximately(durations.Sum(),180f),"总挑战时间不是180秒");
            Check(Battle.HalfWidth>0 && Battle.HalfHeight>0,"固定场地尺寸无效");
            // 命中门控使用场景预制体单独检查；密度和编排在后面的自然发射检查中覆盖。
            Barrage.enabled = false;
            Barrage.Clear(); yield return null;
            var prefab = (EndingProjectile)Get(Barrage,"_projectilePrefab");
            foreach (SenseKind kind in Kinds)
            {
                Battle.Health.Revive(0); Battle.Senses.TrySetEnabled(SenseKind.Touch,kind==SenseKind.Touch);
                var bullet = Object.Instantiate(prefab,Battle.PlayerBody.position,Quaternion.identity);
                bullet.Launch(Battle,kind,Vector2.zero,.1f,1f,.15f,1f,Color.white,0);
                yield return new WaitForSeconds(.05f); Check(Battle.Health.CurrentHealth==Battle.Health.MaxHealth,"预告期造成伤害");
                yield return new WaitForSeconds(.2f); Check(Battle.Health.CurrentHealth==Battle.Health.MaxHealth-1,"感官弹幕命中失败："+kind);
                Battle.Health.Revive(0); Battle.Senses.TrySetEnabled(kind,false);
                bullet = Object.Instantiate(prefab,Battle.PlayerBody.position,Quaternion.identity);
                bullet.Launch(Battle,kind,Vector2.zero,.1f,1f,0f,.2f,Color.white,0);
                yield return new WaitForSeconds(.1f); Check(Battle.Health.CurrentHealth==Battle.Health.MaxHealth,"已关闭感官仍受对应弹幕伤害"); Object.Destroy(bullet.gameObject);
                Battle.Senses.TrySetEnabled(kind,true);
            }
            // 关闭感官时应在原位置无害碎散，其他类型不能被清场。
            Battle.Senses.TrySetEnabled(SenseKind.Vision, true);
            Battle.Senses.TrySetEnabled(SenseKind.Hearing, true);
            var shattering = Object.Instantiate(prefab, new Vector3(0, Battle.HalfHeight * .7f), Quaternion.identity);
            shattering.Launch(Battle, SenseKind.Vision, Vector2.zero, .3f, 1f, 0f, 5f, Color.white, 0f);
            var unaffected = Object.Instantiate(prefab, new Vector3(0, Battle.HalfHeight * .6f), Quaternion.identity);
            unaffected.Launch(Battle, SenseKind.Hearing, Vector2.zero, .3f, 1f, 0f, 5f, Color.white, 0f);
            Battle.Senses.TrySetEnabled(SenseKind.Vision, false);
            yield return new WaitForFixedUpdate();
            Check(shattering != null && shattering.IsHarmless, "关闭感官没有进入无害碎散");
            yield return new WaitForSeconds(.25f);
            Check(shattering == null && unaffected != null, "碎散未清理或误清其他类型");
            Object.Destroy(unaffected.gameObject); Battle.Senses.TrySetEnabled(SenseKind.Vision, true);
            yield return CheckArenaBounds();
            Vector3 cameraStart = Camera.main.transform.position;
            int stageBeforeMove = Battle.Segment;
            Battle.PlayerBody.position = new Vector2(Battle.HalfWidth*.6f,Battle.HalfHeight*.6f);
            yield return null; yield return null;
            Check(Vector3.Distance(Camera.main.transform.position,cameraStart)<.001f,"玩家移动后镜头没有固定");
            Check(Battle.Segment==stageBeforeMove,"移动位置仍然推进阶段");
            Battle.CompleteCourse();
            Check(Battle.CurrentPhase==EndingBattle.Phase.Fighting,"未坚持到时限却能直接请求通关");

            Check(!((Button)Get(View,"_pause")).gameObject.activeInHierarchy && !((TMPro.TMP_Text)Get(View,"_hud")).gameObject.activeInHierarchy,"极简战斗仍显示暂停或HUD");
            Check(((Renderer[])Get(Battle,"_worldLines")).All(r=>r==null || !r.enabled),"场地金线仍显示");
            Barrage.Clear(); yield return null;
            // 原测试依靠暂停重试重置发射器；取消暂停后，在测试准备阶段显式准备首轮。
            Barrage.ResetSegment(0f);
            Barrage.enabled=true; yield return new WaitForSeconds(.15f); Barrage.enabled=false;
            var survivor = Object.FindObjectsOfType<EndingProjectile>().FirstOrDefault();
            Check(survivor!=null,"换段保留检查前自然发射器未生成弹丸");
            yield return AdvanceStage();
            Check(Battle.Segment==1 && survivor!=null,"计时换段未更新或清除了旧弹丸");
            Set(Battle,"_stageElapsed",17f);
            Die(); yield return new WaitForSecondsRealtime(.08f); Capture("death-choice");
            Check(Mathf.Approximately(Battle.StageElapsed,17f),"死亡选择期间仍计时");
            var retainedBullets = Object.FindObjectsOfType<EndingProjectile>();
            Check(retainedBullets.Length > 0, "继续保留弹幕回归必须存在真实弹丸");
            float barrageClock = (float)Get(Barrage,"_clock");
            var schedule = ((float[])Get(Barrage,"_next")).ToArray();
            Check(!((Button)Get(View,"_title")).gameObject.activeInHierarchy,"死亡选择多出返回标题按钮");
            Click("_continue");
            Check(retainedBullets.All(p=>p!=null && p.gameObject.activeInHierarchy),"继续清除了已有弹幕");
            Check((float)Get(Barrage,"_clock")==barrageClock && schedule.SequenceEqual((float[])Get(Barrage,"_next")),"继续重置了发射节奏");
            Check(Battle.Segment==1 && Battle.PlayerBody.position.sqrMagnitude<.0001f && Battle.StageElapsed<.05f && Battle.ContinueCount==1,"当前阶段重试或坚持计数失败");
            for(int i=1;i<5;i++)
            {
                if (i == 4)
                {
                    // 由实际发射器产生升空对象，以覆盖它登记的现存弹丸集合。
                    Barrage.ResetSegment(0f);
                    Barrage.enabled=true; yield return new WaitForSeconds(.12f); Barrage.enabled=false;
                    Check(Object.FindObjectsOfType<EndingProjectile>().Length>0,"五次坚持前未产生可升空弹幕");
                }
                Die(); yield return new WaitForSecondsRealtime(.08f); Click("_continue");
            }
            Check(Battle.CurrentPhase==EndingBattle.Phase.Ascent && !Battle.CanTakeHits,"第五次坚持没有进入无害升空");
            Check(Object.FindObjectsOfType<EndingProjectile>().All(p=>p.IsHarmless),"真结局弹丸未立即变为无害");
            int count = Battle.ContinueCount; Battle.ContinueAfterDeath(); Check(Battle.ContinueCount==count,"重复点击累计坚持");
            yield return WaitForResult();
            Check(Battle.CurrentPhase==EndingBattle.Phase.Result && Battle.Result==EndingBattle.Outcome.True,"五次坚持真结局/空CG失败");

            yield return Reload(); Barrage.enabled=false; yield return FinishTimedChallenge(); yield return WaitForResult();
            Check(Battle.CurrentPhase==EndingBattle.Phase.Result && Battle.Result==EndingBattle.Outcome.True,"完整感官直接通关失败");

            yield return Reload(); Barrage.enabled=false; Die(); yield return new WaitForSecondsRealtime(.08f);
            int revealCount = 0; ((SenseUnlockPresentation)Get(Battle,"_symbols")).RevealWorld += () => revealCount++;
            // 沿真实 UGUI 流程等待四帧点击演出提交，不能在同一帧绕过隐藏或锁定的按钮。
            yield return WaitForButtonReady((Button)Get(View, "_abandon"), "死亡放弃按钮");
            Click("_abandon");
            yield return WaitForChoiceCompletion("放弃");
            var senseButtons = (Button[])Get(View, "_senseButtons");
            yield return WaitForButtonReady(senseButtons[0], "视觉选项");
            senseButtons[0].onClick.Invoke();
            yield return WaitForButtonReady((Button)Get(View, "_confirm"), "最终确认按钮");
            Click("_confirm");
            yield return WaitForChoiceCompletion("确认");
            Check(Battle.CurrentPhase==EndingBattle.Phase.Relinquishing,"UGUI确认未启动倒放");
            yield return new WaitForSecondsRealtime(.45f);
            Check(revealCount==0,"倒放错误触发了正向解锁提交");
            Check(Battle.CurrentPhase==EndingBattle.Phase.Fighting && !Battle.Senses.IsEnabled(SenseKind.Vision) && Battle.Retained==(SenseKind.All & ~SenseKind.Vision),"放弃视觉未生效");
            Die(); yield return new WaitForSecondsRealtime(.08f); Click("_continue"); Check(!Battle.Senses.IsEnabled(SenseKind.Vision),"重试恢复了放弃的感官");
            yield return FinishTimedChallenge(); yield return WaitForResult();
            Check(Battle.CurrentPhase==EndingBattle.Phase.Result && Battle.Result==EndingBattle.Outcome.Partial,"部分感官结局失败");

            yield return Reload(); Barrage.enabled=false;
            foreach(SenseKind kind in new[]{SenseKind.Vision,SenseKind.Hearing,SenseKind.Touch,SenseKind.Smell})
            { Die(); yield return new WaitForSecondsRealtime(.08f); Battle.Abandon(kind); yield return new WaitForSecondsRealtime(.4f); }
            Check(Battle.CurrentPhase==EndingBattle.Phase.EmptyWalk && !Battle.CanTakeHits && Battle.Senses.Enabled==SenseKind.None,"全关闭未进入无害过渡");
            yield return WaitForResult();
            Check(Battle.CurrentPhase==EndingBattle.Phase.Result && Battle.Result==EndingBattle.Outcome.None,"行至无我结局失败");

            yield return Reload(); yield return CheckRefinedPatterns();
            yield return Reload(); yield return ObserveNaturalPatterns();
            yield return Reload(); yield return ObserveStationaryRisk();
        }

        private static IEnumerator CheckArenaBounds()
        {
            var player=Object.FindObjectOfType<PlayerController>(); player.enabled=false;
            var motor=player.GetComponent<ActorMotor2D>();
            foreach(Vector2 direction in new[]{Vector2.left,Vector2.right,Vector2.down,Vector2.up})
            {
                float limit=(direction.x!=0f ? Battle.HalfWidth : Battle.HalfHeight)-Battle.PlayerRadius;
                Battle.PlayerBody.position=direction*(limit-.05f);
                motor.SetMoveIntent(direction);
                yield return new WaitForSeconds(.3f);
                Check(Mathf.Abs(Battle.PlayerBody.position.x)<=Battle.HalfWidth-Battle.PlayerRadius+.02f &&
                    Mathf.Abs(Battle.PlayerBody.position.y)<=Battle.HalfHeight-Battle.PlayerRadius+.02f,"玩家越过固定场地边界："+direction);
            }
            motor.Stop(); Battle.PlayerBody.position=Vector2.zero; player.enabled=true;
        }

        private static IEnumerator AdvanceStage()
        {
            int previous = Battle.Segment;
            float[] seconds = (float[])Get(Battle,"_segmentSeconds");
            Set(Battle,"_stageElapsed",seconds[previous]-.001f);
            float timeout = Time.realtimeSinceStartup+1f;
            while(Battle.Segment==previous && Battle.CurrentPhase==EndingBattle.Phase.Fighting && Time.realtimeSinceStartup<timeout) yield return null;
            Check(Battle.Segment>previous || Battle.CurrentPhase!=EndingBattle.Phase.Fighting,"达到时限后阶段未推进");
        }

        private static IEnumerator FinishTimedChallenge()
        {
            while(Battle.CurrentPhase==EndingBattle.Phase.Fighting) yield return AdvanceStage();
        }

        private static IEnumerator WaitForResult()
        {
            float timeout = Time.realtimeSinceStartup+10f;
            while(Battle.CurrentPhase!=EndingBattle.Phase.Result && Time.realtimeSinceStartup<timeout) yield return null;
            Check(Battle.CurrentPhase==EndingBattle.Phase.Result,"演出未在空CG配置下结束");
        }

        private static IEnumerator CheckRefinedPatterns()
        {
            // 固定随机种子验证可观察约束，不把随机结果硬编码成某条预设路线。
            UnityEngine.Random.InitState(261016);
            Battle.Health.Revive(1000f); Barrage.enabled = false; Barrage.Clear();
            var patterns = (EndingBarrage.Pattern[])Get(Barrage, "_patterns");
            Action<int> emit = index => typeof(EndingBarrage).GetMethod(
                new[] { "SpawnVision", "SpawnHearing", "SpawnTouch", "SpawnSmell" }[index], Fields)
                .Invoke(Barrage, index == 1 ? new object[] { patterns[index], true } : new object[] { patterns[index] });
            yield return null;
            emit(0);
            var bullets = Object.FindObjectsOfType<EndingProjectile>();
            Check(bullets.Length > 0 && bullets.All(p => p.transform.position.y > Battle.HalfHeight), "视觉弹丸没有从场地上边缘之外出生");
            float diameter = Battle.Diameter * patterns[0].DiameterRatio;
            Barrage.Clear(); yield return null;
            for (int i = 0; i < 4; i++) emit(2);
            bullets = Object.FindObjectsOfType<EndingProjectile>();
            Check(bullets.Length >= 20 && bullets.All(p => Mathf.Abs(p.transform.localScale.x / diameter - 1f) < .06f), "触觉密度或与视觉尺寸不一致");
            var edges = new HashSet<int>();
            var velocities = new Dictionary<EndingProjectile, Vector2>();
            foreach (var p in bullets)
            {
                Vector2 pos = p.transform.position;
                edges.Add(pos.x < -Battle.HalfWidth ? 0 : pos.x > Battle.HalfWidth ? 1 : pos.y < -Battle.HalfHeight ? 2 : 3);
                velocities[p] = (Vector2)Get(p, "_velocity");
            }
            Check(edges.Count >= 3, "触觉出生仍局限于固定通道");
            yield return new WaitForSeconds(3.2f);
            Check(velocities.Any(pair => pair.Key != null && Vector2.Angle(pair.Value, (Vector2)Get(pair.Key, "_velocity")) > 15f), "触觉没有在飞行中随机转向");
            Barrage.AscendAll(); yield return new WaitForSeconds(1.6f);
            Check(Object.FindObjectsOfType<EndingProjectile>().All(p => p.IsHarmless && ((Vector2)Get(p, "_velocity")).y > 0f), "随机转向覆盖了真结局无害升空");
            Barrage.Clear(); yield return null;
            emit(1);
            bullets = Object.FindObjectsOfType<EndingProjectile>();
            Check(bullets.Select(p => Mathf.RoundToInt(p.transform.position.x * 100)).Distinct().Count() >= 3,
                "听觉发射点仍是一条整齐竖线");
            Check(bullets.Select(p => Mathf.RoundToInt(((Vector2)Get(p, "_velocity")).y * 100)).Distinct().Count() >= 3,
                "听觉方向没有散开");
            Barrage.Clear(); yield return null;
            Set(Barrage, "_hasTrace", false);
            Battle.PlayerBody.position = new Vector2(-Battle.HalfWidth * .35f, -Battle.HalfHeight * .35f);
            emit(3);
            for (int i = 0; i < 30; i++)
            {
                Vector2 direction = i < 10 ? Vector2.right : i < 20 ? Vector2.up : Vector2.left;
                Battle.PlayerBody.position += direction * Battle.Diameter * .45f;
                emit(3); yield return null;
            }
            bullets = Object.FindObjectsOfType<EndingProjectile>();
            Check(bullets.Length >= 25 && bullets.All(p => Mathf.Abs(p.transform.localScale.x / diameter - 1f) < .06f),
                "嗅觉路径没有变密或仍是大弹丸");
            Check(bullets.All(p => (Vector2)Get(p, "_velocity") == Vector2.zero), "嗅觉旧迹漂离原路径");
            int beforeJump = bullets.Length;
            Battle.PlayerBody.position = new Vector2(Battle.HalfWidth * .8f, Battle.HalfHeight * .8f);
            emit(3);
            Check(Object.FindObjectsOfType<EndingProjectile>().Length <= beforeJump + 1, "重生位移补出了整条嗅觉危险线");
            Barrage.Clear(); Barrage.enabled = true;
            Observations.Add("新版约束：视觉场外出生；触觉至少20颗、多边随机进入并持续转向、升空优先；听觉位置/方向打散；嗅觉等尺寸密集折线且传送断开。");
        }

        private static IEnumerator ObserveNaturalPatterns()
        {
            // 不调用 Spawn：观察真实调度和存活数量，避免只验证人造弹幕截图。
            var player = Object.FindObjectOfType<PlayerController>(); player.enabled=false;
            var motor = player.GetComponent<ActorMotor2D>();
            UnityEngine.Random.InitState(24013);
            Battle.Health.Revive(1000f); Time.timeScale=4f;
            var positions = new Dictionary<int,Vector2>();
            var directions = new HashSet<string>();
            int[] minimumPeaks = {40,55,70};
            for(int stage=0;stage<Battle.StageCount;stage++)
            {
                int peak=0, visiblePeak=0, samples=0, sum=0;
                var kindPeaks = new int[4];
                float started=Time.time, lastSample=started-1f;
                float duration=stage==0 ? 35f : 25f;
                bool captured=false;
                while(Time.time-started<duration)
                {
                    Check(Battle.CanTakeHits,"密度采样期间意外停止战斗");
                    float elapsed=Time.time-started;
                    Vector2 target = new Vector2(Mathf.Sin(elapsed*.85f)*Battle.HalfWidth*.34f,Mathf.Sin(elapsed*1.1f)*Battle.HalfHeight*.35f);
                    motor.SetMoveIntent(Vector2.ClampMagnitude((target-Battle.PlayerBody.position)*4f,1f));
                    if(Time.time-lastSample>=.25f)
                    {
                        lastSample=Time.time;
                        EndingProjectile[] bullets=Object.FindObjectsOfType<EndingProjectile>();
                        peak=Mathf.Max(peak,bullets.Length); sum+=bullets.Length; samples++;
                        visiblePeak=Mathf.Max(visiblePeak,bullets.Count(p=>Mathf.Abs(p.transform.position.x)<Battle.HalfWidth && Mathf.Abs(p.transform.position.y)<Battle.HalfHeight));
                        for(int k=0;k<Kinds.Length;k++) kindPeaks[k]=Mathf.Max(kindPeaks[k],bullets.Count(p=>p.Kind==Kinds[k]));
                        foreach(var bullet in bullets)
                        {
                            Vector2 now=bullet.transform.position;
                            if(positions.TryGetValue(bullet.GetInstanceID(),out Vector2 before))
                            {
                                Vector2 delta=now-before;
                                if(delta.x>.015f) directions.Add(bullet.Kind+"+X");
                                if(delta.x<-.015f) directions.Add(bullet.Kind+"-X");
                                if(delta.y>.015f) directions.Add(bullet.Kind+"+Y");
                                if(delta.y<-.015f) directions.Add(bullet.Kind+"-Y");
                            }
                            positions[bullet.GetInstanceID()]=now;
                        }
                    }
                    if(!captured && elapsed>18f) { Capture("barrage-stage-"+(stage+1)); captured=true; }
                    yield return null;
                }
                string detail="阶段"+(stage+1)+"：自然弹丸峰值="+peak+"，场内峰值="+visiblePeak+"，平均="+(sum/Mathf.Max(1,samples))+"，视/听/触/嗅峰值="+string.Join("/",kindPeaks);
                Observations.Add(detail);
                Check(peak>=minimumPeaks[stage],"自然波次密度偏低："+detail);
                Check(visiblePeak>=20 && kindPeaks.All(amount=>amount>0),"场内缺少四类实际弹幕："+detail);
                if(stage<Battle.StageCount-1) yield return AdvanceStage();
            }
            motor.Stop(); player.enabled=true; Time.timeScale=1f;
            Observations.Add("实际运动方向："+string.Join("，",directions.OrderBy(item=>item)));
            Check(directions.Contains("Hearing+X") && directions.Contains("Hearing-X"),"声波未实际从左右交替穿过场地");
            Check(directions.Contains("Vision+X") && directions.Contains("Vision-X"),"视觉弹列缺少不同方向的扇形展开");
        }

        private static IEnumerator ObserveStationaryRisk()
        {
            // 确认中心站定会受到真实危险；这只是防止空场/固定安全洞的回归，不代替玩家试玩。
            Barrage.Clear(); Barrage.ResetSegment(.02f); Battle.Health.Revive(0f);
            UnityEngine.Random.InitState(24013);
            Battle.PlayerBody.position=Vector2.zero;
            Time.timeScale=4f;
            float started=Time.time, timeout=Time.realtimeSinceStartup+15f;
            while(Battle.CurrentPhase==EndingBattle.Phase.Fighting && Time.time-started<30f && Time.realtimeSinceStartup<timeout) yield return null;
            Observations.Add("中心静止："+(Time.time-started).ToString("F2")+"游戏秒后状态="+Battle.CurrentPhase+"，生命="+Battle.Health.CurrentHealth);
            Check(Battle.Health.IsDead,"中心静止30秒仍未受到致死风险，请检查气味延迟与发射空隙");
            // 死亡流程拥有暂停，交还原倍速后恢复，避免污染编辑器下一次 Play。
            Time.timeScale=1f;
        }
    }
}
