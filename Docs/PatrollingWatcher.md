# 巡逻型视觉怪物

## 规则与原怪物的区别

原注视者失去视觉联系后停下；新巡逻型失联后前往追逐前尚未完成的巡逻目标点。点位顺序为 A→B→C→B→A，不首尾循环、不继续追踪隐藏玩家、不调查最后见到玩家的位置。单点路线会返回该点并停留；空路线停止，空引用被跳过。

玩家开启视觉、距离范围内、墙体无遮挡时追逐，追逐优先于巡逻。关闭视觉立即清空旧追逐速度，下一次 FixedUpdate 恢复巡逻；超距或遮挡也在物理步进中恢复。关闭视觉时怪物图片隐藏，但巡逻和接触攻击继续。

复用当前 Watcher 的 VisionLink、ContactAttack、ActorMotor2D、碰撞体和美术。接触致死规则和保护机制保持一致。玩家死亡时，同场景中开局已摆放的巡逻怪物冻结、回到开局位置并重新从第一个点开始。失去视野不重置巡逻进度。

## 使用与场景接线

预制体：`Assets/Prefabs/Enemies/PatrollingWatcher.prefab`。结构为：

```text
Patrolling Watcher（整体摆放或复制的根对象）
├─ Watcher（原预制体实例，新增 PatrolRoute）
│  └─ Body
└─ Patrol Points
   ├─ Point A
   └─ Point B
```

- 移动根对象可整体调整出生点和路线。移动 Point A / Point B 调整路线；也可新增空对象并加入 Watcher → PatrolRoute → Points 数组。
- 点位必须在移动的 Watcher 之外，不能放到 Watcher 或 Body 下面，否则它会追逐跟着自己移动的目标。组件会忽略这类错误引用。
- Arrival Distance 默认 0.1 世界单位。巡逻速度沿用 ActorMotor2D.Move Speed，和追逐一致。靠近点位会限制本步移动距离，避免越过目标后反复抖动。
- 新拖入预制体后，将 Player 的 VisionSensor 拖入 Watcher → VisionLink → Observer；死亡复位会在开局自动登记，无需再加入 Enemies。
- 不必把图片加入 WorldVisualGroup，VisionLink 负责显隐。整个根对象可复制，内部点位引用随副本重映射；不再需要逐个登记重生引用。
- 主场景已新增一组实例并配置 Observer 和重生列表。编辑器菜单 **Perception → 接入巡逻视觉怪物** 可在缺失时增量创建；不会重建已有怪物，重复执行不重复创建。

本版仍是直线移动，无寻路和自动绕墙。相邻点及从追逐终点返回目标点的路径遇到墙或关闭门时会被实体阻挡；请先在开阔或直通路线测试。不会穿墙或自动传送回巡逻线。

## 代码职责

`AI/PatrolRoute` 只保存点位、往返方向和当前索引，输出目标偏移；不访问玩家，也不直接修改 Rigidbody2D。

`EnemyBrain` 增加可选 PatrolRoute 和 Patrol 状态。FixedUpdate（执行顺序 -100）先查询视觉目标，没有有效目标时才查询巡逻；仍只有它向 ActorMotor2D 提交移动意图，避免两个脚本抢同一个刚体。OnEnable 重置路线，Broken 事件只停止追逐而不改索引。旧怪物未配置路线，继续失联待机。

`ActorMotor2D` 仅增加只读 MoveSpeed 供巡逻计算剩余步长。新编辑器类 PatrolWatcherSetup 负责预制体与场景接线，PatrolWatcherChecks 负责隔离主场景验证，不进入游戏运行时。

## 验证入口

`Perception.EditorTests.PatrolWatcherChecks.RunBatch` 在隔离工程检查无视觉巡逻、端点折返、追逐优先、关闭视觉后保留目标、墙体遮挡、超距、禁用冻结与重新启用进度复位。真实地图拐角、接触攻击手感与美术观感需在 Unity Play Mode 试玩。

2026-10-06：Unity 2022.3.62f3 隔离编译与 Play Mode 检查通过，输出 PATROL_WATCHER_PASS；另验证真实玩家死亡时怪物被冻结、重生位置复位及巡逻从第一个点重新开始。测试运行内临时设置感知范围为 6，交付场景保留用户现有的 1.6 范围。尚未验收最终美术观感或目标平台构建。

2026-10-08：清空测试中的手动 Enemies 列表后，PATROL_WATCHER_PASS 通过，验证开局自动收集、死亡冻结、位置与巡逻进度复位；场景本身未保存修改。
