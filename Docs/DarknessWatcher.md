# 暗视觉怪物

2026-10-12 动画增量：正式主场景第四关数字谜题中央的 `DarknessWatcher/Darkness Watcher/Body` 使用纯黑四方向图集，移动根节点新增 FourDirectionAnimator，Body 新增 Animator。仅该实例的 DarknessWatcherPresenter 开启 Use Animated Sprite；原 VisionLink 显隐、追逐、伤害与声音规则继续使用现有组件，其他实例与预制体保留原两图表现。详细接线与待验证范围见 [CharacterAnimation.md](CharacterAnimation.md)，下文旧回归结果不代表本轮动画已验收。

## 已实现规则

- 玩家中心位于固定矩形内且关闭视觉时激活；激活后追逐玩家。开着视觉进入不会激活。
- 再次开启视觉不会解除激活。离开矩形立即失活，停在当前位置；之后可再次激活。
- 已激活且玩家无视觉：接触玩家致死。未激活不造成伤害。
- 已激活且玩家有视觉：沿用玩家 VisionSensor.Range，进入范围请求致死伤害，忽略墙体遮挡。不按摄像机画面判定，也不无限距离致死。
- 移动复用 EnemyBrain 和 ActorMotor2D，仍受实体墙阻挡，没有绕墙寻路。矩形限定激活资格，不额外限制怪物位置。
- 伤害经 Health，尊重受伤/重生保护；保护结束后仍满足条件会再次请求伤害。
- 玩家死亡时回到首次 Awake 记录的位置并解除激活。重生后如果玩家仍在矩形内且无视觉，会重新激活，建议重生点放在区域外。
- 默认实例的待机/激活分别配置 Sprite 和循环 Clip；第四关指定动画实例由实际移动驱动四方向 Idle/Walk，Presenter 只切换循环 Clip。无视觉隐藏图片，逻辑继续。声音始终在世界中产生，只有开启听觉才接收音频与红色短弧；沿用距离衰减和穿墙规则。

## 摆放与接线

1. 拖入 `Assets/Prefabs/Enemies/DarknessWatcher.prefab`。本次不自动摆放主场景实例。
2. 根对象 BoxCollider2D 是固定区域，保持 Is Trigger，修改 Size / Offset 或 Edit Collider。不要把区域移到怪物子对象下，也不要整体缩放根对象来调整范围，以免怪物一起缩放。
3. 子对象 **Darkness Watcher** 才是移动怪物，可以单独摆放其初始位置。ActorMotor2D.Move Speed 沿用原预制体的 1，可调整。
4. 选中根对象，执行 **Perception → 补齐选中暗视觉怪物的玩家与声场引用**，然后保存场景。手动接线则将 DarknessWatcher.Observer 和 VisionLink.Observer 设为 Player 的 VisionSensor，SoundEmitter.Field 设为场景 Sound Field。
5. 普通实例在 DarknessWatcherPresenter 中填 Idle Sprite / Active Sprite、Idle Clip / Active Clip。图片未填时使用原注视者占位图，空音频仍产生红色声纹。第四关中央黑影由人物动画安装器单独开启 Use Animated Sprite，此时图片交由 Body 的 Animator 播放，Idle/Active Sprite 不再覆盖动画；不要为所有同类实例勾选此项。
6. 视觉致死距离配置在 **Player / VisionSensor / Range**，也影响复用该传感器的旧怪物。声音范围在怪物 SoundEmitter.Radius，颜色在 Indicator Color，Override Indicator Color 已开启。

无需加入 PlayerRespawn 的旧怪物列表，新组件监听玩家 Health.Died 自行复位。不要额外挂回 ContactAttack，否则会出现无条件接触伤害。复制整个实例即可共享玩家和声场，同时各自持有独立矩形与状态。

## 类职责与生命周期

| 类 | 职责与依赖 |
| --- | --- |
| AI/IChaseTarget | 统一目标提供接口，供 VisionLink 和 DarknessWatcher 复用追逐逻辑 |
| AI/DarknessWatcher | 状态、矩形判定、视觉/接触伤害和死亡复位；Update、物理目标查询及视觉变化时检查规则 |
| AI/DarknessWatcherPresenter | 订阅状态切换图片/循环音频，LateUpdate 补启尚未启动的声源；动画实例只切音频，与伤害和移动分离 |
| World/FourDirectionAnimator | 仅指定黑影实例复用；从根 Rigidbody2D 的实际位移驱动 Body Animator 的四方向 Idle/Walk，不决定怪物激活或视觉显隐 |
| AI/EnemyBrain（扩展） | 可选 Target Source，留空沿用原视觉联系与巡逻，统一输出移动意图 |
| Senses/VisionSensor（扩展） | CanSee 可选忽略遮挡，默认 false，旧怪物不变 |
| SoundEmitter / SoundField / SoundEvent / HearingPresenter（扩展） | 可选声源颜色随位置快照保留；未配置的声源仍使用原淡青色 |
| Editor/DarknessWatcherSetup、DarknessWatcherChecks | 生成预制体、选中实例接线和隔离回归，不进入构建 |

VisionLink 控制 Renderer 显隐，Presenter 默认换 Sprite，开启 Use Animated Sprite 的实例让 Animator 控制帧图片。事件订阅在 OnEnable、退订在 OnDisable。无新增 Layer、输入或游戏场景。

## 验证

2026-10-08：Unity 隔离工程编译和 `Perception.EditorTests.DarknessWatcherChecks.RunBatch` 通过，输出 DARKNESS_WATCHER_PASS。覆盖进入安全、激活追逐、开视觉保持激活、离区停止、默认视觉仍被墙遮挡/特殊检测忽略墙、实体碰撞致死、声音颜色/听觉许可及死亡复位。

还需 Play Mode 检查两套素材、实际音频与红色短弧观感；空音频不能验收听感。未验证目标平台构建。

补充回归：HEARING_PASS 通过；玩家真实死亡重生与新怪物自行复位的组合通过。旧 WatcherChecks 依赖已删除的瓦片场景，未完成该入口，改用当前主场景的 PatrolWatcherChecks；补齐自动收集逻辑后，该入口输出 PATROL_WATCHER_PASS。
