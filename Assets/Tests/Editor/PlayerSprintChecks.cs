#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Perception.Player;
using Perception.Senses;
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
    /// <summary>显式隔离工程的空场景 Play 检查；真实 UGUI Pointer 事件和 2D 物理，不运行正式关卡或存档。</summary>
    public static class PlayerSprintChecks
    {
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new List<string>();
        private static string _output;
        private static double _started;
        private static bool _ran;
        [Serializable] private sealed class Report
        {
            public bool passed, gameScenesLoaded, saveApiUsed, nativeBatchFocus, editorOnlyFocusFixtureUsed;
            public string error; public string[] checks; public float baseSpeed, sprintMultiplier, normalDistance, sprintDistance;
            public Vector3 interactionPlayerTransformPosition, interactionNpcPosition, interactionNpcColliderCenter;
            public Vector2 interactionPlayerBodyPosition;
            public bool interactionPlayerCanReceive, interactionNpcActive, interactionCanReach, interactionOverlapContainsNpc;
            public int interactionOverlapHits;
        }
        private static readonly Report Evidence = new Report();

        // -executeMethod Perception.EditorTests.PlayerSprintChecks.RunBatch
        // -playerSprintChecksIsolated -playerSprintChecksOutput <目录>；拒绝普通编辑器执行。
        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode || !args.Contains("-playerSprintChecksIsolated"))
                throw new InvalidOperationException("疾跑检查只允许显式隔离 batch 工程运行。");
            int index = Array.IndexOf(args, "-playerSprintChecksOutput");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少隔离检查报告目录。");
            _output = Path.GetFullPath(args[index + 1]); Directory.CreateDirectory(_output);
            Results.Clear(); _ran = false; _started = EditorApplication.timeSinceStartup;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.update += Tick; EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _started > 90) { Finish(new TimeoutException("疾跑隔离检查超时。")); return; }
            if (!EditorApplication.isPlaying || _ran) return;
            _ran = true;
            try { Run(); Finish(null); } catch (Exception error) { Finish(error); }
        }

        private static void Run()
        {
            float oldTime = Time.timeScale; bool oldPause = AudioListener.pause;
            SimulationMode2D oldMode = Physics2D.simulationMode; GameObject root = null;
            var focusProbe = typeof(PlayerInputReader).GetField("_editorFocusProbe", BindingFlags.Static | BindingFlags.NonPublic);
            object previousFocusProbe = focusProbe?.GetValue(null);
            try
            {
                Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.Contains("GameScenes"), "只运行空隔离场景，未载入 GameScenes");
                Evidence.nativeBatchFocus = Application.isFocused;
                Check(focusProbe != null && PlayerInputReader.HasApplicationFocus == Application.isFocused,
                    "生产默认焦点完全沿用 Application.isFocused；编辑器测试 probe 默认没有覆盖");
                // batch 编辑器没有前台游戏窗口。仅该显式隔离测试注入焦点，正式构建不包含此字段。
                focusProbe.SetValue(null, new Func<bool>(() => true)); Evidence.editorOnlyFocusFixtureUsed = true;
                Check(PlayerInputReader.HasApplicationFocus, "隔离输入检查启用 Editor-only 焦点夹具，保留生产失焦门控");
                Time.timeScale = 1; Physics2D.simulationMode = SimulationMode2D.Script;
                root = new GameObject("Isolated Player Sprint Checks"); root.SetActive(false);
                var playerObject = Child(root, "Player"); var body = playerObject.AddComponent<Rigidbody2D>();
                body.gravityScale = 0; body.freezeRotation = true; body.interpolation = RigidbodyInterpolation2D.None;
                var input = playerObject.AddComponent<PlayerInputReader>(); var motor = playerObject.AddComponent<ActorMotor2D>();
                var senses = playerObject.AddComponent<SenseController>(); var password = playerObject.AddComponent<PasswordPanel>();
                var interaction = playerObject.AddComponent<InteractionController>(); var player = playerObject.AddComponent<PlayerController>();
                Set(interaction, "_player", player); Set(interaction, "_senses", senses);
                Set(player, "_interaction", interaction); Set(player, "_input", input); Set(player, "_motor", motor); Set(player, "_senses", senses);
                var eventSystem = Child(root, "EventSystem").AddComponent<EventSystem>();
                var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                canvasObject.transform.SetParent(root.transform, false); var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var controlsObject = Ui(canvasObject.transform, "Controls"); var controlsRect = controlsObject.GetComponent<RectTransform>();
                controlsRect.anchorMin = Vector2.zero; controlsRect.anchorMax = Vector2.one; controlsRect.offsetMin = controlsRect.offsetMax = Vector2.zero;
                var group = controlsObject.AddComponent<CanvasGroup>(); var controls = controlsObject.AddComponent<MobileControlsView>();
                var safeObject = Ui(controlsObject.transform, "Safe Area"); var safe = safeObject.GetComponent<RectTransform>();
                safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = safe.offsetMax = Vector2.zero;
                var stickObject = Ui(safe, "Joystick"); var stickRect = stickObject.GetComponent<RectTransform>();
                stickRect.sizeDelta = new Vector2(220, 220); stickRect.anchoredPosition = new Vector2(-200, 0); stickObject.AddComponent<Image>();
                var knob = Ui(stickRect, "Knob").GetComponent<RectTransform>(); knob.sizeDelta = new Vector2(88, 88);
                var joystick = stickObject.AddComponent<MobileJoystick>();
                var actionObject = Ui(safe, "Action"); var actionRect = actionObject.GetComponent<RectTransform>();
                actionRect.sizeDelta = new Vector2(160, 160); actionRect.anchoredPosition = new Vector2(200, 0);
                var image = actionObject.AddComponent<Image>(); var button = actionObject.AddComponent<Button>(); button.targetGraphic = image;
                var label = Ui(actionRect, "Label").AddComponent<TextMeshProUGUI>(); label.font = TMP_Settings.defaultFontAsset; label.raycastTarget = false;
                var action = actionObject.AddComponent<MobileContextActionButton>();
                Set(controls, "_player", player); Set(controls, "_input", input); Set(controls, "_interaction", interaction);
                Set(controls, "_canvasGroup", group); Set(controls, "_safeAreaRoot", safe); Set(controls, "_joystick", joystick); Set(controls, "_actionButton", action);
                Set(joystick, "_input", input); Set(joystick, "_controls", controls); Set(joystick, "_baseRect", stickRect); Set(joystick, "_knob", knob);
                Set(action, "_input", input); Set(action, "_player", player); Set(action, "_interaction", interaction);
                Set(action, "_controls", controls); Set(action, "_button", button); Set(action, "_label", label);
                var npcObject = Child(root, "NPC"); npcObject.transform.position = new Vector3(20, 0);
                var npcCollider = npcObject.AddComponent<CircleCollider2D>(); npcCollider.radius = .25f;
                var npc = npcObject.AddComponent<SingingNpc>();
                var doorObject = Child(root, "Door"); doorObject.transform.position = new Vector3(30, 0);
                var blocker = doorObject.AddComponent<BoxCollider2D>();
                var clearanceObject = Child(doorObject, "Clearance"); var clearanceCollider = clearanceObject.AddComponent<BoxCollider2D>(); clearanceCollider.isTrigger = true;
                var clearance = clearanceObject.AddComponent<ActorOverlapArea>(); Set(clearance, "_area", clearanceCollider);
                var door = doorObject.AddComponent<Door>(); Set(door, "_blocker", blocker); Set(door, "_clearance", clearance);
                var terminalObject = Child(root, "Terminal"); terminalObject.transform.position = new Vector3(20, 2);
                var terminal = terminalObject.AddComponent<PasswordTerminal>(); Set(terminal, "_door", door); Set(terminal, "_password", "0000");
                root.SetActive(true); Canvas.ForceUpdateCanvases(); Physics2D.SyncTransforms();
                Evidence.baseSpeed = motor.MoveSpeed; Evidence.sprintMultiplier = player.SprintMultiplier;
                Check(Mathf.Abs(player.SprintMultiplier - 1.6f) < .001f, "默认玩家疾跑倍率 1.6，Inspector 可调");
                Check(!controls.ForceMobilePreview && !controls.IsVisible && group.alpha == 0, "桌面模式默认隐藏触屏控件，不覆盖原 HUD");
                controls.ForceMobilePreview = true; Canvas.ForceUpdateCanvases();
                Check(controls.IsVisible && controls.CanReceiveInput && group.interactable && group.blocksRaycasts, "Inspector 手机预览显示并允许 UGUI 输入");
                Check(button.onClick.GetPersistentEventCount() == 0, "手机动作键没有第二条 onClick 交互接线");

                // 持续按键/虚拟输入经原 Reader → Controller → Motor → Physics2D，不直接模拟公式。
                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(false); Invoke(player, "Update");
                Vector2 initial = body.position; StepPhysics(motor, 10); Evidence.normalDistance = Vector2.Distance(initial, body.position);
                Check(Mathf.Abs(Evidence.normalDistance - motor.MoveSpeed * .2f) < .015f && !player.IsSprinting, "原速度物理移动 0.2 秒，未按疾跑保持 1 倍");
                input.SetVirtualSprint(true); Invoke(player, "Update"); initial = body.position; StepPhysics(motor, 10);
                Evidence.sprintDistance = Vector2.Distance(initial, body.position);
                Check(Mathf.Abs(Evidence.sprintDistance / Evidence.normalDistance - 1.6f) < .02f && player.IsSprinting, "按住疾跑通过同一物理移动达到 1.6 倍");
                input.SetVirtualMove(new Vector2(1, 1)); Invoke(player, "Update"); initial = body.position; StepPhysics(motor, 10);
                Check(Mathf.Abs(Vector2.Distance(initial, body.position) - Evidence.sprintDistance) < .02f, "疾跑斜向归一化，不额外加速");
                input.SetVirtualSprint(false); Invoke(player, "Update");
                Check(Mathf.Abs(motor.SpeedMultiplier - 1) < .001f && !player.IsSprinting, "松开疾跑立即恢复原倍率");
                input.SetVirtualMove(Vector2.zero); Invoke(player, "Update"); Invoke(motor, "FixedUpdate");
                Check(motor.MoveIntent == Vector2.zero && body.velocity == Vector2.zero, "松开移动立即停下，无残留速度");
                motor.SetMoveIntent(Vector2.right, 1.6f); motor.SetMoveIntent(Vector2.up);
                Check(motor.SpeedMultiplier == 1, "怪物/旧调用的单参数移动仍固定 1 倍");
                motor.SetMoveIntent(Vector2.right, 1.6f); motor.Stop();
                Check(motor.SpeedMultiplier == 1 && body.velocity == Vector2.zero, "Stop 同时清理疾跑倍率与刚体速度");
                motor.SetMoveIntent(Vector2.right, 1.6f); motor.BeginMoving(Vector2.up);
                Check(motor.SpeedMultiplier == 1 && Mathf.Abs(body.velocity.magnitude - motor.MoveSpeed) < .001f, "开场 BeginMoving 不继承旧疾跑倍率");
                motor.Stop(); ResetPosition(body);

                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); input.QueueInteract();
                var first = input.ReadFrame(); var second = input.ReadFrame();
                Check(first.InteractPressed && !second.InteractPressed && first.SprintHeld && first.Move == Vector2.right, "交互请求仅消费一次，移动/疾跑持续按住");
                input.ClearVirtualInput();
                Check(input.ReadFrame().Move == Vector2.zero && !input.ReadFrame().SprintHeld, "ClearVirtualInput 清除触屏移动与疾跑");
                Check(new PlayerInputFrame(new Vector2(5, 5), SenseKind.None, sprintHeld: true).Move.magnitude <= 1.0001f,
                    "输入帧合成向量限制长度，键盘与触屏叠加不突破上限");
                Set(player, "_allowSenseSwitching", false); input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); Invoke(player, "Update");
                Check(!player.CanToggleSenses && player.CanReceiveMovementInput && player.IsSprinting, "结局禁感官切换不错误阻止移动或 Shift 疾跑"); Set(player, "_allowSenseSwitching", true);
                foreach (string lifecycle in new[] { "OnApplicationFocus", "OnApplicationPause" })
                {
                    input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); Invoke(player, "Update");
                    Invoke(player, lifecycle, lifecycle == "OnApplicationPause");
                    Check(motor.MoveIntent == Vector2.zero && motor.SpeedMultiplier == 1 && !input.ReadFrame().SprintHeld,
                        lifecycle + " 立即释放移动和疾跑，不留按住状态");
                }
                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); player.enabled = false;
                Check(motor.MoveIntent == Vector2.zero && !input.ReadFrame().SprintHeld, "禁用玩家清理输入；开场/重生不会带入疾跑"); player.enabled = true;
                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); Invoke(player, "Update"); input.enabled = false; Invoke(player, "Update");
                Check(motor.MoveIntent == Vector2.zero && motor.SpeedMultiplier == 1, "禁用输入器后控制器停止物理移动，不保留旧疾跑"); input.enabled = true;
                Check(!input.ReadFrame().SprintHeld && input.ReadFrame().Move == Vector2.zero, "禁用/重新启用输入器无触屏残留");
                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); Invoke(player, "Update"); motor.enabled = false; Invoke(player, "Update");
                Check(!player.CanReceiveMovementInput && motor.MoveIntent == Vector2.zero && !input.ReadFrame().SprintHeld,
                    "禁用 Motor 同时停止并清输入，不接受手机手势"); motor.enabled = true;
                input.SetVirtualMove(Vector2.right); input.SetVirtualSprint(true); Time.timeScale = 0; Invoke(player, "Update"); controls.Refresh();
                Check(motor.MoveIntent == Vector2.zero && !controls.IsVisible && !input.ReadFrame().SprintHeld, "暂停释放并隐藏手机输入，不能偷跑");
                Time.timeScale = 1; controls.Refresh();

                Check(!interaction.RefreshAvailableInteraction(), "远处 NPC/终端不显示交互");
                // Script 模拟同一 tick 内，刚体读数与 Transform 的同步不能假定已由 PlayerLoop 完成。
                ResetPosition(body);
                npcObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms();
                var nearby = new List<Collider2D>();
                float talkRange = (float)typeof(InteractionController).GetField("_talkRange", Private).GetValue(interaction);
                Physics2D.OverlapCircle(interaction.transform.position, talkRange, new ContactFilter2D { useTriggers = false }, nearby);
                Evidence.interactionPlayerTransformPosition = interaction.transform.position; Evidence.interactionPlayerBodyPosition = body.position;
                Evidence.interactionNpcPosition = npc.transform.position; Evidence.interactionNpcColliderCenter = npcCollider.bounds.center;
                Evidence.interactionPlayerCanReceive = player.CanReceiveMovementInput; Evidence.interactionNpcActive = npc.isActiveAndEnabled;
                Evidence.interactionCanReach = (bool)typeof(InteractionController).GetMethod("CanReach", Private).Invoke(interaction, new object[] { npc });
                Evidence.interactionOverlapHits = nearby.Count; Evidence.interactionOverlapContainsNpc = nearby.Contains(npcCollider);
                Check(interaction.RefreshAvailableInteraction() && interaction.InteractionNpc == npc,
                    "无听觉也按原规则识别范围内 NPC；fixture: playerTransform=" + Evidence.interactionPlayerTransformPosition +
                    ", body=" + Evidence.interactionPlayerBodyPosition + ", npc=" + Evidence.interactionNpcPosition +
                    ", collider=" + Evidence.interactionNpcColliderCenter + ", canMove=" + Evidence.interactionPlayerCanReceive +
                    ", active=" + Evidence.interactionNpcActive + ", reachable=" + Evidence.interactionCanReach +
                    ", overlapHits=" + Evidence.interactionOverlapHits + ", containsNpc=" + Evidence.interactionOverlapContainsNpc);
                interaction.HandleInput(true, false);
                Check(interaction.IsTalking && !player.CanReceiveMovementInput && !interaction.HasAvailableInteraction, "同一查询实际 E 交谈成功，交谈期间禁止移动/疾跑");
                interaction.EndConversation(); npcObject.transform.position = new Vector3(20, 0); terminalObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms();
                Check(interaction.RefreshAvailableInteraction() && interaction.InteractionNpc == null, "密码终端与 NPC 共享真实焦点查询");
                interaction.HandleInput(true, false); Check(password.IsOpen && Time.timeScale == 0, "同一 E 入口能打开密码面板并沿用暂停"); password.Close();
                terminalObject.transform.position = new Vector3(20, 2); Physics2D.SyncTransforms();
                Check(!interaction.RefreshAvailableInteraction(), "移出终端范围立即恢复疾跑模式");
                npcObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms();
                var wallObject = Child(root, "Interaction Wall"); wallObject.layer = 8; wallObject.transform.position = new Vector3(.4f, 0);
                var wallCollider = wallObject.AddComponent<BoxCollider2D>(); wallCollider.size = new Vector2(.1f, 2);
                Set(interaction, "_interactionBlockers", (LayerMask)(1 << 8)); Physics2D.SyncTransforms();
                Check(!interaction.RefreshAvailableInteraction(), "真实墙体 Linecast 阻止隔墙 NPC 交互");
                npcObject.transform.position = new Vector3(20, 0); terminalObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms();
                Check(!interaction.RefreshAvailableInteraction(), "相同墙体也阻止隔墙密码终端交互");
                Object.DestroyImmediate(wallObject); Physics2D.SyncTransforms();
                Check(interaction.RefreshAvailableInteraction(), "移除遮挡终端重新可用");
                Check(terminal.TryUnlock() && terminal.IsUnlocked && !interaction.RefreshAvailableInteraction(), "已永久解锁终端不再抢占手机疾跑键");
                terminalObject.transform.position = new Vector3(20, 2); ResetPosition(body);

                // 真实 EventSystem PointerEventData：双指、独占、退出、失焦以及上下文中途改变。
                controls.Refresh(); action.RefreshContext(); Canvas.ForceUpdateCanvases();
                Vector2 stickCenter = RectTransformUtility.WorldToScreenPoint(null, stickRect.position);
                Vector2 actionCenter = RectTransformUtility.WorldToScreenPoint(null, actionRect.position);
                var movePointer = Pointer(eventSystem, 101, stickCenter + Vector2.right * 70);
                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerDownHandler);
                Check(input.ReadFrame().Move.x > .5f && knob.anchoredPosition.x > 0, "真实摇杆按下提交方向并移动摇杆头");
                var otherMove = Pointer(eventSystem, 102, stickCenter + Vector2.left * 70);
                ExecuteEvents.Execute(stickObject, otherMove, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(stickObject, otherMove, ExecuteEvents.dragHandler);
                Check(input.ReadFrame().Move.x > .5f, "摇杆只认首个触点，第二根手指不会抢方向");
                var sprintPointer = Pointer(eventSystem, 201, actionCenter);
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler); Invoke(player, "Update");
                Check(player.IsSprinting && label.text == "疾跑", "双指同时摇杆＋动作键，无目标时按住疾跑");
                ExecuteEvents.Execute(actionObject, Pointer(eventSystem, 202, actionCenter), ExecuteEvents.pointerUpHandler);
                Check(input.ReadFrame().SprintHeld, "其他触点抬起不会误释放疾跑指");
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerUpHandler); Invoke(player, "Update");
                Check(!player.IsSprinting && input.ReadFrame().Move.x > .5f, "松开疾跑保留另一指摇杆方向");
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerUpHandler); Invoke(player, "Update");
                Check(motor.MoveIntent == Vector2.zero && input.ReadFrame().SprintHeld && knob.anchoredPosition == Vector2.zero, "摇杆指松开归零，不误释放独立动作指");
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerExitHandler);
                Check(!input.ReadFrame().SprintHeld, "疾跑指划出动作键立即释放");

                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                npcObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms(); action.RefreshContext(); Invoke(player, "Update");
                Check(label.text == "交互" && !player.IsSprinting && !interaction.IsTalking && !input.ReadFrame().InteractPressed,
                    "疾跑途中遇到 NPC 只停止疾跑并切标签，不自动触发交谈");
                npcObject.transform.position = new Vector3(20, 0); Physics2D.SyncTransforms(); action.RefreshContext();
                Check(!input.ReadFrame().SprintHeld && label.text == "疾跑", "目标离开也不自动恢复旧手势的疾跑，必须重新按下");
                npcObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms(); action.RefreshContext();
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                var queued = input.ReadFrame(); Check(queued.InteractPressed && !queued.SprintHeld, "重新按下交互模式只排队一次 E，不混入疾跑");
                Check(!input.ReadFrame().InteractPressed, "手机交互不因持有和 Button 回调重复排队");
                npcObject.transform.position = new Vector3(20, 0); Physics2D.SyncTransforms(); action.RefreshContext();
                Check(!input.ReadFrame().SprintHeld, "交互手势期间目标离开不会突然转为疾跑");
                npcObject.transform.position = new Vector3(.8f, 0); Physics2D.SyncTransforms();
                interaction.HandleInput(queued.InteractPressed, false); controls.Refresh();
                Check(interaction.IsTalking && !controls.IsVisible && input.ReadFrame().Move == Vector2.zero, "手机交谈沿用原逻辑并释放摇杆/隐藏触屏输入");
                interaction.EndConversation(); npcObject.transform.position = new Vector3(20, 0); Physics2D.SyncTransforms(); controls.Refresh(); action.RefreshContext();
                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler); action.enabled = false;
                Check(!input.ReadFrame().SprintHeld && input.ReadFrame().Move.x > .5f, "禁用动作组件只释放动作，不误清另一指摇杆"); action.enabled = true;
                joystick.enabled = false;
                Check(input.ReadFrame().Move == Vector2.zero && knob.anchoredPosition == Vector2.zero, "禁用摇杆归零输入与视觉"); joystick.enabled = true;
                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                button.interactable = false; action.RefreshContext();
                Check(!input.ReadFrame().SprintHeld && !action.IsHolding && input.ReadFrame().Move.x > .5f,
                    "原生 Button 不可交互时取消疾跑手势，保留摇杆指"); button.interactable = true;
                ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                focusProbe.SetValue(null, new Func<bool>(() => false));
                foreach (object target in new object[] { input, player, joystick, action, controls }) Invoke(target, "OnApplicationFocus", false);
                Check(!PlayerInputReader.HasApplicationFocus && !controls.IsVisible && !action.IsHolding && !joystick.IsHolding &&
                    input.ReadFrame().Move == Vector2.zero && !input.ReadFrame().SprintHeld && motor.MoveIntent == Vector2.zero,
                    "真实失焦回调＋失焦门控释放双指、动作反馈与移动，不只是略过焦点判断");
                focusProbe.SetValue(null, new Func<bool>(() => true)); Invoke(controls, "OnApplicationFocus", true);
                Check(controls.IsVisible && input.ReadFrame().Move == Vector2.zero && !input.ReadFrame().SprintHeld,
                    "恢复焦点不自动恢复失焦前的摇杆或疾跑");
                ExecuteEvents.Execute(stickObject, movePointer, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(actionObject, sprintPointer, ExecuteEvents.pointerDownHandler);
                controls.ForceMobilePreview = false;
                Check(!controls.IsVisible && !group.blocksRaycasts && input.ReadFrame().Move == Vector2.zero && !input.ReadFrame().SprintHeld,
                    "切回桌面隐藏层立即清全部触屏状态，不留下透明挡点击层");
                Check(Time.timeScale == 1, "输入组件不更改世界时间尺度");
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                if (focusProbe != null) focusProbe.SetValue(null, previousFocusProbe);
                Physics2D.simulationMode = oldMode; Time.timeScale = oldTime; AudioListener.pause = oldPause;
            }
        }

        private static void StepPhysics(ActorMotor2D motor, int frames)
        { for (int i = 0; i < frames; i++) { Invoke(motor, "FixedUpdate"); Physics2D.Simulate(.02f); } }
        private static void ResetPosition(Rigidbody2D body)
        {
            body.velocity = Vector2.zero; body.position = Vector2.zero;
            body.transform.position = new Vector3(0, 0, body.transform.position.z); Physics2D.SyncTransforms();
        }
        private static PointerEventData Pointer(EventSystem events, int id, Vector2 position) => new PointerEventData(events)
        { pointerId = id, position = position, button = PointerEventData.InputButton.Left };
        private static GameObject Child(GameObject parent, string name)
        { var child = new GameObject(name); child.transform.SetParent(parent.transform, false); return child; }
        private static GameObject Ui(Transform parent, string name)
        { var child = new GameObject(name, typeof(RectTransform)); child.transform.SetParent(parent, false); return child; }
        private static void Set(object target, string field, object value)
        { var info = target.GetType().GetField(field, Private); if (info == null) throw new MissingFieldException(target.GetType().Name, field); info.SetValue(target, value); }
        private static void Invoke(object target, string method, params object[] args)
        { var info = target.GetType().GetMethod(method, Private); if (info == null) throw new MissingMethodException(target.GetType().Name, method); info.Invoke(target, args); }
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); Results.Add(message); }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Tick; if (error != null) Debug.LogException(error);
            Evidence.passed = error == null; Evidence.error = error?.ToString(); Evidence.checks = Results.ToArray();
            Evidence.gameScenesLoaded = false; Evidence.saveApiUsed = false;
            File.WriteAllText(Path.Combine(_output, "play-checks.json"), JsonUtility.ToJson(Evidence, true));
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
#endif
