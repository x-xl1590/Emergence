# ECS 视角：现有实体、组件与处理逻辑

返回 [README](../README.md)。本页以当前工程源码解释“谁是什么、持有什么、谁处理它”，方便程序同伴交流。工程未安装 Unity Entities，没有 `IComponentData`、`ISystem`、`SystemBase`、Baker 或 SubScene；下图的 System 是现有行为组件的处理职责，并非一份已实现的 DOTS 架构或要求进行 ECS 重构。

## 1. 三个概念在本项目中如何落地

| ECS 概念 | 当前工程的对应物 | 与纯 ECS 的区别 |
|---|---|---|
| Entity | 场景里的 Player、怪物、箱子、门、区域、检查点等 GameObject | GameObject 自带 Transform、层级和可挂载组件；没有独立的 entity ID 注册表 |
| Component | MonoBehaviour、Rigidbody2D、Collider2D、Renderer、Animator，以及纯状态 `SenseState` 等 | 大多数 MonoBehaviour 同时持有数据与执行逻辑，不是只有字段的 struct |
| System | PlayerController、EnemyBrain、TouchInteractor、存档/演出/音频组件里的 Update、FixedUpdate 和事件回调 | Unity 驱动每个组件生命周期，未用 ECS query 批量扫描 archetype |
| Authoring data | 场景/Prefab 的 SerializeField、Timeline/音频库 ScriptableObject | 运行时直接读取这些对象，没有 Baker 生成 ECS World 的步骤 |
| Entity identity | Unity GUID/local fileID；持久进度另用 SaveIdentity.Id | Unity 编辑器对象身份和游戏存档逻辑身份不能混用 |

## 2. 全游戏实体—组件—职责图

```mermaid
flowchart LR
  subgraph Entities["场景实体 / GameObject"]
    P["Player"]
    E["Watcher / Patrol / DarknessWatcher"]
    B["PushableBox"]
    M["PressurePlate / Door / Charge"]
    A["Weather / HearingNoiseArea / ScentMarker"]
    C["Checkpoint / Exit / EndingEntrance"]
    U["常驻 Canvas / 文本 / 面板"]
  end
  subgraph Components["状态与能力组件"]
    PC["输入帧、ActorMotor2D、Health、SenseController"]
    EC["VisionLink、PatrolRoute、ContactAttack、碰撞体"]
    BC["Rigidbody2D、PushableBox、PropAppearance"]
    MC["PressurePlate、Door、DualPlateCharge、SaveIdentity"]
    AC["Emitter、SoundEmitter、ScentTrail、区域边界"]
    CC["RespawnTransition、RespawnPointTrigger、SaveIdentity"]
    UC["UGUI / TMP / CanvasGroup / 音源"]
  end
  subgraph Systems["现有处理职责 / MonoBehaviour callbacks"]
    PS["采集输入、移动、切感官、交互"]
    ES["感知、追逐、巡逻、实体接触攻击"]
    BS["触觉碰撞配对、限距推离、视觉显隐"]
    MS["压板占用检测、门防夹、双板触觉蓄力"]
    AS["发射/扫掠、声场采样、负荷积分、轨迹采样"]
    CS["传送演出、重生、存档恢复、关卡发射组切换"]
    US["暂停、对话、字幕、感官CG、结局呈现"]
  end
  P --> PC --> PS
  E --> EC --> ES
  B --> BC --> BS
  M --> MC --> MS
  A --> AC --> AS
  C --> CC --> CS
  U --> UC --> US
  PS -->|意图/感官事件| BS
  PS -->|视觉状态| ES
  AS -->|伤害许可| PC
  MS -->|永久结果| CS
  CS -->|检查点事件| AS
  US -->|输入与时间门控| PS
```

这是一张职责投影图，不表示每条边都存在同名字段。精确代码边见[玩法 UML](Architecture-Gameplay.md)、[数据流程 UML](Architecture-DataFlow.md)与[叙事 UML](Architecture-Narrative.md)。

## 3. 实体组合清单

| 实体 | 主要真实组件/数据 | 谁写入状态 | 主要读取者 | 持久化 |
|---|---|---|---|---|
| 玩家 | PlayerInputReader、PlayerController、ActorMotor2D、Health、SenseController、InteractionController | 输入/流程写意图，Health写血量，SenseController写解锁与开启 | 表现、传感、触觉许可、HUD、存档 | 仅已解锁感官与检查点等进度；非完整玩家快照 |
| 普通/巡逻怪物 | EnemyBrain、VisionLink（引用玩家VisionSensor）、可选PatrolRoute、ActorMotor2D、ContactAttack | Brain写移动意图；攻击请求Health | 图像/音频、重生管理 | 不保存追逐/位置 |
| 暗视觉怪物 | DarknessWatcher、DarknessWatcherPresenter、区域/碰撞配置 | DarknessWatcher写激活/追逐与接触攻击 | 独立外观/声音 | 不保存本局激活 |
| 箱子 | PushableBox、Rigidbody2D、Collider2D、PropAppearance | 物理解算、受控推离 | 压力板、门防夹、弹丸扫掠 | 位置不存档 |
| 压力板 | PressurePlate、ActorOverlapArea、机关表现 | 重叠对象集合派生按压状态 | Door/Weather/Charge、声音反馈 | 压住状态不存档 |
| 门 | Door、Collider2D、PropAppearance、可选SaveIdentity | 压板/密码/Charge请求开关或永久解锁 | 碰撞、视觉、存档 | 永久解锁结果可存档 |
| 双板装置 | DualPlateCharge、BoxCollider2D、ChargeAreaVisual | 双板状态+玩家区域+触觉决定进度 | 目标门、进度UI、天气提示 | 完成结果存档；中间进度不存档 |
| 感官拾取 | SensePickup、可选SaveIdentity | SensePickup先标记收集；SenseUnlockFlow稍后提交解锁，未提交取消则回退拾取物 | 字幕/符号/CG、存档 | 已收集且对应感官已解锁时记录 |
| 天气发射区 | AmbientProjectileEmitter、Weather分组 | LevelProjectileActivation/PressurePlateWeather控制发射 | 弹丸及音频反馈 | 发射现场不存档 |
| 世界弹丸 | AmbientProjectile、AmbientProjectileVisual | Launch、FixedUpdate、碰撞命中 | TouchDamageReceiver、世界视觉组 | 不存档 |
| 世界声音 | SoundEmitter、SoundField、SoundEvent | 声源生命周期/脉冲事件 | HearingSensor、HearingPresenter | 不存档 |
| 气味轨迹 | ScentTrail、ScentTrailEmitter | 实际位移定距采样、超时移除 | SmellPresenter | 不存档 |
| 固定气味 | ScentMarker | Inspector配置；展示不写剧情进度 | 嗅觉视觉和文字提示 | 配置随资源保存 |
| 检查点/出口 | Transform、RespawnTransition、RespawnPointTrigger或LevelEnd、SaveIdentity | PlayerRespawn提交检查点/位置 | 提示、自动存档、天气组、音乐 | 当前身份/一次性触发可存档 |
| 对话触发器 | DialogueTrigger、DialogueLine数组、SaveIdentity | DialogueFlow完整结束回调 | UI、音效、剧情后续、存档 | 完成结果可存档 |
| 结局玩家与流程 | EndingBattle、EndingBarrage、EndingView、独立玩家组件 | 结局状态机、死亡选择、放弃流程 | 弹幕、音频、文字和CG | 本局结局进度不覆盖主地图存档 |

“可选组件”与一组名字不表示每一个实例都同时挂有全部组件。具体挂载数量和对象路径以[序列化索引](Project-Source-Index.md)为准，Prefab继承实例的最终值以 Unity 重新导出为准。

## 4. 一帧中真实发生什么

```mermaid
flowchart TD
  U["PlayerController.Update"] --> I["PlayerInputReader.ReadFrame：读轴/按键/触屏队列"]
  I --> F["ActorMotor2D.Face：本帧方向先更新"]
  F --> T["感官切换 → SenseController.Changed"]
  T --> Pair["TouchInteractor / 各表现订阅者更新对应规则"]
  T --> Interact["InteractionController.HandleInput"]
  Interact --> Gate{"仍允许移动？"}
  Gate -->|否| Stop["Stop + 清虚拟输入"]
  Gate -->|是| Intent["SetMoveIntent：方向与疾跑倍率"]
  Intent --> Fixed["ActorMotor2D.FixedUpdate：写 Rigidbody2D.velocity"]
  Fixed --> Physics["Physics2D：移动/重叠/碰撞回调"]
  Physics --> Hit["触觉弹丸或接触攻击请求 Health"]
  Hit --> D["Damaged / Died 事件 → 重生或结局选择"]
  Physics --> Plate["压板/区域组件派生状态"]
  Plate --> Door["门/Charge/Weather响应"]
  Door --> Dirty["永久结果事件 → GameSaveController标脏"]
  Dirty --> Late["GameSaveController.LateUpdate：合并本帧保存"]
```

此图表达因果关系，不保证不同 MonoBehaviour 的所有 `Update` 都按图中顺序调用。可靠顺序来自同一个方法内的调用、事件同步派发以及明示的执行顺序。`GameSaveController` 有 `DefaultExecutionOrder(500)`；不要为未配置的脚本虚构全局执行序。

## 5. 状态所有权

| 状态 | 权威写入位置 | 不应做的重复状态 |
|---|---|---|
| 已解锁/已开启感官 | SenseState，经SenseController API修改 | UI按钮自己缓存另一个“已开启”布尔 |
| 当前生命/死亡 | Health | 弹丸直接改UI血条或另设死亡控制器 |
| 移动意图和速度倍率 | ActorMotor2D | UI直接平移玩家Transform |
| 当前检查点/重生 | PlayerRespawn | 每个出口各自实现一套复活/存档 |
| 永久开门/Charge结果 | Door / DualPlateCharge | 表现换图时反向决定逻辑门开关 |
| 本次对话句子与完成 | DialogueFlow | 每个NPC再建自己的暂停/打字机全流程 |
| 第一关CG内容 | Level01CgTimeline | 在旧脚本里再硬编码一份字幕权威表 |
| 音乐/音效条目 | MusicLibrary / SfxLibrary | 表格导入后运行时再叠加读取另一套库 |
| 存档槽号/启动意图 | SaveSession | 静态持有已经销毁的场景GameObject |
| 结局阶段/放弃感官 | EndingBattle | 用主地图存档字段覆盖本局结局状态 |

## 6. 如果以后真的迁移 ECS

这部分是**后续设计建议，当前未实现**。先测量瓶颈。天气弹丸的大量线性更新可能适合作为独立实验；当前输入、Inspector接线、剧情协程、UGUI和存档不应为画出ECS图而一起重写。

- 可独立的数据：弹丸位置/速度/寿命/伤害/种类/飞行边界；当前 `AmbientProjectile` 仍是GameObject组件。
- 需明确的系统：发射、移动、扫掠命中、寿命回收、渲染桥接；现在由各MonoBehaviour与Physics2D承担。
- 迁移前确认Physics2D桥接、感官门控、暂停、对象生命周期与回放/存档边界。Entities Physics与当前2D碰撞不应被默认视为可直接互换。
- `SaveIdentity.Id` 是持久内容身份，不能用临时ECS实体索引替代。

当前任务的配置工具只改变已有序列化数据，不实施上述迁移。
