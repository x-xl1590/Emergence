# 当前代码架构与类图

更新：2026-10-11。本文按当前源码及主场景配置整理，描述已实现的类型与职责。[Architecture.md](Architecture.md) 保留初始目标架构，其中规划接口不能当成当前 API。

主入口现为 `Assets/Scenes/Start Scene.unity`，游戏场景由用户改名为 `Assets/Scenes/GameScenes.unity`。NPC 对话、密码面板与暂停使用常驻 UGUI，配置见 [InteractionUI.md](InteractionUI.md)。三个存档槽、标题/暂停设置及返回标题已实现，完整类图与接线见 [SaveSystem.md](SaveSystem.md)。图中 `-->` 表示引用/调用，`..>` 表示数据/事件依赖，`*--` 表示拥有，`..|>` 表示实现接口；省略不影响理解的成员。

## 人物动画表现

开场前置字幕已接入：`LevelFlow --> OpeningPrelude` 决定新游戏播放/继续跳过；`OpeningPrelude --> ScreenTextPresenter` 复用两段打字机，`OpeningPrelude --> OpeningSequenceController` 阻挡前置阶段推进并读取 Waiting/Rising 状态；UGUI CanvasGroup 负责黑幕淡出，TMP 负责下方 W 提示。`OpeningTextCues` 等前置阶段结束后才触发原开场字幕。新增类位于 `Assets/Scripts/Opening/OpeningPrelude.cs`，只编排开场表现，不处理物理或存档。参数与场景层级见 [ScreenText.md](ScreenText.md)。

四方向 Animator 已接入主场景，详细配置见 [PlayerAnimation.md](PlayerAnimation.md)。新增 `PlayerWalkAnimator` 挂 Player，只读取 `ActorMotor2D.MoveIntent` 并设置子对象 Animator 的 Direction/Walking；顶墙与推箱保持行走，停止保留朝向。`PlayerAppearance` 负责同一 SpriteRenderer 的感官显隐与尺寸，Animator 只切换图片帧，不控制物理或感官。

```mermaid
classDiagram
PlayerController --> ActorMotor2D : 移动意图
PlayerWalkAnimator --> ActorMotor2D : MoveIntent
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
| InteractionController | 搜索 NPC/密码终端、处理 E/Esc 和对话；NPC 交谈要求听觉开启、靠近且交互路径无遮挡 |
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
| SensePickup | 拾取触发，接已配置的解锁流程；未配置时保留直接解锁路径 |
| SenseUnlockFlow | 待提交拾取、暂停、提交感官、取消回滚和恢复；不画符号 |
| SenseUnlockPresentation | 符号/背景表现，使用非缩放时间，发 RevealWorld/Completed |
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

以下为原 PerceptionWatcher（现 GameScenes）玩法配置基线；新增标题与存档见本文顶部。Prefab 实例可能继承组件，不能只按场景中的独立 MonoBehaviour 数量判定功能有无。

| 场景对象 | 主要接线 |
| --- | --- |
| Player | 输入、控制、ActorMotor2D、SenseController、VisionSensor、Health，以及四感官接收/表现、InteractionController、PasswordPanel、SenseUnlockFlow |
| Main Camera | PlayerCameraFollow |
| World | WorldVisualGroup |
| Walls / Walls (1) | WallOutline、WallContactPresenter |
| Sound Field | 共用 SoundField |
| Player Scent Trail | 供采样/显示共用的 ScentTrail |
| Level Flow | LevelFlow、PlayerRespawn；开场控制与当前重生点从这里查 |
| Player Respawn Point 及副本 | RespawnHint，各自配置死亡文字 |
| Level End 及副本 / new set | LevelEnd 目的地 / RespawnPointTrigger 的新检查点 |
| Opening Sequence / Opening Suspended Diamond | 开场控制与几何表现；Flight Guides/Flight Symbols 是辅助表现 |
| Sense Unlock Presentation | 拾取演出与符号引用 |
| Screen Text | ScreenTextPresenter、OpeningTextCues、DeathTextRelay；各提示对象有 ScreenTextCue |
| Vision/Hearing/Touch/Smell Slot | SenseToggleButton 连接各 Button、玩家、感官与状态图 |
| Game HUD | NpcDialogueView、PauseMenuController；常驻 NPC Dialogue、Interaction Prompt、Password Panel 和用户原有 Pause Panel；控制器常驻，显示子对象按需隐藏 |
| Pressure Plate / Door 及副本 | 占用、门、可选音效；双板装置目前挂在名为 GameObject 的对象上 |

PlayerController 在场景里序列化为关闭，由 LevelFlow 交还控制，不等于运行时无法移动。UGUI 迁移增量接线，保留用户原有场景布局与美术修改。

## 13. 生命周期与执行顺序

| 时机 | 典型工作 |
| --- | --- |
| Awake | 缓存引用、创建表现对象、登记初始位置 |
| OnEnable / OnDisable | 成对订阅/退订，维护对象注册；清反馈或恢复自己持有的暂停 |
| Update | 输入协调、负荷、面板与字幕时间处理 |
| FixedUpdate | 移动物理、追逐意图、弹丸扫掠、压板/蓄力/门 |
| LateUpdate | 接触线平滑、气味显示、声源位置同步、开场交接及字幕观察等 |

显式执行顺序：PauseMenuController -300（优先分配 Esc），TouchInteractor -200，DarknessWatcher -110，EnemyBrain -100；PressurePlate 50 → DualPlateCharge 75 → Door 100，确保同一步先板后装置再门。RectangularWrapArea 100，OpeningTextCues 200。顺序只在对应 Unity 回调阶段内生效，不能把 Update 的顺序当成 FixedUpdate 契约。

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
