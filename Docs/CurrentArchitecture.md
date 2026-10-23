# 当前实现架构（2026-10-22）

主工程采用 HECAI-FINAL 0aa5b09，保留本地怪物规则与教学/字幕计时/背景跟随修复。此前主工程说明已完整备份；源分支约66MiB的损坏文档未复制。此页与 [接入说明](HecaiFinalIntegration.md) 是当前差异的权威入口，源分支专项文档作为详细实现参考。

## 实际职责

| 系统 | 组件与边界 |
| --- | --- |
| 状态/输入/移动 | SenseController 唯一感官状态；PlayerInputReader 汇合键盘/触屏；PlayerController 管许可和1.6倍疾跑；ActorMotor2D 在 FixedUpdate 驱动刚体，并管理角色端零摩擦运行时材质，防止挤墙吞掉沿墙速度；PlayerWalkAnimator 读实际位移。 |
| 本地怪物规则 | VisionSensor 读摄像机矩形；VisionLink 连接表现/观察者；ContactAttack 管视觉碰撞许可；DarknessWatcher 管区域激活和本地致死规则；EnemyBrain/PatrolRoute 只管移动意图/巡逻。 |
| 开场/教学 | LevelFlow 决定新游戏/读档；OpeningPrelude 管前置文字及四感官6秒提示；OpeningSequenceController 沿用挣脱；OpeningSuspendedDiamond 在渲染前同步背景，不新增管理器。 |
| 文字/过渡/死亡 | ScreenTextPresenter 管整句或逐字、队列与防卡顿时钟；CheckpointTransitionPresenter 管检查点遮幕；PlayerRespawn 负责传送/复位；DeathTextRelay 按真实 DamageSource 展示新版黑场，不改变怪物资格。 |
| 章节剧情 | Level01VisionCgSequence/Level01CgTimeline 管首次视觉；Level02SnowEntranceSequence/SnowmanDialogue/HearingMonologue 管雪原；Level03FoxStory/FallComicSequence/FoxChant 管狐狸、假路和歌词；Chapter04EntranceComicSequence/FactoryArrivalStory 管工厂入场。 |
| NPC与存档 | SingingNpc + NpcDialogueOverride 提供本次对白，DialogueFlow 管暂停/交互；GameSaveController/SaveIdentity 保存检查点和永久完成标记；狐狸采用新版七个完成记录。 |
| 弹幕/机关 | LevelProjectileActivation 根据原五主检查点和返回例外控制Weather生成；已发射弹丸自然回收；PressurePlateWeather读取双板选择雨/雪/星，DualPlateCharge 保持原完成规则。 |
| 音频 | GameplayAudioDirector 调度章节静音/房间配乐和死因音效；SfxManager/MusicManager 统一播放；SenseUnlockAudioFeedback 只响应真实符号演出，避免重复获得音。 |
| 结局 | EndingEntrance 明确引用 Level Flow 的 PlayerRespawn 和双板装置；EndingBattle 管180秒/五次坚持/感官与精神力选择；EndingView 管诗/菜单/CG；GoodEndingCgSequence/BadEndingCgSequence 只作表现。 |
| 编辑工具 | Level01CgTimelineWindow 调整CG资产；DesignerConfigBackend/Table/Window 导出、校验、写回原Unity资产，不增加运行时表格读取。 |

```mermaid
flowchart TD
  Input[键盘或手机输入] --> Controller[PlayerController]
  Controller --> Motor[ActorMotor2D / Rigidbody2D]
  Controller --> Sense[SenseController]
  Sense --> Vision[VisionSensor 摄像机画面]
  Vision --> Attack[本地 ContactAttack / DarknessWatcher]
  Attack --> Health[Health + 新版死因]
  Health --> Death[新版 DeathTextRelay / PlayerRespawn]
  Flow[LevelFlow] --> Prelude[OpeningPrelude 四感官6秒教学]
  Prelude --> Text[ScreenTextPresenter 整句与防卡顿]
  Pickup[SenseUnlockFlow / Presentation] --> CG[Level01CgTimeline]
  Respawn[PlayerRespawn 检查点提交] --> Chapter[章节演出与剧情记录]
  Chapter --> Save[GameSaveController / SaveIdentity]
  Respawn --> Gate[LevelProjectileActivation]
  Gate --> Weather[Weather / 双板天气]
  Entrance[EndingEntrance 正确管理器引用] --> Battle[EndingBattle 新版结局]
  Battle --> View[EndingView / 分层CG]
```

本轮不增加运行时类：章节、手机、CG和配置类都来自源分支。新增 HecaiFinalIntegrationChecks 仅位于 Assets/Tests/Editor，检查真实场景引用与字幕计时，不挂场景、不打进游戏。

## 文档索引与覆盖关系

2026-10-22 检查点新增自动存档：GameSaveController 监听原 PlayerRespawn.CheckpointChanged，在 GameplayStarted 初始化/读档结束后比较当前落点；切换到不同重生点时，LateUpdate 额外写第 1 槽。无需先手动选择槽位，自动快照不改变 SaveSession.Slot。按用户确认，原当前槽的检查点/永久进度/退出保存及所有手动槽规则继续保留；当前槽本就是 1 时合并一次写盘，避免覆盖上一份备份。初始化、读档恢复、重复登记同一点不触发新增保存，死亡/重试没有检查点切换事件；返回此前到过的不同重生点仍更新快照。同帧退出会补写待处理快照。所有点沿用原 SaveIdentity 和场景接线，包括额外重生点。测试 CheckpointAutoSaveChecks 使用独立 JSON 目录验证，不接触玩家存档。

2026-10-22 后续调整：开场前置诊断、独白，以及 OpeningTextCues 配置的挣脱/飞行/交接字幕恢复逐字效果。OpeningPrelude 调用 ScreenTextPresenter.ShowTypewriter，OpeningTextCues 经 ScreenTextCue.TryPlayQuotedTypewriter 提交；队列逐句保存此模式，不改共享 Presenter 默认设置。文案、字速、停留、淡出、间隔、防卡顿计时和章节音频许可保持现有配置，其他关卡/CG 仍按原方式显示。不需要修改场景接线。

- [怪物](WatcherMonster.md)、[石天使](DarknessWatcher.md)：本地规则优先于源分支 Architecture-Gameplay/README 中旧距离或纯接触说法。
- [第一关CG](Level01CgEditor.md)、[雪原](Level02SnowEntrance.md)、[狐狸](Level03FoxStory.md)、[工厂](Chapter04EntranceComic.md)：新版章节职责和Inspector。
- [星野/结局](StarNightArrival.md)、[好结局CG](GoodEndingCG.md)、[坏结局CG](BadEndingCG.md)：使用各文档末尾最新方案，实际全放弃转入精神力选择后BE。
- [配置工具](DesignerConfig.md)：导入前从本地重新导出。远程表格和源码索引是源分支历史快照。
- [全局模块图](Architecture-Gameplay.md)、[数据流](Architecture-DataFlow.md)、[剧情图](Architecture-Narrative.md)：详细参考，本页的K/L例外覆盖其中对应内容。

验证结果与实际范围记录在 HecaiFinalIntegration.md，不将旧分支历史验证视作此次验证。

## 手机界面修复（2026-10-22）

新增 `Assets/Scripts/UI/SafeAreaLayout.cs`，仅负责全屏父节点下指定 UI 子对象的安全区锚点，不读玩家、不切换显隐、不拥有暂停。独立组件是因为 `MobileControlsView` 在暂停/对话期间隐藏操作层，暂停菜单不能跟着隐藏，也不能重复套用摇杆已有的安全区。

`OnEnable` 缓存 Inspector 中每个目标的原锚点；`LateUpdate` 在分辨率或 `Screen.safeArea` 变化时从原锚点重新计算，暂停时仍生效；`OnDisable` 恢复原锚点。保留原尺寸、位置偏移、事件、层级和 Canvas。目标必须是所属全屏节点的直接子对象，不填写黑幕、CG、背景或已经单独适配的手机操作层。

已接线：

- `Start Scene/UI`：标题按钮面板、制作人员入口、存档/设置/覆盖确认和状态文字；四个标题按钮以底部锚点维持原横屏构图及底边距，制作人员弹窗继续用其原安全区逻辑。
- `GameScenes/50_UI 界面/Game HUD`：暂停按钮、四感官行、暂停/密码/设置/存档面板，以及原交互/对话文字。摇杆与动作键继续由原 `MobileControlsView` 适配，不纳入此组件。
- `EndingScene/50_UI 结局界面/MenuOverlay 菜单遮罩`：六个选择/说明功能分区；全屏遮罩和 CG 不缩小，不恢复结局已停用的暂停入口。

主场景暂停按钮改为右上角固定锚点，参考尺寸 96×96、中心距右/上各64，子图标不再超出按钮矩形；原 Button 的 `PauseMenuController.Open` 回调不变。Player Settings 只允许左右横屏，Android 使用 Sensor 自动旋转行为，避免系统竖屏锁定覆盖游戏方向。

`OpeningPrelude` 在原 `SenseHint` 路径按 `Application.isMobilePlatform` 选择八条手机教学（点击视觉/听觉/触觉/嗅觉按钮，开启/关闭）；桌面原文案、六秒计时、字幕/暂停不计时和读档不补课规则保留。Inspector 新增“手机感官教学”字段，无需重新挂组件。

```mermaid
flowchart LR
  Screen[Screen.safeArea / 屏幕尺寸] --> Layout[SafeAreaLayout 常驻菜单布局]
  Screen --> Mobile[MobileControlsView 摇杆与动作键布局/输入许可]
  Layout --> Hud[原暂停按钮 / 感官行 / 菜单分区]
  Hud --> Pause[原 PauseMenuController]
  Hud --> Sense[原 SenseToggleButton]
  Platform[Application.isMobilePlatform] --> Prelude[OpeningPrelude 文案选择]
  Prelude --> Hint[原底部提示与六秒教学进度]
```

检查入口：`MobileUiLayoutChecks.RunBatch` 检查真实场景引用、四种横屏尺寸、左右不对称缺口、暂停下计算、启停恢复和八条教学；`PlayerSprintPreview.RunMobileUiBatch` 渲染真实 HUD 副本并检查全部七个操作区域。均仅在 Logs 下的隔离工程运行，不保存正式场景或存档。报告位置 `Logs/MobileUiFix-20261022`；真实 Android/iOS 缺口与触摸仍需设备验收。

本次 Unity 2022.3.62f3 隔离验证：完整脚本编译通过；布局与文案545项断言通过；四种分辨率、两种动作状态共8张实际UGUI渲染通过，七个操作区域均在安全区内、互不重叠且触控区域至少44像素，文字无溢出/缺字；原 `OpeningPreludeChecks.RunHintsBatch` 教学回归退出码0。渲染检查保持源场景文件哈希、加载及脏状态不变。已人工检查宽屏和平板预览；未构建Android/iOS包或进行真机测试。

## 角色贴墙移动（2026-10-22）

玩家和普通/巡逻/暗视觉怪物继续复用 `Assets/Scripts/World/ActorMotor2D.cs`，没有新增运行时组件。原电机持续写入包含顶墙分量的速度，默认物理材质的摩擦会将沿墙分量抵消，低角度移动尤其明显。

`Awake` 缓存刚体；`OnEnable` 为角色刚体及同属此刚体、显式设置材质的实体碰撞体创建零摩擦临时副本，保留原弹性。`FixedUpdate` 仍按原输入长度与疾跑倍率设置速度，由 Physics2D 处理阻挡和推箱；不增加寻路，不把切向小输入归一化为全速。`OnDisable` 停止并恢复原材质、释放副本。Trigger、独立子刚体和共享材质资产不被改写；没有修改墙/箱子材质或全局碰撞矩阵。

现有 ActorMotor2D 的 `Prevent Wall Sticking` 默认启用，无需修改 GameScenes、Prefab 或重新接线。该选项按组件启用周期应用。无触觉穿箱、无视觉怪物穿透仍由原碰撞对管理；正面碰墙应停止，存在沿墙分量才滑动。运行时动态新增带独立材质的实体 Collider 需要重新启用电机以重新登记；当前角色碰撞体均随场景或 Prefab 创建。

编辑器验证入口 `Perception.EditorTests.ActorMotorWallSlideChecks.RunBatch` 仅在 Logs 下的隔离工程执行，覆盖低角度旧故障、轴向/斜墙/合并碰撞、凹角、离墙、模拟摇杆与疾跑、动态箱子及碰撞忽略、材质启停恢复。它不挂场景，不进入游戏构建。实际测试结果位于 `Logs/WallSlideFix-20261022`；完整关卡手感仍需 Play Mode 试玩。

本次 Unity 2022.3.62f3 实测通过：低角度顶墙 1 秒，旧行为沿墙位移 0，修复后 0.7845，等于预期切向位移；上述物理边界全部通过。完整源码隔离工程编译通过，WatcherChecks 和 PlayerSprintChecks 回归均退出码 0，确认本地怪物规则与桌面/手机输入兼容。没有修改正式场景或构建发布版本。


## 第五关赤狐 NPC 单独恢复（2026-10-22）

按用户确认，从接入前备份单独恢复 GameScenes 中的 `Singing NPC (4)`（赤狐），位置 `(191.8, 7.17, 0)`，保留原四句密码提示对白、图片、声音配置和 Prefab 关联。沿用原 Static Interactions 下的父层级以保持碰撞体所属静态刚体，并将 Body 的 SpriteRenderer 加回 WorldVisualGroup，使外观跟随视觉开关。历史父分组名为 L02/20_NPC，但实际摆放位置在第五关；本次不搬动分组。

没有新增运行时类或改动共享 NPC Prefab。临时编辑器恢复工具及场景前后备份归档在 `Logs/RestoreLevel05Npc-20261022`；Unity 已加载校验 NPC 的四句对白、位置、图片、碰撞刚体和视觉引用。逐块比较确认仅新增 NPC 实例、Transform、Renderer 引用块，既有对象只增加父子与视觉列表引用。未进行完整关卡对话试玩。
