> 2026-10-22 主工程已按用户选择接入HECAI-FINAL，但怪物与教学/计时例外以 [当前架构](Docs/CurrentArchitecture.md) 和 [接入说明](Docs/HecaiFinalIntegration.md) 为准。下文源分支历史验证不等于本次验收；CurrentArchitecture已整理，旧损坏说明仅指源快照。

# 感知 / Perception — 程序协作与配置入口

这是一个以“涌现”为主题的 Unity 2D 俯视角单人探索解谜游戏。玩家从无感官的光点开始，逐步获得视觉、听觉、触觉和嗅觉；感官可以独立开关，既提供信息与交互，也暴露相应危险。五个主要区域放在同一个大场景中，结局挑战使用独立场景。

本文按 **2026-10-22 本地“分支FX”的实际脚本、构建设置与序列化资源**整理，供一起开发的程序同伴接手。对应现场备份提交为 `e7c801a645b190f60c0bf8f3cbff6c1387905e3f`，GitHub 分支为 `分支-HECAI-FINAL`。文档中的“已实现”指存在实际代码或序列化接线；不等于当前版本已通过完整通关和发布验收。

## 从哪里开始读

| 你要做的事 | 入口 |
|---|---|
| 第一次拉工程、了解主循环与边界 | 本 README |
| 玩家、感官、怪物、推箱、压力板、门、天气弹丸 | [玩法架构与 UML](Docs/Architecture-Gameplay.md) |
| 存档字段、ER 图、读写、死亡重生、暂停、输入、音频、开场 | [数据与流程架构](Docs/Architecture-DataFlow.md) |
| 第一关 CG、狐狸、工厂入口、结局状态机与 CG | [叙事与结局架构](Docs/Architecture-Narrative.md) |
| 整体 Entity / Component / System 如何对应 | [ECS 视角与组件依赖](Docs/Architecture-ECS.md) |
| 离线浏览、搜索、缩放全部 41 张架构图 | [交互图册](Docs/Diagrams/index.html) / [独立 SVG 与图源索引](Docs/Diagrams/README.md) |
| 按类名找源码、按场景路径找对象、定位 local fileID | [全量脚本与场景索引](Docs/Project-Source-Index.md) |
| 策划改数值、字幕、音效、音乐、坐标并导入 | [配置表使用与导入说明](Docs/DesignerConfig.md) |
| 现有功能的具体 Inspector 操作 | `Docs/` 下对应专题；先核对本文与源码 |

建议阅读顺序：启动与场景 → 总览图 → 感官/移动 → 存档与暂停 → 自己负责的子系统。不要一开始就在 60 多 MB 的主场景 YAML 中手改对象引用。

## 当前工程状态，先知道这几件事

1. **FX 是目前工作基准。** 同一桌面父目录还放着 XX、旧 Unity/Godot/H5 原型与历史交付，它们不属于这个 Git 仓库的当前运行时。
2. 原本地索引有 5 个未解决合并路径：`Assets/Scenes/GameScenes.unity`、`Assets/Scripts/Level01/Level01ComicSequence.cs`、`Assets/Scripts/Level01/Level01VisionCgSequence.cs`、`Assets/Tests/Editor/ScopedMainCgMusicChecks.cs`、`Docs/CurrentArchitecture.md`。备份保存的是当前工作目录内容，未替团队决定冲突取舍；“索引冲突”与“文件内仍有冲突标记”是两件事。
3. **`Docs/CurrentArchitecture.md` 已损坏**：混入大量场景 YAML 并残留合并标记。本次不修复/覆盖它。接手请使用本次拆分的架构文档与源码。
4. 部分旧 Editor 接线工具仍找 `PerceptionWatcher.unity`；部分旧结局检查仍断言 `Outcome.None`。不要把菜单名存在当成检查适配了当前玩法。具体差异见[数据流程](Docs/Architecture-DataFlow.md)与[叙事架构](Docs/Architecture-Narrative.md)。
5. 这是 **GameObject + MonoBehaviour + ScriptableObject** 项目。项目没有引用 `com.unity.entities`，也没有一套已上线的 DOTS World/SystemGroup/EntityManager；本文的 ECS 图用于解释现有组件分工。

现场冲突原始记录见 [BACKUP-20261022.md](BACKUP-20261022.md)。本次新增文档和配置工具不自动修复旧冲突，也不重写 gameplay。

## 拉取与运行

### 环境

| 项目 | 真实配置来源与当前值 |
|---|---|
| Unity Editor | **2022.3.62f3**，见 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) |
| 渲染 | URP **14.0.12**，2D 资源与渲染设置在 `Assets/Settings` |
| UI | UGUI **1.0.0**、TextMeshPro **3.0.7** |
| 输入 | 旧 Input Manager，`activeInputHandler: 0` |
| 测试包 | Unity Test Framework **1.1.33**；工程也有不少菜单式 Editor 检查 |
| 依赖清单 | [manifest.json](Packages/manifest.json) 与 [packages-lock.json](Packages/packages-lock.json) |
| 物理 | `Rigidbody2D` / `Collider2D` / Physics2D；玩家和普通怪物由 2D 刚体驱动 |
| 遮挡 Layer | `VisionBlocker`，当前 Layer 索引 8；见 [TagManager.asset](ProjectSettings/TagManager.asset) |

不要顺手升级 Unity/URP、切换新版 Input System 或为统一目录重建资源 GUID。

```bash
git lfs install
git clone --branch "分支-HECAI-FINAL" https://github.com/x-xl1590/Emergence.git
cd Emergence
git lfs pull
```

用 Unity Hub 添加克隆的项目根目录，选择上述版本。首次导入会重建 `Library/`。若主场景/字体内容只是 `version https://git-lfs.github.com/spec/v1` 几行文本，应先完成 `git lfs pull`。

打开 `Assets/Scenes/Start Scene.unity` 作为正式入口。`GameScenes` 可用于定点调试；直接进入主场景与通过标题“新游戏/继续”进入时，`SaveSession` 启动意图不同。测试开场时检查 `LevelFlow._skipOpening`，不要把开发跳过当发布行为。

### 实际 Build Settings

| 顺序 | 启用场景 | 职责 |
|---:|---|---|
| 0 | `Assets/Scenes/Start Scene.unity` | 标题、三槽存档选择、设置、制作名单 |
| 1 | `Assets/Scenes/GameScenes.unity` | 开场、五区解谜、检查点、死亡重生、存档 |
| 2 | `Assets/Scenes/EndingScene.unity` | 独立星野挑战、选择放弃、结局文字与 CG |

来源：[EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset)。`SymbolFlightReferenceTest`、`SymbolPresentationTest` 是额外测试场景，不在当前构建列表。

当前 Player Settings 的 `companyName`、`productName` 仍有模板值（`DefaultCompany` / `My project (1)`），不能据此宣称发布元数据已经整理完成。Android/iOS/Windows 构建模块、签名和平台实机结果需在正式发布时另行核实。

### 操作

| 输入 | 作用 | 代码入口 |
|---|---|---|
| WASD / 方向键 | 移动 | `PlayerInputReader` 的 Horizontal / Vertical |
| 1 / 2 / 3 / 4 | 视觉 / 听觉 / 触觉 / 嗅觉切换 | `PlayerController.TryToggleSense` → `SenseController` |
| E | 交互或推进对话 | `InteractionController` / `DialogueFlow` |
| 左/右 Shift | 按住疾跑 | `PlayerInputReader` → `PlayerController` 的倍率 |
| Esc | 按当前 UI 状态处理取消/暂停 | `PauseMenuController`，具体对话限制见数据流程文档 |
| 手机摇杆、动作键、感官按钮 | 提交移动/交互/疾跑意图 | `MobileControlsView`、`MobileJoystick`、`MobileContextActionButton` |
| 序章 W / 按住屏幕再松开 | 原有挣脱演出 | `OpeningSequenceController` 与开场输入状态 |

**已获得**与**已开启**在运行时分别维护；存档只保存已解锁掩码，读档后全部关闭。未解锁不能开启；按键与 UI 都必须经过同一个许可入口。结局挑战会关闭普通感官切换，由死亡选择流程处理本局不可恢复的放弃。

## 目录与责任边界

```text
Assets/
  Scenes/                    标题、主地图、结局、额外演出测试场景
  Scripts/
    Player/                  输入、玩家控制、重生、感官表现、碰撞探测
    Senses/                  感官位掩码、状态、事件、视觉/听觉传感
    World/                   世界机关、生命、存档、对话、天气与线索
    AI/                      追逐/巡逻/接触攻击/暗视觉怪物
    Opening/                 序章状态机、镜头、飞行、符号、前置字幕
    Level01/ ... Level04/    各章节专用剧情与 CG；包含相关 Editor 工具
    Ending/                  结局状态机、弹幕、界面、分层 CG
    UI/                      常驻 UGUI、字幕、密码、存档、暂停、移动端
    Audio/                   曲库/音效库、播放管理与玩法反馈适配
  Editor/DesignerConfig/     本次新增策划表导出/校验/导入工具（仅编辑器）
  Prefabs/                   怪物、机关、世界弹丸、结局弹丸/CG 等模板
  Data/Level01/              第一关 CG Timeline 权威配置
  Audio/Libraries/           SfxLibrary 与 MusicLibrary
  Art/                       贴图、动画、瓦片、字体与授权文件
  Tests/Editor/              配置工具、回归检查和历史接线器，逐项甄别
DesignerConfig/              全量配置CSV与资源/覆盖记录
Docs/                        分系统架构、配置说明和已有专题
Tools/                       美术离线生成、配置/文档辅助脚本
Packages/                    包依赖与锁定版本
ProjectSettings/             输入、物理、渲染、构建场景和项目设置
```

`Library/Temp/Logs/UserSettings/Build/Builds/output` 是当前 `.gitignore` 排除的生成/个人目录。代码、场景、Prefab、SO 与配套 `.meta` 必须一起提交；移动资源优先在 Unity 中进行。

## 全游戏架构总览

```mermaid
flowchart TB
  Title["Start Scene / SaveMenuController"] --> Launch["SaveSession.Launch：槽号、PendingLoad、场景路径"]
  Launch --> Flow["GameScenes / LevelFlow"]
  Flow --> Opening["OpeningPrelude + OpeningSequenceController"]
  Opening --> Play["GameplayStarted：允许玩家接管"]
  Play --> Input["PlayerInputReader → PlayerController"]
  Input --> Motor["ActorMotor2D → Rigidbody2D"]
  Input --> Senses["SenseController → SenseState"]
  Input --> Interaction["InteractionController"]
  Senses --> Present["视觉 / 听觉 / 触觉 / 嗅觉的表现与规则适配"]
  Present --> World["门、箱子、压力板、怪物、天气弹丸、声音与气味"]
  Interaction --> Dialogue["DialogueFlow / PasswordTerminal"]
  World --> Health["Health：伤害、死亡、复活事件"]
  Health --> Respawn["PlayerRespawn：重生、检查点、传送"]
  Respawn --> Save["GameSaveController → SaveRepository JSON"]
  Senses --> Save
  World --> Save
  World --> Entrance["EndingEntrance：资格与离场"]
  Entrance --> Ending["EndingScene / EndingBattle"]
  Ending --> EndingRender["EndingBarrage + EndingView + 分层CG"]
  EndingRender --> Title
```

箭头表示实际调用/事件/流程依赖，部分节点合并了同一职责的一组组件。更精确的字段、方法、继承、订阅事件在下面各专题类图中展开。

### 核心 UML 导读

```mermaid
classDiagram
  class PlayerInputReader {
    +ReadFrame() PlayerInputFrame
    +SetVirtualMove(move)
    +ClearVirtualInput()
  }
  class PlayerController {
    +CanToggleSenses bool
    +TryToggleSense(kind) bool
    -Update()
  }
  class ActorMotor2D {
    +MoveSpeed float
    +SetMoveIntent(direction, speedMultiplier)
    +Stop()
    -FixedUpdate()
  }
  class SenseController {
    +Unlocked SenseKind
    +Enabled SenseKind
    +Changed
    +TryToggle(kind) bool
    +RestoreUnlocked(unlocked)
  }
  class SenseState {
    +IsUnlocked(kind) bool
    +IsEnabled(kind) bool
  }
  class InteractionController
  class Health {
    +TryApplyDamage(amount, protectionSeconds, source) bool
    +Died
    +Revived
    +Damaged
  }
  class PlayerRespawn
  class GameSaveController
  PlayerController --> PlayerInputReader : ReadFrame
  PlayerController --> ActorMotor2D : movement intent
  PlayerController --> SenseController : toggle
  PlayerController --> InteractionController : HandleInput
  SenseController *-- SenseState : owns runtime state
  PlayerRespawn --> Health : subscribes Died
  GameSaveController --> PlayerRespawn : checkpoint
  GameSaveController --> SenseController : unlocked progress
```

这些类以 MonoBehaviour 组合为主，没有“玩家继承所有能力”的巨大继承树。`SenseState` 是纯 C# 状态；`SenseController` 负责 Unity 生命周期与事件边界；Renderer/音源隐藏不应连带停用世界模拟。

完整 UML 已按玩法、数据/开场/音频、剧情/结局拆成多个可读图，避免单张上百节点无法审阅。全部自有脚本包含在[脚本索引](Docs/Project-Source-Index.md)，不是只列几张示意图。

## ER：游戏状态与存档的实体关系

工程没有关系型数据库。下面是**运行时实体与 JSON 进度模型的逻辑 ER 图**。`SaveIdentity.Id` 是程序维护的稳定逻辑标识，不是数据库强制的外键；`SavedWorldObject` 是同一份稀疏记录类型，用多个布尔字段表达对象的永久结果。

```mermaid
erDiagram
  SAVE_SLOT ||--o| SAVE_DATA : stores
  SAVE_DATA ||--o{ SAVED_WORLD_OBJECT : contains
  SAVE_DATA }o--|| CHECKPOINT_IDENTITY : identifies_current_checkpoint
  SCENE ||--o{ SAVE_IDENTITY : owns
  SAVE_IDENTITY ||--o{ SAVED_WORLD_OBJECT : matched_by_Id_across_slots
  SAVE_DATA ||--|| SENSE_MASK : unlocked_progress
  SAVE_IDENTITY ||--o| DOOR : optional_component
  SAVE_IDENTITY ||--o| DUAL_PLATE_CHARGE : optional_component
  SAVE_IDENTITY ||--o| SENSE_PICKUP : optional_component
  SAVE_IDENTITY ||--o| RESPAWN_POINT_TRIGGER : optional_component
  SAVE_IDENTITY ||--o| DIALOGUE_TRIGGER : optional_component
  SAVE_SLOT {
    int Slot "1..3"
  }
  SAVE_DATA {
    int Version "currently 1"
    int Slot
    string ScenePath
    string CheckpointId
    string CheckpointName
    string SavedUtc
    int UnlockedSenses "bitmask 0..15"
  }
  SAVED_WORLD_OBJECT {
    string Id
    bool DoorUnlocked
    bool ChargeCompleted
    bool PickupCollected
    bool CheckpointActivated
    bool DialogueCompleted
  }
  SAVE_IDENTITY {
    string Id "scene-unique stable ID"
  }
  CHECKPOINT_IDENTITY {
    string Id
  }
  SENSE_MASK {
    int Vision "1"
    int Hearing "2"
    int Touch "4"
    int Smell "8"
  }
```

`CHECKPOINT_IDENTITY` 表示同场景中作为检查点的 `SaveIdentity` 角色；图中拆出只是为了说明 `CheckpointId` 的含义，源码没有额外的 `CheckpointIdentity` 类。一个存档可以不含任何对象永久结果，槽位也可以为空。同一场景身份可能出现在多个槽位快照中。

存档文件位于 `Application.persistentDataPath/Saves/slot-1.json` 至 `slot-3.json`。写入顺序为临时文件 → 回读校验 → 替换正式文件并保留 `.bak`。读档恢复检查点、已获得感官和永久机关结果，玩家满血且感官关闭。**不保存**玩家逐帧坐标/血量、箱子位置、天气弹丸现场、结局阶段计时与本局放弃结果。详见[完整字段与恢复顺序](Docs/Architecture-DataFlow.md)。

## 游戏规则：改代码前先对齐

| 子系统 | 当前实现与边界 | 主要入口 |
|---|---|---|
| 移动 | `Update` 读输入，`FixedUpdate` 写 2D 刚体速度，斜向意图限长，疾跑是本次指令倍率 | `PlayerController`、`ActorMotor2D` |
| 视觉 | 控制呈现/视觉传感，普通世界隐藏后仍模拟；暗视觉怪物是独立区域激活规则 | `VisionPresenter`、`VisionSensor`、`EnemyBrain`、`DarknessWatcher` |
| 听觉 | 世界声源继续，玩家接收/声像/方向表现受听觉控制；噪声区共享负荷，关闭/离区渐退 | `SoundField`、`HearingSensor`、`HearingNoiseLoad` |
| 触觉 | 只改变玩家与箱子的碰撞对，以及玩家承受触觉弹幕的许可；墙门仍阻挡 | `TouchInteractor`、`PushableBox`、`TouchDamageReceiver` |
| 嗅觉 | 移动始终留时效轨迹；开启才显示，传送断开采样；固定线索独立于玩家轨迹容量 | `ScentTrailEmitter`、`ScentTrail`、`ScentMarker` |
| 怪物攻击 | 普通接触怪物与暗视觉怪物的实际实体接触危险不等同触觉弹幕；不要统一加 Touch 判断 | `ContactAttack`、`DarknessWatcher`、`Health` |
| 密码 | 四位滚动数字，错误输入保留，正确永久开门；暂停/交互由已有流程接管 | `PasswordTerminal`、`PasswordPanel` |
| 双板蓄力 | 双板同时激活且玩家在区域开触觉才增长；板失活清零；完成永久开门 | `DualPlateCharge`、`PressurePlate`、`Door` |
| 天气 | 检查点控制所属发射组；已有弹丸自然回收；第五区双板控制雨/雪/星芒外观与发射组 | `LevelProjectileActivation`、`PressurePlateWeather` |
| 叙事 | 普通字幕、对话、CG 与符号是不同流程，不能拿“全部暂停/全部打字”一刀切 | `ScreenTextPresenter`、`DialogueFlow`、`SenseUnlockFlow` |
| 结局 | 独立挑战阶段与选择，死亡重试当前阶段；全失感官后还需精神力额外确认 | `EndingBattle`、`EndingView` |

场景当前玩家 `ActorMotor2D._moveSpeed = 1.5`、`Health._maxHealth = 3`、`PlayerController._sprintMultiplier = 1.6`。**源码默认值不是场景最终值**，例如 `ActorMotor2D` 源码默认速度是 4。配置时以目标场景/Prefab/SO 中实际序列化的值为准。

### 不同“回去”的行为不同

- 普通死亡/暂停菜单重试：回当前检查点，保留能力与永久机关，感官关闭，当前箱子布局保留；`TryRetry` 复用死亡重生链。
- 读档/重新加载场景：恢复永久进度，箱子按场景初始布局；不重播新游戏开场。
- `LevelEnd`：已有同场景检查点传送，不重置生命与感官，按目标点演出提交转移。
- `RectangularWrapArea`：只做区域对边位移，保留另一轴与运动，不设置新检查点。
- 进入结局：校验四感官解锁与原机关资格，进入前可保存主关卡检查点；结局本局状态不回写覆盖关卡存档。

## 场景配置与事件追踪

在 Unity 使用 **Perception → 整理 → 场景配置导航** 找原对象。主要根层级是 `00_Systems 系统配置`、`10_Opening 开场演出`、`Player`、`Main Camera`、`World`、`40_Independent 常驻区域`、`50_UI 界面`、`90_Legacy 保留旧对象`。精确实例路径与 local fileID 见[索引](Docs/Project-Source-Index.md)。

- `Level Flow` 持有开场、重生、存档等引用；`PlayerRespawn` 不是默认挂在玩家身上的组件。
- `50_UI` 与系统根是常驻运行入口；编辑时用 Scene Visibility 隐藏，不要为看清地图禁用整个根。
- 一部分静态交互放在合并碰撞墙下，是为了保留 `Collider2D.attachedRigidbody`；整理层级不能只看美观。
- 巡逻点不放进移动怪物自己的子级。机关逻辑根与 `Visual` 子对象各管自身职责。
- `SaveIdentity` 移动改名应保留 ID，复制对象后检查重复。不要重建 GUID 来解决 Inspector 丢引用。
- `OnEnable` 订阅、`OnDisable` 退订。暂停、死亡、场景重载和取消协程都要恢复自己接管的输入/时间/音频状态。

## 策划配置工作流

请从[配置说明](Docs/DesignerConfig.md)开始。配置表将数值、文本、音效、音乐、坐标/尺寸分开筛选，技术定位列保留 `AssetPath + ObjectId + Property`，避免用重复的 GameObject 名字猜目标。

`NewValue` 是修改列，`CurrentValue` 是导出时的原值。导入前预览明确的字段差异；对象消失、属性类型不符、重复键、非法数值、资源类型不匹配或原值已变化，都应先解决再应用。坐标按字段标明本地空间/UI锚点空间，移动父对象和修改子对象局部坐标不是同一种操作。

配置表只接管既有序列化参数。创建新机关/增加数组结构/更换剧情流程/修改代码中的固定规则仍由程序完成；不能用修改表格标识符替代迁移逻辑。现有 `Level01CgTimeline`、`SfxLibrary`、`MusicLibrary` 继续作为游戏真正读取的数据源，导入写回它们，运行时不会再多读一份竞争的配置。

## 协作与验收

改动前保存清晰范围的提交。不要直接 `reset --hard`、全量覆盖场景、删除 `.meta` 或自动重跑全部旧 Setup 菜单。先从索引和真实源码确定对象/组件，再在原场景接线；专题文档若与代码冲突，以这次审读列出的差异和实际代码为依据。

| 改动范围 | 最短相关验收 |
|---|---|
| 仅文档/图 | 文件链接、Mermaid语法、字段/方法名称、来源与事实一致 |
| 配置导入 | 无修改往返、单字段修改、非法值拒绝、原值过期拒绝、Undo/备份、重开场景值保留 |
| 玩家/感官 | 未解锁不可开、快速切换无残留、暂停与失焦清输入、触觉重叠箱体不弹飞 |
| 伤害/重生 | 无敌窗口、致死只触发一次、当前检查点正确、箱子与永久状态符合上述语义 |
| 存档/场景 | 三槽、覆盖确认、损坏主文件备份回退、重复ID、新游戏/继续/结局返回标题 |
| 剧情/CG | 取消/死亡/禁用后不遗留协程、文字顺序、音频次数、原流程暂停归还 |
| 平台发布 | 目标平台真实构建和设备操作，编辑器正常不代替实机验收 |

本次完成全工程 Unity 脚本编译、Unity 实际配置导出、11 项临时资产导入/保存/Undo/重载/失败回滚验证，以及成品 Excel 的 16,379 行逐字段对照。41 张图均已解析并实际渲染，图册可离线浏览。详细证据与适用范围见[配置验证记录](Tools/Documentation/DesignerConfigValidation.md)。玩法架构结论仍基于静态审读和资源解析；原合并记录未修复，全流程通关和目标平台构建未在本次工作中验收。
