# 视觉怪物：注视者

## 2026-10-12：第一关八只普通注视者动画

本次只给旧整合场景 `Assets/Scenes/PerceptionWatcher.unity` 中 `World/Room Grid/Walls` 下的八只普通 Watcher 接入纯黑四方向图片。每只移动根节点增加 `World/FourDirectionAnimator`，Body 增加 Animator，复用现有 `Art/Characters/Shadow/ShadowMonster.controller` 和 `walk_black.png`；没有增加 DarknessWatcher 或特殊激活规则。原 VisionLink 继续控制视觉显隐和追逐联系，EnemyBrain、ActorMotor2D、刚体、碰撞、接触伤害与死亡复位保持现有接线。动画仅根据真实位移切换 Idle/Walk，停步保留朝向，5 fps、四帧 0.8 秒循环，PNG 已包含同步步伐的上下起伏。

`Perception → 接入第一关黑影动画` 调用 `Perception.EditorTools.CharacterAnimationSetup.InstallLevelOne`，优先处理已迁移到 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity` 的普通 Watcher；当前该独立场景仍为空流程骨架，因此精确回退旧整合场景的上述八实例，数量或原组件引用不符合预期则拒绝执行。此入口不迁移关卡内容、不在空场景造怪，也不修改玩家、第四关既有单只黑影、其他怪物或 Watcher / DarknessWatcher 预制体资产。一次性安装请求新增 `levelOneOnly: true`，将 `CharacterAnimationInstall.request.json` 分流到此入口；未设置时保留原人物与第四关入口。

安装前备份当前内存场景，接线时保持原图片世界高度，并在保存前比对原怪物根组件，防止改动 AI 或物理参数。新增组件仅做动画适配，不扩大原视觉联系范围、不加入寻路；不要将实例图片覆盖 Apply 回预制体。完整素材、状态机参数与接线见 [CharacterAnimation.md](CharacterAnimation.md)。

本轮 `CharacterAnimationChecks.RunBatch` 场景检查要求九个黑影动画 driver：第一关八只普通 Watcher 加第四关原有指定 DarknessWatcher，各自引用 Body Animator 和原 VisionLink.Observer；玩家另计。本轮独立副本已通过编译和该八加一场景接线检查，并复跑原隔离 Play Mode 检查，分别确认 `LEVEL_ONE_SHADOW_ANIMATION_PASS` 与 `CHARACTER_ANIMATION_PASS`；正式编辑器已完成增量安装并备份当前内存场景，记录见本次工作区 output/第一关黑影动画_20261012/LiveInstallResult.json。人工仍需查看第一关八只黑影在可见/遮挡/闭眼、顶墙、暂停与死亡复位时的动画及原行为。下文红色方块和旧场景参数保留为历史原型说明，新增第一关实例外观以本节为准。

## 已确认的规则

玩家开启视觉、怪物位于玩家视觉范围内、两者之间没有墙体阻挡时，注视者追逐玩家。关闭视觉、超出范围、被墙体遮挡或目标失效时停止，不继续调查玩家最后位置，也不读取失联后的玩家位置。

默认全周感知半径 6 世界单位，不受摄像机屏幕边界和角色朝向影响。本版使用中心到中心的线段判定，不是精细身体可见面积判定。范围和遮挡当前用于 AI 联系，普通世界的显示仍由 VisionPresenter 整体控制；没有实现视野迷雾或墙后图像遮蔽。

## 新增代码与依赖

```mermaid
classDiagram
direction LR
VisionSensor --> SenseController : 读取视觉开关 订阅 Changed
VisionSensor --> Physics2D : 距离与阻挡层 Linecast
VisionLink --> VisionSensor : CanSee 本怪物
EnemyBrain --> VisionLink : TryGetTarget 订阅 Broken
EnemyBrain --> ActorMotor2D : SetMoveIntent 或 Stop
ActorMotor2D --> Rigidbody2D : 物理移动
VisionPresenter --> WorldVisualGroup : 统一世界显隐
WorldVisualGroup --> SpriteRenderer : 包括怪物图像
```

| 新类 | 路径 | 为什么独立 |
| --- | --- | --- |
| VisionSensor | Scripts/Senses/VisionSensor.cs | 玩家是否看见目标是感知判定，不属于怪物移动或世界渲染，可供其他视觉目标复用 |
| VisionLink | Scripts/Senses/VisionLink.cs | 保存“玩家看见我，我才能追踪玩家”的规则依赖；不让所有怪物默认共享这条规则 |
| EnemyBrain | Scripts/AI/EnemyBrain.cs | 决定 Idle/Chase 与移动意图；不重新实现物理移动，也不直接查感官状态 |

这三个类沿用目标架构中的名称和边界，但当前只有视觉一种输入，因此暂时直接调用，不提前创建 PerceptionAgent、ISenseSensor、Observation 或 PerceptionLoop。当前 VisionLink 按需调用观察者的 VisionSensor；未来加入多个通道和相互观察时，再迁移为已计算的观察快照，避免循环查询。

额外新增两个 Editor 工具类：WatcherSceneBuilder 生成测试场景和预制体；WatcherChecks 在隔离批处理工程执行验证。它们不进入游戏运行时。

## 生命周期与即时停止

- VisionSensor 在 OnEnable 订阅 SenseController.Changed，在 OnDisable 退订。视觉关闭或传感器禁用时发布 Invalidated。
- VisionLink 将 Invalidated 转为 Broken；只有有效联系才输出玩家当前位置。Bind 方法供运行时生成怪物时更换观察者，负责重新订阅和清理旧联系。
- EnemyBrain 在 FixedUpdate 查询联系，执行顺序为 -100，早于默认顺序的 ActorMotor2D。范围或遮挡失效会在下一次物理步进应用移动前停止。
- 视觉关闭走事件链，在切换调用内执行 Stop 并清空刚体速度，不等待下次 AI 采样。
- 禁用怪物、联系组件或传感器时停止；重新启用后重新判定，不保留追踪记忆。

## 测试场景与 Inspector

打开 `Assets/Scenes/PerceptionWatcher.unity`。它复制当前瓦片场景，保留玩家、开场和房间参数，并启用 Skip Opening。原 `PerceptionTilemap.unity` 保留。

1. Play 后仍是无视觉，注视者隐藏并待机。
2. 走向发光拾取物，获得视觉后，红色方块注视者在范围与遮挡条件满足时接近玩家。
3. 按 1 关闭视觉，世界和怪物图像隐藏，注视者立即停止；再次开启会重新判断。
4. 利用内墙隔断两者中心间的连线，确认即使视觉开启也不继续追逐。

| 对象 / 组件 | 可调配置 | 默认 |
| --- | --- | --- |
| Player / VisionSensor | Range | 6 世界单位 |
| Player / VisionSensor | Blocker Mask | VisionBlocker |
| Watcher / VisionLink | Observer | 当前玩家 VisionSensor |
| Watcher / ActorMotor2D | Move Speed | 2.2 世界单位/秒，小于玩家的 4 |
| Watcher / EnemyBrain | Stop Distance | 0.05 世界单位，允许接近到真实碰撞；实体不会因此穿透 |
| Watcher / Body / SpriteRenderer | Sprite、Color | 复用白色瓦片图片，染红作为占位 |

怪物使用半径 0.22 的 CircleCollider2D、Dynamic Rigidbody2D、零重力、冻结旋转和插值。只改 Body 子对象的 Sprite 或缩放不会改变碰撞尺寸。

预制体位于 `Assets/Prefabs/Enemies/Watcher.prefab`。预制体不保存玩家这样的场景引用。新增实例后需要：

1. 放到 World 下，位置落在空地上。
2. 将玩家 VisionSensor 拖到 VisionLink.Observer。
3. VisionLink 会自动缓存自身及子对象的 Renderer，并根据观察者视觉开关显隐，无需再手动加入 WorldVisualGroup。旧实例已经加入渲染组的引用可以保留，两者共同限制显示，不影响碰撞和攻击。
4. 开局自动登记同场景的旧版怪物，死亡时回到初始位置，无需手动填写 Enemies。

现在直接迭代唯一主场景 `PerceptionWatcher.unity`。旧“创建场景”工具仍依赖已删除的源场景，不再作为日常开发入口；死亡接线使用 `Perception > 接入当前场景的死亡与重生`，不会新建场景。

## Layer 与现有系统边界

新增 VisionBlocker 用户层（当前索引 8）；仅新场景的 Walls 使用该层，Physics2D 碰撞矩阵不变。触发器不遮挡视觉；玩家、怪物和拾取物不放在此层。以后需要挡视线的门或墙也可使用该层。

隐藏只作用于 Renderer，不关闭怪物对象、Collider 或 AI。当前已加入接触攻击、生命与固定点重生，暂不依赖触觉；新增可选巡逻型见 [PatrollingWatcher.md](PatrollingWatcher.md)，原怪物继续失联待机。绕墙寻路尚未实现，追逐和巡逻均为直线移动，物理仍阻止穿墙。

当前类图和实现范围以 `CurrentArchitecture.md` 为准。

## 验证结果

2026-10-04 在隔离 Unity 2022.3.62f3 中通过脚本编译和真实 Play Mode 验证：未获得/关闭视觉、距离边界与超距、全周判定、触发器过滤、实体墙遮挡、实际拾取、真实追逐位移、视觉关闭事件内停止、隐藏后保持碰撞与逻辑、瓦片 Composite 墙遮挡、重新看见后追逐、停止距离、反复切换和禁用/重新启用。

验证采用无图形批处理，未验收最终美术画面、人工操作手感或最终平台构建。测试使用当前 0.25 单位网格，生成器按地板格及怪物半径选择出生位置；原瓦片场景内容未改动。

## 接触攻击与房间重生

已确认的测试规则：怪物实体接触玩家即死亡，不依赖触觉，也不要求怪物处于追逐状态。关闭视觉可以阻止怪物追踪，但主动撞上待机怪物仍会受伤。默认生命值 1，伤害 1。

重生采用场景内复位，不重新加载场景：死亡后禁止输入并暂停玩家与自动登记的旧版怪物的物理模拟，关闭已开启的感官，停顿 0.65 秒后回到固定点；怪物回到各自开局位置，镜头直接对齐，玩家获得 1 秒伤害保护。保护结束后，持续接触也会重新致死。此流程不播放开场、不复原已拾取物，不清除已获得感官。

**配置重生位置**：在 Hierarchy 选择 `Level Flow / Player Respawn Point`，在 Scene 中拖到安全空地。初始位置复制安装时 Player 的场景位置，之后两者独立：Player 决定首次进入位置，Player Respawn Point 决定死亡后的位置。不要把重生点放在墙里或怪物出生位置上。

| 类 / 参数 | 位置与职责 |
| --- | --- |
| Health / Max Health | Player 上，默认 1；处理伤害、死亡事件和复活保护，不移动角色 |
| ContactAttack / Damage | Watcher 上，默认 1；物理碰撞时向玩家 Health 请求伤害，不负责复活 |
| PlayerRespawn / Respawn Point | Level Flow 上，引用场景空对象作为重生点 |
| PlayerRespawn / Death Delay | 默认 0.65 秒，死亡停顿及简短文字提示 |
| PlayerRespawn / Protection Seconds | 默认 1 秒，期间忽略伤害，不关闭碰撞 |
| PlayerRespawn / Enemies | 兼容已有引用；开局自动补齐同场景旧版怪物，新增实例无需接入 |
| PlayerRespawn / Wall Feedback | 重生时清理旧位置的接触线残影 |

重生点只有位置职责，因此直接使用 Transform，不额外创建空壳脚本。当前不做检查点触发、存档、箱子与机关状态回滚；这些状态以后存在时再定义房间重置范围。怪物开局姿态在 Awake 缓存，同场景旧版怪物（含暂未启用对象）自动收集并与已有列表去重；搜索仅发生一次。暗视觉怪物自行复位，不重复登记。运行中才生成的怪物不在此次开局缓存范围内。

`RespawnSetup` 是编辑器接线工具，重复执行会保留已配置的重生点；交互菜单标记场景为待保存，批处理仅在隔离工程保存。`DeathRespawnChecks.RunBatch` 在隔离工程直接验证当前主场景，不依赖已删除的旧场景。

2026-10-04 已在隔离 Unity 2022.3.62f3 的真实 Play Mode 通过接触致死、死亡去重、感官保留并关闭、玩家与怪物复位、镜头同步、复活保护及连续两次死亡复活检查。采用无图形批处理，死亡提示画面和实际操作手感仍需人工试玩，未验证最终平台构建。

## 2026-10-06：新增怪物实例缺少观察者引用

从 Project 拖入 Watcher 预制体时，场景实例的 VisionLink.Observer 需要指向 Player 的 VisionSensor。预制体资产不能保存到场景玩家的引用，因此预制体上的 Observer 为空是正常的，必须在场景实例上接线。缺少引用时，VisionLink 会隐藏自身 Renderer，TryGetTarget 也一直返回 false；开启视觉既看不到怪物，也不会触发追逐。

当前场景已补齐空 Observer 引用，保留已有非空引用及用户的速度、位置和美术设置。之后可选中场景怪物手动拖入 Player，或执行 **Perception → 补齐怪物玩家引用**。工具只在场景有唯一带 VisionSensor 的 Player 时自动补齐空引用，支持 Undo，不自动保存；完成后保存场景。不要将场景引用 Apply 回预制体资产。

VisionLink 在 OnEnable 遇到缺失引用时只提示一次，便于发现新放入的怪物尚未接线；不进行逐帧搜索，不自动改换目标。WatcherBindingChecks 使用当前场景的隔离副本验证引用、显隐与真实追逐，不调用重建房间的旧生成器。
