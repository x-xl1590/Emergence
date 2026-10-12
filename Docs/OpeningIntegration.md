# 主场景开场与感官解锁演出

本文保留此前把已调好的镜头和解锁动画接入 `PerceptionWatcher.unity` 的记录。2026-10-12 按用户最新要求，原开场演出在正式独立第一关 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity` 就地恢复，不用旧场景覆盖现美术，不重新生成关卡。

## 独立第一关恢复与会话边界（2026-10-12）

迁移曾删除原演出。本次只克隆原 `Opening Suspended Diamond` 完整子树（四符号与 Flight Guides）、`Opening Sequence` 和 `Screen Text` 下六个字幕节点，并恢复 `LevelFlow`、`OpeningTextCues`。字幕复用本关现 `ScreenTextPresenter`，玩家、世界、相机和物理组件均接现对象；禁用 `CourtyardLevelBootstrap`，避免其 Start 与原演出争用接管。`GameplayAudioDirector` 重接本关 LevelFlow/OpeningSequenceController，保留现音乐/音效库，Opening Scene 标记保持 false。

`LevelFlow._skipOpeningWithSession` 为新私有 SerializeField，默认 false；仅正式独立第一关设为 true，原 `_skipOpening` 保持 false。Awake 在会话应用前读取 `GameSessionState.HasSnapshot`，将跳过决定记录为 `_skipForThisRun`：无快照直接 Play 或清空会话跳入播放原挣脱/飞行/撞墙；有快照保留进度跳入使用原 SkipToGameplay 交接，不重播演出，也不自行重置生命/感官。决定仅对本次加载生效；同场景死亡继续由 PlayerRespawn 处理，不重新运行开场。

Editor-only `FirstLevelOpeningRecovery` 接受仓库根 `FirstLevelOpeningRecovery.request.json` 的一次性 `inspect/restore/validate` 请求，负责备份、演出子树克隆与引用重映射，并比较恢复前后的地图几何/玩家物理签名；无请求时不执行恢复。`FirstLevelOpeningChecks.Begin(reportPath)` 在临时 Play 中隔离加载第一关，不保存或关闭原编辑场景，退出 Play 由 Unity 恢复原编辑内容。恢复检查不能替代完整 52 秒镜头试玩。

### 本次实际验证（2026-10-12 09:28）

Unity 编译通过；增量恢复前后地图/玩家/碰撞签名一致，六条原字幕引用完整，旧整合场景和 `00_Opening` 磁盘未被覆盖。运行报告见 `output/第一关原演出恢复_20261012/runtime_report.json`：真实 Update 推进镜头/符号/Guide，末段通过真实 Physics2D 接触经历 ApproachWall→ContactPause→Playing；Health 致死后 PlayerRespawn 复活不重播；保留会话重载直接接管且无开场字幕闪现，清空会话重载重新进入 Opening。退出测试后第一关磁盘 Hash、原编辑场景清单/未保存标记与后台设置保持不变。

边界：四次 W 使用状态机输入模拟；飞行采用多时间点快进采样，未实时观看完整 52 秒，也未验证独立构建或整关通关。不能将此报告描述为完整镜头观感验收。

独立 `00_Opening.unity` 仍是流程/音频骨架，本次没有补演出、挂自动推进或改 UI 事件绑定；不能把它称为已可玩的开场。后续若用户另行要求独立开场，先统一交接方案，不能让 00 与第一关重复播放同一段原演出。

## 开场定位与连续撞墙

`LevelFlow.Awake` 读取场景玩家出生位置，调用 `OpeningSequenceController.SetSpawnTarget`。控制器以 180 单位轨迹终点反推开场宿主的位置，子级的四符号和引导线随宿主整体平移。因此移动玩家出生位置即可调整演出终点，不需要手动搬动开场图案。

主场景取消 Skip Opening。W 四次挣扎、第四次断线后自动离环；完整出环后拉远，四符号与后段同心圆依次描线，再收近至主场景原始正交视野（当前 Size 2）。参考飞行本段 52 秒，终点依然是玩家原出生位置。

**终点不再停下**：ReferenceFlightPose 新增可选出口速度，测试场景默认 0；正式场景由 LevelFlow 提供 `ActorMotor2D.MoveSpeed × 实际靠近输入长度`，当前为 1.368 单位/秒。最后一段 Hermite 曲线以此速度结束；玩家激活时 ActorMotor2D.BeginMoving 立即继承速度，后续仍由 FixedUpdate 驱动物理。PlayerCameraFollow 同时接收初始跟随速度。真正碰墙后才停止，短暂停留后交还控制。

旧整合场景历史配置曾把 Arrival Wall 接到 `Walls (1)`。独立第一关迁移已删除该节点，不能照抄旧引用：当前出生点 `(-1.9, -7.84)` 正上方真实碰撞墙为 `World/Room Grid/Walls`，本次恢复将 Arrival Wall 接到它，不移动墙体。Approach Direction 保持向上、Approach Input 为 0.45、Impact Pause 为 0.3；以后移动出生点仍须核对真实墙与方向。原 6 秒兜底保留用于错误接线防卡死，不作为正常交接成功证据。

开场背景保留供无视觉状态使用；交接隐藏开场符号和引导线，同时关闭开场菱形背景填充，避免在出生点遗留遮挡片。正式玩家图形与尺度由原 HandOffDiamond 交接。

## 解锁流程

四个现有 SensePickup 均引用玩家的 SenseUnlockFlow。流程为：

1. 首次拾取隐藏拾取物，保存并暂停 Time.timeScale、AudioListener.pause，清空玩家移动意图。
2. 0.6 秒淡入深色背景；符号居中画线 2.8 秒、停留 1.2 秒、淡出 0.8 秒。
3. 符号演出完成、背景仍遮住世界时，SenseController 解锁并自动开启该感官。
4. 0.8 秒淡回游戏画面，恢复进入演出前的时间比例和音频暂停状态。世界和操作由此恢复。

暂停时动画使用 unscaledDeltaTime。玩家移动、切换和交互沿用已有暂停检查；物理、怪物与弹幕停止推进。Health 暂停期间拒绝伤害，覆盖同一物理步内暂停后仍派发的碰撞回调，不另改正常战斗规则。

演出忙碌或已有密码门暂停时拒绝开始，不夺取其他流程的暂停所有权。完成前取消/禁用/死亡通知会恢复拾取物并释放本次暂停；若感官已提交，则保留已获得结果。普通玩家没有新跳过键。重复拾取已获得感官不重播、不强制打开已关闭的感官。OnTriggerStay2D 允许暂停时重叠的另一枚拾取物在恢复后重试，避免丢失拾取。

图标数组仍按视觉、听觉、嗅觉、触觉排列；状态枚举按视觉、听觉、触觉、嗅觉定义，SenseUnlockFlow 显式映射，禁止直接把枚举当数组下标。

## 类职责、生命周期与接线

| 组件 | 位置与职责 | 引用和实际挂载 |
| --- | --- | --- |
| LevelFlow | World；原开场、自动靠墙与输入接管；Awake 固定本次是否按快照跳过 | 独立第一关 Level Flow；开场、现 World/Player/墙/镜头；Skip Opening With Session 本关开启，其他场景默认关闭 |
| OpeningTextCues | Opening；按演出和 LevelFlow 的真实阶段触发六条原字幕 | 独立第一关 Level Flow（旧整合挂于 Screen Text）；引用恢复后的 OpeningSequenceController、LevelFlow 和六个 ScreenTextCue，不改剧情正文 |
| OpeningSequenceController | Opening；旧挣扎状态加正式参考轨迹，负责开场定位和交接资格 | 原 Opening Sequence；引用原摄像机和 OpeningSuspendedDiamond，以及新增符号与引导线 |
| OpeningSymbolSequence / FlightGuideVisual | Opening；分别编排符号与绘制引导线/同心圆 | 作为原开场表现宿主子级，随反推位置平移 |
| SenseUnlockFlow（新增） | World；协调一次拾取结果与暂停，不保存第二份感官状态 | Player；Inspector 引用 SenseController、ActorMotor2D、Health、SenseUnlockPresentation |
| SenseUnlockPresentation | UI；只负责符号、背景与非缩放时间轴 | 新根对象 Sense Unlock Presentation；相机、四符号、UnlockBackdrop 材质 |
| SensePickup | World；识别玩家、发起演出并隐藏拾取物 | 四枚原拾取物新增 Unlock Flow 引用；未接入的旧测试实例保留原即时解锁分支 |
| ActorMotor2D / PlayerCameraFollow | 原运动/跟随职责；只增加交接时初始速度入口 | 原组件与参数不变 |

新增 SenseUnlockFlow 的原因：暂停归属、失败回滚和感官提交属于流程，不应塞进画线组件，也不应让每枚拾取物各自保存暂停。OnEnable 订阅 RevealWorld、Completed、Health.Died，OnDisable 对称退订并清理；Presentation 的 Update 驱动时间，完成通知由流程消费。背景网格和属性块仅在需要时创建并复用，OnDestroy 回收。

`OpeningIntegrationSetup` 为编辑器接线工具，已接入时拒绝重复创建。`OpeningIntegrationChecks` 为隔离批处理 Play Mode 验证：不建议在正在编辑的工程中直接运行。它会加速跳过中段等待来检查交接边界，不替代整段镜头美术试玩。

## 手动验收

无快照直接运行正式独立第一关，W 四次挣扎（每次松开再按），检查完整飞行收近后继续向上接触金线，真实碰墙才停下并交还控制，不依靠 6 秒兜底；之后拾取感官，确认演出中世界与音频暂停、背景淡回后感官开启。按 1/2/3/4 检查正常切换，实际死亡后本关重生且不重播开场、不恢复已拾取物。再分别清空/保留会话跳入第一关：前者播放，后者跳过，并保留携带的生命与感官。已有测试用 Skip Opening 仍可使用，但正式默认关闭。

## 原整合场景接入验证记录（历史）

Unity 2022.3.62f3 隔离副本编译与 Play Mode 检查通过：出生点反推对齐、出口速度 1.368 的连续交接、实际墙体接触停止（没有走超时兜底）、四种感官图标映射、延后解锁、时间与音频暂停恢复、取消后拾取回滚及重复拾取行为。核对了解锁途中渲染，背景颜色与开场一致；离屏截图按输出宽高比重新布局。

接入前主场景哈希与工作快照一致才回写；比较保留了所有原对象，原玩家及关卡 Transform 未改，新增资源 GUID 均存在。关键源文件与验证副本一致。集成测试加速跳过飞行中段，完整 52 秒镜头节奏仍需在正式主场景人工试玩；未进行目标平台构建。
