# hecai-2 表现接入

来源：`origin/hecai-2` 的 `20d1636`（fianl）。采用资源与表现代码的选择性接入，没有合并该分支的多场景流程。功能底座是本地 `1140cc1`，主场景仍为 `Assets/Scenes/GameScenes.unity`，标题仍为 `Start Scene.unity`。

## 已确认的边界

- A：五区地图美术、瓦片、材质和庭院光影。逐格核对了源分支的五区墙体，共 18,227 格，源独有与本地独有均为 0。原碰撞 Tilemap、CompositeCollider2D、机关、检查点与 SaveIdentity 保留。
- B：沿用原 UGUI 按钮、面板、位置和事件，只接入 EmergenceV18 皮肤。没有抽屉或自由拖动布局。
- D：玩家描边素材接入原动画切片，保持 GUID、PPU 和碰撞尺寸；动画采用用户确认的实际位移驱动。普通/巡逻注视者接入黑色四方向动画，保留原 AI、攻击、碰撞与视觉规则。
- F / 音频：集中曲库、五区配乐、环境氛围、交互与机关声音、危险提示；音乐/音效继续使用原独立保存的 Slider。
- I：保留所有区域的撞墙金线。听觉方向短弧、无视觉菱形及必要拾取标记仍保留。
- C/E/G/H/J：不接入抽屉布局、额外人物特效、死亡睁眼延迟、马赛克/遮罩、对方结局判断。开场前置字幕、三槽存档、密码 UGUI、暂停/Retry 和触觉短推均沿用本地。

## 场景接线

`World/Integrated Presentation` 下按源关卡名称组织美术，使用原坐标与 Grid 尺度，只有渲染和灯光，没有 Collider2D 或 Rigidbody2D。原 Walls/Floor 的 Renderer 关闭，原墙体 Tilemap 数据与碰撞保留。美术挂在 World 下，开场期间沿用 LevelFlow 的世界显隐；进入探索后由原 WorldVisualGroup 控制视觉开关。不要删除原墙体或其 Contact Gold 子对象。

`Presentation Audio` 是独立根对象：Music 子对象有 MusicManager 和两个 AudioSource，SFX 子对象有 SfxManager，根对象上的 GameplayAudioDirector 显式引用玩家感官、生命、Level Flow、字幕与各检查点。两个管理器都使用 `Assets/Audio/Libraries/` 中的库；不需要手动拖音频。

原 Background Music 对象保留，AudioSource 停用，避免双重配乐。三槽与标题按钮回调没有被替换。Game HUD 仍采用固定感官槽和原面板布局。

## 新增类、依赖与生命周期

| 位置 / 类 | 单独存在的职责 | 接线与时机 |
| --- | --- | --- |
| Scripts/Audio/AudioCue、MusicLibrary、SfxLibrary | 序列化素材 ID、片段、循环与增益，不持有游戏进度 | 两份库资产由管理器引用 |
| Scripts/Audio/AudioCuePlayback | 复用片段播放边界，不判断玩法 | 管理器 Update 调用 |
| Scripts/Audio/MusicManager | 双声部交叉淡化 | Awake 校验两个不同 AudioSource，Update 应用淡化和 AudioPreferences.Music |
| Scripts/Audio/SfxManager | 有上限的声音播放池和循环所有者 | Awake 校验库，Update 回收声部并应用 AudioPreferences.Effects；禁用停止全部声音 |
| Scripts/Audio/GameplayAudioDirector | 将真实感官、生命、检查点与字幕事件翻译为音频请求 | OnEnable/OnDisable 成对订阅，LateUpdate 选曲；不加载场景、不修改结局或存档 |
| Scripts/Audio/WorldAudioRelay | 箱子实际移动、蓄力状态、怪物脚步与发现反馈 | 挂原箱子/机关/怪物，仅发布 SoundEmitter 事件，声音仍经过原 SoundField/HearingPresenter |
| Scripts/Audio/NpcDialogueAudioFeedback | 观察当前 NPC 台词，播放文字提示音 | 挂音频根对象，引用原 InteractionController；关闭听觉停止接收 |
| Scripts/Audio/PasswordAudioFeedback | 观察密码面板打开、确认与关闭事件 | 挂原玩家，引用原 UGUI PasswordPanel；不参与密码校验和暂停 |
| Scripts/Audio/UiAudioFeedback | 普通按钮声音 | 监听原 Button，感官按钮与密码面板使用各自的真实状态事件避免重复 |
| Scripts/Audio/HearingRiskAudioFeedback | 观察临界负荷与恢复 | 引用原 HearingNoiseLoad/Health，不改变伤害和风险积累 |
| Scripts/World/FourDirectionAnimator | 怪物实际位移到其素材 Animator 参数的适配 | 挂原怪物，FixedUpdate 采样；保留既有 AI/移动。玩家使用本地 PlayerWalkAnimator，因两份 Controller 参数不同而分开 |
| Scripts/World/CartoonAnimatedTile | 让源草叶/水瓦片同步播放素材帧 | 美术 Tilemap 资源引用，不生成碰撞 |
| Scripts/World/CourtyardSunlight、CourtyardSunShafts | 庭院灯光、光束、区域后处理与感官显隐 | 美术根内显式引用本地相机、SenseController、WorldVisualGroup；不暂停世界 |
| Scripts/World/CartoonCourtyardMechanismVisual | 原机关状态到装饰图片 | 引用本地 PressurePlate、Door、SensePickup，仅改变表现，不控制开门 |
| Scripts/World/PropAppearance | 将第五区的箱子、门、终端、压板及石像图片附到原对象，避免改变原机关的 Renderer 状态规则 | OnEnable/OnDisable 注册与退注册 WorldVisualGroup；LateUpdate 跟随原 Renderer 显隐与压板状态，没有按下帧的素材使用原状态色反馈；不改碰撞、AI 或存档 |

原 PasswordPanel 仅增加通知事件；DualPlateCharge 增加只读 IsCharging；TouchDamageReceiver 增加成功伤害通知。ScreenTextPresenter 增加显示/逐字通知，保留排队与死亡抢占。SoundEmitter 支持库后备来源，SoundEvent 增加播放增益；播放增益和用户音量不参与世界声音强度计算。

## 调整与检查

### 第一、二关机关美术（当前方案）

采用机关逻辑根＋Visual 子对象，替代之前集中在 Integrated Presentation 的机关表现方案。原压力板、门、碰撞框、开门引用和 SaveIdentity 不变；第一关压力板/门及第二关压力板的 CartoonCourtyardMechanismVisual 分别挂在自身机关根，图片在其 Visual 子对象。第二关门保留既有 Visual 与开门显示方式，没有自动替换美术。

组件不再逐帧写图片 Transform，移动机关、旋转或缩放都会在编辑模式和游戏中带着图片一起变化；可独立调整 Visual 的局部偏移。需要保留的旧 Renderer 标为 Legacy Visual 原状态图，原逻辑和声音引用仍有效。详见 [MechanismEditing.md](MechanismEditing.md)。

独立预制体位于 Assets/Prefabs/World/Mechanisms，不将现有机关重新实例化，不复制其场景存档ID。旧“第二关压力板复用庭院美术”工具已改为调用当前整理工具，不会再把图片移回 Integrated Presentation。

- 人物动画速度仍在 Player/Player Walk Animator/Playback Speed；Respawn 引用指向 Level Flow，排除传送/重生。
- 曲目在 Presentation Audio/Gameplay Audio Director/Rooms 中调整。每个房间引用原 respawn；第三关曲目沿用对方的候选配置，可仅替换 Cue，不改场景流程。
- 音量 Slider 继续独立保存；库内 Volume 是素材平衡，最终再乘用户音乐/音效设置。
- 接入前场景副本和验证日志位于本地忽略目录 `Logs/PresentationIntegration/`。编辑器迁移工具只在手动菜单或本地请求下执行，不会在启动时重建场景。
- 一次性资源搬运脚本以文本归档在该目录的 `MigrationScripts/`，它们不是可重复执行的安装器；最终接线以保存后的场景为准。
- 临时 `Assets/_IntegrationSources` 仅用于读取源分支美术，不加入 Build Settings，不参与发布。

自动验证记录见该目录的 `checks.log`。自动检查不能代替实际通关和听感验收；最终平台构建尚未运行。

## 本轮验证结果（2026-10-12）

- Unity 已完成脚本编译；场景引用、材质、音频库和缺失脚本检查通过。
- 墙体逐格核对通过；接入时对 389 个原玩法组件和碰撞组件作序列化前后比对，通过。
- PlayerWalkChecks：实际位移、四方向帧、顶墙停步、暂停、视觉切换、传送排除通过。
- InteractionUiChecks：UGUI/Esc、Retry、检查点复活、感官与永久门保留、箱子不复位通过。
- SaveSystemChecks：三槽隔离、损坏回退、覆盖确认、跨场景继续与状态恢复通过；使用隔离测试存档目录。
- PresentationRuntimeChecks：初始无视觉、开关视觉、阳光门控、原音乐/音效设置及运行中静音通过；记录五区取景。
- 接线已写入 GameScenes 与 Start Scene；从 Start Scene 的新游戏入口验收完整开场、逐区画面与听感。尚未做完整通关与最终平台构建。
- 补充文件检查：新增资源均有对应 `.meta`，没有重复 GUID、未下载的 LFS 指针或超过 100 MiB 的新增文件。
- 续接操作前的场景备份已有 LevelFlow/Skip Opening 开启，本轮保留该设置；直接 Play GameScenes 会跳过开场，完整新游戏应从 Start Scene 进入。
