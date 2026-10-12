# 感知代码架构与类图

> **当前实现以 [CurrentArchitecture.md](CurrentArchitecture.md) 为准。** 本文件保留初始目标架构，后面的类图包含大量尚未实现的类、方法与关系，不能作为当前代码 API 使用。现有输入、感官、视觉、PlayerAppearance、墙体轮廓与开场交接的实际类图和调用顺序已单独梳理。

本设计面向以“涌现”为主题的 21 天 Game Jam，依据 `AGENTS.md` 与 `Docs/GameOutline.md`。目前已实现输入、控制、移动与感官状态基础、无视觉渲染、墙体局部轮廓、视觉拾取和开场衔接。2026-10-04 已加入视觉怪物、死亡重生、压力板与门，以及声场、听觉接收与歌唱 NPC。实际接口见 `CurrentArchitecture.md` 和 `HearingSystem.md`。其余多通道 AI、声音吸引怪物与气味系统仍为规划；下方目标接口不等于现有实现。

触觉首版也已落地：玩家穿箱/推箱许可、箱子压板与挡弹丸、装饰型环境弹幕、三点生命及短暂受伤保护。实际实现采用 TouchInteractor / TouchDamageReceiver 等小组件，未照搬下面尚未实现的通用 TouchBody 目标接口。说明见 `Docs/TouchSystem.md`。

采用 **Unity 组件组合 + 集中的感官状态 + 独立的世界刺激 + 小型 AI 状态机**。优先让玩家和怪物复用移动、感知及物理规则，再通过配置与组件组合形成不同角色。扩展性集中在已有需求明确的变化点，不引入通用框架。

当前房间采用半单位 Tilemap，配置见 `Docs/TilemapRoom.md`。TilemapRenderer 负责墙体外观，CompositeCollider2D 合并碰撞边界；WallOutline 提供边界上的局部路径，WallContactPresenter 负责展开与淡出。输入、移动及感官状态不依赖瓦片。WallOutline 同时兼容旧 BoxCollider2D 场景。

PlayerAppearance 承担玩家自身的视觉表现，订阅 SenseController 的视觉状态，在 DiamondVisual 与角色 Sprite 之间切换；VisionPresenter 继续负责世界可见性与墙体反馈。两者读取同一状态，不互相控制，也不修改玩家物理组件。角色图片可在 Player 的 Inspector 中替换。

## 目标总览类图（规划，非当前实现）

图中 `-->` 表示持有引用或使用，`..>` 表示临时调用或数据依赖，`*--` 表示拥有生命周期，`..|>` 表示实现接口。MB 表示 MonoBehaviour，SO 表示只读配置用 ScriptableObject。总览省略成员，具体契约见后文。

```mermaid
classDiagram
direction TB
class PlayerInputReader
class PlayerController
class ActorMotor2D
class SenseController
class SenseState
class SenseRules
class PerceptionAgent
class VisionSensor
class HearingSensor
class SmellSensor
class VisionLink
class SoundEmitter
class SoundField
class ScentEmitter
class ScentField
class EnemyBrain
class TouchBody
class InteractionController
class PlayerFeedback
class LevelFlow

PlayerInputReader --> PlayerController : 输入快照
PlayerController --> ActorMotor2D : 移动意图
PlayerController --> SenseController : 请求切换
PlayerController --> SoundEmitter : 请求呼喊
PlayerController --> InteractionController : 请求交互
SenseController *-- SenseState : 唯一状态
SenseController --> SenseRules : 开关对应规则
PerceptionAgent --> SenseController : 查询通道许可
PerceptionAgent *-- VisionSensor : 可选子组件
PerceptionAgent *-- HearingSensor : 可选子组件
PerceptionAgent *-- SmellSensor : 可选子组件
VisionSensor --> VisionLink : 查询双向视觉条件
VisionLink --> PerceptionAgent : 只读玩家视觉快照
SoundEmitter --> SenseController : 查询发声许可
SoundEmitter --> SoundField : 发布声音
HearingSensor --> SoundField : 查询声源
ScentEmitter --> SenseController : 查询留痕许可
ScentEmitter --> ScentField : 写入痕迹
SmellSensor --> ScentField : 查询痕迹
EnemyBrain --> PerceptionAgent : 读取观察结果
EnemyBrain --> ActorMotor2D : 移动意图
TouchBody --> SenseController : 查询触觉许可
InteractionController --> SenseController : 查询交互许可
PlayerFeedback --> SenseController : 读取状态
PlayerFeedback --> PerceptionAgent : 读取玩家可知信息
LevelFlow --> SenseController : 发放感官
```

`VisionLink` 到玩家感知组件是一条刻意保留的游戏规则依赖：注视者需要知道“玩家是否看见我”。它只读取已完成的视觉快照，不重新调用另一只传感器，避免双方递归检测。普通敌人不必安装此组件。

## 感官状态与规则（目标接口，部分实现）

```mermaid
classDiagram
class SenseKind {
  <<enumeration>>
  Vision
  Hearing
  Touch
  Smell
}
class SenseState {
  <<CSharp>>
  -unlockedMask
  -enabledMask
  +IsUnlocked(kind) bool
  +IsEnabled(kind) bool
  ~Unlock(kind)
  ~TrySetEnabled(kind, enabled) bool
}
class SenseController {
  <<MonoBehaviour>>
  -state : SenseState
  -rules : SenseRules
  +Unlock(kind)
  +TrySetEnabled(kind, enabled) bool
  +IsEnabled(kind) bool
  +CanReceive(kind) bool
  +CanEmit(kind) bool
  +CanInteract() bool
  +CanReceivePhysicalDamage() bool
  +Changed
}
class SenseRules {
  <<ScriptableObject>>
  +shoutRequiresHearing
  +footstepRequiresHearing
  +scentRequiresSmell
  +visionRange
  +visionAngle
  +visionBlockerMask
}
SenseController *-- SenseState
SenseController --> SenseRules
SenseState ..> SenseKind
```

- `SenseState` 只维护解锁与开启状态，保证开启集合始终是已解锁集合的子集；不接触 UI、碰撞或敌人。不向其他组件暴露写入口，所有修改经由 `SenseController`。
- `SenseController` 是角色本地的状态入口。修改成功后先更新状态，再发出带旧值与新值的 `Changed` 通知；重复设置不重复发事件。玩法判定读取最新状态，不能只依赖事件缓存。第一阶段事件参数为只读 `SenseChange`，输入快照为只读 `PlayerInputFrame`；`SenseRules` 和具体通道许可随世界互动实现，当前不创建空实现。
- `SenseRules` 只保存配置，不保存当前开启状态。玩家与敌人可引用不同配置，例如回声兽可以一直听声，不跟随玩家听觉开关。
- `CanEmit` 表示主动呼喊或自动留痕等具体动作许可；脚步需要单独按配置判定。关掉听觉不能抹除已经进入世界的声音，也不能让所有怪物失聪。
- `TouchBody` 管理玩家触觉对应的实体接触与受伤资格；`InteractionController` 管理主动交互。二者不混为一个“关闭全部 Collider”的操作。

拟议原型默认值：关闭触觉仍保留墙壁与关卡边界阻挡；关闭嗅觉停止新留痕，旧痕迹自然衰减；关闭听觉禁止呼喊和脚步发声；视觉采用范围、遮挡检测，视角可配置为全周。这些是为测试双向性提出的临时方案，**尚未确认为最终规则**，由配置与局部组件承接。

## 世界刺激与怪物决策（尚未实现）

```mermaid
classDiagram
class PerceptionAgent {
  <<MonoBehaviour>>
  +LatestObservations
  +Refresh(now)
  +ClearChannel(kind)
}
class ISenseSensor {
  <<interface>>
  +Collect(context, results)
}
class VisionSensor
class HearingSensor
class SmellSensor
class Observation {
  <<struct>>
  +channel
  +sourceId
  +position
  +strength
  +observedAt
  +expiresAt
  +sequenceId
}
class SoundField {
  <<MonoBehaviour>>
  +Emit(sound)
  +Query(position, radius, results)
  +Prune(now)
}
class SoundEvent {
  <<struct>>
  +sourceId
  +position
  +loudness
  +createdAt
  +expiresAt
  +sequenceId
}
class ScentField {
  <<MonoBehaviour>>
  +Deposit(sample)
  +Query(position, radius, results)
  +Prune(now)
}
class ScentSample {
  <<struct>>
  +sourceId
  +position
  +intensity
  +createdAt
  +expiresAt
  +sequenceId
}
class EnemyBrain {
  <<MonoBehaviour>>
  +state
  +Tick(now)
  -SelectObservation()
}
class EnemyProfile {
  <<ScriptableObject>>
  +moveSpeed
  +investigateDuration
  +channelPriorities
}
class ActorMotor2D {
  <<MonoBehaviour>>
  +SetMoveIntent(direction)
  +Stop()
}
PerceptionAgent --> ISenseSensor : 调用已启用通道
VisionSensor ..|> ISenseSensor
HearingSensor ..|> ISenseSensor
SmellSensor ..|> ISenseSensor
PerceptionAgent *-- Observation : 当前结果
HearingSensor --> SoundField
SmellSensor --> ScentField
SoundField *-- SoundEvent
ScentField *-- ScentSample
EnemyBrain --> PerceptionAgent
EnemyBrain --> EnemyProfile
EnemyBrain --> ActorMotor2D
```

`ISenseSensor` 有三个明确的实现需求，因此值得抽象。它统一“输出观察结果”，不强迫声音、视觉和气味共享同一种底层算法。触觉主要涉及实体交互与伤害，本阶段不为对称性硬建 `TouchSensor`。

`PerceptionAgent` 调用当前允许的传感器，形成只读结果；关闭通道时立即清除对应结果。`Observation` 表示角色当时获知的信息，声音与气味记录位置快照，不能通过源对象实时位置让敌人隔墙获得新信息。`sourceId` 用于过滤自身和识别同一条路径，不依赖源对象一直存活。

`SoundField` 与 `ScentField` 是场景范围内的具体服务，不是静态全局单例。前者保存短时声音，后者保存可衰减的历史路径；限制保留时间与容量，场景卸载时一起销毁。感知频率应低于渲染频率也能工作，因此声音至少保留到下一次感知采样；使用序号避免同一声源记录反复触发新的调查。

`EnemyBrain` 先采用一个带枚举状态的小型状态机：Idle、Investigate、Chase、Return。优先级、距离与新鲜度确定选择，平局时使用稳定排序；不要让最后一次回调覆盖目标。只有新刺激才能刷新调查计时。气味按同一来源的痕迹序号推进，避免在同一个最新点或旧点之间反复徘徊。

视觉观察丢失后，注视者立即撤销视觉追踪；复合怪物仍可依靠有效的声音或气味调查已知位置。脑组件需要同时检查通道失效与记录过期，不保留隐形的永久目标。

调度由单个场景 `PerceptionLoop`（MB，总览中省略）负责：收集已注册 Agent → 更新不依赖双向联系的视觉快照 → 完成带 `VisionLink` 的观察及其他通道 → 通知脑组件决策。它只负责顺序与节奏，不承载玩法规则。这样不依赖 Unity 恰好按某种组件顺序运行，也不产生递归视觉查询。Agent 启用时注册、禁用时注销。

## 物理交互与机关（目标方案；当前已实现拾取、压力板与门）

下图包含尚未落地的通用接口与触觉资格。当前压力板与门的简化实现见文末补充及 `CurrentArchitecture.md` 第 10 节。

```mermaid
classDiagram
class InteractionController {
  <<MonoBehaviour>>
  +TryInteract()
}
class InteractionContext {
  <<struct>>
  +actor
  +position
  +senses
}
class IInteractable {
  <<interface>>
  +CanInteract(context) bool
  +Interact(context)
}
class ManualSwitch
class SensePickup
class PressurePlate {
  <<MonoBehaviour>>
  -occupants
  +IsPressed
}
class ISignalReceiver {
  <<interface>>
  +SetSignal(sourceId, active)
}
class Door {
  <<MonoBehaviour>>
  -activeSources
  +SetSignal(sourceId, active)
}
class TouchBody {
  <<MonoBehaviour>>
  +CanPressPlate
  +CanReceiveDamage
  +ApplySenseState()
}
class PushableBody {
  <<MonoBehaviour>>
  +body : Rigidbody2D
}
class Hazard {
  <<MonoBehaviour>>
  +TryApplyDamage(target)
}
class Health {
  <<MonoBehaviour>>
  +ApplyDamage(amount)
  +Died
}
InteractionController ..> InteractionContext
InteractionController --> IInteractable
ManualSwitch ..|> IInteractable
ManualSwitch --> ISignalReceiver
PressurePlate --> ISignalReceiver
Door ..|> ISignalReceiver
PressurePlate --> TouchBody : 判定占用资格
Hazard --> TouchBody : 判定触觉伤害资格
Hazard --> Health : 施加伤害
SensePickup --> SenseController : 授予感官
```

- `InteractionController` 只做候选查询、距离与触觉许可校验，并传递上下文；具体开关自行执行行为。`SensePickup` 使用独立接近触发，不依赖触觉，否则会出现“需要触觉才能获得触觉”的死锁。
- 箱子由 `PushableBody + Rigidbody2D + Collider2D + TouchBody` 组合。`PushableBody` 维护物理配置，推力由物理接触产生；箱子不查询推动者究竟是玩家还是怪物。
- 普通箱子的 `TouchBody` 默认始终可交互，不要求安装感官系统；玩家版本才读取自己的 `SenseController`。怪物与箱子的物理关系不受玩家开关影响。
- `PressurePlate` 维护实体及其 Collider 的占用集合，避免一个对象多个 Collider 被重复计数，或一个对象离开导致仍有对象的按钮释放。触觉切换、对象禁用及销毁时重新核对资格，不能只依赖 Enter 和 Exit 回调。
- `SetSignal(sourceId, active)` 是持续状态输入而非 Toggle。门按来源存储信号，默认任一来源激活即打开；来源禁用时撤回信号，避免两个按钮争抢或重复触发导致状态翻转。全部满足的逻辑仅在关卡确实需要时增加。
- `ISignalReceiver` 是按钮与门之间的小契约，后续可用于灯或危险装置。若第一版仅包含压力板与门，可先用直接引用，第二种接收器出现时再抽取接口。
- `Health` 是建议的最小受伤入口。一次失败还是多次受伤、无敌时间等尚待玩法验证；`Hazard` 不直接重载场景，而是由流程层订阅死亡结果。

## 玩家表现与流程（目标职责，实际拆分见当前类图）

| 组件 | 单一职责 | 依赖边界 |
| --- | --- | --- |
| PlayerInputReader | 读取旧版 Input Manager，形成每帧命令 | 不操作物理、UI 或敌人 |
| PlayerController | 把玩家命令分发给能力组件 | 不实现感知算法或机关规则 |
| ActorMotor2D | 缓存移动意图，在 FixedUpdate 驱动物理 | 不知道输入来自玩家还是 AI |
| PlayerFeedback | 组织画面、声音、痕迹与感官 UI 的反馈 | 读取玩家状态与观察结果，不修改玩法状态 |
| LevelFlow | 初始状态、关卡进度、获得感官、失败重试与结尾 | 不编排怪物推箱开门等涌现解法 |

`PlayerFeedback` 是图中的表现入口，落实时可按实际需求拆为 `VisionPresenter`、`AudioPresenter`、`ScentPresenter`、`SenseHud`，不让一个类同时处理全部具体渲染逻辑。隐藏 Renderer 或调整音频输出不能禁用世界逻辑；声音模拟与 AudioSource 播放独立。

玩法状态经命令修改，表现通过只读查询或局部 C# 事件更新；避免“UI 改开关 → 怪物回调 → 再改 UI”的循环。表现组件启用时读取完整当前状态，再订阅更新，禁用时退订。

早期方案建议一个 Gameplay 场景容纳多个房间；该方案已被 2026-10-12 的独立场景流程取代。当前由开场、五关和结局共七个内容场景组成，`SceneFlowController` 负责顺序与重试，`GameSessionState` 只在内存中移交生命和感官；仍不引入磁盘存档、跨场景单例或全局服务定位器。详见 `Docs/SceneFlow.md`。

## 涌现交互验证

```mermaid
sequenceDiagram
participant P as PlayerController
participant E as SoundEmitter
participant F as SoundField
participant S as HearingSensor
participant B as EnemyBrain
participant M as ActorMotor2D
participant X as 箱子物理体
participant T as PressurePlate
participant D as Door
P->>E: 请求呼喊
E->>E: 检查发声许可
E->>F: Emit 声音位置与强度
S->>F: 查询可听声源
S-->>B: 经 PerceptionAgent 提供 Observation
B->>M: 朝已知声源位置移动
M->>X: Physics2D 接触产生推力
X->>T: 进入压力板范围
T->>D: SetSignal 来源与激活状态
```

这条链中，发声组件不知道门的存在，怪物不知道箱子是谜题，箱子不知道自己要开门。关卡只摆放对象与连接机关信号，结果来自各组件各自遵循规则。

## Unity 接线与生命周期

- 场景引用优先通过 `[SerializeField]` 配置；预制体内部引用也通过 Inspector 配置。运行时生成的对象由生成方显式传入 `SoundField`、`ScentField` 和 `PerceptionLoop`，不通过每帧查找或静态单例获取。
- 普通 Unity Inspector 不直接依赖接口字段的序列化。传感器可以保存为 MonoBehaviour 引用列表，在 Awake 转换并检查 `ISenseSensor`；机关接收器同理，配置错误必须清晰报错。
- Awake 负责组件内部引用缓存与有效性检查；OnEnable 和 OnDisable 负责成对注册；初始化设计为不依赖其他对象的 Awake 先后顺序。世界服务的容器必须在使用前可用。
- Update 采集一次性按钮输入并转为命令；FixedUpdate 只消费缓存移动意图，不重复消费呼喊或交互按钮。只有一个控制方写入同一 ActorMotor2D。
- `VisionLink` 只引用被观察目标及玩家观察快照；视觉几何查询只针对明确的候选目标与阻挡 Layer，避免摄像机渲染可见性决定 AI 状态。
- 不创建通用 `BaseEntity` 或庞大的 `GameManager`。明确依赖不等于零依赖：少量可见、单向的组件引用比隐藏在全局广播中的关系更容易调试。

## 分阶段实现与扩展

| 顺序 | 实现范围 | 可验证结果 |
| --- | --- | --- |
| 1 | 输入、控制、移动、SenseState、SenseController | 光点移动；未解锁感官不能开启；重复切换状态一致 |
| 2 | SoundEmitter、SoundField、HearingSensor、PerceptionAgent、EnemyBrain；箱子、压力板与门 | 一个房间跑通呼喊到开门的闭环 |
| 3 | VisionSensor、VisionLink、PerceptionLoop、TouchBody、交互与伤害 | 视觉联系成立与解除；触觉切换无越界与残留占用 |
| 4 | ScentEmitter、ScentField、SmellSensor 与对应表现 | 路径衰减、追踪推进、关闭后旧痕迹行为一致 |
| 5 | LevelFlow、教学、表现与完整关卡串联 | 10～20 分钟目标流程可通关、可失败重试 |

第二阶段只有听觉传感器时可以直接引用；加入视觉和嗅觉后再落实 `ISenseSensor`，不先建立所有空类。类图中的类型是职责边界，开发时按阶段出现；也不需要现在按模块建立多个 asmdef。

增加声音陷阱时，复用 SoundEmitter；增加兼具视觉与嗅觉的怪物时，组合已有 Sensor 并调整 EnemyProfile；增加新机关接收器时，实现 ISignalReceiver。新增第五种感官则需要明确扩展 SenseKind、状态规则、对应感知或交互组件及表现，不宣称能够完全零修改扩展。

实现前重点验证状态不变量、刺激寿命与去重、观察失效、双向视觉更新顺序、压力板多碰撞体占用，以及场景重载后的注册清理。纯状态与目标选择适合自动化测试；推箱连锁和感官可读性需要在 Unity 中实际试玩。

## 当前机关实现补充（2026-10-04）

PressurePlate、Door 与 ActorOverlapArea 已落地，当前接口以 CurrentArchitecture.md 第 10 节和 PressurePlateDoor.md 为准。上方通用机关类图仍是目标方案：首版直接引用 Door，以 ActorMotor2D 识别玩家和怪物，暂不依赖 TouchBody 或 ISignalReceiver。压力板发送持续信号；门洞有人时延迟关闭。提供当前场景接线菜单，尚未摆入主场景，不改既有瓦片布局。
