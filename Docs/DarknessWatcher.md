# 暗视觉怪物（石天使）

## 当前规则：2026-10-18 FX 修订

- 玩家中心位于固定矩形内且关闭视觉时激活，随后追逐。开着视觉进入不会激活。
- 再次开启视觉不会解除激活。离开矩形立即失活、停止移动；之后可以再次激活。
- **激活后只有实体碰到玩家才请求致死伤害，开启与关闭视觉使用同一规则。** 不再把玩家视野范围当成攻击范围，不在隔墙看到怪物时杀死玩家。
- 未激活、玩家离开区域或游戏暂停时不伤害。伤害仍交给 Health，尊重受伤/重生保护；保护结束后仍接触则再次请求伤害。
- 移动复用 EnemyBrain 和 ActorMotor2D，仍受实体墙阻挡，没有新增绕墙寻路。矩形限定激活资格，不额外限制怪物位置。
- 玩家死亡时回到首次 Awake 记录的位置并解除激活。重生后如果玩家仍在矩形内且关闭视觉，会重新激活，重生点宜放在区域外。
- 待机/激活素材与声音保持原接线。无视觉隐藏图片但继续模拟；音频与声纹仍遵守听觉开关。

## 本次修复原因

旧 Evaluate 在怪物激活且开启视觉后调用 `VisionSensor.CanSee(transform, true)` 请求伤害，`true` 会忽略墙体。当前主场景玩家 Range 为 1.6 世界单位，约 6.4 个瓦片，远大于玩家与石天使实体接触所需的约 0.45 单位中心距离。因此玩家即使尚未碰到怪物，开眼也会在远处或墙后死亡。这与怪物是否真正穿过墙面是两件事。

FX 已删除这条视野伤害分支。Evaluate 只更新激活和目标资格；OnCollisionEnter2D / OnCollisionStay2D 先重新确认玩家、区域与暂停状态，再向 Health 请求伤害。没有新增攻击半径、射线、隐藏碰撞或运行时管理器。两个现有石天使共用同一组件，其他怪物类型的伤害规则不变。

## 摆放与接线

1. 使用 `Assets/Prefabs/Enemies/DarknessWatcher.prefab`。根对象的 BoxCollider2D 是固定活动区域，保持 Is Trigger；改 Size / Offset，不把区域挂到移动怪物下。
2. 子对象 Darkness Watcher 是移动实体，可单独调整初始位置。保留原 Dynamic Rigidbody2D、Continuous 连续碰撞和 CircleCollider2D。实际体型以 Collider 为准，不用扩大玩家的视野来调伤害距离。
3. DarknessWatcher.Observer 和 VisionLink.Observer 指向 Player 的 VisionSensor；SoundEmitter.Field 指向场景 Sound Field。可执行 `Perception → 补齐选中暗视觉怪物的玩家与声场引用`。
4. 图片/声音由 DarknessWatcherPresenter 的 Idle / Active Sprite 和 Clip 管理，SoundEmitter.Radius 管声音范围。Player / VisionSensor / Range 只管理视觉，与该怪物伤害距离无关。
5. 不额外挂 ContactAttack，避免绕过激活资格产生无条件伤害。无需添加 PlayerRespawn 列表；DarknessWatcher 监听 Health.Died 自行复位。

## 类职责与生命周期

| 类 | 当前职责 |
| --- | --- |
| AI/DarknessWatcher | 活动矩形、视觉关闭激活、目标资格、实体接触伤害、死亡复位 |
| AI/IChaseTarget | 统一提供目标位置，供 EnemyBrain 查询 |
| AI/EnemyBrain | 读取目标并输出移动意图，不负责石天使伤害距离 |
| World/ActorMotor2D | FixedUpdate 更新移动速度；由 Physics2D 处理真实碰撞 |
| Senses/VisionSensor 与 VisionLink | 感官状态与显示资格；不承担石天使攻击范围 |
| AI/DarknessWatcherPresenter | 订阅激活状态切换图片/循环声，与伤害和移动分离 |
| World/Health | 生命、受伤保护、死因与死亡/复活事件 |

```mermaid
classDiagram
DarknessWatcher ..|> IChaseTarget
EnemyBrain --> IChaseTarget : 查询目标
EnemyBrain --> ActorMotor2D : 移动意图
DarknessWatcher --> VisionSensor : 视觉开关
DarknessWatcher --> Health : 实体接触伤害 / 死亡复位
DarknessWatcherPresenter --> DarknessWatcher : 激活事件
```

Awake 记录初始世界位置；OnEnable/OnDisable 成对订阅和退订视觉及死亡事件。Update、视觉变化和目标查询更新激活资格；物理碰撞回调重新确认资格后伤害。死亡时停止意图和刚体速度、复位位置。禁用时解除激活并停止移动。没有新增类、Layer、输入或 Inspector 必填项。

## 验证记录

2026-10-18 配对回归使用隔离工程中实际 GameScenes 玩家、石天使、原活动矩形及真实 Physics2D 碰撞，原始脚本和修复脚本分别启动：

- 原始版 10 项通过：1.1 单位距离尚未实体接触时开眼死亡；临时实体墙和原数字墙迷宫墙后同样死亡，明确复现原缺陷。
- 修复版 43 项通过：1.5、1.1、0.7 单位距离切换视觉安全；临时薄墙与原活动区数字墙阻挡移动和伤害；实际接触时开/关视觉均致死；未激活、离区、暂停、Health 保护期间安全；保护结束/恢复游戏后的 CollisionStay 能正确伤害；离区停止、死因与死亡位置复位正确。
- 两轮 Unity 错误均为 0，验证脚本与 FX 生产脚本 SHA256 一致。结果见工作区 `output/FactoryCollision_20261018/AttackBaseline` 和 `AttackFixed`，`attack-code.diff` 保留代码差异。

真实物理边界用手动 Physics2D 步进稳定复现；测试角色、原墙和刚体来自场景。临时传送/墙体/禁用均仅在隔离 Play 中存在，未保存回生产场景。前一轮 Factory Play02 的 175 项检查另已验证新包墙格、原墙 32 次真实 EnemyBrain 追逐阻挡，见 FactoryWallCollision.md。

2026-10-08 的 DARKNESS_WATCHER_PASS 是旧规则历史记录，其中“视觉距离内隔墙致死”已废弃。原 DarknessWatcherChecks 的相关断言同步为隔墙安全；该旧入口依赖已删除的 PerceptionWatcher 场景，本次不声称重新跑通旧入口。音频素材观感及目标平台构建不属于本轮攻击边界回归。
