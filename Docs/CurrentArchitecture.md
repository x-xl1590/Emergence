# 当前代码架构与类图

## 第一关 CG 打字机配字（2026-10-18最新更正）

原 Level01CgTimeline 新增整段字幕打字开关（默认开启）及 12 字/秒速度；新静态 Level01CgSubtitleReveal 只算画面淡入后的可见字符数和预览透明尾字，供现有 Playback/TMP 与 Tools 编辑器共用。Playback 每次进入画面先完整排版，再按时钟限制 maxVisibleCharacters；每图重置，取消仍销毁原临时 Canvas。编辑器保持全文度量，调速度与存资产沿用 Undo/SaveAssetIfDirty；提示不足的画面停留时长。不增加 MonoBehaviour/Update、音频或状态管理器，原 Flow/Presentation 的暂停/解锁/存档链路保持；其它字幕类型不变。详见 Docs/Level01CgEditor.md。

## 第一关 CG 可视编排 Tools（2026-10-18）

用户要求直接接入当前主工程的 Tools 菜单。新增 Level01CgTimeline（ScriptableObject，仅镜头/图片/整句字幕/时间配置）、Level01CgLayout（静态布局计算）、Level01CgTimelinePlayback（普通可销毁临时画布表现类）、Level01CgTimelineWindow（EditorWindow，Undo/拖动排序/字幕配图/分格平移/预览/单独保存资产和场景）。原 Level01VisionCgSequence._timeline 显式指向 Assets/Data/Level01/Level01CgTimeline.asset；原 SenseUnlockFlow → SenseUnlockPresentation → Sequence 调用 Playback.Tick，并消费既有 RevealRequested 完成真实解锁。取消与禁用由原流程回滚/Dispose，不新增音频、输入、暂停或存档管理器。原字幕 Label 只读暴露样式，不改机器诊断的音频限流。编排存在时旧分散CG文案不参与实际播放；其它感官保持原 Symbol 音频通知。Editor预览只计算Layout、无世界状态副作用。详见Docs/Level01CgEditor.md。

```mermaid
flowchart LR
  Tools[Level01CgTimelineWindow] --> Data[Level01CgTimeline]
  Tools --> Layout[Level01CgLayout]
  Flow[SenseUnlockFlow] --> Presentation[SenseUnlockPresentation]
  Presentation --> Sequence[Level01VisionCgSequence]
  Sequence --> Data
  Sequence --> Playback[Level01CgTimelinePlayback]
  Playback --> Layout
```

## 结局文字先于 CG（2026-10-18）

仅调整既有 EndingView 的协程顺序：PlayEnding 先遮黑并隐藏菜单，等待 PlayEndingNarrative 通过原 ScreenTextPresenter 完整播放出生旁白及结局原文，再创建 GoodEndingCgSequence 或启动 VideoPlayer。长篇原文按原空行分段；媒体阶段没有旁白重播或字体/颜色改动。新增私有运行时完成标记与对应 Outcome，仅防止结果页重复已播原文，不持久化、不改变结局判定。ShowResult 的直接/缺少字幕回退仍保留正文；禁用时清理本 View 的字幕与演出版本。没有新组件、场景接线、感官/输入/物理/存档修改。说明与验证入口见 Docs/GoodEndingCG.md 的最新播放顺序。

## 最新试玩的手机输入补齐（2026-10-18）

沿用现有组件：OpeningSequenceController 在手机接受按住屏幕，复用原 W 的释放和四次挣脱；OpeningPrelude 仅替换手机操作提示。EndingScene 的原 Canvas 新增主关卡 MobileControlsView/MobileJoystick/MobileContextActionButton 的副本，显式绑定结局自己的 PlayerController 和 PlayerInputReader，Interaction 留空。原 PlayerController → ActorMotor2D → Rigidbody2D 链路、冻结/恢复与感官限制不变；没有新增流程管理类、物理改动或存档字段。接线、功能文字预算与验收范围见 Docs/PlayerSprint.md“最新试玩打包补齐”。

## 按检查点切换关卡弹幕（2026-10-17）

新增 `Scripts/World/LevelProjectileActivation` 挂在常驻的 `00_Systems 系统配置/Level Flow`。它只监听原 `PlayerRespawn.CheckpointChanged`，根据显式 Transform 引用控制各关 Weather 根；独立组件避免把关卡内容配置放进通用复活流程或每条发射器。`Awake` 缓存原 Weather 启用配置，`OnEnable` 解析当前检查点并订阅事件，`OnDisable` 退订且停止发射。无逐帧搜索，不更改 PlayerRespawn、弹丸、碰撞或 SaveIdentity。

```mermaid
flowchart LR
    PlayerRespawn -->|CheckpointChanged / CurrentRespawnPoint| LevelProjectileActivation
    SaveSession -->|读档期间识别额外检查点归属| LevelProjectileActivation
    LevelProjectileActivation -->|启停对应 Weather 根| AmbientProjectileEmitter
    LevelProjectileActivation -->|第五关启停| PressurePlateWeather
    PressurePlateWeather -->|保留原双板选天气| AmbientProjectileEmitter
```

五个主起点映射 L01 花瓣、L02 雪、L03 雪、L04 无弹幕、L05 双板天气。第四关出口返回的 `Checkpoints 额外重生点/respawn (2)/Player Respawn Point` 是第三关入口例外；其他额外检查点游玩中不触发切换，仅开局/读档恢复归属。已发射弹丸继续独立运动和回收；同关死亡/重试不改变发射组，重复登记不重置计时。配置表与路径见 [TouchSystem.md](TouchSystem.md)。`Tests/Editor/LevelProjectileActivationChecks` 提供带备份且拒绝未保存场景的接线入口，以及真实检查点/返回出口、第五关天气、生命周期和读档归属验证，不挂入场景。

验证：Unity 2022.3.62f3 隔离工程编译及 Play Mode 检查通过，覆盖五关启停、第四关零发射、真实出口返回第三关、普通额外点不切换、旧弹丸保留、第五关两板 0/1/2 对应三天气、重复检查点不重置计时、组件禁用/恢复、带读档意图的 RestoreCheckpoint。原禁用旧发射器保持禁用。场景逐对象比对只新增控制器与引用，原死亡字幕字段仅重排且值不变。报告及完整接线前备份位于 Logs/LevelProjectiles；未做平台构建或帧率提升基准测试。

更新：2026-10-14（对话与弹幕受击部分）。本文按当前源码及主场景配置整理，描述已实现的类型与职责。[Architecture.md](Architecture.md) 保留初始目标架构，其中规划接口不能当成当前 API。

## 立绘对话与区域镜头

巡逻怪物美术现使用 `OwlPatrol.overrideController`，复用 `FourDirectionAnimator → Animator → SpriteRenderer` 与原黑影状态机，只替换方向动画帧。三处场景实例和 `PatrollingWatcher.prefab` 已同步；没有新增运行时类、AI 规则或碰撞修改。原图像素整理、独立狐狸、两个编辑器工具的职责与配置见 [PatrollingWatcher.md](PatrollingWatcher.md) 的猫头鹰美术章节。

NPC 交谈改由 `DialogueFlow` 暂停世界；区域只有主角独白。主角左侧完整立绘、NPC 右侧，View 以非缩放时间打字。第一关六怪区域要求视觉，闭眼不消耗、留区开眼触发，无跳过；完成后通过原存档保存，新游戏重置。新增类的位置、单一职责、生命周期、实际场景接线和 Timeline 操作见 [DialogueUpgrade.md](DialogueUpgrade.md)。下文早期 NPC“不暂停世界”的描述已由本节替代。

NPC 听觉门控已改为内容遮蔽：`InteractionController` 只检查交谈距离和遮挡，`DialogueFlow` 根据 `SenseController` 为本次会话选择完整原文或一句 `............`，`NpcDialogueView` 只显示已选内容。未获得和关闭听觉行为一致，区域独白不遮蔽，NPC 原文不被改写；没有新增运行时类。`NpcUnheardDialogueChecks` 仅作隔离 Play Mode 回归。

```mermaid
classDiagram
InteractionController --> DialogueFlow : NPC许可后请求
SingingNpc --> DialogueLine : 双方内容
SingingNpc --> NpcSmellDialogue : 会话开始时选择可选台词
NpcSmellDialogue --> SenseController : 只读嗅觉是否已解锁
NpcSmellDialogue --> DialogueLine : 嗅觉解锁后的完整对话
DialogueTrigger --> DialogueLine : 主角独白
DialogueTrigger --> DialogueFlow : 重叠和视觉门控
DialogueFlow --> NpcDialogueView : 立绘和文字
DialogueFlow --> DialogueCameraSequence : 单目标等待阅读／双目标完整巡看后阅读
DialogueCameraSequence --> PlayableDirector : 非缩放时间轴
DialogueCameraSequence --> PlayerCameraFollow : 临时接管后恢复
DialogueCameraSequence ..|> IAnimationWindowPreview : 仅编辑器预览生命周期
DialogueCameraSequenceEditor --> DialogueCameraSequence : Inspector诊断与Timeline入口
DialogueFlow --> SenseController : 只读许可
DialogueFlow --> MusicManager : 暂停中保留配乐
GameSaveController --> DialogueTrigger : 完成事件与恢复
GameSaveController --> SavedWorldObject : DialogueCompleted
```

镜头编辑预览已实现：原 `DialogueCameraSequence` 的 `.Preview.cs` partial 通过 Unity 预览回调记录和恢复相机，动画属性求值后更新镜头，退出/保存/重载时清理；不新增场景组件，不触发对话或暂停。`Opening/Editor/DialogueCameraSequenceEditor` 只负责配置诊断和打开当前 Timeline；隔离检查位于 `Tests/Editor/DialogueCameraPreviewChecks`。共享镜头 Timeline 使用 Based On Clips，避免固定总长截断 4 秒动画；运行时拒绝不覆盖 Hold Time 的时间轴。复用及验证说明见 [DialogueUpgrade.md](DialogueUpgrade.md)。

第五关双压力板复用同一组件：可选 `Second Focus` 配合独立 `L05DualPlates` Timeline 的 `_blend`、`_secondBlend`，先左板停留、再右板停留、返回玩家后由原 `DialogueFlow` 开始对白。第二目标为空仍保留第一、二关原流程；双目标不在 Hold Time 暂停。暂停、UI 和存档没有第二套管理器，演出期间不显示对白，完整读完才标记完成。场景接线与时间表见同一说明的“双压力板”章节；`DualPlateTourChecks` 仅用于隔离回归。

可选 `World/NpcSmellDialogue` 已实现，等待用户手动挂在指定 SingingNpc 同一对象。它只提供嗅觉已解锁后的整段台词，不管理感知、交互或暂停；SingingNpc 在会话开始时读取，未挂载/禁用/空内容均回退原文。嗅觉关闭仍有效，无听觉仍由 DialogueFlow 遮蔽为省略号；不新增存档字段。Inspector、职责与接线见 [DialogueUpgrade.md](DialogueUpgrade.md) 的可选台词章节。

普通移动怪物图片尺寸：普通注视者和巡逻注视者按主角开启视觉后的 Sprite 高度等比调整 Body 子对象；不改变根 Transform、碰撞箱、移动或 Animator 参数。暗视觉、石像外观及静止陷阱保持各自配置。通过现有编辑器 PresentationIntegrationSetup.MatchMovingEnemyHeight 执行，没有新增运行时类或依赖。

本次完整梳理见 [项目架构与资源审查](ProjectAudit-2026-10-12.md)，包含场景连线、Hierarchy 位置/缩放、重复职责、性能候选项与资源分类建议；122 个 Scripts 源码文件见 [代码索引](CodeInventory.md)。报告中的性能与资源优化方案尚未实施。

2026-10-12 后续已实施第一轮层级整理：GameScenes 根入口收拢为 8 个，当前路径与配置查找方式以 [SceneHierarchy.md](SceneHierarchy.md) 为准。审查报告是整理前快照，其余性能/资源优化尚未实施。

主入口现为 `Assets/Scenes/Start Scene.unity`，游戏场景由用户改名为 `Assets/Scenes/GameScenes.unity`。NPC 对话、密码面板与暂停使用常驻 UGUI，配置见 [InteractionUI.md](InteractionUI.md)。三个存档槽、标题/暂停设置及返回标题已实现，完整类图与接线见 [SaveSystem.md](SaveSystem.md)。图中 `-->` 表示引用/调用，`..>` 表示数据/事件依赖，`*--` 表示拥有，`..|>` 表示实现接口；省略不影响理解的成员。

## 人物动画表现

开场前置字幕已接入：`LevelFlow --> OpeningPrelude` 决定新游戏播放/继续跳过；`OpeningPrelude --> ScreenTextPresenter` 复用两段打字机，`OpeningPrelude --> OpeningSequenceController` 阻挡前置阶段推进并读取 Waiting/Rising 状态；UGUI CanvasGroup 负责黑幕淡出，TMP 负责下方 W 提示。`OpeningTextCues` 等前置阶段结束后才触发原开场字幕。 `OpeningPrelude` 同时复用底部标签做首次 W/视觉开关提示，依赖 ScreenTextPresenter.HasPendingMessages 等待字幕队列，读取 PlayerController、SenseController 与 SenseUnlockFlow 判断可操作状态；OnEnable/OnDisable 成对订阅感官变化，不处理输入或更改感官。新增类位于 `Assets/Scripts/Opening/OpeningPrelude.cs`，只编排开场表现，不处理物理或存档。参数与场景层级见 [ScreenText.md](ScreenText.md)。

四方向 Animator 已接入主场景，详细配置见 [PlayerAnimation.md](PlayerAnimation.md)。`PlayerWalkAnimator` 挂 Player，采样 `Rigidbody2D.position` 的实际位移并设置子对象 Animator 的 Direction/Walking；顶墙/推不动箱子时停步，成功推动时继续走路，停止保留朝向。显式引用 `PlayerRespawn` 排除传送修订号变化。`PlayerAppearance` 负责同一 SpriteRenderer 的感官显隐与尺寸，Animator 只切换图片帧，不控制物理或感官。

```mermaid
classDiagram
PlayerController --> ActorMotor2D : 移动意图
PlayerWalkAnimator --> Rigidbody2D : 实际位移
PlayerWalkAnimator --> PlayerRespawn : PositionRevision
PlayerWalkAnimator --> Animator : Direction与Walking
Animator --> SpriteRenderer : 图片帧
PlayerAppearance --> SenseController : 视觉状态
PlayerAppearance --> SpriteRenderer : 显隐与尺寸
PlayerAppearance --> DiamondVisual : 菱形显隐
```

## 当前瓦片场景接线

`World / Room Grid` 使用 0.25 单位网格，原两张墙图合并为一个 `Walls`（18,227 格）。Walls 保留 TilemapCollider2D、Static Rigidbody2D、CompositeCollider2D、WallOutline、WallContactPresenter 与子对象 Contact Gold；Floor 只承担地面渲染。LevelFlow 的 Arrival Wall、VisionPresenter/PlayerRespawn 的墙反馈及 WorldVisualGroup 的渲染引用统一指向保留的墙。没有新增运行时类，仍沿用现有职责分离。庭院图片 PPU 2560，Tile 资产及接线说明见 [TilemapRoom.md](TilemapRoom.md)。

```mermaid
flowchart LR
    Walls[Walls / TilemapCollider2D] --> Composite[CompositeCollider2D 连续边界]
    Composite --> WallOutline
    WallOutline --> WallContactPresenter
    WallContactPresenter --> Gold[Contact Gold]
    LevelFlow --> WallOutline
    VisionPresenter --> WallContactPresenter
    PlayerRespawn --> WallContactPresenter
    WorldVisualGroup --> Renderers[Walls 和 Floor 渲染器]
```

## 本次新增：三槽存档与菜单

```mermaid
classDiagram
SaveMenuController --> SaveSession : 开始或继续
SaveMenuController --> SaveSession : 未选槽直接返回标题，已选槽保存成功后返回
SaveMenuController --> AsyncOperation : 标题加载进度与场景激活
SaveMenuController --> SaveRepository : 槽信息
SaveMenuController --> GameSaveController : 选择槽保存
PauseMenuController --> SaveMenuController : 子面板Esc
GameSaveController --> SaveData : 进度快照
GameSaveController --> SaveIdentity : 稳定ID
GameSaveController --> SaveRepository : 文件写入
GameSaveController --> PlayerRespawn : 复用检查点重生
GameSaveController --> SenseController : 恢复解锁并关闭
GameSaveController --> Door : 永久门
GameSaveController --> DualPlateCharge : 完成结果
GameSaveController --> SensePickup : 已领取
GameSaveController --> RespawnPointTrigger : 已触发
LevelFlow --> SaveSession : 是否跳过开场
GameSaveController --> LevelFlow : GameplayStarted事件
SaveMenuController --> AudioSettingsPanel
AudioSettingsPanel --> AudioPreferences
AudioVolumeSource --> AudioPreferences
HearingPresenter --> AudioPreferences
HearingNoisePresenter --> AudioPreferences
```

World 下 SaveData/SaveRepository/SaveSession 分别负责纯数据、文件和跨场景加载意图；SaveIdentity 挂在保存对象上，GameSaveController 挂 Level Flow 并在 Awake 缓存对象、OnEnable/OnDisable 对称订阅。UI 下 SaveMenuController、AudioSettingsPanel 挂标题 Canvas 和 Game HUD；AudioPreferences 独立保存音量，AudioVolumeSource 给普通背景音乐应用音量。机关不依赖菜单或 JSON，复活不负责文件读写。继续游戏重建场景后恢复永久进度，箱子复位；本局重试仍不复位箱子。

2026-10-16 启动修复：`SaveSession.Launch` 改为返回 `SceneManager.LoadSceneAsync` 的操作；原 `SaveMenuController` 协程先绘制状态文字，再逐帧读取资源进度并在下一帧允许场景激活，`_busy` 阻止重复点击。不新增运行时管理器或场景，不改变存档内容与开场时长。`OpeningSequenceController.Initialize` 在前置黑幕期间就将镜头放到对齐出生点后的演出起点，避免淡出时仍显示玩家落点。`OpeningPrelude.Prepare` 不允许禁用组件持有开场阻挡；若前置 UI 被误禁用，警告并释放阻挡。`50_UI 界面` 是运行必需的常驻根，编辑时需要隐藏画面应使用 Scene 可见性或折叠层级，不关闭整个对象。

同轮经用户确认清理碰撞画布中的 399,540 块无渲染、无碰撞雪地格子，保留原墙体对象及 18,504 块其余格子，合并碰撞轮廓逐边指纹保持一致。`CollisionTileCleanup` 为独立编辑器清理与验收工具；`StartupLoadChecks` 为独立编辑器启动测试，从真实标题按钮进入新游戏，隔离存档并记录加载帧间隔，检查前置字幕、提示、参考飞行和控制交接，不挂入场景。备份与报告位于忽略的 Logs/StartupLoading，见 Docs/TilemapRoom.md。

本机 Unity 编辑器采样：原同步加载初始化约 6.186 秒、最大观察帧间隔 6.186 秒；异步加载并清理后初始化约 3.518 秒、最大观察帧间隔 2.060 秒，标题可显示加载反馈。该结果是一次前后编辑器采样，包含缓存与编辑器开销，不代表构建版保证值，场景激活仍有主线程停顿。完整开场回归通过：诊断、独白、W 提示、四次挣脱状态、真实时间的完整 52 秒参考飞行与玩家控制交接；仅测试中模拟挣脱输入，未更改正式时间参数。`OpeningPrelude.Prepare` 使用 `enabled && gameObject.activeInHierarchy` 判断可运行性，因为其它组件的 Awake 调用时其 OnEnable 可能尚未完成。禁用前置字幕时同时释放开场阻挡和外部提示控制，恢复原 W 提示；该分支及三槽保存、返回标题、异步继续读档回归均已在编辑器通过，继续游戏仍跳过开场。尚未进行目标平台构建验证。

## 1. 总览与目录

输入提出请求，感官组件管理状态，世界组件持续模拟，表现组件决定玩家能接收什么信息。玩家与怪物复用 ActorMotor2D，怪物通过 IChaseTarget 更换目标规则。开场、死亡、传送有各自入口，没有统一 GameManager 或全局事件总线。

```mermaid
classDiagram
direction LR
PlayerController --> PlayerInputReader : 读取输入
PlayerController --> ActorMotor2D : 移动意图
PlayerController --> SenseController : 请求切换
SenseToggleButton --> PlayerController : 同一开关入口
SenseController *-- SenseState
VisionPresenter --> SenseController
HearingSensor --> SenseController
TouchInteractor --> SenseController
SmellPresenter --> SenseController
VisionPresenter --> WorldVisualGroup
HearingSensor --> SoundField
SmellPresenter --> ScentTrail
EnemyBrain --> IChaseTarget
EnemyBrain --> ActorMotor2D
PlayerRespawn --> Health
PlayerRespawn --> PlayerController
LevelFlow --> PlayerController
```

| 目录（Assets/Scripts 下） | 职责与边界 |
| --- | --- |
| Player/ | 玩家输入、协调、相机、交互、感官接收和重生；PlayerController 不包办各系统 |
| Senses/ | 集中感官状态、视觉/听觉查询与视觉表现入口 |
| AI/ | 追逐、巡逻、暗视觉规则、接触攻击；目标判定与移动分离 |
| World/ | 世界记录、物理实体、机关与流程触发；世界记录不依赖玩家是否接收 |
| Opening/ | 开场动画、飞行与符号时序；部分类仍在 Perception.World 命名空间 |
| UI/ | 字幕、按钮、密码面板、提示及解锁表现；目前并非全部使用 UGUI |
| Audio/ | 曲目与音效库、播放器及只读玩法音频适配；定位世界声音仍走 SoundField/HearingSensor |

多数类是 MonoBehaviour。`SenseState`、`OpeningSequenceState`、`OpeningThreadDynamics` 是普通类；`SenseKind` 是枚举，`IChaseTarget` 是接口。`PlayerInputFrame`、`SenseChange`、`HeardSound`、`SoundEvent`、`ReferenceFlightPose`、`ScentTrail.Sample` 是数据结构，不需要挂载。

## 2. 输入、移动、感官状态

```mermaid
classDiagram
PlayerInputReader ..> PlayerInputFrame
PlayerController --> PlayerInputReader : Update读取
PlayerController --> InteractionController : E与Esc
PlayerController --> ActorMotor2D : SetMoveIntent
SenseToggleButton --> PlayerController : TryToggleSense
PlayerController --> SenseController : TryToggle
SenseController *-- SenseState
SenseState ..> SenseKind
SenseController ..> SenseChange : Changed
ActorMotor2D --> Rigidbody2D : FixedUpdate
```

| 类 | 实际职责 |
| --- | --- |
| PlayerInputReader / PlayerInputFrame | 旧 Input Manager 的移动、1～4、E、Esc；由控制器调用 ReadFrame，不自行驱动物理 |
| PlayerController | Update 协调开关、交互与移动意图；TryToggleSense 统一键盘/按钮入口，检查暂停及组件可用性 |
| ActorMotor2D | FixedUpdate 写物理速度；Face/FacingDirection 保留最后非零朝向，Stop 不清朝向，BeginMoving 衔接开场；玩家/怪物复用 |
| SenseController | 唯一感官写入口；解锁、开关、查询；先更新状态再发送 Changed |
| SenseState / SenseKind / SenseChange | 维护“未获得/已获得关闭/开启”；开启集合必须属于解锁集合；通知表现和规则组件 |
| PlayerCameraFollow | 跟随、开场交接及传送时镜头同步，不控制玩家运动 |

视觉 1、听觉 2、触觉 3、嗅觉 4。新增普通开关入口调用 PlayerController.TryToggleSense；世界拾取经 SenseController 解锁。NPC 交谈只停止玩家移动；密码面板暂停整个世界，二者不能混为同一种限制。

## 3. 视觉与撞墙反馈

```mermaid
classDiagram
VisionPresenter --> SenseController
VisionPresenter --> WorldVisualGroup : 世界可见性
VisionPresenter --> WallContactPresenter : 无视觉反馈许可
PlayerAppearance --> SenseController
PlayerAppearance --> DiamondVisual
PlayerAppearance --> SpriteRenderer
WallContactProbe ..> WallContactPresenter : Contact事件
WallContactProbe --> WallOutline
WallContactPresenter --> WallOutline : 局部边界
WallContactPresenter --> LineRenderer
VisionSensor --> SenseController
VisionLink --> VisionSensor
```

| 类 | 职责 |
| --- | --- |
| VisionPresenter / WorldVisualGroup | 根据视觉开关隐藏普通 Renderer；支持动态登记，不禁用实体、碰撞或逻辑 |
| PlayerAppearance / DiamondVisual | 玩家 Sprite 与菱形光点切换；菱形亦用于拾取物；不改物理 |
| WallContactProbe | 从玩家碰撞提取墙和接触位置，不负责绘制 |
| WallOutline | 缓存 Box/Composite 边界，提供局部路径；合并瓦片碰撞避免逐砖接缝 |
| WallContactPresenter | 平滑接触位置、局部线段展开与淡出；开启视觉时禁止激活画线 |
| VisionSensor | 视觉开关、全周距离、墙体遮挡查询；可明确忽略遮挡 |
| VisionLink | 将玩家能否看见怪物转换成追逐目标，不绘制或移动怪物 |

世界显示与 AI “看见”分开。`VisionSensor.Range` 是 AI 判定距离，不是摄像机裁剪范围，也不限制普通世界图片的显示距离。

无视觉保留主角菱形、拾取标记、撞墙金线，以及听觉/嗅觉开启时的替代线索和必要 UI。怪物、箱子、弹丸仍继续模拟。详见 [VisionSystem.md](VisionSystem.md)、[TilemapRoom.md](TilemapRoom.md)。

## 4. 怪物组合与复用入口

```mermaid
classDiagram
class IChaseTarget {
  <<interface>>
  TryGetTarget(out Vector2 position) bool
}
VisionLink ..|> IChaseTarget
DarknessWatcher ..|> IChaseTarget
VisionLink --> VisionSensor
DarknessWatcher --> VisionSensor : 范围查询忽略墙
DarknessWatcher --> Health : 致死及复位
EnemyBrain --> IChaseTarget
EnemyBrain --> VisionLink : 默认来源
EnemyBrain --> PatrolRoute : 可选
EnemyBrain --> ActorMotor2D
ContactAttack --> Health
DarknessWatcherPresenter --> DarknessWatcher
DarknessWatcherPresenter --> SoundEmitter
DarknessWatcherPresenter --> SpriteRenderer
```

| 怪物组合 | 获取目标 | 失联行为 | 攻击/复位 |
| --- | --- | --- | --- |
| 普通注视者 | VisionLink：玩家开视觉、距离内、无遮挡 | EnemyBrain 停止 | ContactAttack 接触致死；PlayerRespawn 复位 |
| 巡逻注视者 | 同上，增加 PatrolRoute | 继续追逐前未完成目标；A→B→C→B→A | 同上，重启 Brain 重置巡逻进度 |
| 暗视觉怪物 | DarknessWatcher：固定矩形内关闭视觉激活；重开视觉不解除 | 离区立即解除并停止 | 激活后无视觉接触致死，有视觉进入 VisionSensor.Range 致死且无视墙；自行监听死亡复位 |

DarknessWatcherPresenter 配置激活前后图片/循环音频，红色声纹通过 SoundEmitter 接入共同听觉链路；未激活安全，玩家开视觉进入矩形本身不激活。

2026-10-20 石天使防推修复只改序列化物理配置：TagManager 的第9层命名 `PlayerBody`，GameScenes 玩家 GameObject `817159302` 与 EndingScene 玩家 GameObject `1535431058` 设为该层；只改实际玩家 Collider 所在对象，不递归改子层级。`DarknessWatcher.prefab` 的移动实体 Collider `1421854828387580922` 将 `m_ForceReceiveLayers.m_Bits` 从 `4294967295` 改为 `4294966783`，只排除玩家向石天使施加接触解算力；原 Force Send/Callback Layers、碰撞矩阵、Dynamic 刚体、Motor/Brain、伤害和死亡复位保持。门洞占用仍由原 ActorOverlapArea 查询实体，箱子继续原推箱规则。没有新增类、事件、Update 或物理代理，运行时类图不变；Unity 加载原 Collider 数据生效。原生专项已验证旧推力复现、触觉开关两态四向持续顶推不位移、天使自主追击/推箱/撞墙、原门板与接触死亡复位；不是完整通关测试；详见 [DarknessWatcher.md](DarknessWatcher.md)。

EnemyBrain 的可选目标来源必须实现 IChaseTarget；未指定时使用 VisionLink。当前仍声明需要同对象 VisionLink，配置暗视觉来源也不要随意删除它。巡逻点与固定活动区须独立于移动怪物。全部变体尚无绕墙寻路。

Prefab 位于 `Assets/Prefabs/Enemies/`：Watcher、PatrollingWatcher、DarknessWatcher。详见 [WatcherMonster.md](WatcherMonster.md)、[PatrollingWatcher.md](PatrollingWatcher.md)、[DarknessWatcher.md](DarknessWatcher.md)。

## 5. 世界声音、NPC 与听觉风险

```mermaid
classDiagram
SoundEmitter --> SoundField : 发布维护
SoundField o-- SoundEvent
HearingSensor --> SoundField
HearingSensor --> SenseController
HearingSensor ..> HeardSound
HearingPresenter --> HearingSensor
HearingPresenter --> HearingNoiseLoad : 压低普通音频
SingingNpc --> SoundEmitter
InteractionController --> SingingNpc
InteractionController --> SenseController
MechanismSoundRelay --> PressurePlate
MechanismSoundRelay --> Door
MechanismSoundRelay --> SoundEmitter
HearingNoiseLoad --> HearingNoiseArea
HearingNoiseLoad --> SenseController
HearingNoiseLoad --> Health
HearingNoisePresenter --> HearingNoiseLoad
```

| 类 | 职责与规则 |
| --- | --- |
| SoundField / SoundEvent | 保存有寿命的世界声音、位置/范围/音频/颜色，不直接播放，不依赖听觉开关 |
| SoundEmitter | 单次/循环发布、移动同步；记录被清理后循环源可重新发布；Clip 为空仍可有方向提示 |
| HearingSensor / HeardSound | 开听觉后按距离计算接收强度并排序；穿墙、无墙体衰减 |
| HearingPresenter | AudioSource 音量/声像与玩家周围方向短弧；关闭听觉清接收反馈 |
| SingingNpc | 持续唱歌，交谈停歌，结束恢复；内容和声源属于自身 |
| InteractionController | 搜索 NPC/密码终端、处理交互入口；NPC 需靠近且交互路径无遮挡，无听觉也能交谈但只显示省略号，主场景内容和暂停交给 DialogueFlow |
| MechanismSoundRelay | 订阅压力板按下/门打开，将事件转给本地 SoundEmitter |
| HearingNoiseArea | 固定区域、增长速率与音频配置，登记可用区域 |
| HearingNoiseLoad | 唯一玩家负荷；重叠取最强；区内开听觉增长，离区/关闭恢复，满值向 Health 请求致死，Revived 清零 |
| HearingNoisePresenter | 受控噪声音量、红色声纹和预警；听觉关闭后残留随恢复淡去 |

声音穿墙不代表 NPC 可以隔墙对话。噪声风险使用独立负荷链路，不改写 NPC 歌声。复制 NPC 时自身引用指向复制体，SoundField 共用场景实例。详见 [HearingSystem.md](HearingSystem.md)、[HearingNoise.md](HearingNoise.md)。

## 6. 触觉、箱子和环境弹丸

```mermaid
classDiagram
TouchInteractor --> SenseController
TouchInteractor --> PushableBox : 碰撞配对与TryPushAwayFromObstacles
TouchInteractor --> ActorMotor2D : 面向
AmbientProjectileEmitter --> AmbientProjectile : Launch
AmbientProjectile --> TouchDamageReceiver
TouchDamageReceiver --> SenseController
TouchDamageReceiver --> Health
AmbientProjectile --> AmbientProjectileVisual
AmbientProjectileVisual --> WorldVisualGroup
PushableBox --> WorldVisualGroup
PushableBox --> Rigidbody2D
```

| 类 | 职责 |
| --- | --- |
| TouchInteractor | 玩家/箱子 IgnoreCollision；箱内开启触觉时请求自动避障短推，ActorMotor2D 面向作为空地回退，速度/距离可配，仍重叠时保留忽略 |
| PushableBox | 实体与登记；TryPushAwayFromObstacles 自动选向，TryPush 发起短推，FixedUpdate 扫掠限幅并写刚体速度，完成/遇阻清主动速度；不读取感官，其余时间为普通推箱物理 |
| TouchDamageReceiver | 玩家弹丸伤害入口，触觉许可后请求 Health；不控制怪物攻击 |
| AmbientProjectileEmitter | 矩形生成区域、方向、间隔、尺寸/速度与随机变化 |
| AmbientProjectile | 自身无碰撞体；起点重叠查询及整段 CircleCast，按距离处理多个命中；跳过虚化玩家后继续检查身后物体 |
| AmbientProjectileVisual | Sprite、旋转/摆动和碎散，不改变实际弹道；接 WorldVisualGroup |

弹丸外观和运动不随触觉改变。墙与关闭的门始终阻挡；怪物接触攻击独立于触觉。详见 [TouchSystem.md](TouchSystem.md)。

## 7. 压力板、蓄力与密码门

```mermaid
classDiagram
PressurePlate --> ActorOverlapArea
PressurePlate --> Door : 可选直接信号
Door --> ActorOverlapArea : 门洞防夹
DualPlateCharge --> PressurePlate : 两个输入
DualPlateCharge --> SenseController
DualPlateCharge --> Health
DualPlateCharge --> Door : UnlockPermanently
ChargeProgressPresenter --> DualPlateCharge
ChargeAreaVisual --> DualPlateCharge : 只读激活与进度
ChargeAreaVisual --> BoxCollider2D : 读取区域尺寸与偏移
ChargeAreaVisual --> LineRenderer : 淡金边界与柔光
InteractionController --> PasswordTerminal
InteractionController --> PasswordPanel
PasswordPanel --> PasswordTerminal
PasswordPanel --> PasswordDigitSlot
PasswordDigitSlot --> PasswordPanel : UGUI指针事件
NpcDialogueView --> InteractionController : 读取对话提示
PauseMenuController --> InteractionController : Esc结束交流
PauseMenuController --> PasswordPanel : Esc关闭密码
PasswordTerminal --> Door : UnlockPermanently
```

| 类 | 职责 |
| --- | --- |
| ActorOverlapArea | 当前实体占用查询：模拟 Rigidbody2D 上的 ActorMotor2D 或 PushableBox；不依赖退出事件 |
| PressurePlate | 占用转成 IsPressed/PressedChanged，可直接控制门 |
| Door | 汇总信号、门洞防夹、永久解锁；普通多板信号为“任一按下”，非“全部按下” |
| DualPlateCharge | 两块不同板同时按下才激活；区内开触觉增长，关闭触觉/离区渐退；板失活或未完成死亡清零；满值永久开门 |
| ChargeAreaVisual | 已挂第五关原蓄力对象；独立读取激活/进度与 BoxCollider2D，LateUpdate 更新淡金边界及亮度，激活可见、失活隐藏，无视觉也保留；不修改碰撞、感官或开门规则 |
| ChargeProgressPresenter | 仅在激活时显示进度，不负责条件判断 |
| PasswordTerminal | 四位输入、正确密码、解锁状态及门引用；交互无感官限制，图片受视觉控制 |
| PasswordPanel | 常驻 UGUI 面板控制、确认/关闭/Enter；错误/退出保留输入，持有并恢复本次时间和音频暂停；Esc 优先交给 PauseMenuController |
| PasswordDigitSlot | 每个数字槽的拖拽/滚轮输入与 TMP 显示；通过 PasswordPanel 修改终端数字 |
| NpcDialogueView | 常驻 UGUI 的 NPC 名字、正文和共用交互提示，读取 InteractionController，不判断规则 |
| PauseMenuController | Game HUD 暂停/继续、可用性、Esc 优先级和自身暂停恢复；开场隐藏暂停入口，首次交还玩家控制后显示；禁止与密码/演出暂停叠加 |

双板作为蓄力输入时，各自 Door 留空，仅装置控制门。ActorOverlapArea 不检查触觉，普通压板占用与蓄力的触觉条件是不同规则。

**已发现的实现差异：** 装置完成后，只要两板仍激活，Progress 保持 1；板失活变 0，再激活恢复 1。当前不是“完成后一直清零”。本轮仅记录，没有改玩法代码。

详见 [PressurePlateDoor.md](PressurePlateDoor.md)、[DualPlateCharge.md](DualPlateCharge.md)、[PasswordDoor.md](PasswordDoor.md)。

## 8. 嗅觉轨迹和固定线索

```mermaid
classDiagram
ScentTrailEmitter --> ScentTrail : 写采样
ScentTrail o-- Sample
SmellPresenter --> ScentTrail
SmellPresenter --> ScentMarker
SmellPresenter --> SenseController
SmellPresenter --> ParticleSystem
SmellHintPresenter --> ScentMarker
SmellHintPresenter --> SenseController
PlayerRespawn --> ScentTrailEmitter : 传送断线
```

Sample 为嵌套类型 ScentTrail.Sample。

| 类 | 职责 |
| --- | --- |
| ScentTrailEmitter | 按真实移动距离记录；嗅觉关闭/未获得仍生成，静止不堆积，位移中断不补长线 |
| ScentTrail | 时间戳、方向、编号的有限历史；寿命/容量决定保留，与显示无关 |
| ScentMarker | 编辑器固定点/路径、颜色浓度和文字，独立于玩家历史 |
| SmellPresenter | ParticleSystem 薄雾，统一显示两类记录，摄像机裁剪、重叠抑制、渐隐；不改真实记录 |
| SmellHintPresenter | 嗅觉开启时显示附近最近的可见线索文字；不锁移动，不进入 NPC 对话 |

无视觉可闻、隔墙可闻；死亡保留旧迹按寿命消散，传送断开采样。当前无嗅觉怪物。场景中用户已调长寿命，不能用代码默认值覆盖。详见 [SmellSystem.md](SmellSystem.md)、[ScentMarkers.md](ScentMarkers.md)。

## 9. 生命、重生与同场景位置变化

```mermaid
classDiagram
ContactAttack --> Health
TouchDamageReceiver --> Health
HearingNoiseLoad --> Health
DarknessWatcher --> Health
PlayerRespawn --> Health : Died及Revive
PauseMenuController --> PlayerRespawn : Retry到TryRetry
PlayerRespawn --> PlayerController
PlayerRespawn --> ActorMotor2D
PlayerRespawn --> SenseController
PlayerRespawn --> EnemyBrain : 旧怪物复位
PlayerRespawn --> PlayerCameraFollow
LevelEnd --> PlayerRespawn : TryTransfer
RespawnPointTrigger --> PlayerRespawn : TrySetRespawnPoint
RectangularWrapArea --> PlayerRespawn : TryRelocate
PlayerHealthPresenter --> Health
DeathTextRelay --> Health
DeathTextRelay --> PlayerRespawn
DeathTextRelay --> RespawnHint
```

| 类 | 职责 |
| --- | --- |
| Health | 生命、伤害保护、Died/Revived；危险统一 TryApplyDamage；TryEndLife 只供主动重试结束生命，绕过伤害保护 |
| PlayerRespawn | 当前检查点、死亡交接、旧怪物复位及位置变化收尾；TryRetry 经 Health 的同一死亡事件进入流程；当前在 Level Flow 上 |
| LevelEnd | Trigger 指定目标 Transform；传送并更新重生点，可双向配置 |
| RespawnPointTrigger | 首次成功触发只设新重生点，不移动玩家 |
| RectangularWrapArea | 矩形四边循环，保留另一轴和速度；位置版本用于识别外部传送 |
| PlayerHealthPresenter | 生命/保护反馈，不持有生命状态 |
| RespawnHint | 挂在重生目标上，配置该点的死亡文案 |

需要重新定位玩家时优先复用 PlayerRespawn，避免只改 Transform 而漏掉气味断线、镜头同步、交互清理、触觉碰撞刷新。TryTransfer 与 TryRelocate 的语义不同。

| 动作 | 位置/生命 | 感官 | 世界 |
| --- | --- | --- | --- |
| 死亡重生 | 当前检查点、复活与保护 | 保留解锁，全部关闭 | 登记的旧怪物复位，暗视觉自行复位；箱子、拾取状态、永久门不复原 |
| 暂停菜单重试 | 先恢复暂停，再经死亡流程回当前检查点；受伤保护不阻止主动重试 | 保留解锁，全部关闭 | 同死亡规则，不复位箱子，不重载场景 |
| LevelEnd | 到目标并设检查点，保留生命 | 保留 | 不重置；重叠出口需离开再进，避免往返循环 |
| RespawnPointTrigger | 不移动，只设检查点 | 保留 | 保留 |
| 矩形循环 | 映射位置保留速度，不改检查点/生命 | 保留 | 保留，气味断线 |

死亡字幕不决定复活时机。参考 [LevelTransfer.md](LevelTransfer.md)、[RectangularWrapArea.md](RectangularWrapArea.md)。

## 10. 开场与能力拾取演出

```mermaid
classDiagram
LevelFlow --> OpeningSequenceController
LevelFlow --> PlayerController : 控制交接
LevelFlow --> ActorMotor2D
LevelFlow --> PlayerCameraFollow
LevelFlow --> WallContactProbe
OpeningSequenceController *-- OpeningSequenceState
OpeningSequenceController --> OpeningSuspendedDiamond
OpeningSequenceController ..> ReferenceFlightPose
OpeningSequenceController --> OpeningSymbolSequence
OpeningSequenceController --> FlightGuideVisual
OpeningSuspendedDiamond *-- OpeningThreadDynamics
OpeningSymbolSequence --> SymbolStrokeReveal
SensePickup --> SenseUnlockFlow
SenseUnlockFlow --> SenseController : 演出节点提交
SenseUnlockFlow --> SenseUnlockPresentation
SenseUnlockPresentation --> SymbolStrokeReveal
SenseUnlockPresentation --> ScreenTextPresenter : 中央文字队列
SenseUnlockPresentation --> HearingPresenter : 暂停中的声纹与真实声音淡入
SenseUnlockPresentation --> SmellPresenter : 真实气味由近到远
SenseUnlockPresentation --> PlayerAppearance : 仅视觉压缩回弹
PlayerAppearance --> DiamondVisual : 仅线条点位缩放
```

| 类 | 职责 |
| --- | --- |
| LevelFlow | Opening → ApproachWall → ContactPause → Playing 交接；可跳过开场 |
| OpeningSequenceController | 协调旧状态演出与参考飞行模式；按实际模式提供就绪状态 |
| OpeningSequenceState | 旧开场阶段推进，不能代替参考飞行的计时 |
| OpeningSuspendedDiamond / OpeningThreadDynamics | 菱形、线条、背景几何与线条动态；计算和绘制分离 |
| ReferenceFlightPose | 参考飞行轨迹与姿态计算 |
| OpeningSymbolSequence / FlightGuideVisual | 飞行符号时序与引导线 |
| SymbolStrokeReveal | Sprite 材质属性控制笔画显现 |
| SensePickup | 拾取触发及每个拾取物自己的 Unlock Messages；空数组跳过文字，未接流程时仍直接解锁 |
| SenseUnlockFlow | 待提交拾取、暂停、提交感官、取消回滚和恢复；不画符号 |
| SenseUnlockPresentation | 黑幕→原打字机队列→原符号→四感官觉醒；独立计时，收尾开始发 RevealWorld、结束发 Completed；临时隐藏 Canvas 与旧 OnGUI 纯表现，取消恢复原状态及表现参数 |
| SymbolPresentationSandbox | 演出实验组件，不是主场景入口 |

主场景目前 `_skipOpening = 1`，便于测试；`_useReferenceFlight = 1`，启用开场时采用参考飞行。开场交接和拾取演出是两套流程。字幕本身不暂停，拾取演出会暂停。

详见 [OpeningIntegration.md](OpeningIntegration.md)、[OpeningActOne.md](OpeningActOne.md)、[SymbolPresentation.md](SymbolPresentation.md)。

## 11. 屏幕文字与感官 HUD

```mermaid
classDiagram
OpeningTextCues --> OpeningSequenceController
OpeningTextCues --> LevelFlow
OpeningTextCues --> ScreenTextCue
ScreenTextTrigger --> ScreenTextCue
ScreenTextCue --> ScreenTextPresenter
DeathTextRelay --> RespawnHint
DeathTextRelay --> ScreenTextPresenter : 死亡抢占清队列
ScreenTextPresenter --> TMP_Text
SenseToggleButton --> Button : SpriteSwap
SenseToggleButton --> SenseController
SenseToggleButton --> PlayerController : TryToggleSense
```

| 类 | 职责和配置 |
| --- | --- |
| ScreenTextPresenter | Canvas/TMP、打字速度、停留/淡出/句间间隔；普通请求排队，前句消失后等待再播下一句；使用 unscaled time |
| ScreenTextCue | 单条文案及 Presenter 引用，供事件或时序触发 |
| OpeningTextCues | 按实际阶段、参考飞行秒数和游戏开始触发；进入队列后可能延后显示 |
| ScreenTextTrigger | 玩家区域触发，可设本局一次 |
| DeathTextRelay | 读取当前检查点 RespawnHint，空文案回退默认；死亡抢占并清空字幕队列 |
| SenseToggleButton | 固定槽位，未解锁/暂不可用隐藏 Button；状态读取 SenseController，点击经过 PlayerController |

字幕淡黄色居中偏上，不要求感官、不锁移动、不暂停世界。当前字体为 NotoSansSC-Medium 静态字库，NotoSansJP-Regular 补缺；仍需覆盖实际文案字符。详见 [ScreenText.md](ScreenText.md)。

感官 HUD 使用 UGUI Button 原生 Sprite Swap：槽位父对象常驻，按钮子对象可隐藏；背景 Image 是与图标大小对应的圆盘，颜色沿用开场背景。图标为子 Image，Button.targetGraphic 指向它，因此状态换图不影响圆盘。没有 locked/unavailable 图片。详见 [SenseHud.md](SenseHud.md)。

NPC 对话/交互提示与密码面板已统一为 UGUI，位于 Game HUD。SmellHintPresenter、ChargeProgressPresenter、PlayerHealthPresenter、HearingNoisePresenter 的部分提示仍使用 OnGUI，开场也有辅助 OnGUI。本轮未扩大迁移范围。

## 12. 当前主场景接线地图

以下按 2026-10-12 的 GameScenes 场景快照核对；新增标题与存档见本文顶部。Prefab 实例可能继承组件，不能只按场景中的独立 MonoBehaviour 数量判定功能有无。

| 场景对象 | 主要接线 |
| --- | --- |
| Player | 输入、控制、ActorMotor2D、SenseController、VisionSensor、Health，以及四感官接收/表现、InteractionController、PasswordPanel、SenseUnlockFlow |
| Main Camera | PlayerCameraFollow |
| World | WorldVisualGroup |
| World / Room Grid / Walls | 唯一 TilemapCollider2D + CompositeCollider2D，WallOutline、WallContactPresenter；原两张墙已合并 |
| Sound Field | 共用 SoundField |
| Player Scent Trail | 供采样/显示共用的 ScentTrail |
| Level Flow | LevelFlow、PlayerRespawn、GameSaveController；开场控制、当前重生点与保存入口从这里查 |
| Player Respawn Point 及副本 | RespawnHint，各自配置死亡文字 |
| Level End 及副本 / L02_CheckpointTrigger 更新重生点 | LevelEnd 目的地 / RespawnPointTrigger 的新检查点；分别放在关卡玩法和常驻区域的 Transfers 分组 |
| Opening Sequence / Opening Suspended Diamond | 开场控制与几何表现；Flight Guides/Flight Symbols 是辅助表现 |
| Sense Unlock Presentation | 拾取演出与符号引用 |
| Screen Text | ScreenTextPresenter、OpeningTextCues、DeathTextRelay；各提示对象有 ScreenTextCue |
| Vision/Hearing/Touch/Smell Slot | SenseToggleButton 连接各 Button、玩家、感官与状态图 |
| Game HUD | NpcDialogueView、PauseMenuController；常驻 NPC Dialogue、Interaction Prompt、Password Panel 和用户原有 Pause Panel；控制器常驻，显示子对象按需隐藏 |
| Pressure Plate / Door 及副本 | 占用、门、可选音效；双板装置在常驻第五关的 L05_DualPlateCharge 双板触觉蓄力上 |
| World / Integrated Presentation | 五区美术、第一关两组灯光/Volume、第一关机关图片；通过表现脚本读取原规则 |
| Presentation Audio | GameplayAudioDirector、NPC/噪声反馈；Music/SFX 子对象分别承载 MusicManager/SfxManager |
| Opening Prelude | Canvas 黑幕、两个 ScreenTextPresenter、下方 W 提示；与原开场衔接 |

PlayerController 在场景里序列化为关闭，由 LevelFlow 交还控制，不等于运行时无法移动。UGUI 迁移增量接线，保留用户原有场景布局与美术修改。

## 13. 生命周期与执行顺序

| 时机 | 典型工作 |
| --- | --- |
| Awake | 缓存引用、创建表现对象、登记初始位置 |
| OnEnable / OnDisable | 成对订阅/退订，维护对象注册；清反馈或恢复自己持有的暂停 |
| Update | 输入协调、负荷、面板与字幕时间处理 |
| FixedUpdate | 移动物理、追逐意图、弹丸扫掠、压板/蓄力/门 |
| LateUpdate | 接触线平滑、气味显示、声源位置同步、开场交接及字幕观察等 |

显式执行顺序：PauseMenuController -300（优先分配 Esc），TouchInteractor -200，DarknessWatcher -110，EnemyBrain -100，GameplayAudioDirector -90；PressurePlate 50 → DualPlateCharge 75 → Door 100，确保同一步先板后装置再门。RectangularWrapArea 100，OpeningTextCues 200，CartoonCourtyardMechanismVisual 600，PropAppearance 610。顺序只在对应 Unity 回调阶段内生效，不能把 Update 的顺序当成 FixedUpdate 契约。

当前使用互斥暂停入口：PasswordPanel、SenseUnlockFlow、PauseMenuController 各自记录/恢复 Time.timeScale、AudioListener.pause，已有暂停时拒绝新面板抢占。PauseMenuController 统一处理 Esc，但不是通用暂停栈。关闭感官不使用暂停机制。

## 14. 编辑器工具与实现边界

- Senses/Editor/SenseControllerEditor：感官 Inspector；World/Editor/ScentMarkerEditor：固定气味路径编辑。
- Opening/Editor：OpeningIntegrationSetup、ReferenceFlightSceneBuilder、SymbolPresentationSceneBuilder，以及 OpeningSequenceChecks、OpeningFramingChecks、ReferenceFlightChecks。
- Assets/Tests/Editor：各系统的 *Checks、*Setup、场景构建辅助和 RoomDuplicator。存在检查脚本不代表本轮已经运行或通过。
- 旧 PlayerFoundationScene、VisionSceneBuilder、TilemapRoomBuilder、WatcherSceneBuilder 等是原型搭建工具，不要为了阅读架构重新执行并覆盖当前主场景。

已实现四感官、普通/巡逻/暗视觉怪物、歌唱 NPC、听觉陷阱、箱子/弹丸、压板/密码/蓄力机关、重生/传送、固定气味线索、开场/解锁演出、字幕和感官 HUD。

尚未实现或不在当前范围：呼喊/脚步吸引 AI、嗅觉追踪怪物、多通道通用代理、绕墙寻路、云存档。三槽本地存档与返回标题已经实现。Architecture.md 中 PerceptionAgent、SenseRules、SmellSensor、ScentField、TouchBody 等仍是规划名，不可引用为现有类型。

后续扩展优先复用：怪物接 ActorMotor2D/EnemyBrain/IChaseTarget，声源接 SoundEmitter，伤害接 Health，机关接 Door，重新定位接 PlayerRespawn，字幕接 ScreenTextCue/Presenter。只有实际需求超出现有边界时再提取接口，避免为类图整齐重写已运行系统。

架构核对覆盖脚本、关键引用/事件、主场景配置、文档链接及类图名称。后续 UGUI 迁移已完成 Unity 编译和 InteractionUiChecks 的 Play Mode 回归，详见 InteractionUI.md；未进行最终平台构建。

暂停入口图标（2026-10-11）：复用现有 PauseMenuController → Button → Icon Image，Image 引用 ui_symbol/icons/pause.png；Button 使用 Color Tint 提供反馈。无新增类、运行时依赖或生命周期逻辑，感官按钮仍使用 Sprite Swap。

## 15. 已接入的 hecai-2 表现层

2026-10-12 选择性接入 `20d1636` 的五区美术、角色动画素材、UGUI 皮肤与音频；GameScenes 单场景功能底座不变。类职责、生命周期、资源和实际场景接线见 [PresentationIntegration.md](PresentationIntegration.md)。

```mermaid
classDiagram
LevelFlow --> GameObject : 开场启用World根
VisionPresenter --> WorldVisualGroup : 视觉开关
WorldVisualGroup --> Renderer : 包含Integrated Presentation
CourtyardSunShafts --> SenseController : 灯光门控
CourtyardSunShafts --> Light2D : 阳光与区域光束
CartoonCourtyardMechanismVisual --> Door : 只读开关状态
CartoonCourtyardMechanismVisual --> PressurePlate : 只读按下状态
CartoonCourtyardMechanismVisual --> SpriteRenderer : 第一与第二关压力板两态图片
PropAppearance --> SpriteRenderer : 跟随原显隐并隐藏白盒图片
PropAppearance --> PressurePlate : 只读状态反馈
PropAppearance --> WorldVisualGroup : 注册附加图片
FourDirectionAnimator --> Rigidbody2D : 怪物实际位移
FourDirectionAnimator --> Animator : 外观帧
GameplayAudioDirector --> SenseController : 只读感官事件
GameplayAudioDirector --> Health : 死亡与重生事件
GameplayAudioDirector --> PlayerRespawn : 原检查点选曲
GameplayAudioDirector --> ScreenTextPresenter : 文字通知
GameplayAudioDirector --> MusicManager : 请求配乐
GameplayAudioDirector --> SfxManager : 请求反馈
MusicManager --> MusicLibrary
SfxManager --> SfxLibrary
MusicManager --> AudioPreferences : 音乐设置
SfxManager --> AudioPreferences : 音效设置
WorldAudioRelay --> SoundEmitter : 原世界声场
SoundEmitter --> SoundField
HearingPresenter --> AudioPreferences : 音效设置
PasswordAudioFeedback --> PasswordPanel : 只读通知
NpcDialogueAudioFeedback --> InteractionController : 只读台词
HearingRiskAudioFeedback --> HearingNoiseLoad : 只读负荷
UiAudioFeedback --> Button : 原点击事件
```

新增组件只承担素材播放、表现与声音适配，不新增多场景路由、第二份存档或终局控制器。玩家仍由本地 ActorMotor2D 移动，PlayerWalkAnimator 改读实际位移；原开场前置字幕、UGUI 交互、存档身份和撞墙金线保持。

## 16. 表现与规则的当前依赖边界

下图补充新增内容与原有规则之间的关系。实线为持有引用/调用，虚线为监听或读取状态。`WorldVisualGroup` 不是世界生命周期控制器；开场对 World 的整体启用由 LevelFlow 处理，游玩时关闭视觉只影响表现。

```mermaid
classDiagram
direction LR
SenseController *-- SenseState
VisionPresenter ..> SenseController : 视觉状态
VisionPresenter --> WorldVisualGroup : 世界渲染显隐
LevelFlow --> OpeningPrelude : 前置文字与黑幕
OpeningPrelude --> ScreenTextPresenter : 两个独立呈现实例
OpeningPrelude --> OpeningSequenceController : 阻挡与衔接
OpeningTextCues ..> OpeningSequenceController : 阶段字幕
DeathTextRelay ..> Health : 死亡事件
DeathTextRelay --> RespawnHint : 当前点文案
DeathTextRelay --> ScreenTextPresenter : 真实死亡抢占字幕
DeathTextRelay ..> PlayerRespawn : 重试跳过字幕
Door --> SpriteRenderer : 原图片enabled
PropAppearance ..> SpriteRenderer : 镜像原显隐
PropAppearance --> WorldVisualGroup : 注册新图片
CartoonCourtyardMechanismVisual ..> Door : 第一关开关图片
CartoonCourtyardMechanismVisual ..> PressurePlate : 第一关状态图片
PlayerAppearance ..> SenseController : 玩家显隐
PlayerWalkAnimator --> Animator : 玩家帧
FourDirectionAnimator --> Animator : 怪物帧
WorldAudioRelay ..> EnemyBrain : 追逐与移动反馈
WorldAudioRelay --> SoundEmitter : 定位声音
SoundEmitter --> SoundField
HearingSensor --> SoundField
HearingPresenter --> HearingSensor
GameplayAudioDirector ..> PlayerRespawn : 检查点选曲与重试标记
GameplayAudioDirector ..> SenseController : 配乐条件
GameplayAudioDirector --> MusicManager
GameplayAudioDirector --> SfxManager
GameSaveController --> PlayerRespawn : 恢复当前点
GameSaveController --> SaveIdentity : 对象身份
GameSaveController --> SaveRepository : 保存进度
```

当前存在两种机关美术适配方式，未统一为新的通用类；两套角色动画也使用各自的 Animator 参数。第一、二关的 CartoonCourtyardMechanismVisual 已收回对应机关根，图片是各自 Visual 子对象；不再逐帧改写 Transform，父子关系负责移动、旋转与缩放。原 PressurePlate/Door 保留碰撞与开门规则，表现只读状态。编辑器 MechanismVisualOrganizer 负责迁移、模板导出和选中实例接线，旧工具入口转发到它，不恢复集中美术结构。第二关门保留原 Visual 显隐方式。审查提出的缓存、暂停协调和目录重组均为建议，不是已经新增的依赖。

审查工具 `Assets/Tests/Editor/ProjectAuditReport.cs` 仅用于编辑器导出：读取场景层级、变换、组件对象引用和依赖，输出 Logs 下的 JSON，不保存场景、不进入运行时类图。菜单为 `Perception/审查/导出场景层级与引用（只读）`；与所有编辑期场景加载一样，会触发场景中 ExecuteAlways 组件的正常生命周期。

## 17. 编辑器层级整理与配置导航

新增两个编辑器类均位于 `Assets/Tests/Editor`，不挂到场景、不加入运行时依赖。Organizer 负责一次性调整组织关系及前后不变量核对；Window 负责只读列出原组件并定位 Inspector。拆开是为了让日常配置导航不执行任何迁移。

```mermaid
classDiagram
SceneHierarchyOrganizer --> Undo : 组织变更与撤销
SceneHierarchyOrganizer --> EditorSceneManager : 备份前保存与结果保存
SceneHierarchyOrganizer --> PrefabUtility : 保留实例来源和覆盖
SceneHierarchyOrganizer --> SceneConfigurationWindow : 显示配置入口
SceneConfigurationWindow --> Selection : 选择原组件
SceneConfigurationWindow --> EditorApplication : 层级变化时刷新
```

运行时类图不变：World 仍是原开场启用范围；原常驻对象在独立分组；依附墙静态刚体的交互仍在原 Walls（现名 `ALL_碰撞墙_全关卡`）内；ActorMotor2D 怪物移到关卡玩法组。所有原序列化参数、存档ID和物理归属经过对比，操作说明见 [SceneHierarchy.md](SceneHierarchy.md)。

### 瓦片画布命名与旧层清理

关卡调色板由独立编辑器类 `Assets/Tests/Editor/LevelTilePaletteBuilder.cs` 创建：只读取在用 Tilemap，通过 LoadPrefabContents 的隔离预览场景填入调色板 Prefab，复用原 TileBase 和动画；不保存或改写游戏场景。模板使用原 Room Palette 的合法 GridPalette 子资产结构，新调色板独立保存。与会改场景的 TilemapLayerOrganizer 分开，保证制作调色板不会执行旧层清理。菜单为 `Perception/整理/创建各关卡调色板（不改地图）`；已有同名调色板时拒绝覆盖，避免破坏用户手动排布。无需挂载或场景接线。

2026-10-20 第一关草面与树冠按用户确认的旧参考图恢复世界纹理：原 `Level01_GrassWorldLit.mat`（材质 GUID `a704e9a5d07b230498eadfd3ab81c31d`）与原 `Level01_CanopyWorldLit.mat`（材质 GUID `9b335902c2a51d744993af6e9b14a341`）均使用原 Shader `a67302d97e7f19c4eaf87f525353406e`，不回滚场景。两材质分别保留原 `Level01_GrassSurface4.png` 与 `Level01_CanopySurface4.png`，RGB 在世界坐标连续采样，Unity `_Time.y` 驱动4帧/秒，每幅表面1.5世界单位；各 Tile Sprite 的 Alpha 继续负责边缘，原2D光照与 WorldVisualGroup 显隐保持。只修该 Shader UniversalForward 的 DEBUG_DISPLAY 分支中错误变量名，`v.positionOS` 改为 `attributes.positionOS`；其它渲染分支不改。全部18165个草地格与3497个树冠格的位置及当前Tile引用、原图/meta/GUID、PPU、Grid、碰撞、水面及其它关卡材质保持。树冠材质只被原 `L01_树冠` Tilemap 使用，本次不另建 AnimatedTile/MonoBehaviour，也不用 CPU 每帧换图。历史世界纹理依据为5931902/7f6d641；本轮先恢复草面，随后按用户旧图确认补回树冠世界纹理，不能继续把独立 Sprite-Lit 描述为当前树冠方案。草地与树冠分别在原生 GPU Play 中观察到四帧自然变化和两轮重复周期；未做完整通关或Android真机测试。操作见 [LevelPalettes.md](LevelPalettes.md)。

```mermaid
classDiagram
LevelTilePaletteBuilder --> Tilemap : 只读已使用Tile
LevelTilePaletteBuilder --> TileBase : 复用原资产
LevelTilePaletteBuilder --> PrefabUtility : 隔离编辑调色板
LevelTilePaletteBuilder --> GridPalette : 复用Unity调色板格式
```

`Assets/Tests/Editor/TilemapLayerOrganizer.cs` 是独立编辑器工具，负责画布清单、引用检查、命名及清理，不挂到任何场景对象。它复用 SceneHierarchyOrganizer 的路径读取，由现有 PresentationIntegrationSetup 命令入口或 Perception/整理 菜单调用。独立于一般层级工具，避免日常整理分组时意外执行删除。

```mermaid
classDiagram
TilemapLayerOrganizer --> Tilemap : 读取用途与瓦片数据
TilemapLayerOrganizer --> SerializedObject : 检查入站引用与比较配置
TilemapLayerOrganizer --> WorldVisualGroup : 仅移除旧Renderer注册项
TilemapLayerOrganizer --> CompositeCollider2D : 核对碰撞轮廓不变
TilemapLayerOrganizer --> Undo : 可撤销编辑
TilemapLayerOrganizer --> EditorSceneManager : 保存当前内容并备份
```

整理时 30 张画布清理为 15 张，之后第五关迁移增加两张，当前共 17 张。保留图层统一使用关卡与用途命名；碰撞层仅改名。清理前保存编辑器当前内容并备份到 Logs/TilemapOrganization，核对保留瓦片/组件序列化数据、世界变换、启用状态、Collider2D 刚体归属和 CompositeCollider2D 轮廓，失败撤销本轮修改。非旧层、有子物体、承载额外组件、动画祖先或玩法引用的画布不自动清理。画布索引与绘制说明见 [TilemapRoom.md](TilemapRoom.md)。

### 第五关地形外观 Tilemap（已实现）

不新增运行时脚本。原 `World / Integrated Presentation / 50_Level05_StarNight / Artwork Grid` 下新增 `L05_地面`、`L05_墙体外观`，仅包含 Transform、Tilemap、TilemapRenderer；两张新 Renderer 替换原 28 张地形 Renderer 在 WorldVisualGroup 中的登记，沿用视觉显隐。原网格只禁用 Renderer，星尘、机关、怪物、碰撞及 SaveIdentity 不变。

编辑器类 `Assets/Tests/Editor/Level05TilemapMigration.cs` 从原 Mesh 四边形及 UV 推导每格图片，复制原图集为 Multiple Sprite（256 像素 / PPU 1024），创建 ColliderType.None 的 Tile。地面 Anchor (0.5,0.5,0)、墙体 Anchor (0,0,0) 保持原半格对齐差异；原 Grid 变换不改。它依赖 Unity Sprite 数据提供接口和 LevelTilePaletteBuilder，不挂场景，不参与 Update/FixedUpdate；独立于运行时系统，避免运行时重建或覆盖用户瓦片。已有输出时拒绝重跑覆盖。菜单操作完成后仍需手动保存场景。

`LevelTilePaletteBuilder.CreateLevel05` 仅创建 `L05_星夜` 调色板，四列分为地面 16 块和墙体 15 块，保留已有其他关卡调色板。`Assets/Tests/Editor/Level05TilemapChecks.cs` 仅在 Logs 下的隔离工程批处理：核对所有原组件、世界变换及碰撞刚体归属，比较地形渲染前后四个视图，验证视觉显隐、调色板绘制/擦除及场景重载后的格子布局。它们均为编辑器工具，没有新增 Inspector 运行时引用。

```mermaid
flowchart LR
    Level05TilemapMigration -->|读取几何及UV| 原地形Mesh
    Level05TilemapMigration -->|复制切片| Tile与Sprite
    Level05TilemapMigration -->|填入原Grid| 两张外观Tilemap
    Level05TilemapMigration -->|替换渲染器登记| WorldVisualGroup
    Level05TilemapMigration --> LevelTilePaletteBuilder
    LevelTilePaletteBuilder --> L05_星夜调色板
    Level05TilemapChecks -->|隔离迁移及验证| Level05TilemapMigration
```

死亡表现修正：GameplayAudioDirector 在死亡事件开始时记录听觉许可，未解锁或关闭听觉时不播放死亡音乐、字幕入场音及逐字音；自动关闭感官不改变本次死亡的许可。PlayerRespawn.TryRetry 在同步死亡事件派发期间设置 IsRetrying，字幕和音频跳过死亡表现，其他复位订阅者照常执行。无新增运行时组件或 Inspector 接线。


## 关卡天气弹幕（2026-10-13）

天气切换组件 `World/PressurePlateWeather` 挂 L05 的 Weather 双板天气，读取现有 DualPlateCharge 的只读压板数量；0/1/2 对应雨/雪/金色星芒，松开回退，已生成弹丸独立运行。第五关第三组使用独立 Weatherstar 预制体及 GoldenStarBarrage_Atlas 前三款切片，第四款只作轨迹参考。StarProjectileVisual 只负责主体闪烁与真实位移取样，StarParticleField 让同一世界共用一个无碰撞 ParticleSystem（上限 4096），形成闪点和短暂消散，同时登记每颗星芒的双层连续渐细光尾（TrailRenderer）及其脱离主体后的清理；主体亮于装饰星尘。第一关仍使用原 Weatherpetal；星芒去掉花瓣横摆和随机自转，原根对象移动、密度、伤害与碰撞规则不变。原 `_petals` 字段保留以兼容序列化，引用对象名为 Stars 金色星芒。发射器新增每轮数量与可选飞行边界；环境碰撞由 World 上的统一开关控制，箱子始终挡弹，玩家仍受触觉控制。碰撞碎片延后到命中创建。接线与完整参数见 [TouchSystem.md](TouchSystem.md) 的关卡天气配置。

```mermaid
classDiagram
PressurePlateWeather --> DualPlateCharge : PressedPlateCount
DualPlateCharge --> PressurePlate : 原有两板引用
PressurePlateWeather --> AmbientProjectileEmitter : 切换雨雪花发射组
AmbientProjectileEmitter --> AmbientProjectile : 发射数量与飞行边界
AmbientProjectile --> TouchDamageReceiver : 触觉命中
AmbientProjectile --> PushableBox : 天气遮挡
AmbientProjectile --> AmbientProjectileVisual : 图片与按需碎散
AmbientProjectileVisual --> WorldVisualGroup : 视觉显隐
```


环境挡弹统一开关：`World/ProjectileEnvironmentCollision` 挂主场景 World，只提供 EnvironmentBlocksProjectiles 布尔值。`AmbientProjectile` 在 Launch 时经原 WorldVisualGroup 缓存引用，碰撞时读取当前值；先保留玩家/箱子的固有规则，再决定是否忽略其他非 Trigger 实体。默认开启，覆盖天气和旧弹幕的环境筛选，运行中即时作用于已有弹丸，无全局单例、无逐帧场景查找。

```mermaid
classDiagram
WorldVisualGroup -- ProjectileEnvironmentCollision : 同一World对象
AmbientProjectile --> ProjectileEnvironmentCollision : 读取环境挡弹开关
AmbientProjectile --> TouchDamageReceiver : 玩家仍受触觉控制
AmbientProjectile --> PushableBox : 始终挡弹
```


## 弹幕受击与专用死亡提示（2026-10-14）

```mermaid
classDiagram
TouchDamageReceiver --> Health : Projectile 来源
EndingProjectile --> Health : Projectile 来源
Health --> ProjectileHitPresenter : Damaged 实际扣血量与来源
ProjectileHitPresenter --> SenseController : 命中时判断视觉许可
DeathTextRelay --> Health : 读取致死来源
EndingView --> Health : 死亡选择页读取致死来源
```

新增 `Assets/Scripts/UI/ProjectileHitPresenter.cs`，只负责常驻 UGUI 的轻微红闪与玩家上方扣血浮字；GameScenes 需要命中时开启视觉，EndingScene 不要求视觉。组件明确引用 Health、SenseController、玩家、Camera 与自身 Canvas/Image/TMP，不控制生命、重生、玩家 Transform 或全局暂停。实际扣血才响应，淡出用非缩放时间，复活/禁用时清除，不拦截点击。

原 `Health` 增加 Other/Projectile 来源与 `Damaged` 事件，扣血与来源先提交，再通知受击，最后通知死亡，避免死亡关闭感官后漏掉致命反馈。无敌挡弹、关闭触觉穿弹不触发；主动重试不发受击事件，复活清除来源。普通弹幕原音效事件保留，无重复声音。

`DeathTextRelay.Projectile Death Text` 默认“若你选择触碰，便要接受疼痛”，弹幕致死时直接替代重生点文字；其他死亡仍读取 RespawnHint，主动重试仍不播字幕。`EndingView` 的同名字段显示在原死亡选择说明上方，保留原询问、继续和放弃按钮，避免另外播放会被菜单清空的字幕。

## 检查点切换过渡（2026-10-13）

`LevelEnd` 的传送请求和首次检查点触发请求经原 `PlayerRespawn` 控制顺序：锁定切换、暂停世界和音频 → 黑幕完全覆盖 → 提交重生点/按需传送 → 金色打字机 → 淡出并恢复。读取存档、普通死亡/重试及结局入口原有演出不进入此流程。一次性标记在真正提交时更新，再通知自动存档；中途禁用流程会释放暂停。

```mermaid
classDiagram
LevelEnd --> PlayerRespawn : TryTransfer
RespawnPointTrigger --> PlayerRespawn : TryActivateCheckpoint
PlayerRespawn --> RespawnTransition : 读取目标点配置
PlayerRespawn --> CheckpointTransitionPresenter : 按步骤迭代演出
CheckpointTransitionPresenter --> ScreenTextPresenter : 独立实例复用打字机
CheckpointTransitionPresenter --> CanvasGroup : 非缩放时间淡入淡出
```

- 新增 `Assets/Scripts/World/RespawnTransition.cs`：挂目标重生点，只存图片、文案和时间参数，便于每关单独配置，不接管重生状态。
- 新增 `Assets/Scripts/UI/CheckpointTransitionPresenter.cs`：挂 `50_UI 界面/Checkpoint Transition 检查点过渡`，只管理遮幕/图片/专用字幕；暂停、传送与防重入仍由原 `PlayerRespawn` 管理，不创建第二套重生管理器。
- 原 `ScreenTextPresenter` 仅增加实例计时配置方法；字幕队列与换行停顿不复制。目标点未挂配置或关闭 Play Transition 时沿用即时切换。
- 编辑器 `CheckpointTransitionSetup` 增量接线，保留位置、SaveIdentity 与已有配置，不挂运行场景。参数及配置步骤见 `Docs/LevelTransfer.md`。

## 独立结局弹幕挑战（2026-10-13）

`Assets/Scenes/EndingScene.unity` 已加入 Build Settings。主场景只新增 `40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口`、入口检查点与淡出 Canvas。入口位于双板装置目标门上方 2 单位；位置可直接移动。Trigger 默认 2.4×0.65，检查点在入口下方 1 单位，须保留在触发范围外。要求四感官均已解锁，不要求当前开启；有当前存档槽时复用 GameSaveController 保存入口前检查点和机关状态。EndingScene 不挂普通 GameSaveController/PlayerRespawn，结局内放弃和坚持次数不写回关卡存档。

```mermaid
classDiagram
EndingEntrance --> PlayerRespawn : 入口检查点
EndingEntrance --> GameSaveController : 保存现有槽
EndingEntrance --> SceneManager : 加载EndingScene
EndingBattle --> PlayerController : 冻结与交还移动
EndingBattle --> Health : 死亡与满血重试
EndingBattle --> SenseController : 尚存感官
EndingBattle --> EndingBarrage : 生存阶段编排与无害升空
EndingBattle --> EndingView : UGUI和CG顺序
EndingBattle --> SenseUnlockPresentation : PlayReverse
EndingBarrage --> EndingProjectile : 预警和发射参数
EndingProjectile --> Health : 对应感官伤害
EndingProjectile --> EndingSenseParticle : 共享材质粒子表现
EndingView --> ScreenTextPresenter : 可配置打字机
EndingView --> VideoPlayer : 可选CG
```

新增运行时类均在 `Assets/Scripts/Ending`，共五类，没有新的全局管理器或事件总线：

| 类 | 挂载与职责 | 为什么独立 |
| --- | --- | --- |
| EndingEntrance | GameScenes 结局入口，资格检查、保存和切场淡出 | 不让主地图持有结局战斗状态 |
| EndingBattle | EndingScene/00_Flow，三个生存计时阶段、死亡选择、暂停、三结局及固定镜头 | 特殊重试保留尚存感官，不改变普通重生规则 |
| EndingBarrage | 40_Barrage，场外扇形、错落双拍、随机触觉批次和密集实际路径采样 | 调弹幕无需改流程和 UI |
| EndingProjectile | Assets/Prefabs/Ending/EndingProjectile，共享材质绘制、预警、触觉随机转向和相对位移扫掠 | 普通天气弹丸依赖触觉/环境碰撞；结局按各感官伤害，避免给原类加入大量特例 |
| EndingView | 50_UI，常驻 UGUI/TMP、文案、死亡/确认/暂停/结果页面及空 CG 槽位 | 修改文字、界面、媒体不改结局判定 |

复用 ActorMotor2D、PlayerInputReader、PlayerController、Health、SenseController、DiamondVisual、ScreenTextPresenter 与 SymbolStrokeReveal。PlayerController 只新增 Allow Sense Switching（普通关卡默认 true，结局 false）。SenseUnlockPresentation 只新增 PlayReverse：从原符号完整笔画倒退到零，黑幕退出后结束，不触发 RevealWorld 或解锁觉醒；原正向拾取流程不变。

### 场景与 Inspector

- **00_Flow 结局流程 / EndingBattle**：Width/Height Diameters=26/16，Segment Seconds=60/60/60，共180秒。场地中心固定(0,0)，按实际存活时间推进，与坐标无关；暂停、死亡和演出停表。当前速度1.5、碰撞直径0.4，场地10.4×6.4。玩家物理尺寸不改，结局菱形提亮、轮廓宽0.035。Hit Protection=0.7，Retry Protection=1.5，Spawn Grace=1.2，Required Continues=5；Opening Background 读取原开场材质颜色。
- **30_Arena 固定生存场地**：四边实体与四条参考线。00_Flow/Boundaries按左、右、下、上接线，进入Play时按宽高同步；镜头适配屏幕宽高比，完整显示场地，不跟随玩家。移除旧四段长通路与阶段起点。
- **40_Barrage / EndingBarrage**：Patterns 顺序为视觉、听觉、触觉、嗅觉；每种可配速度倍率、尺寸倍率、碰撞比例、预警、颜色和 Warning Clip，前三种使用 Interval，嗅觉改用 Smell Spacing 按距离采样。弹丸总上限480、气味上限160，保留全局尺寸/速度±4%变化。继续复用原材质与四种感官色彩，不新增运行时类或管理器。
- 视觉：基准1.25秒/扇、0.6倍速度、0.42D尺寸、0.68碰撞比例、0.72秒预告；两个光源在场地上边缘之外1.2D，100度扇形按12秒周期扫角22度。每阶段射线数9/11/13，扇内留一条随方向变化的缺口。Outside Spawn Diameters 调整场外距离（场地外不等于摄像机画面外）。
- 听觉：基准5.4秒/组，左右声源交替；两拍间隔0.72秒±20%。沿侧边不等距布点、出生纵深0.6～2D、角度±12°、速度额外±18%、预警0.9±0.18秒。保持大致缺口和可辨认声源节拍，飞行时自然错开，不再是两排整齐栅栏。Hearing Angle/Speed Scatter 可调；原 Warning Clip、声像和音量上限不变。
- 触觉：基准1.2秒/批、0.5倍速度、0.42D（与视觉相同）、0.64碰撞比例、1.05秒预告。三阶段每批5/7/9颗，各自随机选择四条出生边及场内目标，初速另有±25%变化。进入后每0.65～1.4秒随机选择全周方向，以140°/秒转弯，不追踪玩家、不分固定通道。Touch Burst Counts / Turn Interval / Turn Degrees 集中配置。随机转向在预警/暂停时停止，真结局升空优先。
- 嗅觉：0.42D（与视觉相同），按真实折线路程每0.85个弹丸直径留下一个静止微粒，不依赖 Pattern.Interval；转弯按逐帧路径累计，不跨拐角补斜线。保留2秒历史延迟+0.85秒预告后危险3.4秒，停留0.9秒仍留迹。死亡继续的瞬移会断开采样，旧危险保留；容量满不积压补发，每帧最多补12点。Smell Spacing 越小路径越密，Max Smell 限制留存量。自身旧迹与视觉扫掠、声波和随机触觉共同限制折返路线。

2026-10-16 已用 Unity 2022.3.62f3 在隔离工程运行原 EndingChecks 并通过：场外出生、同尺寸密集气味/传送断线、多边触觉随机转向、听觉位置方向打散、升空无害，以及原三阶段、死亡继续、放弃和三种结局。固定种子采样的三阶段场内峰值分别为137/182/227颗，属于该次移动轨迹的观测值而非固定配置。已检查第二、三阶段截图；未进行目标平台构建，难度与操作手感仍需人工试玩。
- 三阶段发射间隔倍率1.4/1/0.82，只增加密度、不突然加速。第一阶段前8秒逐步引入四类，其后持续组合；后两阶段重试快速错峰恢复组合。换阶段调用AdvanceStage保留旧弹，只有重试调用ResetSegment清场。放弃后不补偿剩余类型密度。
- **EndingProjectile预制体**：Particle Material接`Assets/Art/Ending/EndingSenseParticle.mat`；Glow Intensity、Trail Opacity、Detail Amount调柔光/尾纹/细节。共享4顶点网格+材质，PropertyBlock传每弹参数，不创建逐弹材质或ParticleSystem。视觉聚焦光梭、听觉重复波包、触觉切面碎屑、嗅觉卷动微粒；预告无伤、激活有亮芯，装饰不参与碰撞。命中立即无害，0.18秒碎散；排序10，保留主角11/12层可辨。
- **50_UI 结局界面 / EndingView**：流程文案、五次询问、阶段提示、感官名称、确认、全部按钮、HUD格式和结局说明均可编辑。HUD支持`{感官}`、`{生命}`、`{上限}`、`{阶段}`、`{总阶段}`、`{剩余}`，按整秒更新。控制器常驻，仅隐藏菜单子对象；全部UGUI/TMP。
- **50_UI / Narration**：ScreenTextPresenter 控制打字速度、停留、淡出、句间/换行间隔，沿用中文后备字体和金色。
- **50_UI / EndingView / Birth**：四项按视觉、听觉、嗅觉、触觉播放，每项 Clip 暂空，Text 为可改的占位演出。真结局播四项，普通结局只播尚存感官项；No Self Cg 用于“行至无我”。空引用使用文字继续，视频准备错误/超时不会卡住，片尾后自动到结果页。实际 CG 内容须按对应感官制作；没有听觉时视频音频静音。
- **60_Symbols**：复制的是现有符号图、笔画时间图和材质引用。关闭感官时倒放对应图，序号仍是视觉0/听觉1/嗅觉2/触觉3；结束后才关闭并重试。Draw/Hold/Backdrop Fade 调节倒放与黑幕时间。

### 规则与边界

死亡冻结战场0.6秒后询问；每次最多放弃一种并二次确认，本局不可恢复。满血回场地中心，当前阶段计时清零，已完成阶段保留，清掉旧弹幕与气味，尚存感官重新开启。Esc暂停提供继续、重试、返回标题；主动重试不累计坚持、不打开放弃选项。完整四感官连续五次死亡选择继续，或完整四感官完成180秒，进入真结局；部分保留完成为普通结局；全放弃不等待剩余阶段，三秒无害过渡后进入“行至无我”。坚持计数不显示、不跨场景保存。

真结局先关闭伤害，再让现存弹幕1.5秒内转向上方，保留5.5秒可移动收尾后进CG。无视觉时场地参考线隐藏，尚存感官的危险表现仍可见，包括触觉碎片，避免盲躲。伤害按自身感官门控，放弃触觉不免疫其他三种。这是结局专用规则，未改普通关卡。

编辑器工具在同目录Editor：EndingSceneSetup创建场景和入口；“更新为三阶段固定场地”只更新结局场地/弹幕，保留自定义文案与CG引用；不重建主地图。EndingChecks检查实际自然发射、物理边界及三结局；运行副本不写存档。CG仍为空引用。

固定场地版本验证：Unity 2022.3.62f3隔离副本编译/Shader渲染与Play Mode通过。检查180秒配置、固定镜头/四边实际物理阻挡、位置不能通关、暂停/死亡停表、当前阶段复位、换段不清旧弹、UGUI选择、感官伤害、倒放与三结局。自然发射按三个阶段分别采样35/25/25游戏秒，场内峰值78/112/160、含场外回收区平均60/105/153；左右声波与扇形方向均实测，中心静止约9.98秒死亡。截图检查了光芯、波包、碎片、烟雾和玩家层次。主编辑器先保存用户未保存的结局场景，隔离更新后按源文件哈希确认未被再次修改，再回写同GUID场景与预制体；临时桥接命令已恢复。未做发布构建或真人完整180秒平衡试玩，密度统计不代表所有路线都已验证可躲。


第五关星芒新增类职责：`World/StarProjectileVisual` 挂 Weatherstar，依赖 AmbientProjectile.Velocity/IsFlying、原 SpriteRenderer 和共享材质；Awake 缓存原弹丸，Begin 初始化，LateUpdate 只改变图片明暗/缩放并按位移发粒子；Begin 创建双层 TrailRenderer，命中或仅组件关闭时将尾迹转交 StarParticleField，随游戏时间自然消退再退注册销毁；若 GameObject 层级已停用，OnDisable 只清空尾迹并标记立即回收，不调用 SetParent，避免停用层级时的生命周期冲突。`World/StarParticleField` 在首颗星芒发射时按 WorldVisualGroup 创建一个世界空间粒子系统，注册显隐，OnDestroy 退注册并清理按世界分组的缓存；本地暂停遵循 Time.timeScale。拆成两类是为了让每颗弹丸保留自己的闪烁/采样状态，同时共用粒子模拟和材质，避免一颗弹丸附带多套粒子系统；连续光尾使用每颗两条 TrailRenderer，残余尾迹由共享组件统一清理。AmbientProjectileVisual 检测可选组件并转交星芒表现；AmbientProjectile 仅在已有结束分支通知消散，碰撞/伤害逻辑不变。参数与验证见 TouchSystem.md。

```mermaid
flowchart LR
    AmbientProjectile -->|结束通知| AmbientProjectileVisual
    AmbientProjectileVisual -->|仅星芒| StarProjectileVisual
    StarProjectileVisual -->|位移粒子与残余光尾管理| StarParticleField
    StarProjectileVisual -->|亮芯与柔光| TrailRenderer
    StarParticleField -->|共享无碰撞模拟| ParticleSystem
    StarParticleField -->|显隐注册与退订| WorldVisualGroup
```

### 结局界面黑金样式与面板分区（2026-10-14）

- `EndingView` 继续作为常驻 UI 控制器，`Awake` 只连接原按钮事件；`Menu` 切换子面板，`ShowSenses` 单独启用感官区，不禁用控制器，也不改变 `EndingBattle` 的暂停、死亡选择和永久放弃规则。
- `50_UI 结局界面/MenuOverlay 菜单遮罩` 下分为 `HeaderPanel 标题与说明`、`DeathPanel 继续或放弃`、`PausePanel 暂停操作`、`SensePanel 感官四宫格`、`ConfirmPanel 放弃确认`、`NavigationPanel 返回与标题`。结局结果复用标题说明和返回标题区。`_actionPanels` 接四个操作区，`_sensePanel` 指向四宫格。
- 四宫格固定为左上视觉、右上听觉、左下触觉、右下嗅觉；使用 `Assets/Art/ui_symbol/states` 中对应 on/focused/pressed 图片，UGUI Sprite Swap 处理反馈。已经放弃的感官隐藏并保留空槽；点击后仍需确认，不直接永久关闭。
- 普通按钮使用纯黑底及四条金色细线，文字随悬停/按压变化。暂停按钮沿用 GameScenes 的图片、状态与 RectTransform；字体和字号分别读取该场景暂停面板标题、按钮，以及 DeathTextRelay 指向的字幕实例。
- 新增 `Ending/Editor/EndingUiSetup` 是独立编辑器接线工具，不挂场景，不参与运行。菜单 `Perception/结局/整理黑金界面与感官四宫格` 原位更新已有 EndingScene，复用按钮身份和引用，备份后只保存结局场景，不保存主场景；已有主场景打开时读取其当前内存配置。将接线与预览留在 Editor 内，是为了避免运行时查找其他场景或创建 UI。

```mermaid
classDiagram
EndingView --> EndingBattle : 原按钮请求
EndingView --> ScreenTextPresenter : 字幕
EndingView --> GameObject : 操作面板显隐
EndingUiSetup ..> EndingView : 仅编辑器接线与预览
EndingUiSetup ..> PauseMenuController : 读取主场景UI样式
EndingUiSetup ..> DeathTextRelay : 读取主场景字幕样式
```

### 结局场景极简化与死亡继续（2026-10-14，替代上节暂停/HUD配置）

- 游玩只显示黑底、菱形玩家与弹幕。`EndingBattle.Awake` 设置黑色镜头并关闭旧外框 Renderer，保留四面不可见 BoxCollider2D；`LateUpdate` 不再按视觉状态恢复外框。`Start` 直接进入战斗，不播放开场说明；换段与全放弃后的短暂行走不再显示字幕。三种结局演出、文案与最终返回标题仍保留。
- `EndingView.Awake` 隐藏旧暂停/HUD/主动重试对象并停止连接其事件；旧引用留作迁移兼容，不再提供暂停操作。Esc 在战斗中不响应，仅在死亡选择中返回二选一。死亡菜单只显示继续和放弃感官，放弃仍经过四宫格与确认。
- `EndingBattle.RestartSegment(bool preserveBarrage)` 区分新挑战/放弃感官后的初始化与死亡继续。普通死亡继续传入 true，只将当前阶段计时归零、满血回中心、恢复原重生保护与感官状态，不调用 `EndingBarrage.ResetSegment`：已有弹丸、嗅觉残留、发射时钟和待发节拍均沿冻结前状态继续。完成阶段与五次坚持真结局规则不变；放弃感官后的重置、全放弃和结局清场仍沿用原流程。
- 没有新增运行时类。`EndingUiSetup.Simplify` 仅在编辑器隐藏对应对象、关闭外框并保存镜头/幕布黑色配置，不删除边界或重建引用。菜单为 `Perception/结局/简化为黑底弹幕界面`。
- `EndingChecks` 新增真实弹丸保留与发射时钟/计划不变断言，并检查隐藏 HUD/外框、死亡没有返回标题按钮，替换已取消的主动暂停重试测试。

### 结局开场文字恢复（2026-10-14）

恢复结局开场黑幕及 Inspector 配置的 `_introduction` 文案：`EndingBattle.Start` 通过协程冻结玩家/世界，等待原 `EndingView.Introduction` 打字机播放和黑幕淡出，再启动首阶段计时。上节“不播放开场说明”作废；战斗 HUD、暂停、外框和阶段字幕仍停用，死亡继续保留弹幕与发射节奏不变。不新增组件，不改用户已有文案与字幕时间参数。

### 结局感官碎散与隐藏数值 UI（2026-10-14）

- `EndingProjectile.Shatter` 复用原命中碎散材质，立即标为无害，约 0.18 秒后销毁。`EndingBarrage.ShatterSense` 只通知对应类型；`EndingBattle.Relinquish` 在实际提交关闭感官时调用，恢复战斗时不再重置整套弹幕，避免吞掉碎散效果或清除其他类型。全部放弃也先让残余弹丸碎散，再进入原无害过渡。弹丸的 FixedUpdate 同时检测自身感官是否关闭，覆盖其他合法关闭入口；真结局升空不会被碎散覆盖。
- `ProjectileHitPresenter` 在所有场景均停止写入/显示伤害数字，Awake/OnEnable/OnDisable 清理旧标签，只保留原受伤轻闪和视觉过滤。旧序列化引用保留，避免损坏已有接线；真实扣血、保护时间、死亡事件不变。
- `PlayerHealthPresenter` 新增默认关闭的 `_showDebugHealth`。GameScenes 原 OnGUI 血量框不再绘制；如需调试可在 Inspector 临时开启。只控制显示，不禁用 Health 或玩家。
- 没有新增运行时组件，无需重新接线。开场黑屏配置文字仍按上一节恢复；阶段字幕、暂停、外框与战斗 HUD 继续关闭。

### hecai3 选择性接入（2026-10-16）

本轮以本地 033ab04 的玩法和场景配置为底座，选取 hecai-3/a098183 的地图与物体美术、标题和 NPC 界面、首次视觉 CG、音频及死亡短碎裂。没有合并分支或整份覆盖场景。原字体、玩家起点/驱动/实际位移动画、重生点、存档身份、菱形颜色、第五关与结局流程保持本地配置；不引入星野原型、移动端输入或结局按钮动效。新增资源保留源 GUID，既有场景对象保留 fileID。

**首次视觉 CG**

- 新增 `Level01/Level01VisionCgSequence`：独立负责人物图、暗手、亮手和庭院揭幕的材质与字幕编排，依赖 RawImage、CanvasGroup、专用 ScreenTextPresenter 和 CG 材质。挂载于 `10_Opening 开场演出/Level01 Vision CG`，由原 `SenseUnlockPresentation._visionCg` 引用。
- `SenseUnlockPresentation` 在视觉符号后进入 `VisionCg`，以非缩放时间调用 CG 的 `Tick`；亮手阶段只发出一次原 `RevealWorld` 事件。真实解锁、暂停、取消回滚仍由原 `SenseUnlockFlow` 管理，CG 不写感官状态、生命或移动。
- 视觉拾取物的原 `_unlockMessages` 留空，第一关 `Gain vision` 上的重复对话触发器禁用；演出文案集中于 CG 的 Burst Messages / Hands Message。其他感官字幕、开场文字与继续游戏规则不变。
- CG 的 `Awake` 隐藏图片，`Begin` 创建材质副本并订阅字幕结束，`Tick` 推进阶段；取消/关闭/销毁统一退订、清理图片与材质。已解锁视觉不重播，结局的反向符号不进入 CG。新文字继续使用本地字体。

**第四关局部视野**

- 新增 `World/RegionalVisionMask`，只挂在 `World/Integrated Presentation/40_Level04_Ocean/Artwork Grid/L04_浅色地面`，不挂第三关。它是表现组件，不增加 Trigger、刚体或存档身份，也不改怪物判定和全局灯光。
- `_localArea` 为该对象坐标系下的矩形 `(116.25, -37.5, 43.75, 45)`，对应实际第四关地面格子 x=465…639、y=-150…29、Cell Size=0.25；当前世界范围 x=111.46…155.21、y=-18.03…26.97。没有使用含历史空白边界的 Tilemap.localBounds。范围随地面父层级移动，扩建地图时同步调整 Local Area。
- 必填引用为原 Player Transform、Main Camera、SenseController、遮罩 Shader。Clear Radius=1.5，Soft Edge=0.9。`Awake` 创建一个网格与独立材质；镜头跟随后的 `LateUpdate` 按实际位置和视觉开关显隐；`OnDisable` 隐藏，`OnDestroy` 释放资源。传送、死亡和读档不依赖 Trigger Exit。
- 遮罩位于普通世界之上、气味19/听觉20及21/UI之下，保留原弹幕层。关闭视觉时遮罩解除，继续沿用原无视觉规则与撞墙金线。Scene 选中该地面可查看矩形 Gizmo。

**NPC 与标题外观**

- 标题原生 Button 换 PNG 和 Sprite Swap；按钮自身与点击事件保留。NPC 对话面板换 PNG 并调整内部排版，沿用原文本与字体。
- 新增 `UI/SingingNpcPromptView`，挂 Game HUD，依赖原世界相机、提示 RectTransform/CanvasGroup/TMP 与指定 SingingNpc/Body 列表。`NpcDialogueView` 将原交互候选传入；`InteractionController.InteractionNpc` 只是只读接口，不改变交互距离、遮挡、听觉或密码优先级。
- `Awake/OnEnable` 缓存引用，`LateUpdate` 把提示放到 NPC 图片上方并淡入，离屏/进入对话/禁用时隐藏；提示不拦截鼠标。原 DialogueFlow 留在常驻 HUD，避免隐藏对话窗口时关闭流程。其他 NPC/密码仍走原提示。

**音频职责**

| 类（Assets/Scripts/Audio） | 职责和依赖 | 场景接线与生命周期 |
| --- | --- | --- |
| PlayerFootstepAudio | 读取 Rigidbody2D 实际位移、ActorMotor2D、PlayerRespawn.PositionRevision、Health 与 SenseController；只发脚步声音，不给怪物增加听觉规则 | 原 Player；FixedUpdate 采样，传送/静止不累计，停用清理，听觉关闭停止自己的声部 |
| SmellRevealAudio | 订阅原 SmellPresenter.BecameVisible，真实气味出现时触发提示 | 原 Player；OnEnable/OnDisable 成对订阅，不生成假气味路径 |
| WeatherAudioFeedback | 读取原 PressurePlateWeather、当前检查点与听觉状态 | Presentation Audio/Weather Audio；LateUpdate 处理天气循环及切换，离关/停用清理 |
| ProjectileEmissionAudio | 订阅原 AmbientProjectileEmitter.Emitted，按距离和冷却节流播放 | Presentation Audio/Projectile Audio；OnEnable/OnDisable 成对订阅，不改变发射或命中规则 |
| WatcherActivationAudio | 读取原 DarknessWatcher 激活事件；SoundEmitter 发苏醒声，GameplayAudioDirector 临时覆盖音乐 | Presentation Audio 下两个 Stone Angel Activation；停用/失活释放声源与音乐请求 |
| AudioCueEndpoint | 供明确的 UnityEvent/动画事件调用 Play/Stop 的备用入口 | Presentation Audio/Audio Event Slots，共76个；不自动播放，不视为已完成剧情触发接线 |
| EndingAudioDirector | 只读原 EndingBattle 阶段和结果，管理独立结局音乐、死亡碎裂及视频声音让位 | EndingScene 新增 Presentation Audio，连接 MusicManager/SfxManager；LateUpdate 读取，停用清理；不修改结局按钮和玩法 |

- `GameplayAudioDirector` 增加按 owner/优先级申请与释放的临时音乐；开场首次挣脱后心跳、NPC 专属音色、天气及脚步沿用原听觉门控。`DarknessWatcherPresenter` 从统一 SfxLibrary 取得石天使循环音，空间定位仍由原 SoundField/HearingPresenter 负责。
- 普通死亡与结局死亡只播放 `DEATH_FRACTURE_SHORT`，不循环、不接死亡背景曲，不给死亡字幕叠加字音。普通主动重试仍静音，快速重生保留碎裂尾音；死亡、重生与感官规则未改变。音乐/音效仍分别读原音量设置。
- MusicLibrary/SfxLibrary 及实际引用素材接入；库中的备用 ID 并不代表已绑定最终剧情。未引入作者电脑绝对路径的自动安装器；改素材可直接使用原库 Inspector。

```mermaid
flowchart LR
    SenseUnlockFlow --> SenseUnlockPresentation
    SenseUnlockPresentation --> Level01VisionCgSequence
    Level01VisionCgSequence --> ScreenTextPresenter
    RegionalVisionMask --> SenseController
    RegionalVisionMask --> MainCamera
    NpcDialogueView --> SingingNpcPromptView
    InteractionController --> NpcDialogueView
    PlayerFootstepAudio --> SfxManager
    SmellPresenter --> SmellRevealAudio
    SmellRevealAudio --> SfxManager
    AmbientProjectileEmitter --> ProjectileEmissionAudio
    ProjectileEmissionAudio --> SfxManager
    PressurePlateWeather --> WeatherAudioFeedback
    WeatherAudioFeedback --> SfxManager
    DarknessWatcher --> WatcherActivationAudio
    WatcherActivationAudio --> GameplayAudioDirector
    GameplayAudioDirector --> MusicManager
    EndingBattle --> EndingAudioDirector
    EndingAudioDirector --> MusicManager
    EndingAudioDirector --> SfxManager
```

`Tests/Editor/Hecai3IntegrationChecks` 为独立编辑器验证入口，不挂场景：引用检查会拒绝重新加载未保存场景；Play 检查只改运行实例并停用存档写入，覆盖第四关边界/视觉反复切换、首次视觉 CG 正常完成/提交前取消/不重复播放、HUD与暂停恢复、死亡短音分支。检查产物保存在忽略的 Logs/Hecai3Integration，不代表平台构建或全流程通关验收。

本轮已在 Unity 2022.3.62f3 编译并完成引用与 Play 检查：第四关遮罩开关和离区释放、首次视觉 CG 播放/取消/不重复、NPC 原听觉与暂停条件、原字体正文无溢出、死亡短碎裂音分支均通过。已查看遮罩、人物/双手 CG 和 NPC 面板截图；原配置静态比对通过 1286 项。尚未执行目标平台构建、全流程通关或所有音轨的听感验收。运行检查退出后恢复编辑场景，不保存测试中的玩家位置、镜头或时间参数。


## 2026-10-17 合并同学最新版，仅补 CG 与音乐

按用户最后确认，以 main 的 4377755 为工程基线；颜色、角色外观、地图、机关、死亡与重置规则、菜单和导入配置均沿用该版本。合并前 hecai 的完整快照 01a3c48 保留在 Git 历史。

第一关沿用原 SenseUnlockFlow → SenseUnlockPresentation → Level01VisionCgSequence，由已有 Level01ComicSequence 负责漫画布局与计时：左页四格依次浮现，保留左页后展示右页上下两格，最后居中显示完整庭院第三页。复用 hecai 的 14 张背景/碎片、4 张完整人物和 3 张地板，保留原 GUID；跨格人物与同位八片恢复完整构图。所有画层使用原色 UI 显示，不使用 ComicInvert；整体等比限制在 Screen.safeArea 宽高各 80% 内，不做满屏横滑或庭院纵向取景。旧 Level01_ComicOriginal_02 坠落原画资产保留但不进入第一关序列；第三关假路已按新要求改用专属PSD四格，不覆盖该共享原图。漫画与原拾光立绘之间沿用交叉淡化，暂停、HUD 隐藏、一次性视觉解锁、音乐请求及取消恢复仍由原流程管理；仅精确修改原漫画脚本与场景漫画组件。隔离工程在 16:9、4:3 完整流程得到 288 PASS，两项失败定位为验证工具的 DontSave 查找与 GameView 清理；仅修正工具后的定向短回归为 28 PASS、0 FAIL、0 Error，运行时代码未变。完整范围、16 张实际截图及未验证项见[第一关漫画演出](Level01Comic.md)。

CG 经现有 GameplayAudioDirector.RequestMusic/ReleaseMusic 临时请求第一关配乐，播放期间绕过听觉与暂停门控，结束释放。RoomMusicBinding 只更新音乐选择与额外检查点归属：第三关地上狐狸区域延续上一关 L02 配乐，地下迷宫使用用户指定 BGM_L03_UNDERGROUND_SNOW，风雪沿用 SNOW_AIR_LOOP，雨雪双箱地图使用用户指定的 Factory Rain（BGM_L04_FACTORY_RAIN，2026-10-18 更新），第一关日常留空以使 CG 结束后停乐。音乐库 22 条曲目沿用已测响度增益，8 个偏轻 WAV 沿用相应增益后的音频；音效库、世界画面及碰撞不改动。


## 2026-10-18 雨关钢管掩体

雨雪双箱双压板地图（用户称第四关，层级 L05）恢复22束墙边钢管，中央另3束替换三处普通瓦片掩体。每束复用 BoxCollider2D + WallOutline，静态、非触发、VisionBlocker层；50个Renderer登记到原WorldVisualGroup。关闭视觉只隐藏美术，保留碰撞与触觉描边；雨雪弹丸继续读取原ProjectileEnvironmentCollision开关。仅删除所选31格共用碰撞及55格墙体外观，保留共享碰撞对象、其他瓦片和箱子/压板/门。参数及验证见[雨关钢管掩体](RainPipeDecoration.md)。

## 2026-10-18 NPC 专用字体与局部结局外观

用户最终确认：只有 NpcDialogueView 的正文 `_line` 与人名 `_speakerName` 使用纯黑得意黑、无描边；主标题最初恢复 hecai-3 的 LXGW975 圆体深灰字，之后按用户要求改为合并前 hecai/01a3c48 的原手绘文字 PNG 并停用四个旧 TMP，制作名单图标入口与长文亦恢复（美术补飞机），见 Docs/TitleCredits.md。其它78处文字保持迁移前样式。原按钮尺寸和位置、NPC打字机/淡入淡出、菜单点击事件及玩法不变。

GameTypography（Scripts/UI）仅设置传入的两个NPC TMP引用，缓存Resources字体和独立 SmileySans-PlainBlack 材质，不扫描场景或接管流程。两个TMP与材质字面均为纯黑，保留透明度；描边宽度和像素宽度均为0、描边颜色透明。沿用原Shader的UGUI模板/裁剪，宽padding字体图集保留动态多图集与后备字体；旧白边材质和其他文本不变。

EndingContinueTextFlow（Scripts/Ending）挂原“继续感受”文字，只按未缩放时间循环统一七色RGB，保持透明度和原字体；外框复用其它结局按钮的原生黑底四边金线。EndingBloodBorder 挂原放弃按钮的独立子Image，只创建/更新/释放边缘流血材质，中央透明且不接收射线。两者不调用EndingBattle或更改输入与结局规则；本节按用户新要求补充此前“结局按钮动效不接入”的约束。

编辑器 SmileyPixelOutlineSetup 维护图集/材质；TypographyAppearanceInstaller 通过备份和严格对象差异核对一次性保存限定外观；TypographyAppearancePreview 在独立预览场景渲染UGUI副本，检查字体、标题颜色、溢出、纯黑字面和零描边及血边透明，不保存正式场景。详细资源、生命周期和接线见 [Typography.md](Typography.md)。

```mermaid
flowchart LR
  Installer[编辑器接线] --> NPC[NpcDialogueView 原正文与人名]
  NPC --> Style[GameTypography / 纯黑无描边材质]
  Continue[原继续按钮 TMP] --> Flow[EndingContinueTextFlow]
  Abandon[原放弃按钮子 Image] --> Blood[EndingBloodBorder]
  Blood --> Shader[EndingBloodEdge]
```


## 第三关狐狸循环语音与返回对话生气立绘

本次扩充已有 `Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs`，未新增运行时类或第二套音频管理器。该组件仍只读取对话状态、请求表现，不决定台词分支、暂停、感官状态或存档结果。

`NpcAudioBinding` 新增可选 `_speakingLoopCue`，默认空，其他 NPC 保留原引子和单句字音。`GameScenes` 原 Gameplay Audio 上的反馈组件继续连接 `DialogueFlow`、`InteractionController`、`GameplayAudioDirector` 和 `SfxManager`；仅狐狸 `Liar NPC` 的绑定填 `FOX_DIALOGUE_LAUGH_LOOP`。音效库 `Assets/Audio/Libraries/SfxLibrary.asset` 中新增同名 Cue，引用 `Assets/Audio/Level03Fox/Fox_ConversationLaugh.mp3`，配置 Loop 开启、Volume `0.6`、Minimum Interval `0`。原狐狸引子和单句 Cue 保留配置，循环模式下不叠加播放。

`LateUpdate` 读取 `DialogueFlow.IsPlaying`、`IsReading`、当前说话人和 `LineRevision`。只有听觉开启、`GameplayAudioDirector.CanPlayUi` 允许且当前确为狐狸台词时，才通过原 `SfxManager.PlayLoop` 请求该声部。同一狐狸连续发言沿用相同 owner/Cue 的声部，不在换句时从头播放；同一行重复更新不会叠声，声部被音效池回收后可重新请求。进入主角句、其他 NPC、镜头/结束阶段、取消、关闭听觉或许可失效时立即释放本组件的声部；主角句仍只使用原 `_playerLineCue`，不会借用狐狸声音。

对话会暂停 `AudioListener`，因此该循环使用 `ignoreListenerPause: true`；听觉许可仍由原 Director 门控，关闭视觉不影响可听见的对话音。音量继续由 `SfxManager`、`AudioPreferences.Effects`、Cue Volume 与原 Muted 状态共同控制，没有另建 AudioSource。`OnDisable` 停止 owner 声部并清理会话缓存；引用丢失、依赖停用或 Inspector 替换 SfxManager 时也释放原管理器中的声部。旧交互备用路径未提供可靠的本句角色，循环绑定在该路径保持静音；本场景须保留显式 `DialogueFlow` 引用。

第三章狐狸返回对白由 `Level03FoxStory` 按真实成功坠落次数选择，原 `NpcSmellDialogue` 保留回退。三条假路仅首次成功坠落前播放新 PSD 原画四格；后续跳过 CG 并继续原提交/计数，第二次起等落地揭幕后 .15 秒通过原 DialogueFlow 对话框呈现全括号内心独白，第四次起重复第三段。原七个独立 `DialogueTrigger + SaveIdentity` 记录剧情；临时落地对白令牌无 SaveIdentity，取消、死亡和重试不增坠落次数。最终狐狸对白后，开启嗅觉靠近原真路径读独白，走开触发末段；末段实际开始时另标记音乐记录，取消对白也不回退配乐阶段。真出口不加锁。详见 [第三章狐狸剧情](Level03FoxStory.md) 与 [PSD 坠落漫画](Level03FallComic.md)。

生气立绘资源为 `Assets/Art/Level03Fox/Level03_PlayerAngry.png`，使用用户新原图及原 Sprite Rect（x=583、y=525、width=7618、height=8211）。`Level03FoxStory` 仅对愤怒的主角台词指定 `DialogueLine.Portrait`；狐狸与平静主角行沿用默认图。仍通过原 `NpcDialogueView` 的等比显示和 Player Portrait RectTransform 保持半身，不改公共布局。

```mermaid
flowchart LR
    Flow[DialogueFlow 当前行与角色] --> Feedback[NpcDialogueAudioFeedback]
    Director[GameplayAudioDirector 听觉与许可] --> Feedback
    Feedback -->|owner 去重循环与停止| Sfx[SfxManager]
    Sfx --> Library[SfxLibrary 狐狸循环 Cue]
    Branch[Level03FoxStory 成功坠落阶段] --> Lines[愤怒主角行 Portrait 覆盖]
    Lines --> View[NpcDialogueView 原半身布局]
```

已在隔离工程实际 Play 验证狐狸整段循环回绕、连续台词不重启、主角句及取消/禁用/听觉关闭停止、其他 NPC 单句音回归，并保存普通主角与两句生气立绘的原 UI 渲染截图。专项结果见本次交付报告；未执行完整剧情通关和平台构建。

### 三岔路先过门、再入裂缝

第三关三个 `end3` 原根各增加 `Level03_BranchFrontGate` 图片子对象，使用左右通行的 `Level03_SnowGateOpen` 侧向木门。它们只有 Transform 与 SpriteRenderer，没有碰撞、Door 或第二个 LevelEnd；三个 Renderer 追加到现有 WorldVisualGroup，闭眼时隐藏而原逻辑继续。门在裂缝左侧 1.75 单位，玩家从西向东走过门后才接触原裂缝 Trigger。原裂缝、碰撞范围、目标 respawn3、黑幕坠落文案与时序保持。隔离 Play 分别完成三路开眼/闭眼共六轮真实物理穿门、触发坠落与目标检查点验证。没有新增对话完成门控或存档字段。


## 首次触觉雨滴受伤立绘（2026-10-18）

雨关发射器显式设置 AmbientProjectileEmitter._isRain，Launch 将来源保留在各弹丸上；只有 TouchDamageReceiver 实际扣血才发布 RainDamageApplied，原伤害、无敌和音频事件不变。FirstRainHitHint 下一帧用原 DialogueFlow / NpcDialogueView 显示半身原画及“啊，好疼”。一次性状态复用 DialogueTrigger + SaveIdentity，展示即标记并由原 GameSaveController 存档，死亡和继续不重播；禁用其区域碰撞，不能走近提前触发。不新增存档格式或UI。详情见[首次雨滴受伤提示](FirstRainHit.md)。

## 2026-10-18 感官获得演出充能与完成音

现有四个感官正向获得共用一组充能＋完成铃音。SenseUnlockPresentation 只新增 SymbolDrawingStarted(index,drawDuration) 和 SymbolDrawingCompleted(index) 两个实际阶段事件，完成事件在首次跨过2.8秒绘制时发一次；原停留、淡出、第一视觉CG、感官提交、暂停与玩法保持。

新增 Scripts/Audio/SenseUnlockAudioFeedback 挂原 Sense Unlock Presentation，引用原 Presentation 和 SfxManager。OnEnable订阅，Started重置缓存；真正开始符号时请求充能，绘制满时停止owner声部并叮，取消/结束/禁用清理并退订。经原SfxManager传 hearingAllowed=true、ignoreListenerPause=true，使首次视觉无听觉和演出暂停期间也能听到这次非空间反馈；音效音量/静音仍有效，世界声场不变。

GameplayAudioDirector新增可选反馈引用，只在本次目标感官的新声音确实请求成功时消费旧获得音，避免能力提交后重复或晚响；缺配置/失败保留原fallback，普通切换声音保留。PlayReverse、静态Evaluate、开场飞行和黑底文字阶段不触发新声音。两个CC0来源及加工记录保存在Assets/Audio/SenseAcquire20261018/Sources.json，原音效库只追加条目。职责、资源、接线和隔离验证入口详见 [SenseAcquireAudio.md](SenseAcquireAudio.md)。

```mermaid
flowchart LR
  Presentation[SenseUnlockPresentation 正向符号阶段] --> Feedback[SenseUnlockAudioFeedback]
  Feedback --> Sfx[SfxManager 原声部池]
  Sfx --> Library[SfxLibrary 两个获得音 Cue]
  Director[GameplayAudioDirector] -->|消费对应本次获得音| Feedback
```


## 死因黑场与初见石天使（2026-10-18）

Health.DamageSource在末尾追加StoneAngel，DarknessWatcher两个致死路径显式上报，其他伤害值和AI规则不变。DeathTextRelay按Projectile/StoneAngel使用用户原文及四行诗，在克隆原检查点Canvas样式的独立死亡黑场播放；PlayerRespawn等待BlocksRespawn，文字完成后先在黑幕后复位，再渐隐归还画面/时间/音频。普通死法沿用检查点字幕，主动重试跳过。StoneAngelEncounterHint只在实际视觉可见且普通字幕空闲时显示初见原文，两只共用DialogueTrigger+SaveIdentity存档；保留旧首次雨滴提示ID但停用其组件并清空“啊，好疼”。见[死亡与初见字幕](DeathNarrative.md)。

### 第三关风衣狐狸与侧向木门（2026-10-18）

场景狐狸与右侧立绘统一使用用户提供的 `Assets/Art/Level03Fox/Level03_FoxCoat.png`。原图保留透明通道；同一 Texture 的 World 子图为全身，Portrait 子图为腰部以上。仅修改 GameScenes 的 Liar NPC 实例 Sprite/Portrait override 与 Body 局部 Y 偏移，保留共享 Singing NPC Prefab、逻辑根位置、碰撞、唱歌和交互范围。狐狸 Body Renderer 加入现有 WorldVisualGroup，闭眼只隐藏图像。

新增 `Assets/Scripts/Level03/Level03FoxPortraitFraming.cs` 是第三关专用的半身取景适配，不持有第二套对话状态。挂在现有 NPC portrait Image；依赖 DialogueFlow、Liar NPC、该 Image 与可选 NpcDialogueView。Inspector：Width Fraction=0.25，Bottom Right Offset=(-24,0)。原 DialogueFlow 决定会话，NpcDialogueView 仍负责文字、换图、说话人暗化和淡入。原主角立绘与其他 NPC 布局由原视图负责。

`LateUpdate`（执行顺序200）确认狐狸会话和面板可见后缓存原 RectTransform，只在首次进入、窗口或图片比例变化时设置右下锚点与等比尺寸。会话结束、换 NPC、Image 隐藏、引用丢失、OnDisable/OnDestroy 均恢复原锚点、位置、尺寸和缩放。常态仅比较状态，不重复写布局。这样兼容原主角半身布局，不给公共 NpcDialogueView 加第三关分支。

```mermaid
flowchart LR
    Flow[DialogueFlow 当前狐狸会话] --> Framing[Level03FoxPortraitFraming]
    View[NpcDialogueView 图片与可见性] --> Framing
    Framing --> Rect[NPC Image 临时半身布局与恢复]
    Fox[Liar NPC 实例] --> Art[FoxCoat World / Portrait]
    Visual[WorldVisualGroup] --> Body[狐狸 Body Renderer]
```

三处前门改用 `Assets/Art/Level03Gates/Level03_SnowGateOpen.png`：简洁石柱与打开的木门扇，上下立柱之间供玩家左右通行。仍只替换原三个门图 Sprite，位置、裂缝 Trigger 与传送目标不变。门图由内置生图生成，完整提示与来源保存在本次工作区输出。

隔离工程实际 Play 专项164项通过、0失败、0错误：三条假路均实际穿过侧门再触发原裂缝；狐狸世界图、正常和返回生气对白、右侧半身恢复、纯黑无描边文字、视觉开关与第二关逐字入口均通过。未在共享主编辑器启动 Play，未验证整段通关或平台构建。

### 第二关雪地入口逐字黑场（2026-10-18）

仅调整 respawn1 / Player Respawn Point (1) 上既有 RespawnTransition：Fade In=0.8秒、Characters Per Second=8；两行原文、完整显示后 Hold=2秒、Gap=0.8秒与 Fade Out=0.6秒保留。传送仍由原 PlayerRespawn/CheckpointTransitionPresenter 管理，全黑后才提交位置，无新增暂停器或全局时间写入。此次实际进入入口转场采集28个逐字样本，总耗时约7.83秒，全文后停留约2秒；第三关入口与裂缝转场参数不变。

## 2026-10-18 Shift疾跑与手机双用途动作键

PlayerInputFrame新增SprintHeld，PlayerInputReader统一左右Shift和虚拟输入；PlayerController默认SprintMultiplier=1.6，只在移动中提交倍率。ActorMotor2D新增两参SetMoveIntent，旧单参调用、Stop、BeginMoving仍使用倍率1，基础MoveSpeed与敌人/开场自动移动不变。PlayerWalkAnimator沿用原四方向素材并在真实移动时按当前倍率加快步频。

InteractionController提供即时RefreshAvailableInteraction/HasAvailableInteraction，复用原NPC与未解锁密码终端的距离/墙挡/最近规则；已解锁终端不抢占NPC焦点。手机动作按下有目标只交互一次，无目标按住疾跑；跑入目标范围取消本次疾跑，必须松开再按才交互，不自动开对话。

新增UI/MobileControlsView管理平台显隐、安全区和门控失效释放；MobileJoystick仅提交移动且独占手指；MobileContextActionButton锁定单次手势并提交原输入队列。挂原Game HUD新增手机子层级，沿用原Canvas/Scaler/GraphicRaycaster/EventSystem，复用现有圆形PNG与非NPC字体；Android/iOS显示，桌面默认隐藏，Inspector可ForceMobilePreview。原四感官和桌面布局不移动。暂停、失焦、死亡、对话、禁用、拖出/松手或模式隐藏清虚拟输入；摇杆和动作键各清自己的持有，双指互不抢占。

仅编辑器的私有焦点探针供显式隔离测试使用，运行初始化清空，默认及正式构建始终读取原生Application.isFocused；没有给正式输入绕过失焦的开关。职责、配置、生命周期和验证入口见 [PlayerSprint.md](PlayerSprint.md)。

```mermaid
flowchart LR
  Shift[左右Shift] --> Reader[PlayerInputReader]
  Joystick[MobileJoystick] --> Reader
  Action[MobileContextActionButton] --> Reader
  Focus[InteractionController共享候选] --> Action
  Reader --> Controller[PlayerController]
  Controller --> Motor[ActorMotor2D倍率命令]
  Motor --> Body[Rigidbody2D]
  View[MobileControlsView安全区/许可] --> Joystick
  View --> Action
```


## 第二关至第三关地图内吟唱（2026-10-18最新更正）

旧 Chapter03EntranceSequence 黑场狐狸对话框/红字/立绘层级已移除，入口 RespawnTransition 不再引用它；兼容脚本保留，不能按旧类图重新接回。第一至第二关雪行原画保持。原第二关出口经原 PlayerRespawn 提交第三关坐标并完全揭幕后，现有 Level03FoxChant 先响吟唱1秒，再以金色得意体将四句原诗整句淡入/停留/淡出；无框无立绘、不锁移动。普通狐狸对话、假路坠落、存档与重生保持各自职责，详见[第三关地图内吟唱](Chapter03Entrance.md)。

```mermaid
classDiagram
PlayerRespawn --> RespawnTransition
PlayerRespawn --> Level03FoxChant : 真实入场通知
Level03FoxChant --> ScreenTextPresenter : 整句金字
Level03FoxChant --> SfxManager : 入场吟唱
Level03FoxChant --> SoundEmitter : 近距离声源
Level03FoxChant --> SingingNpc : 交互后取消
```

## 工厂至星野、五段死亡原文与固定金字（2026-10-18）

EndingEntrance沿用原入口与检查点身份，出口放在蓄力门后的可达通道，新增原DualPlateCharge完成门控和非Trigger真实重叠检查；原Fade下专用ScreenTextPresenter显示排污管道/黑海原文，结束才跨场景加载。EndingView开场接星野两段旁白、标题与玩法提示，EndingAudioDirector在Intro延续Star Night和原音量规则。EndingBattle增加独立DeathCount，先播五段截图死亡黑场，再显示原继续/放弃；180秒三阶段及五次坚持真结局不变。EndingContinueTextFlow保持组件身份，恢复固定金字，取消七色循环。详见[星野入口与死亡原文](StarNightArrival.md)。

用户本轮补充已将离场专用遮幕改为纯黑，EndingView 两段旁白的鼓声改为监听实际 MessageBegan 各一次，标题与玩法提示无额外鼓声。原 Canvas 的独立“星野”当前使用程序化透明PNG艺术字 Image（700×354、保留比例），Graphic字段通过color.a整图淡入/停留/淡出且兼容旧TMP，结束后才淡开黑幕并显示保留的玩法提示；沿用原音乐控制器，未新增暂停或场景流程。源轮廓/代码/OFL在Tools/Art/StarfieldTitle。四段原文、资格/存档/传送与战斗规则保持。

## 第三章狐狸三次假路与第一关漫画归位（2026-10-18）

用户确认坠落漫画属于第三章狐狸假路。第一关恢复 hecai 的左页逐格→保留左页展开右页→庭院第三页，21 张原资源保持 GUID，整体不超过安全区宽高的 80%。具体布局、生命周期与实际截图见 [第一关漫画](Level01Comic.md)。

第三章沿用本关 `Level03FoxStory` 与 `Level03FoxChant`，分别负责次数剧情/落地独白/音乐阶段和地图内吟唱；`World/NpcDialogueOverride` 只提供本 NPC 的台词，`CheckpointTransferSequence` 只提供原传送演出接点。`Level03FallComicSequence` 改为新 PSD 四格叠加，仍只首次成功坠落播放，整页保持白纸底和安全区80%留边。它们复用现有 DialogueFlow、PlayerRespawn、SoundEmitter 和 GameSaveController，本次无新增 MonoBehaviour、暂停、生命、感官或存档管理器。详细职责、生命周期、Inspector、七个剧情记录及一个音乐记录、旧档最低一次兼容见 [第三章狐狸剧情](Level03FoxStory.md)。

```mermaid
flowchart LR
    End[原三条假路 LevelEnd] --> Respawn[原 PlayerRespawn]
    Respawn -->|假路白名单| Comic[Level03FallComicSequence]
    Comic -->|实际传送提交后| Story[Level03FoxStory]
    Story --> Flags[七个剧情记录及一个音乐记录]
    Flags --> Save[原 GameSaveController]
    NPC[SingingNpc] --> Override[NpcDialogueOverride]
    Override --> Story
    Story -->|揭幕后临时令牌| Flow[原 DialogueFlow]
    Scent[原真气味路径] --> Story
    Chant[Level03FoxChant] --> Lyrics[专属 ScreenTextPresenter]
    Story -->|首次交互后停吟唱| Song[原 SoundEmitter]
```

三条假路与洞底、迷宫返回点、真出口位置和触发范围保持；返回目的地的稳定 SaveIdentity 与父对象旧 ID 保留。坠落 CG 与工厂入口 CG 依目标独立调用，由原 PlayerRespawn 管暂停/提交/清理；第三关入场吟唱在揭幕后显示。吟唱沿用现有音轨及专用字幕，未新增逐字配音。完整文字、声音和验收范围见上述文档。

## 星天气中央引导（2026-10-18）

`World/StarWeatherCenterHint` 挂原 `Weather 双板天气`，只读 `PressurePlateWeather.CurrentWeather`、`DualPlateCharge` 与 `PlayerController` 操作许可，复用原 `ScreenTextPresenter` 显示“星光亮了。走进中央光框，开启触觉。”。星天气真实激活0.4秒、玩家可操作且旧字幕结束后显示一次；天气回退/停用清延迟，已在中央触觉蓄力或机关完成时跳过。没有新增暂停、对话、移动门控或存档字段，详见[星天气中央引导](StarCenterHint.md)。

```mermaid
flowchart LR
  Weather[原 PressurePlateWeather] --> Hint[StarWeatherCenterHint 只读引导]
  Charge[原 DualPlateCharge] --> Hint
  Player[原 PlayerController 操作许可] --> Hint
  Hint --> Presenter[原 ScreenTextPresenter]
```


## 2026-10-18 手机音频响度与默认音量

音乐、音效的首次默认值均为 50%。`UI/AudioPreferences` 保持原 PlayerPrefs 键和 0～1 滑条语义，已有设置（包含静音）继续读取，不在更新时重置。没有新增场景组件：原设置面板在 Open 时显示保存值，原管理器继续承担播放、暂停、感官门控和清理。

`AudioPreferences.MusicVolume` / `EffectsVolume` 统一将素材与管理器基准换算为播放音量。Android/iOS（包括切换到该构建目标的编辑器）分别采用 3.5 / 2.5 倍基准增益，先封顶到 1，再乘用户滑条；其他平台保留原基准。音乐淡入淡出、对白压低，空间音的距离、包络、噪声压低和觉醒渐入均在校准后相乘，保持原时序与相对变化。`HearingNoisePresenter` 另以原 `_maxVolume` 限制持续噪声；结局视频原基准已为 1，不再提高。

所有播放入口均接入该换算：MusicManager、SfxManager、HearingPresenter、HearingNoisePresenter、AudioVolumeSource、Chapter03EntranceSequence、OpeningPrelude、EndingBarrage、EndingView。设置面板仍读取原始 Music/Effects 值，不能把校准后的播放音量写回滑条。无新 Update 或音频监听器；原组件生命周期保持。

`AudioCue` 新增可选 `_mobileClip`：手机选择该素材，留空或桌面沿用 `_clip`，Clip/StartSeconds/EndSeconds 统一选择有效版本。在 SfxLibrary 中，10 个偏轻的 UI 短音指向 `Assets/Audio/MobileMix20261018/*_Mobile.wav`；仅由原素材线性增加 8～12 dB，采样率、声道、帧数和时长不变，实际峰值 -10～-11 dBFS。原音频与 GUID 保留，门、死亡、获得感官和视频不替换成这些版本。此处是单声源电平校准，不代表手机扬声器听感或多声部叠加已经通过实机验收。

此处历史检查使用 `BGM_L04_FACTORY_RAIN`。2026-10-18最新狐狸告别需求已将明确的第四关工厂房间（主检查点2075100963、附加1973909053）改为 `BGM_L03_FOX_DEPARTURE_LOOP`，其它房间保持各自现有选择，听觉开关与音乐滑条不变。历史检查工具与测量记录位于工作区 `output/MobileAudio_20261018`，不能替代本次连续音乐专项、APK或手机实听。


### 第三关隐蔽通路与三首音乐核对（2026-10-18）

正确路口原碰撞已有开口，而本关岩壁外观的九格仍连续，形成穿墙观感。本次仅移除本关 `L03_岩壁外观` 的对应九格，新增独立 `Level03_HiddenPassage` 雪岩/雪松 Sprite 装饰，并登记原 WorldVisualGroup。没有新增运行时类或 Collider；保留气味路径、碰撞、出口位置、范围和目标。资源与实际验证见 [Level03HiddenPassage.md](Level03HiddenPassage.md)。

三首 MP3 复用已有 AudioCatalog/GUID；原首次回访短曲及其 AudioCueEndpoint 生命周期保持。最新告别需求新增 `BGM_L03_FOX_DEPARTURE_LOOP`（复用《第二次见狐狸CG》Clip，loop=true），由最后叫住会话实际开始时标记的原 DialogueTrigger/SaveIdentity 令牌驱动房间配乐，取消对白不撤销。地上告别前保留原感官曲，之后 story cue 优先；工厂选择同一 Cue，原 MusicManager 保持同 ID 进度。地下继续《雪地地下》，听觉/普通暂停/滑条沿用原规则；无新音频管理器或声部。详细生命周期及 Inspector 见 [Level03FoxStory.md](Level03FoxStory.md)。

```mermaid
flowchart LR
    Story[Level03FoxStory] -->|保留首次回访短曲| Endpoint[现有 AudioCueEndpoint]
    Endpoint --> Director[原 GameplayAudioDirector]
    Story -->|最后叫住开始| Token[持久化音乐阶段令牌]
    Token --> Room[地上及工厂 RoomMusicBinding]
    Room --> Director
    Underground[地下原 RoomMusicBinding] --> Director
    Director --> Music[原 MusicManager]
    Decor[Level03_HiddenPassage 七组 Sprite] --> World[原 WorldVisualGroup]
```


### 2026-10-18 好结局原画分层表现

好结局使用用户提供的 `好结局CG.psd`。原 `EndingView` 新增可空预制体引用，仅 `Outcome.True` 创建 `GoodEndingCgSequence`，按原 Birth 的视觉、听觉、嗅觉、触觉顺序等待各组淡入，再播放原出生旁白。普通结局、无我结局、空引用回退、结局判定及返回标题沿用原逻辑。

`GoodEndingCgSequence` 独立管理背景/人物和五组后方图案的透明度与轻微呼吸，不更改玩法、音量、时间或存档。预制体在原 Canvas 中按原画比例放入顶部区域，底部留出字幕；原 TMP 在演出期间临时改为底部深青文字，结束/取消原样恢复。参数、组别及实际资源路径见 `Docs/GoodEndingCG.md`。

```mermaid
flowchart LR
    EndingBattle -->|原好结局判定| EndingView
    EndingView -->|True: 创建/顺序等待/清理| GoodEndingCgSequence
    EndingView -->|原 Birth 文案| ScreenTextPresenter
    GoodEndingCgSequence -->|仅透明度/原坐标微动| CanvasGroup与RectTransform
```

生命周期：CG Awake 缓存原变换并隐藏；Begin/Reveal/End 均由 View 同步等待，LateUpdate 只按未缩放时间驱动运动。Cancel、禁用与销毁恢复原状态；View 的 try/finally、OnDisable、OnDestroy 统一清理临时 CG 和字幕样式。没有新的流程控制器或跨场景引用。隔离 Play 已验证真实五次死亡继续进入好结局、七组出现、暂停下微动、原文、取消/重入、结果清理和其他结局表现回退；详见 Docs/GoodEndingCG.md。



好结局后续表现更新（2026-10-18）：背景采用程序化 `GoodEndingCG_Atmosphere.svg` 及同源 PNG，根底图全屏显示，旧两块白底 Image 停用。`LayerEntry.RevealAfterSenses` 显式指定人物在全部感官与旁白之后出现，`EndSequence` 负责淡入该层再停留4秒；人物幅度14、周期4.8，`LateUpdate` 同步淡入进度与位姿。未增加新流程控制器，`EndingView` 与结局规则不变。参数见 `Docs/GoodEndingCG.md`。


### 雪鸮听觉负荷叫声（2026-10-18）

第二关原 HearingNoiseArea 配置用户雪鸮单叫与2.4→0.12秒的声间空隙，HearingNoisePresenter 复用唯一声部完整单次播放，HearingNoiseLoad 仍独立负责原20秒过载与6秒恢复。关闭听觉/出区/死亡/禁用停声，暂停不补播，音高保持1；其他区域默认循环模式不变。三只巡逻雪鸮解除旧影兽发现咆哮驱动，保留脚步/AI/碰撞。无新增运行时类或全局状态；配置和素材来源见 [HearingNoise.md](HearingNoise.md)。


### 第三关假门冰裂反馈（2026-10-18）

原PlayerRespawn在接受过渡后、遮黑前调用CheckpointTransferSequence.OnStarted；第三关坠落序列通过现有AudioCueEndpoint/SfxManager播一次原创冰裂短音。CG初始化与停止清理解耦，尾音跨过遮黑完整播放；拒绝不播、关闭听觉/取消/禁用停声。无新增类或状态管理器，Inspector与生命周期见[Level03FoxStory.md](Level03FoxStory.md)。

## 感官丢失诗句与精神力最终选择（2026-10-18最新用户确认）

本节覆盖之前按死亡次数固定轮播、全放弃自动进入“行至无我”的说明。普通真实死亡仍只进入原继续/放弃选择，并保留真实 DeathCount；诗句不按死亡次数播放。实际确认放弃视觉、听觉、嗅觉、触觉后，各自播放相应原诗，顺序跟随玩家本次选择；不改写原诗、不在取消确认时消费。视觉对应植物眼、听觉对应耳朵、嗅觉对应鼻孔、触觉对应手指。保留原符号倒放、感官提交与弹幕碎散，匹配黑场诗完整结束后再恢复原阶段。

全部四感官丢失后保留原 3 秒无害行走，随后显示“继续感受”和“放弃精神力”。继续仅恢复无害行走，不恢复四感官、不累计 HE 坚持；选择放弃精神力还须原确认面板明确确认。精神诗“精神自诞生起，就是为了永世接受折磨！”仅在这最后一次确认后出现，随后归入已有 Partial/BE 夜海原文及结果。没有伪造第五次死亡。全保留四感官坚持五次、四感官完成 180 秒（三段各 60 秒）仍为 HE；部分放弃完成原阶段仍为 BE。

EndingBattle 沿用已有状态、暂停和接口；EndingView 只增加显式感官→诗映射及原按钮最后一次标签/确认，不新增场景或管理器。Outcome.None 枚举和旧媒体字段保留兼容，但实际 Finish 将旧 None 输入归入 Partial；现有 EndingAudioDirector 在 Cinematic/Result 自然选用 BE 路由，无需修改音频代码。结局内感官和精神力选择不写回关卡存档，没有新增 SaveData 字段。

两个结局均先完整黑场原文，再播放已有适用 CG，最后结果页；此前经过验证的字幕完成、取消及媒体保护逻辑保留。原 BE 媒体槽为空，全部放弃没有保留感官出生视频，不冒用好结局或旧无我 CG。功能最后二选一 9 字、确认与返回 7 字；完整诗句与旁白属于剧本。标题与玩法提示为“现在，尽你所能躲避星辰的变轨！”。

## 第四章工厂入口逐格漫画（2026-10-18）

Level04/Chapter04EntranceComicSequence沿用原9格与检查点表现，使用最新两张JPG原图及每行RTL序列。新增FactoryArrivalStory实现已有ICheckpointTransferStory，只在原成功工厂传送后排队原DialogueFlow主角三句，完成后恢复移动并等待进入上方宽阔主厂区，再以独立76号得意体金色八字标题提示章节。正确出口270821398、目标363961002与原共享流程不变；新增故事880318040010、禁用碰撞的原DialogueTrigger令牌880318040020～23，无新物理触发、SaveData或音乐。原图不改字/人物/背景/气泡；完整职责、接线与实际Play见[第四章工厂入口](Chapter04EntranceComic.md)。

## 2026-10-18 BE分层表现与剧情引号补齐

新增Ending/BadEndingCgSequence是纯表现组件，原EndingView在Partial的完整原文结束后才实例化BadEndingCG.prefab；分层原雨景白昼到夜晚、环境向左上视差，原人物固定。按用户后续黑雨要求，Ending/BadEndingRainGraphic复用PSD独立黑色斜线透明层，仅用4顶点及原未缩放时钟滚动UV，不再叠加蓝色程序雨；近景山体去掉烘焙雨线，雨在原构图遮罩内向右下落。Prefab的Rain Lines接原黑雨PNG（Repeat），取消随原CG统一归零/销毁，不参与伤害或暂停所有权。此次不改EndingScene；保留HE、原结果/取消/媒体回退、原180秒与精神力额外选择、音频和存档。见[坏结局CG](BadEndingCG.md)。

新增UI/NarrativeQuotation是无状态纯字符串工具，由原死亡/开场/入场正文入口调用，统一中文双引号且不重复；不改ScreenTextPresenter、按钮或全局TMP。FactoryArrivalStory仅增加本地Rect检测和待播状态，三句完成先可移动，进入宽阔厂区后才显示得意体金字，无新触发碰撞。全部调用边界、坐标和实际Play证据见[剧情排版与标题](NarrativeQuotation.md)。

```mermaid
flowchart LR
  Original[原死亡 / 开场入口] --> Quote[NarrativeQuotation]
  Quote --> Presenter[原字幕或对白表现]
  View[原 EndingView] --> Complete[完整BE原文结束]
  Complete --> CG[BadEndingCgSequence]
  CG --> Rain[BadEndingRainGraphic]
  Arrival[原 FactoryArrivalStory] --> Dialogue[原 DialogueFlow 三句]
  Dialogue --> Movement[恢复移动]
  Movement --> Hall[宽阔主厂区矩形]
  Hall --> Title[得意体金字标题]
```


2026-10-18结尾CG局部下山调整：原BadEndingCgSequence新增固定安全区取景窗、1.65倍局部构图与脚下锚点覆盖计算，近景(-260,+180)快于远景(-105,+75)形成下坡跟拍；BadEndingRainGraphic按原纹理尺寸滚动UV，裁切不拉伸雨线。只改这两个表现组件与原BadEndingCG.prefab参数，原人物局部变换、昼夜/14秒时长、文字先于CG、HE及玩法/音频/暂停/存档保持。详见Docs/BadEndingCG.md。

局部下山后续视觉修正：近景横移260源像素，纵向不再固定180；按原画17点单调Hermite坡线差值补偿Y，320仅作覆盖预算，浅坡转陡坡时也保持固定人物脚下贴合。原组件、人物局部变换、14秒/昼夜和流程不变。验证见Docs/BadEndingCG.md。


2026-10-18最新坏结局表现回退：用户要求恢复旧版程序雨与静止人物。BadEndingCgSequence撤回局部放大/坡线跟拍，恢复整幅构图与轻微环境视差；BadEndingRainGraphic恢复170条四顶点程序雨。依赖仍为原EndingView→BadEndingCG.prefab→原三张画层，不新增运行时类、不改结局/玩法/暂停/音频/存档；黑雨PNG不再接入。配置见Docs/BadEndingCG.md。用户再次明确要求Windows与APK包，恢复构建。


2026-10-18用户最新移除第二→第三关入口狐狸段：原Second LevelEnd→原目标RespawnTransition（仅0.8s遮幕/0.8s揭幕，Hold=0）→PlayerRespawn.CommitTransfer。Chapter03Entrance UI子树和引用已删除，不新增运行时类、不改传送/检查点/音乐管理；第三关真实狐狸和坠落剧情、庭院至雪地CG仍独立保留。见Docs/Chapter03Entrance.md。

- 首次雨伤时序修正（2026-10-18）：原TouchDamageReceiver在实际扣血事件发布前记录LastProjectileWasRain；原Health.Damaged→ProjectileHitPresenter立即红闪，原ProjectileDamageApplied→GameplayAudioDirector→SfxManager只请求一次雨伤专用短音；RainDamageApplied→FirstRainHitHint等待0.5秒可运行时间→原DialogueFlow展示原半身对白/暂停。沿用原组件，无新增运行时类、UI管理器、存档结构或伤害规则；新增序列化项为Hint的Feedback Delay和原HitPresenter的角色Renderer/染色颜色，主场景只接这两个现有组件。具体场景ID、参数、取消与验证见[首次雨伤反馈](FirstRainHit.md)。


## 第三关入场金字（2026-10-18 用户更正）

旧 Chapter03Entrance 黑场狐狸对话框层级保持删除。现有 `Level03FoxChant` 订阅原 PlayerRespawn 的真实 CommitTransfer 检查点通知，仅登记入场；原黑幕完全揭开且玩家恢复游玩后，复用 SfxManager 的原吟唱音轨先响 1 秒，再用现有专用 ScreenTextPresenter 按整句淡入/停留/淡出播放四句原诗。得意体、金色、无框无描边；保留双引号。不新增 MonoBehaviour、全局状态或传送管理器，不改变地图、移动或普通狐狸会话。

`ScreenTextPresenter.ConfigureWholeLineFade` 只对明确调用的实例启用整句 alpha 动画；其余字幕继续原打字机。`Level03FoxChant` 控制自身字幕与 owner 声部的生命周期：暂停/听觉关闭/普通剧情让位保留当前句，恢复重新淡入；交谈、死亡、转到其它检查点或组件禁用取消；读档不补播入场。独立材质 Level03FoxChant-Gold 只供本段使用，原共享纯黑得意体材质不改。配置、依赖及验证入口见 `Docs/Chapter03Entrance.md`。


## 开场数据字音切片（2026-10-18）

OpeningPrelude 的 Diagnostic Key Clip 已改为用户提供“搜寻 数据 高科技 音效 (HQ).m4a”的 1.234～1.284 秒切片，48kHz/16bit/单声道，50ms，首2ms/尾4ms淡化，峰值-3dBFS。资源为 Assets/Audio/OpeningDiagnostic20261018/DiagnosticDataTick.wav；来源由用户提供，未核实原录音许可。

诊断的 ScreenTextPresenter 发出真实显字事件，OpeningPrelude 仅在诊断阶段让单一 AudioSource Stop/Play 重启；不循环、不叠音、不节流丢字。汉字/字母/数字逐字发声，空格、标点、换行停顿不发声。掉帧时仅诊断逐字减速，保证可见字和声音一致。AudioListener 暂停时暂停此字幕计时并停尾音；清除、禁用或结束立即停声。居中独白与普通字幕沿用原行为。

没有新增全局管理器：OpeningPrelude 负责开场字音；ScreenTextPresenter 的 SetCharacterAudioSync 只控制该实例的显示节奏，不持有音频资源。OnEnable 绑定诊断事件并开启同步，OnDisable 退订并恢复，音量仍经过 AudioPreferences.EffectsVolume；原音乐入口不变。场景只替换一个音频引用，保留全部排版、文案与时间参数。

修改音色：选择 Opening Prelude，在 Diagnostic Key Clip 拖入短 WAV；Diagnostic Key Volume 控制本段音量。修改节奏：选 Blackout/Diagnostics 的 Characters Per Second 和 Message Gap Seconds。建议短片段不超过默认单字间隔；超过时后字会切断上一字尾音，不叠加。

2026-10-18验证：170个运行时脚本编译通过；Unity 2022.3.62f3隔离Play Mode加载当前场景的真实开场UI，42个有效字符触发42次，最大同时声部1；24/60字每秒、8FPS掉帧、换行停顿、清除/禁用重启、音效滑条静音及独白隔离通过。Unity实际音频输出非零。未做目标平台构建。


## 工厂旧版赤狐与淡红气味（2026-10-18 最新要求）

已取消临时白狐，改为用户旧包中原 Singing NPC (4) 赤狐，世界坐标 (191.8,7.17)。恢复原图/meta、四句结构化原文与旧回退配置；复用当前 SingingNpc、InteractionController、DialogueFlow、NpcDialogueView、WorldVisualGroup 与头顶提示。旧实例只改父级，原尺寸/碰撞/声源配置保留，不导入旧脚本或覆盖机关剧情。固定 ScentPath/ScentPoint 的 RGB 和创建默认统一淡红 #F2A3A3，透明度和嗅觉规则保留。接线、原文和验证见 [工厂原版 NPC](FactoryGuideNpc.md) 与 [气味标记](ScentMarkers.md)。

第三关狐狸回访删句与雪洞仅首次成功坠落前播放 CG 的实现保持；后续通过原传送提交、计数和对应字幕。


### 好结局最终画面保留（2026-10-18最新用户要求）

HE完整CG人物显现后，`GoodEndingCgSequence.EndSequence(true)`交回原`EndingView`而保留原图与未缩放呼吸；`ShowResult`把原“你好世界”放在上方、原“返回标题”放在下方，并仅在有效HE CG时暂时透出菜单黑罩。返回Button与原EndingBattle.ReturnToTitle监听保持；其他菜单、取消、新演出和禁用恢复UI并清理实例。没有新增运行时组件、场景或Inspector必填引用；BE、无CG回退、剧情顺序和玩法/存档/音频保持。详见[好结局CG](GoodEndingCG.md)的最新最终画面章节。

## 第三关 PSD 四格、落地对白与告别音乐（2026-10-18最新要求）

`Level03FallComicSequence` 保留原组件/meta GUID；四个同画布 Texture2D 在同一80%安全区整页矩形上叠加，原白纸底仅面板模式启用。上右踩裂冰面→跨格人物坠落→下右惊叫→下左落地，0/1.6/3.4/5.2秒揭示，单格淡入.35秒、最终整页停留2.2秒、整页淡出.4秒；不重绘、移镜头或剪断身体。缺格/尺寸不符时回退完整 `_page`。只读原 Story.FallCount 决定首次画面；重复坠落仍接受原过渡，直接正常完成以继续提交。OnStarted冰裂一次，Clear/源失效/禁用取消且代次阻止旧协程继续；不自行传送或改暂停。Inspector与资源见 [Level03FallComic.md](Level03FallComic.md)。

`Level03FoxStory` 在真实 Commit 之后为2+次落地登记一次待播，等待原揭幕结束和健康游玩状态.15秒，再经原 DialogueFlow 展示全括号内心独白；第四次起重复第三段。临时DialogueTrigger无SaveIdentity、碰撞禁用；完成/取消/禁用/死亡/读档或PositionRevision变化清理。原七个持久剧情记录继续负责次数，不以临时对白是否看完改写次数，不从读档补播；没有第二套UI或暂停。

告别音乐另用原DialogueTrigger+SaveIdentity（`8328ce63a81b4d81b46c7022d99ef65a`），由最后叫住的实际会话开始且听觉有效时MarkCompleted，取消仍保留。旧档LastWarning已完成时等待恢复稳定后补记。`RoomMusicBinding` 新增可选 `_storyMusicStarted/_storyMusicCue` 和 `_transferContinuousCue`：前者在原听觉/解锁门控后、感官变体前选曲，后者只允许明确同曲在原检查点过渡期间继续。第三关地上保留告别前 `_smellCue`，告别后新循环Cue优先；第四关工厂normal用同Cue。进入/离开过渡只更新原 MusicManager 同ID暂停许可，不重头；普通用户暂停仍暂停。没有新增MonoBehaviour、AudioSource、全局音乐状态或存档格式。

```mermaid
classDiagram
CheckpointTransferSequence <|-- Level03FallComicSequence
ICheckpointTransferStory <|.. Level03FoxStory
PlayerRespawn --> Level03FallComicSequence : 首次画面与原过渡契约
Level03FallComicSequence --> Level03FoxStory : 读取FallCount
PlayerRespawn --> Level03FoxStory : 成功OnCommitted
Level03FoxStory --> DialogueFlow : 揭幕后本次内心独白
Level03FoxStory --> DialogueTrigger : 临时对白令牌与持久音乐记录
GameSaveController --> DialogueTrigger : 只保存有SaveIdentity的记录
GameplayAudioDirector --> RoomMusicBinding
RoomMusicBinding --> DialogueTrigger : 音乐阶段只读
GameplayAudioDirector --> MusicManager : 原同ID曲目连续播放
```

新PSD逐格CG底层已有133项隔离Play通过；追加专项实际验证首次门槛、第二/三次揭幕后原框括号对白及告别至第四关完整CG/落地连续音乐。修正测试听觉初始条件后61项通过；独白16:9/4:3完整文字与margin恢复、狐狸逐句单次笑声及等待/结束/取消/听觉/禁用清理另有97项通过、0错误。保留同期Inspector文案字段并完成Player/Editor两套编译。测试在隔离副本进行，未执行完整通关、跨进程存档菜单或目标平台构建。


### 狐狸整段单次语音与独白避让（2026-10-18）

NpcDialogueAudioFeedback仍只读原DialogueFlow的LineRevision/当前说话者并通过SfxManager播放；第三关狐狸配置清空speakingLoopCue与lineCues，只在conversationStartCue使用非循环FOX_DIALOGUE_LAUGH_ONCE，每段会话首次狐狸发言播一次，后续句子和听觉刷新均不重播。反馈脚本移除旧PlayLoop分支；保留旧speakingLoopCue字段作为一次会话引子的序列化兼容回退。复用原clip，不新建运行时类或声源。原语音owner在主角行、会话结束/取消、关听觉和禁用时清理；等待同一句不会重新请求。章节BGM在独立MusicManager中继续原配置循环。NpcDialogueView仅对monologue临时保存/增加正文左margin，根据主角Image真实绘制矩形避免4:3遮字；普通会话、Hide/Disable恢复原margin，字体和序列化布局不变。


## 字幕管理编辑器工具（2026-10-18）

已实现 `SubtitleManagerWindow`（搜索、编辑、定位、Undo、场景载入/保存）与 `SubtitleCatalog`（原字段索引、分类、CSV、备份）。两者位于 `Assets/Scripts/UI/Editor`，只依赖 UnityEditor，不参与运行时播放，不需要场景挂载。原 ScreenTextPresenter / DialogueFlow / CG / NPC / EndingView 继续负责实际播放，操作和类图见 [SubtitleManager.md](SubtitleManager.md)。

```mermaid
classDiagram
SubtitleManagerWindow --> SubtitleCatalog : 查询字幕
SubtitleManagerWindow --> SerializedObject : 编辑原字段
SubtitleCatalog --> MonoBehaviour : 只读索引
SubtitleManagerWindow --> EditorSceneManager : 追加载入与保存
```


### 正确红色路径任意阶段触发（2026-10-18最新要求）

原Level03FoxStory的Update只读原ScentMarker最近点与原感官，不再用FallCount或FoxFinalDialogue限制。嗅觉有效且距路径≤.35后请求原ScentClue区域独白，完整结束并保持在路径/听觉有效时请求原狐狸警告；额外位移和狐狸声场8格距离不再作为此剧情条件。两阶段各有本次访问锁，取消需离开.45后重入；位置版本变化重置访问，死亡/传送/读档/暂停不启动。LastWarning原完成记录防止重复刷屏，BGM仍由原ConversationStarted标记；无新增类、碰撞、全局状态或存档字段。旧距离字段隐藏兼容，完整职责/Inspector/验证见Level03FoxStory.md。


本次隔离Play：整段单次语音45项、正确路径任意阶段触发163项，全部通过且0运行错误；后者覆盖原Motor从路径近/中/远端真实走入、取消重试、听觉/嗅觉门控及实际死亡。Player与EditorRuntime编译均通过。未保存主场景、未写正式存档或PlayerPrefs，未做完整通关/构建；中段首轮测试入口碰撞准备问题修正后重测通过，运行时实现保持。


### 第四章新 PSD 原画替换（2026-10-18）

工厂入口的九个 RawImage 改为用户《未命名作品(14/15).psd》原生 2101×3162 合成的分格。沿用 Chapter04EntranceComicSequence 生命周期、12/19秒时序、原正确出口和 FactoryArrivalStory 接线；无新增运行时类。两处跨界气泡由导出 PNG 自带透明延伸保留完整，最终重组逐像素一致。Page Size=2101×3162、Gap=70；纹理 GUID 不变，各平台 Max Size=4096，原压缩/非可读保持，使用 Trilinear/Mipmap 抗缩小锯齿。源PSD副本、导出器和坐标清单位于 Tools/Art/Chapter04EntranceComic，详见 Docs/Chapter04EntranceComic.md。

## 坏结局 CG 宽屏表现（2026-10-18）

`BadEndingCgSequence` 的可选宽屏分支由原画中央与两张扩绘侧翼组成，保留原人物、雨丝、时序和 EndingView 生命周期。`BadEndingLandscapeGraphic` 是运行时创建的被动 UGUI 图元，只生成 192 源像素的边缘透明度过渡；没有独立协程、输入、暂停或跨场景引用。Prefab 只增加两个可选宽图字段，任一未配置时回退原安全区构图。16:9/21:9 完整演出、原图/人物、结束复位与取消/禁用/销毁/回退均在隔离 GPU Play 验收；详见 Docs/BadEndingCG.md 的最终报告。


## 玩家五血与无伤恢复（2026-10-18）

`PlayerHealthRecovery -> Health.TryHeal`（五秒首滴、每秒后续）；`Health -> PlayerHealthPresenter -> Image[5] + LowHealthVignetteGraphic`（只读表现）。恢复组件挂原玩家，UGUI挂原50_UI根，正式和结局两场景均已配置；不新增全局管理器、伤害或死亡流程。生命周期、暂停/死亡边界与Inspector参数见[PlayerHealth.md](PlayerHealth.md)。


## 工厂入场后的配乐切换（2026-10-18）

原GameplayAudioDirector.RoomMusicBinding增加可选arrivalSequence/arrivalTransferCue，仅在原检查点提交后的揭幕阶段延续CG曲；IsTransitioning结束后回到正常Factory Rain。没有新增音源或流程控制器，素材与原MP3逐字节一致；原TryTransfer完整演出及听觉/循环已在隔离Play验证，见[FactoryArrivalMusic.md](FactoryArrivalMusic.md)。

### 第四关漫画雨声提前（2026-10-18）

现有 `Chapter04EntranceComicSequence` 通过原 `SfxManager` 播放 `RAIN_VEIL_LOOP`，从第一格开始至原传送 `Clear`；依赖玩家 `SenseController`，关闭听觉停声，恢复后续播。漫画声部以序列自身为 owner，临时忽略转场 ListenerPause；揭幕后 Clear 停止，再由原 Director 的房间雨声接手。取消、禁用与失败清理请求和 owner，无新增类或全局管理器，不改变 BGM、传送提交、剧情或存档；Inspector 和生命周期见 `Docs/Chapter04EntranceComic.md`。


## 坏结局整曲循环与提前返回（2026-10-18）

原 EndingView 在原四段叙述完成后向原 EndingAudioDirector 发出 owner 单次请求，BAD_END_CG 使用用户原声、非循环；Director 提供只读实际进度/播放状态给 BadEndingCgSequence.PlayLoop，19秒昼夜与环境视差重复到音源自然结束，随后1秒淡出进入原结果页。音乐静音不影响完成判断。View 复用原返回按钮，先 CancelEndingPresentation 释放所属音源/图层，再交 EndingBattle.ReturnToTitle 恢复状态及切场景；禁用/取消复用清理。没有新增运行时类或音源、没有改变 MusicManager、HE、结局战斗、存档或全局设置。Scene 仅增加 View→Director 引用与 BAD_END_CG 配置；Prefab 增加夜转昼7秒。职责、依赖、回退及实测范围见 [BadEndingCG.md](BadEndingCG.md)。


## 星野黑场配乐与标题原声卡点（2026-10-18）

原 EndingEntrance 首个 CharacterRevealed 通过原 GameplayAudioDirector owner 请求 BGM06，并同步启动原 MusicManager；两句排污/黑海原文完整后交接一次性 cue/sample/rate/DSP 值。原 EndingAudioDirector 仅在指定 EndingScene Intro 消费快照，经 MusicManager.ResumeAtSample 接续；普通 Play、HE/BE 和玩法门控保持原样。无跨场景对象引用或新增音源。

原 EndingView 用两个独立 cue 播放用户原鼓点；SfxManager.TryGetPlaybackTime 只读指定owner的timeSamples，ScreenTextPresenter.ShowAudioTimed仅该消息使用此时钟，不改默认配置或全局暂停。“星/野”在第二原声4.525/5.405秒分步显示同一原Sprite，原Image参数在完成/取消后恢复。依赖、生命周期、Inspector、取消/缺失回退和实测边界见[StarNightOpeningTiming.md](StarNightOpeningTiming.md)。


## 第二关守卫引导对白叫声（2026-10-19）

新增 `Level02/Level02SnowOwlDialogueAudioFeedback` 只挂原守卫引导Trigger，不改变原DialogueFlow暂停或噪声玩法。Flow增加只读ConversationRegion，反馈组件读取原IsReading、精确Trigger及SenseController，通过已有SfxManager以自身owner播放现有雪鸮原声的专用非循环cue，完整一声+.2秒再次播放。只有此声部忽略Listener暂停；听觉关、取消、结束和禁用清owner，OnEnable/OnDisable成对订阅/退订，没有全局状态、存档字段或新增音源池。配置、生命周期和原故障原因见[HearingNoise.md](HearingNoise.md)。

```mermaid
classDiagram
DialogueFlow --> DialogueTrigger : ConversationRegion只读
Level02SnowOwlDialogueAudioFeedback --> DialogueFlow : IsReading与原Trigger
Level02SnowOwlDialogueAudioFeedback --> SenseController : 只读听觉并退订
Level02SnowOwlDialogueAudioFeedback --> SfxManager : 自身owner单声重复
SfxManager --> SfxLibrary : L02_OWL_GUIDE_CALL
HearingNoiseLoad --> HearingNoisePresenter : 原游玩噪声保持
```

本次隔离GPU Play：71项PASS、0运行错误，观察到16次原叫声、两段狐狸会话各一次笑声。包含真实AudioSource.timeSamples在Time.timeScale=0/AudioListener.pause=true下推进、自然打字结束等待按键仍重复、听觉开关、音效滑条/静音、取消/禁用/其他区域隔离及正常完成。8.43秒实际Listener混音峰值0.629，无丢失音频帧；音量设置已还原、未保存场景或存档。专项测试为音效省略原镜头巡看并隔离AI/伤害，不代表完整关卡通关或重新构建发布包；原镜头/AI/机关文件未改。


### 第一至第二关CG寒风呼啸响度（2026-10-19）

原Level02SnowEntranceSequence/临时AudioSource生命周期保持；仅原9180202601绑定专用L02_SNOW_CG_WIND_LOOP（复用原风雪循环、cue1、localGain1），桌面约+12.2dB、手机沿原校准钳位约+6.2dB。原全局WORLD_WIND_LOOP/SNOW_AIR_LOOP及原素材不改，音效滑条/静音、1.6秒入风、最终揭幕退风和Clear清理继续沿用。无新类/音源池/暂停逻辑，详见[Level02SnowEntrance.md](Level02SnowEntrance.md)。


### 第三关连续吟唱与顶部浅金字幕（2026-10-19）

Level03FoxChant以原GameplayAudioDirector owner申请L03_FOX_CHANT_BGM，使用原142.82秒雪地吟唱并循环。地表Playing时不按距离交接，四句字幕循环；普通字幕/会话/暂停只让位文字，原音乐门控继续工作。离开地表/死亡/禁用/告别才成对释放。Level03FoxStory.DepartureMusicStarted只读既有令牌，无新状态或存档；HearingPresenter.SetSourceAudioSuppressed只抑制同源空间音频呈现，保留真实声场/方向线/AI。首次会话不再永久关闭地表吟唱，原笑声每会话一次、地下及告别跨工厂配乐保持。专用TMP恢复#DBD19C、无描边、顶部72%，详见[Chapter03Entrance.md](Chapter03Entrance.md)。


### 狐狸离场至工厂CG配乐（2026-10-19）

原Chapter04EntranceComicSequence只在已接受真出口的OnStarted向唯一GameplayAudioDirector申请告别音乐owner，优先级40/听觉门控/过渡暂停可播；同曲不重头，正常保留到揭幕后Clear，失败/取消/禁用成对释放。解决未触发告别也可进CG的配乐缺口，不新增对白/音乐存档记录或管理器。工厂房间恢复Factory Rain及原arrival接线；原Level03FoxStory告别令牌、吟唱循环、地下曲及其他关卡规则保持。职责与Inspector见[FactoryArrivalMusic.md](FactoryArrivalMusic.md)。


### 工厂单owner天气声音与旧细雨恢复（2026-10-19）

WeatherAudioFeedback新增可选Additional Checkpoints并使用主点/子节点及明确额外点/子节点匹配，覆盖原实际入口363961002与1973909053。工厂Director固定ambient清空，游玩由Weather唯一owner管理真实雨/雪/星，普通门控/清理保持；漫画owner仍只活到原揭幕Clear。RAIN_VEIL_LOOP恢复早期Imported原细雨与原cue1，其余音效库、FactoryRain/Angel原曲和狐狸CG衔接不改。没有新增类、音源或存档字段，Inspector/来源及边界见[FactoryArrivalMusic.md](FactoryArrivalMusic.md)。


本轮同时补回原漫画880318040001缺失的Sfx554293389/Senses817159307引用；原UpdateRain先前因两引用为0不工作。Weather在IsTransitioning期间明确StopOwner，直到原漫画Clear/揭幕结束才接管。只补现有字段，不新增组件；狐狸CG音乐字段及原图/时长保持。


### 工厂入场原地八字与本次原曲确认（2026-10-19）

原FactoryArrivalStory新增Show Title At Arrival=true，三句原对白完整结束后无需额外进入主厂区Rect即可显示原76号金字；false保留旧区域模式。再次真实source入场且completion已完成只排标题不复读对白，普通Restore/重生不补入场；原pause/会话让位/死亡清理和DontSave Canvas保持。无新类/存档/暂停所有权，用户本次FactoryRain原件已重新SHA核同，实际原CG揭幕后仍切该曲。职责、Inspector和最新时序见[Chapter04EntranceComic.md](Chapter04EntranceComic.md)。


最终截图复核同时清理标题独立Material的_OutlinePixels=0；得意体当前是自定义像素描边shader，只清TMP _OutlineWidth不会去掉5.5px黑边。本改动仅FactoryArrivalStory创建的DontSave材质，不改共享字体/Shader/其它文字；原76号/金色/时序不变。已追加实际画面专项验证。


## 2026-10-19 最新要求：鼓声与 BGM 并播，恢复原字幕与整图标题

本节取代本文件和此前文档的“原声卡点 / 字幕与音效同长 / 星野拆字卡末尾鼓点”规则。两段诗及原两份鼓声不删改；BGM06 继续从工厂离场首字开始，原跨场采样交接保持。EndingView.Introduction 恢复原 Say 的普通 ScreenTextPresenter：12字/秒、停留3秒、淡出0.8秒、手动换行和句间间隔0.8秒；不调用 ShowAudioTimed，不读取鼓声采样，不等待音效结束。两段诗完整结束后原章节图整图1.2秒渐入、2秒停留、0.6秒渐出，之后原黑幕1秒揭开及原玩法提示；原图、引号、字号、排版与剧情不改。

原两段音效通过 SayIntroduction 订阅对应实际 MessageBegan 各一次，响后立即解除订阅；使用原 SfxManager、View owner、ignoreListenerPause=true，原声自然结束。没有新增运行组件/AudioSource/管理器，没有改音乐 MixGain、音量滑条或全局时间。两条专用 cue 的 volume 从1分别调为0.25/0.15，保留原 Clip/GUID/片段/优先级；只平衡这两份原素材，让音乐持续可闻，不改变其他音效。音乐与音效仍分别遵循用户原滑条，用户主动静音不被覆盖。

CancelEndingPresentation、禁用和销毁均取消本次起句订阅并停止 View owner；代次检查保留，取消后不启动下一段或标题。无音效库/Clip 时诗句仍按原时间自然完成，标题不依赖音效可用性。ScreenTextPresenter.ShowAudioTimed 公共接口暂留作兼容而不再用于本开场；SfxManager.TryGetPlaybackTime 保留供第二关猫头鹰防叠音及其他既有调用。坏结局按整曲播放与昼夜循环、工厂入口、原感官/弹幕/死亡选择/存档不改。

当前候选验证输出：output/StarNightMix_20261019；实际运行结果另附报告，不沿用旧卡点测试作为本版证据。


## 坏结局黑场正文配乐补齐（2026-10-19最新反馈）

本节取代此前“夜海四段文字静默、CG才起播”的规则。截图“奔腾的泰晤士河水无悲痛的祷告着。”是原_partialDescription第三段；缺BGM源于旧起播点，不是原音轨丢失。现在第一段“你迷失在布满夜色的海洋”真实MessageBegan时由原EndingView owner申请BAD_END_CG一次，四段正文及CG保持同一首用户《坏结局.mp3》连续播放、不重头。原.birth保留感官段/选择/EmptyWalk不提前申请，原文字速度/时长/顺序不改。只修改现有View及Director说明，原曲、.45音量、MusicManager、场景接线、滑条、判定和存档保持。

View新增一个起句订阅与本演出是否成功申请音乐的bool；实际起句立即退订，取消/禁用/销毁经CancelGoodEndingCg对称清理并StopBadEndingCgMusic(this)。CG不重复申请已有歌曲；视觉委托使用“当前曲目进度减去CG开始时进度”，让原1秒淡入和昼夜动画从0开始，音轨自身不跳转，真实曲终后仍原1秒收束。配置缺失才有限回退，曾成功起播而已曲终不能误播14秒回退或重播原曲。没有新增类、AudioSource、全局状态、Inspector接线或音乐设置。

本轮实际证据在output/BadEndingNarrativeMusic_20261019。旧“CG才响”测试作历史，不能用作本次黑场配乐修复证据。星野开场v08并播/正常字幕、原HE演出与其他关卡保持。


## 坏结局首句配乐与单向循环山景（2026-10-19最新用户要求）

本节替代旧轻微往返/原构图限制，也替代此前只在夜海四段首句起播的规则。BAD_END_CG从整个坏结局文字演出的第一条非空实际MessageBegan起播：有保留感官出生片段时从它的首句起，没有则从“你迷失在布满夜色的海洋”起。原文/速度/停留不改，同owner连续进CG、不重头、真实曲终收束；选择/EmptyWalk/淡黑等待不提前，HE保持。起句订阅和取消生命周期继续原View实现，没有第二音频管理器。

山景改为放大且恒定水平向左移动的无限循环，原画不重新生成。原BadEndingLandscapeGraphic负责有界镜像周期网格采样，原BadEndingCgSequence只提供当前原CG时钟、放大与速度；原中心与宽图翼在同一格同步、保留羽化衔接，不逐帧生成对象或无限累积副本。人物仍固定，雨与昼夜保持原时间、返回按钮仍可用。具体最终Inspector参数及跨周期画面验证见本轮output/BadEndingMountainLoop_20261019实际报告；没有改机关、结局判定、存档或其他关卡。


本轮最终山景参数：Landscape Scale=1.32，Far Velocity=(-148,0)、Near Velocity=(-222,0)原构图单位/秒；中心与宽图共用每格8078.4×2692.8源构图尺寸（16:9），固定4个Graphic、当前水平模式最多2个可见格，无新增GameObject池或贴图。近景横向回收约18.19/54.58/90.97秒，远景约27.29/81.88/136.46秒；Y偏移为0，不产生上下倒置的山或树，原画/GUID不改。属性只读输出Offset/TileSize/回收计数用于专项验收，原曲终/雨/人物与返回生命周期保持。


## 标题宽屏与安全区（2026-10-19）

新增UI/TitleMenuSafeArea是纯布局组件，独立于SaveMenuController的菜单意图、CreditsPanel的名单状态；只挂Start Scene现有四标题按钮共同Panel。读取Screen.safeArea，缓存原锚点/比例，安全区溢出才整体平移，必要时整体等比缩小；OnEnable及屏幕/容器几何变化刷新，OnDisable还原，不新增流程、全局状态、事件系统或存档字段。Inspector四Rect引用+16参考像素边距。标题CanvasScaler改Expand以完整适配原1920×1080参考构图，16:9不变，超宽屏不裁底部；其他场景画布不变。

```mermaid
flowchart LR
  Screen[Screen.safeArea / 屏幕尺寸] --> Fit[TitleMenuSafeArea 纯布局]
  Expand[标题 CanvasScaler Expand] --> Fit
  Fit --> Buttons[四枚原手绘按钮 RectTransform]
  Buttons --> Menu[原 SaveMenuController 事件]
  Credits[原 CreditsPanel] --> Own[名单自己的安全区布局]
```

类职责、生命周期、Inspector和测试范围详见Docs/TitleCredits.md的手机超宽屏章节；实际验证在output/MobileTitleFit_20261019，不把模拟缺口称为真机测试。


## 2026-10-19：开场恢复配乐与局部混音

沿用GameplayAudioDirector、MusicManager、SfxManager、SenseUnlockAudioFeedback和Level01VisionCgSequence，不新增音频管理器或AudioSource。Director读原四符号时序/实际Attempts，把音乐owner80/90/100和心跳请求交回原管理器；MusicManager的PresentationGain/RoomGain默认1，只在原用户滑条与手机校准后相乘，原MixGain对白压低、交叉淡化和采样续播保持。GameScenes未解锁听觉gain.25，真正解锁约.8秒到1，没有失真或滤波；第二房循环BGM的RoomGain.38、工厂基础主题1.18，演出owner及离房回1。SenseUnlock短音与音乐owner清理分开，可编辑CG分支补回旧分支已有的同曲请求。

SingingNpc的KeepSongDuringConversation默认false，仅四雪人true；HearingPresenter按真实DialogueFlow当前NPC/原Sound.SourceId/Pause状态放行一个现有声部，结束/取消/禁用撤销，不改变声场方向、距离或世界模拟。SfxManager.SetLoopGain只作用匹配owner已有循环，Voice重用归1；Weather及本关入口漫画RainGain.65，原音库/素材和其它天气不改。Inspector与生命周期详见Docs/OpeningIntegration.md、SenseAcquireAudio.md、HearingNoise.md、FactoryArrivalMusic.md；实际Play录音证据在output/OpeningSoundRestore_20261019，声明控制夹具边界。


## 工厂管束改为纯装饰（2026-10-19最新用户要求）

本节覆盖此前将雨关管束定义为实体掩体的说明。地图仍是玩家所称第四关、工程层级中的L05雨雪双板区域；管束只承担墙边美术和接地阴影。既有25个根统一等比(.7,.7,1)、只取0/90度朝向；当前场景保留44个SpriteRenderer，16/17/18号原本已是空根，保留而不重建原画。原图子层10度校正、材质、Sprite/GUID及WorldVisualGroup全部原引用不变。

移除管束自己的25个BoxCollider2D、25个WallOutline及对应组件引用，根Layer由VisionBlocker改Default；4个单束Prefab和1个完整布局Prefab同步变为无碰撞装饰。此项是场景/Prefab数据编辑，没有新增MonoBehaviour、事件、Update、运行时依赖或生命周期。显隐仍由原WorldVisualGroup读取视觉状态，实体阻挡/接触金线/弹丸命中只由既有地图墙与机关承担；不能给管束恢复碰撞或重跑历史PipeCoverTools.AddSolid。

Scene窄改范围为25根GameObject、25根Transform及50个删除组件，共100个原块；全部Renderer、公共Tilemap/Composite、门/双压板/箱子/终端/蓄力/音频/存档块保持。过去拆除的31格共享碰撞墙洞原样保留，不新增挡路、不接管弹幕或推箱规则。静态YAML/引用/保守包络核查已完成；真实材质画面和原生Physics2D检查仍待集成负责人补录，不能把静态PASS称为完整Play或通关验收。Inspector与编辑范围详见[RainPipeDecoration.md](RainPipeDecoration.md)，候选及证据位于工作区output/FactoryPipesDecorative_20261019。


## 低血可见预览与主场景补线（2026-10-19）

正式生命职责仍为 Health → PlayerHealthRecovery / PlayerHealthPresenter → LowHealthVignetteGraphic 与5个Image。主场景原 Health/Presenter 空接线已修复，增加原回血组件；完整HUD复用PlayerHealthHUD.prefab，不新增生命管理器。两档强度为0.24/0.64，暂停演出沿用原隐藏条件。

独立 HealthFeedbackPreviewController 只挂预览场景，按钮调用正式 Health API，默认禁用该场景自己的Recovery以便1血红边持续可见，点击回血再启用真实5秒恢复。Editor HealthFeedbackPreviewBuilder 读取正式场景并复制HUD/参数/引用，以真实工厂截图作背景，不改正式场景或构建列表；Editor PlayerHealthWiringRepair 只通过Undo修复当前已加载原玩家接线，便于后续检查，不在运行包中。预览无存档、剧情、关卡流程依赖。Inspector、生命周期和实际验收范围见Docs/PlayerHealth.md。


## 2026-10-19：真实挣脱成功事件的独立飞行曲

本节覆盖主场景上一节owner80等待四符号的起播时点。没有新增MonoBehaviour：原GameplayAudioDirector只读原OpeningSequenceState的Attempts>=4与Ascending/Returning/Settled，将一次成功飞行翻译为原MusicManager的owner80请求；第四次Breaking仍只有原心跳。Inspector仅GameScenes906990373填Opening Flight Music Cue=BGM_L01_OPEN_FLIGHT，其它场景为空继续旧行为。用户指定Level_1_Open.mp3原样进入Assets/Audio/OpeningFlight20261019，MusicLibrary仅追加非循环cue，不改标题/拾取/CG/其它关卡。

生命周期沿用原请求标志：飞行状态持续不重复申请，用户暂停由原Listener保持采样，进入Playing/取消/死亡/禁用释放。自身飞行背景与原轻心跳共存，其它优先owner仍让位；原.14/.32、未解锁听觉gain.25及90/100演出不变。没有跨场对象引用、输入代理、独立计时器、滤镜或音源；整曲52.8秒自然结束后不重播。来源hash、Inspector、生命周期和验证边界详见Docs/OpeningIntegration.md的后续更正节。候选静态通过不代表Unity实测。


### 2026-10-19：开场后CG的淡化收束

Level01CgLayout仍是预览与游戏共用的纯画面计算；仅未配置FadeOut的PanelsRight后接PanDown时，将末尾.3秒的画面Alpha平滑归零，字幕Alpha、原时间轴数据、12字/秒和总时长保持。既有左右页连续展开、雪行1.6/1.2秒、坠落.25/.4秒和工厂.4/.45秒淡化保持，不叠第二层淡化。

GoodEndingCgSequence与BadEndingCgSequence各增加窄范围FadeOutForReturn，沿现有generation使旧协程失效，并用Time.unscaledDeltaTime淡出当前CG，最多.8秒。原自然完成路径不改。EndingView只拥有一次返回协程和防重入，返回中拒绝旧ShowResult重建界面，完成后仍经原CancelEndingPresentation与EndingBattle.ReturnToTitle；取消/禁用成对清理等待与按钮状态。没有新增MonoBehaviour、音源、菜单或场景引用。

隔离Play证据：output/CgFadeAudit_20261019/Play01，75项检查、0运行时错误，原时间轴/字幕时序、原生UGUI画面、HE/BE未缩放淡出、取消/禁用/重复点击均通过；实际坏结局四段原文后由原按钮返回Start Scene一次。是表现专项夹具，不代表完整战斗/完整通关或Android真机验收。


### 2026-10-19：感官数字键与ZXCV

沿用原PlayerInputReader → PlayerInputFrame.ToggleSenses → PlayerController.TryToggleSense → SenseController.TryToggle链路。PlayerInputReader.GetAlternateSenseKey只读现有Inspector主键，将Alpha1～4映射Z/X/C/V；ReadFrame各感官用一次OR合并并写同一位，因此同帧数字与别名不会双切。未添加输入轴、另一个输入系统或持久化格式。四个序列化主键保持原样，实际3/C嗅觉、4/V触觉；结局_allowSenseSwitching=false保持。

SenseToggleButton仍只适配现有按钮。它在现有Button下首次需要时创建Desktop Key Hint/Fill/Key，24×24参考尺寸、右下内缩2、TMP18；文字从同一InputReader映射读取。三个Graphic均不接收射线，原Button仍负责悬停、点击及状态图。四枚提示共4个可见字符，无新增长说明。Android/iOS编译路径不创建，桌面按平台显示；随Button隐藏，禁用不重复建框，销毁仅清自身生成节点。缓存Player/Input与文字，无逐帧场景查找。没有新增MonoBehaviour或Inspector必填引用；旧场景原接线直接生效。

只在UNITY_EDITOR保留私有焦点/KeyDown探针，SubsystemRegistration清空；Player构建不含探针。隔离Play通过真实ReadFrame/Controller/Button验证逻辑与画面，不将探针输入称为物理键盘实测；Android真机触摸须单独确认。
