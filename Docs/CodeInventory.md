# 当前代码文件索引

`Assets/Tests/Editor/MechanismVisualOrganizer.cs`：前两关机关内部美术迁移、Prefab 模板导出、选中实例声场与存档接线，以及隔离模板的变换/状态检查；不参与运行时。使用见 [MechanismEditing.md](MechanismEditing.md)。

`Assets/Tests/Editor/LevelTilePaletteBuilder.cs`：从在用瓦片只读生成各关调色板；复用原 Tile 和动画，在 Prefab 隔离场景中编辑，不修改游戏地图，不覆盖已有调色板。参见 [LevelPalettes.md](LevelPalettes.md)。

层级整理新增的编辑器工具不计入下面 122 个 Scripts 文件：`Assets/Tests/Editor/SceneHierarchyOrganizer.cs` 负责一次性整理与不变量验证，`SceneConfigurationWindow.cs` 负责原组件配置导航。实际使用见 [SceneHierarchy.md](SceneHierarchy.md)。

`Assets/Tests/Editor/TilemapLayerOrganizer.cs` 负责瓦片画布命名、旧层引用检查与清理，保留碰撞和在用地图；只在编辑器执行，无运行时组件，使用见 [TilemapRoom.md](TilemapRoom.md)。

更新：2026-10-12。按本地 `Assets/Scripts` 的 122 个 C# 文件整理；类型包含嵌套配置与数据结构，不能把每个类型都当作挂载组件。表中生命周期为文件直接声明的方法，不包含继承或事件回调。职责摘要来自类注释；实际依赖以 [当前类图](CurrentArchitecture.md) 为准，问题与建议见 [项目审查](ProjectAudit-2026-10-12.md)。

## AI

6 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [ContactAttack.cs](../Assets/Scripts/AI/ContactAttack.cs)<br>ContactAttack | 实体接触攻击；暂不依赖触觉或追逐状态，是否接受伤害由 Health 决定。 |  |
| [DarknessWatcher.cs](../Assets/Scripts/AI/DarknessWatcher.cs)<br>DarknessWatcher | 矩形内无视觉时唤醒，离区才失活；提供目标和伤害规则，不执行移动或播放声音。 | Awake, OnDisable, OnEnable, Update |
| [DarknessWatcherPresenter.cs](../Assets/Scripts/AI/DarknessWatcherPresenter.cs)<br>DarknessWatcherPresenter | 只负责激活前后的图片和循环音频；可见性仍由 VisionLink 管理。 | Awake, LateUpdate, OnDisable, OnEnable |
| [EnemyBrain.cs](../Assets/Scripts/AI/EnemyBrain.cs)<br>EnemyBrain, State | 视觉联系优先追逐；失联后执行可选巡逻，否则待机，不记忆隐藏的玩家位置。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [IChaseTarget.cs](../Assets/Scripts/AI/IChaseTarget.cs)<br>IChaseTarget | 只提供当前追逐目标，移动与停止距离由 EnemyBrain 统一处理。 |  |
| [PatrolRoute.cs](../Assets/Scripts/AI/PatrolRoute.cs)<br>PatrolRoute | 只管理往返巡逻点及进度，不读取玩家、不直接驱动物理移动。 |  |

## Audio

12 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [AudioCue.cs](../Assets/Scripts/Audio/AudioCue.cs)<br>AudioCue | 资产身份与播放参数；音乐和音效分别由自己的库持有。 |  |
| [AudioCuePlayback.cs](../Assets/Scripts/Audio/AudioCuePlayback.cs)<br>AudioCuePlayback | 只处理素材片段，不读取感官、角色或关卡状态。 |  |
| [GameplayAudioDirector.cs](../Assets/Scripts/Audio/GameplayAudioDirector.cs)<br>GameplayAudioDirector, RoomMusicBinding | 只将已发生的玩法状态翻译为声音请求，不修改生命、感官或关卡流程。 | LateUpdate, OnDisable, OnEnable |
| [HearingRiskAudioFeedback.cs](../Assets/Scripts/Audio/HearingRiskAudioFeedback.cs)<br>HearingRiskAudioFeedback | 听觉危险的表现观察者；关闭听觉不清除风险提示的本次暴露记录。 | LateUpdate, OnDisable, OnEnable |
| [MusicLibrary.cs](../Assets/Scripts/Audio/MusicLibrary.cs)<br>MusicLibrary | 职责见源码与当前架构对应章节。 |  |
| [MusicManager.cs](../Assets/Scripts/Audio/MusicManager.cs)<br>MusicManager | 两个明确接线的音乐声部。调用者决定场景与感官规则，本组件只负责播放。 | Awake, OnDisable, Update |
| [NpcDialogueAudioFeedback.cs](../Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs)<br>NpcDialogueAudioFeedback, NpcAudioBinding | 只观察交流者和真实整句文本；音色归属由显式 NPC 引用配置，不推断台词真假。 | LateUpdate, OnDisable |
| [PasswordAudioFeedback.cs](../Assets/Scripts/Audio/PasswordAudioFeedback.cs)<br>PasswordAudioFeedback | 本地 UGUI 密码面板的音频适配；所有规则和暂停仍由原面板持有。 | OnDisable, OnEnable |
| [SfxLibrary.cs](../Assets/Scripts/Audio/SfxLibrary.cs)<br>SfxLibrary | 职责见源码与当前架构对应章节。 |  |
| [SfxManager.cs](../Assets/Scripts/Audio/SfxManager.cs)<br>SfxManager, Voice, PlaybackKey | 短音与 owner 循环的有界声部池，不掌管游戏规则或现有空间声场。 | Awake, OnDisable, Update |
| [UiAudioFeedback.cs](../Assets/Scripts/Audio/UiAudioFeedback.cs)<br>UiAudioFeedback | 按钮动作的单条声音路径；感官按钮由真实状态事件反馈，不挂本组件。 | OnDisable, OnEnable |
| [WorldAudioRelay.cs](../Assets/Scripts/Audio/WorldAudioRelay.cs)<br>WorldAudioRelay | 读取实体的真实状态并发布空间声音；不修改移动、追逐、压力板或蓄力规则。 | Awake, FixedUpdate, LateUpdate, OnDisable, OnEnable |

## Opening

18 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [OpeningFramingChecks.cs](../Assets/Scripts/Opening/Editor/OpeningFramingChecks.cs)<br>OpeningFramingChecks | 职责见源码与当前架构对应章节。 |  |
| [OpeningIntegrationSetup.cs](../Assets/Scripts/Opening/Editor/OpeningIntegrationSetup.cs)<br>OpeningIntegrationSetup | 在当前主场景中追加已确认的演出接线，不生成或移动玩家、墙体和关卡对象。 |  |
| [OpeningPreludeChecks.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeChecks.cs)<br>OpeningPreludeChecks | 职责见源码与当前架构对应章节。 |  |
| [OpeningPreludeSetup.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeSetup.cs)<br>OpeningPreludeSetup | 职责见源码与当前架构对应章节。 |  |
| [OpeningSequenceChecks.cs](../Assets/Scripts/Opening/Editor/OpeningSequenceChecks.cs)<br>OpeningSequenceChecks | 无需进入播放模式，菜单可重复验证关键输入边界。 |  |
| [ReferenceFlightChecks.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightChecks.cs)<br>ReferenceFlightChecks | 职责见源码与当前架构对应章节。 |  |
| [ReferenceFlightSceneBuilder.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightSceneBuilder.cs)<br>ReferenceFlightSceneBuilder | 职责见源码与当前架构对应章节。 |  |
| [SymbolPresentationSceneBuilder.cs](../Assets/Scripts/Opening/Editor/SymbolPresentationSceneBuilder.cs)<br>SymbolPresentationSceneBuilder | 职责见源码与当前架构对应章节。 |  |
| [FlightGuideVisual.cs](../Assets/Scripts/Opening/FlightGuideVisual.cs)<br>FlightGuideVisual | 独立的纵向引导线与椭圆联系线表现，不推进镜头或符号时间。 |  |
| [OpeningPrelude.cs](../Assets/Scripts/Opening/OpeningPrelude.cs)<br>OpeningPrelude | 开场前置字幕与黑幕过渡；复用字幕打字机，不改变全局时间或游戏存档。 | LateUpdate, OnDisable |
| [OpeningSequenceController.cs](../Assets/Scripts/Opening/OpeningSequenceController.cs)<br>OpeningSequenceController | 交接并返回菱形当前世界坐标。开启出生点对齐后它就是玩家出生点，调用方不必据此搬动玩家。 | OnDisable, OnEnable, OnGUI, Start, Update |
| [OpeningSequenceState.cs](../Assets/Scripts/Opening/OpeningSequenceState.cs)<br>OpeningSequenceState, Phase | 挣扎与长距离镜头演出。固定小步积分使不同帧率下的回弹一致。 |  |
| [OpeningSuspendedDiamond.cs](../Assets/Scripts/Opening/OpeningSuspendedDiamond.cs)<br>OpeningSuspendedDiamond | 开场第一幕的纯表现组件，不修改玩家、感官或物理状态。 | LateUpdate, OnDisable, OnEnable |
| [OpeningSymbolSequence.cs](../Assets/Scripts/Opening/OpeningSymbolSequence.cs)<br>OpeningSymbolSequence | 飞行中的四枚世界空间符号，错开开始、同时绘制；不控制镜头或感官。 |  |
| [OpeningTextCues.cs](../Assets/Scripts/Opening/OpeningTextCues.cs)<br>OpeningTextCues, Moment, Entry | 按实际演出进度触发字幕；等待玩家按 W 不会消耗飞行阶段的提示时间。 | LateUpdate |
| [OpeningThreadDynamics.cs](../Assets/Scripts/Opening/OpeningThreadDynamics.cs)<br>OpeningThreadDynamics | 仅用于开场的分段悬线；保留惯性与段长，两端使用明确的世界锚点。 |  |
| [ReferenceFlightPose.cs](../Assets/Scripts/Opening/ReferenceFlightPose.cs)<br>ReferenceFlightPose | 参考演出的确定性轨迹：离环、拉远、巡航留白、收近。只计算，不修改场景。 |  |
| [SymbolPresentationSandbox.cs](../Assets/Scripts/Opening/SymbolPresentationSandbox.cs)<br>SymbolPresentationSandbox | 只挂在独立测试场景。复用现有飞行状态，模拟解锁输入，不接入正式拾取。 | OnGUI, Start, Update |

## Player

17 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [HearingNoiseLoad.cs](../Assets/Scripts/Player/HearingNoiseLoad.cs)<br>HearingNoiseLoad | 玩家唯一的噪声负荷；区域重叠只取最强，不把风险写进声场或 NPC。 | Awake, OnDisable, OnEnable, Update |
| [HearingNoisePresenter.cs](../Assets/Scripts/Player/HearingNoisePresenter.cs)<br>HearingNoisePresenter | 封顶的噪声音频与无视觉时仍保留的危险声纹，不控制伤害。 | Awake, LateUpdate, OnDisable, OnEnable, OnGUI |
| [HearingPresenter.cs](../Assets/Scripts/Player/HearingPresenter.cs)<br>HearingPresenter, Voice | 把听觉结果表现为立体声与玩家周围的淡色弧线，最多同时呈现六个声源。 | LateUpdate, OnDisable, OnEnable |
| [InteractionController.cs](../Assets/Scripts/Player/InteractionController.cs)<br>InteractionController | 统一 E 交互：就近选择 NPC 或密码终端；对话仍要求听觉，终端无感官要求。 | OnDisable, OnEnable, Update |
| [PlayerAppearance.cs](../Assets/Scripts/Player/PlayerAppearance.cs)<br>PlayerAppearance | 根据视觉状态切换角色图片与菱形，不改变移动、碰撞和感官规则。 | OnDisable, OnEnable |
| [PlayerCameraFollow.cs](../Assets/Scripts/Player/PlayerCameraFollow.cs)<br>PlayerCameraFollow | 传送后保持原有构图偏移，直接对齐目标，不从死亡位置缓慢追过来。 | LateUpdate |
| [PlayerController.cs](../Assets/Scripts/Player/PlayerController.cs)<br>PlayerController | 键盘与 UI 共用操作条件，避免 UI 绕过开场、重生或暂停限制。 | Awake, OnDisable, Update |
| [PlayerHealthPresenter.cs](../Assets/Scripts/Player/PlayerHealthPresenter.cs)<br>PlayerHealthPresenter | 原型生命反馈，仅绘制 UI，不改变角色图片或世界显隐。 | Awake, OnGUI |
| [PlayerInputFrame.cs](../Assets/Scripts/Player/PlayerInputFrame.cs)<br>PlayerInputFrame | 一次采样的不可变命令；切换位表示本帧按下，而非持续按住。 |  |
| [PlayerInputReader.cs](../Assets/Scripts/Player/PlayerInputReader.cs)<br>PlayerInputReader | 由 PlayerController.Update 调用一次，避免两个 Update 的执行顺序依赖。 |  |
| [PlayerRespawn.cs](../Assets/Scripts/Player/PlayerRespawn.cs)<br>PlayerRespawn, EnemyPose | 当前房间的死亡复位流程；不重载场景、不重播开场、不重置已拾取感官。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [PlayerWalkAnimator.cs](../Assets/Scripts/Player/PlayerWalkAnimator.cs)<br>PlayerWalkAnimator | 读取物理步之间的实际位移，只更新动画，不驱动物理或管理感官显隐。 | Awake, FixedUpdate, OnEnable, Update |
| [ScentTrailEmitter.cs](../Assets/Scripts/Player/ScentTrailEmitter.cs)<br>ScentTrailEmitter | 按实际移动距离留下气味；不读取嗅觉开关，不在原地持续堆积。 | Awake, LateUpdate, OnDisable, OnEnable |
| [SmellPresenter.cs](../Assets/Scripts/Player/SmellPresenter.cs)<br>SmellPresenter | 统一呈现玩家历史轨迹与永久线索；薄雾流动不改变世界气味数据。 | Awake, LateUpdate, OnDisable |
| [TouchDamageReceiver.cs](../Assets/Scripts/Player/TouchDamageReceiver.cs)<br>TouchDamageReceiver | 触觉危险的受击许可。怪物接触攻击沿用独立规则，不经过本组件。 | Awake |
| [TouchInteractor.cs](../Assets/Scripts/Player/TouchInteractor.cs)<br>TouchInteractor | 只管理玩家与箱子的碰撞对，不改墙、门、怪物或全局碰撞矩阵。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [WallContactProbe.cs](../Assets/Scripts/Player/WallContactProbe.cs)<br>WallContactProbe | 职责见源码与当前架构对应章节。 |  |

## Senses

10 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [SenseControllerEditor.cs](../Assets/Scripts/Senses/Editor/SenseControllerEditor.cs)<br>SenseControllerEditor | 职责见源码与当前架构对应章节。 |  |
| [HeardSound.cs](../Assets/Scripts/Senses/HeardSound.cs)<br>HeardSound | 职责见源码与当前架构对应章节。 |  |
| [HearingSensor.cs](../Assets/Scripts/Senses/HearingSensor.cs)<br>HearingSensor | 听觉只按距离衰减，不查询墙体，不改变声场本身。 | OnDisable, OnEnable |
| [SenseChange.cs](../Assets/Scripts/Senses/SenseChange.cs)<br>SenseChange | 状态变化的只读快照，订阅者不需要猜测布尔参数的含义。 |  |
| [SenseController.cs](../Assets/Scripts/Senses/SenseController.cs)<br>SenseController | 先更新状态，再通知订阅者；重复设置不会发出通知。 | Awake |
| [SenseKind.cs](../Assets/Scripts/Senses/SenseKind.cs)<br>SenseKind | 职责见源码与当前架构对应章节。 |  |
| [SenseState.cs](../Assets/Scripts/Senses/SenseState.cs)<br>SenseState | 纯状态模型；运行中的角色仅通过 SenseController 修改它。 |  |
| [VisionLink.cs](../Assets/Scripts/Senses/VisionLink.cs)<br>VisionLink | 注视者的双向联系，并根据观察者视觉开关管理自身图像；不禁用碰撞和攻击。 | OnDisable, OnEnable |
| [VisionPresenter.cs](../Assets/Scripts/Senses/VisionPresenter.cs)<br>VisionPresenter | 职责见源码与当前架构对应章节。 | OnDisable, OnEnable |
| [VisionSensor.cs](../Assets/Scripts/Senses/VisionSensor.cs)<br>VisionSensor | 全周视觉判定：感官开启、距离范围、阻挡层无遮挡；不负责渲染或 AI。 | Awake, OnDisable, OnEnable |

## UI

16 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [AudioPreferences.cs](../Assets/Scripts/UI/AudioPreferences.cs)<br>AudioPreferences | 音量独立于进度槽保存；只控制播放增益，不改变声音感知和机关逻辑。 |  |
| [AudioSettingsPanel.cs](../Assets/Scripts/UI/AudioSettingsPanel.cs)<br>AudioSettingsPanel | 复用场景 UGUI Slider；打开设置不自行争夺暂停，由标题或暂停菜单管理。 | Awake, OnDisable, OnEnable |
| [AudioVolumeSource.cs](../Assets/Scripts/UI/AudioVolumeSource.cs)<br>AudioVolumeSource, Channel | 场景普通 AudioSource 的音量分类；动态听觉音频在自己的表现组件中应用增益。 | Awake, OnDisable, OnEnable |
| [ChargeProgressPresenter.cs](../Assets/Scripts/UI/ChargeProgressPresenter.cs)<br>ChargeProgressPresenter | 只显示装置进度，不读取视觉状态、不捕获输入。 | Awake, OnGUI |
| [DeathTextRelay.cs](../Assets/Scripts/UI/DeathTextRelay.cs)<br>DeathTextRelay | 将死亡事件转成字幕请求；每次死亡读取当前检查点，避免缓存旧房间文案。 | OnDisable, OnEnable |
| [NpcDialogueView.cs](../Assets/Scripts/UI/NpcDialogueView.cs)<br>NpcDialogueView | 常驻 UGUI 对话与交互提示；只读取交互状态，不决定交流许可或暂停。 | Awake, LateUpdate, OnDisable |
| [PasswordDigitSlot.cs](../Assets/Scripts/UI/PasswordDigitSlot.cs)<br>PasswordDigitSlot | 单个数字槽的指针输入；密码数据仍保存在当前 PasswordTerminal 中。 | OnDisable |
| [PasswordPanel.cs](../Assets/Scripts/UI/PasswordPanel.cs)<br>PasswordPanel | 常驻四位密码面板的控制器；数字数据仍由终端持有，UI 子对象只负责显示。 | Awake, OnDisable, OnEnable, Update |
| [PauseMenuController.cs](../Assets/Scripts/UI/PauseMenuController.cs)<br>PauseMenuController | Game HUD 的暂停入口与 Esc 分配；面板和控制器分离，隐藏面板仍能恢复。 | Awake, LateUpdate, OnDisable, Update |
| [SaveMenuController.cs](../Assets/Scripts/UI/SaveMenuController.cs)<br>SaveMenuController, Mode | 标题和暂停共用三槽界面；只决定操作意图，文件读写交给存档模块。 | Awake, OnDisable, OnEnable, Start, Update |
| [ScreenTextCue.cs](../Assets/Scripts/UI/ScreenTextCue.cs)<br>ScreenTextCue | 一条编辑器配置的提示，供区域、演出或 UnityEvent 复用。 |  |
| [ScreenTextPresenter.cs](../Assets/Scripts/UI/ScreenTextPresenter.cs)<br>ScreenTextPresenter | 顺序播放屏幕字幕：打字、停留、淡出、句间等待；不接管输入或世界时间。 | Awake, OnDisable, Update |
| [SenseToggleButton.cs](../Assets/Scripts/UI/SenseToggleButton.cs)<br>SenseToggleButton | 感官状态到 UGUI Button 的薄适配；悬停、按下由 Button 的 Sprite Swap 负责。 | LateUpdate, OnDisable, OnEnable |
| [SenseUnlockPresentation.cs](../Assets/Scripts/UI/SenseUnlockPresentation.cs)<br>SenseUnlockPresentation | 可独立调用的居中解锁演出；通过事件交还流程，不直接修改玩家或感官。 | Awake, OnDisable, Update |
| [SmellHintPresenter.cs](../Assets/Scripts/UI/SmellHintPresenter.cs)<br>SmellHintPresenter | 仅绘制淡文字，不捕获输入、不暂停或禁用任何玩家组件。 | Awake, OnDisable, OnGUI, Update |
| [SymbolStrokeReveal.cs](../Assets/Scripts/UI/SymbolStrokeReveal.cs)<br>SymbolStrokeReveal | 只负责一个符号的笔画显现；时间、触发与感官状态由外部决定。 | Awake |

## World

43 个文件。

| 文件与类型 | 职责 | 生命周期入口 |
| --- | --- | --- |
| [ActorMotor2D.cs](../Assets/Scripts/World/ActorMotor2D.cs)<br>ActorMotor2D | 保留最后一次非零朝向；停止、碰墙或暂停不改变朝向。 | Awake, FixedUpdate, OnDisable |
| [ActorOverlapArea.cs](../Assets/Scripts/World/ActorOverlapArea.cs)<br>ActorOverlapArea | 压力板与门共用的实体占用查询；不依赖容易因传送或禁用而丢失的离开回调。 | OnDisable |
| [AmbientProjectile.cs](../Assets/Scripts/World/AmbientProjectile.cs)<br>AmbientProjectile | 直线移动并扫掠整段路径；自身不带碰撞体，避免给场景施加物理推力。 | FixedUpdate |
| [AmbientProjectileEmitter.cs](../Assets/Scripts/World/AmbientProjectileEmitter.cs)<br>AmbientProjectileEmitter | 可调矩形发射区。保持总体方向，并限制密度和总数；不读取任何玩家感官。 | OnEnable, Update |
| [AmbientProjectileVisual.cs](../Assets/Scripts/World/AmbientProjectileVisual.cs)<br>AmbientProjectileVisual | 只移动图片子对象；摆动、旋转和轻碎散都不影响弹丸命中路径。 | Update |
| [CartoonAnimatedTile.cs](../Assets/Scripts/World/CartoonAnimatedTile.cs)<br>CartoonAnimatedTile | 统一零偏移的逐帧瓦片，草、叶与水各用四帧，不随机错开相邻切片。 |  |
| [CartoonCourtyardMechanismVisual.cs](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs)<br>CartoonCourtyardMechanismVisual | 只读取第一关机关状态并换图；原压板、门、拾取与碰撞继续负责全部规则。 | LateUpdate, OnDisable, OnEnable, Start |
| [CourtyardSunlight.cs](../Assets/Scripts/World/CourtyardSunlight.cs)<br>CourtyardSunlight | 第一关阳光的轻微摆动与可见性；不改变碰撞、感官状态或世界时间。 | Awake, LateUpdate, OnDisable, OnEnable |
| [CourtyardSunShafts.cs](../Assets/Scripts/World/CourtyardSunShafts.cs)<br>CourtyardSunShafts | 同一组参数驱动地面/人物的真实受光与上层薄雾，不改变游戏规则。 | LateUpdate, OnDisable, OnEnable, Update |
| [DiamondVisual.cs](../Assets/Scripts/World/DiamondVisual.cs)<br>DiamondVisual | 可复用的菱形与柔光，不包含开场圆环、镜头或角色控制。 | LateUpdate, OnDisable, OnEnable |
| [Door.cs](../Assets/Scripts/World/Door.cs)<br>Door | 本局永久打开；不写入资产，不随死亡或组件重新启用而重置。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [DualPlateCharge.cs](../Assets/Scripts/World/DualPlateCharge.cs)<br>DualPlateCharge | 双压力板授权，区域内触觉蓄力；完成后仅锁定开门结果，不复位世界。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [ScentMarkerEditor.cs](../Assets/Scripts/World/Editor/ScentMarkerEditor.cs)<br>ScentMarkerEditor | 职责见源码与当前架构对应章节。 |  |
| [FourDirectionAnimator.cs](../Assets/Scripts/World/FourDirectionAnimator.cs)<br>FourDirectionAnimator | 将物理解算后的真实位移转换为四方向 Idle/Walk 动画，不参与移动或显隐。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [GameSaveController.cs](../Assets/Scripts/World/GameSaveController.cs)<br>GameSaveController | 检查点和永久机关的快照；事件只标记脏数据，帧末统一保存完整结果。 | Awake, LateUpdate, OnDisable, OnEnable |
| [Health.cs](../Assets/Scripts/World/Health.cs)<br>Health | 通用生命状态；只处理伤害、死亡与复活，不决定重生位置或场景流程。 | Awake |
| [HearingNoiseArea.cs](../Assets/Scripts/World/HearingNoiseArea.cs)<br>HearingNoiseArea | 持续存在的区域噪声；不读取玩家感官，也不管理玩家负荷。 | Awake, OnDisable, OnEnable |
| [LevelEnd.cs](../Assets/Scripts/World/LevelEnd.cs)<br>LevelEnd | 可重复使用的关卡出口；目标起点同时是传送落点和新的重生点。 | Awake |
| [LevelFlow.cs](../Assets/Scripts/World/LevelFlow.cs)<br>LevelFlow, Phase | 开场、自动撞墙、玩家接管；房间与玩家的位置完全由场景决定，不编排任何解谜结果。 | Awake, LateUpdate, OnDisable, OnEnable |
| [MechanismSoundRelay.cs](../Assets/Scripts/World/MechanismSoundRelay.cs)<br>MechanismSoundRelay | 只把机关状态变化转为声音，不改变压力板、门或防夹规则。 | Awake, OnDisable, OnEnable |
| [PasswordTerminal.cs](../Assets/Scripts/World/PasswordTerminal.cs)<br>PasswordTerminal | 密码与本局输入记录，不读取键盘、不管理暂停或渲染。 | OnDisable, OnEnable |
| [PressurePlate.cs](../Assets/Scripts/World/PressurePlate.cs)<br>PressurePlate | 职责见源码与当前架构对应章节。 | Awake, FixedUpdate, OnDisable |
| [PropAppearance.cs](../Assets/Scripts/World/PropAppearance.cs)<br>PropAppearance | 把独立美术附在原机关图片上，沿用原显隐和状态；不修改碰撞、开门或存档。 | LateUpdate, OnDisable, OnEnable |
| [PushableBox.cs](../Assets/Scripts/World/PushableBox.cs)<br>PushableBox | 实体箱子及受控短推；不读取玩家感官，短推之外仍由普通物理解算推动。 | Awake, FixedUpdate, OnDisable, OnEnable |
| [RectangularWrapArea.cs](../Assets/Scripts/World/RectangularWrapArea.cs)<br>RectangularWrapArea | 玩家从矩形内部跨出边界时出现在对边；不接管地图、敌人或重生点。 | Awake, FixedUpdate, OnEnable |
| [RespawnHint.cs](../Assets/Scripts/World/RespawnHint.cs)<br>RespawnHint | 挂在重生目标点上的死亡文案；随当前检查点切换，不管理重生过程。 |  |
| [RespawnPointTrigger.cs](../Assets/Scripts/World/RespawnPointTrigger.cs)<br>RespawnPointTrigger | 本局首次进入时只更新重生点，不执行传送。 | Awake |
| [SaveData.cs](../Assets/Scripts/World/SaveData.cs)<br>SaveData, SavedWorldObject | 职责见源码与当前架构对应章节。 |  |
| [SaveIdentity.cs](../Assets/Scripts/World/SaveIdentity.cs)<br>SaveIdentity | 场景存档标识；编辑器生成并序列化，改名、移动对象不改变身份。 |  |
| [SaveRepository.cs](../Assets/Scripts/World/SaveRepository.cs)<br>SaveRepository | 三个本地 JSON 槽位；先写临时文件，再替换正式文件并保留上一份备份。 |  |
| [SaveSession.cs](../Assets/Scripts/World/SaveSession.cs)<br>SaveSession | 只携带跨场景加载意图与当前槽号；不持有场景对象。 |  |
| [ScentMarker.cs](../Assets/Scripts/World/ScentMarker.cs)<br>ScentMarker, Shape | 关卡作者放置的永久气味线索；不占用玩家轨迹容量，不控制玩家。 | OnDisable, OnEnable |
| [ScentTrail.cs](../Assets/Scripts/World/ScentTrail.cs)<br>ScentTrail, Sample | 有时间戳和数量上限的世界气味记录；显示开关不会删除记录。 | Update |
| [ScreenTextTrigger.cs](../Assets/Scripts/World/ScreenTextTrigger.cs)<br>ScreenTextTrigger | 玩家进入区域播放提示；多个玩家碰撞体只算一次进入。 | Awake, OnDisable |
| [SensePickup.cs](../Assets/Scripts/World/SensePickup.cs)<br>SensePickup | 职责见源码与当前架构对应章节。 |  |
| [SenseUnlockFlow.cs](../Assets/Scripts/World/SenseUnlockFlow.cs)<br>SenseUnlockFlow | 持有一次拾取演出的暂停和待提交结果；感官状态仍只由 SenseController 管理。 | OnDisable, OnEnable |
| [SingingNpc.cs](../Assets/Scripts/World/SingingNpc.cs)<br>SingingNpc | NPC 的持续歌声与可编辑线性对话；玩家许可和距离由交互控制器判断。 | Awake, OnDisable, OnEnable |
| [SoundEmitter.cs](../Assets/Scripts/World/SoundEmitter.cs)<br>SoundEmitter | 物体只负责发布声音，不直接面向玩家播放音频。 | LateUpdate, OnDisable |
| [SoundEvent.cs](../Assets/Scripts/World/SoundEvent.cs)<br>SoundEvent | 世界声音快照；空音频也代表真实发生的声音，供听觉与后续 AI 查询。 |  |
| [SoundField.cs](../Assets/Scripts/World/SoundField.cs)<br>SoundField | 场景内有容量和寿命上限的声场，不依赖玩家是否正在听。 | OnDisable, Update |
| [WallContactPresenter.cs](../Assets/Scripts/World/WallContactPresenter.cs)<br>WallContactPresenter | 传送或重生时清除旧位置的接触残影，不改变视觉反馈的允许状态。 | Awake, LateUpdate, OnDisable, OnEnable |
| [WallOutline.cs](../Assets/Scripts/World/WallOutline.cs)<br>WallOutline | 从矩形或瓦片合并边界中读取局部轮廓，不绘制内部拼接边。 |  |
| [WorldVisualGroup.cs](../Assets/Scripts/World/WorldVisualGroup.cs)<br>WorldVisualGroup | 仅隐藏渲染，不影响 Collider、AI、机关及其他对象生命周期。 |  |
