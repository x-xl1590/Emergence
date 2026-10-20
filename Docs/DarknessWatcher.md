# 暗视觉怪物

## 已实现规则

- 玩家中心位于固定矩形内且关闭视觉时激活；激活后追逐玩家。开着视觉进入不会激活。
- 再次开启视觉不会解除激活。离开矩形立即失活，停在当前位置；之后可再次激活。
- 已激活且玩家无视觉：接触玩家致死。未激活不造成伤害。
- 已激活且玩家有视觉：沿用玩家 VisionSensor.Range，进入范围请求致死伤害，忽略墙体遮挡。不按摄像机画面判定，也不无限距离致死。
- 移动复用 EnemyBrain 和 ActorMotor2D，仍受实体墙阻挡，没有绕墙寻路。矩形限定激活资格，不额外限制怪物位置。
- 伤害经 Health，尊重受伤/重生保护；保护结束后仍满足条件会再次请求伤害。
- 玩家死亡时回到首次 Awake 记录的位置并解除激活。重生后如果玩家仍在矩形内且无视觉，会重新激活，建议重生点放在区域外。
- 待机/激活分别配置 Sprite 和循环 Clip。无视觉隐藏图片，逻辑继续。声音始终在世界中产生，只有开启听觉才接收音频与红色短弧；沿用距离衰减和穿墙规则。

## 摆放与接线

1. 拖入 `Assets/Prefabs/Enemies/DarknessWatcher.prefab`。本次不自动摆放主场景实例。
2. 根对象 BoxCollider2D 是固定区域，保持 Is Trigger，修改 Size / Offset 或 Edit Collider。不要把区域移到怪物子对象下，也不要整体缩放根对象来调整范围，以免怪物一起缩放。
3. 子对象 **Darkness Watcher** 才是移动怪物，可以单独摆放其初始位置。ActorMotor2D.Move Speed 沿用原预制体的 1，可调整。
4. 选中根对象，执行 **Perception → 补齐选中暗视觉怪物的玩家与声场引用**，然后保存场景。手动接线则将 DarknessWatcher.Observer 和 VisionLink.Observer 设为 Player 的 VisionSensor，SoundEmitter.Field 设为场景 Sound Field。
5. 在 DarknessWatcherPresenter 中填 Idle Sprite / Active Sprite、Idle Clip / Active Clip。引用先留空；图片未填时使用原注视者占位图，空音频仍产生红色声纹。
6. 视觉致死距离配置在 **Player / VisionSensor / Range**，也影响复用该传感器的旧怪物。声音范围在怪物 SoundEmitter.Radius，颜色在 Indicator Color，Override Indicator Color 已开启。

无需加入 PlayerRespawn 的旧怪物列表，新组件监听玩家 Health.Died 自行复位。不要额外挂回 ContactAttack，否则会出现无条件接触伤害。复制整个实例即可共享玩家和声场，同时各自持有独立矩形与状态。

## 类职责与生命周期

| 类 | 职责与依赖 |
| --- | --- |
| AI/IChaseTarget | 统一目标提供接口，供 VisionLink 和 DarknessWatcher 复用追逐逻辑 |
| AI/DarknessWatcher | 状态、矩形判定、视觉/接触伤害和死亡复位；Update、物理目标查询及视觉变化时检查规则 |
| AI/DarknessWatcherPresenter | 订阅状态切换图片/循环音频，LateUpdate 补启尚未启动的声源，与伤害和移动分离 |
| AI/EnemyBrain（扩展） | 可选 Target Source，留空沿用原视觉联系与巡逻，统一输出移动意图 |
| Senses/VisionSensor（扩展） | CanSee 可选忽略遮挡，默认 false，旧怪物不变 |
| SoundEmitter / SoundField / SoundEvent / HearingPresenter（扩展） | 可选声源颜色随位置快照保留；未配置的声源仍使用原淡青色 |
| Editor/DarknessWatcherSetup、DarknessWatcherChecks | 生成预制体、选中实例接线和隔离回归，不进入构建 |

VisionLink 控制 Renderer 显隐，Presenter 只换 Sprite。事件订阅在 OnEnable、退订在 OnDisable。原AI实现没有新增输入或游戏场景；2026-10-20 的玩家专用层与单向受力配置见下一节。

## 玩家推力隔离（2026-10-20）

用户反馈区域的石天使原为 Dynamic 刚体，玩家持续顶住会经接触解算移动它，可能把它推到门洞。本轮不改追逐、激活或伤害规则，只在原实体 Collider 的受力配置中区分玩家。

- `ProjectSettings/TagManager.asset` 的 Layer 9 命名为 `PlayerBody`。只给实际玩家碰撞体所在的 GameObject 配置：`GameScenes.unity` 的 Player（`817159302`）和 `EndingScene.unity` 的 Player（`1535431058`）。不要选择“同时修改子对象”，也不要把该层用于 UI、图像子对象、箱子或其它怪物。
- `Assets/Prefabs/Enemies/DarknessWatcher.prefab` 中移动子对象的实体 Collider2D （`1421854828387580922`）在 Layer Overrides → Force Receive Layers 中仅取消 `PlayerBody`：`0xFFFFFFFF` → `0xFFFFFDFF`（`4294966783`）。根对象的矩形 Trigger 仍是活动区，不改它来防推。
- Force Send Layers、Callback Layers、全局碰撞矩阵、刚体类型/质量/约束及原 ActorMotor2D/EnemyBrain 保持。不关闭接触回调、不冻结 Transform、不把天使改成 Static，也不扩大为所有怪物不受力。原玩家阻挡、Health 伤害、门洞 ActorOverlapArea 防夹、箱子推动/占板仍由原组件负责。

没有新增组件或 Inspector 对象引用，也没有新增生命周期；Unity 在加载原 Scene/Prefab 时读取上述 Layer/Collider 数据。复制玩家时只给实际碰撞体对象保留 PlayerBody；复制石天使时沿用该实体Collider的原受力配置，不要用重建Prefab或全局改Layer矩阵代替。

本轮隔离原生 Play 已复现旧推力，验证触觉开/关两态四向持续顶推、天使真实激活自主移动/推箱/墙阻挡、原箱子触觉开可推/关可穿、天使附近原压板开门、离板进入原门洞保持开门、离门洞后关门、再压板重开、实际接触致死与天使原点复位。该区域在当前主场景旧层级中名为 L05，按用户反馈一并修复两只石天使。没有完整通关、冲刺专项或Android真机测试；保持原相关脚本与碰撞矩阵的哈希不变。下方2026-10-08历史结果不是本轮验收结果。

## 验证

2026-10-08：Unity 隔离工程编译和 `Perception.EditorTests.DarknessWatcherChecks.RunBatch` 通过，输出 DARKNESS_WATCHER_PASS。覆盖进入安全、激活追逐、开视觉保持激活、离区停止、默认视觉仍被墙遮挡/特殊检测忽略墙、实体碰撞致死、声音颜色/听觉许可及死亡复位。

还需 Play Mode 检查两套素材、实际音频与红色短弧观感；空音频不能验收听感。未验证目标平台构建。

补充回归：HEARING_PASS 通过；玩家真实死亡重生与新怪物自行复位的组合通过。旧 WatcherChecks 依赖已删除的瓦片场景，未完成该入口，改用当前主场景的 PatrolWatcherChecks；补齐自动收集逻辑后，该入口输出 PATROL_WATCHER_PASS。

本轮原生验收报告位于本地工作区 `output/AngelGrassFix_20261020/Angel/Play04/result.json`，59 条检查、运行时错误 0。验证脚本仅在隔离副本，不进入发布。
