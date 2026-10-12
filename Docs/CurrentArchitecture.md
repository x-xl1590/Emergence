# 当前代码框架与类图

本文按截至 2026-10-04 的实际脚本整理，只描述已经存在的代码。当前已接入视觉怪物、压力板与门、听觉接收与歌唱 NPC，以及触觉推箱、箱子压板和环境弹幕。声音引导怪物的闭环尚未完成。未来多通道 AI 等方案见 `Architecture.md`。

## 1. 当前分工

### 第一关原开场演出就地恢复（2026-10-12）

按用户最新要求，原挣脱、52 秒参考飞行、字幕与撞墙接管恢复在 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`，不迁移到 `00_Opening`。只追加原 `Opening Suspended Diamond`（含四符号和 Flight Guides）、`Opening Sequence` 及六个字幕节点，恢复 `LevelFlow`/`OpeningTextCues`；本关旧 `CourtyardLevelBootstrap` 禁用，避免 Start 抢先激活玩家。保留本关当前美术、地图与玩家物理，恢复前后比较几何/物理签名，不用旧整合场景覆盖第一关。

`LevelFlow` 新私有序列化字段 `_skipOpeningWithSession` 默认 false，仅独立第一关设为 true；Awake 读取 `GameSessionState.HasSnapshot` 并记录本次 `_skipForThisRun`，之后不逐帧重判。无快照直接进入/清空会话测试播放原演出；有快照保留进度跳入直接交还控制，仍由 `SceneFlowController` 应用生命/感官；同场死亡由 `PlayerRespawn` 复位，不重播演出。原 `_skipOpening` 测试开关继续独立保留。原到墙引用重接现存 `World/Room Grid/Walls`，音频导演重接本关 `LevelFlow` 与 `OpeningSequenceController`。

新增 Editor-only `Perception.Editor.FirstLevelOpeningRecovery` 负责 `inspect/restore/validate` 一次性请求、恢复前备份、仅克隆演出子树并重映射引用、几何/物理签名保护；无请求不改场景。`FirstLevelOpeningChecks` 负责运行时入口和交接边界检查，不承担正式游戏逻辑，不保存/关闭原编辑场景。2026-10-12 09:28 编译与本次边界检查通过：真实碰墙、死亡复活及两种会话重载均验证，第一关磁盘 Hash 和原编辑场景未保存标记保持不变；飞行是多点快进采样，未实时观看完整 52 秒。详见 `output/第一关原演出恢复_20261012/runtime_report.json` 和 OpeningIntegration 的验证范围。

`00_Opening` 仍是流程/音频骨架，未补演出，也未因本次恢复改 UI 事件绑定。后续独立开场接入须先明确与第一关的交接，避免同一演出在两场重复播放。完整接线与验证边界见 [OpeningIntegration.md](OpeningIntegration.md)。下文原“迁移时删除开场、bootstrap 直接接管”的说明只记录首次迁移历史，不再代表第一关当前入口。

### 后四关真实内容恢复与入口（2026-10-12）

本节更新下文历史记录中“另六场仍待内容”的状态：第二至第五关已从原整合场景按原世界坐标裁出真实地图与对象；第一关维持其并发美术并按上节就地恢复原演出，独立 `00_Opening`/结局仍待完整内容接入。实际出口不是简单线性顺序，第三关可到第四/第五关、第四关返回第三关，详见 [SceneFlow.md](SceneFlow.md)。每场复制交接词见 [SceneAgentHandoffs.md](SceneAgentHandoffs.md)。

新增运行时 `Perception.Flow.LevelSceneBootstrap` 位于 `Assets/Scripts/Flow/LevelSceneBootstrap.cs`，挂在后四关唯一 `Level Flow` 上。依赖本场 World、PlayerController、PlayerCameraFollow、SenseController 与内存会话标记。Awake（执行序 -9000，晚于 SceneFlowController 的 -10000）仅在无快照独立测试时补本关已走过流程的感官基准；Start 启用 World/玩家并调用原 BeginFollowing。感官快照仍由 SceneFlowController.Start 应用，基准不会覆盖跨关状态。独立组件用于替代已移除的整合 LevelFlow 开场/同图跨区职责，不复制感官、死亡或 AI 逻辑。

后四关 Inspector 显式连接原 PlayerRespawn._respawnPoint、SceneFlowController 的 SenseController/Health、PlayerSceneJumpTester._flow，以及原出口上的 SceneExit 显式目标。VisionPresenter/PlayerRespawn 的墙反馈数组接本关 Walls (1)，其 Contact Gold 保留。后四关移除失去第一关水面引用的 PlayerWaterSplash；其他原表现、世界模拟、机关引用保留。原源与第一关未被恢复工具保存覆盖。

编辑器 `Perception.Editor.SceneContentRecovery` 位于 `Assets/Editor/SceneContentRecovery.cs`，仅响应工程根目录一次性 `SceneContentRecovery.request.json` 请求：inspect 只读盘点，recover 备份后恢复四个已确认空目标，repair 备份后隔离嵌套实体/修复本场服务引用。EditorApplication.update 仅在非编译、非 Play 时消费请求；临时 Additive 打开，最后恢复编辑器原激活场景。目标非骨架/有未保存工作则拒绝恢复，不作为日常全场景重建工具。

编辑器 `Perception.Editor.SceneRecoveryChecks` 位于 `Assets/Editor/SceneRecoveryChecks.cs`，由 validate 请求启动，在临时 Play 中调用真实 Player 跳关测试器、Health/PlayerRespawn、SceneExit 路径；SessionState 跨域重载保留测试进度，结束退出 Play，不保存运行时改动。两个编辑器类独立于运行时入口，防止恢复/验收操作进入正式游戏。

已真实 Play 验证后四关清空会话跳入、原墙格/出生点/输入/反馈接线、实际物理移动、致死重生与感官保留/关闭，以及原出口的实际触发和会话移交。没有声称已完整解谜通关或完成独立构建；第五关旧源没有最终出口，上方独立区保留而不臆造连接。

```mermaid
flowchart LR
    Recovery[SceneContentRecovery 编辑期备份恢复] --> Scenes[后四关独立场景]
    Bootstrap[LevelSceneBootstrap] -->|Start 启用与跟随| Player[原 Player 与 Camera]
    Session[GameSessionState 有无快照] --> Bootstrap
    Flow[SceneFlowController] -->|恢复实际状态| Player
    Tester[PlayerSceneJumpTester] --> Flow
    Exit[SceneExit 原出口] --> Flow
    Checks[SceneRecoveryChecks 临时 Play] -.验收.-> Tester
    Checks -.验收.-> Exit
    Checks -.死亡与重生.-> Player
```

### 人物感官遮挡与显示大小（2026-10-12）

现有 `Scripts/Player/PlayerSenseOcclusion` 改挂 `Player` 根节点，正式五关与旧整合场景共六名玩家默认取消组件勾选，Character Sprite 下五个遮挡 SpriteRenderer 一并隐藏；原素材、图库、锚点与子层保留。用户可在 Player Inspector 重新勾选组件恢复原口罩/嗅觉、双耳罩/听觉、双手套/触觉表现；停用时退订 Changed 并隐藏五层，感官切换和人物动画不会重新显示。启用后仍只读取 SenseController 与身体实际 Sprite，以原 Animator 相位播放八帧，不改变感官、移动、碰撞、人物0.5整格高度或怪物 `ShadowMosaicBands`。`Editor/PlayerSenseOcclusionSetup` 的增量关闭入口备份当前内存场景后迁移接线，旧接入入口也在根节点接入并默认关闭；独立检查位于 `Tests/Editor/PlayerSenseOcclusionChecks`。本次隔离编译与真实 Play Mode 的关闭、重新启用、感官组合和动画采样检查已通过，实际保存记录见工作区 output/玩家马赛克组件关闭_20261012，详见 [PlayerSenseOcclusion.md](PlayerSenseOcclusion.md)。

```mermaid
classDiagram
PlayerSenseOcclusion --> SenseController : 读取状态与Changed
PlayerSenseOcclusion --> PlayerAppearance : 身体渲染器
PlayerSenseOcclusion --> FourDirectionAnimator : 共用Animator相位
PlayerSenseOcclusion --> PlayerSenseOcclusionLibrary : 素材与四向锚点
PlayerSenseOcclusion --> SpriteRenderer : 五层显隐与对齐
PlayerSenseOcclusionSetup ..> PlayerSenseOcclusion : 备份并接线
PlayerSenseOcclusionChecks ..> PlayerSenseOcclusion : 隔离验证
```

### 音乐与音效独立接入（2026-10-12）

本轮已装配的 `PerceptionWatcher` 整合场景新增根节点 `Audio Manager`，子节点 `Music`、`SFX` 分别持有 MusicManager 与 SfxManager，独立音量、静音、库和声部；不将音乐逻辑合入玩家、机关或 AI。音乐库 `Assets/Audio/Libraries/MusicLibrary.asset` 登记 18 条音乐；音效库 `SfxLibrary.asset` 登记 80 条导入音效及 4 条保留的既有素材引用。98 个导入文件与 102 个库条目是不同计数，不代表重复导入。

正式独立场景迁移由既有 SceneFlow 负责。本轮只给上述整合场景装配音频，不创建新场景，也不改写 SceneFlow 的正式场景流转。

```mermaid
classDiagram
AudioCue --> AudioClip : 资源与播放参数
MusicLibrary --> AudioCue : 音乐编号
SfxLibrary --> AudioCue : 音效编号
MusicManager --> MusicLibrary : 查询音乐
MusicManager --> AudioCuePlayback : 两声部与淡化
SfxManager --> SfxLibrary : 查询音效
SfxManager --> AudioCuePlayback : owner循环与有界短音
GameplayAudioDirector --> MusicManager : 配乐请求
GameplayAudioDirector --> SfxManager : 玩家与字幕反馈
GameplayAudioDirector --> PlayerRespawn : 检查点与位移修订
GameplayAudioDirector --> SenseController : 实际感官状态
GameplayAudioDirector --> Health : 死亡与复活事件
GameplayAudioDirector --> TouchDamageReceiver : 已成功的弹丸伤害
GameplayAudioDirector --> ScreenTextPresenter : 文字实际显示事件
GameplayAudioDirector --> InteractionController : 整句NPC文本与对话压低
GameplayAudioDirector --> LevelFlow : 开场边界
GameplayAudioDirector --> OpeningSequenceController : 实际柔光事件
UiAudioFeedback --> Button : 普通按钮一次反馈
UiAudioFeedback --> GameplayAudioDirector : UI与听觉许可
UiAudioFeedback --> SfxManager : 短音
WorldAudioRelay --> PushableBox : 真实刚体位移
WorldAudioRelay --> DualPlateCharge : 只读蓄力与完成状态
WorldAudioRelay --> EnemyBrain : 发现变化与真实步伐
WorldAudioRelay --> Health : 断开死亡复位采样
WorldAudioRelay --> SoundEmitter : 空间声音事件
DarknessWatcherPresenter --> SfxLibrary : 原Clip优先的状态音后备
SoundEmitter --> SfxLibrary : 原Clip优先的编号后备
SoundEmitter --> SoundField : 位置与物理声场
HearingSensor --> SoundField : 距离与有效事件
HearingPresenter --> HearingSensor : 最强六声源
HearingPresenter --> SfxManager : 只读取音效音量与静音
HearingNoisePresenter --> SfxManager : 只读取音效音量与静音
```

正式七个独立场景也各自放置 `Audio Manager/Music/SFX`，共用两套库；五关按 SceneFlowController.SceneId 预配置本关曲目。尚未迁入玩家的场景骨架保留玩家、感官、生命和声场引用待挂载，不为音频创建玩法对象或自行播放音乐。独立开场使用 Opening Scene 标记维持静默，结局等待正式演出调用播放入口。安装器对已加载场景在当前内存上增量接线，对其余已知场景以 Additive 临时打开，备份后保存并恢复原加载/激活状态。

新增运行时类位于 `Scripts/Audio`：AudioCue 与两个 Library 只保存配置；AudioCuePlayback 处理素材片段；两个 Manager 只管理播放；GameplayAudioDirector 将已发生的状态转为声音请求；UiAudioFeedback 负责普通按钮；WorldAudioRelay 独立适配真实实体状态。事件在 OnEnable/OnDisable 配对订阅，owner 清理声音但不改变玩法。详见 [AudioIntegration.md](AudioIntegration.md) 的 Inspector 接线、换挂及范围说明。

场景配乐按现有 Level Flow 的 `respawn` 至 `respawn4` 及其实际重生子点选择，不以距离推测关卡、不新增碰撞区域。配乐默认作为玩家呈现独立于听觉，每个 Rooms 条目可单独开启 Gate With Hearing；世界实体始终走 SoundEmitter → SoundField → HearingSensor → HearingPresenter，未获得/关闭听觉只影响玩家接收。SoundEvent.PlaybackGain 独立于 Loudness/Strength，调整库或音效总音量不会改变真实声场与方向线索。现有区域陷阱、NPC 歌声及暗视觉激活声音保留原素材和规则。

原压力板与门继续由 MechanismSoundRelay 各自发声；WorldAudioRelay 只增加箱子真实位移的首尾/循环、双板蓄力阶段和影兽发现/脚步。DualPlateCharge 只新增 IsCharging 只读状态。TouchDamageReceiver 只在确认成功伤害后发布受击反馈事件；ScreenTextPresenter 只在实际开始显示消息时通知音频。现有 NPC 整句文本各一次字音，不新增打字机或用字音冒充配音。感官按钮沿用真实状态事件，普通按钮才挂 UiAudioFeedback，避免一操作两条声音路径。

开场先静默并清旧音，柔光反馈只来自实际演出事件。音乐短句默认每房间/版本本局一次，快速切感官不刷旋律。死亡跟随 Health.Died/Revived，原 0.65 秒复位不延长；默认只用死亡曲本身入场，文字出现单独一次，不叠独立碎裂及失败声。死亡不改变箱体、弹幕和既有世界复位边界。

新增五首音乐用途仍保留推定标签，其中第三房间 Untitled 是临时曲目，不证明雨天玩法已实现；结局仅有公开播放入口，尚未私接终局。雨声、里世界、广播、天气及预演候选只有入库资源，没有为素材新增对应玩法。编译、运行和听感的实际验收结果集中记录于 AudioIntegration.md，不能由本类图推定已通过。

### 第二关红方块怪物补接（2026-10-12）

第二关 `Scenes/Game/20_Level02_Snowfield.unity` 的11个原敌人补接既有纯黑四方向动画和上下紫红马赛克：8个固定 Trap 保持原速度0，3个嵌套巡逻 Watcher 保留原路线与追逐。只改 Body 图片、颜色和匹配玩家的缩放；原根 Transform、碰撞、AI、玩家及4个雪人歌者保留。新增 `Editor/Level02ShadowAnimationSetup` 限定本关11个已确认路径，仅读取已有资源并复用 `ShadowMosaicBandsSetup.ConfigureForBody`，先备份当前内存场景再增量接线。没有新增运行时类；FourDirectionAnimator、Animator、ShadowMosaicBands 与原 VisionLink 各自职责沿用已有实现。接线、类图与验证边界见 [Level02ShadowAnimation.md](Level02ShadowAnimation.md)，实际结果见工作区 output/第二关黑影补接_20261012。

### 黑影上下马赛克长条（2026-10-12）

新增 `Perception.AI.ShadowMosaicBands` 挂在已接纯黑动画的 Body，只承担上下两道长条表现：复用最早紫红碎块 `马赛克遮挡8帧/独立粒子/mask_8f.png` 的八帧，按 Body 当前16张身体Sprite选择四方向×四步态上下锚点，读取原 Animator 的0.8秒循环相位，每0.1秒换帧，下条偏移四帧。Body 下两个 SpriteRenderer 子层跟随其显隐、材质、颜色和排序，复用已有节点；原 VisionLink 继续控制怪物可见性。Body 世界高度仍为0.5，不修改角色根变换、AI、物理或身体动画。范围沿用已接纯黑动画实例（当前旧整合九只、正式第一关八只及数字谜题正式迁移实例一只；以实际安装报告为准）；迁移实例目前位于 `Scenes/Game/50_Level05_StarNight.unity`，其他怪物与预制体不改。本轮编译、隔离 Play Mode 与四方向渲染预览已通过，正式安装和场景增量核验以工作区 output/怪物马赛克长条_20261012 的实际报告为准，详见 [ShadowMosaicBands.md](ShadowMosaicBands.md)。

```mermaid
classDiagram
ShadowMosaicBands --> Animator : 读取原循环相位
ShadowMosaicBands --> SpriteRenderer : Body实际帧与显隐
ShadowMosaicBands --> Sprite : 16身体帧与8特效帧
ShadowMosaicBands --> UpperRenderer : 四向四步态锚点
ShadowMosaicBands --> LowerRenderer : 锚点与偏移4帧
VisionLink --> SpriteRenderer : 原视觉显隐
FourDirectionAnimator --> Animator : 原Idle与Walk参数
```

### 描边人物与第四关数字谜题黑影动画（2026-10-12）

新增 `Scripts/World/FourDirectionAnimator`，挂玩家及指定怪物的 Rigidbody2D 根对象，在 FixedUpdate 读取已解算位移，驱动图片子节点的 Unity Animator；Idle/Walk 各使用四方向 BlendTree，停步记朝向，顶墙不持续走路。每方向四帧、5 fps、0.8 秒循环；同步步伐的头部起伏已烘焙在 PNG，不额外改变角色 Transform。新增组件单独承担动画适配，供玩家和怪物复用，不修改输入、移动或敌人规则。

玩家使用 `Art/Characters/Player/walk_outline_3px.png`，持久 `Player/Character Sprite` 上挂 SpriteRenderer / Animator。PlayerAppearance 仅控制图片显隐和 DiamondVisual，不再回写正在动画的 sprite：开视觉看见人物，闭眼保持原菱形。正式 PlayerRespawn 位于 LevelFlow，driver 显式引用其 PositionRevision，以排除传送和重生脚步。Health 的死亡与复活事件在 OnEnable/OnDisable 成对订阅，Animator 使用受 timeScale 影响的 Normal 时间。

纯黑 `Art/Characters/Shadow/walk_black.png` 此前接到主场景第四关数字谜题中央的 `DarknessWatcher/Darkness Watcher/Body`；移动根节点持有另一份 driver，原 VisionLink 继续管理怪物图片显隐。仅此实例的 DarknessWatcherPresenter 开启 Use Animated Sprite，继续切换循环音频但让 Animator 控制 Sprite。`Editor/CharacterAnimationSetup` 提供切片、控制器生成与带场景备份的增量接线；此前人物与第四关版本的 `Tests/Editor/CharacterAnimationChecks` 已通过隔离 batch 资源、场景接线及真实 Play Mode 检查，该记录不表示下述第一关扩展已验证。挂载、参数、依赖与人工验收见 [CharacterAnimation.md](CharacterAnimation.md)。

本次第一关增量让旧整合场景 `World/Room Grid/Walls` 下八只普通 Watcher 复用 ShadowMonster.controller 和 FourDirectionAnimator，加上既有第四关指定黑影共九个怪物 driver（玩家另计）。Body 仅替换纯黑图片及美术缩放并挂 Animator，根节点新增动画 driver，原 VisionLink、EnemyBrain、ActorMotor2D、实体碰撞、伤害与重生规则保留；其他怪物与 Watcher / DarknessWatcher 预制体不改。`CharacterAnimationSetup.InstallLevelOne` 对应菜单 `Perception/接入第一关黑影动画`，一次性请求增加 `levelOneOnly` 分流；优先使用正式第一关已有普通 Watcher，没有时精确回退旧八实例。`Scenes/Game/10_Level01_SunlitCourtyard.unity` 当前已迁入八只普通 Watcher；本次尺寸统一覆盖正式第一关这八只和旧整合场景九只黑影，共十七个已有实例，不迁移内容或新增怪物。黑影 Body 对齐同场景玩家最终 Sprite 的世界宽高；当前玩家整格高 0.5，怪物调整前为 0.225，仅改变 Body 局部缩放。工具新增统一尺寸菜单和 `matchMonsterSizeOnly` 单次请求，普通 Watcher 与第四关黑影两个导入路径共用 `MatchSpriteSizeToPlayer`，今后新增或重跑也按本场景玩家大小接入。视觉显隐、原 AI、物理与动画保持现有规则，本次尺寸调整验证另查实际日志。共用动画继续为 5 fps、0.8 秒烘焙起伏；本轮独立副本编译、九 driver 场景接线检查及原隔离 Play Mode 检查已通过，输出 `LEVEL_ONE_SHADOW_ANIMATION_PASS` 与 `CHARACTER_ANIMATION_PASS`，正式编辑器已完成增量安装并备份当前内存场景，记录见本次工作区 output/第一关黑影动画_20261012/LiveInstallResult.json。

```mermaid
classDiagram
FourDirectionAnimator --> Rigidbody2D : FixedUpdate读取实际位移
FourDirectionAnimator --> ActorMotor2D : 可选运动状态
FourDirectionAnimator --> Health : 可选死亡与复活事件
FourDirectionAnimator --> PlayerRespawn : 玩家PositionRevision
FourDirectionAnimator --> Animator : IsMoving与FacingX/Y
Animator --> SpriteRenderer : sprite帧
PlayerAppearance --> SpriteRenderer : 玩家视觉显隐
PlayerAppearance --> DiamondVisual : 闭眼菱形
VisionLink --> SpriteRenderer : 怪物视觉显隐
DarknessWatcherPresenter --> SoundEmitter : 动画实例只切音频
CharacterAnimationSetup ..> FourDirectionAnimator : 编辑期接线
CharacterAnimationChecks ..> FourDirectionAnimator : 隔离检查
```

### 蟹爪兰 UI 正式接入（2026-10-11）

在原 Sense HUD 上接入右侧四感圆形扇区、生命条、暂停与标题覆盖层、NPC 对话框。2026-10-12 样式修正：原 ScreenTextPresenter 的开场及其他普通字幕恢复淡金色、中上方居中、无框；死亡提示继续使用淡金色正中纯文字、无框，不改字幕队列或剧情文本。NPC 对话框保留四角蟹爪兰花边与流光，仅去掉顶部花冠；顶部花冠保留在暂停面板。四感、听觉交谈、开场和重生限制继续由原组件决定。当前输入仍为键鼠；没有新增精神能力或移动端移动控制。

~~~mermaid
classDiagram
EmergenceHudView --> SenseController : 读取四感状态
EmergenceHudView --> Health : 生命表现
EmergenceHudView --> InteractionController : 对话时收起
EmergenceDialogueView --> InteractionController : 完整台词与提示
Button --> PlayerController : TryInteract与TryToggleSense
EmergenceNarrationFrame --> ScreenTextPresenter : 读取字幕优先级
EmergenceNarrationFrame --> TMP_Text : 淡金无框排版并保留淡出
EmergencePauseMenu --> PasswordPanel : 暂停互斥
EmergencePauseMenu --> InteractionController : Esc优先级
EmergenceFlowClock --> Shader : 非缩放流光时钟
Button --> EmergenceButtonMotion : 视觉回弹
Image --> EmergenceCircleRaycast : 圆形过滤
~~~

新增组件均在 UI，按表现、暂停所有权、点击过滤与共用效果分离；PlayerController 只增加受现有可用性门控的交互入口，InteractionController 只开放只读文案与新视图绑定选项，旧 IMGUI 有兼容回退。实际挂载、Inspector 参数及生命周期见 [EmergenceUI.md](EmergenceUI.md)。以下 2026-10-10 的横排坐标保留作为历史配置，新布局以正式场景和新说明为准。

### 右下角感官 UGUI（2026-10-10）

背景调整：Button 根对象 Image 显示开场同底色圆盘，子对象 Icon/Image 显示感官图案；Button.targetGraphic 指向 Icon，继续使用原生 Sprite Swap。圆盘随按钮隐藏，未新增运行时组件，尺寸对齐状态图外圈。

主场景新增独立 Sense HUD Canvas、四个固定槽位与标准 UGUI Button，复用 Art/ui_symbol 的四感官图片。按钮原生 Sprite Swap 管理悬停与按下；正常和选中图片随感官开启/关闭更新。未解锁或暂不可用隐藏子按钮，父槽位持续监听。没有精神能力占位，也不新增感官规则。接线与尺寸参数见 [SenseHud.md](SenseHud.md)。

```mermaid
classDiagram
Button --> SenseToggleButton : 持久OnClick事件
SenseToggleButton --> PlayerController : TryToggleSense与可用性
SenseToggleButton --> SenseController : 读取状态并订阅Changed
SenseToggleButton --> Button : 隐藏与正常图片同步
PlayerController --> SenseController : 键盘与UI共用TryToggle
```

新增 UI/SenseToggleButton 是表现与输入之间的适配组件，不保存独立的感官开关状态；放在按钮父槽位上，避免自身隐藏后无法响应解锁。PlayerController 统一操作条件。事件订阅在 OnEnable/OnDisable 成对处理，LateUpdate 检查无事件的暂停和启用状态。Tests/Editor/SenseHudSetup 和 SenseHudChecks 分别负责主场景增量接线与专项验证。

### 屏幕字幕（2026-10-10）

后续字体与生命周期修复：主场景字幕使用用户导入的静态 NotoSansSC-Medium，NotoSansJP-Regular 作为缺字后备；当前“沌”由后备补齐。SenseUnlockPresentation.SetBackdrop 在透明度为零时只隐藏已有背景，不再于 OnDisable/场景退出阶段创建对象。无新增运行时类；ScreenTextFontChecks 是字体覆盖与背景隐藏行为的隔离编辑器检查。

新增统一 Canvas + TMP 打字机字幕，不读取感官、不控制移动、不修改世界时间。主场景独立 `Screen Text` 根对象负责显示与死亡事件转接；当前引用的重生目标对象各有空的 RespawnHint。文案均由用户在 Inspector 填写，中文字体需在 Text 子对象配置。现有 PlayerRespawn 仅移除旧 OnGUI 死亡框，传送与重生机制不变，LevelFlow 用户修改保留。详细配置见 [ScreenText.md](ScreenText.md)。

```mermaid
classDiagram
ScreenTextPresenter --> TMP_Text : 打字与淡出
ScreenTextCue --> ScreenTextPresenter : 普通提示
ScreenTextTrigger --> ScreenTextCue : 进入区域
ScreenTextTrigger --> PlayerController : 识别玩家
OpeningTextCues --> ScreenTextCue : 阶段或飞行秒数
OpeningTextCues --> OpeningSequenceController : 读取实际演出进度
OpeningTextCues --> LevelFlow : 读取交接状态
DeathTextRelay --> Health : 订阅Died
DeathTextRelay --> PlayerRespawn : 当前重生点
DeathTextRelay --> RespawnHint : 读取点位文案
DeathTextRelay --> ScreenTextPresenter : 抢占普通提示
```

Presenter 仅管理表现；Cue 保存可复用的文案入口；World/RespawnHint 是点位数据，World/ScreenTextTrigger 是区域规则；UI/DeathTextRelay 在 OnEnable/OnDisable 配对订阅死亡；Opening/OpeningTextCues 在 LevelFlow 之后的 LateUpdate 观察阶段，每条本局最多一次，跳过开场不触发。ScreenTextPresenter 内部按触发顺序排队普通提示，上一句淡出后等待 Message Gap Seconds（默认 0.8 秒）才开始下一句；不新增运行时类或依赖。死亡打断并清空队列，死亡提示期间拒绝普通提示，禁用组件同样清空。新增编辑器工具 ScreenTextSetup 和隔离检查 ScreenTextChecks 均位于 Tests/Editor。
### 池塘踩水表现（2026-10-10）

已在主场景 Player 接入 `Scripts/Player/PlayerWaterSplash`，独立承担水花表现，避免把瓦片检测和图形资源生命周期混入输入、移动或感官状态。它读取原 Rigidbody2D 的实际位移，按脚步距离在第一关水面 Tilemap 范围内播放池塘原瓦片裁片的扩散和短促飞溅；停止、干地及顶墙不持续发射。引用现有 ActorMotor2D / PlayerController 判断宿主与运动组件，读取 LevelFlow 上 PlayerRespawn.PositionRevision，在传送、循环及重生后断开采样。最多 16 次脚步复用一个动态 Mesh，泡沫材质来自 `Art/PoolcoreLevel01/WaterFoam.mat`，UV 直接采样 `Art/PoolcoreLevel01/WaterSplashes/WaterTileSplash.png` 的 6 个 Sprite 裁片。裁片保留原图 RGB，只去掉平色水底；原瓦片和原导入设置不变。

实际接线为 `World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only` 和原 WorldVisualGroup。水面子节点的运行时 MeshRenderer 在 OnEnable 注册、OnDisable 清空注销、OnDestroy 释放资源，闭眼通过 forceRenderingOff 隐藏，表现继续衰减；不改变世界物理、声音或伤害。编辑器 `PoolWaterSplashSetup` 只负责接线、备份和真实 Play Mode 验证/临时试玩。详见 [WaterSplashes.md](WaterSplashes.md)。

```mermaid
classDiagram
PlayerWaterSplash --> Rigidbody2D : 读取实际位移
PlayerWaterSplash --> ActorMotor2D : 读取运动组件状态
PlayerWaterSplash --> PlayerController : 关联玩家宿主
PlayerWaterSplash --> PlayerRespawn : 读取 PositionRevision
PlayerWaterSplash --> Tilemap : 只识别第一关水面瓦片
PlayerWaterSplash --> WorldVisualGroup : 注册与注销 Renderer
PlayerWaterSplash --> Sprite : 原池塘瓦片6块裁片
PlayerWaterSplash --> MeshRenderer : 图集UV裁片动画
PoolWaterSplashSetup ..> PlayerWaterSplash : 编辑期接线与验收
```


### 主场景演出接入（2026-10-09）

已授权将参考开场和四感官解锁接入 `PerceptionWatcher.unity`。开场仍由 LevelFlow 在 Awake 传入玩家出生点，反推 180 单位轨迹的原点；符号与引导线作为开场宿主子级一起移动。正式参考轨迹出口速度匹配自动靠墙速度，ActorMotor2D 和 PlayerCameraFollow 接收非零初始速度，碰墙后才停下。旧测试场景仍保留 0 出口速度。

新增 `World/SenseUnlockFlow` 挂在 Player，持有一次拾取的暂停和待提交结果，引用同一 SenseController、Health、ActorMotor2D 和独立 UI/SenseUnlockPresentation。拾取触发后暂停世界/音频；UI 用非缩放时间淡入背景、画符号，RevealWorld 时提交感官，背景淡回后恢复暂停。事件在 OnEnable/OnDisable 配对管理；中断回滚未提交拾取。此组件独立以避免把流程与感官状态/渲染混合。详见 [OpeningIntegration.md](OpeningIntegration.md)。

```mermaid
classDiagram
LevelFlow --> OpeningSequenceController : 出生点与出口速度
OpeningSequenceController --> ReferenceFlightPose : 52秒轨迹
OpeningSequenceController --> OpeningSymbolSequence
OpeningSequenceController --> FlightGuideVisual
LevelFlow --> ActorMotor2D : 继承速度后物理靠墙
LevelFlow --> PlayerCameraFollow : 继承镜头速度
SensePickup --> SenseUnlockFlow : 请求解锁演出
SenseUnlockFlow --> SenseUnlockPresentation : 播放并订阅完成事件
SenseUnlockFlow --> SenseController : 演出完成才提交
SenseUnlockFlow --> Health : 订阅死亡清理
SenseUnlockFlow --> ActorMotor2D : 暂停前停止移动
SenseUnlockPresentation --> SymbolStrokeReveal
```

### 感官符号演出独立测试（2026-10-07）

镜头修订第二轮：FlightGuideVisual 增加后段三层同心圆的弧长绘制，仍只负责表现；OpeningSuspendedDiamond 增加可选背景填充网格，用屏幕 UV 匹配背景暗角并遮挡引导线，生命周期与原动态图形一致。仅 SymbolFlightReferenceTest 开启，旧场景默认关闭。未新增类或修改正式流程。

2026-10-09 镜头修订：新增 `SymbolFlightReferenceTest.unity`，保留用户已修改的旧测试场景与正式主场景。Sandbox 的可选参考模式复用 OpeningSequenceState 的四次挣扎，断线后由新 `ReferenceFlightPose` 计算 52 秒自动向上轨迹：先完全离环，再拉远、巡航、收近，最终恢复相机原 Size；不触发碰墙或游戏交接。新 `FlightGuideVisual` 只画世界空间的纵向与椭圆连线。两者均位于 Opening，分别隔离可验证的轨迹计算和图形资源生命周期。`ReferenceFlightSceneBuilder` 负责新场景接线，`ReferenceFlightChecks` 负责阶段边界验证。

```mermaid
classDiagram
SymbolPresentationSandbox --> ReferenceFlightPose : 修订模式计算飞行与镜头
SymbolPresentationSandbox --> FlightGuideVisual : 设置联系线显现
SymbolPresentationSandbox --> OpeningSequenceState : 断线前四次挣扎
FlightGuideVisual --> LineRenderer : 世界空间纵线与椭圆
ReferenceFlightSceneBuilder ..> SymbolPresentationSandbox : 仅建立修订测试场景
ReferenceFlightChecks ..> ReferenceFlightPose : 离环及连续性验证
```

按用户本轮要求新增 `SymbolPresentationTest.unity`，尚未接入唯一正式主场景 `PerceptionWatcher.unity`。实际新增表现组件关系如下；正式感官、拾取、玩家流程不变，接线和参数见 [SymbolPresentation.md](SymbolPresentation.md)。

```mermaid
classDiagram
SymbolPresentationSandbox --> OpeningSequenceState : 复用飞行状态
SymbolPresentationSandbox --> OpeningSuspendedDiamond : 设置测试开场画面
SymbolPresentationSandbox --> OpeningSymbolSequence : Evaluate飞行时间
SymbolPresentationSandbox --> SenseUnlockPresentation : 测试解锁与操作锁
OpeningSymbolSequence --> SymbolStrokeReveal : 四符号错峰绘制
SenseUnlockPresentation --> SymbolStrokeReveal : 居中绘制与淡出
SymbolStrokeReveal --> SpriteRenderer : 时间贴图与属性块
SymbolPresentationSceneBuilder ..> SymbolPresentationSandbox : 创建独立测试接线
```

`SymbolStrokeReveal` 位于 UI，只控制一个符号；`OpeningSymbolSequence` 位于 Opening，只编排飞行期间的四个符号；`SenseUnlockPresentation` 位于 UI，只编排解锁表现并提供 Started/Completed 事件。三者分离是为了让同一画线效果服务两个演出，不把感官规则和玩家控制混入表现。`SymbolPresentationSandbox` 仅为测试入口，后续不加入正式场景。Awake 初始化可见度，Update 推进演出，OnDisable 释放解锁演出完成通知。

### 主场景镜头与移动参数（2026-10-06）

`PerceptionWatcher.unity` 按开启视觉后的玩家图片高度调参：当前图片为 32×32 像素、128 PPU，Player 与图片缩放均为 1，且图片没有透明留白，因此身体高度为 0.25 世界单位。Main Camera 的 Orthographic Size 从 3.7 调为 2，纵向可视 4 单位（16 个身高），玩家占屏幕高度 6.25%；Player 的 ActorMotor2D / Move Speed 从 3 调为 1 世界单位/秒（每秒 4 个身高），无障碍移动一个纵向视野距离约需 4 秒。

只修改场景序列化参数，现有类图、组件职责及引用不变。ActorMotor2D 仍在 FixedUpdate 驱动物理移动，PlayerCameraFollow 仍在 LateUpdate 跟随；OpeningSequenceController 初始化时读取摄像机 Size，正常结束或跳过开场后恢复到新的 Size 2。开场长距离演出的距离、时长和峰值缩放不变。

无视觉菱形与开场菱形的半径均从 0.2 调为 0.125，基准高度统一为 0.25 单位（不计线宽、柔光与呼吸变化），在新视野中约占屏幕高度 6.25%；线宽同步从 0.024 等比缩为 0.015，保留原有轮廓比例。开场的 Layout Height 保持 10，交接时 HandOffDiamond 会将这组参数传给玩家，正常播放和跳过开场均使用相同大小。玩家 Transform、碰撞体、瓦片与交互物尺度不变。怪物与弹丸参数不变，需要在 Unity Play Mode 试玩较慢移速下的躲避节奏，并检查开场交接、视觉切换和推箱手感。

当前采用 Unity 组件组合，没有统一的 BaseEntity、全局事件总线或大型 GameManager。以下是职责划分，不是独立程序集：

| 目录 | 职责 | 当前实现 |
| --- | --- | --- |
| Scripts/Player | 玩家输入、命令分发、碰墙报告、镜头跟随、自身外观 | 不负责房间轮廓算法或感官状态存储 |
| Scripts/Senses | 感官状态、视觉与听觉接收 | 四种感官有状态；触觉交互与伤害许可在 Player 组件中消费同一状态 |
| Scripts/World | 通用移动、房间表现、轮廓、拾取与流程 | ActorMotor2D 不依赖玩家输入；SensePickup 当前明确识别 PlayerController |
| Scripts/Opening | 开场状态计算、演出控制与图形 | 文件归入 Opening，命名空间仍是 Perception.World |
| Scripts/AI | 怪物决策 | EnemyBrain 当前只有视觉联系下的待机与追逐，移动复用 ActorMotor2D |
| 各 Editor 目录 | Inspector、场景生成与验证 | 不参与游戏运行，不构成玩法依赖 |

## 2. 输入、移动与感官状态类图

实线箭头表示持有引用或调用，虚线箭头表示数据依赖，菱形表示持有内部状态对象。事件订阅在箭头文字中注明；箭头由订阅者指向发布者，不表示事件传播方向。

```mermaid
classDiagram
direction LR
class PlayerInputFrame {
  <<struct>>
  +Move
  +ToggleSenses
  +InteractPressed
  +CancelPressed
}
class PlayerInputReader {
  +ReadFrame() PlayerInputFrame
}
class PlayerController {
  -Update()
}
class ActorMotor2D {
  +SetMoveIntent(direction)
  +Stop()
  -FixedUpdate()
}
class SenseController {
  +Unlocked
  +Enabled
  +Unlock(kind) bool
  +TrySetEnabled(kind, enabled) bool
  +TryToggle(kind) bool
  +IsUnlocked(kind) bool
  +IsEnabled(kind) bool
  +Changed
}
class SenseState {
  +Unlocked
  +Enabled
  +IsUnlocked(kind) bool
  +IsEnabled(kind) bool
}
class SenseChange {
  <<struct>>
  +Kind
  +WasUnlocked
  +WasEnabled
  +IsUnlocked
  +IsEnabled
}
class SenseKind {
  <<enumeration>>
  None
  Vision
  Hearing
  Touch
  Smell
  All
}
PlayerController --> PlayerInputReader : Update 调用 ReadFrame
PlayerInputReader ..> PlayerInputFrame : 返回输入快照
PlayerController --> ActorMotor2D : 设置移动意图
ActorMotor2D --> Rigidbody2D : FixedUpdate 写入 velocity
PlayerController --> SenseController : 请求切换感官
SenseController *-- SenseState : 唯一运行时状态
SenseController ..> SenseChange : Changed 事件参数
SenseState ..> SenseKind : 位掩码
PlayerInputFrame ..> SenseKind : 本帧切换请求
```

| 脚本 | 实际职责和边界 |
| --- | --- |
| PlayerInputReader | 读取旧 Input Manager 的移动轴及 1～4 按键，返回快照。没有自己的 Update，由 PlayerController 主动调用 |
| PlayerInputFrame | 不可变输入快照。移动向量限制长度，切换字段记录本帧请求，不是持续状态 |
| PlayerController | 在 Update 把移动交给 ActorMotor2D，把感官开关交给 SenseController；暂停、失焦或禁用时停止移动 |
| ActorMotor2D | 保存移动意图，在 FixedUpdate 写入 Dynamic Rigidbody2D 的速度，由物理系统解算碰撞；不读取键盘 |
| SenseKind | 四种感官的位标记，允许用一个掩码表示组合 |
| SenseState | 纯 C# 状态模型，保证“开启的感官一定已解锁”；写方法为 internal，运行时由控制器调用 |
| SenseController | 唯一状态修改入口，懒初始化状态对象；状态先修改，再发布 Changed。没有 SenseRules 或 CanEmit 等规划接口 |
| SenseChange | 携带一种感官变化前后的解锁、开启状态，只读 |

## 3. 视觉、主角外观和接触轮廓类图

```mermaid
classDiagram
direction TB
SensePickup --> SenseController : Unlock 与 TrySetEnabled
SensePickup --> PlayerController : 检查玩家已接管
VisionPresenter --> SenseController : 订阅 Changed 并读取状态
VisionPresenter --> WorldVisualGroup : SetVisible
WorldVisualGroup --> Renderer : forceRenderingOff
VisionPresenter --> WallContactPresenter : SetFeedbackAllowed
PlayerAppearance --> SenseController : 订阅 Changed 并读取状态
PlayerAppearance --> DiamondVisual : 控制 enabled
PlayerAppearance --> Sprite : Inspector 提供图片
PlayerAppearance --> SpriteRenderer : 创建并控制图片显示
DiamondVisual --> LineRenderer : 绘制菱形与柔光
WallContactProbe --> WallOutline : 碰撞中识别墙体
WallContactPresenter --> WallContactProbe : 订阅 Contact
WallContactPresenter --> WallOutline : WriteContactSpan
WallContactPresenter --> LineRenderer : 局部线条展开与淡出
WallOutline --> BoxCollider2D : 兼容旧矩形墙
WallOutline --> CompositeCollider2D : 读取合并闭合边界
TilemapCollider2D --> CompositeCollider2D : 合并相邻墙格碰撞
```

| 脚本 | 实际职责和边界 |
| --- | --- |
| VisionPresenter | 控制普通世界是否可见，以及是否允许无视觉碰墙反馈；不控制主角 Sprite，不做视野遮挡或敌人识别 |
| WorldVisualGroup | 持有明确的 Renderer 列表，通过 forceRenderingOff 隐藏图像；不禁用物理或整个对象 |
| PlayerAppearance | 根据视觉状态切换主角图片与菱形；缺少图片时回退到菱形，不写感官状态或碰撞配置 |
| DiamondVisual | 动态创建两条 LineRenderer，绘制呼吸菱形与柔光；主角和拾取物可以复用，本身不知道视觉是否开启 |
| WallContactProbe | 在 OnCollisionEnter2D/Stay2D 识别 WallOutline，发布墙体与第一个接触点；不画线 |
| WallOutline | 从 Box 或 Composite 闭合轮廓中寻找最近路径，截取接触附近的边界，保留转角；不决定颜色和淡出 |
| WallContactPresenter | 订阅碰撞，记录接触位置和时间，在 LateUpdate 平滑显示用的接触中心，再向 WallOutline 请求点列并绘制短线；首次接触和大幅跳变直接定位，每个实例跟踪最近一次接触 |
| SensePickup | OnTriggerEnter2D 确认是已接管的玩家，解锁指定感官，可自动开启，随后隐藏自身；当前不是通用 IInteractable |

瓦片场景的墙体渲染、碰撞和无视觉短线分别由 TilemapRenderer、CompositeCollider2D、LineRenderer 承担。合并的是碰撞边界，素材自身的拼接仍由美术瓦片决定。

### 最近新增的 PlayerAppearance 说明

源码：`Assets/Scripts/Player/PlayerAppearance.cs`。已挂在 `PerceptionTilemap.unity` 的 Player 上，旧场景没有自动补挂。

- 为什么单独新增：世界隐藏和玩家外形是两个不同职责。将外观切换放进 PlayerController 会让输入逻辑依赖美术；放进 SenseController 会让状态模型依赖 Renderer。因此新增一个只读取状态的表现组件，与 VisionPresenter 并列。
- 输入依赖：`_senses` 指向玩家的 SenseController，`_diamond` 指向同一玩家的 DiamondVisual；`_visionSprite`、`_spriteMaterial`、`_spriteScale` 和 `_spriteOffset` 提供图片与显示配置。
- OnEnable：校验引用，首次创建 `Character Sprite` 子对象及 SpriteRenderer，排序值 12，订阅 Changed 并立即 Refresh。图片子对象当前在运行时生成，不是场景里提前保存的子对象。
- Refresh：仅在“视觉开启且有图片”时显示 Sprite，并关闭 DiamondVisual；否则显示菱形。只调整图片子对象的缩放和偏移。
- OnDisable：退订事件，隐藏图片，恢复菱形组件；重新启用会重新读取当前感官状态。
- 当前范围：单张静态 Sprite，没有 Animator、行走动画、朝向切换或自动调整碰撞箱。图片以场景中 Vision Sprite 插槽的实际配置为准；未指定时回退到菱形。2026-10-04 生成注视者场景时已保留用户指定的 Sprite。

当前依赖具体的 DiamondVisual 和 SpriteRenderer，尚未抽象“任意角色外观接口”。这符合目前只有两种外观、21 天 Jam 的范围；以后确定动画需求后再调整，不预先建立继承框架。

### 按下 1 后发生什么

```mermaid
sequenceDiagram
participant C as PlayerController
participant I as PlayerInputReader
participant S as SenseController
participant M as SenseState
participant V as VisionPresenter
participant A as PlayerAppearance
C->>I: ReadFrame
I-->>C: ToggleSenses 包含 Vision
C->>S: TryToggle(Vision)
S->>M: 校验解锁并修改状态
alt 已解锁且状态改变
S-->>V: Changed
V->>V: 更新世界显示与墙线许可
S-->>A: Changed
A->>A: 切换角色图片与菱形
else 尚未解锁
S-->>C: false，不发布变化
end
```

两名订阅者的执行顺序不应成为规则依赖：它们都读取已经更新的状态，各自完成表现。拾取物调用 Unlock 和 TrySetEnabled 后也走相同通知链，不单独实现另一套换图逻辑。

## 4. 开场、镜头和控制交接类图

```mermaid
classDiagram
direction LR
LevelFlow --> OpeningSequenceController : 等待结束、SkipToGameplay 或传入出生点
LevelFlow --> PlayerController : 控制输入接管
LevelFlow --> ActorMotor2D : 自动撞墙阶段设置移动
LevelFlow --> WallContactProbe : 订阅首次撞墙
LevelFlow --> WallOutline : 指定到达墙体
LevelFlow --> DiamondVisual : 传入外观交接目标
LevelFlow --> PlayerCameraFollow : BeginFollowing
LevelFlow --> GameObject : 启用房间与玩家，不改位置
OpeningSequenceController *-- OpeningSequenceState : 演出状态计算
OpeningSequenceController --> OpeningSuspendedDiamond : 设置姿态、整体平移并转交外观
OpeningSequenceController --> Camera : 演出期间移动与缩放
OpeningSuspendedDiamond *-- OpeningThreadDynamics : 悬线动态
OpeningSuspendedDiamond --> DiamondVisual : HandOffDiamond 复制样式
OpeningSuspendedDiamond --> LineRenderer : 绳线 菱形 圆环
OpeningSuspendedDiamond --> Transform : 平移宿主以对齐出生点
PlayerCameraFollow --> Transform : 保存目标和镜头偏移
```

| 脚本 | 实际职责 |
| --- | --- |
| LevelFlow | Opening → ApproachWall → ContactPause → Playing；Awake 把玩家位置交给开场；**接管那一帧**启用房间与玩家并当场锁定镜头跟随偏移（早于自动接近），Playing 后不再写位置。Skip Opening 从开场直接进入 Playing。尚未实现失败重试、结尾或跨房间进度 |
| OpeningSequenceController | 驱动开场状态、镜头和表现；正常 ReleaseTo 需要演出就绪，SkipToGameplay 直接应用终点构图并交接；SetSpawnTarget 后整套演出平移到出生点 |
| OpeningSequenceState | 普通 C# 类，计算挣扎次数、阶段、高度、缩放和断线进度，不直接改场景对象 |
| OpeningSuspendedDiamond | 构建和绘制开场菱形、悬线、圆环及背景；提供序列世界坐标与整体平移，供流程层对齐出生点；HandOffDiamond 把样式交给正式玩家并隐藏开场菱形 |
| OpeningThreadDynamics | 普通 C# 类，负责单根悬线的动态计算，不管理玩家或关卡 |
| PlayerCameraFollow | 在调用 BeginFollowing 的那一刻保存摄像机相对玩家的偏移，之后在 LateUpdate 平滑跟随。偏移必须由 LevelFlow 在接管帧（自动接近之前）锁定 |

开场或自动撞墙期间由移动意图控制位移，Playing 阶段由 PlayerController 控制移动。**房间与玩家的位置完全由场景编辑期决定**：LevelFlow 在 Awake 把玩家坐标交给 OpeningSequenceController，后者据此整体平移菱形与镜头起点，使序列终点正好落在出生点，因此不再需要把玩家搬到演出终点。

镜头的跟随偏移（`PlayerCameraFollow` 保存的摄像机相对玩家偏移）同样只在**接管那一帧**取一次，此时镜头正停在开场终点构图、玩家尚未被自动接近推动。若推迟到撞墙接触之后再取，接近位移会被算进偏移，角色会长期偏在画面一侧（2026 版修复的缺陷）。接管后镜头立即开始跟随，因此自动接近这段位移也在跟随范围内。

测试开关仍借助 OpeningSequenceController 设置终点与外观，因此目前不能直接删除开场对象或清空其引用。

## 5. 当前场景接线

视觉怪物测试入口为 `Assets/Scenes/PerceptionWatcher.unity`，从原瓦片场景复制；玩家新增 VisionSensor，World 下新增注视者预制体实例，怪物 Body 渲染器加入原 WorldVisualGroup。原瓦片场景继续用于玩家和墙体机制测试。完整怪物配置见 `WatcherMonster.md`。

主要测试入口为 `Assets/Scenes/PerceptionTilemap.unity`，Skip Opening 已开启。

| 对象 | 关键组件或关联 |
| --- | --- |
| Player | 输入、PlayerController、ActorMotor2D、Rigidbody2D、CircleCollider2D、SenseController、VisionPresenter、PlayerAppearance、DiamondVisual、WallContactProbe |
| Main Camera | Camera、PlayerCameraFollow |
| Level Flow | LevelFlow，明确引用开场、玩家、房间、墙体和镜头 |
| 开场对象 | OpeningSequenceController、OpeningSuspendedDiamond；OpeningSequenceState/OpeningThreadDynamics 是内部对象，不挂 Inspector |
| World | WorldVisualGroup；持有墙体与地板的渲染器引用 |
| World / Room Grid / Walls | Tilemap、TilemapRenderer、Static Rigidbody2D、TilemapCollider2D、CompositeCollider2D、WallOutline、WallContactPresenter；Contact Gold 绘制接触线 |
| World / Room Grid / Floor | Tilemap 与 TilemapRenderer，无墙体碰撞 |
| 视觉拾取物 | 触发器、SensePickup 和独立的 DiamondVisual |

玩家图片、玩家菱形、拾取物菱形和 Contact Gold 不交给普通世界渲染组统一隐藏，否则无视觉时必要反馈也会消失。

**位置约定（2026 版开场衔接）**：Player 的场景坐标就是出生点，World 及其子物体的场景坐标就是正式关卡布局，两者在运行时都不再被搬迁。开场对象与 Main Camera 的编辑期位置只决定开场构图；交接到 Playing 时镜头相对玩家的偏移，由这两者与“演出终点”的相对位置决定，与玩家被放在关卡何处无关。想改出生点，直接拖动 Player；想改自动接近阶段的朝向，改 LevelFlow 的 Approach Direction。

## 6. 编辑器工具与验证

- `WatcherSceneBuilder`：创建注视者预制体、VisionBlocker 层和独立测试场景。
- `WatcherChecks`：验证视觉门控、距离、墙体遮挡、真实追逐、即时停止、显示与生命周期。

- `SenseControllerEditor`：感官状态的自定义 Inspector。
- `RoomDuplicator`：复制选中瓦片房间并清空副本瓦片，按“原件 → 副本”组件映射镜像所有引用原件的数组字段；另含单独清空选中瓦片的菜单。两者都注册 Undo，不参与运行时。
- `PlayerFoundationScene`、`VisionSceneBuilder`、`TilemapRoomBuilder`：生成或迁移场景，不是运行时流程类。当前位于 `Assets/Tests/Editor`，工具与验证尚未拆目录。
- `PlayerFoundationChecks`：输入/移动与感官基础检查。
- `OpeningSequenceChecks`、`OpeningFramingChecks`：开场状态与构图检查。
- `VisionIntegrationChecks`：轮廓与开场到视觉拾取的集成验证。
- `TilemapBoundaryChecks`：连续边界、拐角、独立轮廓和几何变化检查；`CheckContactSmoothing` 检查 50 Hz 接触采样下的 120 Hz 显示平滑、跳变定位、反馈恢复及关闭平滑。

最近的跳过开场与 PlayerAppearance 检查在隔离工程使用临时检查脚本完成，没有保存为主工程中的永久测试入口。图片切换验证使用临时 Sprite，不能代表最终美术效果已经验收。

## 7. 当前边界与规划差异

1. SenseController 只有解锁、开关、查询和 Changed；没有 SenseRules、CanReceive、CanEmit 或伤害许可接口。
2. VisionPresenter 仍只控制整体渲染；新增 VisionSensor 用范围与墙体遮挡决定 AI 联系，不改变世界渲染范围，也没有视野锥。
3. 听觉已接入声源事件、方向/距离表现和 NPC 对话；触觉已接入玩家穿箱/推箱及弹丸伤害许可。怪物接触攻击仍不依赖触觉；嗅觉尚只有状态入口。
4. EnemyBrain、VisionSensor、VisionLink 已实现视觉怪物最小闭环；PressurePlate、Door 与 ActorOverlapArea 已实现压力板开门及门洞防夹，现有主场景已经摆放机关。SoundField、HearingSensor 和面向 NPC 的 InteractionController 已实现，PerceptionAgent、声音怪物、ScentField 及通用交互接口尚未实现。
5. LevelFlow 负责开场交接；感官拾取由 SensePickup 执行；PlayerRespawn 负责死亡复位以及同场景关卡起点移交。LevelEnd 指定目标起点并请求传送，可双向配置；没有独立场景加载或持久存档。
6. 当前 PlayerAppearance 只配置在瓦片场景；从旧场景重新运行 TilemapRoomBuilder 不会自动补上该组件和 Skip Opening 配置，需要后续同步生成工具。这次仅梳理，不顺带修改玩法或生成逻辑。

后续新增代码应先说明归属、职责、依赖和为何需要新增类；完成后同步当前类图、实际场景接线及验证范围。

## 8. 当前视觉怪物类图

```mermaid
classDiagram
VisionSensor --> SenseController : 查询视觉状态 订阅 Changed
VisionSensor --> Physics2D : 范围与墙体遮挡
VisionLink --> VisionSensor : 玩家能否看见本怪物
VisionLink --> Renderer : 根据视觉开关管理自身图像
EnemyBrain --> VisionLink : 获取有效目标 订阅 Broken
EnemyBrain --> ActorMotor2D : 追逐或停止
```

VisionSensor 挂在玩家，VisionLink 和 EnemyBrain 挂在怪物。玩家看见怪物才建立联系，失联不继续获得玩家坐标。视觉关闭通过 Invalidated → Broken 事件链立即停止；范围或遮挡变化在下一次物理步进前判定。当前只有视觉输入，直接调用传感器，不提前创建观察快照或多通道调度器。EnemyBrain 使用 -100 执行顺序，保证先决定移动意图，再由 ActorMotor2D 消费。独立工具、默认参数及尚未实现的导航见 `WatcherMonster.md`。

## 9. 当前攻击、死亡与重生类图

```mermaid
classDiagram
ContactAttack --> PlayerController : 确认正式玩家已接管
ContactAttack --> Health : TryApplyDamage
PlayerRespawn --> Health : 订阅 Died 并 Revive
PlayerRespawn --> PlayerController : 暂停与恢复输入
PlayerRespawn --> ActorMotor2D : 清空移动意图
PlayerRespawn --> Rigidbody2D : 冻结与传送
PlayerRespawn --> SenseController : 关闭感官 保留解锁
PlayerRespawn --> EnemyBrain : 暂停并复位房间怪物
PlayerRespawn --> PlayerCameraFollow : SnapToTarget
PlayerRespawn --> WallContactPresenter : ClearContact
PlayerRespawn --> Transform : 固定重生点
```

新增 Health 位于 World，单独维护生命状态及一次性死亡通知；新增 ContactAttack 位于 AI，单独把碰撞转换为伤害请求；新增 PlayerRespawn 位于 Player，挂在 Level Flow 对象上负责房间重生流程。三者分开，避免 AI 直接传送玩家或生命组件管理摄像机。重生位置直接使用 Transform，不增加新的重生点类。

接触攻击暂不依赖触觉或追逐状态；默认一次接触致死。Health 在发出 Died 前置为死亡，重复伤害不会重复发事件。PlayerRespawn 在同一次死亡通知中关闭输入、冻结玩家和怪物并关闭感官，延时后复位；保持已获得感官与已拾取物状态，不重载场景、不重播开场。复活保护只拒绝伤害，不关闭碰撞；ContactAttack 同时处理 Enter 与 Stay，因此保护结束后仍接触敌人会再次死亡。

现有类只增加两个复位接口：PlayerCameraFollow.SnapToTarget 保留原镜头偏移直接对齐；WallContactPresenter.ClearContact 清除旧位置残影。EnemyBrain 的停止距离配置降为 0.05，使实体能够接触，攻击仍由 ContactAttack 执行。

Editor 新增 RespawnSetup（原地补充主场景接线）与 DeathRespawnChecks（当前场景的隔离 Play Mode 检查）。当前唯一场景为 PerceptionWatcher，旧场景生成工具不再作为开发入口。参数与新增怪物的接线步骤见 `WatcherMonster.md`。

**怪物自身显隐补充**：VisionSensor 增加 HasVision 查询与 VisionStateChanged 通知（开启、关闭和传感器启停）；现有 VisionLink 在 OnEnable 自动缓存子树 Renderer，订阅通知并立即同步。关闭视觉时设置 Renderer.enabled=false，开启时恢复首次缓存的 enabled 状态，不误开启原本禁用的图形。Bind 更换观察者会退订旧事件并立即同步；缺少观察者时隐藏。此处只跟随视觉开关，不将范围/遮挡判定扩展成画面迷雾；Collider、ContactAttack 和 AI 对象保持存在。没有新增运行时类。

## 10. 压力板与门（2026-10-04）

```mermaid
classDiagram
PressurePlate --> ActorOverlapArea : 查询实际占用
PressurePlate --> Door : SetSignal 来源与持续状态
PressurePlate --> SpriteRenderer : 按下颜色
Door --> ActorOverlapArea : 门洞防夹查询
Door --> Collider2D : 开关实体与视觉阻挡
Door --> SpriteRenderer : 开关图片 enabled
ActorOverlapArea --> BoxCollider2D : OverlapCollider
ActorOverlapArea --> ActorMotor2D : 识别玩家与怪物实体
WorldVisualGroup --> SpriteRenderer : 独立控制 forceRenderingOff
```

新增运行时三类均位于 Scripts/World：ActorOverlapArea 复用板与门的实体检测；PressurePlate 负责持续信号；Door 负责信号汇总及防夹。检测不依赖感官开关，也不干预 AI 或流程。板在 FixedUpdate（顺序 50）检测，门在更晚的 FixedUpdate（顺序 100）应用信号，下一次模拟使用更新的碰撞体。禁用压力板撤回信号；传送、销毁和暂停刚体模拟由实际重叠查询自动释放。

新增 Editor 类 PressurePlateSetup 提供“Perception → 添加压力板与门”，向当前场景增加一对已接线对象并将图片加入 WorldVisualGroup；不改瓦片、不自动保存。PressurePlateChecks 提供隔离物理验证。现有主场景已由关卡编辑摆放机关，听觉接入保留其布局与引用。详细引用、尺寸、防夹范围和试玩步骤见 [PressurePlateDoor.md](PressurePlateDoor.md)。

## 11. 听觉与歌唱 NPC（2026-10-04）

```mermaid
classDiagram
SoundEmitter --> SoundField : 发布 停止 更新位置
SoundField o-- SoundEvent : 有限容量与寿命
HearingSensor --> SoundField : 按距离采样
HearingSensor --> SenseController : 听觉开关
HearingSensor ..> HeardSound : 方向 距离 强度
HearingPresenter --> HearingSensor : Collect 与 Invalidated
HearingPresenter --> AudioSource : 左右声像与音量
HearingPresenter --> LineRenderer : 主角周围方向短弧
MechanismSoundRelay --> PressurePlate : 订阅 PressedChanged
MechanismSoundRelay --> Door : 订阅 OpenChanged
MechanismSoundRelay --> SoundEmitter : 状态变化发声
SingingNpc --> SoundEmitter : 唱歌与暂停
PlayerController --> InteractionController : E 和 Esc 输入
InteractionController --> SenseController : 听觉许可
InteractionController --> SingingNpc : 近距离交谈与结束
PlayerController --> ActorMotor2D : 对话时零移动意图
```

新增类及独立原因：

| 位置 | 类 | 职责与边界 |
| --- | --- | --- |
| Scripts/World | SoundEvent（值类型）、SoundField | 存储独立于玩家开关的世界声音，限制容量与寿命；不负责播放 |
| Scripts/World | SoundEmitter | 声源位置、范围、强度、空音频引用及一次/循环发声；NPC 和机关复用 |
| Scripts/Senses | HeardSound（值类型）、HearingSensor | 按当前听觉状态和距离计算接收结果；不做墙体检测，不修改声源 |
| Scripts/Player | HearingPresenter | 最多六路音频和短弧线；表现调整不改变接收规则 |
| Scripts/World | MechanismSoundRelay | 将已有机关状态事件转成声音；不介入防夹和开关规则 |
| Scripts/World | SingingNpc | 对话内容与唱歌状态；不读取键盘或玩家感官 |
| Scripts/Player | InteractionController | 最近 NPC、听觉与距离检查、线性对话进度及原型对话框；PlayerController 统一分发输入 |

Update 中读取输入与处理对话；机关仍在 FixedUpdate 改变状态。HearingPresenter 在 LateUpdate 接收并呈现声音；循环声源更新位置。事件在 OnEnable/OnDisable 成对订阅退订。关闭听觉立即清理表现，不删除声场事件；重新开启只接收尚未过期的声音。死亡沿用关闭感官及禁用控制的现有流程，结束对话并恢复 NPC 世界歌声。

主场景 `PerceptionWatcher`：Player 新增 HearingSensor、HearingPresenter、InteractionController；独立 Sound Field 对象承载声场；既有每个压力板/门新增 SoundEmitter 与 MechanismSoundRelay；World 下新增 Hearing Pickup 与 Singing NPC。NPC 的 Body 加入 WorldVisualGroup，歌声与交互不会因关闭视觉而停止。拾取物及听觉短弧不加入世界隐藏组。

Editor 新增 HearingSetup（增量接线，手动菜单不保存场景，支持 Undo）与 HearingChecks（隔离主场景 Play Mode 验证）。旧场景生成器不会自动安装听觉；在现有场景运行听觉菜单即可补充引用与新机关的声音组件。详细参数、约定与手动验收见 [HearingSystem.md](HearingSystem.md)。

## 12. 触觉、箱子与环境弹幕（2026-10-04）

```mermaid
classDiagram
TouchInteractor --> SenseController : 订阅触觉开关
TouchInteractor --> PushableBox : 读取活动箱子注册表
TouchInteractor --> Physics2D : 只忽略玩家与箱子碰撞对
ActorOverlapArea --> PushableBox : 识别压板与防夹实体
AmbientProjectileEmitter --> AmbientProjectile : 有限生成 方向间隔随机范围
AmbientProjectile --> Physics2D : 初始重叠 多命中路径扫掠
AmbientProjectile --> TouchDamageReceiver : 命中许可
TouchDamageReceiver --> SenseController : 查询触觉
TouchDamageReceiver --> Health : 扣血与短暂保护
AmbientProjectile --> AmbientProjectileVisual : 图片摆动旋转与碎散
AmbientProjectileVisual --> WorldVisualGroup : 动态图形注册
PushableBox --> WorldVisualGroup : 显隐
PlayerHealthPresenter --> Health : 剩余生命 UI
ContactAttack --> Health : 按当前生命实施接触致死
```

| 新增位置 | 类 | 独立职责和原因 |
| --- | --- | --- |
| Scripts/World | PushableBox | 可推动物体标记、活动注册、图像注册；不挂 ActorMotor2D，不主动覆盖物理速度 |
| Scripts/Player | TouchInteractor | 玩家触觉对箱子碰撞的许可；不把玩家感官写进箱子或怪物 |
| Scripts/Player | TouchDamageReceiver | 触觉危险受击许可和保护参数；怪物接触攻击继续独立 |
| Scripts/World | AmbientProjectileEmitter | 矩形区域、方向、间隔、尺寸和速度随机范围、生成间距和数量上限 |
| Scripts/World | AmbientProjectile | 直线移动、逐段多命中查询、寿命；根对象无实体碰撞体，不产生推力 |
| Scripts/World | AmbientProjectileVisual | Sprite 子对象的摆动旋转及三片轻碎散；不读取触觉，不改变命中路径 |
| Scripts/Player | PlayerHealthPresenter | 小型生命与保护状态 UI，便于验证三次受击；不改变世界显隐 |

既有组件仅扩展实际需要的接口：Health.TryApplyDamage 增加可选受伤保护参数，MaxHealth 供 UI 查询；ContactAttack 增加默认开启的 Instant Kill，保持怪物接触即死；ActorOverlapArea 的实体资格增加 PushableBox；WorldVisualGroup 增加 Register/Unregister 和当前显隐状态以接纳运行时图形。PlayerRespawn 不增加箱子或弹幕复位逻辑。原有 VisionPresenter 和 HearingPresenter 的反馈规则保持不变。

TouchInteractor 的 FixedUpdate 执行顺序为 -200，先恢复/忽略碰撞对再交给普通移动与物理步进；切换事件即时同步。箱内开启触觉暂缓恢复该对碰撞，离开重叠后恢复，弹丸伤害许可不延迟。弹丸在 FixedUpdate 扫掠路径，Visual 在 Update 只修改子对象。世界图形隐藏只改 forceRenderingOff；不暂停箱子、弹丸或机关。

主场景 Player 挂载三项新 Player 组件，Health 配为 3。World 新增 Touch Pickup、Pushable Box、Ambient Projectile Area；预制体位于 Assets/Prefabs/World。箱子默认通过父级 WorldVisualGroup 注册自己的渲染器，发射器明确持有 WorldVisualGroup 引用并传给生成的弹丸。编辑器新增 TouchSetup 增量接线及 TouchChecks 集成验证入口。规则、具体引用、花瓣/雨/雪/星星调参建议和测试步骤见 [TouchSystem.md](TouchSystem.md)。

## 13. 同场景关卡传送与检查点移交

```mermaid
classDiagram
LevelEnd --> BoxCollider2D : 触发区
LevelEnd --> PlayerController : 仅识别正式玩家
LevelEnd --> Transform : 目标关卡起点
LevelEnd --> PlayerRespawn : TryTransfer
PlayerRespawn --> Transform : CurrentRespawnPoint
PlayerRespawn --> Rigidbody2D : 清速 传送
PlayerRespawn --> PlayerCameraFollow : 同步镜头
PlayerRespawn --> LevelEnd : 记录落点重叠出口 离开后解锁
```

新增 World/LevelEnd 只负责触发检测和目标引用，复用 Player/PlayerRespawn 的传送与重生职责。PlayerRespawn 新增 CurrentRespawnPoint 查询和 TryTransfer 接口：同一次操作更新重生点、清除旧位置反馈、结束对话、清速、传送与镜头同步；不改生命或感官，不复位世界。原死亡路径仍恢复生命并关闭感官。LevelFlow 不承担关卡切换，也不会因传送重播开场。

主场景保留原 Player Respawn Point，新增 World/Level End（BoxCollider2D Trigger + LevelEnd），初始目标引用现有起点，待用户移动或复制起点/出口形成多关布局。反向出口指向上一关起点即可往返，无需独立回程类。重复事件用当帧门控和落点重叠出口列表防循环；FixedUpdate 只检查这份小列表，不全场景搜索。

Editor 新增 LevelTransferSetup（增量接线）和 LevelTransferChecks（实际物理触发、往返及死亡流程验证）。具体摆放步骤和生命周期边界见 [LevelTransfer.md](LevelTransfer.md)。

**2026-10-06 注视者引用修复**：VisionLink → VisionSensor 的依赖关系不变。当前场景中从预制体新放入的怪物未设置 Observer，导致图片持续隐藏且无法追逐，已补齐场景引用。VisionLink.OnEnable 增加一次性缺失引用提示。新增 Editor 类 WatcherBindingChecks 提供“Perception → 补齐怪物玩家引用”和隔离场景验证：只补空引用，保留显式配置；不重建地图、不改预制体速度，不新增运行时架构组件。

**2026-10-06 循环歌声恢复**：既有 `SingingNpc → SoundEmitter → SoundField → HearingSensor → HearingPresenter` 关系不变，无新增运行时组件。SoundField.MoveSource 返回事件是否存在；SoundEmitter.LateUpdate 在循环开启、声场可用且事件缺失时补发，解决声场晚启用或被清空后的永久静默。已有事件保留播放序号及开始时间，交谈停止和一次性声音不自动补发。新增 Editor 测试类 NpcHearingStartupChecks，独立负责主场景真实音频及启动顺序回归，场景引用无需变更。

**2026-10-06 NPC 复制引用检查**：主场景四个 SingingNpc 各自持有 SoundEmitter，共享场景 SoundField；交互控制器通过附近碰撞体寻找 NPC，不维护固定 NPC 列表。WorldVisualGroup 显式登记四个 NPC 的 Body，补齐三个复制体的缺失引用。无新增类，架构依赖不变；后续复制仍需手动登记新 Body，预制体新实例需配置场景声场，见 HearingSystem.md 的复制说明。

## 14. 区域型听觉陷阱

```mermaid
classDiagram
HearingNoiseArea --> BoxCollider2D : Trigger 范围
HearingNoiseLoad --> HearingNoiseArea : 活动区域 重叠取最强
HearingNoiseLoad --> SenseController : 听觉许可
HearingNoiseLoad --> Health : 满负荷致死 订阅 Revived
Health --> PlayerRespawn : 原有 Died 事件
HearingNoisePresenter --> HearingNoiseLoad : 红色声纹 临界预警
HearingNoisePresenter --> HearingNoiseArea : 噪声 Clip
HearingNoisePresenter --> SenseController : 关闭时立即静音
HearingPresenter --> HearingNoiseLoad : 普通音频接收增益
```

新增三个运行时组件：World/HearingNoiseArea 定义世界区域，不持有玩家；Player/HearingNoiseLoad 管玩家单份负荷与伤害许可；Player/HearingNoisePresenter 管封顶音频和红弧，独立于世界显隐。这种拆分允许复制不同范围、时长与素材的区域，不重复玩家状态，也不污染 SoundField 的点声源模型。HearingPresenter 只增加噪声遮蔽系数，保留方向和播放进度；Health 增加 Revived 通知，PlayerRespawn 不增加听觉专用分支。

OnEnable/OnDisable 管区域注册和事件订阅；负荷在 Update 根据当前碰撞体重叠更新，传送不会依赖滞后的 Trigger Exit；LateUpdate 更新缓存的 AudioSource 和 16 段 LineRenderer。红弧不加入 WorldVisualGroup，无视觉仍显示。默认 8 秒累积、75% 预警、6 秒恢复，重叠取强，重生清零。

主场景 Player 新挂 HearingNoiseLoad、HearingNoisePresenter，引用玩家自身感官、生命和 OpeningLine 材质；既有 HearingPresenter 引用负荷。根对象 Hearing Noise Area 配 BoxCollider2D Trigger 和 HearingNoiseArea，初始 8×6 区域覆盖已有歌者，Clip 空，供用户继续调整关卡布局。Editor/HearingNoiseSetup 提供增量接线菜单，Editor/HearingNoiseChecks 提供隔离主场景集成测试；参数与边界详见 [HearingNoise.md](HearingNoise.md)。

## 15. 巡逻型注视者

```mermaid
classDiagram
EnemyBrain --> VisionLink : 优先查询视觉目标
EnemyBrain --> PatrolRoute : 失联查询巡逻偏移
PatrolRoute --> Transform : 往返点位 保留当前目标索引
EnemyBrain --> ActorMotor2D : 唯一移动意图入口
PlayerRespawn --> EnemyBrain : 冻结 复位 重新启用
VisionLink --> VisionSensor : 原视觉和显隐规则
ContactAttack --> Health : 原接触攻击规则
```

新增 AI/PatrolRoute 只管理点位与往返进度，不依赖玩家或感官。EnemyBrain 新增可选 `_patrol` 与 Patrol 状态，在原 FixedUpdate 中统一仲裁追逐和巡逻，避免多个脚本争抢刚体；未配置路线的旧怪物仍失联待机。ActorMotor2D 仅新增只读 MoveSpeed，供接近目标时限制步长。追逐与 Broken 事件不改巡逻索引，OnEnable 重置索引以配合原重生流程。

新增 PatrollingWatcher 组合预制体：原 Watcher 嵌套实例加 PatrolRoute，两个初始点位放在并列 Patrol Points 下，不随怪物移动。主场景新增该组合实例，VisionLink.Observer 已指向玩家，EnemyBrain 已追加到原 PlayerRespawn.Enemies；未替换既有怪物。Editor/PatrolWatcherSetup 增量创建资源与接线，Editor/PatrolWatcherChecks 验证物理巡逻和追逐切换。具体参数和无寻路边界见 [PatrollingWatcher.md](PatrollingWatcher.md)。

## 16. 嗅觉与气味轨迹

```mermaid
classDiagram
ScentTrailEmitter --> Rigidbody2D : 实际移动距离
ScentTrailEmitter --> ScentTrail : 记录位置 方向 时间
ScentTrailEmitter --> Health : 重生重设采样起点
ScentTrailEmitter --> PlayerController : 流程控制许可
PlayerRespawn --> ScentTrailEmitter : 传送 BreakTrail
SmellPresenter --> ScentTrail : 读取未过期样本
SmellPresenter --> SenseController : 嗅觉显示许可
SmellPresenter --> ParticleSystem : 世界坐标淡烟
SensePickup --> SenseController : 解锁并开启 Smell
```

新增 World/ScentTrail 保存限量限时的 Sample（位置、方向、时间、编号），不依赖感官开关。Player/ScentTrailEmitter 按路程写入，Player/SmellPresenter 只将有效记录表现为淡烟；两者分离让隐藏期间世界仍留迹，也为未来嗅觉敌人保留可读取数据，不提前实现追踪 AI。

ScentTrail.Update 清理过期数据；Emitter.LateUpdate 用缓存刚体位置采样；Presenter.LateUpdate 更新固定缓存粒子数组。嗅觉关闭事件立即隐藏粒子，重新开启依原创建时间重建，不刷新寿命。PlayerRespawn.Teleport 显式断线，Health.Revived 重设起点，死亡不删除旧气味。现有输入已支持按 4，不改动输入链。

主场景新增 Player Scent Trail（ScentTrail）、Smell Pickup（SensePickup + DiamondVisual + Trigger）；Player 增加 Emitter 与 Presenter 并明确引用世界记录、玩家感官和 ScentSmoke 材质。程序烟雾 Shader/Material 位于 Assets/Art/Scent，运行时创建的粒子不加入世界视觉隐藏组。编辑器 SmellSetup 增量接线、SmellChecks 验证拾取与轨迹生命周期。嗅觉怪物、NPC 轨迹和暴露风险未实现，详细参数见 [SmellSystem.md](SmellSystem.md)。

## 17. 矩形边界循环

```mermaid
classDiagram
RectangularWrapArea --> BoxCollider2D : 尺寸 中心
RectangularWrapArea --> PlayerController : 指定玩家
RectangularWrapArea --> Rigidbody2D : 中心越界判断
RectangularWrapArea --> PlayerRespawn : TryRelocate PositionRevision
PlayerRespawn --> PlayerCameraFollow : 镜头同步
PlayerRespawn --> ScentTrailEmitter : 断开气味采样
```

新增 World/RectangularWrapArea 只管矩形局部坐标的双轴循环映射，不包含迷宫墙体、输入或重生规则。PlayerRespawn 新增保留速度与检查点的 TryRelocate，沿用既有传送基础设施与防重复门控；PositionRevision 让区域过滤过关与重生这种显式移动。原 LevelEnd.TryTransfer 继续更新检查点，不改变原规则。

主场景新增未启用的 RectangularWrapArea 预制体实例，BoxCollider2D 为 12×8 Trigger，Player 与 Level Flow/PlayerRespawn 引用已配置。用户摆放边界后启用；不改地图、其他角色或已有物体位置。Editor/WrapAreaSetup 提供增量菜单与预制体生成，Editor/WrapAreaChecks 验证双向映射及传送边界。详细使用见 [RectangularWrapArea.md](RectangularWrapArea.md)。

## 固定气味标记与薄雾提示（2026-10-07）

```mermaid
classDiagram
ScentMarker --> Vector2 : 点或局部路径
ScentMarkerEditor --> ScentMarker : Scene 拖点 编辑器专用
SmellPresenter --> ScentMarker : 永久气味薄雾
SmellPresenter --> ScentTrail : 玩家历史气味
SmellPresenter --> SenseController : 淡入淡出许可
SmellPresenter --> Camera : 画面范围过滤
SmellHintPresenter --> ScentMarker : 最近点和文字
SmellHintPresenter --> SenseController : 嗅觉许可
SmellHintPresenter --> Camera : 排除画面外线索
```

新增 World/ScentMarker 保存永久点/折线、颜色和文字，通过 OnEnable/OnDisable 注册，不进入玩家气味寿命列表；UI/SmellHintPresenter 独立负责最近一条淡文字，不依赖 PlayerController 或 InteractionController，不捕获输入。已有 Player/SmellPresenter 统一粒子样式与视口过滤，添加开关渐隐和最新轨迹显示格去重；世界气味记录不删除，用户轨迹寿命与容量不变。

World/Editor/ScentMarkerEditor 提供局部路径点的 Scene 编辑和 Undo。Editor/ScentMarkerSetup 增量接线：Player 新挂 SmellHintPresenter，绑定 SenseController 和 Camera；SmellPresenter 绑定同一摄像机；主场景 Scent Marker Examples 放两个可移动预制体示例。ScentPoint / ScentPath 预制体不含玩家场景引用、碰撞或触发逻辑，复制即可使用。Editor/ScentMarkerChecks 验证显隐、范围、最近提示、移动不受影响和轨迹重叠控制。规则与参数见 [ScentMarkers.md](ScentMarkers.md)。

### 玩家气味拐角表现修正（2026-10-07）

沿用上图职责与依赖，无新增运行时组件。Player/SmellPresenter 在 LateUpdate 重建玩家轨迹时使用紧凑烟团并限制方向漂移，解决长雾片沿旧方向伸出拐角的问题；永久 ScentMarker 保持原样式。ScentTrail 和 ScentTrailEmitter 不修改数据或采样规则，传送仍断线。既有场景引用和 Inspector 参数继续有效。

2026-10-08：WallContactPresenter 在 Awake 从现有玩家 WallContactProbe 缓存 SenseController，接触触发与 LateUpdate 均检查视觉；开启视觉时不激活画线并清除旧线。新增依赖 WallContactPresenter → SenseController，不新增组件或场景接线。本次按要求未运行测试。

## 暗视觉怪物（2026-10-08，已实现）

```mermaid
classDiagram
IChaseTarget <|.. VisionLink
IChaseTarget <|.. DarknessWatcher
EnemyBrain --> IChaseTarget : 可选目标来源
EnemyBrain --> ActorMotor2D : 复用追逐移动
DarknessWatcher --> BoxCollider2D : 固定矩形
DarknessWatcher --> VisionSensor : Range与忽略遮挡检测
DarknessWatcher --> Health : 致死与死亡复位
DarknessWatcherPresenter --> DarknessWatcher : 订阅激活变化
DarknessWatcherPresenter --> SoundEmitter : 切换循环音频
DarknessWatcherPresenter --> SpriteRenderer : 切换图片
VisionLink --> Renderer : 视觉显隐
SoundEmitter --> SoundField : 可选声纹颜色
SoundField --> SoundEvent : 保留颜色快照
HearingPresenter --> SoundEvent : 显示红色声纹
```

新增 AI/IChaseTarget 是两个实际目标来源的共用接口。AI/DarknessWatcher 独立处理固定区域内的激活保持、视觉/接触致死与死亡复位；AI/DarknessWatcherPresenter 独立管理两套素材，避免状态类混入音频和渲染。EnemyBrain 仍统一生成移动意图，未配置新目标来源的旧怪物不变。VisionSensor.CanSee 默认继续检查墙体，仅新怪物显式忽略遮挡。

预制体 DarknessWatcher 根对象为固定 BoxCollider2D Trigger，子对象复用既有 Rigidbody2D、ActorMotor2D、EnemyBrain、VisionLink。新怪物移除无条件 ContactAttack；通过玩家 Health.Died 自行复位，无需加入原重生列表。Editor/DarknessWatcherSetup 生成预制体并提供选中实例接线菜单，不自动改场景。参数与摆放步骤见 [DarknessWatcher.md](DarknessWatcher.md)。

### 旧版怪物自动死亡复位（2026-10-08）

PlayerRespawn.Awake 一次性收集同场景 EnemyBrain（含未启用对象），与旧 Enemies 引用去重并缓存初始位置/旋转；死亡冻结，复活恢复姿态与原启用状态。巡逻路线沿用 EnemyBrain.OnEnable 重置到第一个目标。无需逐个登记复制出的旧怪物；运行中才实例化的怪物暂不自动注册。DarknessWatcher 继续监听 Health 自行复位，PlayerRespawn 跳过它以免双重处理。依赖边界不变，无新增组件或场景修改。

## 密码门（2026-10-08，已实现）

```mermaid
classDiagram
InteractionController --> PasswordTerminal : 最近可达终端 无感官限制
InteractionController --> PasswordPanel : E 打开
PasswordPanel --> PasswordTerminal : 滚动数字 校验
PasswordPanel --> Health : 死亡关闭
PasswordPanel --> Time : 暂停并恢复游戏时间
PasswordTerminal --> Door : UnlockPermanently
Door --> MechanismSoundRelay : OpenChanged
VisionPresenter --> WorldVisualGroup : 隐藏门与终端图片
```

新增 World/PasswordTerminal 专注密码、本局输入与解锁，UI/PasswordPanel 专注四位滚动输入和暂停恢复，避免把规则、表现与交互入口合并。Player/InteractionController 统一仲裁 NPC 与终端的 E 输入，Door 新增本局永久开门状态，不改变原压力板信号和防夹。开启面板时游戏时间和音频暂停；UI 输入不依赖游戏时间；关闭/死亡/禁用时恢复进入前状态。Update 中的暗视觉致死、听觉负荷和弹幕发射显式尊重暂停。

PasswordDoor 预制体内部配置终端与门；Editor/PasswordDoorSetup 提供“添加密码门”和“接线选中密码门”，补充 Player/PasswordPanel、现有世界视觉组及声场引用。主场景摆放由用户通过菜单完成，无新增游戏场景。配置与验证见 [PasswordDoor.md](PasswordDoor.md)。

## 一次性重生点区域（2026-10-09，已实现）

```mermaid
classDiagram
RespawnPointTrigger --> PlayerRespawn : TrySetRespawnPoint
LevelEnd --> PlayerRespawn : TryTransfer
```

新增 World/RespawnPointTrigger 只负责首次有效玩家进入检测与本局触发标记；依赖 BoxCollider2D Trigger、现有 PlayerRespawn 和目标 Transform。PlayerRespawn.TrySetRespawnPoint 只更新原重生点引用，TryTransfer 也复用该入口，传送逻辑保持原流程。成功后再次进入不会覆盖其他区域后来设置的重生点；死亡/禁用再启用不清除触发标记，重新加载场景重置。没有新传送或重生系统。

用法：空对象挂 RespawnPointTrigger，勾选 BoxCollider2D.Is Trigger 并调整范围；Respawn 拖 Level Flow 的 PlayerRespawn，Destination 拖指定的新重生点。无需 Rigidbody2D（玩家已有），无需新增 Layer。进入不传送、不恢复生命、不切换感官。按用户要求，本次未运行测试或 Unity 编译。

## 双压力板触觉蓄力（2026-10-09，已实现）

```mermaid
classDiagram
DualPlateCharge --> PressurePlate : 两个输入必须同时按下
DualPlateCharge --> SenseController : 读取触觉
DualPlateCharge --> BoxCollider2D : 玩家区域重叠
DualPlateCharge --> Health : 未完成死亡清零
DualPlateCharge --> Door : 完成后永久解锁
ChargeProgressPresenter --> DualPlateCharge : 只读激活与进度
```

新增 World/DualPlateCharge 聚合两个现有压力板，负责触觉/区域条件、进度与完成状态；UI/ChargeProgressPresenter 只负责激活时的进度显示，以免规则与 UI 混合。FixedUpdate 在压力板之后、门之前执行，沿用缩放时间。PressurePlate 的门引用明确为可选，并在禁用时通知失活。场景挂载、Inspector 接线与规则见 [DualPlateCharge.md](DualPlateCharge.md)。

### 第一关池核瓦片试拼（2026-10-10）

直接迭代唯一主场景 PerceptionWatcher.unity。新增美术节点 World/Room Grid/Poolcore Level 01，含 Ceramic Floor、Shallow Water、Wall Shadow、Wall Face、Ceramic Wall Top 和少量装饰。沿用当前 0.25 Grid，源图切分后逐格铺排，未改主角/交互物尺度、原 Walls 几何或 CompositeCollider2D。

新增编辑器类 Perception.Editor.PoolcoreLevel01Builder 位于 Assets/Editor，负责导入、切分、生成无碰撞 Tile 资产、依据当前第一关 Walls 构造地面与墙面，并将新增 Renderer 追加到现有 WorldVisualGroup。此职责只在编辑期执行，不新增运行时组件。原 Walls 的 TilemapRenderer 和 World/3 旧阳光概念 SpriteRenderer 停用，物理组件保持启用。现有 WorldVisualGroup/VisionPresenter 继续按同一视觉状态控制美术显隐。

PoolcoreLevel01Validation 同属 Editor，只用于实际 Play Mode 开闭视觉、截图和原启动配置恢复核验；临时跳开场与镜头构图不保存进主场景。详细路径、使用和回退见 [PoolcoreLevel01.md](PoolcoreLevel01.md)。

```mermaid
classDiagram
PoolcoreLevel01Builder ..> Tilemap : 编辑期生成视觉层
PoolcoreLevel01Builder ..> WorldVisualGroup : 追加渲染引用
VisionPresenter --> WorldVisualGroup : 原视觉开关
WorldVisualGroup --> TilemapRenderer : forceRenderingOff
PoolcoreLevel01Validation ..> SenseController : Play Mode 验收
```


### 第一关池核伪立体修订（2026-10-10）

PoolcoreLevel01Builder 继续位于 Assets/Editor，重拼改为复用原艺术根对象与水 Tilemap，以保留 PlayerWaterSplash 引用；只重铺视觉瓦片与色阶，原墙体和碰撞严格校验。新增方向高光、池沿亮暗边及灰色墙立面。

PoolcoreRailBuilder 只在编辑期生成左下细管扶手的持久 Mesh 资产与装饰对象，并接入 WorldVisualGroup；PoolcoreDepthPreview 只负责重拼、真实 Play Mode 三处取景、视觉开关与接线校验、正式启动状态恢复。两者位于 Assets/Editor，不增加运行时组件。第一关运行时仍由原 VisionPresenter/WorldVisualGroup 控制全部美术渲染，水花继续读取同一水 Tilemap。详见 Docs/PoolcoreLevel01.md。


### 池核编辑画板（2026-10-10）

新增 Assets/Editor/PoolcorePaletteSetup，专门维护可编辑的池核 Tile Palette 资源与场景绘制目标。依赖 UnityEditor.Tilemaps、现有池核 Tile 资产和主场景美术 Tilemap。它不新增运行时类，不重拼/保存用户地图；以完整2×2地砖及8×8水纹分组摆放，菜单负责预选完整笔刷与正确图层。图层职责和手工操作见 Docs/PoolcoreLevel01.md。


### 第一关独立美术预览（2026-10-10）

按用户明确要求，新增 `Assets/Scenes/PoolcoreArtPreview.unity` 作为独立美术编辑场景；正式玩法仍使用 `PerceptionWatcher.unity`。预览复制当前第一关 `Poolcore Level 01` 美术根对象及其 Grid，保留 0.25 网格和各层变换。依赖的 Tile、Texture、Material、Mesh 独立复制到 `Assets/Art/PoolcoreArtPreview`，避免预览换图影响正式关卡。

新增编辑器类 `Perception.Editor.PoolcoreArtPreviewBuilder` 位于 `Assets/Editor`，独立负责预览复制、资产引用映射、专属画板和 SceneView 取景。它与主场景重拼工具分开，创建预览时保留已加载主场景及其未保存修改，不调用 `PoolcoreLevel01Builder.Build()`，不改写源场景。初版仅供 2D Scene 查看与换图；后续按用户要求加入独立预览玩家、碰撞与浮动物件，具体接线见本文后续章节。

专属 `WallFace`、`WallShadow` Tile 使用完整单格 Sprite，分别接到预览的 `04 Wall Face`、`03 Wall Shadow`；两层初始颜色为白色。`Perception > 池核独立预览` 提供打开、墙面、阴影、下庭和全关入口，使用独立 Tile Palette 并显式指定预览绘制目标。正式场景原有视觉感知、碰撞和水花接线继续沿用现有实现。使用说明见 [PoolcoreArtPreview.md](PoolcoreArtPreview.md)。


### 第一关独立地图编辑（2026-10-10）

新增 Assets/Editor/PoolcoreMapEditor，复用 PoolcoreArtPreview 场景和 PoolcoreArtPreviewBuilder 的专属画板。该 EditorWindow 提供美术层选择、独立碰撞墙编辑、保存和显式应用回主场景；工具本身不承担运行时玩法。应用前备份，逐格复制 Tile/颜色/矩阵/Flags，更新现有美术渲染器；保留原水面 Tilemap、墙碰撞组件及玩法引用。使用方法和边界见 Docs/PoolcoreMapEditor.md。


### 岸墙无缝色面（2026-10-10）

PoolcoreArtPreviewBuilder 增加编辑期 update-surfaces 作业：沿用当前独立地图布局，将墙顶/墙面/阴影及池沿细边改用用户新发的两张纯色纹理，保留地砖和水面原数据、各格矩阵。墙顶编辑入口改用无缝单格，地砖专属画板单独命名；无新运行时组件，正式主场景由现有地图编辑工具显式应用。修改前备份，Unity相机截图验证。


### 墙体二分与层级（2026-10-10）

### 第一关墙体分面（编辑器工具）

`PoolcoreWallStyle`（`Assets/Scripts/World/PoolcoreWallStyle.cs`）是仅数据的 `ScriptableObject`，资产为 `Assets/Art/PoolcoreArtPreview/WallStyle.asset`，保存浅顶/暗立面/投影颜色、两种立面厚度、投影偏移和透明度。没有场景挂载、运行时状态或逐帧回调。

`PoolcoreWallDepthEditor`（`Assets/Editor/PoolcoreWallDepthEditor.cs`）读取这份资产，通过独立墙体材质和 `05 Ceramic Wall Top` 的现有占格生成 `04 Wall Face`、`03 Wall Shadow`，并在保存独立地图时重算。标准横墙浅顶 0.28、暗面 0.22；薄墙保留至少 0.12 浅顶。它只处理视觉，保留地图源图层、碰撞和玩法对象。

独立地图美术根按装饰、墙体、池沿、地面与水、背景分组；Sorting Order 从后到前为背景 -1、地砖 0、水面 1、投影 2、池沿 3、浅顶 4、暗面 5、装饰 6。`PoolcoreMapEditor` 继续负责打开地图、画图和显式应用到主场景。

```mermaid
classDiagram
    class PoolcoreWallStyle {
        <<ScriptableObject>>
        +TopColor
        +FaceColor
        +ShadowColor
        +FaceDepth
        +ThinFaceDepth
        +ShadowOffset
        +ShadowOpacity
    }
    class PoolcoreWallDepthEditor {
        <<Editor only>>
    }
    class PoolcoreMapEditor {
        <<Editor only>>
    }
    PoolcoreWallDepthEditor --> PoolcoreWallStyle : 读取样式
    PoolcoreWallDepthEditor --> PoolcoreMapEditor : 配合独立地图编辑
```

使用步骤见 [第一关墙体二分与层级](PoolcoreWallDepth.md)。


### 独立地图预览玩家

`PoolcorePreviewWalker`（`Assets/Scripts/Player/PoolcorePreviewWalker.cs`）仅挂在独立 `PoolcoreArtPreview.unity` 的预览玩家上，连接已有 `PlayerInputReader`、`ActorMotor2D` 和 `PlayerCameraFollow`。它在 `Awake` 缓存组件和本次起点，在 `Start` 对齐相机并开始跟随，在 `Update` 将输入的移动意图交给移动组件，同时处理滚轮缩放和 R 回起点。物理移动仍由 `ActorMotor2D.FixedUpdate` 执行；禁用组件或失去窗口焦点时停止移动。

接线：同一预览玩家对象添加 `Rigidbody2D`（Dynamic）、用于实体碰撞的 `Collider2D`、`PlayerInputReader`、`ActorMotor2D`、`PoolcorePreviewWalker`；`_camera` 指向 `Art Preview Camera`，`_cameraFollow` 指向该相机的 `PlayerCameraFollow`。预览墙体碰撞使用独立场景的碰撞 Tilemap。预览对象不复制到主场景，不添加 `PlayerController`、生命、感官或开场组件。

该类需要独立存在，以便复用现有输入和移动规则，同时避免为了地图浏览初始化完整主角玩法。


### 水上道具的物理与水花

`Assets/Scripts/World/FloatingWaterProp.cs` 处理鸭子、救生圈的限速、水阻和水域边界。`Assets/Scripts/World/WaterPropSplash.cs` 只读取刚体位移与碰撞，生成世界空间泡沫，不修改物理状态。分别挂在独立地图原有的鸭子与救生圈上，配合 Dynamic Rigidbody2D、实心 CircleCollider2D。这样表现可被视觉系统隐藏，物理仍持续运行。

`WaterPropSplash` 的 Awake 缓存刚体，OnEnable 创建或复用最多 64 个粒子的 ParticleSystem，并在有 WorldVisualGroup 时注册 Renderer。LateUpdate 按实际位移每 0.1 单位在物件尾侧和两侧生成 3–5 片水花，碰撞生成短促水花；粒子随时间扩散淡出，超出水 Tilemap 的裁片被剔除。OnDisable 清空并退订，OnDestroy 清理运行时对象与材质。水花复用正式玩家 WaterTileSplash 图集与材质，独立地图无需感官引用。

`Assets/Editor/PoolcoreWaterPropSetup.cs` 负责编辑场景接线及备份；`PoolcoreMapEditor` 显式回写时复用正式物件，复制物理配置并将水域、刚体及 WorldVisualGroup 引用重新连接到正式场景，不复制预览玩家。

```mermaid
flowchart LR
  Motor[预览玩家 ActorMotor2D] -->|碰撞推动| Body[道具 Rigidbody2D + CircleCollider2D]
  Floating[FloatingWaterProp] -->|水阻与水域约束| Body
  Water[水 Tilemap] --> Floating
  Body -->|位移与碰撞| Splash[WaterPropSplash]
  Water --> Splash
  Assets[既有水纹裁片与材质] --> Splash
  Splash --> Particles[运行时泡沫 Renderer]
  Visuals[正式 WorldVisualGroup 可选] -->|仅控制可见性| Particles
```

`PoolcorePreviewPlayerValidation` 与 `PoolcoreWaterPropValidation` 属于编辑器验收工具，分别验证预览移动/复位和真实推动/水花/岸边限制，只操作工具自行启动的独立场景 Play，并退出回编辑模式。不作为正式玩法组件。


浮物的 Awake 缓存本对象刚体和圆碰撞，FixedUpdate 限速并按水面瓦片约束下一步运动；岸边检查使用刚体位置加圆碰撞偏移后的世界中心，考虑物件世界缩放。圈与鸭的圆碰撞按图片 alpha 可见区域配置，不把透明画布算成实体。

### 阳光庭院独立地图

地图为 `Assets/Scenes/SunlitCourtyardLevel01.unity`，资源集中在 `Assets/Art/SunlitCourtyard`。新版重铺保留已有地面/草地/树墙占格、玩家及规划点位，将地面替换为 `FloorSimple`，以独立材质降低表面纹理对比。八个敌人、视觉拾取、压力板与出口仍为视觉规划图标，不代表正式玩法已经接线。

| 类或资源 | 职责与变更 | 依赖及接线 |
| --- | --- | --- |
| `Perception.Editor.SunlitCourtyardAssets` | Editor 资产生成工具。现代 Sprite Data Provider 导入十二张原图，生成 60 个 Tile；新增 `FloorSimple` 4×4 与六种 Stone 备选。保留旧 Sprite ID、Tile 身份和原画板布局，另维护 `Sunlit Courtyard Simplified` 画板。 | `SliceCount(key)` 决定画笔尺寸，`SimplifiedPalette` 提供新画板；旧 `Tile`、`Palette`、`Material` 接口保留。Hedge 四个 Tile 为 Grid Collider，其余 56 个为 None。 |
| `Perception.Editor.SunlitCourtyardBuilder` | EditorWindow 提供打开地图、简化地砖/树墙/草地画笔、全关查看和保存功能。首次搭建读取布局数据；已有场景直接打开。保存时只从当前树墙重算派生树影，不重铺手工地面。 | 新地砖画笔使用 FloorSimple 4×4；其他画笔 2×2。树墙本层接 Static Rigidbody2D、TilemapCollider2D、CompositeCollider2D；树影偏移 `(0.04, -0.12, 0.01)`。 |
| `Perception.Editor.SunlitCourtyardSimplify` | 本次视觉迁移的独立编辑器批处理入口。备份地图，替换已有占格上的表面素材，创建/配置四份简化材质，重算碰撞并保存、截图。校验布局/点位签名及其他场景文件 Hash。 | 读取 Assets、Builder、预览组件及 Tilemap；仅允许 batch mode，避免对打开的未保存地图执行迁移。它不承担日常保存重算，也不增加玩法。 |
| `CourtyardQuiet.shader` | Shader 名为 `Perception/Sunlit Courtyard Quiet`。以原图明度细节调制统一表面色，保留纹理透明轮廓；提供 Surface Color、Texture Contrast 和 Texture Midpoint。 | URP 2D Universal2D pass。FloorQuiet 用于地砖，两草层共用 GrassQuiet，HedgeTopQuiet 用于树顶，HedgeShadeQuiet 用于硬边不透明侧影；原 PNG 不改写。 |
| `Perception.Player.SunlitCourtyardPreviewPlayer` | 独立运行时预览组件：Update 采集 WASD/方向键、滚轮与 R；FixedUpdate 驱动物理移动，镜头跟随并可复位。 | 只挂独立 Scene 的预览玩家，连接该 Scene 正交相机、Dynamic Rigidbody2D 与 CircleCollider2D；不依赖感官、生命或开场组件，不添加 HUD。 |
| `Perception.Editor.SunlitCourtyardValidation` | Editor 验收工具：检查独立预览移动、实体碰撞、镜头与复位，控制自身启动的 Play 过程。 | 针对新增 Scene 预览组件；物理预览与视觉重铺验收分别报告，不将其当作完整关卡玩法验收。 |

Grid 仍为 0.25 世界单位。FloorSimple 的 160×160 切片、PPU 640 对应单格 0.25，完整 4×4 图案为 1 世界单位；其余素材的 320×320 切片、PPU 1280 对应完整 2×2 图案 0.5 世界单位。深浅草地保留各自图层与占格，共用低对比材质以淡化宽环。六种 Stone 只作为画板备选，不自动大面积铺入场景。

职责拆分让原图、画板与材质可以独立导出，资产生成不覆盖已编辑的地图，批量迁移不混入日常保存，运行时预览不启动正式主角玩法。从后到前的显示关系仍为草地、地砖、树影、树墙、规划图标及预览玩家。

素材 ZIP 包含 `Assets/Art/SunlitCourtyard` 及 `.meta`、CourtyardQuiet Shader 和配套材质，不包含 Scene、Editor 或运行时 C# 脚本。其他 URP 2D 工程需要按图层分别配置四种简化材质；自动树影重算与预览功能仍在原工程。操作说明见 `Docs/SunlitCourtyard.md`。


### 正式第一关庭院美术与原玩法接线

- 正式入口仍为 `Assets/Scenes/PerceptionWatcher.unity`；菜单 `Perception/庭院第一关/打开正式关卡` 由 `Perception.Editor.SunlitPlayableLevel01` 提供。旧 `SunlitCourtyardLevel01.unity` 保留为美术展示，不作为正式试玩入口。正式场景继续使用原玩家、开场、感官、敌人、拾取、压力板、门、出口和碰撞组件。
- `SunlitCourtyardAssets` 负责 `Assets/Art/SunlitCourtyard` 的 13 张 PNG、76 个 Tile、2 个画板和地砖/草地使用的标准 Sprite-Unlit 材质。GrassCalm 复用原 GrassDark 像素，和 FloorSimple 均为 4×4 切片、PPU 640、完整图案 1 世界单位；其他资源维持 2×2、PPU 1280。原 PNG、Sprite/Tile 身份和画板布局保留，只有 Hedge 的 4 个 Tile 为 Grid ColliderType。
- `SunlitPlayableLevel01` 负责编辑器美术接入、完整图案画笔和正式场景入口。它在原 `World/Room Grid` 下维护 `Sunlit Courtyard Level 01`，包含草地 `00 Garden Grass`（排序 -1）、地砖 `01 Garden Floor`（0）、暗下沿 `02 Thin Hedge Shade`（2）、树冠 `03 Hedge Top`（3）四个无碰撞 Tilemap。草地与地砖沿用原 Grid；树冠与阴影两个原实例放到子 Grid `02 Shrub Wall Tiles` 下，Renderer 引用保持。`EditorSceneManager.sceneSaving` 在正式场景保存时委托 `SunlitCourtyardHedgeStyle.Rebuild(scene)`，地砖和草地不随保存重铺。
- `Perception.Editor.SunlitCourtyardHedgeStyle`（`Assets/Editor/SunlitCourtyardHedgeStyle.cs`）只负责从原 `World/Room Grid/Walls` 派生灌木视觉和材质。视觉 Grid 沿用 0.25 单位，`Rebuild` 为原 2647 个墙格各放一块树冠；按邻接选择四角、四边、中央和七种窄墙切片共 16 种 Tile，凹角保留实心中央。原墙体占格、碰撞、遮挡与玩法引用不变。阴影只铺下方没有墙的格子底边，相邻短条重叠 0.002、端点缩进 0.025；条高 0.12、墙格底下露出 0.04，Tilemap 本身 Y 偏移为 0。直接手画派生层会被下次保存重算，不再用 Tile 颜色通道编码邻接。
- 正式树冠与阴影使用 `Shrubs/Materials/ShrubUnlit.mat`（普通 URP 2D Sprite-Unlit）及原 `Shrub_Full.png` 切片。树冠保留原图色；阴影使用原图中央 64×64 纯色切片 `Shrub_ShadeSolid` 和地图 Tile `Shrub_ShadeContinuous`，Tilemap 色为 `(0.45,0.55,0.35,1)`，上端藏在树冠下形成连续窄暗底边。五张新 PNG 像素保持不变；地砖与草地继续使用 CourtyardUnlit。旧 `CourtyardHedge.shader`、`HedgeCanopy.mat`、`HedgeUnderside.mat` 和 Quiet 资源保留，但正式树冠不再使用这些旧表现材质。
- 新 Renderer 登记到原 `WorldVisualGroup`，沿用原视觉开关，不新增运行时视觉控制器或预览玩家。`SunlitPlayableValidation` 负责玩法签名比较及临时 Play 的真实拾取、视觉、压力板/门和出口验收，不承担运行时玩法；具体通过结果以验收报告为准。
- `Perception.Editor.SunlitCourtyardExteriorPonds` 清理正式场景的小黄鸭、救生圈和鱼三个装饰 GameObject 及其附属组件，并移除对应 WorldVisualGroup Renderer 引用。原水 Tilemap 实例与 PlayerWaterSplash 引用保留；庭院内部没有水格，两处小水池只在树墙外草地造景，当前共 167 格。原墙体、地面布局和完整功能保持。
- 素材 ZIP 包含原图、Tile、画板、材质及 meta，不包含 Scene、Editor 或 Runtime 代码。新灌木可用普通 Sprite-Unlit 材质直接显示，按原墙体自动选边角与保存重建依赖本工程 `SunlitCourtyardHedgeStyle.Rebuild`，单素材包不是完整关卡。使用方法见 `Docs/SunlitPlayableLevel01.md`。

```mermaid
flowchart LR
    Assets[SunlitCourtyardAssets：素材与画板] --> Editor[SunlitPlayableLevel01：编辑与保存]
    Walls[原 Walls：占格与碰撞] --> Style[SunlitCourtyardHedgeStyle.Rebuild]
    Editor -->|保存时委托| Style
    Shrubs[SunlitShrubAssets：16种树冠与1种底边Tile] --> Style
    Style --> Hedge[原格树冠与向下暴露边的连续暗条]
    Material[ShrubUnlit：原图切片] --> Hedge
    Senses[原 SenseController] --> Visuals[原 WorldVisualGroup]
    Visuals --> Art[四层庭院美术]
    Hedge --> Art
    Validation[SunlitPlayableValidation] -. 玩法验收 .-> Gameplay[原正式关卡玩法]
```

### 四角灌木素材与正式地图拼接

`Perception.Editor.SunlitShrubAssets`（`Assets/Editor/SunlitShrubAssets.cs`）独立负责 `Assets/Art/SunlitCourtyard/Shrubs`：导入五张已按朝向命名的原始 PNG，从完整图生成四角、四边、中央及七种窄墙 Sprite，并保留完整图及连续阴影使用的中央纯色切片。独立左上源图偏移 8px，因此画板与地图统一引用完整图切片；原始像素不改动。PPU 为 2560，保留四个每格 0.25 单位的普通外角 Tile，`Tiles/Map` 中另有 16 个树冠 Tile 与 1 个连续阴影 Tile，均无碰撞。普通边角为 640×640、transform 1；中央为 256×256 纯亮绿色切片、transform 2.5；窄墙切片按宽高适配 0.25 单位一格。此类还负责普通 Sprite-Unlit 材质及预览 Scene 中的独立 `Shrub Corners` 画板；导入本身不修改现有地图，实际铺图由 `SunlitCourtyardHedgeStyle` 负责。菜单 `Perception/庭院第一关/打开四角灌木画板` 只选择画板，正式树墙继续编辑原 Walls 后保存自动重建。旧庭院素材仍由 `SunlitCourtyardAssets` 管理；新灌木目录合计 5 PNG、21 Tile、1 画板。用法见 `Docs/SunlitShrubs.md`。

```mermaid
flowchart LR
    ShrubSource[5张灌木原图] --> ShrubImporter[SunlitShrubAssets：编辑器导入]
    ShrubImporter --> ShrubSprites[完整图边角、中央、窄墙与纯色Sprite]
    ShrubSprites --> ShrubTiles[4个外角Tile]
    ShrubTiles --> ShrubPalette[Shrub Corners独立画板]
    ShrubSprites --> MapTiles[16个树冠与1个连续底边Tile]
    MapTiles --> Rebuild[SunlitCourtyardHedgeStyle：正式树墙重建]
```

## 独立场景流程

2026-10-12 起，正式内容由开场、五个关卡和结局共七个 `.unity` 场景组成，统一位于 `Assets/Scenes/Game`。旧 `PerceptionWatcher.unity` 保留为迁移参考，不再作为继续堆叠所有关卡的唯一正式入口。各内容场景只持有本关对象，使不同 agent 可以分别编辑，避免同时改写同一个大型 Scene YAML。

`Perception.Flow.SceneFlowController` 是每场唯一流程入口：它按 `GameSceneCatalog` 的稳定路径加载下一场、重试、开始新游戏或返回开场。`GameSessionState` 只保存当前运行中的生命、感官解锁和感官开关，不保存关卡机关与世界对象。`SceneExit` 只把正式玩家的出口触发转换成场景加载请求；原 `LevelEnd` 与 `PlayerRespawn.TryTransfer` 保留为同一关卡内部的传送和检查点。

`Perception.Player.PlayerSceneJumpTester` 是 Player 上的开发期测试组件，依赖同场景 `SceneFlowController`，通过 Inspector 按钮或 F8/PageUp/PageDown/F9 跳到指定场景、前后场或重载当前场景。它可选保留当前生命与感官会话，且只在 Editor 或 Development Build 执行。`Perception.Editor.PlayerSceneJumpTesterSetup` 负责增量安装和引用接线；旧整合场景缺少流程控制器时，会把桥接控制器补到既有 `Level Flow`，不重建玩家与关卡内容。

```mermaid
flowchart LR
    Opening[Opening] --> L1[Level 01]
    L1 --> L2[Level 02]
    L2 --> L3[Level 03]
    L3 --> L4[Level 04]
    L4 --> L5[Level 05]
    L5 --> Ending[Ending]
    Exit[SceneExit] --> Flow[SceneFlowController]
    Flow --> Session[GameSessionState]
    Flow -->|LoadSceneAsync Single| Next[下一内容场景]
    Session --> Senses[SenseController]
    Session --> Health[Health]
```

场景骨架由 `Perception.Editor.SceneStructureSetup` 增量创建：只补缺失文件，不覆盖已有 agent 内容，并把七个正式场景排到 Build Settings 前七项。`SceneFlowChecks` 验证路由、会话状态以及每场唯一流程控制器。完整接线与协作边界见 [SceneFlow.md](SceneFlow.md)。

### 按关卡批量管理瓦片材质（2026-10-12）

`Perception.World.LevelTilemapStyleRegistry`（`Assets/Scripts/World/LevelTilemapStyleRegistry.cs`）是场景配置组件，保存人工定义的关卡组、组/图层管理开关、明确的 TilemapRenderer 引用与各层独立材质。它没有逐帧逻辑，不接管感官、显隐、颜色、排序或碰撞。需要独立存在，是因为多个关卡仍共用 `PerceptionWatcher.unity`，仅按 Scene 或名字不能安全决定哪些 Tilemap 属于哪一关。

`Perception.Editor.LevelTilemapStyleWindow`（`Assets/Editor/LevelTilemapStyleWindow.cs`）提供 `Perception/关卡瓦片/Shader 与材质管理` 面板。它按明确分组复制独立材质，支持 Lit/Unlit、任意 Shader/材质模板、逐层选择、Undo 及原材质恢复。专用资产保存于 `Assets/Art/LevelTilemapStyles`，不原地修改共享模板。未分组清单和“加入所选容器”帮助用户继续登记其他关卡；工具不自动把共用 Walls(1)/Floor 猜成独立关卡。

`SunlitCourtyardHedgeStyle.Rebuild` 在完成树冠生成后调用 `LevelTilemapStyleWindow.ReapplyScene(scene)`，由 registry 恢复已配置的材质，防止保存地图时生成器覆盖 Lit 外观。`LevelTilemapStyleValidation` 为纯 Editor 临时场景验证器，检查跨组隔离、共享源保护、撤销/重做及重应用，不承担运行时逻辑。使用方法见 [LevelTilemapStyles.md](LevelTilemapStyles.md)。

```mermaid
flowchart LR
    Window[LevelTilemapStyleWindow 编辑器面板] --> Registry[LevelTilemapStyleRegistry 场景配置]
    Window --> Materials[每图层独立材质资产]
    Registry --> Maps[明确登记的 TilemapRenderer]
    Rebuild[SunlitCourtyardHedgeStyle 保存重建] --> Reapply[ReapplyScene]
    Reapply --> Registry
    Materials --> Maps
```


### 第一关 URP 阳光与人工树影替换（2026-10-12）

本节替代上文正式第一关使用 Unlit 与连续窄暗条的旧表现说明。正式 `PerceptionWatcher.unity` 的地图占格及原玩法接线保留，树冠仍使用原灌木切片；`02 Thin Hedge Shade` 清空并停用 Renderer，保存重建检测到 `CourtyardSunlight` 后不再生成这层人工阴影。

`Perception.World.CourtyardSunlight`（`Assets/Scripts/World/CourtyardSunlight.cs`）挂在 `World/Room Grid/Sunlit Courtyard Level 01/04 URP Sunlight`，显式连接玩家 `SenseController`、主相机、34 个局部 Light2D（环境底光 1、暖阳 3、叶形光斑 30）和 Bloom Volume。Awake 缓存光斑初始位置/强度，OnEnable 订阅视觉变更，LateUpdate 轻微摆动并按主相机位置控制后处理，OnDisable 退订并复位。没有全场景 Global Light2D；世界渲染仍由原 `WorldVisualGroup` 控制，关视觉同时关闭灯与 Volume 权重，离开第一关只取消该主题后处理。

`Perception.Editor.SunlitUrpSetup`（`Assets/Editor/SunlitUrpSetup.cs`）在编辑期维护上述灯、Volume Profile、主相机后处理和第一关 Lit 材质接线，并在应用前备份、对比原地面/墙体及物理组件签名。运行时表现独立于编辑器接入，以免地图编辑工具承担感官生命周期。材质使用 `LevelTilemapStyleRegistry` 的第一关组，各图层是独立资产；原碰撞墙和其余未分组层不自动改材质。后处理配置位于 `Assets/Art/SunlitCourtyard/Lighting/SunlightVolume.asset`，用法见 [CourtyardSunlight.md](CourtyardSunlight.md)。

`CourtyardQuietLit.shader`（Shader 名 `Perception/Sunlit Courtyard Quiet Lit`）派生自项目安装的 URP 14 官方 Sprite-Lit-Default：保留 Universal2D、NormalsRendering、UniversalForward 三个 Pass 以及原 Light2D/遮罩/法线计算，只在原图 albedo RGB 输入处加入统一底色与少量明度细节，保留原 alpha，不修改 PNG。正式地砖参数为 BaseColor `(0.851,0.843,0.745)`、DetailStrength `0.12`、DetailCenter `0.5`；草地为 `(0.46,0.58,0.32)`、`0.04`、`0.24`，BaseMix 均为 `1`。树冠和外池继续使用官方 Sprite-Lit。两种 Lit 均由同一个关卡材质配置管理；面板的官方 Lit 预设与 Quiet Lit 是明确可切换的不同外观。

```mermaid
flowchart LR
    Setup[SunlitUrpSetup 编辑器接入] --> Sun[CourtyardSunlight]
    Setup --> Styles[地砖草地 Quiet Lit 树冠外池官方 Lit]
    Senses[玩家 SenseController] --> Sun
    Camera[Main Camera 位置] --> Sun
    Sun --> Lights[第一关局部 Light2D]
    Sun --> Volume[第一关范围内 Bloom 与调色]
    Styles --> Tilemaps[地砖 草地 树冠 外池]
    Lights --> Tilemaps
    Senses --> Visuals[原 WorldVisualGroup]
    Visuals --> Tilemaps
```

### 死亡提示后的首次睁眼（2026-10-12）

`Perception.UI.RespawnEyeOpening`（`Assets/Scripts/UI/RespawnEyeOpening.cs`）独立承担死亡后首次睁眼的表现时序，挂在根节点 `Respawn Eye Opening`，引用玩家 Health/SenseController、场景独立节点上的 PlayerRespawn、现有 DeathTextRelay/ScreenTextPresenter、全屏 Eye Overlay Image 与用户原 `Assets/Art.v4/Eye/open/Eye_Open.anim`。每次死亡设置一次待播放状态，原重生继续进行；首次开启视觉请求若早于金字打字/停留/淡出结束则记住请求，金字完整淡出后才允许开启视觉并播放原动画一次。未请求睁眼不会自动开启视觉，普通开关不重播，新死亡作废上次请求与动画。

现有 `ScreenTextPresenter` 新增字幕序号与 `MessageEnded(id, completed)`，自然完成在完整淡出后发送；显式清除也通知，避免等待挂起。`DeathTextRelay` 通过 `DeathHintRequested(id)` 把本次死亡文案与对应字幕关联。`SenseController.EnableRequested` 是感官由关闭到开启前的许可事件；该组件仅延迟本次死亡后的首次视觉开启，不额外解锁感官，不绕开原 PlayerController、重生或开场限制。

原片段绑定 SpriteRenderer.m_Sprite，`RespawnEyeOpeningSetup` 在编辑期使用 `AnimationUtility.GetObjectReferenceCurveBindings/GetObjectReferenceCurve` 直接读取原片段的 26 个 Sprite 引用与原始关键帧时间，序列化到组件的 `_frameSprites` 和 `_frameTimes`。运行时依播放时间选择对应原 Sprite，交给 Screen Space Overlay Image；不再调用 SampleAnimation，也不创建隐藏 SpriteRenderer。原 12 fps、约 2.167 秒片段只播放一遍，不重绘、不修改原动画，不依赖原片段的循环标记；首帧先呈现，再允许视觉打开。Image 不接收射线，不改变世界时间/移动，主动闭眼可收起；暂停时隐藏覆盖层并保留播放进度，让出菜单。组件禁用会退订并收起覆盖层，不进入 WorldVisualGroup。

`Perception.Editor.RespawnEyeOpeningSetup` 负责编辑期可重复接线；`RespawnEyeOpeningChecks` 仅在临时 Play 中驱动真实死亡、重生、字幕、视觉入口进行验收，测试临时解锁/文案不保存。职责保持在字幕关联、感官许可与动画表现之间，不把重生或 AI 合并进表现组件。流程和接线详见 [RespawnEyeOpening.md](RespawnEyeOpening.md)。

```mermaid
sequenceDiagram
    participant H as Health/原重生
    participant D as DeathTextRelay
    participant T as ScreenTextPresenter
    participant E as RespawnEyeOpening
    participant S as SenseController
    H->>D: 死亡
    D->>T: 提交死亡金字
    D->>E: DeathHintRequested(id)
    H->>H: 按原流程重生
    S->>E: 首次 EnableRequested(Vision)
    E-->>S: 金字未结束则暂缓并记住请求
    T->>E: MessageEnded(id) 完整淡出
    E->>S: 重新请求开启视觉
    E->>E: 呈现原动画首帧并只播放一遍
    E-->>S: 允许原视觉状态开启
```

## UI 字体依赖（2026-10-12）

运行时新增 `Perception.UI.EmergenceUIFont` 静态缓存，加载嵌入的 `Resources/UI/SmileySans-Oblique`，仅供既有 IMGUI 的 GUIStyle.Font 使用；不新增场景对象、生命周期订阅或玩法入口。UGUI/TMP 在场景中显式引用统一动态 SDF，默认 TMP Settings 同步。图片标题与按钮文字也使用相同原生斜体，原图标和花边保留。编辑器 `EmergenceFontSetup` 负责字体生成/字段报告，`EmergenceFontChecks` 验证字体与当前文案；均不进入发布运行时。


## 第一关256平涂美术（2026-10-12）

已实现：`CartoonCourtyardAssets`（Editor）导入256图片、Sprite、静态/动画Tile和画板；`CartoonCourtyardApply`（Editor）备份场景、比较玩法签名、重铺原Tilemap并登记新Renderer。新工具仅监听独立第一关场景保存，在新风格标记存在时重建，保留原Walls碰撞占格。`CartoonAnimatedTile`只提供四帧4fps动画数据；`CartoonCourtyardMechanismVisual`在LateUpdate只读原Door、PressurePlate、SensePickup状态，控制新表现并临时隐藏原Renderer，不改原玩法组件字段。

```mermaid
classDiagram
    class CartoonCourtyardAssets
    class CartoonCourtyardApply
    class CartoonAnimatedTile
    class CartoonCourtyardMechanismVisual
    CartoonCourtyardApply --> CartoonCourtyardAssets : 导入美术
    CartoonCourtyardAssets --> CartoonAnimatedTile : 创建动画资源
    CartoonLevel01Migration --> CartoonCourtyardApply : 独立第一关迁移后接入
    CartoonLevel01Migration --> SceneFlowController : 配置正式第一关
    CartoonLevel01Migration --> SceneExit : 复用出口Collider
    LevelFlow --> OpeningSequenceController : 第一关原演出与交接
    LevelFlow --> PlayerController : 交接后启用输入
    LevelFlow --> PlayerCameraFollow : 接管帧BeginFollowing
    CartoonCourtyardApply --> WorldVisualGroup : 登记Renderer
    CartoonCourtyardApply --> CartoonLevel01Validation : 独立第一关玩法签名校验
    CartoonCourtyardMechanismVisual --> Door : 只读IsOpen
    CartoonCourtyardMechanismVisual --> PressurePlate : 只读IsPressed
    CartoonCourtyardMechanismVisual --> SensePickup : 只读activeInHierarchy
    CartoonCourtyardMechanismVisual --> WorldVisualGroup : 读取视觉可见性
```

正式接线均位于`World/Room Grid/Sunlit Courtyard Level 01/Cartoon 20261012 Active`及原四个美术Tilemap；旧水Tilemap实例保留。新增装饰无Collider，机关桥不接触Door信号、ActorOverlapArea、重生或出口流程。角色安装属于独立呈现模块，详见其安装文档。

第一关晶体沿用“必要拾取标记无视觉可见”的既定规则，只替换原菱形的外观。该桥显式引用的晶体不登记普通WorldVisualGroup列表；其余新世界美术都登记。原玩法验证保留普通世界显隐断言，并增加晶体收集前后可见性断言。`CartoonCourtyardAnimationValidation`仅为Editor验收工具，在临时Play验证实际动画帧推进后退出，不添加到场景。

同日URP阳光/材质管理接入继续有效：卡通重建保留已有材质，检测CourtyardSunlight后维持旧Shade清空/关闭，末尾重应用LevelTilemapStyleRegistry明确配置；不重置其他关卡或照明参数。

独立第一关首次迁移到 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity` 时，`CartoonLevel01Migration` 只读取旧五关整合场景，完整备份磁盘与当前未保存编辑状态后复制到已确认的目标空骨架。该次保留 World 根路径，删除其它关实体、旧 LevelFlow 与开场专用内容，保留同物体 PlayerRespawn 与首检查点，并以 `CourtyardLevelBootstrap` 直接启用世界/玩家和镜头跟随。按用户后续要求，原演出现已在第一关就地接回、该 bootstrap 禁用，详见本文顶部恢复说明。`SceneFlowController` 继续负责跨场景生命/感官移交，出口保留原BoxCollider与SceneExit；本次演出恢复不改Build Settings或其它正式关卡。


### 庭院美术接入复用已有角色

`Assets/Editor/CourtyardCharacterInstaller.cs` 是庭院接入工具的角色校验桥，复用已接线的 `PlayerAppearance.CharacterRenderer`、`FourDirectionAnimator` 和 `PlayerOutlined.controller`。`Install(scene)` 只验证引用、16个原始切片与四方向动画，不写入角色设置；PPU、Sprite Scale、Offset、根 Transform、碰撞、刚体、帧率和控制器保持当前配置。

`CreateEditorPreview` 在已有角色 Renderer 可见时直接返回 null；仅当原图关闭时创建同姿态、同材质、同排序的 `HideAndDontSave` 截图代理，由调用者在 finally 中销毁。角色运行时职责仍由现有 [CharacterAnimation.md](CharacterAnimation.md) 描述，本次不新增第二套角色动画组件或改写 `PlayerAppearance`。


### 第一关长条阳光与上层薄雾（2026-10-12）

本节补充新的照明表现，并替代旧庭院中“34 个局部灯与叶形光斑组正在使用”的描述。当前试玩入口与调光载体为正式独立第一关 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`：并行迁移已带入 World、玩家、庭院地图、本组完整灯光引用及降低过曝后的配置。`Assets/Scenes/PerceptionWatcher.unity` 保留相同调光，作为旧整合场景与迁移参考。独立第一关专项 Play 验收已通过；本次照明没有重拼其他关卡。

`Perception.World.CourtyardSunShafts` 位于 `Assets/Scripts/World/CourtyardSunShafts.cs`，挂在 `World/Room Grid/Sunlit Courtyard Level 01/90 Top Sun Shafts`。它用同一组世界坐标原点、方向、宽度、间距与关卡范围，驱动有界环境补光、平行 Freeform Light2D 和世界 Mesh 上的薄雾。旧 `04 URP Sunlight` 组停用。13 个光带槽位按关卡矩形裁剪，空多边形的光强保持零；默认范围内约 9 条有效光带，镜头可见数量另随位置变化。

地砖与草地保留 `Perception/Sunlit Courtyard Quiet Lit`，树冠保留当前场景已配置的灌木图形。人物使用独立 `PlayerSunlit.mat`（URP 2D Sprite-Lit-Default）接收真正 Light2D；组件在 LateUpdate 根据人物是否处于庭院范围切换到专用 Lit 或恢复原材质，避免影响尚未配置该组灯的其他关卡。组件只替换表现，不修改人物尺寸、动画、生命、移动、碰撞或感官规则。

`CourtyardShaftFog.shader` 位于 `Assets/Art/SunlitCourtyard/Shaders/CourtyardShaftFog.shader`，以预乘透明方式绘制世界坐标长光束和缓慢流动的薄雾，不依赖贴图，也不是后处理。雾层 Renderer 与人物同 Sorting Layer，排序 30000，高于当前人物的 12；Overlay HUD 在世界渲染之上。光带中心轴与 Light2D 共用参数，雾只改变局部浓淡，不改变条带位置。材质参数通过 MaterialPropertyBlock 写入，范围边缘向内柔和退隐。

组件显式引用 `SenseController`、`WorldVisualGroup`、主相机、灯数组、雾 Renderer、Volume、人物 SpriteRenderer 和两份人物材质。OnEnable 在运行时订阅感官变化并注册雾 Renderer，只标记参数待刷新，由下一次 Update 应用；OnValidate 同样只标记配置变化，Update 按需更新灯形状与雾参数，并刷新后处理权重；感官事件同步灯和雾的显隐；LateUpdate 处理人物进出关卡范围的材质；OnDisable 退订、解除注册，运行时将本组灯强度归零、收起表现并恢复人物原材质。灯光显隐通过 `Light2D.intensity` 归零与恢复完成，不切换其 `enabled`，以避免 ExecuteAlways 启停与 URP 灯光注册生命周期重入；无有效多边形的光槽始终为零强度。它不直接开启视觉，不控制暂停或死亡。Volume 依据摄像机位置与视觉状态调整权重，人物材质则依据人物位置。

`Perception.Editor.CourtyardBeamSetup` 位于 `Assets/Editor/CourtyardBeamSetup.cs`，只在编辑期备份和接线灯、雾网格、人物材质及 Volume，并比较原物理组件、Tilemap 与位置签名。`Perception.Editor.CourtyardBeamVerification` 位于 `Assets/Editor/CourtyardBeamVerification.cs`，负责临时 Play 中的受光对照、显隐与区域切换验收，退出时确认磁盘场景 Hash 不变。两者独立于运行时组件，防止安装、保存和测试状态进入正常玩法。

```mermaid
flowchart LR
    Setup[CourtyardBeamSetup 编辑器接线] --> Shafts[CourtyardSunShafts]
    Senses[SenseController] -->|只读视觉状态| Shafts
    Shafts -->|注册雾层| Group[WorldVisualGroup]
    Shafts -->|裁剪与强度| Lights[环境与平行 Light2D]
    Shafts -->|世界参数| Fog[CourtyardShaftFog 世界雾层]
    Shafts -->|区域内 Lit 区外原材质| Actor[人物 SpriteRenderer]
    Camera[主相机位置] --> Shafts
    Shafts -->|视觉与区域权重| Volume[Bloom Volume]
    Checks[CourtyardBeamVerification 临时 Play] -.验证.-> Shafts
```

调整后的配置为环境光 0.54、阳光 0.30、空气光束透明度 0.05、薄雾 0.005、雾光色 `(1, 0.94, 0.82)`、Bloom 强度 0.03/阈值 1.1，独立第一关已带入这些值。它保留长条明暗关系，同时降低高光叠加。独立第一关真实 Play 已验证无雾地砖/人物受光、人物跨界恢复原材质、相机出界关闭 Volume、视觉显隐同步及退出后场景 Hash 不变。地砖无雾对照平均明度增量为 0.0641，人物为 0.1747；详细配置和测试边界见 [CourtyardSunShafts.md](CourtyardSunShafts.md)。



## 音频需求表补齐（2026-10-12）

已实现：NpcDialogueAudioFeedback 在 Assets/Scripts/Audio 只读 InteractionController 的真实交流者/句子，显式角色音色绑定，与原 SingingNpc 歌声解耦；HearingRiskAudioFeedback 只读 HearingNoiseLoad/Health，临界每负荷周期一次、自然归零恢复，听觉关闭保留周期去重；PasswordAudioFeedback 订阅原 PasswordPanel 的三种表现事件，保持密码与暂停规则不变。

GameplayAudioDirector 新增真实 HUD 用户开合、ScreenTextPresenter 字符通知、Title Overlay 显隐及 Ending 候选自动播放配置。死亡整句音默认一次，逐字死亡音默认关闭。MusicManager 只对明确的标题请求允许忽略 Listener 暂停，编辑期缓存不完整时 OnValidate 安全。普通世界声音仍走原空间听觉链，混音不改变玩法强度。

AudioCueTrigger 是单个候选的 Play/Stop 入口，不包含计时或新玩法；每场 Audio Manager/Requirement Cues 预挂29项，等待真实语义、空间位置或事件。新雪地/地下/星夜环境与预警5条素材在音效库，音乐和音效库分别18/89项，后续换Clip保留Id。完整37项状态见 Docs/AudioRequirementStatus.md。

```mermaid
classDiagram
    NpcDialogueAudioFeedback --> InteractionController : 只读交流
    NpcDialogueAudioFeedback --> SfxManager : 显式音色
    HearingRiskAudioFeedback --> HearingNoiseLoad : 只读负荷
    HearingRiskAudioFeedback --> Health : 重生清理
    HearingRiskAudioFeedback --> SfxManager : 临界和恢复
    PasswordAudioFeedback --> PasswordPanel : 表现事件
    PasswordAudioFeedback --> GameplayAudioDirector : 听觉许可
    PasswordAudioFeedback --> SfxManager : 暂停UI音
    GameplayAudioDirector --> EmergenceHudView : 用户开合事件
    GameplayAudioDirector --> ScreenTextPresenter : 真实字符事件
    AudioCueTrigger --> SoundEmitter : 可选空间源
    AudioCueTrigger --> SfxManager : 可选非定位音
```

第一关已迁入真实内容；另六个正式场景仍待关卡内容。谎言/广播配音语义、攻击预演、敲管时序、里世界转场、天气和结局分支属于待玩法/待内容，预挂不等同自动完成。第三关按用户后来确定的地下雪地配置环境，保留旧Scene ID与曲名兼容；首两关v3默认事件短句不改成全程旋律循环。


## 2026-10-12 原素材重绘 v2 与墙角修正

本轮按用户原有六种方砖、两种菱形地砖、草地、树墙直接重绘。交付 PNG 单张 256×256；草地、树叶及沿用水面保持四帧，Unity 为 4fps。正式场景为 Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity，原玩家尺度、感官、音频、阳光参数和碰撞保留。

新增编辑器纯计算类 CartoonHedgeTopology（Assets/Editor）读取八邻接，规范化为47种墙形；CartoonCourtyardAssets 校验188张绿篱帧后创建动画Tile；CartoonCourtyardApply 只按原2647墙格选择外观。原规则遗漏的57格、59个内凹象限得到明确的角块选择。六种 OriginalBrick_01～06 已加入现有画板。旧版16种资源保留供回退，部分新资源缺失会在清空地图前报错。

新美术层 01b Ground Under Hedge Edges 不含 Collider。仅为周围8格都属于墙或原地砖、且至少邻一格地砖的1044个内部墙格补底，避免透明叶缘露出直角草地格；10个朝向外部草地/空区的混合格不补。原 Floor 4114格、Grass 17888格和原 Walls 均不改。补底沿用Floor网格、材质、排序，登记 WorldVisualGroup，关闭视觉时一起隐藏。

Level Flow/respawn 仅关闭其纯调试 SpriteRenderer.enabled，保留GO、子检查点、重生和音频引用；该单项变化单独记录，并临时恢复后与原完整签名比较，不放宽验证器。原 Walls Renderer 已关闭，不禁用草地或碰撞对象。

接线：CartoonCourtyardApply → CartoonHedgeTopology（选图）；CartoonCourtyardAssets → CartoonAnimatedTile（四帧）；补底 TilemapRenderer → 原 Floor 材质与 WorldVisualGroup。没有新增运行时感官或流程组件。

素材包、采用的 image_gen 提示词、角块检查和Unity现场截图位于桌面5人聚光灯/output/第一关_原素材重绘_v2_20261012。Unity编辑态截图与Play实际光照可能不同，以“运行态”截图核对画面。纹理仍保留原树墙的对称重复特点；未声称完成独立构建或全流程通关验证。

## 手机/电脑 HUD 布局切换（2026-10-12）

五个正式关卡复用各自已有 Canvas、四个 SenseToggleButton 和交互键；电脑左右抽屉与手机右侧扇区共享原槽位，暂停新增 UI 电脑/手机选择。没有第二套感官状态或新的移动输入。相机仅恢复旧底色 RGB(0.10,0.135,0.145)，地图、灯光、后处理、开场和结局均保持现状。

```mermaid
classDiagram
    EmergenceHudView --> EmergenceUILayout : 已决定的显隐与左右展开状态
    EmergenceUILayout --> SenseController : 只读解锁与启用状态
    EmergenceUILayout --> SenseToggleButton : 重排原槽位
    EmergenceUILayout --> PlayerPrefs : 仅UI布局偏好
    EmergenceDrawerHandle --> EmergenceHudView : 一次真实点击或拖动提交
    EmergenceDrawerHandle --> EmergenceUILayout : 拖动视觉预览
    EmergencePauseMenu --> EmergenceUILayout : 选项按钮只切布局
    GameplayAudioDirector --> EmergenceHudView : 原用户开合事件
    EmergenceUILayoutSetup ..> EmergenceUILayout : Editor增量接线
    EmergenceUILayoutChecks ..> EmergenceUILayout : 隔离Play验收
```

EmergenceUILayout 位于 Assets/Scripts/UI，与 EmergenceHudView 挂同一 Canvas。Awake/懒初始化缓存原手机 Rect 和层级；模式切换只重排同一组 Slot；Update 使用 unscaledDeltaTime 驱动滑动/淡入/轻回弹，收起立即禁用对应 CanvasGroup 点击；OnDisable 恢复手机几何和显示。偏好键 Emergence.UI.Layout 跨场景保留。左右把手上的 EmergenceDrawerHandle 适配原生 UGUI 点击及横拖，开始拖动取消 click 资格，结束只向 HUD 提交一次。

HUD 继续拥有总展开、左右展开和 NPC 自动收起状态；生命、原交互、暂停所有权及感官规则保持原组件职责。右下提示只显示已解锁感官，图案同步真实开关，键位仍为 1视觉/2听觉/3触觉/4嗅觉；不新增精神能力。音频编辑器接线工具识别专用把手并排除通用点击反馈，避免与原 HUD 开合事件双响。

Inspector 显式连接本场 HUD/Senses、原四槽、手机容器及把手、左右 Body/CanvasGroup/Handle、键位图案和交互 Rect。当前五关已接好；后续单关增量接线使用 Perception/UI/为当前正式关卡接入双端布局，不能用旧整合场景覆盖地图。详细字段、验证和平台边界见 EmergenceUILayout.md 与 EmergenceUILayout-Validation.md。

### 旧入口 UI 兼容与只读诊断（2026-10-12）

五个正式关卡接线之外，PerceptionWatcher 仅兼容同一套 UI，修正仍从旧入口运行时缺少暂停布局选项的问题。没有新增运行时类型或第二套感官状态；现有 EmergenceUILayout/HudView/DrawerHandle 仍承担原职责。地图参考用途与五关独立开发边界不变。

Editor-only 的 EmergenceUILayoutLiveInspect 位于 Assets/Scripts/UI/Editor，通过 InitializeOnLoad 注册0.5秒一次的精确本地请求检查，或手动菜单采集当前已加载UI；只读取层级、渲染活性、Rect和持久监听，输出本地JSON，不管理场景或输入。它独立于运行时组件，避免诊断代码进入正常游戏。EmergenceUILayoutSetup 新增明确Legacy入口，默认五关安装范围不变；EmergenceUILayoutChecks.RunLegacyBatch 复用专项验证且不保存开场跳过夹具。详见 EmergenceUILayout.md 的旧入口修正。

### 第四关雨幕表现接入（2026-10-12）

`Level04PetalDrift` 位于 `Assets/Scripts/Level04`，是第四关专有的无伤花瓣表现组件。它在 Update 中按游戏时间生成和移动最多48片图片，创建与销毁时调用 WorldVisualGroup.Register/Unregister；闭眼隐藏图像、暂停停止运动，没有 Collider 或伤害依赖。独立于 AmbientProjectile，避免装饰误入实体伤害规则。

```mermaid
classDiagram
    Level04PetalDrift --> WorldVisualGroup : 注册与移除花瓣Renderer
    AmbientProjectileEmitter --> AmbientProjectile : 雨雪专属Prefab
    AmbientProjectile --> TouchDamageReceiver : 沿用原触觉伤害
    PushableBox --> WorldVisualGroup : 原箱子显隐
    SensePickup --> SenseController : 触觉解锁
```

场景 `40_Level04_Ocean` 新增两层美术Tilemap和沿原16园圃边界摆放的分节绿篱花箱；原9350墙格和CompositeCollider2D不变，只关闭旧墙TilemapRenderer。雨/雪分别复用公共发射器与扫掠弹丸，实例配置保存在本关独立Prefab中；无伤花瓣不使用弹丸。原玩家/动画/UI/气味/出口没有变更。天气位置通过真实 Tilemap.CellToWorld 计算，包含World父节点偏移。具体层级、Inspector参数、出生点与验证边界见 [Level04RainIntegration.txt](Level04RainIntegration.txt)。

编辑器工具 `Level04RainIntegration` 负责一次性导入、接线、备份与原Collider/墙格保护；不进入运行时。此次在独立副本完成实际Play检查后，仅将第四关和其专有资源回写；正式窗口仍交给用户及其他任务，未进行发布构建或完整解谜通关验收。
## 灌木瓦片独立预览（2026-10-12）

新增 Editor-only 的 BushLevel01PreviewBuilder（Assets/Editor），依赖 CartoonHedgeTopology 选47形灌木 Tile，依赖 SunlitCourtyardAssets 复用用户原包地砖/草地；只创建并修改 Assets/Scenes/Previews/Level01_BushTilesPreview.unity，不增加运行时组件或改动正式第一关。场景接线、静态帧限制、占格与截图验收见 Docs/BushLevel01Preview.md。

