> 2026-10-22 主工程已按用户选择接入HECAI-FINAL，但怪物与教学/计时例外以 [当前架构](CurrentArchitecture.md) 和 [接入说明](HecaiFinalIntegration.md) 为准。下文源分支历史验证不等于本次验收；CurrentArchitecture已整理，旧损坏说明仅指源快照。

# 剧情、漫画演出与结局：程序交接

本章基于 **2026-10-22「分支FX」工作树中的源码和序列化资产** 编写。面向接手剧情流程、CG、对白和结局的程序同学；文中的类名、字段名和方法名均对应现存代码。这里描述的是 Unity `MonoBehaviour` 组合及普通 C# 数据类，没有使用 Unity Entities/DOTS。

本次完整阅读 `Assets/Scripts/Ending`、`Level01`、`Level02`、`Level03`、`Level04` 内的 **30 个 C# 文件**，并追读它们依赖的感官解锁与检查点传送接口。工程中不存在 `Assets/Scripts/Presentation` 目录：表现职责分别位于 `UI`、`Opening`、各关目录及 `Ending`。开场、通用 UI 和音频另见本套交接文档相应章节。

这是一份剧情源码静态审读结果；本次工程编译与配置工具验证不代替剧情 Play Mode、旧菜单检查或构建验收。图中的实线引用表示代码字段或真实调用关系；**组件有代码 ≠ 主场景正在使用它**。尤其是旧第三章入口演出，必须结合场景实际引用检查。三份正式场景与全部 Prefab 的真实组件路径 / File ID 请对照 [工程源码与接线索引](Project-Source-Index.md)；面向策划的可编辑配置入口见 [DesignerConfig](DesignerConfig.md)。

## 1. 先把三个边界分清

1. **玩法状态**：`SenseController` 管感官，`PlayerRespawn` 管检查点和传送，`Health` 管生命，`DialogueTrigger.IsCompleted` 保存一次性剧情结果。
2. **流程持有者**：`SenseUnlockFlow` 持有拾取暂停与待提交拾取物，`PlayerRespawn` 持有检查点过渡，`DialogueFlow` 持有会话，独立结局由 `EndingBattle` 持有。
3. **表现播放器**：漫画、CG、字幕、符号和装饰雨负责画面与播放进度；它们不应另建存档、再传送一次玩家或复制感官状态。

| 流程 | 调用入口 | 暂停 / 提交的持有者 | 关卡专用表现 |
| --- | --- | --- | --- |
| 首次视觉拾取 | `SenseUnlockFlow.TryBegin` | `SenseUnlockFlow`；`RevealWorld` 或正常结束时提交 | `Level01VisionCgSequence` → `Level01CgTimelinePlayback` |
| 庭院到雪地 | `PlayerRespawn.TryTransfer` | `PlayerRespawn`；漫画完成并检查有效后 `CommitTransfer` | `Level02SnowEntranceSequence` |
| 狐狸假门坠落 | 同上 | 同上；成功提交后才计坠落 | `Level03FallComicSequence` + `Level03FoxStory` |
| 狐狸关到工厂 | 同上 | 同上；落地之后另申请原会话 | `Chapter04EntranceComicSequence` + `FactoryArrivalStory` |
| 正式进入结局 | `EndingEntrance.OnTriggerEnter2D` | 入口先设检查点 / 必要时保存，再切独立场景 | `EndingView.Introduction` |
| 结局死亡、放弃、结算 | `EndingBattle` | `EndingBattle` 自有阶段与暂停 | `EndingView` + 好 / 坏结局 CG |

### 总体 UML

```mermaid
classDiagram
    class SenseUnlockFlow {
        -SensePickup _pending
        -bool _committed
        +TryBegin(pickup, kind, enableOnPickup) bool
        -Commit()
        -RollBack()
    }
    class SenseUnlockPresentation {
        +Play(index, messages) bool
        +PlayReverse(index) bool
        +RevealWorld event
        +Completed UnityEvent
    }
    class Level01VisionCgSequence {
        +Begin() bool
        +Tick(deltaTime)
        +Cancel()
        +RevealRequested bool
        +FinishedNormally bool
    }
    class Level01CgTimelinePlayback {
        +Tick(delta)
        +Dispose()
        +CommitRequested bool
    }
    class Level01CgTimeline
    class Level01CgLayout {
        <<static>>
        +Build(timeline, index, time, screen, frames)
    }
    class PlayerRespawn {
        +TryTransfer(player, destination, source) bool
        -CommitTransfer(destination)
        -EndCheckpointTransition()
    }
    class CheckpointTransferSequence {
        <<abstract>>
        +CanPlay(source) bool
        +OnStarted(source)
        +PlayBeforeCommit(source) IEnumerator
        +OnCommitted(source)
        +ResolveMessages(source, fallback)
        +Clear()
    }
    class ICheckpointTransferStory {
        <<interface>>
        +OnTransferCommitted(source)
        +GetTransferMessages(source, fallback)
    }
    class Level02SnowEntranceSequence
    class Level03FallComicSequence
    class Chapter04EntranceComicSequence
    class Level03FoxStory
    class FactoryArrivalStory
    SenseUnlockFlow --> SenseUnlockPresentation : 订阅提交与完成
    SenseUnlockPresentation --> Level01VisionCgSequence : Begin / Tick
    Level01VisionCgSequence *-- Level01CgTimelinePlayback : 临时播放器
    Level01VisionCgSequence --> Level01CgTimeline : 序列化资产
    Level01CgTimelinePlayback --> Level01CgLayout : 共享计算
    Level01CgTimelinePlayback --> Level01CgTimeline : 只读配置
    PlayerRespawn --> CheckpointTransferSequence : 目标点组件
    CheckpointTransferSequence --> ICheckpointTransferStory : _story
    CheckpointTransferSequence <|-- Level02SnowEntranceSequence
    CheckpointTransferSequence <|-- Level03FallComicSequence
    CheckpointTransferSequence <|-- Chapter04EntranceComicSequence
    ICheckpointTransferStory <|.. Level02SnowEntranceSequence
    ICheckpointTransferStory <|.. Level03FoxStory
    ICheckpointTransferStory <|.. FactoryArrivalStory
```

源码：[SenseUnlockFlow](../Assets/Scripts/World/SenseUnlockFlow.cs)、[SenseUnlockPresentation](../Assets/Scripts/UI/SenseUnlockPresentation.cs)、[PlayerRespawn](../Assets/Scripts/Player/PlayerRespawn.cs)、[CheckpointTransferSequence / ICheckpointTransferStory](../Assets/Scripts/World/CheckpointTransferSequence.cs)。

### 本次已核对的正式场景接线

以下取自当前场景 YAML 的组件块，并与 [源码 / 场景索引](Project-Source-Index.md) 的层级路径对照；是磁盘静态接线证据，仍需 Unity 实际运行检查引用有效性。

| 场景 / 对象 | 组件 local fileID | 已核对接线 |
| --- | --- | --- |
| GameScenes / `10_Opening 开场演出/Level01 Vision CG` | `1621056950` | `Level01VisionCgSequence._timeline` 指向当前 `Level01CgTimeline.asset`（GUID `458756f0581043bc9b21f7ce33ef6f27`）；`_comicIntro=1907101701` 为兼容分支引用 |
| GameScenes / `00_Systems 系统配置/Level Flow/respawn1/Player Respawn Point (1)` | `9180202601` | 雪行序列 `_story` 引用自身，源出口 `1930705792`；前缀句数 1 |
| GameScenes / `00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2)` | `880318040001` / `880318040010` | 工厂漫画 `_story` 指向同点 `FactoryArrivalStory`；二者 `_source` 均为 `270821398`；故事 `_completion=880318040023` |
| GameScenes / `40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口` | `1687930566` | `_respawn=1508458338`、`_requiredCharge=2053920872`、`_departureNarration=2068192463`；已配置两段离厂文字 |
| EndingScene / `00_Flow 结局流程` | `682360644` | `_view=1274092027`、`_barrage=1184278857`、`_symbols=1403586675`；三段 60 秒、完整四感官 5 次继续、空走 3 秒 |
| EndingScene / `50_UI 结局界面` | `1274092027` | 好 CG GUID `cbfd0849f50cec24db1172caed70d531`；坏 CG GUID `4461003eb694cf143b1e56f35e59ec83`；四个 BirthMoment Clip 和 `_noSelfCg` 均为空；`_projectileDeathText` 为空 |

场景索引未列出正式三场景中的 `Chapter03EntranceSequence` 组件实例；不要把仍保留的源码类误记为当前已接入的第三章入口演出。

## 2. 剧情数据 ER：配置资产、引用和完成记录

这里的 ER 图表达 Unity 序列化关系及运行期所有权，并非数据库表。`Shot`、`Panel`、`Pattern`、`BirthMoment`、`LayerEntry` 都是宿主内嵌的 `[Serializable]` 类型；只有 `Level01CgTimeline` 是此模块自建的 `ScriptableObject`。纹理、视频、Prefab、`DialogueTrigger` 是引用对象，不是被复制进记录的正文。

```mermaid
erDiagram
    LEVEL01_VISION_SEQUENCE }o--o| LEVEL01_CG_TIMELINE : references
    LEVEL01_CG_TIMELINE ||--o{ SHOT : ordered_shots
    SHOT }o--o| TEXTURE2D : primary_image
    SHOT }o--o| TEXTURE2D : secondary_image
    SHOT ||--o{ NORMALIZED_RECT : custom_panels
    ENDING_BARRAGE ||--o{ PATTERN : ordered_channels
    ENDING_VIEW ||--o{ BIRTH_MOMENT : ordered_birth_narration
    BIRTH_MOMENT }o--o| VIDEO_CLIP : optional_media
    ENDING_VIEW }o--o| GOOD_ENDING_PREFAB : references
    ENDING_VIEW }o--o| BAD_ENDING_PREFAB : references
    GOOD_ENDING_PREFAB ||--o{ LAYER_ENTRY : configured_layers
    CHAPTER04_SEQUENCE ||--|{ COMIC_PANEL : requires_nine
    COMIC_PANEL }o--|| TEXTURE2D : original_panel
    FOX_STORY }o--o{ DIALOGUE_TRIGGER : completion_tokens
    SNOWMAN_DIALOGUE }o--o{ DIALOGUE_TRIGGER : completion_tokens
    FACTORY_STORY }o--o| DIALOGUE_TRIGGER : completion_token
    DIALOGUE_TRIGGER ||--o| SAVE_IDENTITY : stable_identity
    SAVE_IDENTITY ||--o{ SAVED_WORLD_OBJECT : captured_state
    SHOT {
        bool Enabled
        string Name
        enum Effect
        string Subtitle
        bool Quotes
        float Duration
        bool CommitVision
    }
    PATTERN {
        flags Sense
        float Interval
        float SpeedRatio
        float DiameterRatio
        float HitRatio
        float WarningSeconds
    }
    BIRTH_MOMENT {
        flags Sense
        string Text
    }
    COMIC_PANEL {
        int Page
        Rect Bounds
        float RevealAt
    }
    LAYER_ENTRY {
        flags Sense
        bool BaseLayer
        bool RevealAfterSenses
        float Delay
        float FloatAmplitude
    }
```

剧情完成令牌使用已有 `DialogueTrigger`，常见配置是 **关闭其 Collider，保留组件及 `SaveIdentity` 启用**。这些记录不是要求玩家再碰一次的额外触发区。复制记录对象后若 GUID 对应资源正常但 `SaveIdentity.Id` 重复，存档结果仍会混淆；不要通过随意重建 ID“修好”旧档。

## 3. 第一关视觉 CG：当前权威配置是 Timeline

核心源码：[Level01CgTimeline](../Assets/Scripts/Level01/Level01CgTimeline.cs)、[Level01CgTimelinePlayback](../Assets/Scripts/Level01/Level01CgTimelinePlayback.cs)、[Level01CgLayout](../Assets/Scripts/Level01/Level01CgLayout.cs)、[Level01VisionCgSequence](../Assets/Scripts/Level01/Level01VisionCgSequence.cs)、[Level01ComicSequence](../Assets/Scripts/Level01/Level01ComicSequence.cs)。

### 3.1 谁驱动谁

`SenseUnlockPresentation.Update` 使用 `Time.unscaledDeltaTime` 推进表现；到 `Step.VisionCg` 才调用 `Level01VisionCgSequence.Tick`。关卡 CG 没有第二个 `Update` 时钟，也不修改 `Time.timeScale`、玩家移动、存档或感官。

当 `_timeline != null` 时，`Begin()` 直接走 `BeginEditableTimeline()`，旧 `_burstMessages`、漫画字段、手图材质以及 `_afterVisionMessages` 不再决定实际编排。播放器在运行时创建独立 Overlay Canvas（排序 `32702`），用原字幕的字库和材质作为风格，字幕整句显示。它不是 Unity Timeline 包的 `PlayableDirector`，而是本项目自己的 SO 列表播放器。

```mermaid
sequenceDiagram
    participant Pickup as SensePickup
    participant Flow as SenseUnlockFlow
    participant Presentation as SenseUnlockPresentation
    participant CG as Level01VisionCgSequence
    participant Playback as Level01CgTimelinePlayback
    participant Senses as SenseController
    Pickup->>Flow: TryBegin(pickup, Vision, enableOnPickup)
    Flow->>Flow: 记录旧暂停状态，暂停世界和音频
    Flow->>Presentation: Play(0, pickup.UnlockMessages)
    Presentation->>Presentation: 黑幕，可选前奏，可选符号
    Presentation->>CG: Begin()
    CG->>CG: Timeline.Validate(out error)
    alt 配置有效
        CG->>Playback: new(timeline, host, text.Label)
        loop 每个非缩放帧
            Presentation->>CG: Tick(unscaledDeltaTime)
            CG->>Playback: Tick(delta)
            Playback-->>CG: CommitRequested 锁存
            CG-->>Presentation: RevealRequested
            opt 首次请求提交
                Presentation-->>Flow: RevealWorld
                Flow->>Senses: Unlock + 可选 TrySetEnabled
            end
        end
        CG-->>Presentation: IsComplete + FinishedNormally
        Presentation-->>Flow: Completed
        Flow->>Flow: 必要时兜底 Commit，恢复旧暂停状态
    else 无效或中途取消
        Presentation-->>Flow: Completed 且 FinishedNormally=false
        Flow->>Flow: 未提交时 RestoreAfterCanceledUnlock
        Flow->>Flow: 恢复旧暂停状态
    end
```

注意提交和露出世界是两个时间点：`Shot.CommitVision` 进入该项即被锁存；`RevealWorld` 项还会强制 `CommitVision=true`。提交后，黑幕仍可遮住已开启视觉的世界，直到 `BackdropOpacity` 淡至零。**已提交后的取消不会撤回感官解锁**；`SenseUnlockFlow.RollBack()` 只恢复尚未提交的待拾取物。

### 3.2 当前资产内容

实际资产：[Assets/Data/Level01/Level01CgTimeline.asset](../Assets/Data/Level01/Level01CgTimeline.asset)。以下数值来自本次磁盘文件，不是脚本默认值：

| 顺序 | 当前名称 / 效果 | 秒数 | 提交视觉 |
| --- | --- | ---: | --- |
| 1 | 彩色触光 CG / `Still` | 6.2 | 否 |
| 2 | 漫画 1·左页逐格 / `PanelsLeft` | 8.5 | 否 |
| 3 | 漫画 2·右页逐格 / `PanelsRight` | 6 | 否 |
| 4 | 漫画 3·从上到下 / `PanDown` | 10 | 否 |
| 5 | 手·从暗到亮 / `Crossfade` | 7 | 是 |
| 6 | CG 后旁白·可删除 / `Black` | 7.883333 | 否 |
| 7 | 揭开实际庭院 / `RevealWorld` | 2 | 是，外层只提交一次 |

当前七项全部启用，总时长约 **47.583 秒**；这只是列表时长，不含外层黑幕 / 符号。资产 `_playPickupPrelude: 0`，`_playVisionSymbol: 1`；画面范围 `0.8`、字幕大小 `32`、淡金色。名称中的“可删除”不等于已禁用，第六项目前仍会播放。

### 3.3 配置字段与确定性布局

`Shot` 保存启用、名称、效果、主图 / 次图、完整字幕、是否包引号、时长、淡入淡出、逐格间隔 / 渐显、渐变开始 / 时长、自定义分格矩形和视觉提交标记。`Validate()` 要求至少一项启用；普通图项必须有图；`Crossfade` 必须有次图；自定义分格必须位于原图 `0..1` 范围且宽高为正。

| `Effect` | `Level01CgLayout.Build` 的行为 |
| --- | --- |
| `Still` | 图片全屏范围内等比 Fit，按项淡入淡出 |
| `PanelsLeft / PanelsRight` | 启用列表中相邻配对页共用双页尺度；后页出现时前页可保持完整；分格用 UV 显示 |
| `PanDown / PanUp` | 固定 16:9 取景窗口，沿长图 UV 平移；不移动游戏相机 |
| `Crossfade` | 两图 alpha-over 合成；暗图透明度修正避免亮图淡出又漏出暗手 |
| `Black` | 不绘制图片，黑场字幕移至中部 |
| `RevealWorld` | 不绘制图片，运行时黑幕透明度按 `1-Ease(progress)` 降低 |

分格坐标以原图左上为原点，UI UV 左下为原点，转换使用 `1-r.yMax`。空分格列表使用 `DefaultPanels`；列表顺序就是出现顺序。`Playback.Tick` 每帧最多推进一个启用项，卡顿不会在同一帧跳过多张画面，但也不保留上一项超出的时间，因此实播可略长于标称总时长。字幕使用 `maxVisibleCharacters=int.MaxValue`，不是逐字效果。

### 3.4 旧播放器仍在代码中

`_timeline == null` 时 `Level01VisionCgSequence` 走兼容状态机：

```mermaid
stateDiagram-v2
    [*] --> PortraitFadeIn
    PortraitFadeIn --> BurstText
    BurstText --> ComicIntro: 漫画可开始
    BurstText --> HandsFadeIn: 无漫画或Begin失败
    ComicIntro --> ComicToPortrait: 第三页及字幕完成
    ComicToPortrait --> HandsHold
    HandsFadeIn --> HandsHold
    HandsHold --> HandsLight: 请求提交视觉
    HandsLight --> GardenReveal: 手图与字幕完成
    GardenReveal --> Completed: 无后置旁白
    GardenReveal --> AfterVisionBlackout: 有后置旁白
    AfterVisionBlackout --> AfterVisionText
    AfterVisionText --> AfterVisionReveal
    AfterVisionReveal --> Completed
    PortraitFadeIn --> Cancelled: 引用失效或字幕中断
    ComicIntro --> Cancelled: 子漫画取消
```

旧 `Level01ComicSequence` 优先要求 `_pages` 中三张完整原稿；只要配置了 `_pages` 就不能缺图后偷偷回退到旧拆层。完全未配原稿时才要求 14 个画格、4 个人物、3 个地板切片。三页分别是左页四格、右页上下两格、庭院长图；页尾会等待父级传入的 `waitForPageText`。临时画布 `32700`，与父级共享非缩放时钟。`Cancel()` 隐藏，`OnDestroy` 销毁临时 Canvas。

这一兼容分支适合识别旧场景，不应把它的硬编码字幕重新当作当前 Timeline 资产的权威来源。

### 3.5 可视编排编辑器

[Level01CgTimelineWindow](../Assets/Scripts/Level01/Editor/Level01CgTimelineWindow.cs) 菜单：`Perception/第一关 CG 编辑器`。

- 从已加载 `Level01VisionCgSequence._timeline` 读取真实绑定，优先 `GameScenes`；可以连接已有默认资产。
- 启用、拖序、添加、复制、删除、图片导入、自定义分格、字幕、时长、前奏 / 符号开关都直接编辑 SO。
- `DrawPreviewStage` 与游戏共用 `Level01CgLayout.Build`，预览世界揭幕只画示意格，不执行实际解锁 / 存档 / 输入。
- `EditorApplication.isPlayingOrWillChangePlaymode` 时锁定修改；支持 Undo，资产保存和场景保存是两个按钮。
- “附近额外文字”会直接修改场景真实 `DialogueTrigger` 或拾取前奏；默认筛选视觉拾取物附近 20 单位，也能显示全场景。这里不是 Timeline 的嵌入子数据，改完必须保存场景。
- 导入 PNG/JPG 会复制到 `Assets/Art/Level01/TimelineImported`，使用唯一资产路径，统一无 mipmap / Clamp / Bilinear 等导入参数；不会移动外部源文件。
- 编辑器 `OnDisable` 成对注销 Undo、编辑器更新、场景打开、Play 状态事件。

## 4. 检查点漫画扩展：先完成演出，再成功落地

`CheckpointTransferSequence` 是抽象基类；目标检查点最多通过 `TryGetComponent` 取得一个序列。`_story` 必须是同场景、启用且实现 `ICheckpointTransferStory` 的 `MonoBehaviour`。它可以引用自身（雪地入口）或另一剧情组件（狐狸 / 工厂），不能仅因“这个类实现了接口”就假定接线正确。

```mermaid
sequenceDiagram
    participant Exit as LevelEnd
    participant Respawn as PlayerRespawn
    participant Presenter as CheckpointTransitionPresenter
    participant Seq as CheckpointTransferSequence
    participant Story as ICheckpointTransferStory
    Exit->>Respawn: TryTransfer(player, destination, source)
    Respawn->>Seq: CanPlay(source)
    Respawn->>Respawn: IsTransitioning=true，暂停世界 / 音频
    Respawn->>Seq: OnStarted(source)
    Respawn->>Presenter: Cover(settings)
    Respawn->>Seq: PlayBeforeCommit(source)
    alt 序列正常且源 / 目标 / 玩家仍有效
        Respawn->>Respawn: CommitTransfer(destination)
        Note over Respawn: 新检查点、传送、清交互、断嗅觉线、镜头同步
        Respawn->>Seq: OnCommitted(source)
        Seq->>Story: OnTransferCommitted(source)
        Respawn->>Seq: ResolveMessages(source, settings.Messages)
        Seq->>Story: GetTransferMessages(source, fallback)
        Story-->>Respawn: 当次文案快照
        Respawn->>Presenter: ShowMessages(settings, messages)
        Respawn->>Presenter: Reveal(settings)
    else 取消 / 中途失效 / 死亡
        Note over Respawn: 不传送，不计剧情完成
    end
    Respawn->>Respawn: EndCheckpointTransition()
    Respawn->>Seq: Clear()
    Respawn->>Respawn: 恢复此前Time.timeScale和AudioListener.pause
```

`CanPlay` 是查询；反馈要在 `OnStarted` 播，避免重复碰撞、无效请求也响音效。`OnCommitted` 只在 `FinishedNormally`、组件和源仍有效时转发剧情成功；`ResolveMessages` 会复制成 `List<string>`，防止后续剧情状态改变当次转场文字。`Clear()` 是正常完成和取消共用的清理入口。

普通死亡、读档、Retry、普通区域循环不应复用这些关卡漫画。假岔路确实再次通向同一个检查点时，`playSequence=true` 可允许再次播放；不是“一到相同检查点就无条件跳过”。

### 4.1 庭院 → 雪地

[Level02SnowEntranceSequence](../Assets/Scripts/Level02/Level02SnowEntranceSequence.cs) 同时继承序列并实现故事接口：只接受 `_source`；要求 `_settings.PlayTransition`、原 Presenter、原黑幕、雪地图和 Sfx 库有效。

播放顺序是 `Cover → ClosingText → ArtFadeIn → PanUp → TopHold → ArtFadeOut → BlackHold → CompleteBlack`。原 `RespawnTransition.Messages` 的前 `_messagesBeforeCg` 句先完整播完，CG 后通过 `GetTransferMessages` 剔除已经播过的前缀，剩余冬天文字由原流程播放。成功提交后状态记为 `WinterText`。

风声是该运行时 Canvas 上的独立 `AudioSource`，`ignoreListenerPause` 允许穿过本次转场暂停；音量乘 `_transitionCover.alpha`，随着最后原黑幕揭开自然退去。CG 结束先禁用 Canvas 渲染，声部留到原过渡最终 `Clear()`。取景只平移原 `Image`，不移动相机、不翻转原图。

### 4.2 雪人三轮提示与听觉独白

[Level02SnowmanDialogue](../Assets/Scripts/Level02/Level02SnowmanDialogue.cs) 继承 `NpcDialogueOverride`。`CompletedCount` 从 `_completedConversations` 开头连续完成的记录计算，未完成处即停止；当前提示依次为“寻着歌声的方向去。”“不要过于深入山林”“不要相信门卫的谎言”。

会话开始时锁存阶段及听觉是否开启；关闭听觉使 `_heardWholeConversation=false`，即使后来重新打开也不能把本轮视为完整听过。只有 `ConversationEnded(completed=true)`、全程听觉有效、阶段没有变化时才 `MarkCompleted()`。未开听觉显示省略号仍由通用 `DialogueFlow` 决定，不消费剧情阶段。

[Level02HearingMonologue](../Assets/Scripts/Level02/Level02HearingMonologue.cs) 只在听觉由未解锁变已解锁、原 `SenseUnlockFlow.IsPresenting=true` 且没有 `SaveSession.PendingLoad` 时挂起。等解锁演出结束、玩家活着、时间恢复、没有其他会话才 `TryBeginRegion`；原会话接受后即撤销 pending，Esc 取消也不会逐帧重新抢暂停。死亡 / 禁用取消挂起；继续旧档不会补播。

[Level02SnowOwlDialogueAudioFeedback](../Assets/Scripts/Level02/Level02SnowOwlDialogueAudioFeedback.cs) 观察 `DialogueFlow.LineRevision` 和 **完全匹配的 `_line`**，只有该句真实进入阅读态且 `GameplayAudioDirector.CanPlayUi/CanHear` 成立才播第一声。第一声成功后，非缩放时钟间隔 `_callSpacingSeconds`（默认 3.4 秒）播第二声。换句、听觉失效、换 Sfx 引用或禁用都停 owner 声部；不要只改对白正文忘记此匹配字段。

## 5. 狐狸关：完成记录驱动阶段，不按死亡次数猜剧情

源码：[Level03FoxStory](../Assets/Scripts/Level03/Level03FoxStory.cs)、[Level03FallComicSequence](../Assets/Scripts/Level03/Level03FallComicSequence.cs)、[Level03FoxChant](../Assets/Scripts/Level03/Level03FoxChant.cs)、[Level03FoxPortraitFraming](../Assets/Scripts/Level03/Level03FoxPortraitFraming.cs)。

### 5.1 状态数据与实际推进

`Level03FoxStory` 继承 `NpcDialogueOverride`，同时实现 `ICheckpointTransferStory`。主要记录：三次 `_falls`、首次见面 `_metFox`、最终对话 `_foxFinalDialogue`、真气味独白 `_scentClue`、离开警告 `_lastWarning`。`FallCount` 是前三个已完成记录中最大的索引 + 1，正常流程顺序填充；不是物理坠落 / 玩家死亡计数器。

```mermaid
flowchart TD
    Meet[首次与狐狸会话] --> MarkMet[标记 metFox 并停本狐狸持续歌声]
    MarkMet --> F0[FallCount 0：建议中门]
    F0 --> Fall1[假门成功 CommitTransfer，标记 falls 0]
    Fall1 --> F1[FallCount 1：再会配乐，改口右门]
    F1 --> Fall2[第二次成功落地，标记 falls 1]
    Fall2 --> F2[FallCount 2：改口左门]
    F2 --> Fall3[第三次成功落地，标记 falls 2]
    Fall3 --> F3[FallCount 3：最终对白]
    F3 --> Final[全程听觉且完整会话，标记 foxFinalDialogue]
    Final --> NearScent[嗅觉开启且进入真路径距离阈值]
    NearScent --> Clue[TryBeginRegion，完成 scentClue]
    Clue --> Armed[记录离开原点及 PositionRevision]
    Armed --> Warning[实际走远且仍能听见狐狸，申请警告 NPC 会话]
    Warning --> Done[全程听觉且完整结束，标记 lastWarning]
    Warning --> Armed[取消或未完整听见，重新记录离开起点]
```

假门需要在 `_falseBranches` 列表中。成功回调同一帧最多计一次；取消漫画不计数；前三次按记录依次 `MarkCompleted`，第四次不会额外增长。`GetTransferMessages` 第一轮保留 fallback，第二 / 三轮返回对应恼怒独白，避免修改共享 `RespawnTransition.Messages`。

与狐狸一开始交谈就标记 `_metFox`，不要求全程听完；它只用于见面状态和停歌。最终对白 / 最后警告则要求完整会话和全程听觉有效。复会配乐只在 `FallCount==1`、不是警告会话、能听见时请求；会话结束或禁用释放。

### 5.2 真路线和访问门控

只有三次坠落、最终对白完成、嗅觉开启、`_trueScentPath` 有效并靠近 `ClosestPoint()` 时才请求独白；默认阈值 `.35` 世界单位。`_scentStartedThisVisit` 防止取消后原地马上重播，必须离开阈值加 `.1` 的范围再回来；普通暂停和关感官不算离开访问。

`PlayerRespawn.PositionRevision` 改变表示发生了重生 / 传送 / 位置流程，组件据此清理本次访问，并重设离开起点。警告要求从 `_departureOrigin` 真正移动至少 `_departDistance`（默认 `.15`），且距狐狸不超过 `_warningHearingDistance`（默认 `8`）、听觉有效、没有其他会话、时间正常。不能用传送位移假装玩家走向出口。

旧档兼容仅在 `Awake` 缓存条件：存档来自当前场景、已有嗅觉、七个记录都有唯一稳定 ID、旧档中完全没有这些本章记录。等原读档结束、`LevelFlow.Playing` 且非传送 / 重生才只补“至少掉过一次”，不猜第二 / 三次或会话历史。这是嗅觉唯一拾取点在洞底的兼容下限，不是常规恢复策略。

### 5.3 假路坠落漫画

`Level03FallComicSequence` 只接受 `_sources` 列出的原 `LevelEnd`。`OnStarted` 在原黑幕覆盖前播放 `_fractureAudio`，`PlayBeforeCommit` 只重置图像，保留冰裂尾音。画面是 **一个全页 `RawImage`**，默认 `.35 + 4.5 + .35` 秒、安全区最多 `80%` 并保留 inset；不拆格、不平移、不裁掉跨格人物。

每次假路成功进入都会播放，不保存“漫画已播”开关。组件自己不计坠落，不管理暂停或传送；运行期 Canvas 排序 `32701`。`_generation`、源出口和组件有效性共同控制协程，禁用 / 源失效 `Clear()` 会停音并隐藏。

### 5.4 地图内吟唱和共用立绘

`Level03FoxChant` 是地图内字幕 / 音频观察者。必须是指定 `_entryCheckpoint`、实际走入 `_entryArea`、未见过狐狸、听觉有效、原歌声循环、玩家可操作、普通字幕和对话空闲，才触发本场景一次四句诗。`_entryTriggered` 不在 `Cancel` 中重置，因此死亡取消后本场景不会重新触发。

它给 `_lyrics` 配置整句淡入 / 停留 / 淡出。距离远时用 `_entryChantCue` owner 循环声，近狐狸时停额外声部，让既有世界声源承担声音。普通剧情 / 暂停等使其 `Suspend()`：清当前句，保留句索引，恢复后从该句重新淡入；见面、死亡或离开指定检查点则 `Cancel()`。没有修改玩家移动或获取新的暂停。

`Level03FoxPortraitFraming` 在 `LateUpdate`（执行顺序 `200`）只针对本狐狸会话的右侧 NPC Image 保存并调整布局；默认占父宽 `.25`、靠右下。换图片比例 / 画布大小 / 引用才重新写布局，离开会话、禁用、销毁恢复原锚点 / pivot / 位移 / 尺寸 / 缩放。它不更改主角立绘，也不负责对白内容。

### 5.5 旧第三章入口演出仍保留类

[Chapter03EntranceSequence](../Assets/Scripts/Level03/Chapter03EntranceSequence.cs) 是另一条历史演出路线：`RespawnTransition.Chapter03Entrance` 可被 `PlayerRespawn` 读取，黑幕覆盖后 `Play()`，完成后才提交传送。类中保留雪地取景、狐狸逐字吟诗、风声 / 吟唱声部、配乐续接与取消清理。

项目规则要求已移除二到三专用入口 UI 和场景引用；**类仍存在不能证明它在当前场景播放**。重新挂回 `_chapter03Entrance` 就可能恢复旧重复演出。正常地图内吟唱和假门坠落漫画是上面两套独立功能，不应一起删。

## 6. 第三关真正出口 → 工厂

源码：[Chapter04EntranceComicSequence](../Assets/Scripts/Level04/Chapter04EntranceComicSequence.cs)、[FactoryArrivalStory](../Assets/Scripts/Level04/FactoryArrivalStory.cs)。

`Chapter04EntranceComicSequence.Panel` 保存 `Texture`、页码 `Page`、PSD 左上坐标矩形 `Bounds` 和该页相对出现时间 `RevealAt`。`AssetsReady()` 明确要求 **9 个非空 Panel**、页码 1/2、尺寸为正、页尺寸为正。它按配置位置和 `RevealAt` 出现，不在运行时根据图像内容自动识别漫画阅读方向；RTL 的正确性取决于真实资产排布和时间配置。

源码默认双页尺寸 `2101×3162`、页间距 `70`；**当前 GameScenes 已覆盖为 `1079×1625`、页间距 `36`**，对应后来完整原稿切出的九格。第一页 `12` 秒、第二页 `19` 秒，另有整体淡入 `.4` / 淡出 `.45`。双页从一开始使用同一 Fit，第二页加入时第一页不跳位。漫画内文字已经在纹理里，不由程序拆字 / 重做气泡。

`OnStarted` 捕获 `_hideCanvases` / `_hideOverlays` 的启用状态，只隐藏表现。正常漫画完毕先保留 focus 到整个原检查点过渡结束 `Clear` 再归还；取消立即还原。不要把承载转场、存档或控制器逻辑的整个根对象放进隐藏列表。

```mermaid
sequenceDiagram
    participant Respawn as PlayerRespawn
    participant Comic as Chapter04EntranceComicSequence
    participant Story as FactoryArrivalStory
    participant Dialogue as DialogueFlow
    participant Player as 玩家
    Respawn->>Comic: OnStarted / PlayBeforeCommit
    Comic-->>Respawn: 两页漫画正常结束
    Respawn->>Respawn: CommitTransfer 到工厂入口
    Respawn->>Comic: OnCommitted(source)
    Comic->>Story: OnTransferCommitted(source)
    Story->>Story: 未完成 completion 时挂起 arrival
    Comic->>Story: GetTransferMessages
    Story-->>Comic: 此出口返回空列表
    Respawn->>Respawn: 原黑幕揭开，结束过渡
    Story->>Dialogue: TryBeginRegion(completion, 三句主角台词)
    Dialogue-->>Story: 完整完成，令牌 IsCompleted
    Story->>Story: 等待进入 titleArea
    Player->>Story: 实际走入主厂区局部矩形
    Story->>Story: 显示章节标题，移动继续
```

`FactoryArrivalStory` 执行顺序 `-200`，在原传送归还控制后的下一次 Update 尽早接入已有 `DialogueFlow`。`_completion` 是一次性完成令牌，其区域碰撞应关闭。正文默认三句“有人吗”“（好像没人回话呢）”“（唉，还是要自己寻找离开这里的方法）”；会话接受后组件标记自己拥有该会话，死亡 / 禁用时只取消这次拥有的会话。

三句完整结束后恢复正常移动，等待玩家进入相对于 **该检查点 Transform** 的 `_titleArea`；计算是 `transform.InverseTransformPoint(player.position)`，不是全局固定矩形。默认标题“雨幕如帘，檐下幽暗”、字号 `76`、淡金、独享无描边材质。标题可读条件失效时隐藏并暂停标题时钟，恢复后继续，不另加暂停。运行时 Canvas `1200`，销毁时释放 Canvas 和私有标题材质。

## 7. 独立结局入口：只带进场意图，不带普通关卡对象

[EndingEntrance](../Assets/Scripts/Ending/EndingEntrance.cs) 挂 Trigger；实际玩家必须来自非 Trigger Collider 的 `attachedRigidbody`，存活、控制器启用、当前时间正常、确实与入口重叠。可选 `_requiredCharge` 若配置则必须完成。

1. `CanEnter(senses)` 检查四感官 **已解锁**，不要求进门瞬间四感官都开启。
2. 检查 `Application.CanStreamedLevelBeLoaded(_scenePath)`；默认路径是 `Assets/Scenes/EndingScene.unity`。
3. 必须显式引用 `_respawn` 和 `_checkpoint`，通过 `TrySetRespawnPoint` 登记结局前普通关卡检查点。
4. `SaveSession.Slot > 0` 才对该槽保存，失败会提示并停止进入；未选槽不替玩家选择或覆盖。
5. 禁用玩家控制器、记录此前时间 / 音频状态，暂停，非缩放淡黑，完整等待 `_departureMessages` 队列。
6. 加载独立 EndingScene；普通关卡对象不被 `DontDestroyOnLoad` 带过去。独立结局不会把放弃感官 / 结局血量覆盖回普通关卡存档。

取消入口演出时 `OnDisable` 停协程、清离场字幕、恢复控制器、旧暂停值和遮幕。`Enter()` 正常切场前显式设 `Time.timeScale=1` / `AudioListener.pause=false`；这与取消时恢复旧值是两个路径。

## 8. 结局 UML 与状态机

核心源码：[EndingBattle](../Assets/Scripts/Ending/EndingBattle.cs)、[EndingBarrage](../Assets/Scripts/Ending/EndingBarrage.cs)、[EndingProjectile](../Assets/Scripts/Ending/EndingProjectile.cs)、[EndingView](../Assets/Scripts/Ending/EndingView.cs)。

```mermaid
classDiagram
    class EndingBattle {
        +CurrentPhase Phase
        +Result Outcome
        +Segment int
        +ContinueCount int
        +DeathCount int
        +Retained SenseKind
        +CanTakeHits bool
        +ContinueAfterDeath()
        +ChooseAbandon()
        +Abandon(kind)
        +CompleteCourse()
        +ReturnToTitle()
    }
    class EndingBarrage {
        -List~EndingProjectile~ _active
        +ResetSegment(grace)
        +AdvanceStage()
        +ShatterSense(kind)
        +AscendAll()
        +Clear()
    }
    class EndingProjectile {
        +Kind SenseKind
        +IsHarmless bool
        +Launch(battle, kind, velocity, diameter, hitRatio, warning, lifetime, color, spin)
        +ConfigureRandomFlight(interval, turnDegrees)
        +Ascend()
        +Shatter()
    }
    class EndingView {
        +Introduction() IEnumerator
        +ShowDeath(count, retained)
        +ShowSenses(retained)
        +ShowSpiritConfirm()
        +SenseLossNarration(kind) IEnumerator
        +PlayEnding(outcome, retained) IEnumerator
        +ShowResult(result)
    }
    class Health {
        +Died event
        +TryApplyDamage(amount, protection, source) bool
        +Revive(protection)
    }
    class SenseController
    class PlayerController
    class ActorMotor2D
    class GoodEndingCgSequence
    class BadEndingCgSequence
    EndingBattle --> Health : 订阅Died与复活
    EndingBattle --> SenseController : 只开启保留通道
    EndingBattle --> PlayerController : 控制器启停
    EndingBattle --> ActorMotor2D : Stop与速度
    EndingBattle --> EndingView : 状态驱动画面
    EndingView --> EndingBattle : 原UGUI点击回调
    EndingBattle --> EndingBarrage : 调度命令
    EndingBarrage o-- EndingProjectile : 运行时实例列表
    EndingProjectile --> EndingBattle : 尺寸与伤害门控
    EndingProjectile --> Health : 经battle引用结算1点伤害
    EndingView *-- GoodEndingCgSequence : 运行时实例
    EndingView *-- BadEndingCgSequence : 运行时实例
```

### 8.1 当前真实分支

```mermaid
stateDiagram-v2
    [*] --> Intro
    Intro --> Fighting: 原黑场介绍和星野标题完成
    Fighting --> Fighting: 本阶段到时且还有阶段，保留弹幕和生命
    Fighting --> Death: Health.Died
    Death --> Choosing: realtime等待deathWait
    Choosing --> Fighting: 继续且保留至少一种，未达HE条件
    Choosing --> Ascent: 完整四感官，第5次继续
    Choosing --> Relinquishing: 确认放弃仍保留的感官
    Relinquishing --> Fighting: 倒放，关闭该感官，对应诗，仍有保留
    Relinquishing --> EmptyWalk: 四感官全部失去
    EmptyWalk --> Choosing: 3秒无害行走结束
    Choosing --> EmptyWalk: 无感官时选择继续
    Choosing --> Relinquishing: 无感官时额外确认放弃精神力
    Relinquishing --> Cinematic: 放弃精神力，精神诗后Partial
    Fighting --> Ascent: 三阶段完成且四感官全保留
    Fighting --> Cinematic: 三阶段完成且部分放弃，Partial
    Ascent --> Cinematic: 5.5秒无害升空后True
    Cinematic --> Result: 完整结局正文后CG完成或回退
    Result --> [*]: 返回标题
```

| 条件 | 实际结果 / 行为 |
| --- | --- |
| 四感官保留，三阶段全部活满 | `Outcome.True` |
| 四感官保留，每次死亡都继续，累计达 `_requiredContinues` 默认 5 | 提前 `Outcome.True` |
| 至少放弃一种，仍有保留，完整三阶段 | `Outcome.Partial` |
| 四感官全失 | 先 `EmptyWalk`；尚未直接结算 |
| 无感官时“继续感受” | 再一轮无害行走，不恢复感官，不累计 HE |
| 无感官时“放弃精神力”并额外确认 | 精神诗 → `Outcome.Partial` 夜海结局 |
| `Outcome.None` | 为旧序列化 / 接口兼容保留；`Finish(None)` 强制归为 `Partial` |

代码枚举和旧注释仍叫“三结局”，但当前正常流程实际输出 **True / Partial 两种 Outcome**，四感官全失是进入 Partial 前的额外选择路径，不能根据旧图写成自动“无我”独立结算。`Phase.Paused` 仍在枚举中，当前 `EndingBattle` 没有进入它的操作。

### 8.2 阶段、暂停与死亡重试

默认 `_segmentSeconds={60,60,60}`；只有 `CurrentPhase==Fighting && !Health.IsDead` 才累计 `Time.deltaTime`。死亡、选择、放弃和结局演出不计时。阶段切换仅 `Segment++` 和 `EndingBarrage.AdvanceStage()`，**不回血、不清屏、不重新安全期**。

`Health.Died` 时只从 `Fighting` 接受一次，增加 `DeathCount`，`Freeze()` 禁用 `PlayerController` / 停 motor / 暂停世界与 Listener，然后 realtime 等待默认 `.6` 秒显示死亡选择。选择继续 `RestartSegment(true)`：当前阶段计时清零、玩家回世界原点、满血、默认 1.5 秒保护，恢复保留通道；已完成阶段不回退，弹幕、嗅觉旧迹、发射时钟和两拍节奏继续保留。

只有初次开始 `RestartSegment(false)` 才 `ResetSegment(_spawnGrace)` 清弹并重置调度。四感官全保留时继续才增加 `ContinueCount`；一旦放弃任一感官就清零。重复按钮由阶段 guard 拒绝，不会在 `Ascent` 继续累加。

固定场地宽高以玩家碰撞直径为单位，默认 `26×16`；运行时同步四个边界 Collider，但不修改玩家碰撞箱。相机 `LateUpdate` 固定 `(0,0,-10)`，根据宽高比容纳整个场地和预警区。场地线 Renderer 关闭，边界物理仍保留。

### 8.3 放弃的提交顺序

`Abandon(kind)` 只接受 `Choosing` 且仍保留的单种视觉 / 听觉 / 触觉 / 嗅觉；`None` 只有四感官全失后的精神力额外确认可用。

`Relinquish` 先 `_symbols.PlayReverse(symbol)` 并等待其 `IsPlaying=false`，符号索引是 **视觉 0 / 听觉 1 / 嗅觉 2 / 触觉 3**。然后 `_retained &= ~kind`、清 `ContinueCount`、`TrySetEnabled(kind,false)`、`ShatterSense(kind)`，再播实际感官对应诗。死亡次数不决定诗句顺序。

倒放复用 `SenseUnlockPresentation.PlayReverse`，不会发正向 `RevealWorld`，也不会发正向获得符号音效事件。实际“放弃”没有把 `SenseController.Unlocked` 清掉；本局不可恢复由 `_retained` 和普通切换禁用共同保证。接手时不能只看 `Unlocked==All` 就认为玩家仍保留全部感官。

真结局先进入 `Ascent` 使 `CanTakeHits=false`，现存弹丸 `Ascend()` 变无害、逐渐转向上方金色光流；等默认 5.5 个游戏秒再黑场结算。没有调用普通关卡 `PlayerRespawn`。

## 9. 四感官弹幕：调度与伤害是两个组件

`EndingBarrage.Pattern` 按数组前四位分派到 **视觉 / 听觉 / 触觉 / 嗅觉**，还会读取各项 `Sense`。这个数组的索引与 `SenseUnlockPresentation` 的符号数组并不一致，不可直接互换。

下表是脚本初始化默认值；Inspector 序列化数值可以覆盖：

| 通道 | 间隔 | 速度 / 玩家速度 | 直径 / 玩家直径 | 命中比例 | 预警 | 轨迹 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Vision | 1.25 秒 | .60 | .42 | .68 | .72 秒 | 顶边外两个固定光源交替扇形，缺口随扇形摆动 |
| Hearing | 5.4 秒 | .72 | .42 | .68 | .9 秒 | 左右交替错落两拍，缺口、角度、纵深和速度打散 |
| Touch | 1.2 秒 | .50 | .42 | .64 | 1.05 秒 | 随机边缘进入，飞行途中随机转向；不追踪玩家 |
| Smell | 沿真实路程采样 | 0 | .42 | .78 | 2 秒历史 + .85 秒预警 | 实际折线旧迹，随后危险 3.4 秒；静止默认 .9 秒仍留痕 |

阶段间隔倍率默认 `1.4 / 1 / .82`，视觉射线 `9 / 11 / 13`、跳过中心射线；触觉每批 `5 / 7 / 9`。总实例上限 `480`，嗅觉上限 `160`。首阶段四种通道分时介绍，后续阶段调整密度不清旧弹。`SpawnSmell` 逐帧累计真实折线路程，检测大跳跃后断线，死亡回中心不会补出一条跨场危险线；容量耗尽不积压补发。

```mermaid
flowchart LR
    Battle[EndingBattle.CanTakeHits] --> Schedule[EndingBarrage.Update]
    Senses[SenseController.IsEnabled] --> Schedule
    Pattern[Pattern及阶段配置] --> Schedule
    Schedule --> Spawn[Instantiate EndingProjectile]
    Spawn --> Launch[Launch共享Mesh与MaterialPropertyBlock]
    Launch --> Warning[预警，无伤害且不前进]
    Warning --> Flight[FixedUpdate运动与相对扫掠]
    Flight --> Damage[Health.TryApplyDamage 1点]
    Flight --> Life[超寿命或离场销毁]
    Damage --> Impact[0.18秒无害消光后销毁]
    Off[对应感官关闭] --> Impact
    HE[AscendAll] --> Ascent[无害向上光流]
```

`EndingProjectile` 不依赖 Collider 触发事件命中；它计算“弹丸相对玩家”的上一帧 / 下一帧线段离原点的最近距离，半径为弹丸命中芯半径加玩家半径，避免弹丸和玩家同时移动时穿透。伤害是 `Health.TryApplyDamage(1, battle.HitProtection, Projectile)`，触觉关闭不会免疫其他三类结局危险。

装饰渲染复用一个静态 Quad 和 `_particleMaterial`，每实例用 `MaterialPropertyBlock` 写 `_Tint / _Particle / _Style / _Motion`，不为每颗创建独立 ParticleSystem 或材质。光晕 / 长尾不扩大命中芯。关闭视觉时仍要看得见其他已保留通道的危险；本模块不会复用普通世界“无视觉隐藏整个弹幕”的规则。

## 10. EndingView：文字先完整结束，CG 后创建

`EndingView` 管常驻 UGUI 引用、菜单切换、字幕、章节标题、视频与 CG 实例。它在 `Awake` 接普通 `Button.onClick`：继续 → `ContinueAfterDeath`，放弃 → `ChooseAbandon`，确认 → `Abandon(_selected)`，返回 → 死亡二选一，标题 → `ReturnToTitle`。`_pause / _resume / _retry / _hud` 为旧序列化兼容保留，运行时隐藏且未提供主动重试入口。

`Menu` 会先隐藏标题和说明，只启用本轮按钮所属面板；正常死亡选择画面因此不能按字段里存在 `_deathQuestions` 就推断这些文字一定可见。结果页 `ShowResult` 再显式启用标题 / 正文祖先路径，只有所需正文显示。感官选择固定四宫格，只显示仍保留通道；不默认选中放弃，防止遗留确认键误操作。

### 10.1 星野开场

`Introduction()` 保持黑场一帧，使既有音频 Director 先起星夜；依次 `Say(_introduction,true)`、`_introductionContinuation`、星野章节标题，淡开黑幕后再显示 `_arrivalInstruction`。`Say` 的鼓声绑定 `ScreenTextPresenter.MessageBegan` 对标准化换行后完全匹配的正文，真正起句才打一次鼓，不靠猜测延时。

章节标题字段是 `Graphic`，兼容 TMP 或 PNG；TMP 直接包引号，PNG 保留原图并创建两个 TMP 引号，跟随同一 alpha。临时引号使用私有金色无描边材质；销毁时释放。

### 10.2 结局正文 → 媒体 → 结果

```mermaid
sequenceDiagram
    participant Battle as EndingBattle
    participant View as EndingView
    participant Text as ScreenTextPresenter
    participant CG as GoodEndingCG 或 BadEndingCG
    Battle->>View: PlayEnding(outcome, retained)
    View->>View: 取消旧实例，增加 playbackVersion，淡黑
    alt 原字幕有效
        loop 保留感官的 BirthMoment
            View->>Text: Say(包引号正文)
            Text-->>View: 打字/停留/淡出/队列完整结束
        end
        loop 结局正文按空行分段
            View->>Text: Say(该段)
            Text-->>View: 自然结束
        end
        View->>View: endingNarrativeCompleted=true
        View->>CG: 此时才 Instantiate 并开始播放
        CG-->>View: 完成或取消
    else 字幕不可用或非自然中断
        Note over View: 不静默跳过文字直接放CG
    end
    View->>View: finally清理临时实例
    Battle->>View: ShowResult(outcome)
    Note over View: 正文已完整播过则不重复；否则保留正文回退
```

`BirthMoment` 默认顺序是 **视觉、听觉、嗅觉、触觉**，只播仍保留感官的出生叙述；不是感官按钮顺序。结果描述按原空行分段并保留正文 / 换行。`NarrativeQuotation.Wrap` 处理引号和作者标注的内心独白；不要给漫画内字、按钮或诊断全局套引号。

每次 `PlayEnding` 新增 `_endingPlaybackVersion`；`MessageEnded` 的 `natural=false` 会阻止当轮正文被标记完成。没有完成正文就不会新建 CG。禁用 / 销毁会增代次、清字幕、解除正文 / 鼓声订阅、取消 CG，并停 owner 故事音效。

### 10.3 好结局 CG

[GoodEndingCgSequence](../Assets/Scripts/Ending/GoodEndingCgSequence.cs) 是纯表现 `MonoBehaviour`，Prefab 每个 `LayerEntry` 有 `Group / Target / Sense / Delay / BaseLayer / RevealAfterSenses / FloatAmplitude / Period / Phase`。

- `EnsureInitialized` 缓存各层原始位置 / 旋转 / 缩放，关闭射线交互。
- `BeginSequence` 先 `Cancel` 重置，基础层随整体淡入。
- `RevealSense` 为对应感官层按各自 Delay 错峰淡入，重复调用不重播已揭示层。
- `EndSequence` 最后显出 `RevealAfterSenses` 人物层，再停留并淡黑。
- `LateUpdate` 只用同一 `_elapsed` 做轻微漂浮 / 旋转 / 缩放；固定背景将幅度设零。
- `_generation` 和 `CanPresent` 防止旧协程继续；`Cancel` 隐藏并恢复原变换；禁用 / 销毁重复调用安全。

这些方法由 `EndingView` 顺序 `yield return`，CG 不自己 `StartCoroutine`，不控制结局判定、暂停、音频和存档。当前结局正文已经先播完，逐感官显层期间不会交错再播出生旁白。

### 10.4 夜海坏结局 CG

[BadEndingCgSequence](../Assets/Scripts/Ending/BadEndingCgSequence.cs) 需要 `_farBackground / _nearMountain / _character` 三张原分层纹理；`IsReady` 不通过时不创建，回退已有媒体 / 结果正文流程。运行时建立背景纸、远景、近山、静止人物、装饰雨。

默认 `.1` 秒下限保护下的实际配置初值是淡入 `1`、白天停留 `1.5`、昼夜转换 `7`、夜间停留 `3.5`、淡出 `1`，合计 **14 秒**。环境相对原位置轻微视差默认 far `(-90,65)`、near `(-28,20)`；人物固定，原图整幅适配安全区，不大幅跟拍。

[BadEndingRainGraphic](../Assets/Scripts/Ending/BadEndingRainGraphic.cs) 继承 `MaskableGraphic`，使用 `VertexHelper` 程序绘制 **170 条**无碰撞雨丝，`SetTime(elapsed, nightness)` 由同一 CG 时钟驱动。它不发声、不扣血，也不使用普通关卡雨弹实体。已有 `BadEnding_BlackRain.png` 资源不代表当前类会滚动该图。

`PlaySequence` 通过 `_generation`、`this != null`、启用状态和 `IsPresenting` 检查每轮。`finally` 只有代次相同且对象仍存在才 `Cancel`；禁用 / 销毁归零 alpha、时间、偏移和雨时钟。

### 10.5 视频兼容和资源释放

没有有效分层 CG 时，`EndingView` 保留 `BirthMoment.Clip` / `_noSelfCg` 视频路径。`PlayClip` 使用 `1280×720 RenderTexture`、`VideoTimeUpdateMode.UnscaledGameTime`，最多准备 10 秒、播放超时为 `max(5,clip.length+5)`；错误事件只警告并继续，不把流程锁死。声音是否可听取决于 retained Hearing，音量归 `AudioPreferences.EffectsVolume`。完成后停视频 / 声部 / RawImage，销毁时释放 RenderTexture 和事件。

`CancelGoodEndingCg()` 的历史方法名目前同时取消好 / 坏两种实例；不要以方法名误认为坏结局没有清理。`CaptionState / ApplyCgCaption / RestoreCgCaption` 仍存在旧字幕重排能力，但当前 `PlayEnding` 没有调用 `ApplyCgCaption`，本轮流程不会把原黑场旁白改成 CG 内蓝绿色字幕。

## 11. 按钮表现和 Editor 工具

### 11.1 两个只管外观的组件

[EndingBloodBorder](../Assets/Scripts/Ending/EndingBloodBorder.cs) 必须与表现 Image 同对象，`raycastTarget=false`；运行时从 `Resources/UI/EndingBloodEdge` 取 Shader 创建独享材质，以 `Time.unscaledTime` 驱动边缘流血。只绘制边缘，厚度默认 `3`、最大滴落 `6`；不接点击，不改按钮事件。禁用 / 销毁恢复原材质并释放实例。

[EndingContinueTextFlow](../Assets/Scripts/Ending/EndingContinueTextFlow.cs) 保留旧组件 / 预览入口 `ApplyAtTime(seconds)`，现在固定金字并保留原 alpha；不再循环七色。不要根据类名恢复旧动效。

### 11.2 工具会修改什么

| 文件 / 菜单 | 实际作用 | 接手注意 |
| --- | --- | --- |
| [EndingSceneSetup](../Assets/Scripts/Ending/Editor/EndingSceneSetup.cs) / `Perception/结局/创建场景与接入入口` | 读取已加载 GameScenes 玩家 / 符号；不存在 EndingScene 才新建；可建入口、加入 Build Settings、保存 | 一次性安装器，不等于当前场景完整接线的权威来源 |
| 同类 / `更新为三阶段固定场地` | 原位更新边界、三段 60 秒、弹幕参数、部分旧默认文案和材质；已有脏场景先另存快照 | 会写场景 / Prefab，不能当只读检查随手运行 |
| [EndingUiSetup](../Assets/Scripts/Ending/Editor/EndingUiSetup.cs) / `简化为黑底弹幕界面` | 备份后隐藏暂停 / HUD、黑幕黑色、关闭场地金线并保存 | 保留旧引用和结构 |
| 同类 / `整理黑金界面与感官四宫格` | 从普通游戏 UI 拷字体 / CanvasScaler，原位重组面板和按钮，写 Sprite Swap 与分区引用 | 会写 EndingScene；不会保存 GameScenes |
| 同类 `UpgradeAndPreview` | 调用 Upgrade 后在 PreviewScene 截图、检查四宫格 / 结果 / 隐藏切换 | 不是纯只读预览，因为先调用 Upgrade |
| [EndingChecks](../Assets/Scripts/Ending/Editor/EndingChecks.cs) / `Perception/验证/结局弹幕与三种结局` | 要求场景先保存，进入 Play 副本、反射缩短时序、检查弹幕 / 计时 / 菜单并写 `Logs/Ending` | 现有断言包含过时结局分支，见下节 |

工具输出 `PASS` 字符串只是它运行完成时才生成的报告模板；本次仅阅读，**未重新执行，不能作为当前版本验证通过的证据**。`EndingSceneSetup.InstallEntrance` 的历史创建方法也没有设置当前入口后来新增的全部字段（例如 `_respawn / _requiredCharge / _departureNarration`），当前正式场景可能由后续工具补齐，运行安装器不保证完整恢复最新接线。

## 12. 已确认的遗留、冲突与验证限制

1. **索引未解决合并与文本冲突是两件事。** 当前工作树的 `Level01ComicSequence.cs` 为 `DU`、`Level01VisionCgSequence.cs` 为 `UU`，但本次读取的现存文本均完整，且对本章负责的五个目录 / Timeline 资产扫描未发现行首冲突标记。本文解释这些磁盘文本，不声称 Git 冲突已经解决。整个工程的五个未合并索引条目见根交接说明；不要用清理 / checkout 覆盖它们来“验证文档”。
2. **旧 `Docs/CurrentArchitecture.md` 已被项目规则标为损坏。** 本章不把其内容当证据、不覆盖该文件；只依据源码、当前 SO 和其他可核对资产重新说明。
3. **旧结局验证与当前精神力选择不一致。** `EndingChecks.Checks()` 全放弃后仍直接等待 `Result`，并断言 `Outcome.None`；当前 `EndingBattle` 必须再选择放弃精神力，实际结果归 `Partial`。因此该菜单至少这一段需要日后同步，不能拿历史 `ENDING_CHECKS_PASS` 代表当前流程通过。
4. **枚举 / 字段 / 注释有兼容残留。** `Phase.Paused`、`Outcome.None`、View 的暂停 / HUD / 重试引用、`_noSelfCg`、旧章节入口类、旧字幕重排方法和视觉 CG 兼容分支仍在。阅读入口应跟调用链，不应单凭成员名或旧注释判断已上线玩法。
5. **Inspector 引用是运行条件。** `EndingBattle.Awake`、`EndingView.Awake` 对核心玩家 / 按钮 / 视频引用直接访问，不存在自动修复所有缺失引用的初始化框架。复制独立场景后需对照序列化数据核对，不能仅凭 C# 编译通过判断可运行。
6. **剧情恢复不等于补播演出。** 听觉独白特意拒绝读档补播；狐狸旧档兼容只补一次坠落下限；工厂标题等待和本场景吟唱触发属于运行期状态。不要把它们无差别从“感官已解锁”推回全部剧情完成。

最短人工验收链：首次视觉拾取有效 / 无效配置与取消 → 庭院离开先结束语再雪行 CG → 雪人全程听觉三轮 / 中途关听觉 → 三次假路只在成功落地计数 → 真气味独白取消后离开再进 → 真出口两页漫画 / 落地三句 / 行走进厂区才标题 → 结局入口四解锁和槽保存失败门控 → 死亡继续保留弹幕 → 按实际放弃顺序播诗 → 四感官全失后的精神力额外确认 → 两条 HE 条件及 Partial 的完整文字先于 CG → 禁用 / 返回标题后的暂停和临时资源清理。

## 13. 本章源码阅读清单

下列 30 个文件均已阅读。表中“实际挂载”需要结合本套场景索引核对，不能由文件存在推出。

| 目录 | 文件 | 主要职责 / 关键入口 |
| --- | --- | --- |
| Level01 | [Level01CgTimeline.cs](../Assets/Scripts/Level01/Level01CgTimeline.cs) | SO、`Shot`、`Effect`、有效性检查、启用顺序 |
| Level01 | [Level01CgLayout.cs](../Assets/Scripts/Level01/Level01CgLayout.cs) | 分格 / Fit / UV / Alpha 的确定性计算 |
| Level01 | [Level01CgTimelinePlayback.cs](../Assets/Scripts/Level01/Level01CgTimelinePlayback.cs) | 临时 UGUI、Tick、提交请求锁存、Dispose |
| Level01 | [Level01VisionCgSequence.cs](../Assets/Scripts/Level01/Level01VisionCgSequence.cs) | Timeline 与旧 CG 分支、Begin / Tick / Cancel |
| Level01 | [Level01ComicSequence.cs](../Assets/Scripts/Level01/Level01ComicSequence.cs) | 旧三页漫画、完整原稿优先、页尾等字幕 |
| Level01/Editor | [Level01CgTimelineWindow.cs](../Assets/Scripts/Level01/Editor/Level01CgTimelineWindow.cs) | 资产编辑、共用预览、真实附近触发器、Undo / 保存 |
| Level02 | [Level02SnowEntranceSequence.cs](../Assets/Scripts/Level02/Level02SnowEntranceSequence.cs) | 庭院到雪地、前缀 / 余下字幕、雪行 / 风声 |
| Level02 | [Level02SnowmanDialogue.cs](../Assets/Scripts/Level02/Level02SnowmanDialogue.cs) | 三轮听觉对白、已有完成令牌 |
| Level02 | [Level02HearingMonologue.cs](../Assets/Scripts/Level02/Level02HearingMonologue.cs) | 首次真实听觉解锁后一次独白 |
| Level02 | [Level02SnowOwlDialogueAudioFeedback.cs](../Assets/Scripts/Level02/Level02SnowOwlDialogueAudioFeedback.cs) | 真实对白句起点触发两声雪鸮叫 |
| Level03 | [Chapter03EntranceSequence.cs](../Assets/Scripts/Level03/Chapter03EntranceSequence.cs) | 旧二到三入口演出兼容类 |
| Level03 | [Level03FallComicSequence.cs](../Assets/Scripts/Level03/Level03FallComicSequence.cs) | 假岔路全页坠落漫画与冰裂声 |
| Level03 | [Level03FoxStory.cs](../Assets/Scripts/Level03/Level03FoxStory.cs) | 假门计数、阶段对白、真气味线索、离开警告、旧档下限兼容 |
| Level03 | [Level03FoxChant.cs](../Assets/Scripts/Level03/Level03FoxChant.cs) | 实际拐角一次吟唱、字幕让位与 owner 声部 |
| Level03 | [Level03FoxPortraitFraming.cs](../Assets/Scripts/Level03/Level03FoxPortraitFraming.cs) | 狐狸专用右侧立绘布局与还原 |
| Level04 | [Chapter04EntranceComicSequence.cs](../Assets/Scripts/Level04/Chapter04EntranceComicSequence.cs) | 两页九格漫画、表现焦点捕获 / 恢复 |
| Level04 | [FactoryArrivalStory.cs](../Assets/Scripts/Level04/FactoryArrivalStory.cs) | 成功落地三句主角对白、走入厂区后标题 |
| Ending | [EndingEntrance.cs](../Assets/Scripts/Ending/EndingEntrance.cs) | 解锁 / 机关资格、普通关卡检查点和保存、切结局 |
| Ending | [EndingBattle.cs](../Assets/Scripts/Ending/EndingBattle.cs) | 三阶段、死亡、保留感官、继续 / 放弃、HE / Partial |
| Ending | [EndingBarrage.cs](../Assets/Scripts/Ending/EndingBarrage.cs) | 四通道调度 / 实例列表 / 旧迹 / 密度 |
| Ending | [EndingProjectile.cs](../Assets/Scripts/Ending/EndingProjectile.cs) | 单颗弹运动、预警、相对扫掠命中、共享渲染、升空 / 碎散 |
| Ending | [EndingView.cs](../Assets/Scripts/Ending/EndingView.cs) | UGUI、星野开场、正文先 CG 后、媒体与取消 |
| Ending | [GoodEndingCgSequence.cs](../Assets/Scripts/Ending/GoodEndingCgSequence.cs) | 好结局分层渐显 / 呼吸 / 原变换恢复 |
| Ending | [BadEndingCgSequence.cs](../Assets/Scripts/Ending/BadEndingCgSequence.cs) | 夜海昼夜 / 轻视差 / 静止人物 / 同步雨 |
| Ending | [BadEndingRainGraphic.cs](../Assets/Scripts/Ending/BadEndingRainGraphic.cs) | 程序雨丝图形，无玩法 |
| Ending | [EndingBloodBorder.cs](../Assets/Scripts/Ending/EndingBloodBorder.cs) | 放弃按钮外围材质与释放 |
| Ending | [EndingContinueTextFlow.cs](../Assets/Scripts/Ending/EndingContinueTextFlow.cs) | 固定金字兼容组件 |
| Ending/Editor | [EndingSceneSetup.cs](../Assets/Scripts/Ending/Editor/EndingSceneSetup.cs) | 初次场景 / 入口构建和固定场地升级 |
| Ending/Editor | [EndingUiSetup.cs](../Assets/Scripts/Ending/Editor/EndingUiSetup.cs) | 黑金 UI 原位迁移、分区 / 四宫格和预览 |
| Ending/Editor | [EndingChecks.cs](../Assets/Scripts/Ending/Editor/EndingChecks.cs) | Play 副本验证工具，部分结局断言已过时 |

补充追读：`SenseUnlockFlow`、`SenseUnlockPresentation` 的正 / 倒放和 CG 接口，`CheckpointTransferSequence / ICheckpointTransferStory` 全文，`PlayerRespawn` 的传送 / 漫画扩展 / 清理链，以及当前 `Level01CgTimeline.asset`。通用对白、存档、开场与音频的完整实现请继续阅读本套其他交接章节。
