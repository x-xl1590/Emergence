# 巡逻型视觉怪物

## 规则与原怪物的区别

原注视者失去视觉联系后停下；新巡逻型失联后前往追逐前尚未完成的巡逻目标点。点位顺序为 A→B→C→B→A，不首尾循环、不继续追踪隐藏玩家、不调查最后见到玩家的位置。单点路线会返回该点并停留；空路线停止，空引用被跳过。

玩家开启视觉、距离范围内、墙体无遮挡时追逐，追逐优先于巡逻。关闭视觉立即清空旧追逐速度，下一次 FixedUpdate 恢复巡逻；超距或遮挡也在物理步进中恢复。关闭视觉时怪物图片隐藏，但巡逻和接触攻击继续。

复用当前 Watcher 的 VisionLink、ContactAttack、ActorMotor2D 和碰撞体；巡逻怪物使用独立猫头鹰美术。接触致死规则和保护机制保持一致。玩家死亡时，同场景中开局已摆放的巡逻怪物冻结、回到开局位置并重新从第一个点开始。失去视野不重置巡逻进度。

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

## 猫头鹰美术（2026-10-14）

- `Assets/Art/Characters/Owl/owl-walk.png`：原透明图逐像素裁切，四行依次为正面（Down）、背面（Up）、左、右，每方向三帧。每格 256×416，按头部中心和脚底基线对齐；未缩放、重绘或填补原画。原稿背面帧取自右上两张和中右一张。
- `OwlPatrol.overrideController`：复用 `ShadowMonster.controller` 的方向状态机，只覆盖八段 Idle/Walk 动画。行走 5 FPS、三帧循环；停步为最后朝向的首帧。需要调节节奏时修改 Owl/Animations 下对应 Walk 动画，不改共用黑影动画。
- `PatrollingWatcher.prefab` 的 `Watcher/Body` 使用猫头鹰 Sprite、白色乘色及 Animator；Watcher 上复用 `FourDirectionAnimator`。场景中三个巡逻实例已同步，原有场景添加的重复动画组件撤销，改为继承预制体。图片切片的世界高度匹配旧切片，沿用场景原缩放；预制体默认图片高度对齐当前场景实例。根、碰撞、巡逻点、Observer、速度均不因换图改变。
- `Assets/Art/Characters/Fox/fox.png`：独立透明狐狸，309×333，含 16 像素透明留边；已按单 Sprite 导入，未自动放进场景或绑定行为。

新增的 `OwlPatrolArtSetup` 与 `OwlPatrolArtChecks` 仅位于 `Assets/Tests/Editor`：前者负责切片、生成 Override Controller、同步预制体和场景；后者验证资源引用与真实运动驱动动画。没有新增运行时组件。重新执行接线会保留切片 GUID 和已存在的动画曲线。通用表现接线也识别巡逻猫头鹰，避免再次换回黑影。

菜单：`Perception/表现接入/巡逻怪物换成猫头鹰`，需打开 GameScenes 且退出 Play；工具修改巡逻预制体，当前场景需手动保存。已有素材均已接好，正常使用无需重复运行。

2026-10-14：隔离 Unity 2022.3.62f3 资源检查及 Play Mode 验证通过；新拖出的预制体四方向均实际播放三帧、停步保留首帧、暂停不切帧。核对原像素完整性、四向渲染、场景与普通 Watcher 差异；尚未执行最终平台构建。

## 运行时职责

`AI/PatrolRoute` 只保存点位、往返方向和当前索引，输出目标偏移；不访问玩家，也不直接修改 Rigidbody2D。

`EnemyBrain` 增加可选 PatrolRoute 和 Patrol 状态。FixedUpdate（执行顺序 -100）先查询视觉目标，没有有效目标时才查询巡逻；仍只有它向 ActorMotor2D 提交移动意图，避免两个脚本抢同一个刚体。OnEnable 重置路线，Broken 事件只停止追逐而不改索引。旧怪物未配置路线，继续失联待机。

`ActorMotor2D` 仅增加只读 MoveSpeed 供巡逻计算剩余步长。新编辑器类 PatrolWatcherSetup 负责预制体与场景接线，PatrolWatcherChecks 负责隔离主场景验证，不进入游戏运行时。

## 验证入口

`Perception.EditorTests.PatrolWatcherChecks.RunBatch` 在隔离工程检查无视觉巡逻、端点折返、追逐优先、关闭视觉后保留目标、墙体遮挡、超距、禁用冻结与重新启用进度复位。真实地图拐角、接触攻击手感与美术观感需在 Unity Play Mode 试玩。

2026-10-06：Unity 2022.3.62f3 隔离编译与 Play Mode 检查通过，输出 PATROL_WATCHER_PASS；另验证真实玩家死亡时怪物被冻结、重生位置复位及巡逻从第一个点重新开始。测试运行内临时设置感知范围为 6，交付场景保留用户现有的 1.6 范围。尚未验收最终美术观感或目标平台构建。

2026-10-08：清空测试中的手动 Enemies 列表后，PATROL_WATCHER_PASS 通过，验证开局自动收集、死亡冻结、位置与巡逻进度复位；场景本身未保存修改。
