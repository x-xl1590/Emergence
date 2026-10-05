# 触觉、箱子与环境弹幕

## 规则

- 触觉拾取物自动解锁并开启触觉，按 3 切换，未获得不能启用。
- 未获得或关闭触觉时，玩家穿过箱子；开启时通过真实 2D 物理推动箱子。墙、关闭的门和边界不受影响。
- 箱子始终保留实体，可以被怪物推动、挡弹丸、压住压力板。门洞有箱子时延迟关门，避免夹箱。
- 玩家在箱子内部开启触觉时，这一对碰撞暂时仍忽略，离开箱子后恢复，防止物理解算把玩家或箱子弹飞。弹丸伤害许可立即跟随触觉，不等待这一碰撞恢复。
- 弹丸的图片、透明度、摆动、旋转、移动路径不读取触觉。未获得/关闭触觉的玩家被命中查询跳过，继续检查同一路径后面的物体。
- 开启触觉的玩家挡下弹丸并向 Health 请求 1 点伤害；主场景生命为 3，三次有效命中死亡。默认受伤保护 0.5 秒，保护期间弹丸消失但不扣血。怪物保持接触即死，也尊重保护时间。
- 碰到箱子、墙、关闭的门及其他非 Trigger 碰撞体时消失并轻微碎散。打开的门和拾取物/压力板触发区不阻挡弹丸。弹丸不会推动或伤害箱子、怪物。
- 死亡只沿用原来的玩家/怪物重生流程：保留感官解锁并全部关闭。箱子位置、既有弹幕和发射进度不重置。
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
| 同上 | Size Range、Spin Range | 图片随机倍率、每秒旋转角度，不改变命中半径 |
| 同上 | Min Spawn Separation | 新弹丸与现有飞行弹丸的生成间距；拥挤时跳过本次发射，不补发一大批 |
| 同上 | Lifetime、Max Alive | 寿命与此发射器的数量上限（含尚在碎散的对象），避免无限积累 |
| 同上 | Sprites、Tint | 可选图片数组及半透明颜色；空数组使用预制体的图片 |
| 弹丸预制体 / AmbientProjectile | Hit Radius、Damage、Hit Layers | 沿途扫掠半径、伤害、参与检测的层；默认所有层的非 Trigger 碰撞体 |
| 弹丸预制体 / AmbientProjectileVisual | Dimensions、Initial Angle Range | 图片尺寸与初始角度，不改变根对象轨迹 |
| 同上 | Sway Amplitude、Sway Frequency | 图片子对象的轻微横向摆动幅度和频率 |
| 同上 | Scatter Lifetime、Scatter Distance | 三片轻碎散的持续时间与扩散距离 |
| Player / TouchDamageReceiver | Hit Protection | 有效弹丸伤害后的保护时间，默认 0.5 秒 |
| Player / Health | Max Health | 玩家最大生命，当前场景 3；重生恢复满值 |
| 箱子 / Rigidbody2D | Mass、Linear Drag | 推动阻力与松手后的滑动程度；保持 Gravity Scale=0、冻结旋转 |

可从这些方向调整表现：花瓣使用小偏角、低速、轻摆动和随机旋转；雨使用向下方向、偏角 0、细长图片、初始角度固定、旋转及摆动为 0；雪使用更低速度与更大摆动；星星使用星形图片、小摆动和低转速。生成间距只限制生成时的距离，速度差会让弹丸后来靠近；需要宽而稳定的通路时缩小速度差、增大间隔与间距。

## 类图与生命周期

```mermaid
classDiagram
TouchInteractor --> SenseController : 触觉许可
TouchInteractor --> PushableBox : 活动箱子注册列表
TouchInteractor --> Physics2D : 玩家与箱子碰撞对
PushableBox --> Rigidbody2D : 自然受力 无移动指令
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

弹丸在 FixedUpdate 检测和移动；先检查初始重叠，再按距离顺序处理整个步长的 CircleCast 结果，使用可增长的复用列表，不能因为虚化玩家或固定数组容量截断后方障碍。逻辑根对象始终沿直线前进，Visual 在 Update 改变图片子对象。碎散时停止命中，仅延迟销毁图形。

WorldVisualGroup 新增 Register / Unregister 接口，让运行时产生的弹丸立即继承当前显隐，不会闭眼生成后闪现一帧。它只改 forceRenderingOff，不改 enabled，不会重新显示已经进入碎散阶段的主体图片。

## 验证入口

`Perception.EditorTests.TouchChecks.RunBatch` 在隔离工程验证主场景接线、真实拾取、穿箱/推箱、箱内切换、怪物推动、箱子压板与防夹、多碰撞体虚化玩家后的箱子、薄墙与开关门、外观独立、动态显隐、三次有效命中和重生不复位世界。HearingChecks、PressurePlateChecks、DeathRespawnChecks 用于相关回归。

2026-10-04：Unity 2022.3.62f3 隔离工程编译及上述四项 Play Mode 检查均通过。主场景回写前核对原文件哈希和既有对象，原有位置、旋转、缩放、父级及音频引用保留。听觉回归改为用独立空音频声源测试，不再要求用户场景的音频引用必须为空。未做目标平台构建或最终美术效果验收。

手动体验：拾取触觉，按 3 关闭后穿箱，再开启推箱；把箱子推到压力板或弹幕前；观察弹丸在无触觉时穿过玩家而被箱子挡住；开启触觉连续承受三次有效命中。按 1 关闭视觉后新增对象隐藏，但撞墙金线和听觉短弧仍在。最后按需要替换图片，调整密度并检查空隙是否足够玩家通过。
