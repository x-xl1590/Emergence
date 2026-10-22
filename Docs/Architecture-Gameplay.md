> 2026-10-22 主工程已按用户选择接入HECAI-FINAL，但怪物与教学/计时例外以 [当前架构](CurrentArchitecture.md) 和 [接入说明](HecaiFinalIntegration.md) 为准。下文源分支历史验证不等于本次验收；CurrentArchitecture已整理，旧损坏说明仅指源快照。

# 玩法运行时架构：玩家、感官、AI、机关与天气

本文供一起维护项目的程序员阅读，依据当前 `Assets/Scripts/Player`、`Senses`、`AI` 与 `World` 的实际 C# 实现整理。日期：2026-10-22。这里的默认数值指脚本字段初值，**场景或 Prefab 序列化值可以覆盖它们**。文中的 Inspector 表描述代码所要求的接线契约；本文玩法结论来自静态审读，未逐个试玩场景实例；项目编译和配置工具验证另见交付记录，不将这些 Inspector 合同等同于已验证的全部场景接线。

项目采用 Unity `GameObject + MonoBehaviour` 组件组合，纯数据模型只在局部使用；并未采用 Entities/DOTS 的 Entity、IComponentData、SystemBase 或 Job 调度。下面 UML 是实际类与引用，不能把概念上的“实体/组件/系统”误认为已经存在另一套 ECS 框架。

阅读本文件前，建议先知道三条总规则：`SenseController` 是感官状态的唯一修改入口；`ActorMotor2D` 是玩家与旧版怪物的共同物理移动器；`PlayerRespawn` 是普通关卡死亡、检查点和同场景位移的统一入口。图中省略 Unity 基类和无助于理解的私有绘制方法，列出成员均可在对应源码中查到。

## 1. 玩家输入和物理移动

来源：[PlayerController](../Assets/Scripts/Player/PlayerController.cs)、[PlayerInputReader](../Assets/Scripts/Player/PlayerInputReader.cs)、[PlayerInputFrame](../Assets/Scripts/Player/PlayerInputFrame.cs)、[ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs)、[InteractionController](../Assets/Scripts/Player/InteractionController.cs)。

```mermaid
classDiagram
    class PlayerInputReader {
        +HasApplicationFocus bool
        +ReadFrame() PlayerInputFrame
        +SetVirtualMove(Vector2)
        +SetVirtualSprint(bool)
        +QueueInteract()
        +ClearVirtualInput()
    }
    class PlayerInputFrame {
        <<readonly struct>>
        +Move Vector2
        +ToggleSenses SenseKind
        +InteractPressed bool
        +CancelPressed bool
        +SprintHeld bool
    }
    class PlayerController {
        -PlayerInputReader _input
        -ActorMotor2D _motor
        -SenseController _senses
        -InteractionController _interaction
        +CanReceiveMovementInput bool
        +CanToggleSenses bool
        +SprintMultiplier float
        +IsSprinting bool
        +TryToggleSense(SenseKind) bool
    }
    class ActorMotor2D {
        -Rigidbody2D _body
        +MoveIntent Vector2
        +FacingDirection Vector2
        +MoveSpeed float
        +SpeedMultiplier float
        +EffectiveMoveSpeed float
        +SetMoveIntent(Vector2)
        +SetMoveIntent(Vector2,float)
        +BeginMoving(Vector2)
        +Face(Vector2)
        +Stop()
    }
    class InteractionController {
        +HasAvailableInteraction bool
        +IsTalking bool
        +RefreshAvailableInteraction() bool
        +HandleInput(bool,bool)
        +EndConversation()
    }
    PlayerController --> PlayerInputReader : Update 调用一次
    PlayerInputReader ..> PlayerInputFrame : 返回本帧快照
    PlayerController --> ActorMotor2D : 设置移动意图
    ActorMotor2D --> Rigidbody2D : FixedUpdate 写 velocity
    PlayerController --> SenseController : TryToggleSense
    PlayerController --> InteractionController : 交互和对话门控
```

### 每帧的真实调用顺序

1. `PlayerController.Update` 先检查组件、焦点、`Time.timeScale > 0`、输入和 Motor 是否可用，不满足就 `StopAndClearInput`。
2. 调用 `PlayerInputReader.ReadFrame`，把旧 Input Manager 轴与手机虚拟摇杆相加，再由 `PlayerInputFrame` 把向量长度限制到 1。数字键 1～4 只记录按下帧；E、Esc 同理；Shift 和虚拟疾跑是持续持有。
3. **先** `_motor.Face(frame.Move)`，再切换四个感官。这样同帧改变方向并开启触觉时，重叠箱子的短推采用当前方向。
4. `_interaction.HandleInput` 之后再次检查 `CanReceiveMovementInput`。对话开始会停止移动；否则向 Motor 提交普通或疾跑倍率的意图。
5. `ActorMotor2D.FixedUpdate` 写 `_body.velocity = _moveIntent * EffectiveMoveSpeed`。速度已是每秒单位，不能再乘 `fixedDeltaTime`；碰撞交给 Physics2D。

`ActorMotor2D.Reset` 建议 Dynamic、重力 0、冻结旋转、Interpolation 和 Continuous；`Awake` 强制检查 Dynamic，错误会输出 Error 并禁用组件。默认速度 4；玩家默认疾跑倍率 1.6，旧 `SetMoveIntent(direction)` 始终倍率 1，因此怪物和开场不自动继承玩家疾跑。

`FacingDirection` 只接受非零方向，停步不清朝向。`BeginMoving` 除保存意图外立即写一次速度，专用于演出交接。失焦、应用暂停、Controller 禁用都会清空虚拟持有与 Motor 速度，避免手机松手消息丢失后继续跑。

### 关键引用

| 组件 | Inspector / 同对象契约 | 修改时注意 |
| --- | --- | --- |
| `PlayerController` | 同对象必须有 `PlayerInputReader`、`ActorMotor2D`、`SenseController`；交互可选 | `_allowSenseSwitching=false` 会阻止普通感官切换，结局借此限定操作 |
| `PlayerInputReader` | `_horizontalAxis`、`_verticalAxis` 默认 `Horizontal`、`Vertical` | 手机层只提交虚拟意图，不直接移动 Transform |
| `ActorMotor2D` | 同对象 `Rigidbody2D` 为 Dynamic | 不要同时用另一个逐帧脚本覆盖 Rigidbody 速度 |
| `InteractionController` | 玩家、感官；当前会话 `_dialogueFlow`；同对象可有 `PasswordPanel` | `_interactionBlockers` 是交谈遮挡层，与声音能否穿墙无关 |

## 2. 感官状态：已获得与已开启是两条轴

来源：[SenseKind](../Assets/Scripts/Senses/SenseKind.cs)、[SenseState](../Assets/Scripts/Senses/SenseState.cs)、[SenseController](../Assets/Scripts/Senses/SenseController.cs)、[SenseChange](../Assets/Scripts/Senses/SenseChange.cs)。

```mermaid
classDiagram
    class SenseKind {
        <<flags enum>>
        None
        Vision
        Hearing
        Touch
        Smell
        All
    }
    class SenseState {
        +Unlocked SenseKind
        +Enabled SenseKind
        +IsUnlocked(SenseKind) bool
        +IsEnabled(SenseKind) bool
        ~Unlock(SenseKind) bool
        ~TrySetEnabled(SenseKind,bool) bool
    }
    class SenseController {
        -SenseKind _initialUnlocked
        -SenseKind _initialEnabled
        -SenseState _state
        +Changed Action~SenseChange~
        +Unlock(SenseKind) bool
        +TrySetEnabled(SenseKind,bool) bool
        +TryToggle(SenseKind) bool
        +RestoreUnlocked(SenseKind)
    }
    class SenseChange {
        <<readonly struct>>
        +Kind SenseKind
        +WasUnlocked bool
        +WasEnabled bool
        +IsUnlocked bool
        +IsEnabled bool
    }
    SenseController *-- SenseState : 唯一运行时状态
    SenseState --> SenseKind
    SenseController ..> SenseChange : 状态先提交再通知
```

`SenseKind` 位值是视觉 1、听觉 2、触觉 4、嗅觉 8。`SenseState` 初始化时做 `Enabled &= Unlocked`，保持“未获得不能开启”。单项查询/修改只接受四种单感官，传 `All`、`None` 或组合会抛 `ArgumentOutOfRangeException`；批量掩码适合初始化/恢复，不适合传给 `TryToggle`。

`Unlock` 只解锁，不隐式开启。`TrySetEnabled` 对未解锁返回 false；重复设置有效并返回 true，但不会重复发 `Changed`。状态使用懒初始化，其他组件可在各自 Awake 中读取，不依赖 Awake 次序。`RestoreUnlocked` 精确替换解锁集合，并将全部感官关闭，按单项变化通知表现层。

**不要缓存另一份玩家开关布尔值。** 玩家显隐、怪物目标、噪声负荷、触觉碰撞和气味显示均读取或订阅此组件。订阅一般放 `OnEnable`，退订放 `OnDisable`；本项目还会在开场启停 World 根，生命周期清理有实际作用。

### 首次拾取的事务与回滚

来源：[SensePickup](../Assets/Scripts/World/SensePickup.cs)、[SenseUnlockFlow](../Assets/Scripts/World/SenseUnlockFlow.cs)。

```mermaid
sequenceDiagram
    participant P as Player Collider
    participant K as SensePickup
    participant F as SenseUnlockFlow
    participant V as SenseUnlockPresentation
    participant S as SenseController
    P->>K: OnTriggerEnter / Stay
    K->>F: TryBegin(this, sense, enableOnPickup)
    F->>F: 保存 timeScale / AudioListener.pause
    F->>F: Motor.Stop，暂停世界和 Listener
    F->>V: Play(index, UnlockMessages)
    alt 演出接受
        F-->>K: true
        K->>K: IsCollected=true，SetActive(false)
        V-->>F: RevealWorld
        F->>S: Unlock；按配置 TrySetEnabled
        V-->>F: Completed
        F->>F: 恢复此前暂停状态
    else 未开始 / 未提交前取消
        F->>K: 必要时 RestoreAfterCanceledUnlock
        F->>F: 恢复此前暂停状态
    end
```

`SensePickup` 使用 Enter 与 Stay，暂停或玩家 Controller 不可用时不消费。没有 `_unlockFlow` 时直接解锁并按 `_enableOnPickup` 开启；有 Flow 时必须 TryBegin 成功才隐藏拾取物。重复拾取已解锁感官时 Flow 返回成功但不重播、不重开玩家关闭的感官。

Flow 持有本次 `_pending`、`_committed`、暂停所有权和旧暂停值，Presentation 负责展示；`RevealWorld` 才提交感官，正常完成也会兜底提交。**已提交之后取消不会撤销已获得感官**；未提交取消/死亡/禁用才把拾取物放回。演出索引顺序为 Vision=0、Hearing=1、Smell=2、Touch=3，与键位 1～4 的触觉/嗅觉顺序不同，扩展演出数组时不能按键位猜。

Inspector：`SenseUnlockFlow` 需 `_senses`、`_motor`、`_health`、`_presentation`；拾取物配置单项 `_sense`、可选演出流、`_unlockMessages`。演出的 UI、首关漫画与音频在其他交接文档中说明。

## 3. 视觉：判定、普通世界显隐和撞墙反馈分开

来源：[VisionSensor](../Assets/Scripts/Senses/VisionSensor.cs)、[VisionLink](../Assets/Scripts/Senses/VisionLink.cs)、[VisionPresenter](../Assets/Scripts/Senses/VisionPresenter.cs)、[WorldVisualGroup](../Assets/Scripts/World/WorldVisualGroup.cs)。

```mermaid
classDiagram
    class VisionSensor {
        -SenseController _senses
        -float _range
        -LayerMask _blockerMask
        +HasVision bool
        +Range float
        +Invalidated Action
        +VisionStateChanged Action~bool~
        +CanSee(Transform,bool) bool
    }
    class VisionLink {
        -VisionSensor _observer
        +Broken Action
        +Bind(VisionSensor)
        +TryGetTarget(out Vector2) bool
    }
    class VisionPresenter {
        -WorldVisualGroup[] _worldGroups
        -WallContactPresenter[] _wallFeedback
        +Refresh()
    }
    class WorldVisualGroup {
        -Renderer[] _renderers
        +IsVisible bool
        +Register(Renderer)
        +Unregister(Renderer)
        +SetVisible(bool)
    }
    class WallContactProbe {
        +Contact Action
    }
    class WallContactPresenter {
        +SetFeedbackAllowed(bool)
        +ReportContact(Vector2)
        +ClearContact()
    }
    class WallOutline {
        +RequiredPointCapacity int
        +WriteContactSpan(Vector2,float,Vector3[]) int
    }
    VisionSensor --> SenseController
    VisionLink --> VisionSensor : 玩家观察怪物
    VisionPresenter --> SenseController : Changed
    VisionPresenter --> WorldVisualGroup : forceRenderingOff
    VisionPresenter --> WallContactPresenter : 闭眼才允许
    WallContactProbe ..> WallContactPresenter : Contact 事件
    WallContactPresenter --> WallOutline : 沿真实墙边取片段
```

`VisionSensor.CanSee` 判定为：视觉组件和感官组件可用、视觉已开、目标 active、全周距离不超过 `_range`（默认 6）、`_blockerMask` 上没有非 Trigger 阻挡。没有视锥、没有屏幕可见性判定；`ignoreObstacles=true` 只跳过遮挡，仍检查其他条件。

`VisionLink` 挂在怪物上，引用**玩家** `VisionSensor`。玩家能看到此怪物时，它才提供玩家位置。这是“玩家看到怪物 → 怪物建立联系”的反向追踪。图像是否显示只跟 `HasVision`，不等于距离/墙体判定：玩家开眼时怪物 Renderer 可启用，但不一定建立追踪。缺少 Observer 会 Warning、怪物一直隐藏且没有目标。

`WorldVisualGroup` 用 `Renderer.forceRenderingOff` 隐藏静态数组及动态注册 Renderer，**不关闭 GameObject、Collider 或 AI**。`VisionLink` 另用 `Renderer.enabled` 保留怪物原有禁用状态；`Door` 也使用 enabled 管开门图像。两套开关分别表达“该物是否显示”和“玩家是否能看普通世界”。动态弹丸、箱子、碎片注册时立即继承当前显隐，避免闭眼生成闪一帧。

撞墙链：玩家 [WallContactProbe](../Assets/Scripts/Player/WallContactProbe.cs) 接收实体碰撞，要求对方 Collider **同对象**有 [WallOutline](../Assets/Scripts/World/WallOutline.cs)，发布首个接触点；墙上 [WallContactPresenter](../Assets/Scripts/World/WallContactPresenter.cs) 只响应自己的墙。它沿 BoxCollider 或 CompositeCollider 的实际外边界绘制局部金线，保留转角，不绘瓦片内部拼接边。默认扩展 0.15 秒、离开 1 秒渐隐；接触中心可 SmoothDamp，跳变则直接定位。视觉开启时即使未填入 VisionPresenter 数组，它也会读取 Probe 上的 SenseController 自行清线。**该反馈不要求触觉解锁。**

[RegionalVisionMask](../Assets/Scripts/World/RegionalVisionMask.cs) 是独立屏幕遮罩：玩家在 `_localArea`、视觉开启、相机为 Orthographic 才启用；sortingOrder=18，位于气味 19、听觉 20/21 下方。它不改变 `VisionSensor.CanSee`，因此画面变暗不自动缩短怪物判定距离。接线需要 player/camera/senses/shader 和有效 Rect；AGENTS 约定仅用于第四关实际浅色地面，本文未实测其场景范围。

## 4. AI：共同移动，不同追踪来源

来源：[EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs)、[IChaseTarget](../Assets/Scripts/AI/IChaseTarget.cs)、[PatrolRoute](../Assets/Scripts/AI/PatrolRoute.cs)、[ContactAttack](../Assets/Scripts/AI/ContactAttack.cs)、[DarknessWatcher](../Assets/Scripts/AI/DarknessWatcher.cs)、[DarknessWatcherPresenter](../Assets/Scripts/AI/DarknessWatcherPresenter.cs)。

```mermaid
classDiagram
    class IChaseTarget {
        <<interface>>
        +TryGetTarget(out Vector2) bool
    }
    class EnemyBrain {
        -ActorMotor2D _motor
        -VisionLink _vision
        -MonoBehaviour _targetSource
        -PatrolRoute _patrol
        -float _stopDistance
        +CurrentState State
    }
    class PatrolRoute {
        -Transform[] _points
        +TargetIndex int
        +CurrentTarget Transform
        +ResetProgress()
        +TryGetOffset(Vector2,out Vector2) bool
    }
    class DarknessWatcher {
        -BoxCollider2D _activityArea
        -VisionSensor _observer
        +IsActivated bool
        +ActivationChanged Action~bool~
        +TryGetTarget(out Vector2) bool
    }
    class ContactAttack {
        -int _damage
        -bool _instantKill
        -DamageSource _damageSource
    }
    class DarknessWatcherPresenter {
        -SpriteRenderer _image
        -SoundEmitter _sound
    }
    IChaseTarget <|.. VisionLink
    IChaseTarget <|.. DarknessWatcher
    EnemyBrain --> IChaseTarget : 每物理步查询
    EnemyBrain --> ActorMotor2D : 共同运动规则
    EnemyBrain --> PatrolRoute : 失联时可选巡逻
    ContactAttack --> Health : 实体接触伤害
    DarknessWatcher --> Health : 激活后的接触致死
    DarknessWatcher --> VisionSensor : 读取开眼状态
    DarknessWatcherPresenter --> DarknessWatcher : ActivationChanged
    DarknessWatcherPresenter --> SoundEmitter : 状态循环声
```

`EnemyBrain` 的 `State` 有 Idle/Chase/Patrol；没有 NavMesh、A*、绕墙或长期目标记忆。Awake 读取 `_targetSource as IChaseTarget`，未填时用 VisionLink。目标无效先 Stop，配置 PatrolRoute 才沿巡逻点走；目标有效则直线追逐，在 `_stopDistance` 内停。接触攻击的停止距离必须小于双方碰撞半径之和，否则逻辑上追到了但物理上永远碰不到。

`PatrolRoute` 按 A→B→C→B→A 往返，点位必须在移动怪物层级之外；空点、重复点做有限跳过。追踪中不推进巡逻索引，因此失联后继续去追逐前的点。EnemyBrain 重新启用会 `ResetProgress`；普通死亡复位通过禁用/恢复 Brain 达到巡逻重置。

普通 `ContactAttack` 在 Enter/Stay 检查对方刚体有可用 PlayerController，然后请求 Health。默认 `_instantKill=true`，按当前生命值致死；**不读触觉、不要求 Chase**，但 Health 的暂停、死亡、受伤保护仍会拒绝。不要将触觉关闭解释成对所有怪物无敌。

暗视觉怪物单独规则：`DarknessWatcher.Evaluate` 用独立矩形 BoxCollider 的 `OverlapPoint` 判断**玩家中心**是否在区内；区内关眼会激活，重新开眼不解除，离区/玩家不可用才失活。其 `IChaseTarget` 不查 VisionSensor.Range 或墙体；移动仍会受实体墙碰撞。只有激活后与玩家实际实体接触才以 `StoneAngel` 请求致死，不隔墙远距伤害。组件监听 Health.Died，自行回 Awake 位置；PlayerRespawn 刻意跳过它，防止双重复位。

Inspector：暗视觉怪物的 `EnemyBrain._targetSource` 应为实现接口的 `DarknessWatcher`；活动矩形应独立于移动怪物；`VisionLink` 仍存在以负责图像开关。`DarknessWatcherPresenter` 只换 idle/active Sprite、选择 AudioCue 或直接 Clip 并交给 SoundEmitter 循环。空 Clip 仍可能产生红色方向声纹，实际播放由听觉表现层处理。

## 5. 触觉与生命：碰撞许可和伤害许可分开

来源：[TouchInteractor](../Assets/Scripts/Player/TouchInteractor.cs)、[PushableBox](../Assets/Scripts/World/PushableBox.cs)、[TouchDamageReceiver](../Assets/Scripts/Player/TouchDamageReceiver.cs)、[Health](../Assets/Scripts/World/Health.cs)。

```mermaid
classDiagram
    class TouchInteractor {
        -SenseController _senses
        -Collider2D[] _playerColliders
        -HashSet~Collider2D~ _deferred
        -float _pushSpeed
        -float _pushDistance
        +Refresh()
    }
    class PushableBox {
        +Active IReadOnlyList
        +RegistryChanged Action
        +Colliders Collider2D[]
        +IsPushing bool
        +TryPush(Vector2,float,float) bool
        +TryPushAwayFromObstacles(Vector2,float,float) bool
    }
    class TouchDamageReceiver {
        +IsTangible bool
        +LastProjectileWasRain bool
        +ProjectileDamageApplied Action~bool~
        +RainDamageApplied Action~bool~
        +ReceiveProjectile(int,bool) bool
    }
    class Health {
        +CurrentHealth int
        +MaxHealth int
        +IsDead bool
        +IsInvulnerable bool
        +LastDamageSource DamageSource
        +Damaged Action
        +Died Action
        +Revived Action
        +TryApplyDamage(int,float,DamageSource) bool
        +TryEndLife() bool
        +Revive(float)
    }
    TouchInteractor --> SenseController : 只看 Touch
    TouchInteractor --> PushableBox : Active 和 RegistryChanged
    TouchInteractor ..> Physics2D : IgnoreCollision 逐碰撞对
    PushableBox --> Rigidbody2D : 受控短推与普通物理
    TouchDamageReceiver --> SenseController : Touch 伤害门控
    TouchDamageReceiver --> Health : 统一生命
```

`TouchInteractor` 只修改玩家非 Trigger Collider 与箱子非 Trigger Collider 的 IgnoreCollision 对。关触觉忽略；开触觉若仍重叠，`_deferred` 保留忽略，直至真正分离后恢复。这避免 Physics2D 解穿透把玩家弹飞。它每个 FixedUpdate 重新核对，也订阅箱子注册变化与 SenseChange。

开启触觉时发现重叠箱子，会以当前 `FacingDirection` 请求短推。`PushableBox.TryPushAwayFromObstacles` 在 16 个方向扫掠，按障碍距离计算逃离偏好，再按空间与原朝向评分；没有空间则不强挤，玩家仍能走出。默认推速 3、距离 0.65 在玩家端；箱子 `_pushSkin` 默认 0.01、探测距离 0.75。箱子 FixedUpdate 用真实已移动距离扣预算，Collider.Cast 按本层碰撞掩码限距，再写 Dynamic velocity，遇阻停。不是瞬移、不是积累冲量；短推之外仍能被玩家/怪物普通物理推动。

箱子自身始终实体，可压板、挡弹和参与门洞防夹；缺少 WorldVisualGroup 时箱子 Renderer 会被隐藏，因此新放箱子要检查父组或 `_worldVisuals`。禁用 TouchInteractor 会恢复当下可用碰撞对，不应把整个玩家触觉组件作为常规感官开关。

### 三条不同伤害通道

| 危险 | 上游入口 | 是否要求触觉开启 | 拒绝伤害之后的行为 |
| --- | --- | --- | --- |
| 普通环境弹丸 | `TouchDamageReceiver.ReceiveProjectile` | 是，并要求玩家可用且未死 | 虚化返回 false，弹丸继续穿过；无敌但实体返回 true，挡掉弹丸 |
| 普通怪物/暗视觉怪物实体接触 | `ContactAttack` / `DarknessWatcher` → `Health.TryApplyDamage` | 否 | Health 无敌期间不扣血；Stay 可在保护结束后再次请求 |
| 区域噪声满负荷 | `HearingNoiseLoad` → `Health.TryApplyDamage` | 否，要求听觉暴露 | 负荷维持满，后续帧继续请求，直至被接受或脱离暴露 |

`Health` 默认最大生命 1，实际关卡可配置 3；初始化懒执行。伤害拒绝条件：暂停、Health 禁用、amount≤0、已死或 `Time.time < _protectedUntil`。接受后先减血、记 `LastDamageSource`、发 `Damaged(applied, source)`，血为 0 再发 `Died`；订阅者不会收到同一次无敌挡弹。非致命伤才设置本次保护。

`TryEndLife` 供主动 Retry，绕过无敌但仍要求可用、未暂停且未死，不发 Damaged。`Revive` 满血、设置保护并发 Revived。`DamageSource` 包含 Other/Projectile/StoneAngel/SnowGuard/SnowLost，主要供死亡表现选择，不是另一套独立伤害规则。

`TouchDamageReceiver` 在 Health 成功扣血后才发 `ProjectileDamageApplied(isDead)`，雨滴还发 `RainDamageApplied(isDead)`。其中事件参数代表“是否致命”，不是“是否成功”；成功已由事件本身表达。由于 Health.Died 在 TryApplyDamage 内先发出，致命弹丸的这两个额外事件可能发生在死亡流程已关闭感官之后，消费方应以参数和 Health 状态为准。

## 6. 压力板、门、密码与双板蓄力

来源：[ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs)、[PressurePlate](../Assets/Scripts/World/PressurePlate.cs)、[Door](../Assets/Scripts/World/Door.cs)、[DualPlateCharge](../Assets/Scripts/World/DualPlateCharge.cs)、[PasswordTerminal](../Assets/Scripts/World/PasswordTerminal.cs)。

```mermaid
classDiagram
    class ActorOverlapArea {
        -BoxCollider2D _area
        +HasActor() bool
    }
    class PressurePlate {
        -ActorOverlapArea _area
        -Door _door
        +IsPressed bool
        +PressedChanged Action~bool~
    }
    class Door {
        -Collider2D _blocker
        -ActorOverlapArea _clearance
        -HashSet~PressurePlate~ _sources
        +IsOpen bool
        +IsPermanentlyUnlocked bool
        +OpenChanged Action~bool~
        +PermanentlyUnlocked Action
        +SetSignal(PressurePlate,bool)
        +UnlockPermanently()
    }
    class DualPlateCharge {
        -PressurePlate _plateA
        -PressurePlate _plateB
        -PlayerController _player
        -Door _door
        +PressedPlateCount int
        +IsActivated bool
        +IsCharging bool
        +IsCompleted bool
        +Progress float
        +Completed Action
        +RestoreCompleted()
    }
    class PasswordTerminal {
        -Door _door
        -string _password
        -int[] _digits
        +EnteredCode string
        +IsUnlocked bool
        +IsReady bool
        +StepDigit(int,int)
        +TryUnlock() bool
    }
    PressurePlate --> ActorOverlapArea
    PressurePlate --> Door : 可选，多个源为 OR
    Door --> ActorOverlapArea : 独立防夹区域
    DualPlateCharge --> PressurePlate : 两个不同输入
    DualPlateCharge --> SenseController : 区内 Touch 蓄力
    DualPlateCharge --> Door : 完成永久开门
    PasswordTerminal --> Door : 正确密码永久开门
```

`ActorOverlapArea` 每次 OverlapCollider 查询真实占用，不依赖 Exit；接受非 Trigger Collider，其 attachedRigidbody 必须 simulated，且刚体对象有 `ActorMotor2D` 或 `PushableBox`。停止移动/禁用 AI 不会失去重量。它缓存刚体对应组件，减少重复 GetComponent。

`PressurePlate` 每物理步查占用，通知可选 `_door.SetSignal(this, IsPressed)`，状态改变才发事件。多个板直接接同一个 Door 是 **OR 任一按下**；不要把它当 AND。禁用板会撤销信号并发必要的松开事件。

`Door` 有普通开启与永久开启两种：`IsOpen = 永久解锁 || 信号源非空 || (上一刻已开 && 防夹区有人)`。**已关门不会因靠近而自动开**，防夹仅延长已开的门。OnEnable 先安全开一次，首次物理检查后按规则关；初始化安全放行不发机关音。OnDisable 清普通信号并安全放行，永久解锁保持本局。`UnlockPermanently` 会立即开，首次才发 PermanentlyUnlocked。

`DualPlateCharge` 的两个原板都按下才 `IsActivated`；在激活状态、玩家真实 Collider 重叠蓄力区且触觉开启才增长，默认 5 秒；离区/关触觉默认 3 秒退回；任一板失活立即清零，未完成死亡清零。满进度且目标 Door 可用时永久开门并发 Completed；完成后不因死亡失去本局结果。`RestoreCompleted` 本身只恢复完成标记，门的永久状态由存档中的门状态另行恢复，调用者不能只恢复一边。

Inspector 必需：两个**不同** PressurePlate、Player、Door、Trigger BoxCollider2D。**这两个 PressurePlate 自己的 `_door` 应留空**，否则任一板会绕过蓄力直接开门。`ChargeAreaVisual` 独立读取真实 BoxCollider size/offset，激活才画线，随 Progress 明暗；不要求视觉，不能放进普通 WorldVisualGroup 隐藏表。

`PasswordTerminal` 只维护四位数字、密码和目标 Door，不读输入、不暂停、不画 UI。数字默认 0000，`StepDigit` 用模 10 环绕；密码是字符串，保留前导 0。UI 关闭/输错不清输入；正确时调用 Door.UnlockPermanently。`IsUnlocked` 读取门的永久状态，没有另一份解锁标记。终端注册到静态 Active 集合供 InteractionController 查最近可交互对象。

表现来源：[ChargeAreaVisual](../Assets/Scripts/World/ChargeAreaVisual.cs)、[CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs)、[PropAppearance](../Assets/Scripts/World/PropAppearance.cs)、[MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs)。前两种换图脚本仅读取机关和原 Renderer 状态；逻辑根与 Visual 子对象分工，不逐帧覆盖机关 Transform。`MechanismSoundRelay` 订阅 PressedChanged/OpenChanged，仅 true 时发一次 SoundEmitter，松开/关门不在这里发声。

## 7. 天气弹丸：实际命中核心与无碰撞外观

来源：[AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs)、[AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs)、[AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs)、[ProjectileEnvironmentCollision](../Assets/Scripts/World/ProjectileEnvironmentCollision.cs)、[PressurePlateWeather](../Assets/Scripts/World/PressurePlateWeather.cs)、[LevelProjectileActivation](../Assets/Scripts/World/LevelProjectileActivation.cs)。

```mermaid
classDiagram
    class LevelProjectileActivation {
        -PlayerRespawn _respawn
        -LevelGroup[] _levels
        +ActiveLevelIndex int
    }
    class PressurePlateWeather {
        -DualPlateCharge _source
        -GameObject _rain
        -GameObject _snow
        -GameObject _petals
        +CurrentWeather int
    }
    class AmbientProjectileEmitter {
        -AmbientProjectile _prefab
        -WorldVisualGroup _worldVisuals
        -int _maxAlive
        +AliveCount int
        +Emitted Action
        +Emit() AmbientProjectile
    }
    class AmbientProjectile {
        -Vector2 _velocity
        -float _remaining
        +IsFlying bool
        +IsRain bool
        +Velocity Vector2
        +Launch(...)
        +SetFlightBounds(Rect)
    }
    class AmbientProjectileVisual {
        +Begin(...)
        +BreakApart() float
        +Finish(bool)
    }
    class ProjectileEnvironmentCollision {
        +EnvironmentBlocksProjectiles bool
    }
    LevelProjectileActivation --> PlayerRespawn : CheckpointChanged
    LevelProjectileActivation --> PressurePlateWeather : 启停天气根
    PressurePlateWeather --> DualPlateCharge : 读取板数量
    PressurePlateWeather --> AmbientProjectileEmitter : 切三组根对象
    AmbientProjectileEmitter ..> AmbientProjectile : Instantiate / Launch
    AmbientProjectile --> AmbientProjectileVisual
    AmbientProjectile --> ProjectileEnvironmentCollision : 命中时读当前开关
    AmbientProjectile --> TouchDamageReceiver : 实体玩家接受命中
    AmbientProjectileVisual --> WorldVisualGroup : 动态注册
```

发射器与弹丸都不读取感官；世界继续模拟，玩家感官只影响看见和是否能受触觉伤害。发射器按 `Time.time` 间隔，每批 `_particlesPerEmission`，默认最大存活 64、找 12 次生成空位、检查同发射器飞行弹丸的最小间隔。实例不成为发射器子对象，切天气禁用发射组时旧弹丸仍运行；真正销毁发射器时其 OnDestroy 会销毁自己记录的弹丸。

方向继承发射器 Z 旋转和散角，**不继承缩放**。配置飞行矩形时会转成世界轴对齐 Rect，因而旋转发射区的回收范围是包围矩形，不是旋转多边形。`_live` 清理发生于 Update；`AliveCount` 代表列表数量，也包含暂留碎散实例，不单是 IsFlying 数量。

弹丸自身不带物理 Collider，以 FixedUpdate 实现：先 `OverlapCircle` 处理生成在实体内，再 CircleCast 扫过**完整本步路径**，按距离排序逐个 TryImpact；命中虚化玩家返回 false 后继续同一段查询后方箱子/环境。碰撞查询排除 Trigger，受 `_hitLayers` 限定。命中玩家需要 TouchDamageReceiver 接受，命中箱子始终销毁；其余实体是否挡弹由 WorldVisualGroup **同对象**的 ProjectileEnvironmentCollision 决定，缺少统一组件才使用 `_onlyPlayerAndBoxes` 后备值。统一组件禁用时其属性返回 false。运行中改开关立即作用在已发射弹丸上。

弹丸图像可横摆/自转但不偏移命中中心；碎散无伤害。视觉尺寸 `_dimensions` 和命中 `_hitRadius` 分别配置，换图不能假定命中半径自动跟图片改变。寿命或超出 Rect 自然回收。

`PressurePlateWeather` 只读 `DualPlateCharge.PressedPlateCount`：0 雨、1 雪、2 `_petals`；最后一个字段保留兼容旧序列化，实际第五关可以接星芒组，不代表仍是花瓣。松板实时回退，不受蓄力完成影响。三个根只放发射器，不能放怪物、关卡或机关逻辑。

`LevelProjectileActivation` 的嵌套 `LevelGroup` 有 `_entryPoints`、`_resumePoints`、`_weatherRoots` 与初始 active 快照。普通检查点只匹配 entry；初始化/读档才额外匹配 resume。未知检查点在已有 active 关卡时保持当前组；首次无法识别则全部停发。启用目标组也尊重 Awake 记录的初始禁用值，不会擅自恢复作者手动关的发射器。它只控制新生成，不清在场弹丸。

星芒来源：[StarProjectileVisual](../Assets/Scripts/World/StarProjectileVisual.cs)、[StarParticleField](../Assets/Scripts/World/StarParticleField.cs)。星核仍是原 AmbientProjectile；前者替换横摆/自转，按真实位移留下 TrailRenderer 与细星屑，每帧最多补 16 次采样、跳变≥2 时断尾。后者按 WorldVisualGroup 共享一个 ParticleSystem，上限 4096、世界空间、碰撞/Trigger 模块关闭；命中后 Trail 脱离主体渐隐，粒子不会延长伤害。普通雨雪花瓣不经这个星芒分支。

## 8. 听觉：世界声场、接收、播放、风险各有一层

来源：[SoundEvent](../Assets/Scripts/World/SoundEvent.cs)、[SoundField](../Assets/Scripts/World/SoundField.cs)、[SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs)、[HeardSound](../Assets/Scripts/Senses/HeardSound.cs)、[HearingSensor](../Assets/Scripts/Senses/HearingSensor.cs)、[HearingPresenter](../Assets/Scripts/Player/HearingPresenter.cs)、[HearingNoiseArea](../Assets/Scripts/World/HearingNoiseArea.cs)、[HearingNoiseLoad](../Assets/Scripts/Player/HearingNoiseLoad.cs)、[HearingNoisePresenter](../Assets/Scripts/Player/HearingNoisePresenter.cs)。

```mermaid
classDiagram
    class SoundEmitter {
        +SourceId int
        +IsLooping bool
        +EmitOnce()
        +StartLoop()
        +SetLoopClip(AudioClip,float)
        +Stop()
    }
    class SoundField {
        +Events IReadOnlyList
        +Emit(...)
        +MoveSource(int,Vector2) bool
        +Stop(int)
    }
    class SoundEvent {
        <<readonly struct>>
        +SourceId int
        +Sequence long
        +Position Vector2
        +Radius float
        +Loudness float
        +StartedAt float
        +Duration float
        +Loop bool
        +Clip AudioClip
    }
    class HearingSensor {
        +IsListening bool
        +Invalidated Action
        +Collect(List~HeardSound~)
    }
    class HearingPresenter {
        +Clear()
        +SetUnlockProgress(float)
    }
    class HearingNoiseLoad {
        +Load float
        +CurrentArea HearingNoiseArea
        +IsExposed bool
        +IsCritical bool
    }
    class HearingNoiseArea {
        +Active IReadOnlyList
        +LoadPerSecond float
        +Overlaps(Collider2D[]) bool
        +GetCallGap(float) float
    }
    SoundEmitter --> SoundField
    SoundField *-- SoundEvent : 容量默认 64
    HearingSensor --> SoundField : 只读收集
    HearingSensor --> SenseController
    HearingPresenter --> HearingSensor : 最强六路
    HearingPresenter --> HearingNoiseLoad : 音量压低
    HearingNoiseLoad --> HearingNoiseArea : 重叠取最强
    HearingNoiseLoad --> Health : 负荷满请求致死
    HearingNoisePresenter --> HearingNoiseLoad : 只表现
```

世界声源不会因玩家关闭听觉而停止。`SoundEmitter` 发布到 `_field`，`SourceId=GetInstanceID`；同一源 Emit 会替换自己的旧事件、Sequence 增长；字段最多保留 `_capacity`（默认 64）。非循环按 Time.time 到期，循环靠 Stop；移动循环在 LateUpdate 更新位置，若声场曾清空则补回。空 Clip 仍代表世界声音事件，供弧线等信息表现。

音频选择：直接 `_clip` 优先，其次 SfxLibrary/_cueId；PlaybackGain 仅影响播放，不改变声场 Loudness/Radius。`HearingSensor.Collect` 必须听觉开启，按 `Loudness * Clamp01(1-distance/radius)^2` 衰减，**完全不做墙体遮挡/衰减**，按强度降序、同强度 SourceId 排序。

HearingPresenter 运行时创建 6 个 AudioSource+LineRenderer 声部，保留最强六路；声音按世界原 StartedAt 定位当前播放进度，重开听觉不会从头重播已发生声音。panStereo 用相机右向与声源方向点积，音量叠加 EffectsVolume、PlaybackGain、距离强度、短声包络与噪声压低；觉醒时可暂用 unscaled clock 和 ignoreListenerPause 淡入真实声源。同位置画圆环，不虚构方向；声纹不受视觉关闭影响。GameplayAudioDirector 可以使第一关声音输出 mute，仍保留声场与声纹。

噪声是另一条独立风险：`HearingNoiseArea` 只登记区域、过载秒数/Clip/死亡来源；`HearingNoiseLoad` 每帧真实重叠选择 LoadPerSecond 最大的一处，不累加重叠区。区内听觉开才增加，默认 8 秒满；离区/关听觉按默认 6 秒回零，不因快速切换清空。满负荷直接按当前生命请求 Health 伤害，不走触觉。Revived 清零；Time.timeScale≤0 不推进。

HearingNoisePresenter 不扣血，显示最多 16 段红弧随残余负荷淡出；关听觉立即停其音频，但弧线可残留。RepeatCalls 模式完整播完一声后，只缩短声间 gap，不叠音不改 pitch；暂停不误判声部结束。它还保留 OnGUI 临界文字（默认阈值 0.75），这是代码里的实际 UI 路径，不应假定整个项目全无 IMGUI。

## 9. 嗅觉：历史数据一直生成，显示随感官变化

来源：[ScentTrail](../Assets/Scripts/World/ScentTrail.cs)、[ScentTrailEmitter](../Assets/Scripts/Player/ScentTrailEmitter.cs)、[ScentMarker](../Assets/Scripts/World/ScentMarker.cs)、[SmellPresenter](../Assets/Scripts/Player/SmellPresenter.cs)。

```mermaid
classDiagram
    class ScentTrailEmitter {
        -ScentTrail _trail
        -Rigidbody2D _body
        -float _spacing
        +BreakTrail()
    }
    class ScentTrail {
        +Samples IReadOnlyList
        +Lifetime float
        +Capacity int
        +Record(Vector2,Vector2)
    }
    class Sample {
        <<readonly struct>>
        +Position Vector2
        +Direction Vector2
        +CreatedAt float
        +Id int
    }
    class ScentMarker {
        +Active IReadOnlyList
        +MarkerShape Shape
        +Hint string
        +HintRange float
        +PointCount int
        +GetPoint(int) Vector2
        +ClosestPoint(Vector2) Vector2
        +InView(Camera,Vector2,float) bool
    }
    class SmellPresenter {
        +BecameVisible Action
        +SetUnlockRadius(float)
    }
    ScentTrailEmitter --> ScentTrail : 按真实移动采样
    ScentTrail *-- Sample
    SmellPresenter --> ScentTrail : 读取未过期历史
    SmellPresenter --> ScentMarker : 永久关卡线索优先
    SmellPresenter --> SenseController : Smell 仅控制显示
```

Emitter 在 LateUpdate 采样刚体实际移动，默认每 0.18 世界单位；不读嗅觉开关，静止不堆积。玩家不可用/死亡/刚体停止模拟会断采样；单帧位移>2 也断；PlayerRespawn 的显式 Teleport 无论距离都调用 BreakTrail，避免传送补出长线。旧记录不因死亡清空，继续自然过期。

ScentTrail.Sample 保存位置、方向、创建时间、递增 Id；默认寿命 15 秒、容量 512，容量属性限制 16～2048。超过容量丢最旧，Update 删除过期前缀；**实际场景可能设置更长寿命**，本文默认不是场景实测值。

ScentMarker 是静态 Point/Path 线索，局部坐标点随父 Transform 转换，不占轨迹容量；ClosestPoint 查路径最近线段点，InView 用相机视口和半径余量。不查墙，因此关眼也能闻、隔墙能闻。

SmellPresenter 自建一个最多 8192 粒子的无自动 emission 系统，每 LateUpdate 重建本帧可见薄雾。先画固定线索，后倒序画历史轨迹，按网格只画最新一点，减少长轨迹叠浓；这只是显示抑制，不删除世界记录。默认 0.3 秒开关渐隐，画面外不画；`SetUnlockRadius` 在演出中限制**真实气味**显示半径并用 unscaled clock，不新增假气味。BecameVisible 在从无可见线索变为有线索时发布。

当前这些类没有嗅觉追踪 AI，也没有除玩家外其他角色的历史轨迹生成器；不要把设计大纲中的未来能力写成已实现。

## 10. 死亡、检查点、传送和区域循环

来源：[PlayerRespawn](../Assets/Scripts/Player/PlayerRespawn.cs)、[PlayerCameraFollow](../Assets/Scripts/Player/PlayerCameraFollow.cs)、[LevelEnd](../Assets/Scripts/World/LevelEnd.cs)、[RespawnPointTrigger](../Assets/Scripts/World/RespawnPointTrigger.cs)、[RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs)、[CheckpointTransferSequence](../Assets/Scripts/World/CheckpointTransferSequence.cs)、[RectangularWrapArea](../Assets/Scripts/World/RectangularWrapArea.cs)。

```mermaid
classDiagram
    class PlayerRespawn {
        -Health _health
        -PlayerController _player
        -Rigidbody2D _body
        -Transform _respawnPoint
        +IsRespawning bool
        +IsTransitioning bool
        +IsRetrying bool
        +CurrentRespawnPoint Transform
        +PositionRevision int
        +CheckpointChanged Action
        +TryRetry() bool
        +TrySetRespawnPoint(PlayerController,Transform) bool
        +TryActivateCheckpoint(PlayerController,Transform,Action) bool
        +RestoreCheckpoint(Transform) bool
        +TryTransfer(PlayerController,Transform,LevelEnd) bool
        +TryRelocate(PlayerController,Vector2) bool
    }
    class LevelEnd {
        -Transform _destination
        +Trigger Collider2D
    }
    class RespawnPointTrigger {
        +IsActivated bool
        +RestoreActivated()
    }
    class CheckpointTransferSequence {
        <<abstract>>
        +CanPlay(LevelEnd) bool
        +FinishedNormally bool
        +OnStarted(LevelEnd)
        +PlayBeforeCommit(LevelEnd) IEnumerator
        +OnCommitted(LevelEnd)
        +ResolveMessages(...) IEnumerable
        +Clear()
    }
    class ICheckpointTransferStory {
        <<interface>>
        +OnTransferCommitted(LevelEnd)
        +GetTransferMessages(...) IEnumerable
    }
    LevelEnd --> PlayerRespawn : TryTransfer
    RespawnPointTrigger --> PlayerRespawn : TryActivateCheckpoint
    RectangularWrapArea --> PlayerRespawn : TryRelocate
    PlayerRespawn --> Health : Died / Revive
    PlayerRespawn --> RespawnTransition : 目标点配置
    PlayerRespawn --> CheckpointTransferSequence : 演出扩展点
    CheckpointTransferSequence --> ICheckpointTransferStory : 可选本关故事
    PlayerRespawn --> PlayerCameraFollow : SnapToTarget
```

| 路径 | 位置/检查点 | 生命与感官 | 世界/暂停 |
| --- | --- | --- | --- |
| 正常死亡 | 当前检查点；PositionRevision++ | 满血，已解锁保留、全部关闭 | 旧怪物复位；箱子、拾取、永久门不复位；等待死亡表现 |
| `TryRetry` | 同死亡 | 同死亡，绕过受伤保护发 Died | IsRetrying 让表现识别主动重试 |
| `TrySetRespawnPoint` | 只改检查点，不移动 | 不变 | 同步，不播过渡；发 CheckpointChanged |
| `TryActivateCheckpoint` | 只改检查点，不移动 | 不变 | 可播放目标过渡；提交时消费一次性 Trigger |
| `TryTransfer` | 目标点传送，并设为新检查点 | 保持当前生命与感官 | 可播过渡；不重置关卡世界 |
| `RestoreCheckpoint` | 读档定位检查点 | 满血，解锁另由存档恢复、开关全关 | 不发 Died，不播普通检查点过渡 |
| `TryRelocate` | 普通区域位移，不改检查点 | 不变，保留速度 | 断气味、镜头 Snap，不重置敌人 |

PlayerRespawn.Awake 必需 `_health/_player/_motor/_body/_senses/_cameraFollow/_respawnPoint`；任何缺失都会 Error 并禁用。它只在开局扫描一次同场景 EnemyBrain（包含 inactive），缓存初始 pose，并排除带 DarknessWatcher 的对象。运行中动态新增普通怪物不会自动进入这个缓存，这是扩展时要补的边界。

死亡事件的顺序：标记 IsRespawning → 记玩家 enabled/simulated → 禁用 Controller、停 Motor、暂停玩家刚体模拟 → 逐项关已解锁感官 → 清撞墙反馈 → 停旧怪物并记本次 enabled/simulated → 等待 `_deathDelay` 和 DeathTextRelay.BlocksRespawn → 传送玩家、复位怪物 → Health.Revive（默认保护 1 秒） → 恢复模拟、SyncTransforms、镜头 Snap、恢复 Controller。默认死亡等待 0.65 秒；某些黑场伤害来源使用 realtime 等待以配合表现暂停。组件中途禁用会 StopAllCoroutines 并收尾，避免永久冻结。

传送入口会校验玩家身份、可操作、同场景目标、目标不在玩家子层级、同帧不可重复提交；LevelEnd 和 RespawnPointTrigger 收到 Enter 后还核验**当前真实重叠**，排除旧位置残留回调。落点重叠到 LevelEnd 时记入 `_arrivalEnds`，必须离开才允许再次进入，防往返弹跳。统一 Teleport 同步刚体与 Transform、清速度并断气味；TryRelocate 再恢复之前速度。

目标点有有效 RespawnTransition 且常驻 CheckpointTransitionPresenter ready 才走可视过渡：先占用 IsTransitioning、保存旧暂停值、Time.timeScale=0/Listener.pause=true → Cover 完全遮住 → 可选 Sequence.PlayBeforeCommit → 再验证未取消 → Commit → 可选 OnCommitted → 消息 → Reveal → Clear/恢复旧暂停值。没有配置沿用即时提交。剧情组件实现 `ICheckpointTransferStory` 只负责次数与文案，不能再建一套传送/暂停；取消时不会误报成功落地。

RectangularWrapArea 以玩家中心本地坐标越过矩形来映射两轴，保留越界余量，可一次处理角落；仅从内部出去才 wrap，读到 PositionRevision 变化会重建 inside 状态，因此外部重生/传送不被旧区域拉回。它不生成迷宫、不改检查点、不处理怪物。

## 11. 对话与提示：交互、内容、会话、显示各层分工

来源：[DialogueFlow](../Assets/Scripts/World/DialogueFlow.cs)、[DialogueLine](../Assets/Scripts/World/DialogueLine.cs)、[SingingNpc](../Assets/Scripts/World/SingingNpc.cs)、[DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs)、[NpcDialogueOverride](../Assets/Scripts/World/NpcDialogueOverride.cs)、[NpcSmellDialogue](../Assets/Scripts/World/NpcSmellDialogue.cs)。

- InteractionController 在 `_talkRange` 内 OverlapCircle 找非 Trigger NPC，Linecast `_interactionBlockers` 排除隔墙交谈；PasswordTerminal 通过 Active 集合竞争同一最近距离。无听觉不阻止开始交谈，但只显示 `SingingNpc.UnheardDialogue = "............"`，不泄露主角回应。
- SingingNpc 拥有内容和歌声状态，不判断玩家距离。开始会话停 SoundEmitter 循环并发 ConversationStarted；结束恢复循环并发 ConversationEnded(completed)。内容优先级为：有效 NpcDialogueOverride → 嗅觉**已解锁**的 NpcSmellDialogue → `_lines` → 兼容旧 `_dialogue` 字符串。嗅觉开关不影响已解锁台词；听觉理解门控在会话入口处理。
- DialogueFlow 是当前统一会话暂停持有者，阶段 Idle/MovingIn/Reading/MovingOut/Finishing；保存旧 timeScale、Listener 和音乐例外，停 Motor，只隐藏配置 Canvas.enabled。NpcDialogueView 负责逐字与渐隐；Flow 在暂停中专门采 E/调用 Advance，因此不依赖已经被 Time.timeScale 门控的 PlayerController 输入。
- Advance 起始帧不推进、同帧只处理一次；文字未打完先 CompleteLine，再按才下一句；最后渐隐，必要时镜头返回后完成。完成的区域才 MarkCompleted；中断会 CancelAndRestore 镜头、还原 Canvas/音乐/暂停，未消费区域完成标记。
- DialogueTrigger 用 Enter/Stay 加 Update 复核真实重叠；可要求视觉，关闭时等待且不消费；忙碌时等可开始，已成功开始但中断后要离开再进，防止每帧强制重播。RestoreCompleted 只改状态不再发事件。
- InteractionController 保留 `_dialogueFlow==null` 的旧 NPC 交互退路：在自己 `_speaker` 和 `_lineIndex` 中推进。此兼容路径与统一 Flow 的暂停/镜头能力不同，新场景应明确接入哪条路径，不能仅因为“能显示文字”就认定使用统一会话。

提示脚本的真正触发依据：

| 类 | 触发/一次性 | 与主系统关系 |
| --- | --- | --- |
| [ScreenTextTrigger](../Assets/Scripts/World/ScreenTextTrigger.cs) | 区域首次有效进入；多个玩家 Collider 合并；可 `_once` | 调 ScreenTextCue.TryPlay，不持有会话暂停 |
| [FirstRainHitHint](../Assets/Scripts/World/FirstRainHitHint.cs) | 真实非致命 RainDamageApplied，默认延后 0.5 秒；暂停/命中当帧不计时；死亡/复活取消待播 | 申请原 DialogueFlow，出现时立即消费 DialogueTrigger 完成令牌；空 `_line` 不触发 |
| [StoneAngelEncounterHint](../Assets/Scripts/World/StoneAngelEncounterHint.cs) | 首次 VisionSensor 真能看到配置的任一 DarknessWatcher，且字幕空闲 | ScreenTextPresenter 成功接受后 MarkCompleted，不额外暂停 |
| [StarWeatherCenterHint](../Assets/Scripts/World/StarWeatherCenterHint.cs) | 天气确实启用且为 2、双板激活、玩家可操作、字幕空闲，默认等 0.4 秒 | 若已充能/完成则跳过；本场景 `_shown`，无独立存档字段 |
| [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | 当前检查点按真实死亡计数，可最少次数/需解锁视觉/只显示一次 | 提供文本给原死亡字幕，不负责重生；计数为运行时字段 |

## 12. 开场交接、动画和纯美术组件

[LevelFlow](../Assets/Scripts/World/LevelFlow.cs) 状态是 Opening → ApproachWall → ContactPause → Playing。Awake 根据 SaveSession launch request 判断是否跳开场，设置开场 spawn/出口速度，先隐藏玩家和 World；开场释放时启用这两个根，立刻 `PlayerCameraFollow.BeginFollowing` 记录构图偏移，再让 Motor 自动朝 ArrivalWall 走。撞到指定墙后短暂停；6 秒未撞也兜底进入 Playing，最终启用 PlayerController 并发 GameplayStarted。**不能把必须常驻的 UI/会话/暂停控制器收进被隐藏的 World 根。**

| 类 | 负责 | 关键合同/边界 |
| --- | --- | --- |
| [PlayerAppearance](../Assets/Scripts/Player/PlayerAppearance.cs) | 开眼 Sprite、闭眼 Diamond | `_senses/_diamond` 必填；没有 visionSprite 时保留菱形；Animator 存在时不覆盖其 sprite，只有 Renderer 显隐；觉醒压缩只改图片/菱形点位 |
| [PlayerWalkAnimator](../Assets/Scripts/Player/PlayerWalkAnimator.cs) | 玩家实际位移 → 四向动画 | 参数 `Direction` int（0下/1上/2左/3右）、`Walking` bool；FixedUpdate 采上一步解算位移，PositionRevision 排除传送；疾跑乘动画速度，不改碰撞 |
| [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | 可复用角色实际位移 → 四向动画 | 参数 `IsMoving` bool、`FacingX/FacingY` float；与上一个脚本**不是同一 Animator Controller 合同**；Normal 时间、AlwaysAnimate、rootMotion=false |
| [PlayerCameraFollow](../Assets/Scripts/Player/PlayerCameraFollow.cs) | 带固定构图偏移的 SmoothDamp | BeginFollowing 才建立 target/offset；SnapToTarget 清速度，无目标时不动作；暂停时不平滑 |
| [PlayerHealthPresenter](../Assets/Scripts/Player/PlayerHealthPresenter.cs) | 可选调试生命框 | `_showDebugHealth` 默认 false，OnGUI，不控制血量 |
| [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | 两个 LineRenderer 的菱形/柔光/呼吸 | PresentationScale 只改点，不缩放玩家根；无 Material 不创建线 |
| [CartoonAnimatedTile](../Assets/Scripts/World/CartoonAnimatedTile.cs) | Tile 帧动画 | 继承 Unity Tile；两帧以上才动画，animationStartTime=0，默认 4FPS，同组不随机错帧 |
| [CourtyardSunlight](../Assets/Scripts/World/CourtyardSunlight.cs) | 庭院灯光轻摆/强度、范围内 Volume | 视觉控制 Light2D.enabled，离开 worldBounds 不带走后处理；禁用恢复初始灯位置/强度 |
| [CourtyardSunShafts](../Assets/Scripts/World/CourtyardSunShafts.cs) | 真 Light2D 光带、薄雾共参数、人物区域材质 | ExecuteAlways；裁剪光带到 bounds；运行时随视觉调强度、按角色位置切材质；不是 AI 视觉遮挡或游戏规则 |

两套四方向 Animator 都在仓库，本文仅确认代码同时存在，未逐个检查场景/Prefab 的实际挂载。接新角色时先查它使用哪套参数，不要同时挂两套驱动再尝试修 Animator 参数。

## 13. 生命周期与事件速查

下表的顺序值是 `[DefaultExecutionOrder]`，表示相同生命周期中的相对顺序；它不能把 Update 与 FixedUpdate 排成跨阶段绝对顺序。

| 顺序 | 类 | 原因 |
| --- | --- | --- |
| -200 | TouchInteractor | 物理前刷新玩家/箱子碰撞许可 |
| -110 | DarknessWatcher | 暗视觉激活/目标规则提前 |
| -100 | EnemyBrain | 本物理步先产移动意图，再由默认顺序 ActorMotor2D 写速度 |
| 50 | PressurePlate、PlayerWalkAnimator | 压力板读真实占用；动画采上一物理步位移 |
| 75 | DualPlateCharge | 读本步板状态，先于 Door 判断 |
| 100 | Door、DialogueFlow、FourDirectionAnimator、RectangularWrapArea | 门读源和防夹；其余按各自生命周期工作 |
| 600 / 610 | CartoonCourtyardMechanismVisual / PropAppearance | LateUpdate 最后跟随机关图像结果 |
| 1000 | RegionalVisionMask | 镜头跟随后更新遮罩 |

| 发布者 | 事件 | 主要已读消费方 / 含义 |
| --- | --- | --- |
| SenseController | Changed(SenseChange) | VisionSensor/Presenter、HearingSensor、TouchInteractor、PlayerAppearance、灯光、DialogueFlow 等；先改状态后通知 |
| VisionSensor | Invalidated / VisionStateChanged | VisionLink；关眼立即打断目标并管理图像 |
| VisionLink | Broken | 默认 EnemyBrain.StopChasing；自定义 targetSource 路径不订阅它 |
| Health | Damaged / Died / Revived | 统一伤害事实；重生/暗视觉复位、气味断线、噪声清零、蓄力清零、会话取消等 |
| PlayerRespawn | CheckpointChanged | 自动保存、LevelProjectileActivation；提交时发布 |
| PressurePlate | PressedChanged(bool) | DualPlateCharge、MechanismSoundRelay |
| Door | OpenChanged(bool) / PermanentlyUnlocked | 机关声音、存档系统；安全初始化不等同触发开门 |
| DualPlateCharge | Completed | 存档完成状态；天气直接读 PressedPlateCount |
| PushableBox | 静态 RegistryChanged | TouchInteractor 及时应用新箱子碰撞对 |
| DialogueTrigger | Completed | 剧情一次性状态/存档；RestoreCompleted 不重发 |
| SingingNpc | ConversationStarted / ConversationEnded(bool) | NPC 剧情、会话声音；bool 表示完整读完 |
| TouchDamageReceiver | ProjectileDamageApplied / RainDamageApplied | 受击表现/首次雨伤；bool 表示致命 |

静态注册的 PushableBox、PasswordTerminal、HearingNoiseArea、ScentMarker 都在 SubsystemRegistration 清集合；对应 OnEnable 加、OnDisable 删。新增同类注册服务应沿用这种域重载边界处理，避免关闭 Enter Play Mode Domain Reload 后残留实例。

## 14. 当前维护边界和已发现风险

以下是代码可证实的限制或交接风险，不等同本次发现了可复现的运行故障：

1. **场景是依赖注入入口。** 很多世界/流程脚本只验证显式引用，不在全场景自动寻找玩家。缺失引用可使整个流程禁用；新增 Prefab 后优先核对 Observer、PlayerRespawn、WorldVisualGroup、Door.Clearance、过渡 UI 等。
2. **不要把显隐改为 SetActive 整个 World。** 正常关眼只隐藏 Renderer；开场的 World 根切换是特定生命周期。随意禁用根会同时停止 AI、解除机关注册和声音，改变规则。
3. **没有完整世界快照。** 普通重试不重置箱子或弹幕；普通怪物开局采初始位置，暗视觉怪物自行复位。新增动态生成、卸载区域或需重置机关时必须明确归属，不能假设 PlayerRespawn 全自动恢复。
4. **暂停所有权依赖流程门控。** 解锁、对话、检查点各保存旧 timeScale/AudioListener.pause，并通过入口条件防叠加；新演出不能无条件写 timeScale=1 收尾，否则可能解除别人的暂停。
5. **两种动画驱动参数不同。** 上文已列合同；场景是否互斥尚未验证，代码存在并不代表两者都应挂玩家。
6. **视觉遮罩不等于感知判定。** RegionalVisionMask 只影响画面；AI VisionSensor 的距离/遮挡是独立查询。需要“暗区削弱追踪”时要另改判定规则并更新文档。
7. **物理掩码必须一致。** VisionSensor/交互 Linecast/弹丸 HitLayers/Physics2D 层碰撞矩阵各有用途；错层会导致看穿墙、隔墙交互、弹丸漏挡。Door Blocker 需实体且按项目约定在 VisionBlocker 层。
8. **碰撞规模扩展要测量。** TouchInteractor 每步遍历箱子和玩家/箱子 Collider，HearingNoiseLoad 每帧遍历区域，SmellPresenter 每 LateUpdate 重建可见粒子；这些有现有上限/缓存，但不能推断大量动态对象下仍无性能问题。
9. **编辑器旧提示可能落后。** [SenseControllerEditor](../Assets/Scripts/Senses/Editor/SenseControllerEditor.cs) HelpBox 仍写“感官表现尚未实现”，而运行时已经有完整表现；运行时调试按钮直接调用 SenseController，不经过 PlayerController 的正常输入门控，不能用它证明普通玩家输入流程正确。[ScentMarkerEditor](../Assets/Scripts/World/Editor/ScentMarkerEditor.cs) 只负责路径点编辑。
10. **本文件没有证明编译和场景运行成功。** 本次是只读源码审阅和文档写入；未执行 Unity Play Mode、构建、手机输入、音频、碰撞或通关回归。原损坏 CurrentArchitecture.md 依 AGENTS 保留，不能作为权威类图继续追加。

## 15. 本次读过的文件范围

为避免“看过目录就当读过实现”，本节明确范围：

- `Assets/Scripts/Player` 全部 17 个 C# 文件：PlayerController、PlayerInputReader、PlayerInputFrame、PlayerRespawn、PlayerWalkAnimator、PlayerAppearance、PlayerCameraFollow、PlayerHealthPresenter、InteractionController、TouchInteractor、TouchDamageReceiver、WallContactProbe、HearingPresenter、HearingNoiseLoad、HearingNoisePresenter、ScentTrailEmitter、SmellPresenter。上文各段已给源码链接。
- `Assets/Scripts/Senses` 全部 9 个运行时 C# 文件及 `Editor/SenseControllerEditor.cs`：SenseKind、SenseState、SenseController、SenseChange、VisionSensor、VisionLink、VisionPresenter、HearingSensor、HeardSound。
- `Assets/Scripts/AI` 全部 6 个 C# 文件：IChaseTarget、EnemyBrain、PatrolRoute、ContactAttack、DarknessWatcher、DarknessWatcherPresenter。
- `Assets/Scripts/World` 共 59 个运行时 C# 文件，除下述 5 个存档相关文件以外，其余 54 个，以及 `Editor/ScentMarkerEditor.cs` 均已阅读；具体类和用途在上述章节列出。
- 本文未独立审读 `SaveData.cs`、`SaveIdentity.cs`、`SaveRepository.cs`、`SaveSession.cs`、`GameSaveController.cs` 这 **5** 个存档实现文件；World 的总文件数由根文档的自动统计为准。它们的字段、版本、ER 持久化关系应读专门的存档交接章节，本文只按已读调用点说明接口使用。UI、Opening、Ending、Level01～04 和 Audio 的内部实现在其他文档说明，本文不据此声称已经阅读全部工程代码。
