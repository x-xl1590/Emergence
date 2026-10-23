# 第三章：狐狸、假路与雪洞

本文说明 `GameScenes` 中第三章的剧情、演出、存档和接线。地上狐狸与地下迷宫使用原世界坐标。层级中的旧 `L04` 分组名不改变地下迷宫属于本章的剧情关系。

## 职责与依赖

| 组件 | 职责 | 主要依赖 |
| --- | --- | --- |
| `Level03FoxStory` | 选择狐狸台词，记录成功坠落，触发真气味独白与最后叫住，兼容旧嗅觉存档 | 原 `SingingNpc`、`DialogueFlow`、`ScentMarker`、七个完成记录、`PlayerRespawn`、`LevelFlow` |
| `NpcDialogueOverride` | 提供单个 NPC 的可选会话内容 | `SingingNpc.GetConversationLines` |
| `DialogueFlow` | 会话输入、暂停、逐句推进、镜头与 UI 归还 | 原玩家、感官、生命、`NpcDialogueView` |
| `Chapter03EntranceSequence` | 第二关进入第三关的黑场、狐狸诗句与声音表现；雪行原画已移到第一关进入第二关 | 入口 `RespawnTransition`、原音频服务、独立演出 UI |
| `Level03FallComicSequence` | 三条假路每次坠落时显示完整 `Original_02` 漫画 | `CheckpointTransferSequence`、原 `PlayerRespawn` |
| `ICheckpointTransferStory` | 将真实传送提交结果交给本关剧情，并读取本次落地文字 | `OnTransferCommitted`、`GetTransferMessages` |
| `Level03FoxChant` | 实际交互前，靠近狐狸时显示独立歌词；其他正文或演出出现时让位 | 原 `SoundEmitter`、感官、距离、专用 `ScreenTextPresenter` |
| `NpcDialogueAudioFeedback` | 狐狸发言时循环笑声，主角发言或会话结束时停止 | 原对话状态、听觉和音效设置 |
| `GameSaveController` | 保存、恢复原检查点和永久完成记录 | 原 `SaveIdentity`、`DialogueTrigger.Completed`、`SaveData` |

`SingingNpc.OnEnable` 请求原持续声源；如果同对象启用阶段首次 `StartLoop` 未成功，只在下一帧补启动一次。交谈和禁用会取消该请求，禁用声源不会被重新启用，也不会逐帧重启被主动停止的音频。

`Level03FoxStory` 不传送玩家，不持有第二套生命或感官状态，不修改全局时间、物理或 UI，不单独写存档。`PlayerRespawn` 仍独占传送、重生点、暂停与清理；`DialogueFlow` 仍独占会话生命周期。

```mermaid
flowchart TD
    L02[第二关原出口] --> R[PlayerRespawn]
    B[第三关三条假路原出口] --> R
    R --> E[第三关入口目标 RespawnTransition]
    E --> ES[Chapter03EntranceSequence]
    ES --> EC[原画取景与狐狸诗句]
    EC --> ET[提交第三关入口坐标]
    R --> U[雪洞目标 RespawnTransition]
    U --> C[Level03FallComicSequence]
    C --> P[完整坠落漫画]
    P --> CT[原 CommitTransfer 提交雪洞坐标]
    CT --> S[Level03FoxStory]
    S --> F[七个 DialogueTrigger 完成记录]
    F --> SAVE[原 GameSaveController]
    S --> M[当次坠落独白]
    M --> T[原 ScreenTextPresenter]
    S --> D[本狐狸 NpcDialogueOverride]
    D --> FLOW[原 DialogueFlow]
    FLOW --> UI[原半身立绘与逐字对白]
    FLOW --> F
    SC[原真气味 ScentMarker] --> S
```

## 入口演出与假路坠落

两个演出共用原 `PlayerRespawn`，但目标点和配置独立。

| 用途 | 原入口 | 目标 | 配置 |
| --- | --- | --- | --- |
| 第二关进入第三关 | `LevelEnd 1920853634` | `Transform 521232174`，世界 `(69.48, 55)` | `RespawnTransition 521232177` 的 `_chapter03Entrance` 引用 `Chapter03EntranceSequence` |
| 第三关三条假路坠落 | `639287598`、`1066397534`、`947283458` | `Transform 1557322336`，世界 `(142.8, -2.5)` | `RespawnTransition 1557322339` 与同目标上的 `Level03FallComicSequence` |

第三关入口保留原流程：`Begin` 接续上一关配乐，原过渡黑幕盖住世界，`Play` 展示原画并由底部向顶部取景，接着在黑场显示狐狸诗句；只有 `Completed` 成功后才提交入口坐标，随后 `Clear` 并通过原过渡渐出。入口演出不计坠落次数，也不算玩家已经和狐狸交互。

假路坠落流程为：原黑幕 → `PlayBeforeCommit` 完整漫画 → `CommitTransfer` → `OnCommitted` 标记本次坠落 → 读取对应阶段的独白 → 原渐出。漫画直接引用 `Level01_ComicOriginal_02.png`，保持完整 UV、原比例和居中位置，最大宽高为安全区的 80%，不分格裁断跨框人物。

`Level03FallComicSequence` 只接受序列化的三个原假路 `LevelEnd`。同一假路再次进入、目标已经是当前检查点时，也可以播放。取消、组件失效或死亡导致演出未完成时，不提交传送、不计数、不播放落地独白。结束与禁用均通过原清理流程解除本次遮幕和暂停。

入口目标不挂假路漫画，雪洞目标不复用入口演出。入口现有的 `Begin / Play / Completed / Clear` 路径必须保留。

## 剧情阶段与完整文案

阶段按成功坠落次数计算，不要求三个不同的门，也不强制先走哪一条路。第三次以后次数封顶，但每次假路坠落仍播放 CG。以下“我”为主角，“阿鲁姆”为狐狸的显示名。

### 引路吟唱

入口演出和交互前歌词使用以下四句原文：

> 它落在凶手的手上，和孩子金色的头上
>
> 它落在爱人的床上，和孤独的面包上。
>
> 而那雪，那白色、那沉默、那柔软、那致命的雪
>
> 用遗忘与睡眠的裹尸布覆盖了整个世界。

靠近狐狸时的歌词只在实际交互前显示；交互后清空，并停止本 NPC 的持续吟唱。现有真实雪地吟唱素材与歌词共同表现，不将其描述为四句文本的逐字录音。

### 初见：0 次坠落

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | 哦，你来过这里。我认识你。老朋友了 | — |
| 阿鲁姆 | 这片山林太像了，回廊重重，你自然辨不清方向 | — |
| 阿鲁姆 | 你想知道真相？去中间那条路后面看看吧 | — |
| 我 | 我记住了。 | 默认 |

### 第一次坠落与返回

落地独白保留原文：

> 狐狸说了谎。你踏入了陷阱，坠入洞窟

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | 哦呀，你怎么还能回来 | — |
| 我 | 你这个骗子 | 生气 |
| 阿鲁姆 | 哦呵呵，抱歉抱歉，我刚才记错了，是右边那扇门才对（奸笑） | — |

原来此处过早揭示真气味方向的第四句不再出现。真气味的判断在第三次返回并完整听完狐狸最终对话后触发。

### 第二次坠落与“狐狸2”

落地独白按两句依次显示：

> 可恶，又掉下来了，那个狐狸精果然在骗我！
>
> 不会吧，又要走一次迷宫了吗！

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 我 | 你果然又在骗人！你这奸诈的怪狐狸，这次怎么解释！！！ | 生气 |
| 阿鲁姆 | 桀桀桀，哎呀哎呀，实在是太——抱歉了，我这脑子，上了年纪总是记不住事，在这守着山林时间长了难免会忘记。 | — |
| 阿鲁姆 | 去左边的门看看吧，只剩这一个门了，这次绝对绝对不会再出错了 | — |
| 我 | 哼！这次再骗我我就把你做成狐狸地毯！！ | 生气 |

### 第三次坠落与“狐狸3”

落地独白按四句依次显示：

> 呃呃啊啊啊啊！我怎么会在同一个地方摔三次啊！！！
>
> 这个该死的狐狸我出去扒了他的皮！
>
> 不会吧，又又又要走一遍！
>
> 饶了我吧！

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | emm，没想到你真的又信了，我已经笑累了，你回去吧。 | — |
| 阿鲁姆 | 这里没有出口，只有无限的回廊，我负责守卫的是一片没有出路的山林。你也看到了，三个门都是假的，你还是不要白费力气了。 | — |
| 我 | 开什么玩笑，你这个只会骗人的坏狐狸，居然耍了我三次！！！ | 生气 |
| 我 | 我再也不会相信你了！ | 生气 |

### 真气味线索与最后叫住

玩家满足第三阶段条件并踩到真实气味路径后，主角独白为：

> 是和刚才一样的脚印，并且通向了远处的围墙，这只狐狸又在骗我。

独白完整结束后，玩家实际离开一小段距离，狐狸再叫住她：

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | 你去哪，这边才是正确的路哦，桀桀桀 | — |
| 我 | 我不会再相信你了 | 默认 |
| 阿鲁姆 | 去了那边你就再也回不来了。 | — |
| 我 | ..... | 默认 |
| 我 | （还是不要相信他了） | 默认 |

显式生气立绘只用于表中标为“生气”的主角句。其余主角句继承原默认半身图；狐狸立绘继承 `SingingNpc.Portrait`，不改现有半身布局职责。

## 七个存档标志

| 记录 | 提交时机 |
| --- | --- |
| `Fall1` | 第一次白名单假路传送真实提交 |
| `Fall2` | 第二次白名单假路传送真实提交 |
| `Fall3` | 第三次白名单假路传送真实提交 |
| `MetFox` | 第一次实际狐狸交互开始，包括听觉关闭时的省略号会话 |
| `FoxFinalDialogue` | 第三阶段狐狸对话完整结束，且全过程听觉有效 |
| `ScentClue` | 真实气味路径上的主角独白完整结束 |
| `LastWarning` | 最后叫住的混合对话完整结束，且全过程听觉有效 |

七个记录使用原 `DialogueTrigger` 与 `SaveIdentity`：GameObject 和脚本保持启用，`BoxCollider2D` 禁用。关闭整个 `DialogueTrigger` 会让原 `DialogueFlow` 取消区域对白，因此不能这样配置。

记录在场景中预先序列化，供 `GameSaveController.Awake` 收集。完成时调用 `MarkCompleted`，通过原事件标脏并在帧末保存；读档由原 `RestoreCompleted` 恢复。持久数据仍是 `SaveData.Objects[].DialogueCompleted`，无需新增存档格式、第二份计数文件或全局状态。

返回落点 `Transform 334121949` 自身必须带独立 `SaveIdentity`。父对象已有的旧 ID 保留；原保存器要求当前检查点对象直接带 ID。

### 旧档最低次数兼容

唯一的嗅觉拾取位于洞底，因此已解锁嗅觉可以证明“至少坠落一次”，不能证明第二、第三次，也不能证明已经与狐狸交互。

1. `Level03FoxStory.Awake` 只读 `SaveSession.PendingLoad`，要求同场景、`UnlockedSenses` 含 `Smell`，且 `Objects` 中完全没有本章七个记录的任何 ID。ID 从各记录同对象的 `SaveIdentity.Id` 读取；引用缺失、空 ID 或重复 ID 不迁移。
2. 此时只缓存待兼容标记，不写完成状态。`LevelFlow.HandOverToGameplay` 先启用 World，再由 `StartPlaying` 通知原保存器恢复；即使狐狸的 Awake 因 World 暂时禁用而推迟，也仍能读取尚未清空的 `PendingLoad`。
3. Update 等待 `LevelFlow.Phase.Playing`、`PendingLoad == null`、原重生流程空闲后，仅在 `FallCount == 0` 且实际嗅觉已解锁时调用 `Fall1.MarkCompleted`。正常存档事件负责保存兼容结果。

旧嗅觉档因此使用“第一次返回狐狸”台词，随后正常进入第二、第三阶段。其余六个未知记录不推断。无嗅觉旧档不迁移；存在任一本章记录的新档也不迁移，即使只存在 `MetFox` 且坠落数为 0。这是最低次数兼容，不是恢复精确历史。

## 触发条件与生命周期

`SingingNpc.GetConversationLines` 先查询本对象启用的 `NpcDialogueOverride`，过滤空行；没有有效内容时继续原嗅觉替换及 Inspector 文案。其他 NPC 没有本章组件时保持原行为。

`SingingNpc` 的开始事件在实际会话开始时发布；`EndConversation(bool completed = false)` 保持原无参调用兼容。禁用时发布取消结果，不重复发布结束事件。`DialogueFlow` 在归还暂停、镜头与 UI 后传递完成结果。

`SingingNpc.OnEnable` 先取得原声源并尝试启动；只有此次启动未成功时，才在下一个稳定 Update 补试一次，之后清除待启动标志。开始交互或禁用 NPC 会取消补试，已经被 Story 禁用的声源不会被重新启用。歌词仍要求原声源真实处于循环状态，不通过放宽显示条件掩盖声音未启动。

Story 在 OnEnable 订阅会话、感官和线索完成事件，OnDisable 解订阅。首次交互标记 `MetFox`，停止并禁用本 NPC 的持续 `SoundEmitter`，后续会话结束不会重新开始吟唱。读档恢复完成记录后也检查该状态，不仅在 Awake 检查一次。无听觉会话可消费 `MetFox`，但不能消费 `FoxFinalDialogue` 或 `LastWarning`；会话中外部关闭听觉也不算完整听过。

真气味独白要求同时满足：`FallCount >= 3`、`FoxFinalDialogue` 已完成、嗅觉开启、玩家距原真实路径不超过 `.35`。通过 `DialogueFlow.TryBeginRegion` 读独白，`requiresVision=false`，关闭视觉仍可阅读。已开始的独白沿用原会话取消语义，不因外部关闭嗅觉新增全局取消规则。

一次访问只有成功发起后才锁定。取消后站在路径上不会立即重开；离路径超过 `.45`（含 `.1` 滞后）或 `PositionRevision` 改变后才允许重新访问。普通暂停和关闭感官不清除此锁。

独白完成后，玩家实际位移达到 `.15`、距狐狸不超过 `8`、听觉开启，才发起最后叫住的对话。取消或听觉失效后重新记录移动起点，必须再次移动才重试。传送、死亡和读档改变 `PositionRevision` 时，只重设移动基准，不把瞬移算作离开。真出口不加剧情锁，玩家可以不听可选末段而离开。

Chant 只有在未交互、听觉开启、距狐狸不超过 `8`、原声源循环、游戏正常运行时顺序显示四句。普通字幕有待播内容、对话、暂停、开场、过渡或重生均清空歌词并让位。恢复后从第一句重新开始；实际交互后不恢复。

## Inspector 与地图接线

### `Level03FoxStory`

挂在狐狸现有实例上，与 `SingingNpc` 同 GameObject：PrefabInstance `375459306`，场景 GO `1584516188`。不修改共享 NPC Prefab 资产。

| 字段 | 引用或参数 |
| --- | --- |
| `_fox` | `SingingNpc 88000000000000009` |
| `_flow` | `DialogueFlow 1703722153` |
| `_player` | 玩家 `Transform 817159312` |
| `_senses` | `SenseController 817159307` |
| `_respawn` | `PlayerRespawn 1508458338` |
| `_worldFlow` | `LevelFlow 1508458336` |
| `_song` | 本狐狸原 `SoundEmitter`，源组件 `4641764009440346148` 的场景实例引用 |
| `_reunionMusic` | 原 `AudioCueEndpoint 88000000000000205`，音乐 `BGM_L03_FOX_REUNION_CG` |
| `_trueScentPath` | ScentPath 实例 `1443654910` 中源 Marker `7023105737814042744` 的场景引用 |
| `_angryPortrait` | Sprite `21300000`，GUID `88f28a6ce3ef48599e672f8c404841b0` |
| `_falseBranches` | `639287598`、`1066397534`、`947283458` |
| `_falls` | `Fall1`、`Fall2`、`Fall3` 的 `DialogueTrigger`，按次数顺序 |
| `_metFox` / `_foxFinalDialogue` / `_scentClue` / `_lastWarning` | 对应四个记录组件 |
| `_scentDistance` / `_departDistance` / `_warningHearingDistance` | `.35` / `.15` / `8` |

七个记录的 `_flow` 接同一 `DialogueFlow`，`_camera` 留空，`_requiresVision=false`，禁用 Collider。`ScentClue` 可在 Inspector 保留同一条独白作为配置说明；其余记录不需要自动区域台词。

### `Level03FoxChant`

| 字段 | 引用或参数 |
| --- | --- |
| `_story` / `_fox` / `_player` / `_senses` / `_song` / `_flow` | 同一套本章对象 |
| `_respawn` / `_worldFlow` | `1508458338` / `1508458336` |
| `_ordinaryText` | 普通字幕 `1414276847` |
| `_lyrics` | 独立字幕 `880310190304`，标签 `880310190313` |
| `_hearingDistance` | `8` |
| `_charactersPerSecond` / `_holdSeconds` | `8` / `2` |
| `_fadeSeconds` / `_gapSeconds` | `.5` / `.8` |

专用标签使用黑色正文、下方留边；不能引用普通、死亡或转场字幕实例。原持续声源通过 `L03_FOX_CHANT` 使用真实雪地吟唱素材。狐狸交谈笑声继续由原 `FOX_DIALOGUE_LAUGH_LOOP` 绑定处理。

### `Level03FallComicSequence`

挂在雪洞目标，与 `RespawnTransition 1557322339` 同对象。`_story` 引用唯一 Story；`_sources` 只接原三条假路；`_page` 引用完整 `Original_02` Texture2D。参数为淡入 `.35` 秒、完整停留 `4.5` 秒、淡出 `.35` 秒、`_contentFraction=.8`、`_pageInset=24`。时间参数不影响原世界模拟和物理设置。

### 原地图关系

| 对象 | 世界坐标或路径 |
| --- | --- |
| 狐狸 | `(78.04, 69.56)` |
| 下、中、上三条假路 | `(87.63, 67.42)`、`(87.78, 69.62)`、`(87.63, 71.88)`；各原 `1×1` Trigger |
| 洞底落点 | `(142.8, -2.5)` |
| 嗅觉拾取 `898187225` | `(140.66, -3)` |
| 迷宫返回 `LevelEnd 674109128` | `(147, 16.82)` → `Transform 334121949` `(72.2, 62.4)` |
| 真气味路径 | `(70.62, 72.07)` → `(74.3495532, 72.0295871)` → `(78.088338, 69.7699512)` |
| 真出口 `LevelEnd 270821398` | `(70.12, 72.03)` → `Transform 363961002` `(192.13, -1.42)` |

真路径只引用现有对象，不复制或重排路径点。假门附近 `(85.45, 69.76)` 的“潮湿气味”点是另一线索，不能接到 `_trueScentPath`。三路 Trigger、落点、返回与真出口均保留原坐标和目标。

## 验证

隔离 Unity 2022.3.62f3 实际 Play 专项 v3：328 PASS / 0 FAIL / 0 Error。运行时使用与待合入主工程相同的 17 份候选文件；未保存测试场景、未写正式存档或 PlayerPrefs。

- 三条假路均通过原 Rigidbody2D 实际移动穿过门框，再由后方原裂缝 Trigger 开始过渡。三路目标、触发范围和原重生坐标不变。
- 5 次 CG 开始，其中 4 次自然完成并提交（含同检查点重复坠落）、1 次中途取消；取消不传送、不计数，普通死亡也不播坠落 CG。
- 第 0/1/2/3 阶段全部对白经原 DialogueFlow、原打字机自然显示；狐狸行循环笑声且不叠声，愤怒主角行使用新半身图。会话关闭恢复原暂停。
- 引路歌词在听觉开启且交互前出现，普通字幕出现时让位；首次实际交互后吟唱停止，不因会话结束重开。
- 真气味独白、取消后同次访问不强开、离开重试、最后叫住全文，以及中途关闭听觉后的完成门控通过。真出口未加锁。
- 实际死亡/重生、原 GameSaveController 保存和恢复通过。共 4 次真实场景重载；三种旧档测试涵盖有嗅觉但无章节记录、无嗅觉无记录、已存在一个新章节记录。旧嗅觉档只恢复最低一次坠落，不猜测精确历史。
- 16:9 与 9:16 坠落截图为实际 Play 渲染，完整页等比、宽高不超过安全区 80%。第一关漫画另有 16:9 与 4:3 原流程实际截图及短回归，见 Level01Comic.md。

早期 v1/v2 的歌词失败已定位为原 NPC 启用阶段持续声源未成功启动。修复只在 OnEnable 的原 StartLoop 未成功时下一帧补一次启动，交谈/禁用取消，未改听觉条件或强制不断重开声源；v3 已通过真实歌词与会话检查。

歌词截图的专项短检结果另记：v4 为 15 PASS / 0 FAIL / 0 Error；等待原 8 字/秒实际显现六字后截图，已目视确认下方纯黑歌词可见且不遮挡角色，普通字幕让位及恢复通过。此次只补视觉检查，运行时代码未变。

边界：测试为功能专项，临时关闭了无关敌人、弹幕、听觉噪声和自动区域对白，测试入口用原 TryRelocate 定位。未逐格走完整个迷宫、未进行完整游戏通关或目标平台构建。第二关入口 Chapter03EntranceSequence 的现有独立验收见 Chapter03Entrance.md；本次保留其 Begin/Play/Completed/Clear 并核对目标互不混用，未再完整重播该入口长演出。现有吟唱音轨配文字并非新增的逐字配音，最终听感仍可在主工程完整试玩中调整。


最终结果须分别记录：编译与接线检查；第二关进入第三关入口演出；三条假路实际坠落、同门重复和取消；各阶段全文及立绘；吟唱与歌词让位；气味访问锁与最后叫住；实际死亡与返回；原存档保存/重载；三种旧档最低次数兼容。完整迷宫通关、平台构建和未执行的检查必须明确标为未验证，不把接线等同于通过。


## 用户指定的雪地音乐（2026-10-18）

三份桌面 MP3 与已有 AudioCatalog 文件 SHA256 完全一致，复用原 Clip/GUID，不重复导入。

| 文件 | Cue | 实际时机 |
| --- | --- | --- |
| 第二次见狐狸CG.mp3 | `BGM_L03_FOX_REUNION_CG` | 首次掉洞返回、`FallCount == 1` 时再次与狐狸交谈；会话内不逐句重启 |
| 雪地地下.mp3 | `BGM_L03_UNDERGROUND_SNOW` | 洞底迷宫房间的循环 BGM；视觉关闭且嗅觉开启仍使用本曲 |
| 雪地吟唱.mp3 | `L03_FOX_CHANT` / `NPC_SNOWMAN_CHANT` | 沿用原入口诗句及狐狸世界声场；交互后狐狸持续吟唱停止 |

`Level03FoxStory.OnConversationStarted` 仅在 stage 1、能听见且非末段警告时向原 `_reunionMusic` 请求一次。会话正常结束、取消和 Story.OnDisable 都调用 Stop；Endpoint 自身在听觉关闭或禁用时释放。重开听觉不会在同次会话补叠请求。原 `GameplayAudioDirector` 与 `MusicManager` 决定优先级、音乐音量、交叉淡化及房间恢复；狐狸笑声仍走原音效声部，不新增 AudioSource。

地下绑定使用主检查点 `43809565`，实际洞底 `1557322336` 为其子节点；原 `RoomMusicBinding.Matches` 已覆盖。只改此地下绑定的 normal cue 并清空第二关 smell 覆盖。地上狐狸区域和进入本章的过场仍延续第二关主题，地下则用这次明确指定的曲目。没有修改剧情记录、台词、存档格式、地图或出口条件。

正确出口的隐蔽雪岩/雪松与通行核对见 [雪地隐蔽通路](Level03HiddenPassage.md)。


## 假门坠落冰裂音（2026-10-18）

新增原创程序合成 `Assets/Audio/Level03Ice/Level03_IceFracture.wav`，1.45秒、48kHz立体声PCM16，无外部采样；包含主裂、分叉脆响和碎冰尾音，峰值-3.5dBFS且无削波。复用 `ICE_CAVE_COLLAPSE` 和现有 `AudioCueEndpoint 88000000000000214`，音量0.6、非循环、需听觉，勾选Ignore Listener Pause。音效仍由原SfxManager及音效滑条控制。

`CheckpointTransferSequence.OnStarted` 是默认空的可选表现接点。原PlayerRespawn只在入口校验通过、占用IsTransitioning后、Cover前调用一次；拒绝和同帧重复不调用。Level03FallComicSequence的 `_fractureAudio` 显式引用上述Endpoint，起声后仍沿用0.6秒遮黑、原整页CG、传送和剧情计数。PlayBeforeCommit仅ResetVisual，不截断音效尾部；Clear、OnDisable/OnDestroy、源门失效或取消停掉owner声部；Endpoint在听觉关闭时停声，不补播。

仅原三条假路639287598/1066397534/947283458通过白名单触发；不改变门、裂缝、碰撞范围、落点、正确出口、普通死亡或存档。没有新增运行时类、AudioSource或全局管理器。

实际隔离Unity Play专项：145 PASS / 0 FAIL / 0 Error；含三门真实物理触发、同门再次、听觉关闭、六种清理条件、正确出口与实际死亡。没有保存主场景或写正式存档/PlayerPrefs；此结果仅覆盖冰裂音及原坠落衔接，不代表全流程通关或目标平台构建。
