# Shift 疾跑与手机交互复用（2026-10-18）

电脑按住左/右 Shift 移动时疾跑，松开恢复原速度。倍率在原玩家 `PlayerController > Sprint Multiplier` 配置，默认 **1.6**。沿用原 Rigidbody2D 运动和碰撞，移动意图仍归一化，斜向不额外变快；没有改怪物速度、开场自动移动或存档字段。原四方向行走素材在疾跑时同步提高步频。

主关卡 `GameScenes` 在手机自动显示左下摇杆和右下圆形动作键，使用现有 `CircleBase.png`、`CircleRing.png` 和原 HUD 字体。原四感官行、暂停与桌面排版不移动。动作键的规则是：

| 按下时的状态 | 显示 | 行为 |
| --- | --- | --- |
| 有可达 NPC 或未解锁密码终端 | 交互 | 按下一次交互，沿用原 E 入口 |
| 没有可交互目标 | 疾跑 | 按住并推动摇杆时疾跑，松开停止加速 |
| 按住疾跑后走进交互范围 | 交互 | 立即取消本次疾跑；松开再按才交互，避免误开对话 |
| 交互手势持有期间离开目标 | 疾跑 | 不把原手势转换为疾跑，需重新按下 |

拖出动作按钮、松手、暂停、对话、死亡、失焦、输入/玩家禁用、手机 UI 隐藏均清理触屏持有状态。摇杆和动作键各独占首根触摸指针，另一根手指不能抢占；摇杆松手只清移动，动作键松手只清疾跑。手机按钮不接管对话推进，继续使用原对话面板的点击。

## 现有核心类的改动

| 类 | 改动与边界 |
| --- | --- |
| PlayerInputFrame | 新增 `SprintHeld`；构造器末尾可选参数，旧调用保持兼容 |
| PlayerInputReader | 统一采样左右 Shift；接收虚拟 Move/Sprint 和单次交互队列，暂停/失焦/禁用清理缓存 |
| PlayerController | 提供独立的移动许可、疾跑倍率和状态；仅玩家向 Motor 提交速度倍率，交互仍走原 Controller |
| ActorMotor2D | 新增两参数 `SetMoveIntent(direction,multiplier)`；旧单参数调用、`BeginMoving` 和 `Stop` 均恢复倍率 1；不改变基础 MoveSpeed |
| InteractionController | `RefreshAvailableInteraction` 复用原距离、墙挡、同场景和最近目标筛选；排除已解锁终端，避免无操作目标挡住 NPC |
| PlayerWalkAnimator | 仍以真实位移决定站立/行走；移动时将原 PlaybackSpeed 乘以当前速度倍率，不替换动画素材 |

`CanReceiveMovementInput` 独立于 `CanToggleSenses`，因此结局即使关闭感官切换也可使用 Shift。开场和重生仍通过原 PlayerController/输入启停管理操作权，不为疾跑绕过这些规则。

## 新增 UGUI 组件与场景接线

新层级在 `GameScenes` 原 Game HUD Canvas 下：`Mobile Controls 手机操作 / Safe Area 安全区`。沿用原 CanvasScaler、GraphicRaycaster 与 EventSystem，不新建第二套 UI 系统。

- `MobileControlsView`：挂新增输入层，引用原 Player/Input/Interaction、CanvasGroup、安全区和两个输入控件。Update 管平台显隐和安全区；模态/失焦/禁用统一释放。Android/iOS 自动显示；桌面默认隐藏，在编辑器运行模式下可勾 `Force Mobile Preview` 预览。
- `MobileJoystick`：挂左下摇杆，引用原 Input、View、Base Rect 和 Knob；UGUI PointerDown/Drag/Up 计算归一化方向，不直接移动玩家。
- `MobileContextActionButton`：挂右下原生 Button，引用原 Input/Player/Interaction/View、Button 和标签。按下时锁定本次交互或疾跑手势；持续查询共享交互焦点，遇目标只停止疾跑；取消时清理 UGUI 按下反馈。

1920×1080 参考画布中，摇杆中心距左144、下180，直径220；动作键中心距右128、下232，直径160，避开原右下420×96感官行。新增控件遵循安全区；原四感官仍保持原布局。按钮仅两字状态标签，摇杆两字“移动”，不增加长操作说明。

```mermaid
flowchart LR
  Shift[左右 Shift] --> Reader[PlayerInputReader]
  Stick[MobileJoystick] --> Reader
  Action[MobileContextActionButton] --> Reader
  Interaction[InteractionController 共享候选] --> Action
  Reader --> Frame[PlayerInputFrame]
  Frame --> Controller[PlayerController]
  Controller --> Motor[ActorMotor2D]
  Motor --> Body[Rigidbody2D]
  View[MobileControlsView 许可/安全区] --> Stick
  View --> Action
```

## 验证工具

`Tests/Editor/PlayerSprintSetup` 仅响应明确请求，备份当前场景、在保存前严格验证只追加手机子树和父节点子引用；遇到已加载且脏的 GameScenes 等待保存，不自动切换运行。`PlayerSprintChecks` 在显式隔离工程的空 Play 场景检查真实 2D 物理和 UGUI 指针事件；不载入正式关卡或写存档。`PlayerSprintPreview` 只渲染实际 UGUI 副本做布局检查，不保存正式场景。

## 本次验证结果

- 隔离 Unity Play 检查 **56 项通过**：普通位移约 0.8、疾跑位移约 1.28，比例 1.6；覆盖斜向、旧 Motor 调用、暂停/失焦/禁用清理、NPC/终端距离与墙挡，以及双指和手势切换。
- 无窗口 batch 原生焦点为 false；测试只在 Editor 内通过私有焦点探针驱动真实输入门控，并在结束时恢复。正式运行仍读取 `Application.isFocused`，未加入运行时焦点绕过。
- 正式场景仅追加手机子树（41 个序列化块）及原 HUD 的一个子引用；移动标签另将高度由 36 调整为 50。修复逐块验证只改变该标签 RectTransform 尺寸；读盘与内存备份间另有两处新标签的 TMP 缓存自动归一化，无旧对象改动。
- **1280×720、2340×1080，两种按钮状态共 4 张实际 UGUI 渲染通过**：新控件安全区、触控尺寸、互不重叠、缺字与文字溢出均通过。预览未进入 Play、未发送输入、未保存正式场景，场景哈希与加载状态保持一致。
- 上述验证范围为隔离物理/指针检查与编辑器布局渲染，尚未做 Android/iOS 真机测试。宽屏模拟缺口只适配新增手机层，原感官行保持原布局。

报告与预览存于 `工作材料/20261018_Shift疾跑与手机交互/Validation/PlayFinal2`、`LabelRepair`、`MobilePreviewFinal`。

## 2026-10-18 最新试玩打包补齐

打包时发现新游戏开场只读取 W、结局没有触屏移动层，会阻止无键盘设备完整试玩。本次只补两个输入入口：

- `OpeningSequenceController` 在 Android/iOS 把正在触摸屏幕视为按住原 W；松手仍走原释放与四次挣脱状态，不跳过动画。`OpeningPrelude` 的手机提示改为“按住屏幕”（4 字），电脑原提示不变；前置黑幕仍阻挡输入。
- `EndingScene/50_UI 结局界面` 追加原 `Mobile Controls 手机操作` 的完整副本，绑定结局自己的 PlayerController 与 PlayerInputReader。结局没有 InteractionController，动作键显示“疾跑”；移动 2 字、疾跑 2 字，新增功能文字共 4 字。仍由原 View 的暂停/失焦/玩家禁用门控隐藏和清理，死亡选择、诗文与 CG 不叠加控件。

没有新增运行时组件或更改原控件样式。安装脚本逐块核对仅新增 41 个序列化块及结局 Canvas 的一个子引用，原碰撞、阶段、存档与已有 UI 块保留。构建报告与实际 Windows 启动检查存于 `output/APrioriRelease_20261018`；Android/iOS 真机触摸仍需设备验收。

## 2026-10-22 手机界面修复

本节覆盖上文“原感官行不移动”的历史范围。新增 `SafeAreaLayout` 分别挂在标题 UI、主场景 Game HUD、结局 MenuOverlay，指定操作/文字根随安全区调整锚点，原背景与黑幕不缩小。它不挂在会隐藏的手机输入层；暂停打开时菜单仍可用。主场景暂停按钮改为右上固定 96×96，避免宽屏下原拉伸尺寸变成负数。四感官行与摇杆/动作键使用同一安全区，但分别由常驻布局和原 MobileControlsView 管理，避免重复缩进。

Player Settings 仅允许左右横屏，Android 自动旋转行为为 Sensor。手机四感官教学使用“点击对应感官按钮，开启/关闭”，桌面保留数字键提示；六秒上限、暂停/字幕期间停止计时、读档已有感官不补课均保持。实际接线、组件生命周期和类图见 [CurrentArchitecture.md](CurrentArchitecture.md) 的“手机界面修复”。

`MobileUiLayoutChecks.RunBatch` 检查场景接线及布局回归；`PlayerSprintPreview.RunMobileUiBatch` 覆盖1280×720、2340×1080、2400×1080、2048×1536，每种疾跑/交互两种状态，并将暂停按钮和四感官纳入安全区硬性检查。新增测试不代替移动端构建和真机验收。
