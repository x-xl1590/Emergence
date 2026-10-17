# 触觉、箱子与环境弹幕

## 按关卡起点启停天气（2026-10-17）

`00_Systems 系统配置/Level Flow` 上新增 `LevelProjectileActivation`，引用原 `PlayerRespawn`，仅控制各关 `70_Areas 区域与弹幕/Weather` 发射组，不关闭关卡、怪物、机关或碰撞。组件 `Awake` 缓存发射组原启用状态，`OnEnable/OnDisable` 成对订阅/退订 `CheckpointChanged`；没有逐帧查询。开场期间仍遵守 World 的原启停，开局登记的第一关起点让第一关天气在 World 启用后开始生成。

| 目标点（Level Flow 下） | 启用组 |
| --- | --- |
| respawn/Player Respawn Point | L01 Weather 花瓣，6 条发射带 |
| respawn1/Player Respawn Point (1) | L02 Weather 雪，6 条发射带 |
| respawn2/Player Respawn Point (2) | L03 Weather 雪，3 条发射带 |
| respawn3/Player Respawn Point (2) | L04 无天气弹幕，仅关闭其它关发射组 |
| respawn4/Player Respawn Point (2) | L05 Weather 双板天气，12 条发射带按原雨/雪/星芒三组选一 |

特殊返回：`00_Systems 系统配置/Checkpoints 额外重生点/respawn (2)/Player Respawn Point` 明确列为第三关入口别名，第四关出口回到该点时重新开启第三关雪。其余额外检查点正常游玩时不切换发射状态、不重置计时；第二关 `respawn (1)` 及其子点、第五关结局前检查点只在开局/继续存档时解析所属关卡，避免从额外点读档误开第一关天气。普通死亡、同关重试和重复登记同一点不重新启动发射。

已生成弹丸是独立场景对象，关卡切换只停止新发射，旧弹丸仍按原速度、伤害、碰撞、寿命和飞行范围回收。第五关 `PressurePlateWeather` 随 Weather 根关闭，重新进入时按原两板数量恢复对应组；不改双板机关或蓄力进度。编辑器中已有 Weather 根配置保持启用，不需要手动关闭其它关；运行时由组件管理，用户原本关闭的根不会被强行打开。

接线工具与验证入口：`Perception/接线/按关卡重生点启停弹幕`、`Perception/验证/关卡弹幕启停`。`LevelProjectileActivationChecks` 仅用于编辑器，接线前拒绝未保存场景并备份到忽略的 `Logs/LevelProjectiles`；测试只操作 Play 实例、禁用存档写入，不保存测试位置或机关状态。

## 自动避障挤出（当前规则）

箱内开启触觉现调用 `PushableBox.TryPushAwayFromObstacles`：沿箱子实际碰撞形状扫描 16 个方向，综合周围实体距离及可移动空间选择远离障碍的方向。墙角优先向空旷处推出，空地回退玩家面向，完全堵住时不强行穿透。下文沿面向描述仅作为空地回退；逐步扫掠、速度/距离限制、玩家重叠保护和重试不复位箱子的规则保持不变。

箱子 Inspector 新增 `Escape Probe Distance`，默认 0.75 世界单位，从箱子边缘计算；Player 的 `Push Speed` 和 `Push Distance` 继续控制速度与最大位移。无需额外墙体引用或修改场景接线。职责仍由 TouchInteractor 发起，PushableBox 判断方向与执行，不新增运行时类。

已补充墙角自动向外、面向墙内自动反向的测试断言；本次尚未执行新版 Play Mode 测试，下方通过记录对应旧版。

## 规则

- 触觉拾取物自动解锁并开启触觉，按 3 切换，未获得不能启用。
- 未获得或关闭触觉时，玩家穿过箱子；开启时通过真实 2D 物理推动箱子。墙、关闭的门和边界不受影响。
- 箱子始终保留实体，可以被怪物推动、挡弹丸、压住压力板。门洞有箱子时延迟关门，避免夹箱。
- 玩家在箱内开启触觉时，沿当前面向主动短推箱子，静止沿用最后非零移动方向（初始朝上）。推开速度和最大距离可调，不叠加冲量。逐物理步扫掠墙、门、其他箱子等实体，遇阻提前停止；玩家与箱子仍重叠时保持这一对碰撞忽略，分离后恢复，避免弹飞玩家。其他触觉交互和弹丸伤害许可立即生效。
- 弹丸的图片、透明度、摆动、旋转、移动路径不读取触觉。未获得/关闭触觉的玩家被命中查询跳过，继续检查同一路径后面的物体。
- 开启触觉的玩家挡下弹丸并向 Health 请求 1 点伤害；主场景生命为 3，三次有效命中死亡。默认受伤保护 0.5 秒，保护期间弹丸消失但不扣血。怪物保持接触即死，也尊重保护时间。
- 碰到箱子、墙、关闭的门及其他非 Trigger 碰撞体时消失并轻微碎散。打开的门和拾取物/压力板触发区不阻挡弹丸。弹丸不会推动或伤害箱子、怪物。
- 死亡与暂停菜单“重试”共用玩家/怪物重生流程：保留感官解锁并全部关闭。箱子位置、既有弹幕、发射进度和永久开门结果不重置；重试回当前检查点，不重载场景。
- **无视觉时隐藏新增箱子、弹丸与碎散。原有撞墙金线、听觉方向短弧照常显示。** 普通世界显隐不禁用对象或物理。

## 主场景接线

沿用 `Assets/Scenes/PerceptionWatcher.unity`。Player 增加 TouchInteractor、TouchDamageReceiver、PlayerHealthPresenter，Health 的 Max Health 为 3。新增 World / Touch Pickup、Pushable Box、Ambient Projectile Area；位置在出生点下方的连通空地，保留原关卡对象的位置与尺寸。

- `Assets/Prefabs/World/PushableBox.prefab`：Dynamic Rigidbody2D、BoxCollider2D、PushableBox、Image 子对象。复制到带 WorldVisualGroup 的 World 下面，或手动指定 PushableBox.World Visuals，新增箱子就能继承视觉显隐。不要挂 ActorMotor2D，否则其每步写入速度会覆盖箱子的物理推动。
- `Assets/Prefabs/World/AmbientProjectile.prefab`：AmbientProjectile、AmbientProjectileVisual 与 Image / SpriteRenderer。根对象没有 Collider2D 或 Rigidbody2D，移动使用路径扫掠，不产生实体推力。命中半径由 Hit Radius 控制。
- `Ambient Projectile Area`：AmbientProjectileEmitter 引用弹丸预制体和 World Visuals。Scene 中选中可看到矩形区域和总体方向。
- 箱子与弹丸首版使用现有 Tile32 的半透明光屑/色块占位。替换 Image 的 Sprite 或发射器 Sprites 数组即可使用花瓣、雪花、雨滴和星星素材。
- `Perception → 接入触觉与环境弹幕` 菜单可给当前地图增量补充接线。手动菜单不保存场景；首次创建两个预制体资产，已有预制体不覆盖。重复执行不会重置已有玩家生命配置或再次创建这些原型对象。

## Inspector 参数

| 对象 / 组件 | 参数 | 含义 |
| --- | --- | --- |
| 发射区 / AmbientProjectileEmitter | Area Size、Transform 旋转 | 生成区域宽高与朝向；不建议用缩放调整弹丸大小 |
| 同上 | Direction、Direction Spread | 总体本地方向与随机偏角；设偏角 0 可得到严格平行的遮挡路径 |
| 同上 | Interval Range、Speed Range | 随机间隔与速度上下限；间隔至少 0.02 秒 |
| 同上 | Particles Per Emission | 每轮发射数量，与间隔共同控制密度；旧发射器默认 1 |
| 同上 | Flight Area Size、Flight Area Offset | 本地飞行区域及中心偏移，宽高大于零才启用；超出后回收，蓝色 Gizmo 显示范围 |
| 同上 | Size Range、Spin Range | 图片随机倍率、每秒旋转角度，不改变命中半径 |
| 同上 | Min Spawn Separation | 新弹丸与现有飞行弹丸的生成间距；拥挤时跳过本次发射，不补发一大批 |
| 同上 | Lifetime、Max Alive | 寿命与此发射器的数量上限（含尚在碎散的对象），避免无限积累 |
| 同上 | Sprites、Tint | 可选图片数组及半透明颜色；空数组使用预制体的图片 |
| 弹丸预制体 / AmbientProjectile | Hit Radius、Damage、Hit Layers | 沿途扫掠半径、伤害、参与检测的层；默认所有层的非 Trigger 碰撞体 |
| 同上 | Only Player And Boxes | 无统一组件时的备用规则；场景有 ProjectileEnvironmentCollision 时以统一开关为准 |
| 弹丸预制体 / AmbientProjectileVisual | Dimensions、Initial Angle Range | 图片尺寸与初始角度，不改变根对象轨迹 |
| 同上 | Sway Amplitude、Sway Frequency | 图片子对象的轻微横向摆动幅度和频率 |
| 同上 | Scatter Lifetime、Scatter Distance | 三片轻碎散的持续时间与扩散距离 |
| Player / TouchDamageReceiver | Hit Protection | 有效弹丸伤害后的保护时间，默认 0.5 秒 |
| Player / Health | Max Health | 玩家最大生命，当前场景 3；重生恢复满值 |
| Player / TouchInteractor | Push Speed | 箱内开启触觉的短推速度，默认 3 世界单位/秒；作为“力度”调节，0 禁用主动挤箱 |
| Player / TouchInteractor | Push Distance | 单次最大主动推开距离，默认 0.65；受障碍、阻尼影响实际位移可能更短，0 禁用 |
| 箱子 / PushableBox | Push Skin | 主动短推与实体的安全间隙，默认 0.01；不是墙体碰撞箱的偏移 |
| 箱子 / Rigidbody2D | Mass、Linear Drag | 推动阻力与松手后的滑动程度；保持 Gravity Scale=0、冻结旋转 |

可从这些方向调整表现：花瓣使用小偏角、低速、轻摆动和随机旋转；雨使用向下方向、偏角 0、细长图片、初始角度固定、旋转及摆动为 0；雪使用更低速度与更大摆动；星星使用星形图片、小摆动和低转速。生成间距只限制生成时的距离，速度差会让弹丸后来靠近；需要宽而稳定的通路时缩小速度差、增大间隔与间距。

## 类图与生命周期

```mermaid
classDiagram
TouchInteractor --> SenseController : 触觉许可
TouchInteractor --> ActorMotor2D : 当前或最后朝向
TouchInteractor --> PushableBox : 活动列表与TryPush请求
TouchInteractor --> Physics2D : 玩家与箱子碰撞对
PushableBox --> Rigidbody2D : 普通物理与限距短推
PushableBox --> Physics2D : Collider扫掠与碰撞配对过滤
ActorOverlapArea --> PushableBox : 压板与防夹资格
AmbientProjectileEmitter --> AmbientProjectile : 有限数量 生成配置
AmbientProjectile --> Physics2D : 初始重叠 与多命中 CircleCast
AmbientProjectile --> TouchDamageReceiver : 是否吸收弹丸
TouchDamageReceiver --> SenseController : 触觉开关
TouchDamageReceiver --> Health : 伤害与保护
AmbientProjectile --> AmbientProjectileVisual : 飞行表现与碎散
AmbientProjectileVisual --> WorldVisualGroup : 动态渲染器注册
PushableBox --> WorldVisualGroup : 箱子显隐
PlayerHealthPresenter --> Health : 显示剩余生命与保护
```

TouchInteractor 在早于普通移动的 FixedUpdate 更新碰撞对，Changed 事件在感官切换当帧立即更新。箱子注册列表只记录活动对象，不进行逐帧全场景查找；OnEnable/OnDisable 成对注册与订阅。

ActorMotor2D 保存最后非零面向；PlayerController 在处理本帧感官切换前先更新 Face，因此同时按方向与 3 使用新方向。TouchInteractor 只在触觉开启事件请求 TryPush，不在每帧反复推；PushableBox 不读取感官，短推期间逐步扫掠并限幅动态刚体速度，达到距离或遇阻时清主动速度，之后恢复普通物理推动。暂停时 FixedUpdate 不执行，短推也暂停。

弹丸在 FixedUpdate 检测和移动；先检查初始重叠，再按距离顺序处理整个步长的 CircleCast 结果，使用可增长的复用列表，不能因为虚化玩家或固定数组容量截断后方障碍。逻辑根对象始终沿直线前进，Visual 在 Update 改变图片子对象。碎散时停止命中，仅延迟销毁图形。

WorldVisualGroup 新增 Register / Unregister 接口，让运行时产生的弹丸立即继承当前显隐，不会闭眼生成后闪现一帧。它只改 forceRenderingOff，不改 enabled，不会重新显示已经进入碎散阶段的主体图片。

## 验证入口

2026-10-11：Unity 编译、Perception → 触觉 → 验证箱内挤出通过（TOUCH_PUSH_PASS），覆盖朝向/静止、距离上限、墙角向外与沿墙、高速薄墙、其他箱子阻挡、玩家不弹飞、分离后碰撞恢复和重复请求。Perception → UI → 验证对话密码与暂停通过（INTERACTION_UI_PASS），覆盖真实重试按钮、保护期主动死亡、当前检查点复活、能力/永久门保留与箱子不复位。未做最终平台构建。

`Perception.EditorTests.TouchChecks.RunBatch` 在隔离工程验证主场景接线、真实拾取、穿箱/推箱、箱内切换、怪物推动、箱子压板与防夹、多碰撞体虚化玩家后的箱子、薄墙与开关门、外观独立、动态显隐、三次有效命中和重生不复位世界。HearingChecks、PressurePlateChecks、DeathRespawnChecks 用于相关回归。

2026-10-04：Unity 2022.3.62f3 隔离工程编译及上述四项 Play Mode 检查均通过。主场景回写前核对原文件哈希和既有对象，原有位置、旋转、缩放、父级及音频引用保留。听觉回归改为用独立空音频声源测试，不再要求用户场景的音频引用必须为空。未做目标平台构建或最终美术效果验收。

手动体验：拾取触觉，按 3 关闭后穿箱，再开启推箱；把箱子推到压力板或弹幕前；观察弹丸在无触觉时穿过玩家而被箱子挡住；开启触觉连续承受三次有效命中。按 1 关闭视觉后新增对象隐藏，但撞墙金线和听觉短弧仍在。最后按需要替换图片，调整密度并检查空隙是否足够玩家通过。


## 关卡天气配置（2026-10-13）

主场景 `World / 20_Levels 关卡玩法 / L01、L02、L03、L05 / 70_Areas 区域与弹幕`：

- L01 的 `Weather 花瓣` 覆盖截图中的完整庭院；L02 的 `Weather 雪` 覆盖大雪地；L03 的 `Weather 雪` 覆盖上方小迷宫。
- L05 的 `Weather 双板天气` 覆盖截图中的主房间和连接通道，不包含远处未出现在截图中的上方附加区域。根上 `PressurePlateWeather.Source` 指向已有 `L05_DualPlateCharge 双板触觉蓄力`，三个子组分别为 Rain 雨、Snow 雪、Stars 金色星芒。
- 0 块压下发雨、1 块发雪、2 块发金色星芒（2026-10-14 替换原第五关花瓣外观，第一关花瓣不变）；松开实时回退。只切换后续发射，旧弹丸继续飞行；蓄力完成不锁定天气。它读取原 PressurePlate 的状态，所以箱子或其他有效压板对象都遵守同一规则。
- 每组内 `Band XX 发射带` 按至多 8 世界单位高度分段。选中可见生成带与蓝色飞行边界。飞行范围相对发射器，不受玩家感官影响；地图玩法、碰撞、出生点均未移动，没有保留安全缓冲区。
- 旧 `Ambient Projectile Area` 仅禁用组件，保留原配置，避免与新天气叠加。原 `AmbientProjectile.prefab` 不变。

| 天气 | 世界速度/秒 | 方向及随机偏角 | 图片尺寸 | 图片自转/秒 | 摆幅/频率 |
| --- | --- | --- | --- | --- | --- |
| 雨 | 1.6～2.0 | (0.02,-1)，±1.5° | 0.07225×0.357 | 0 | 0 |
| 雪 | 0.68～0.96 | (0.05,-1)，±3° | 0.17×0.17 | -15～15° | 0.04675 / 0.4Hz |
| 花瓣 | 1.04～1.44 | (0.14,-1)，±7° | 0.153×0.221 | -50～65° | 0.06375 / 0.65Hz |

发射间隔 0.30～0.367 秒；本轮速度变为调整前的 80%、每秒发射量变为 60%，稳态密度约为调整前的 75%（实际受随机、箱子遮挡、边界和数量上限影响）。生成最小间距 0.3，雨随机尺寸 0.85～1.2，其余 0.8～1.25；可以直接调 Particles Per Emission 增减密度。雨和花瓣仍随机使用两张素材；所有雪发射器和雪预制体默认图片只使用 L04_snow_b。

三份弹丸预制体位于 `Assets/Prefabs/World/Weatherrain.prefab`、`Weathersnow.prefab`、`Weatherpetal.prefab`。发射器配置方向、批量、速度、寿命、图片及随机参数；预制体上的 AmbientProjectileVisual 调整图片尺寸、摆动与初始角度，AmbientProjectile 调整命中半径（雨 0.0425，其余 0.06375）。图片大小不自动改变伤害半径。

六张 PNG 复用用户提供工程的 `Level04Rain/Textures` 素材，复制到本工程同名资源目录并独立导入，不修改外部工程。天气弹幕始终保留玩家与 PushableBox 检测；墙、门、机关等其他非 Trigger 实体由统一环境开关决定（当前默认挡弹）。关闭触觉继续穿过玩家检查后方箱子；关闭视觉仅隐藏，模拟继续；雨雪花均扣 1 血。碎片在实际撞箱时才创建，不给每颗飞行弹丸预建三个 Renderer。

`PressurePlateWeather` 位于 Scripts/World，Update 只读取原双板数量，数量变化才启停子组，不接管蓄力、门和存档。`DualPlateCharge.PressedPlateCount` 为只读查询；AmbientProjectileEmitter 管密度与边界，AmbientProjectile 管过滤与伤害，AmbientProjectileVisual 管图片与碎片。验证入口：`Perception/验证/关卡天气弹幕`（运行中测试场景实例，不保存运行时状态）。

首次接入时验证（降难度前）：Unity 编译、真实场景 Play Mode 天气规则检查通过；第二次采样 12 秒后 3543 颗弹丸，编辑器平均帧时间约 19.2ms（仅当前机器/场景采样，不代表发布构建性能）。已查看第五关雨幕的 Game 视图；各关完整难度仍需沿实际路线试玩调节。场景差异检查没有删除已有对象，既有位置、缩放、旋转和父级均未改变。

前次雨幕难度微调：四个雨发射带的速度从 3.6～4.4 降为 2.5～3.1，约慢 30%；每轮从 21 颗减至 15 颗，避免降速后画面密度增加；寿命相应延长以覆盖原范围。雪与花瓣不变。

再次降低全体天气难度：以用户最新雨速 2～2.5 为基准，全部 27 个天气发射带速度再减 20%、间隔除以 0.6（每秒发射量减 40%），图片尺寸和命中半径减 15%，摆幅等比缩小，寿命调整以维持原覆盖范围。13 个雪发射器仅引用 L04_snow_b，雪预制体默认图同步更新；snow_a 资源保留但不再用于天气。本次仅配置调整，核对了场景与预制体差异，未重复运行玩法测试。


## 第五关星芒外观（2026-10-14）

第五关双板天气的第三组使用独立 `Assets/Prefabs/World/Weatherstar.prefab`。主体是 0.221×0.221 的金色星芒图片，保留原亮核与柔光；连续渐细光尾由两层 TrailRenderer（亮芯＋柔光）负责，真实 ParticleSystem 只负责稀疏闪点和消散。第一关仍使用原 Weatherpetal 和原花瓣图片；原花瓣预制体没有修改。

图集 `Assets/Art/Level04Rain/Textures/GoldenStarBarrage_Atlas.png` 保留 PNG 原像素和 GUID，仅 GoldenStar_1～3 用作弹丸。GoldenStar_4 是轨迹参考，不参与发射；保留切片以便参考，不删除原图。切片去掉大片透明留白，保留柔光，枢轴对齐亮核。星芒不再横摆或随机自转，亮核保持在原命中中心，窄峰脉冲让尖芒短促亮起再回落，星核始终可见，位置保持在命中中心。

Weatherstar 的 AmbientProjectile 保留原命中半径 0.063750006、伤害 1 和碰撞筛选。第五关原发射速度、密度、方向、寿命、随机尺寸与飞行范围不变，只有图片自转设为 0。`PressurePlateWeather` 的序列化字段 `_petals` 为保持兼容仍保留原名，其引用对象现在显示为 `Stars 金色星芒`。视觉关闭隐藏主体和粒子，模拟继续；切换天气不清除已发射弹丸。

`World/StarProjectileVisual` 是 Weatherstar 独有的表现组件，Awake 缓存原 AmbientProjectile，Begin 缓存主体图片/原始缩放并取得共享粒子系统，LateUpdate 按实际位移取样，不改根 Transform 或碰撞路径。连续光尾默认保留真实路径 0.7 秒，亮芯宽 0.022 世界单位、柔光宽为四倍，向尾端同时收细和降低亮度；共用 MeteorTrail 加色柔边材质，无需开启全屏 Bloom。每 0.045 世界单位取样，每三次出现一个小闪点，0.6 秒消散、透明度 0.5；主体使用 1.4 Hz 窄峰闪光，Twinkle Amount 为 0.24。暂停不继续取样或闪烁。参数在星芒预制体可调整，原场景装饰星尘不变。

`World/StarParticleField` 按 WorldVisualGroup 共用一个世界空间 ParticleSystem，最多 4096 个粒子；所有粒子为无碰撞的纯表现，不承担伤害、追踪或路径判定。使用共享 `Assets/Art/Level04Rain/StarDustParticle.mat` 与同名程序化 Shader，避免每颗弹丸创建材质或多个粒子系统。尾迹停留在真实经过的位置，粒子颜色/大小随寿命衰减；碰撞散出 6 个小星点，寿命/越界结束散出 3 个更暗星点。主体回收后粒子继续衰减，不延长危险存在时间。

AmbientProjectileVisual 只在有 StarProjectileVisual 时转交表现，雨雪花瓣沿用原 Update 与碎片。AmbientProjectile 的结束分支仅通知表现，命中筛选、速度积分与伤害规则不变。StarParticleField 创建时注册 WorldVisualGroup，销毁时退注册并清理缓存，不新增全局事件。`StarWeatherEffectsSetup` 仅编辑器接线，`StarWeatherEffectsChecks` 在隔离工程检查状态和原天气回归，均不挂场景。

2026-10-14 补全验证：STAR_EFFECTS_PASS，覆盖原雨雪花瓣碰撞/触觉伤害与天气回归、星芒位移尾迹/闪烁/碰撞和寿命消散、关闭视觉、暂停、主体销毁后粒子衰减及 250 颗星芒复用一个系统。密集测试仅核对系统数量和粒子上限，不作为发布性能结论。

首次仅替换图片的检查记录为 GOLDEN_STAR_PASS；本次已按用户澄清改为前三款主体与独立粒子表现。未验证发布构建。

## 一键环境挡弹开关

`GameScenes / World` 根对象上的 **Projectile Environment Collision** 组件：勾选 **Environment Blocks Projectiles** 时，全部雨、雪、花瓣及原弹幕都被墙、关闭的门、机关等非 Trigger 实体挡住并碎散；取消后穿过这些实体。默认已开启。箱子始终挡弹，玩家仍由触觉决定是否受伤；Trigger 区域不挡弹，打开的门没有启用实体碰撞也不会挡弹。

不必给墙或每个发射器单独接线。`AmbientProjectile.Launch` 从原 WorldVisualGroup 对象缓存此组件引用，每次命中读取最新开关；运行中勾选/取消对已经飞行和新生成的弹丸同时有效。组件禁用相当于关闭环境挡弹。编辑模式修改并保存场景可保留设置，Play 中修改退出后按 Unity 规则恢复。

新类 `Assets/Scripts/World/ProjectileEnvironmentCollision.cs` 只保存统一布尔值，没有逐帧逻辑；`AmbientProjectile` 继续负责沿途多命中筛选、箱子阻挡、触觉伤害和碎散。该组件不修改任何环境 Collider、Physics2D 碰撞矩阵、天气速度或密度。实际场景仍复用同一个 WorldVisualGroup；若将来新建独立组，需要在该组对象上配置对应控制组件。

2026-10-14 流星表现修订：StarParticleField 同时登记连续光尾的显隐与生命周期；命中或仅组件关闭时停止发射并将无碰撞尾迹转交给共享对象，0.7 秒后退注册并销毁。若弹丸或祖先 GameObject 正在停用，OnDisable 只停止并清空尾迹，不修改父层级；共享组件下一次 LateUpdate 回收，退出运行/卸载时随父对象销毁，避免 Unity 禁止停用期间 SetParent 的报错。暂停遵循游戏时间。没有新增 MonoBehaviour，也没有改变弹丸速度、发射方向、伤害或场景接线；Weatherstar 新增 Trail Material（MeteorTrail.mat）、Tail Width、Tail Time，已经配好。原前三张星芒图和第四张参考图保持原像素。新增 Play Mode 检查覆盖双层真实轨迹、收尖曲线、闭眼隐藏、主体销毁后保留尾迹及到期清理。

2026-10-14：所有场景取消弹幕受伤数字飘字，ProjectileHitPresenter 仅保留轻闪与原视觉过滤；不改实际扣血。GameScenes 的 PlayerHealthPresenter 血量调试框默认关闭，可用 Show Debug Health 临时查看。结局关闭感官后的碎散规则见 CurrentArchitecture.md。
