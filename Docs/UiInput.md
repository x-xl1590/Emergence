# 感官 UI 与 Xbox 手柄（2026-10-17）

## 感官状态与鼠标

`SenseToggleButton` 首次交还玩家控制后，显示已解锁的四个感官；暂停、短时禁用控制与普通重生只禁用操作，不清除图标。开场未交还控制、未获得的能力和结局禁止切换仍隐藏。对白期间沿用 `DialogueFlow` 原有 Canvas 隐藏／恢复，不改对白流程。

显隐与许可分开：`PlayerController.AllowsSenseSwitching` 是展示资格，`CanToggleSenses` 仍是所有输入的唯一操作许可。鼠标、键盘、手柄最终都走 `TryToggleSense`。死亡保留视觉／听觉、关闭触觉／嗅觉的最新规则没有变化。

`UiPointerFeedback` 在鼠标移出时解除鼠标遗留的选择；原生 `Button.SpriteSwap` 继续负责悬停和按下。感官状态图片变化时重新计算原生过渡，不在每帧覆盖 `overrideSprite`。手柄焦点用不拦截点击的浅青白角标，鼠标输入恢复原表现，隐藏按钮会清除旧焦点。

## Xbox／XInput 操作

| 场合 | 操作 |
| --- | --- |
| 移动／开场向上挣脱 | 左摇杆；开场向上推 |
| NPC 交互／对白展开／下一句 | A |
| 暂停／恢复暂停 | Menu／Start |
| 菜单返回／关闭密码 | B |
| 视觉／听觉 | LB／RB |
| 触觉／嗅觉 | X／Y |
| 菜单选项 | 十字键或左摇杆，A 确认 |
| 设置滑条 | 左右，步长 5% |
| 密码输入 | 左右选数字，上下加减，A 验证，B 关闭 |
| 冰砖小游戏 | 十字键／左摇杆逐格移动，Menu 暂停；菜单 A/B |

连接后无需重启。摇杆径向死区 0.22，斜向幅度限制为 1；键鼠、触屏可随时接回。输入系统仍为 Unity 旧 Input Manager，没有安装新框架或插件。

`GamepadInput` 一帧只采样一次，确认／返回／暂停有消费标记，避免打开面板同一帧再触发确认。`GamepadUiNavigator` 在 BeforeSceneLoad 建立唯一常驻实例，场景加载／卸载刷新引用，运行时小游戏主动登记。仅导航最上层模态，禁用原生 Submit 导航以免双提交；新弹层和首次手柄焦点需要重新按 A。放弃感官／覆盖存档默认焦点放在返回／取消，沿用原事件，不绕过演出中的 CanvasGroup 输入锁。

InputManager 新增 Keyboard Move X/Y（WASD、方向键）和 Gamepad Move X/Y、Gamepad DPad X/Y（Windows Xbox 轴）。其它 InputManager 配置保留。PS／Switch 映射不在本次适配范围。

## 制作名单与第五关字图

标题 Canvas 下新增 `CreditsButton`、`CreditsOverlay`、`CreditsController`。入口在左下；`CreditsPanel` 控制打开与返回，6 人署名可在 Inspector 的 `_credits` 编辑。名单为尊下一式（程序），阿妍／芥岛／飞机（美术），喝彩（UI、策划与文案），热风（文案）。

`TitleCreditsLettering.png` 是同原标题手绘笔触的新字图，入口为深石墨色。实际第五关 `Level05_Starfield_Prototype` 的 `HandwrittenContinueLabel` 只换原 RawImage 字图为 `EndingContinueLettering.png`，保留原“继续感受”文案和 `EndingContinueAnimation` 的流彩、按压回弹、声音与原继续事件。原开始游戏 PNG 保留。

## 验证入口

- `Perception.EditorTests.UiInputIntegrationChecks.InputChecks()`：摇杆死区、斜向、消费一次、断开与设备切换。
- `SenseUiRecoveryChecks.Run()`：开场、解锁、暂停、恢复、临时禁用、悬停中切换／按住／移出、重新启用、重新解锁、手柄焦点。
- `GamepadMenuChecks.Run()`：模态作用域、初次确认保护、单次 Submit、密码、滑条、暂停下方向重复。

编辑器请求入口为 `Logs/UIInput20261017/request.txt`，内容 `checks`；不切换、保存或关闭用户场景。真实 Xbox 手柄的轴向／触感仍以实机验收为准，模拟检查不等于硬件验收。

### 本次实际结果

Unity 2022.3.62f3 编译通过。编辑模式的输入、显隐、悬停、密码和菜单检查通过；第五关实际 Play 启动检查无新增错误。隔离存档后在 GameScenes 真实四个按钮上检查解锁、悬停中切换、移出、暂停与恢复、临时禁用玩家／恢复，全部通过；实际 Canvas 尺寸和比例有效。检查结束恢复原第五关，主场景和原第五关文件哈希未变。

标题、制作名单、第五关继续共三张实际 Unity 预览已检查非空及视觉布局，6 人完整且无溢出。当前连接手柄数量为 0，Xbox 硬件按键、轴向和插拔仍未实机验收。证据保存在工作材料/20261017_UI可见性与手柄/Validation。

### 继续按钮的七色描边

“继续感受”的内区现在为黑色，彩色仅出现在原手绘轮廓的外描边与字形。边框、文字在同一时刻统一颜色，按红→橙→黄→绿→青→蓝→紫→红平滑循环；没有空间多色、彩色内填或闪白点。

`EndingContinueAnimation` 的 `Color Cycle Seconds` 调节完整七色周期，默认 7 秒，边框／文字共同读取同一未缩放时间和周期。暂停时仍继续变色，原按下、回弹、音效和继续事件沿用。`Assets/Resources/EndingContinue/FlowColor.shader` 中 `_Mode=0` 绘制黑色内区＋一层外描边，`_Mode=1` 读取透明字图。
