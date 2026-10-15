# 密码门

## 已确认并实现

- 靠近终端显示“按 E 输入密码”；不要求任何感官。无视觉隐藏终端图片，提示和面板仍可见。
- 面板只包含四个数字槽和确认、关闭两个按钮。首次输入为 `0000`。
- 每位支持上下拖拽或鼠标滚轮，数字在 0～9 循环；向上增加、向下减少。Enter 确认，Esc 关闭。没有数字键盘按钮、删除按钮或 Backspace 操作。
- 错误显示“密码错误，请重试”，保留输入。关闭再打开也保留该终端的输入，不同终端分别记录。
- 打开面板时暂停玩家操作、感官切换、世界物理、怪物、游戏时间和音频。UI 不依赖 deltaTime，暂停期间仍能操作。
- 正确后关闭面板，终端提示“已解锁”；门永久打开，不再被压力板释放信号关闭，继续复用门的声音事件。
- 死亡保留解锁，开始新游戏恢复初始状态；继续游戏从所选存档恢复永久开门结果，不恢复未完成的数字输入。死亡、面板禁用、终端禁用/销毁或玩家被外部传送离开时会关闭面板并释放暂停。

## 使用

在主场景执行 **Perception → 添加密码门**。工具会创建已接线的密码门和终端，在 Player 上补上 PasswordPanel，并登记门/终端图像的视觉显隐与门声源。创建位置在玩家旁，使用者调整到合适门洞后保存场景；工具不会改瓦片。

也可以拖入 `Assets/Prefabs/World/PasswordDoor.prefab`，选中整个根对象，执行 **Perception → 接线选中密码门**。单独拖入预制体不会自动查找玩家或声场，必须完成接线。

| 对象 | 配置 |
| --- | --- |
| Password Terminal / PasswordTerminal | Password 默认 `1234`，必须四位数字，支持 `0012`；Interaction Range 默认 1.2；Door 已指向同组的门 |
| Password Terminal / Visual | 替换终端图片；仍通过 WorldVisualGroup 随视觉隐藏 |
| Door / Blocker | 门的实体碰撞体，保持 VisionBlocker 层及非 Trigger |
| Door / Clearance | 防夹 Trigger，尺寸完整覆盖门体并略留余量 |
| Door / SoundEmitter | 可配置开门 Clip，当前留空，Field 由接线菜单设置 |
| Player / PasswordPanel | Drag Pixels Per Step 默认 24；Panel Root、Slots、Message Label 和 Pause Menu 已指向 Game HUD 常驻 UGUI，数值越大拖拽越慢 |

终端与 NPC 共用 InteractionController：没有正在进行的对话时选择最近的可达对象，E 只触发一个交互。终端沿用交互阻挡层，不能隔墙操作；无视觉不影响可操作性。对话进行时继续原 NPC 流程。

复制整个已接线实例后，再对副本执行一次接线菜单，登记新的图片；内部 Door 引用随复制重映射。多个终端可手动指向同一扇门，其解锁提示共享门的状态。

## 实现边界与生命周期

- `World/PasswordTerminal`：保存密码、四位输入，校验后调用 Door.UnlockPermanently；用 OnEnable/OnDisable 注册/退订实例，供交互入口就近选择。不读取输入或控制暂停。
- `UI/PasswordPanel`：读取终端数字并同步 UGUI；PasswordDigitSlot 处理拖拽/滚轮，Update 处理 Enter，Esc 优先由 PauseMenuController 分配。进入时记录 Time.timeScale 和 AudioListener.pause，关闭恢复原值。监听 Health.Died，OnDisable 释放暂停，已有暂停时拒绝再打开。
- `Player/InteractionController`：复用 E 和可达性判断，在 NPC 与终端之间选择。PlayerController 开面板后立即停止本帧移动意图，暂停期间不读取玩法输入。
- `World/Door`：新增非序列化的本局永久解锁状态，与原压力板开门条件并列；维持原碰撞、防夹、显隐和 OpenChanged 事件。
- `DarknessWatcher`、`HearingNoiseLoad`、`AmbientProjectileEmitter`：暂停时跳过仍会在 Update 执行的危险判定/发射；其余物理与计时沿用缩放时间。
- `Editor/PasswordDoorSetup`：生成预制体、场景增量接线；`Editor/PasswordDoorChecks`：隔离工程回归。没有新输入系统、新 Layer 或新游戏场景。

2026-10-11 已迁移为 Game HUD 下常驻 UGUI，布局、图片与 TMP 外观可以直接在 Inspector 编辑；详见 [InteractionUI.md](InteractionUI.md)。未做关卡存档、动画滚筒、多层菜单或密码提示内容。

## 验证

2026-10-08：Unity 2022.3.62f3 隔离工程编译与 PASSWORD_DOOR_PASS 通过，覆盖统一 E 入口、无感官交互、无视觉图像隐藏、默认值/循环数字、错误与输入保留、暂停与原状态恢复、禁用/死亡释放暂停、永久开门、真实死亡重生、前导零。

自动化按组件入口验证状态与真实物理，不等同于鼠标/键盘手感验收。请在 Play Mode 实际拖动四个槽、滚动鼠标、按 Enter/Esc，确认合适的拖动速度和面板布局。未运行目标平台构建。

兼容性回归：PRESSURE_PLATE_PASS 与 HEARING_PASS 均通过，包含原门防夹、多来源信号、NPC 对话及死亡重生流程。
