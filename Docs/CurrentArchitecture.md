# 当前代码架构与类图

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
| EndingBarrage | 40_Barrage，四种参数、扇形/双拍/碎片节奏与原地气味预告 | 调弹幕无需改流程和 UI |
| EndingProjectile | Assets/Prefabs/Ending/EndingProjectile，共享材质绘制、预警和相对位移扫掠 | 普通天气弹丸依赖触觉/环境碰撞；结局按各感官伤害，避免给原类加入大量特例 |
| EndingView | 50_UI，常驻 UGUI/TMP、文案、死亡/确认/暂停/结果页面及空 CG 槽位 | 修改文字、界面、媒体不改结局判定 |

复用 ActorMotor2D、PlayerInputReader、PlayerController、Health、SenseController、DiamondVisual、ScreenTextPresenter 与 SymbolStrokeReveal。PlayerController 只新增 Allow Sense Switching（普通关卡默认 true，结局 false）。SenseUnlockPresentation 只新增 PlayReverse：从原符号完整笔画倒退到零，黑幕退出后结束，不触发 RevealWorld 或解锁觉醒；原正向拾取流程不变。

### 场景与 Inspector

- **00_Flow 结局流程 / EndingBattle**：Width/Height Diameters=26/16，Segment Seconds=60/60/60，共180秒。场地中心固定(0,0)，按实际存活时间推进，与坐标无关；暂停、死亡和演出停表。当前速度1.5、碰撞直径0.4，场地10.4×6.4。玩家物理尺寸不改，结局菱形提亮、轮廓宽0.035。Hit Protection=0.7，Retry Protection=1.5，Spawn Grace=1.2，Required Continues=5；Opening Background 读取原开场材质颜色。
- **30_Arena 固定生存场地**：四边实体与四条参考线。00_Flow/Boundaries按左、右、下、上接线，进入Play时按宽高同步；镜头适配屏幕宽高比，完整显示场地，不跟随玩家。移除旧四段长通路与阶段起点。
- **40_Barrage / EndingBarrage**：Patterns 顺序为视觉、听觉、触觉、嗅觉；每种可配间隔、速度倍率、尺寸倍率、碰撞比例、预警、颜色和Warning Clip。听觉已接原0.28秒BULLET_PREVIEW_TICK，两拍都发声、左右声像交替、增益上限0.35并受音效设置控制。弹丸上限240、气味上限10；尺寸/速度随机±4%，节奏不随机。
- 视觉：基准1.25秒/扇、0.6倍速度、0.42D尺寸、0.68碰撞比例、0.72秒预告；两个上方固定光源交替，100度扇形按12秒周期扫角22度。每阶段射线数9/11/13，扇内留一条随方向变化的缺口。
- 听觉：基准5.4秒/组、两拍相隔0.72秒，0.72倍速度、0.42D、0.68碰撞比例、0.9秒预告；真正从左右侧边交替横穿，组内共享缺口，下组改变高度；与视觉没有公共安全走廊。
- 触觉：基准3.2秒、0.32倍速度、1.12D、0.64碰撞比例、1.05秒预告；上下交错斜穿三条路线，第一阶段每轮一块，后两阶段两块。
- 嗅觉：基准0.8秒尝试采样，采样即显示原地淡迹，2秒历史延迟+0.85秒预告后危险3.4秒；1.65D、0.78碰撞比例。移动约0.75D或停留0.9秒允许下次记录，因此站定也积累危险；它与后续扇形/声波一起影响玩家折返路线。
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


### 音频库与实际播放口补齐（2026-10-15）

- 仍使用原 MusicManager / SfxManager，分别读取两个库，无新框架或插件。GameplayAudioDirector 新增按 owner/优先级的临时音乐请求，死亡清理，离开事件恢复房间曲；死亡仅播放一次短碎裂，不续播背景音乐。
- AudioCueEndpoint 位于 Assets/Scripts/Audio，是 UnityEvent/动画事件可调用的 Play/Stop 接口。主场景 Presentation Audio/Audio Event Slots 下的备用/未定位项均已填库ID；不会自动猜测剧情。未定位项并不等于已完成玩法触发。
- PlayerFootstepAudio 挂 Player，依赖实际刚体位移、ActorMotor2D、Health、SenseController、PlayerRespawn、SfxManager，过滤顶墙/传送/重生，普通与雪地按检查点，台阶由显式 BeginStairs/EndStairs 决定。独立于动画/移动以避免更换美术破坏声音。
- SmellPresenter 仅新增 BecameVisible 表现事件；SmellRevealAudio 挂 Player，订阅真实气味粒子从无到有，首次呼气，后续节流路径显现。它不创建气味或规则。
- WatcherActivationAudio 挂每只石天使的独立声音节点，订阅 DarknessWatcher.ActivationChanged，单发激活声走有实际 origin 的 SoundEmitter，音乐走导演请求。DarknessWatcherPresenter 新增库编号选择，以库Volume控制两种循环，原直接Clip兼容保留。
- WeatherAudioFeedback 挂 Presentation Audio/Weather Audio，读取第五关 PressurePlateWeather.CurrentWeather 与当前检查点，不改变天气。ProjectileEmissionAudio 同父节点，监听 AmbientProjectileEmitter 的真实成功发射事件，近距离且可以听见才按整组0.8秒限流。
- EndingAudioDirector 挂 EndingScene/Presentation Audio，只读 EndingBattle 阶段/结果；分别挂Music与SFX子对象，有两个独立音乐AudioSource。死亡/结局演出允许忽略Listener暂停，含声音的CG暂压音乐；不更改感官放弃/三结局计算。
- 音频资源和逻辑均显式序列化，不做逐帧全场景搜索。新脚本事件订阅/退订成对，关闭清理owner。接线与未定位清单见 Docs/AudioCompletion.md。

```mermaid
classDiagram
GameplayAudioDirector --> MusicManager : 房间与临时音乐
AudioCueEndpoint --> GameplayAudioDirector : Play/Stop
AudioCueEndpoint --> SfxManager
PlayerFootstepAudio --> SfxManager : 实际位移
SmellPresenter --> SmellRevealAudio : BecameVisible
SmellRevealAudio --> SfxManager
DarknessWatcher --> WatcherActivationAudio : ActivationChanged
WatcherActivationAudio --> GameplayAudioDirector
WatcherActivationAudio --> SoundEmitter
WeatherAudioFeedback --> PressurePlateWeather : 只读
AmbientProjectileEmitter --> ProjectileEmissionAudio : Emitted
ProjectileEmissionAudio --> SfxManager
EndingAudioDirector --> EndingBattle : 只读
EndingAudioDirector --> MusicManager
EndingAudioDirector --> SfxManager
```

## 独立第五关星野机关（2026-10-15）

`Level05_Starfield_Prototype.unity` 按 Excel 格子、浮动文本框及截图实现，独立于 GameScenes。探索和终局在同一场景中以两个根切换，完整机关与实现取值见 [StarfieldPrototype.md](StarfieldPrototype.md)，验收记录见 `StarfieldPrototypeQA/`。

```mermaid
classDiagram
StarfieldCourse --> SenseController : 开局配置
StarfieldRegion --> PlayerCameraFollow : 分岔巡视
StarfieldRegion --> SoundEmitter : 声源触发
StarfieldRegion --> PlayerRespawn : 检查点
StarfieldRegion --> EnemyBrain : 教学启停
StarfieldRegion --> StarfieldWeatherEmitter : 无伤预演
StarfieldIceMemory --> Tilemap : 支撑与淡出
StarfieldIceMemory --> Health : 坠落
StarfieldOneWayGate --> PlayerController : 方向许可
StarfieldFinalGate --> StarfieldOneWayGate : 支路完成
StarfieldShadowTarget ..|> IChaseTarget
EnemyBrain --> StarfieldShadowTarget : 发现与最后位置搜索
StarfieldWeatherEmitter --> AmbientProjectile : 天气碰撞
StarfieldFinalEntrance --> EndingBattle : 同场景激活终局
StarfieldFinalWaves --> EndingBattle : 只读阶段与保留感官
StarfieldFinalWaves --> EndingProjectile : 10、20、30秒波次
StarfieldHoming --> EndingProjectile : 限时转向
StarfieldFinalEnemy --> Rigidbody2D : 追踪与注视停步
StarfieldMechanismVisual --> PlayerRespawn : 检查点图片
StarfieldPreparation --> EndingBattle : 准备期提示
```

运行时新增组件位于 `Assets/Scripts/Starfield`。四感官、移动、重生、伤害和嗅觉渲染继续复用原组件。终局在独立场景中的 EndingBattle 实例保持 60+60+60 秒；禁用该实例的默认 EndingBarrage 更新，用 StarfieldFinalWaves 发射，死亡/放弃/三结局仍由原 EndingBattle 管理。Health.ProtectFor 和 EndingProjectile.Steer 是小型共用接口；EndingBattle 准备时间默认 0，仅新场景设为 7/3 秒。

机关生成、外观接线与验收工具仅允许隔离批处理工程运行，不在正式编辑器切换或保存当前场景。交付的独立场景直接打开 Play，无需运行生成工具。原 `StarfieldPlayProbe` 是上一版基线测试，本版使用 `StarfieldMechanismProbe` 与 `StarfieldEndingBranchProbe`。



## 冰台小游戏接入（2026-10-15）

独立第五关的两处冰台分别进入附件 Valdi Shadows 的第三关“绕行的代价”和第五关“同行的影子”。第三关通往箱区，第五关完成打开左路单向门；取消或失败不提交完成。旧渐隐冰台组件已停用，地图冰面改为小游戏区域的阻挡外观。小游戏期间暂停探索、隐藏 HUD，返回恢复生命、感官和检查点；180 秒三阶段终局保持原配置。实现、入口、资源来源和验证边界见 [StarfieldIceChallenges.md](StarfieldIceChallenges.md)。此说明替代上文旧冰台玩法。

## 放弃按钮四帧动画（2026-10-15）

EndingView.Awake 在原 `_abandon` Button 上自动添加 EndingAbandonAnimation，独立负责表现，不读取或修改战斗状态。所有使用 EndingView 的场景共用此接入，无需手动挂载。原 Button 和点击事件不变，旧子对象隐藏，生成两个无射线拦截的 RawImage；点击区域扩展到 520×200 并下移65，覆盖图中文字，与上方继续按钮分离。Resources/EndingAbandon 下 Frame0～Frame3 为附件原始四张血迹 PNG，Label 为附件原始透明文字 PNG；第一帧已有文字，其余帧叠加 Label，不修改原图。统一原画画布比例避免抖动，默认6 FPS（约0.667秒循环）；组件 Inspector 的 Frames Per Second 可调整。OnEnable 回首帧，Update 使用 unscaledDeltaTime，死亡暂停仍播放，隐藏停止。原剧情文案和存档/放弃流程未改。

```mermaid
classDiagram
EndingView --> EndingAbandonAnimation : Awake 接入原按钮
EndingAbandonAnimation --> RawImage : 四帧与文字层
EndingAbandonAnimation --> Resources : 原始PNG
```

静态检查四帧与文字资源、原按钮事件保留；仍需 Unity Play Mode 验证编译、视觉位置、暂停循环与点击分支。未宣称完成构建验证。

放弃按钮空引用修复：原 Button.targetGraphic 指向 TMP，Selectable.image 的 Image 转换返回 null；初始化改为 GetComponent<Image>() 获取按钮本体射线区域，并先验证 Button/RectTransform/Image，再隐藏旧子对象。保持原点击事件，透明本体 Image 明确保留 raycastTarget。

### 放弃与确认点击演出（替代上文循环版，2026-10-15）

EndingView 对 `_abandon` 和 `_confirm` 调用同一 EndingAbandonAnimation.Initialize；显式初始化支持初始隐藏按钮，不依赖 Awake 次序。待机只显示原画文字，确认按钮叠加用户提供的 Confirm.png；点击后四帧血迹播放一次（默认9 FPS，约0.444秒），文字闪烁、纯视觉子层压缩回弹，不改变按钮碰撞/点击区域。第一帧原画已有放弃文字，单独文字层仅在其余帧显示。PlayClick 使用真实时间，复用 SfxManager 的 UI_TAP_01/UI_CONFIRM，忽略 AudioListener 暂停并遵循原音效音量。

EndingView.AnimateChoice 暂时锁住菜单 CanvasGroup，演出结束后调用原 ChooseAbandon/Abandon，finally 恢复交互；重复点击被 `_choicePlaying` 拦截，按钮隐藏使 VisibilityVersion 改变，取消旧演出提交。OnEnable/OnDisable 恢复文字、透明度与视觉缩放。没有新增 Update 循环，不改变战斗、存档或选择规则。无需 Inspector 手动接线。组件编译与资源引用检查之外，真实点击、声音听感及画面仍需 Play Mode 验证。

### 继续感受流彩按钮（2026-10-15）

EndingView.Awake 给原 `_continue` Button 自动添加并显式初始化 EndingContinueAnimation，独立管理两个 RawImage 的材质和按下反馈。Resources/EndingContinue/Border.png、Label.png 为附件原始分层图，合成参考图不重复叠加。FlowColor.shader 沿原笔刷透明轮廓生成彩色边缘与循环扫光，内侧低透明度；字体层按空间与真实时间变色、局部闪亮。组件 Update 传入 unscaledTime，死亡暂停仍循环；子图不拦截射线，本体透明 Image 保留原 Button 事件、扩大点击高度到120。材质实例在 OnDestroy 销毁，隐藏仅停更新。

IPointerDownHandler 仅左键且可交互时播放新合成 StarPress.wav 并轻缩视觉；原 Button.onClick 仍在有效松开后 ContinueAfterDeath，拖出松开不提交，PointerUp/Exit/Disable 恢复缩放。兼容键盘 Submit 原生语义。新铃音为48kHz、双声道、16位PCM、1.15秒，六个上升音与衰减泛音/立体声尾音，无外部录音素材。独立音源挂在常驻 Canvas 并 ignoreListenerPause，遵循 AudioPreferences.Effects，松开隐藏按钮不截断尾音；销毁组件清理音源。无需 Inspector 手动接线。

```mermaid
classDiagram
EndingView --> EndingContinueAnimation : 初始化原继续按钮
EndingContinueAnimation --> RawImage : 边框与文字
EndingContinueAnimation --> Material : FlowColor真实时间参数
EndingContinueAnimation --> AudioSource : 按下播放StarPress
EndingContinueAnimation --> AudioPreferences : 音效音量
```

### 按钮血迹常显与轻微摆动（2026-10-15）
放弃和确认默认静态显示血迹 Frame1，点击四帧结束保留 Frame3，重新打开恢复默认帧。三个按钮仅视觉子层使用真实时间做约1.2%呼吸形变、2像素左右摆动与约0.8度倾斜；按下压缩，松开短促衰减回弹。放弃/确认点击时由原四帧协程接管缩放与摆动，避免 Update 竞争；原继续松开提交、放弃延后提交、菜单防重复与音效保持现状。禁用清理按住状态并复原视觉变换，点击区域不随动。此条替代上文待机无血迹的说明。

### 动效调参面板与上方文字缩放（2026-10-15）
EndingView 的 Inspector 新增三个 ButtonMotionSettings 折叠区（Continue Motion、Abandon Motion、Confirm Motion），分别设置 Sway Distance、Sway Angle、Sway Speed、Click Distance、Click Angle。对象引用传给原表现组件，运行时调节立即生效；在非运行模式修改现有 EndingView 并保存场景即可永久保留，无需给运行时生成的组件配置。标题和说明在 LateUpdate 按原始缩放叠加正弦循环，默认幅度4%/2%、每秒0.35次；菜单打开重置相位，关闭/禁用恢复原缩放。三个文本参数亦在同一 Inspector 调节，幅度0关闭对应文字缩放。默认不改文案和点击流程，无新增 MonoBehaviour。

继续与放弃构图调整（2026-10-15）：两个按钮原画层放大15%，死亡选择局部中心分别y=25/-250，中心距275，保留独立固定点击区域；确认页局部y=-80。继续原画层固定顺时针校正6度抵消原图斜排，默认摆角降至0.25度、点击摆角1度，Inspector仍可调。GIF另导出透明背景版（GIF仅支持单级透明），使用相同原画层和流彩公式离线渲染，统一5秒循环周期。实际不同分辨率构图尚需Unity试玩核对。
### 场景原生UGUI按钮（2026-10-15）

EndingScene 与 Level05_Starfield_Prototype 中原继续/放弃/确认 Button 的 fileID、事件及 EndingView 引用保留；命名为 Continue Button / Abandon Button / Confirm Button，旧文字边框子对象禁用以保留可恢复来源。新增 Animated Visual 子层及 Border Flow、Continue Label、Blood Frames、Abandon Label、Confirm Label 原生 RawImage，纹理、静态血迹与流彩材质已保存到场景。放弃和确认原画尺寸由529×297.5625再放大约20%至635×357.1875；死亡页放弃y=-285，与继续y=25相距310。继续点击区域600×140，下方600×240。Resources/EndingContinue 的 BorderFlow/TextFlow 为编辑态可见的流彩材质，运行时克隆材质避免修改源资产。

EndingView 不再覆写三个按钮位置。表现组件的视觉/图片引用已序列化，Initialize 优先使用已接线UGUI，不隐藏新子层、不创建重复图片、不覆写已有按钮尺寸与位置；仅旧的未迁移实例保留运行时创建回退。动画仅作用于 Animated Visual，编辑尺寸/位置请调整按钮本体或它下面各 RawImage；不要把永久布局偏移放在动画控制的 Animated Visual 上。Inspector EndingView 的摇晃参数仍生效。现有顶部文字和继续/放弃的提交规则保持原样。

编辑方式：退出Play，展开EndingView对应Canvas的死亡/确认菜单分区，临时启用菜单与目标分区预览，直接选择原生RawImage调整RectTransform或替换Texture；调整后保存场景。运行时会根据流程自动显隐。修改前源文件备份保存在工作区tmp/ending-ugui-backup。已验证场景本地fileID引用、无重复fileID和脚本编译；Unity编辑器实际场景重载与试玩尚未验证。


## 石天使原 GIF 动画（2026-10-15）

GameScenes 两只已确认的 DarknessWatcher 实例（L05 与 L05_Upper 层级）改用 StoneAngel 的 13 帧透明素材及 1.04 秒原动作循环。仍由原 FourDirectionAnimator 驱动 Animator，保留三个兼容参数；DarknessWatcherPresenter/VisionLink 继续管理状态、声音和显隐。本次只新增素材、动画控制器和隔离编辑器检查工具，没有新增或修改运行时逻辑。具体路径、实例、导入与验证见 [StoneAngelAnimation.md](StoneAngelAnimation.md)。

## 移动端试玩输入（2026-10-15）

MobileInput 是触屏瞬时命令缓存；PlayerInputReader.ReadFrame 合并键盘和摇杆，仍由 PlayerController 判定暂停、开场、交互和感官条件。MobileStick 使用 UGUI 多指指针 ID 捕获，在抬起、禁用、切后台和失焦时清空输入。OpeningSequenceController 也读取摇杆向上量，手机不再依赖 W；OpeningPrelude 移动端提示保持原教学顺序。

MobileControls 在 BeforeSceneLoad 注册 sceneLoaded，在移动平台（或桌面 -mobilePreview）为每个场景创建独立操作画布，缓存玩家、开场与交互组件。菜单场景没有玩家时不创建摇杆。剧情、暂停和失去控制时隐藏摇杆与交互按钮；对话继续使用已有可点击面板，感官继续使用原 Sense HUD。MobileSafeArea 在 LateUpdate 按 Screen.safeArea 与分辨率更新容器锚点，只包裹交互菜单/HUD，不缩小演出黑幕，不改关卡 Transform、碰撞与 SaveIdentity。CanvasScaler 使用 Expand 适配横屏 16:9、长屏和 4:3。Runtime 初始化避免改写仍被其他任务编辑的场景。

PlaytestBuild（Assets/Editor）提供 Windows、Android、IOS 三个命令行入口，固定现有三个启用场景并生成构建结果。Android 为横屏、ARMv7+ARM64、IL2CPP、调试签名可侧载 APK；iOS 导出 Xcode 工程，签名由 GitHub macOS 作业读取 Secrets 完成。流程文件 .github/workflows/playtest.yml，不包含账号密码。编辑器和源代码验证不能替代手机真机验收。

```mermaid
classDiagram
    MobileControls --> MobileStick : 场景载入后创建
    MobileControls --> MobileSafeArea : 创建安全区容器
    MobileControls --> PlayerController : 读取操作许可
    MobileStick --> MobileInput : 写入摇杆/释放命令
    PlayerInputReader --> MobileInput : 每帧读取并消费
    PlayerController --> PlayerInputReader : ReadFrame
    OpeningSequenceController --> MobileInput : 向上挣脱
    MobileSafeArea --> RectTransform : 安全区锚点
    PlaytestProbe --> MobileStick : 显式命令行验收
```

PlaytestProbe 仅在带有 -playtestProbe 参数时创建，验证实际 Player 的新游戏触屏开场、多指隔离、暂停恢复和三种比例截图；使用槽号 0 避免写入正式存档。不属于普通玩法流程。仅客户端截图可确认布局，后台隐藏窗口的全黑截图不算视觉通过。


## 第三关地下有限视野（2026-10-15）

`UndergroundDarkness` 挂在 L03_岩壁外观，读取原玩家、SenseController、Main Camera 与该 Tilemap；Awake 创建世界遮罩，LateUpdate 按位置/视觉状态决定是否显示，离开/禁用立即撤销，OnDestroy 释放材质和网格。普通视觉受圆形柔边限制，气味/听觉/HUD 与世界模拟保持原逻辑。直接引用 URP Shader，不改共享灯光或存档。接线、参数与验证见 [UndergroundDarkness.md](UndergroundDarkness.md)。


### 死亡仅短音效（2026-10-15修订）
普通关卡与独立结局死亡都只播一次 DEATH_FRACTURE_SHORT（约1.05秒，不循环）。删除延迟续播死亡背景音乐，死亡/继续/放弃选择期间没有背景曲；普通死亡提示字音同时停用，避免叠加。保留原听觉门控、主动重试静音和重生规则。MusicLibrary 移除 NEW_DEATH_BGM，原长曲文件仅留档。结局结果配乐仍按原三种结果播放。替换碎裂声请修改 SfxLibrary 中 DEATH_FRACTURE_SHORT 的 Clip。

### 第五关独立启动修复与小游戏人物（2026-10-15）

StarfieldCourse（第五关专属）：位于 Systems；依赖序列化 World、Player、PlayerCameraFollow。Awake 以 -200 顺序恢复独立场景启动状态，Start 等原组件初始化后配置本关感官与叙述，不覆盖 Arrival 的7秒锁定。旧 LevelFlow 仅从第五关移除；其同物体 PlayerRespawn 保留。

StarfieldIceChallenge → ValdiGame.ConfigurePlayerAppearance：只传入世界主角图片与动画资源；ValdiGame 使用私有 SpriteRenderer 采样 Sprite 曲线，再显示到 UGUI Image。棋盘规则仍由 BoardModel 唯一维护，人物图像不带物理或第二个玩家控制器。采样对象随挑战销毁。Level05StandaloneMenu 仅编辑器导航，直接复用挑战 Enter 和返回流程，无运行时场景组件。

场景修复保留资源 .meta/GUID，将37个超界场景内部ID映射为合法唯一ID。后续生成/追加场景对象时必须避开SceneRoots的 Int64.MaxValue，不得简单用场景最大编号递增。

## 朋友快照增量合并（2026-10-16）

以 hecai 的 2971390 为基底合并 Downloads/Emergence-UnityProject-20261014-234535.zip。压缩包虽沿用旧名，说明文件记录为10月16日快照；未将快照缺少的929个最新版文件视为删除。五份原分关场景在本次合并产物中保留作来源参考；沿用工程忽略规则，不提交到仓库或加入Build Settings。

GameScenes 接受第三关出口及气味路线、第四关嗅觉引导与局部视野、第五关入口和外观调整。共享碰撞画布清除399541个ColliderType.None雪地格；有实体的边界调整为删除6墙格、63雪格改实体Floor、1墙格改Floor。场景序列化对象ID集合不变；最新字体、死亡音频、移动端和第五关独立场景保留。

RegionalVisionMask 是第四关专属表现组件：Awake验证玩家/相机/感官/矩形/Shader，创建运行期网格与材质；LateUpdate在区域内且视觉开启时显示柔边遮罩，离区立即清除；OnDisable隐藏，OnDestroy释放。只影响普通画面，不停模拟，不改碰撞、感官状态或进度；Inspector区域可选中查看Gizmo。

SaveMenuController.LoadGame先绘制简短进度，再调用SaveSession.Launch返回的AsyncOperation；资源就绪后激活场景。_busy拦重复输入；目标Awake仍读取同一新游戏/继续意图。未绑定存档返回标题仍先询问保存。新增进度文字最多6字，与标题按钮预算合计20字；原剧情和演出全文保留。

EndingBarrage新增触觉随机转弯、听觉角度/速度散射、嗅觉按真实路径间距布点。EndingProjectile同时保留StarfieldHoming依赖的Steer；Health.ProtectFor、EndingBattle准备阶段及EndingView按钮动画接口保留。EndingScene只接受弹幕参数变化，最新按钮UI、蓝色主角和字体不回退。

开场保留移动端挣脱；OpeningSequenceController初始化时提前对齐相机；OpeningPrelude禁用时释放外部提示阻挡，防隐藏UI后永久卡住。新增StartupLoadChecks只用于编辑器与隔离存档。未执行快照内硬编码碰撞清理或旧字体断言工具。

合并验收（2026-10-17，Unity 2022.3.62f3隔离工程Play Mode）：编译、完整开场、三槽存档/损坏恢复/跨场景继续通过；第四关遮罩进出与视觉开关通过；从第三关真实走入LevelEnd后到达第五关并绑定检查点通过。独立第五关42项检查通过，覆盖两关Valdi入口、引导、失败重置、解题、移动端输入模拟、门与返回后的世界状态；场景及玩法资源仍与合并前一致。结局检查覆盖死亡重试、按钮点击动画后提交、三种结局和自然四类弹幕；180秒规则以加速计时验证，未冒充实时完整通关。未运行平台构建或真机验收。

回归助手随新版交互更新：出口测试先站区外再连续移动进入，尊重到达保护；结局测试等待放弃/确认的四帧按钮演出，不在同帧调用尚未显示的按钮。主地图DiamondVisual恢复7441eba起的蓝色，丢弃朋友快照带回的旧绿色配置。


## 开场诊断机械字音（2026-10-17）

新增 `Assets/Scripts/Audio/OpeningDiagnosticAudio.cs`，挂在 Opening Prelude / Blackout / Diagnostics 的原字幕对象。依赖明确指定的 ScreenTextPresenter 和现有 SfxManager。OnEnable/OnDisable 成对订阅/退订 CharacterRevealed、MessageEnded；只负责声音，不改文案、打字速度或开场流程。

```mermaid
flowchart LR
    Diagnostics[Diagnostics / ScreenTextPresenter] -->|CharacterRevealed| Tick[OpeningDiagnosticAudio]
    Tick -->|PlayOneShot| SFX[SfxManager]
    SFX --> Library[SfxLibrary / OPENING_DIAGNOSTIC_TICK]
```

每个真实显现的汉字、字母或数字触发一次52毫秒机械咕嘟声；空白/标点、手动换行停顿、打完后的停留不发声。沿用打字机掉帧合并策略（一帧至多一次），不补播积压字音。最短间隔为0，速度只由 Diagnostics 的 Characters Per Second 决定；高速时切掉上一声尾音，避免叠响。整句结束/清除、跳过开场、禁用或切场停止；居中独白和其他字幕未挂此组件。

这是玩家可听见的系统诊断界面声，开场尚未获得听觉也允许播放；遵守全局音频暂停与 Effects 音量。初始无文字时不发声，不自动循环。默认库音量0.38，约52毫秒单声道PCM、48kHz/16位。替换素材改 SfxLibrary 中 OPENING_DIAGNOSTIC_TICK 的 Clip；保持 Loop 关闭、Minimum Interval 为0。

当前主场景已接好。给其他工程使用的小包不包含整场景或整库，导入后在游戏主场景执行 `Perception → 音频 → 接入开场机械字音`，再保存场景。工具按原 Prelude 引用定位 Diagnostics，增量注册条目；重复执行保留自定义素材/音量且不重复加组件。


### 开场科技字音与逐帧同步修订（2026-10-17）

OPENING_DIAGNOSTIC_TICK 改为36毫秒电子双脉冲，减少低频圆润滑音，保留较轻音量与不循环。ScreenTextPresenter 新增 One Character Per Frame，仅在开场 Diagnostics 开启：低帧率时延长本字幕的打字时间，每帧最多显现一个字符，不堆叠补播，也不提前淡出；其余字幕默认保持原行为。OpeningDiagnosticAudio 仍只监听真实显字事件，StopOwner 后触发唯一短声部，标点/空白、换行停顿、整句停留不响，清除/禁用停止。音量仍由 SfxLibrary 条目和 Effects 控制。导入工具同步打开诊断字幕的此开关，不修改其他字幕参数。

验证使用当前主场景的原诊断Canvas、文案、字体、打字参数和SfxManager抽取到隔离Unity场景，进入真正Play Mode核对显字/发声计数、换行停顿、低帧率、清除/禁用、暂停/恢复、音效静音、独白隔离，并检查实际音频输出。结果以随包Unity_PlayMode_结果.txt为准；不是完整游戏通关或整段开场镜头验收。


标题手写按钮文字（2026-10-17）：Start Scene 的 UI/Panel 继续复用 StartButton、ContinueButton、SettingButton、ExitButton；原 Button、背景 Image、蓝色常态/灰色按下 Sprite Swap、SaveMenuController 的 NewGame/ContinueGame/OpenSettings/QuitGame 回调及点击音效不变。每个按钮的 Lettering 子对象仅持有 RectTransform、CanvasRenderer、Image，raycastTarget=false，不拦截点击；旧 TMP 标签保留文案但停用显示，Legacy Text 继续禁用。标题四项功能文字合计 14 字，无重复叠字。

字图位于 Assets/Art/UI/TitleButtons。TitleStartLettering 沿用用户 PSD 提取的白色透明蒙版及原 Single Sprite 导入和 GUID；其余三张保留生图原始 PNG，以 alpha≥16 的有效字框加 4px 边导入为 Multiple 单 Sprite，避免透明留白影响对齐。四份字的实际高度统一为 54，宽度保留原比例且不超过 230。Image 统一暗墨色 Tint(31,42,45)；三张黑色字图共用 TitleLetteringInk 材质，其 Shader 以 alpha×(1−亮度)取得笔触蒙版，保留灰色笔触的透明度，并支持 UGUI Stencil、RectMask2D 柔边裁切、AlphaClip 与 CanvasGroup 透明度。开始字仍使用默认 UI 材质。

TitleLetteringInstaller 位于 Editor 目录，仅承担资源导入、原按钮子层级接线、前后快照与预览生成，通过明确执行入口读取 LetteringInstall.request.json；它不挂场景、不添加运行时 MonoBehaviour、不改变启动或存档生命周期。Inspector 可直接调整各 Lettering 的 Image/Sprite、Material、Tint 和 RectTransform；按钮热区、点击目标和 Sprite Swap 仍在原按钮根上配置。隔离工程已通过导入及 Shader 编译检查，并核对 1920×1080 常态与 1280×720 按下态预览；场景差异审查确认仅新增三个字图对象，四个原 Button/背景/音效组件均保持完整。此项视觉验收不替代发布构建或实际点击流程回归。


## 重置与出口聚集彩蛋（2026-10-17）

本次修改：暂停菜单“重置”重新载入当前主场景，回当前关入口；密码输入、箱子、怪物、弹幕、气味与临时表现重新初始化。清除当前关门永久解锁、双板完成、一次性检查点和对话结果，保留已获得感官/拾取物及其他关卡永久进度。由于五关共用一个场景，其他关卡的临时箱子/弹幕状态也随重载复原，永久进度保留。

普通死亡仍走 PlayerRespawn 原流程，保留视觉/听觉原来的开关状态；不会强制打开原来关闭的感官。触觉、嗅觉仍在死亡时关闭。读普通存档仍按原规则关闭感官；只有游戏内主动重置恢复重置前感官开关。新游戏和开场流程不改。

实现位置：PlayerRespawn.TryRetry 委托 Awake 缓存的同场景 GameSaveController.TryResetCurrentRoom；后者通过既有 GameplayAudioDirector.RoomBindings 的检查点归属定位关卡编号和入口，按场景现有 L01～L05 逻辑分组清除对应存档记录，借 SaveSession 内存载入流程重建场景。没有新增重生管理器，没有改场景 YAML、稳定存档 ID 或用户现有磁盘存档。未来新增/重排关卡时应保持 RoomBindings 顺序与 Lxx 分组一致；未知检查点会拒绝重置并返回状态消息。

生命周期：GameSaveController.OnGameplayStarted 完成原存档还原后，恢复仅供本次重置使用的感官掩码，然后清除跨场景意图。_resetting 拦截重复请求并停止旧场景的帧末存档。重置保留当前槽号；之后玩家正常存档时才写入新的重置结果。

彩蛋：LevelEnd.Awake 为原出口补挂独立 PortalCrowdEasterEgg（已有组件则不重复）。组件只观察出口原 Collider 的重叠怪物，5 个不同 EnemyBrain 持续聚集 0.8 秒后播放 2 秒、三次扩散的金色涟漪。本次场景生命周期只播一次；重置重新载入后可再次触发。可在出口预挂该组件后通过 Inspector 调整人数/停留/演出时间。不移动怪物、不解除攻击、不暂停、不解锁门、不调用传送，正常通关条件保持不变。

新增类 PortalCrowdEasterEgg 位于 World，独立于 LevelEnd 的传送职责。依赖 LevelEnd/EnemyBrain/WorldVisualGroup，仅管理自身 LineRenderer 与材质生命周期。Awake 缓存出口与视觉组并注册动态渲染，Update 观察聚集并绘制，OnDisable 隐藏，OnDestroy 退订视觉组并释放材质。彩蛋新增功能文字 0 字，原剧情全文不改。

验证在 TestProject 隔离工程执行，SaveRepository.EditorTestDirectory 指向 Validation/Saves，禁止读写正式玩家存档。结果见 Validation/playmode.txt；Unity 日志见 unity.log。未验证的平台构建或完整通关不得按本测试宣称通过。


```mermaid
flowchart LR
    PauseMenuController --> PlayerRespawn
    PlayerRespawn -->|TryResetCurrentRoom| GameSaveController
    GameSaveController -->|检查点归属| GameplayAudioDirector
    GameSaveController --> SaveSession
    SaveSession -->|重新载入并还原| GameSaveController
    LevelEnd --> PortalCrowdEasterEgg
    PortalCrowdEasterEgg --> WorldVisualGroup
```

重置使用 SaveSession.ResetRoomIndex 携带本次入口编号；入口未配置 SaveIdentity 时也可执行，不为此生成或改写稳定 ID。GameSaveController.Capture 仅在内存重置时允许缺少检查点 ID；普通磁盘存档仍使用原有 ID 校验。关卡归属按 RoomMusicBinding.MatchDistance 选择最近的明确检查点引用，避免父子检查点的宽泛匹配。


## 2026-10-17 感官 UI 恢复、Xbox 与制作名单

- `SenseToggleButton` 将展示与可操作条件分开；已进入游玩后暂时暂停／重生只禁止点击，未解锁与结局禁用仍隐藏。`UiPointerFeedback` 修复鼠标移出遗留状态，并提供不修改原字图／底图的手柄焦点角标。
- `GamepadInput` 在旧 Input Manager 上统一采样 Xbox；`PlayerInputReader`、开场与 `DialogueFlow` 复用已有游戏命令。`GamepadUiNavigator` 为常驻单实例、按场景刷新引用，只导航最上层 UGUI；密码和冰砖小游戏也可操作。没有新增玩法、UI 框架或第三方依赖。
- 标题 Canvas 的左下制作名单入口现已按用户修订为游戏图标，名单以最新 CreditsPanel 配置为准；实际第五关仅以 `HandwrittenContinueLabel` 替换原继续字图，保留动画和事件。
- 挂载、轴名、按键、职责与验证入口见 `Docs/UiInput.md`。既有 `_allowSenseSwitching`、解锁、死亡保留视觉听觉、存档／关卡重置规则继续生效。

### 2026-10-17 第四关原出口接入独立结局

第四关现有最终出口 `World/20_Levels 关卡玩法/L04 第四关/60_Transfers 出口与检查点/end2 (1)/Level End (1)`（世界坐标 147,16.82）改接现有 `EndingEntrance` → `Assets/Scenes/EndingScene.unity`。原 `LevelEnd` 组件保留但停用，原目的地字段保留作为恢复依据，避免同一个 Trigger 同时传回第三关。原出口位置、1×1 BoxCollider2D/IsTrigger、图片及出口前嗅觉引导不变；第五关原入口不变。

新入口复用 GameScenes 内原 `PlayerRespawn`、`GameSaveController`、`ScreenTextPresenter` 和结局淡出 CanvasGroup，参数沿用现有入口：四感官已解锁即可进入，不要求当时开启。触发时先提交独立子对象 `Checkpoint 第四关结局前检查点`（145.75,16.82，Trigger 左侧外），其 `SaveIdentity` 已序列化且唯一；有当前槽位沿用原保存分支，随后用非缩放时间淡出并异步加载结局。没有新运行时类、跨场景对象引用或第二套玩家/相机。EndingScene 保留原初始化与引导。

隔离 Play 暴露原 `EndingEntrance` 的层级假设错误：它在 Player 上取 PlayerRespawn，而正式场景将后者挂于 Level Flow 系统对象，原触发会直接返回。现增加序列化 `_respawn` 并由第四关显式引用原实例；旧入口未配置时仅在 Awake 收集本场景唯一实例缓存，多实例不猜测，触发时仍由 TrySetRespawnPoint 校验玩家归属。保留玩家同物体组件的兼容回退，不搬动组件，不每次触发查找。第五关入口的序列化文档不变。

`Assets/Tests/Editor/Level04EndingSetup.cs` 为显式菜单接线工具，验证原对象身份、位置和引用后复用组件；不挂场景，菜单不自动保存。`Level04EndingLiveAudit.cs` 是仅编辑器的只读请求验收工具，初始化后轮询一次性请求，跳过 Play/编译；inventory 只列当前场景，verify 必要时 Additive 读取且只关闭自己打开的场景，不保存。两者职责与运行时入口分离。Inspector 调整出口时保留检查点在触发范围外，`_scenePath` 为 EndingScene 路径，`_save/_hints/_fade` 均来自本场景；不能重新启用同对象的旧 LevelEnd。

标题字图亦已在正式编辑器只读验收：四个 Image/Sprite/材质及原 Button 回调完整，正常/按下预览通过；`TitleButtonPngInstaller` 预览兼容隐藏 TMP 后的字图，不再读取未生成的隐藏文字网格，功能字符仍为 14。`TitleLetteringLivePreviewProbe` 仅用于编辑器渲染验收，未保存或切换用户当前工作场景，没有新增标题运行时组件。

验证：隔离副本跳过开场后，从出口前检查点用原玩家刚体逐步走入原触发器，缺嗅觉拒绝、离区后四感官解锁再进入成功；检查点提交、淡出暂停、EndingScene只加载一次，保留原引导后进入Fighting且计时推进，无Console错误、真实存档未变化。原循环边界保持，测试目标在出口盒内且循环边界内。正式Unity只读接线检查通过，当前第五关active/dirty保持、主场景文件哈希未变。有槽位保存分支仅检查接线，未实测；本次不代表完整第四关解谜或180秒结局挑战已通关。


## 第五关参考笔触瓦片（2026-10-17）

已接入 ImageGen 参考笔触原画及新地面/墙体图集，保留原31个Tile的GUID与所有场景布局。原两份第五关材质切换为BrushFlow，按游戏时间绘制大色块缓慢流动、6 FPS微错位和轻微明暗变化；暂停冻结、视觉显隐沿用原WorldVisualGroup。没有新增运行时组件或碰撞。新增Editor类Level05BrushInstaller负责资产烘焙/接入，Level05BrushPreviewClock只在编辑器预览材质；实际职责、依赖、接线与18项验证记录见 [第五关参考笔触瓦片](Level05BrushTiles.md)。


## 2026-10-17 继续按钮七色同步描边

现有 `EndingContinueAnimation` 为边框和文字共用一个未缩放时间、一个可调的七色周期（默认7秒）。`ContinueFlow` Shader 去除空间彩虹与彩色内填：原笔刷轮廓内部为黑色，仅外描边和原手绘字形按红橙黄绿青蓝紫同步平滑轮换。现有按钮、PNG、材质GUID、点击／音效／回弹和剧情流程继续复用，无新增运行时组件。


## 2026-10-17 首次拾光漫画与五点生命

第一关原视觉光点通过现有 SenseUnlockFlow / SenseUnlockPresentation 播放三页漫画后衔接原 CG。新增 Level01ComicSequence 负责独立背景、完整人物、翻起瓦片与万花筒扇区；跨格人物不切碎。暂停、重复拾取、存档和视觉提交仍归原流程。素材分层、时序、生命周期与安全区见 [首次拾光漫画](FirstLightComic.md)。

正式主场景、独立结局、第五关原型玩家设为5点生命。Health 在实际受伤后等待8秒，再每2秒恢复1点，暂停不累计、死亡不回血；原事件和重生逻辑保留。PlayerHealthPresenter 复用为五格无文字血条，LowHealthVignetteGraphic 在剩1血时绘制轻微红边，中心透明；剧情和暂停隐藏。配置与职责见 [玩家生命](PlayerHealth.md)。


## 2026-10-17 雨关钢管装饰

主场景现有雨雪双板地图（工程层级 L05）新增 22 束钢管与 22 张接地阴影，集中在六组墙边。仅添加 GameObject / Transform / SpriteRenderer，原地图、机关、弹幕和碰撞保持；44 个 Renderer 接入原 WorldVisualGroup 静态列表。三款 URP 2D Shader 共用 RainPipeSurface.hlsl，提供调色、旧漆/锈斑、湿润反光；四套外观材质与可复用预制体已接线，没有新增运行时 MonoBehaviour。具体位置、尺寸和材质参数见 [雨关钢管装饰](RainPipeDecoration.md)。


## 2026-10-17 漫画万花筒与庭院翻砖

首次拾光漫画第二页先亮出中心点，八片原画扇区共用一个旋转父节点，依次出现时保持统一相位；取消独立摇摆与缩放。第三页复用背景贴图裁出 53 块地面几何，先绕人物脚边平转，再沿各块内侧边缘向上掀起，完整人物、喷泉及建筑保持独立。第三页时长 7.5 秒，之后进入原视觉 CG，解锁/暂停/取消/存档边界不变。

新增 `ComicCenterPointGraphic` 只绘制中心点，`ComicCourtyardFloorGraphic` 只处理地面投影与原图 UV；都由 `Level01ComicSequence` 在临时 Canvas 中创建，依赖 Unity UGUI，无新增图片、材质或第三方依赖。唯一时钟仍为父 CG 的非缩放 Tick，结束/取消隐藏、销毁 Canvas 时一并释放。挂载、参数、分层和验证边界见 [首次拾光漫画](FirstLightComic.md)。

## 2026-10-17 固定画格万花筒与星野敌人比例

`Level01ComicSequence` 保留唯一时间、输入、翻页、人物与旧 CG 的交接；新 `ComicKaleidoscopeView` 位于 Level01，仅负责原画扇区合成、RawImage 显示及私有 GPU 资源释放，依赖 `ComicKaleidoscope.shader`。五种镜像结构只改变原下格内部采样，原画框和中心不移动。第三页 `ComicCourtyardFloorGraphic` 的平转设为 0，继续使用原贴图地砖翻起。

实际接线：GameScenes 原 Level01 Vision CG 漫画组件显式引用新 shader，页时长为 8.5/18.5/7.5 秒；EnsureView 自动创建 View，不增加解锁、存档或全局暂停控制器。Begin/Cancel/重播仍使用原 Canvas 生命周期。

星野独立场景右路五个影兽 Prefab 实例只调整 Character Sprite 的缩放到主角 0.5 单位高。`StarfieldFinalWaves` 新增显式 `_playerVisual` 引用探索玩家 Sprite，生成终局两种敌人时读取其世界显示高度；探索根关闭仍可读取。`StarfieldFinalEnemy` 行为与碰撞不改，石天使仍随第 30 秒波次生成；编辑器 `StarfieldMechanismFinalize` 使用相同比例。两个冰台小游戏和三阶段计时不变。

石天使源图存在透明留白，`StarfieldFinalWaves.Angel Visual Scale` 默认 1.56 补偿可见主体高度；不裁改源图、不改变碰撞。隔离 Play 验证以 alpha 大于 16 的非透明像素测量可见高度，两种敌人与主角差异均小于 3%，同时验证 30 秒生成、注视停步与转身追赶。


## 2026-10-17 正式剧本文案与死因

来源为用户《渐生——A pirori》.docx；软件名称按用户明确拼写为 `piror`。不改标题原画上的手绘字。

`Health.DamageSource` 保留 Other=0 / Projectile=1，新增 Shadow / HearingOverload / StoneAngel / Fall。Health 仅记录最后一次实际扣血来源及 DeathSequence；无敌/暂停/重复碰撞不推进序号。Watcher 预制体的 ContactAttack 显式标记 Shadow，静态门机关仍为 Other；HearingNoiseLoad 和 DarknessWatcher 各自标记噪声/石天使，星野终局影兽与石天使也分别标记。伤害数值、五点血量、8秒无伤回血、正常死亡保留视觉/听觉状态及重生流程不变。

新增普通 C# 类 `Assets/Scripts/UI/DeathNarrative.cs`，由 DeathTextRelay、EndingView 各持有一个实例；不需要挂新组件。它依赖 Health 的来源/序号，负责原文和本次场景会话的影兽死亡次数，并缓存同次死亡结果，避免选择菜单反复打开时跳台词。不写玩家存档；重新加载场景时递进次数重新开始。这样可让叙事独立于伤害、重生和菜单实现。

原文对应：

- 影兽第1次：文档1.1.3.2，“与怪物战斗的人，应当小心自己不要成为怪物。当你凝视深渊，深渊也在凝视你。”
- 影兽第2次：同节，“深渊不是被动的...”
- 影兽第3次及以后：同节以“‘凝视’这个词的关键在于”开头的完整段落，代码逐字保存原稿的中文引号与标点。
- 噪声过载：4.3被守卫击败，“风雪吞没一切，灰色的雪覆盖了霁的整个身躯。”
- 弹幕：4.5玩家死亡，“精神自诞生起，就是为了永世接受折磨。”
- 石天使、坠落、静态致死机关：稿中没有专属死亡旁白，留空，不挪用其他死因。主动重试不显示、不推进影兽次数。

GameScenes、独立星野场景清空非正式稿的 RespawnHint；保留 Other 来源的自定义扩展接口。普通字幕仍按原 Presenter 抢占、打字和跨重生显示；结局继续/放弃菜单保留，只在说明前显示对应死因原文。

主场景开场独白、四名雪人、阿鲁姆首次与嗅觉后对话、雪原/陷阱/出洞/赴工厂转场按4.1～4.5原文替换；保留原有触发、交互和立绘。雪人1的两句目前仍按现有一次交互的线性对话播放，不添加新的交互次数机制。EndingScene与独立星野的入场三行诗及普通/无我结局海洋文案按4.6替换；三段60秒及五次保留感官继续规则不改。

验证入口：`Perception.EditorTools.PirorScriptChecks.Run`（隔离批处理工程，须传 `-playtestOutput`）。检查交错死因、重复菜单、重试、无敌/暂停、Prefab来源与三个场景接线；ProjectileFeedbackChecks 同步使用正式原文并验证石天使不回退检查点。

普通结局的 PlayEnding 改为直接播放正式原文的夜海旁白；只有真结局播放出生感官演出。此修改只纠正叙事分支，不更改任何结局触发条件。PlaytestProbe 等待 SaveSession.Launch 返回的异步载入完成，避免在大地图加载期间查找尚不存在的玩家与开场对象。


## 2026-10-17 应用图标与贴图包体优化

`Assets/Editor/BuildAssetOptimizer.cs` 为显式菜单/批处理编辑器工具，依赖 TextureImporter、PlayerSettings 和 AssetDatabase，不挂场景、不增加运行时组件、不自动改后续导入资源。菜单为“Perception/构建/应用贴图压缩与应用图标”，批处理入口为 `Perception.BuildTools.BuildAssetOptimizer.RunBatch`。输出逐图导入报告并检查 GUID、Sprite 本地文件 ID、矩形、Pivot 和 PPU 是否一致。

用户提供的渐生图标保存在 `Assets/Art/AppIcon/Piror.png`，配置默认/Windows及Android图标；安卓自适应图标使用青色底和安全区域内的完整原图。原图512像素，未伪称为更高分辨率原稿。

本次对 PNG 逐张以 Pillow 无损重新编码，仅采用更小且 RGBA 像素逐字节相同的结果，不裁剪、不改尺寸、不量化颜色；保留色彩配置。Unity 对大于等于256×256、非Point、非CPU读取的普通贴图和 Sprite 设置平台格式：Windows 使用 BC7（非4倍尺寸为 RGBA32，避免改变切片），Android/iPhone 为 ASTC 4×4。小型像素瓦片继续使用原导入配置。三张第一关全屏 VisionCG 保留源图、发布端上限2048并关闭不需要的UI mipmap；人物/地图图集保留原最大尺寸。

备用500W字重通过 AssetDatabase 移到 `Assets/Art/fonts/LXGW975Yuan/Source`，GUID和OFL不变，避免无使用者的字体因Resources目录被强制包含。主400W字重、原TMP字体、回退字体和小游戏字体均保留。RoundedGameFontImporter 的备用源路径同步调整。

PlaytestBuild 开启 LZ4HC 数据压缩，并保留完整构建报告。产品名、包标识、场景顺序、双安卓ABI、玩法与存档逻辑不变。压缩是否生效以平台构建产物实测为准，不把源PNG节省量等同于APK节省量。

### 2026-10-17 死亡文案恢复（覆盖上文全局死因文案映射）
用户要求恢复正式剧本替换前、最近本地恢复版本的死亡提示。撤回把第一关影兽递进台词用于所有关卡的 DeathNarrative 接入：DeathTextRelay 每次死亡重新读取当前 PlayerRespawn.CurrentRespawnPoint 上的 RespawnHint，空白回退 Default Death Text；弹幕仍用原独立 Projectile Death Text，留空不回退。主动重置不显示，死亡优先级/重生和生命规则不变。EndingView 仅恢复原弹幕专用说明，其原继续/放弃询问保留。DeathNarrative 不再被这两个运行时显示组件调用；Health 的伤害来源元数据保留，不改变敌人或伤害规则。

逐字段恢复源为 PirorRelease_20261017/InstalledBackup，与今日合并后、第四关接入及首关CG备份交叉核对一致。只恢复三场死亡配置，保留所有其他剧本文字、关卡出口、机关、素材和游戏名。原空检查点仍为空；用户可在实际重生目标的 RespawnHint 中继续编辑，不能再运行“清空全部检查点文案”的旧替换程序。

验证：隔离真实Play中32次Died，跨四检查点交错影兽/噪声/石天使/坠落/其他/弹幕；28条非空死亡字幕与原配置一致，换点及原点改字不缓存，空白回退、弹幕留空、主动重试早退和订阅生命周期均通过，不访问存档。DeathTextRestoreEditorBridge 仅编辑器一次请求同步已保存的死亡字段到当前已加载场景，完整预检GUID/FileID与磁盘SHA，不保存/重载/切换场景，保留原未保存状态；原本干净的场景只清除本次自身产生的标记。

## 2026-10-17 漫画简化、雪原引导、嗅觉出口与地图归属纠正

- Level01ComicSequence 改为 4/2/1 格静态渐显，移除运行时万花筒和翻地砖实例。Level01VisionCgSequence 显式引用 GameplayAudioDirector，以 owner 请求第一关 L01_VISION_ON_loop_file；完成和取消释放，由既有房间音乐逻辑恢复。详见 FirstLightComic.md。
- SingingNpc 新增序列化 Chant Only。InteractionController 通过 CanConverse 排除纯吟唱 NPC，避免弹交谈提示和打断歌声。主场景第二关第一位雪人保留指路对白；后三位只有吟唱；SfxLibrary NPC_SNOWMAN_CHANT 音量 0.38 → 0.50，半径与噪声机制不变。
- Assets/Scripts/World/SnowfieldGuide.cs：依赖显式玩家/Health/SenseController/PlayerRespawn/首位 SingingNpc/DialogueFlow/ScreenTextPresenter 引用。雪原 Rect(49,-1,29,32) 内的 Health.Died 只设置待提醒；复活后靠近首位雪人 2.1 单位且听觉开启时显示一次路线提示。不传送、不改存档、不改变感官，禁用解绑事件。每次雪原死亡可重新提示。
- 地下嗅觉迷宫出口 (147,16.82) 恢复原 LevelEnd → (72.2,62.4)，停用误接的 EndingEntrance。历史 L04/L05 层级名不能代替用户实际关卡编号。雨关之后的真正结局门保留四感官“已解锁”资格。EndingEntrance 拒绝禁用组件、远处旧碰撞、已死亡玩家，缺感官提示按解锁状态去重，避免排队刷屏。
- 动态笔触归属独立星野：雨关 31 个 Tile 和原两材质恢复；星野四层使用 StarfieldGround/StarfieldWalls 独立材质。详见 Level05BrushTiles.md。
- Assets/Editor/PortraitAtlasOptimizer.cs 显式创建/更新 DialoguePortraits.spriteatlasv2：主角、雪人和狐狸对话立绘，发布上限 1024，图集 2048，禁旋转/紧密裁切，Windows BC7、移动 ASTC4x4。原 PNG、Sprite GUID/localID/PPU 保留。BuildAssetOptimizer 调用它，避免后续通用压缩撤销此配置。编辑器工具不参与游戏流程。

地下迷宫出口额外配置 LevelEnd.Required Unlocked Senses = Smell：未解锁嗅觉无法离开，解锁后沿原气味路径触碰出口即可传送（不要求触觉或四感官齐开）。站在出口内解锁也允许正常完成；原位置循环边界、气味路径和黑暗效果保留。旧 Level04EndingSetup 接线入口已停用以防再次误接。

雪人吟唱在 OnEnable 补缓存，并在 LateUpdate 只对非交谈且循环停止的已启用声源补启动，修复世界根开场启用顺序导致的静默；不会每帧重启已有音源。隔离实际 Play 检查已验证四位雪人的 SoundEmitter.IsLooping、雪原真实死亡/复活/返回首位提示，以及原玩家无嗅觉拒绝与有嗅觉传送。



## 2026-10-17 首关横版漫画与渐变衔接

Level01ComicSequence 管理 1920×1080 安全区内的 16:9 画框：前两页按左、右双页自动逐格显示，第三页放大后从顶到底平移；背景与完整人物由同一父级同步移动。GameScenes 的漫画组件引用 ComicInvert.mat / ComicInvert.shader，仅反转颜色并保留透明度，支持 UI 裁剪且随构建收录。Level01VisionCgSequence 在漫画结束后进入追加枚举 ComicToPortrait，原拾光立绘先就绪，漫画 CanvasGroup 1.1 秒淡出，完成后再开始原字幕。原暂停、HUD、感官提交和音乐请求生命周期不变；取消包括渐变中途均清理。详见 FirstLightComic.md。

EndingContinueAnimation 新增 Feedback Volume（默认 0.4，原固定 0.7，约降低 4.9 dB），只控制“继续感受”按下声音，乘原 AudioPreferences.Effects；原按钮、流彩与继续战斗逻辑保持。没有修改全局音效或 BGM 音量。

## 2026-10-17 音乐归属与响度校准
本轮不新增运行时系统。GameScenes/GameplayAudioDirector 的五个区域按实际检查点校正：首关无常驻BGM，CG owner释放后原MusicManager停止；狐狸洞外与地下迷宫同属第三关，增加出洞额外检查点引用；旧L05/respawn4实际为第四关雨雪双板地图，固定NEW_L04_THEME并登记结局前检查点。两个WatcherActivationAudio只取消音乐覆盖，保留定位音效。用户最终选择 Star Night（BGM06）用于弹幕战，EndingScene和独立星野终局原本已挂此曲，因此保留这些场景与默认字段；工厂曲从地下迷宫移除并留作备用，原三种结果音乐和死亡静音不变。
MusicLibrary逐曲校准，使素材乘单曲音量后统一为-23 LUFS；8个轻声PCM WAV原位线性增益、保留格式/帧数和GUID，其他音源不转码。SfxLibrary雪人吟唱增益0.85，方向与范围仍来自原SoundField/HearingSensor。编辑器空场景接线默认值和AudioCompletionChecks同步；新增MusicRoutingChecks仅为隔离验证工具，覆盖实际双音乐声部、CG停乐、检查点归属、天气/感官切换和结局战曲，不挂正式场景。详情见AudioCompletion.md。

## 2026-10-17 制作名单原文修订

CreditsPanel 复用原入口/返回按钮和事件，引用原 AppIcon/Piror.png 作为左下 100×100 图标；仅隐藏原四字入口字图，不改应用图标资源。运行时创建 ScrollRect + RectMask2D，将原 TMP 内容移入阅读区，保留原字体，按安全区调整面板；鼠标滚轮、触屏拖动、键盘上下键和手柄方向可阅读，重开回到顶部。模态底色不透明，原标题按钮不会透出；返回与 Esc 仍走原 Close 和焦点恢复。用户提供的长篇署名逐字保留，不按功能提示限字裁短；UI 更正为阿妍，程序尊下一式、美术芥岛/热风/阿妍、策划喝彩。没有增加新运行时组件类型，正式标题场景只改 CreditsPanel 的图标与原文配置。
