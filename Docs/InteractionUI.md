# 常驻 UGUI 对话、密码与暂停

> 2026-10-14：对话已升级为左侧完整主角、右侧 NPC，暂停世界，逐句说话人、E/点击继续且无跳过。区域独白与六怪 Timeline 共用流程，见 [DialogueUpgrade.md](DialogueUpgrade.md)。下文 NPC 不暂停世界及 Esc 结束描述属于旧实现；密码/暂停规则保持不变。

暂停按钮在 Awake 隐藏；开场及自动撞墙期间不显示，首次启用 PlayerController、交还控制后显示。之后仍沿用原可交互条件，暂停或死亡不再次隐藏入口，无需新增 Inspector 引用。

2026-10-11：NPC 对话和密码面板已从 OnGUI 迁移到主场景 Game HUD，编辑期创建并保存，运行时切换子对象显示。这里的“常驻”不是跨场景存档，也不使用 DontDestroyOnLoad。

## 场景配置

| 对象/组件 | 可配置内容 |
| --- | --- |
| NPC / SingingNpc | Display Name、Dialogue；每个 NPC 单独填写，仍共用一套对话 UI |
| NPC / SoundEmitter | 歌声 Clip、范围、响度；交流停歌，结束恢复 |
| Player / InteractionController | Talk Range、Interaction Blockers、玩家及感官引用；判断 NPC/终端交互许可 |
| Game HUD / NpcDialogueView | Interaction、Dialogue Root、Speaker Name、Line、Prompt 的引用 |
| Game HUD / NPC Dialogue | 对话框 Image、RectTransform；子对象 Speaker Name 和 Dialogue Text 的 TMP 字体/字号/颜色/尺寸 |
| Game HUD / Interaction Prompt | NPC/终端共用提示文字的 TMP 外观与位置；内容来自当前交互状态 |
| 终端 / PasswordTerminal | Password、Door、Interaction Range；每个终端分别保留输入，不把密码存入 UI |
| Player / PasswordPanel | Panel Root、四个 Slots、Message Label、Pause Menu、Drag Pixels Per Step |
| Game HUD / Password Panel / Frame | 四个 Digit、标题、操作说明、错误文本、Confirm/Close；可直接编辑布局、图片与 TMP 外观 |
| Digit 1～4 / PasswordDigitSlot | Label；控制器在打开时绑定当前终端槽位，不需要每个终端复制 UI |
| Game HUD / PauseMenuController | Player、Interaction、Password、Panel Root、Pause Button |
| 同上 / Respawn | 指向 Level Flow 上的 PlayerRespawn；Retry Button 调用 Retry，先恢复暂停再发起当前检查点重生 |
| Game HUD / Pause Panel | 复用用户面板；Continue Button 恢复、Retry Button 重试、Title Button 保存并返回标题；新增 Settings Button、Save Button |
| Game HUD / SaveMenuController | Settings、三槽面板、覆盖确认、状态文字与 GameSaveController 引用，详见 SaveSystem.md |

不要把 NpcDialogueView 放到会隐藏的 NPC Dialogue 子对象，也不要把 PauseMenuController 放到 Pause Panel 上。控制器保留在 Game HUD；PasswordPanel 继续挂在 Player。隐藏面板时，控制器仍需接收输入、状态更新或恢复暂停。

UI 使用已有 Screen Text 的 TMP 字体资产。NPC 正文、名字与提示不拦截鼠标；密码全屏底板拦截点击，避免点到后方 HUD。密码 Canvas 排序为 150，暂停面板为 200，高于字幕 100；Game HUD 原排序 40 保留。

## 交互与暂停边界

- NPC 要求距离足够、交互无遮挡；无需听觉也可按 E 交谈，但未解锁/关闭听觉仅显示一句 `............`。主场景由 DialogueFlow 暂停世界，E 补全/继续，无 Esc 跳过；听觉开启后显示原文和主角回应。最新立绘、暂停与区域独白规则见 [DialogueUpgrade.md](DialogueUpgrade.md)。
- 密码仍不要求感官；四位初始 0000，各位 0～9 循环；拖动按 Canvas 比例换算，滚轮向上增加、向下减少。
- Confirm Button 调用 PasswordPanel.ConfirmFromButton；Close Button 调用 Close。Enter 确认，错误保留修改，正确本局永久开门，死亡不清解锁。
- Pause Button 已移除复制感官按钮遗留的 SenseToggleButton.Toggle 事件，改为 PauseMenuController.Open；Continue Button 调用 Resume。
- Retry Button 调用 PauseMenuController.Retry → PlayerRespawn.TryRetry → Health.TryEndLife，使用原有 Died 事件和重生流程。主动重试不受复活/受伤保护阻止，普通伤害仍受保护。保留感官解锁、永久门和拾取进度，感官全关，怪物复位；箱子不复位；IsRetrying 标记让字幕与音频跳过死亡表现，不重载场景。
- Esc 由 PauseMenuController 统一分配：密码打开先关闭密码；NPC 对话中先结束对话；普通游戏打开暂停菜单；菜单中恢复。不在同一次 Esc 中连续关闭和再打开。
- 暂停菜单与密码面板都冻结游戏时间和音频，并恢复进入前数值；不强制总是恢复为 1。两者不叠加，解锁演出已持有暂停时也不能打开菜单。
- 开场交接前、死亡期间和其他不可操作状态不能打开暂停菜单；NPC 对话中暂停按钮暂不可用，先结束对话。
- 打开暂停本身不写入存档；“存档”打开三槽选择，“返回标题”保存当前槽。关闭/禁用暂停控制器会恢复其持有的时间和音频状态；PasswordPanel 原有死亡、禁用和离开终端的关闭规则保留。
- EventSystem 的导航事件关闭，Enter/Esc 由控制器处理，避免 UGUI Submit 与键盘确认重复触发；鼠标指针事件仍正常。

## 类的职责

```mermaid
classDiagram
NpcDialogueView --> InteractionController : 读取名字正文提示
InteractionController --> SingingNpc : 交流规则
InteractionController --> PasswordPanel : 打开
PasswordPanel --> PasswordTerminal : 数字和校验
PasswordPanel --> PasswordDigitSlot : 绑定并显示
PasswordDigitSlot --> PasswordPanel : 拖动滚轮请求
PasswordTerminal --> Door : 永久解锁
PauseMenuController --> InteractionController : Esc结束对话
PauseMenuController --> PasswordPanel : Esc关闭密码
PauseMenuController --> PlayerController : 可操作条件
PauseMenuController --> PlayerRespawn : TryRetry
PlayerRespawn --> Health : TryEndLife与Died
PauseMenuController --> Button : 暂停入口可用性
```

新增脚本均在 Assets/Scripts/UI：
- NpcDialogueView：只负责常驻 UI 显示，避免重新把绘制放回交互规则。
- PasswordDigitSlot：一个槽的 UGUI 指针输入，可复用四份；终端持有真实数据。
- PauseMenuController：用户暂停菜单及 Esc 优先级，不接管感官或怪物规则。

PasswordPanel 改用 UGUI 引用，删除 GUIStyle、OnGUI、GUIUtility 鼠标捕获；InteractionController 删除 OnGUI，并公开只读 CurrentLine/Prompt。原密码规则、NPC 内容、门状态不迁移到显示组件。

当前采用互斥暂停入口，未为三个用途引入通用暂停栈；PasswordPanel、SenseUnlockFlow、PauseMenuController 分别只恢复自身持有的暂停。以后若允许菜单叠加打开，需先改暂停所有权方案。

## 编辑工具与验证

主场景已接线保存，无需重新安装。若需要修复引用：Perception → UI → 接入对话密码与暂停。工具复用用户 Game HUD、暂停面板和按钮，不移动关卡、不改 NPC 文案或终端密码。重复执行不重复添加相同点击事件，也不重建现有面板布局。

检查入口：Perception → UI → 验证对话密码与暂停。会进入 Play Mode，在远离关卡的临时对象上验证后自动退出，不保存测试 NPC/门或测试时的位置。运行前先保存场景，并使用当前跳过开场的测试配置。

本轮 Unity 编译和 Play Mode 检查通过：NPC 文字同步/继续/Esc；真实 UGUI 指针处理器的滚轮/拖动；错误与正确密码；两种暂停的时间/音频恢复；暂停/继续按钮事件；Esc 优先级、禁用清理和不抢占演出暂停。尚未验证最终平台构建。

重试接入后追加检查通过：Retry Button 真实事件、受伤保护期内主动重试只触发一次 Died、回当前检查点、恢复生命、保留能力但全关、永久门保留、箱子不复位。

## 暂停入口图标（2026-10-11）

`Game HUD / Pause Button / Icon` 使用 `Assets/Art/ui_symbol/icons/pause.png`：参考 ui_symbol 的淡金色多圈外框，内部为双竖线，透明背景。Button 改用原生 Color Tint，正常、悬停、按下和禁用共用暂停图案，清除旧感官 Sprite Swap 引用；背景圆盘、布局及 Open 点击事件保留。无需新增脚本或手工接线。

素材使用内置 ImageGen 生成。最终提示要求：透明背景、淡金色紧密同心圆框、内部仅两条等长竖线、圆角、无文字和角标。未修改原有感官素材。已静态核对 Sprite GUID 和原点击事件；尚未执行本次 Unity Play Mode 验证。请在开场结束后检查图标、悬停/按下反馈，并点击打开暂停、按 Esc 恢复。
