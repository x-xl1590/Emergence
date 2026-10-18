# 第三章：狐狸、假路与雪洞

本文说明 `GameScenes` 中第三章的剧情、演出、存档和接线。地上狐狸与地下迷宫使用原世界坐标。层级中的旧 `L04` 分组名不改变地下迷宫属于本章的剧情关系。

## 职责与依赖

| 组件 | 职责 | 主要依赖 |
| --- | --- | --- |
| `Level03FoxStory` | 选择狐狸台词，记录成功坠落，排队落地独白，触发真气味/最后叫住及告别音乐阶段，兼容旧嗅觉存档 | 原 `SingingNpc`、`DialogueFlow`、`ScentMarker`、七个剧情记录及一个音乐记录、`PlayerRespawn`、`Health`、`LevelFlow` |
| `NpcDialogueOverride` | 提供单个 NPC 的可选会话内容 | `SingingNpc.GetConversationLines` |
| `DialogueFlow` | 会话输入、暂停、逐句推进、镜头与 UI 归还 | 原玩家、感官、生命、`NpcDialogueView` |
| `Level03FallComicSequence` | 三条假路首次成功坠落前将新 PSD 原画四格依次淡入；后续仍接受原过渡但跳过 CG | `CheckpointTransferSequence`、原 `PlayerRespawn`、原 `Level03FoxStory.FallCount` |
| `ICheckpointTransferStory` | 将真实传送提交结果交给本关剧情，并读取本次落地文字 | `OnTransferCommitted`、`GetTransferMessages` |
| `Level03FoxChant` | 第三关地图恢复后先响吟唱，再逐句淡入金字；交互前可近距离续播，正文与演出让位 | 原 `SoundEmitter` / `SfxManager`、感官、检查点、专用 `ScreenTextPresenter` |
| `NpcDialogueAudioFeedback` | 狐狸发言时循环笑声，主角发言或会话结束时停止 | 原对话状态、听觉和音效设置 |
| `GameSaveController` | 保存、恢复原检查点和永久完成记录 | 原 `SaveIdentity`、`DialogueTrigger.Completed`、`SaveData` |

`SingingNpc.OnEnable` 请求原持续声源；如果同对象启用阶段首次 `StartLoop` 未成功，只在下一帧补启动一次。交谈和禁用会取消该请求，禁用声源不会被重新启用，也不会逐帧重启被主动停止的音频。

`Level03FoxStory` 不传送玩家，不持有第二套生命或感官状态，不修改全局时间、物理或 UI，不单独写存档。`PlayerRespawn` 仍独占传送、重生点、暂停与清理；`DialogueFlow` 仍独占会话生命周期。

```mermaid
flowchart TD
    L02[第二关原出口] --> R[原 PlayerRespawn]
    R --> E[原第三关入口过渡与坐标]
    E -->|揭幕恢复游玩| Chant[Level03FoxChant 音乐后金字]
    B[三条原假路 LevelEnd] --> R
    R --> U[雪洞目标 RespawnTransition]
    U --> C[Level03FallComicSequence]
    C --> Q{原 FallCount 为 0?}
    Q -->|是| P[新 PSD 原画四格]
    Q -->|否| CT[原 CommitTransfer]
    P --> CT
    CT --> S[Level03FoxStory]
    S --> F[原七个剧情完成记录]
    F --> SAVE[原 GameSaveController]
    S -->|第一次| T[原黑幕字幕]
    S -->|第二次起揭幕后| Temp[临时 DialogueTrigger 无存档身份]
    Temp --> FLOW[原 DialogueFlow]
    S -->|狐狸会话| FLOW
    FLOW --> UI[原半身立绘与对话框]
    SC[原真气味 ScentMarker] --> S
    S -->|最后叫住实际开始| MF[告别音乐 DialogueTrigger 加 SaveIdentity]
    MF --> SAVE
    MF --> DIR[原 GameplayAudioDirector]
    DIR --> MUSIC[原 MusicManager 连续播放]
```

## 入口演出与假路坠落

两个入口共用原 `PlayerRespawn`，目标点和内容独立。

| 用途 | 原入口 | 目标 | 配置 |
| --- | --- | --- | --- |
| 第二关进入第三关 | `LevelEnd 1920853634` | `Transform 521232174`，世界 `(69.48, 55)` | 原 `RespawnTransition 521232177`；`Chapter03Entrance` 为空、Messages 为空、Hold 为 0 |
| 第三关三条假路坠落 | `639287598`、`1066397534`、`947283458` | `Transform 1557322336`，世界 `(142.8, -2.5)` | `RespawnTransition 1557322339` 与同目标 `Level03FallComicSequence` |

第三关入口旧黑场狐狸对话框及立绘层级已经移除。原过渡提交入口坐标并完全揭幕后，`Level03FoxChant` 先响吟唱 1 秒，再显示金色得意体、无框无描边的四句诗，每句整句淡入/停留/淡出；玩家可正常移动。该流程不计坠落或狐狸交互，详见 [地图内狐狸吟唱](Chapter03Entrance.md)。第一至第二关雪行 CG 保留原流程。

假路首次坠落为：原黑幕 → 新 PSD 四格依次浮现 → 原 `CommitTransfer` → `OnCommitted` 标记成功坠落 → 原第一次黑幕台词 → 原揭幕。漫画按踩裂冰面、跨格坠落、惊叫特写、地下落地顺序叠加，开始时间为 0 / 1.6 / 3.4 / 5.2 秒，各格淡入 .35 秒，完整页停留 2.2 秒；整页等比限制在安全区宽高 80%，共享白纸底，跨格人物完整保留。资源和参数详见 [第三关 PSD 坠落漫画](Level03FallComic.md)。

保留原首次规则：`FallCount > 0` 后不再播 CG，但 `CanPlay` 仍接受三条原假路及同检查点重复坠落，继续原传送和计数。第二次起 `GetTransferMessages` 返回空，等原黑幕完全揭开、玩家存活且 Flow 空闲后累计 .15 秒，通过原对话框显示本次括号独白；第四次及以后重复第三段。首次 CG 取消、源失效或死亡不提交、不计数；普通死亡/重试/读档不启动本演出。

雪洞目标不复用第三关入口诗句。所有暂停、移动许可和检查点提交仍归原 `PlayerRespawn`；没有新增全局状态或传送管理器。

## 剧情阶段与完整文案

阶段按成功坠落次数计算，不要求三个不同的门，也不强制先走哪一条路。第三次以后次数封顶；只有首次成功坠落前播放 CG。第二次起在落地揭幕后通过原对话框呈现内心独白，不再放进黑幕；第四次起重复第三段。以下“我”为主角，“阿鲁姆”为狐狸的显示名。

### 引路吟唱

地图恢复后的入场吟唱和交互前歌词使用以下四句原文，显示时各包一对中文双引号：

> 它落在凶手的手上，和孩子金色的头上
>
> 它落在爱人的床上，和孤独的面包上。
>
> 而那雪，那白色、那沉默、那柔软、那致命的雪
>
> 用遗忘与睡眠的裹尸布覆盖了整个世界。

入场会先用原 SfxManager 播放同一吟唱素材，进入原狐狸声源范围后交还空间声源。交互后清空歌词并停止本 NPC 的持续吟唱。素材与歌词共同表现，不将其描述为四句文本的逐字录音。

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
| 我 | 你这个骗子 | 生气 |
| 阿鲁姆 | 哦呵呵，抱歉抱歉，我刚才记错了，是右边那扇门才对（奸笑） | — |

原来此处过早揭示真气味方向的第四句不再出现。真气味的判断按最新要求在任意阶段踩到正确红色路径即可触发。

### 第二次坠落与“狐狸2”

落地揭幕后，原对话框按两句依次显示：

> （可恶，又掉下来了，那个狐狸精果然在骗我！）
>
> （不会吧，又要走一次迷宫了吗！）

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 我 | 你果然又在骗人！你这奸诈的怪狐狸，这次怎么解释！！！ | 生气 |
| 阿鲁姆 | 桀桀桀，哎呀哎呀，实在是太——抱歉了，我这脑子，上了年纪总是记不住事，在这守着山林时间长了难免会忘记。 | — |
| 阿鲁姆 | 去左边的门看看吧，只剩这一个门了，这次绝对绝对不会再出错了 | — |
| 我 | 哼！这次再骗我我就把你做成狐狸地毯！！ | 生气 |

### 第三次坠落与“狐狸3”

落地揭幕后，原对话框按四句依次显示：

> （呃呃啊啊啊啊！我怎么会在同一个地方摔三次啊！！！）
>
> （这个该死的狐狸我出去扒了他的皮！）
>
> （不会吧，又又又要走一遍！）
>
> （饶了我吧！）

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | emm，没想到你真的又信了，我已经笑累了，你回去吧。 | — |
| 阿鲁姆 | 这里没有出口，只有无限的回廊，我负责守卫的是一片没有出路的山林。你也看到了，三个门都是假的，你还是不要白费力气了。 | — |
| 我 | 开什么玩笑，你这个只会骗人的坏狐狸，居然耍了我三次！！！ | 生气 |
| 我 | 我再也不会相信你了！ | 生气 |

### 真气味线索与最后叫住

玩家在任意坠落阶段开启嗅觉并踩到真实红色气味路径后，主角独白为：

> （是和刚才一样的脚印，并且通向了远处的围墙，这只狐狸又在骗我。）

独白完整结束后，玩家仍在正确路径上且听觉开启，狐狸直接叫住她：

| 说话人 | 台词 | 主角立绘 |
| --- | --- | --- |
| 阿鲁姆 | 你去哪，这边才是正确的路哦，桀桀桀 | — |
| 我 | 我不会再相信你了 | 默认 |
| 阿鲁姆 | 去了那边你就再也回不来了。 | — |
| 我 | ..... | 默认 |
| 我 | （还是不要相信他了） | 默认 |

显式生气立绘只用于表中标为“生气”的主角句。其余主角句继承原默认半身图；狐狸立绘继承 `SingingNpc.Portrait`，不改现有半身布局职责。

## 七个剧情记录与告别音乐记录

| 记录 | 提交时机 |
| --- | --- |
| `Fall1` | 第一次白名单假路传送真实提交 |
| `Fall2` | 第二次白名单假路传送真实提交 |
| `Fall3` | 第三次白名单假路传送真实提交 |
| `MetFox` | 第一次实际狐狸交互开始，包括听觉关闭时的省略号会话 |
| `FoxFinalDialogue` | 第三阶段狐狸对话完整结束，且全过程听觉有效 |
| `ScentClue` | 真实气味路径上的主角独白完整结束 |
| `LastWarning` | 最后叫住的混合对话完整结束，且全过程听觉有效 |
| `DepartureMusicStarted` | 最后叫住的会话实际开始且听觉有效；取消对白不回退 |

原七个剧情记录与新增告别音乐记录均使用原 `DialogueTrigger` 与 `SaveIdentity`：GameObject 和脚本保持启用，`BoxCollider2D` 禁用。关闭整个 `DialogueTrigger` 会让原 `DialogueFlow` 取消区域对白，因此不能这样配置。

记录在场景中预先序列化，供 `GameSaveController.Awake` 收集。完成时调用 `MarkCompleted`，通过原事件标脏并在帧末保存；读档由原 `RestoreCompleted` 恢复。持久数据仍是 `SaveData.Objects[].DialogueCompleted`，无需新增存档格式、第二份计数文件或全局状态。告别音乐记录的稳定 ID 为 `8328ce63a81b4d81b46c7022d99ef65a`；它只决定曲目阶段，不增加坠落次数。第二次起每次落地对白另用无 SaveIdentity 的临时令牌，不进入这些持久记录。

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

Story 在 Awake 从已有玩家缓存 Health，OnEnable 订阅会话、感官及死亡/复活事件，OnDisable 解订阅并清理待播落地对白。首次交互标记 `MetFox`，停止并禁用本 NPC 的持续 `SoundEmitter`，后续会话结束不会重新开始吟唱。读档恢复完成记录后也检查该状态，不仅在 Awake 检查一次。无听觉会话可消费 `MetFox`，但不能消费 `FoxFinalDialogue` 或 `LastWarning`；会话中外部关闭听觉也不算完整听过。

真气味独白只要求嗅觉开启、玩家距原真实路径不超过 `.35`，不要求坠落次数、已认识狐狸或 `FoxFinalDialogue` 完成。通过 `DialogueFlow.TryBeginRegion` 读独白，`requiresVision=false`，关闭视觉仍可阅读。已开始的独白沿用原会话取消语义，不因外部关闭嗅觉新增全局取消规则。

一次访问只有成功发起后才锁定。取消后站在路径上不会立即重开；离路径超过 `.45`（含 `.1` 滞后）或 `PositionRevision` 改变后才允许重新访问。普通暂停和关闭感官不清除此锁。

独白完整结束后仍在正确路径内且嗅觉/听觉开启，即发起原叫住对话，不再要求额外移动 `.15` 或距狐狸8格内。警告成功发起也锁定本次访问；取消/中途听觉失效后必须离开 `.45` 再进入才重试，原地不重播。传送、死亡、读档和全局暂停期间禁止启动；`PositionRevision` 改变清本次访问，异地不能叫住。已完整结束的 `LastWarning` 沿用原存档一次性，不因重复踩线刷屏；真出口仍无新增剧情锁。

Chant 在第三关真实入场后，或交互前距狐狸不超过 `8` 且原声源循环时播放四句。听觉有效、游戏正常运行才推进；普通剧情/暂停/关听觉让位并保留当前句序，恢复后重新淡入当前句。交谈、死亡、改去其它检查点或禁用则取消；读档不补播入场。详见 Chapter03Entrance.md。

第二次起的落地对白只由真实 `OnTransferCommitted` 登记，快照检查点、PositionRevision 和本次完整括号文本；等 IsTransitioning/IsRespawning 结束、健康存活、时间和音频恢复且原 Flow 空闲后计 .15 秒。临时 DialogueTrigger 先在 inactive GameObject 上配置 `isTrigger=true` 且 Collider disabled，再加组件并激活，带 DontSave、不带 SaveIdentity；完成即清理。取消/禁用令其失活，由原 Flow 仅取消自己持有的无效 region 并恢复 UI/暂停；死亡、复活/读档、位置版本变化或再度传送清掉待播，绝不从 FallCount 补播。临时令牌完成与否不会改变原坠落次数。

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
| `_departureMusicStarted` | `DialogueTrigger 880310190173`，稳定音乐阶段记录 |
| `_fallDialogueDelay` | `.15` 秒，原揭幕完成后的游玩时间 |
| `_scentDistance` | `.35`，原路径距离判定；旧 `_departDistance/_warningHearingDistance` 仅隐藏保留序列化兼容，不参与触发 |

八个持久记录的 `_flow` 接同一 `DialogueFlow`，`_camera` 留空，`_requiresVision=false`，禁用 Collider。`ScentClue` 可在 Inspector 保留同一条独白作为配置说明；其余记录不需要自动区域台词。

### `Level03FoxChant`

| 字段 | 引用或参数 |
| --- | --- |
| `_story` / `_fox` / `_player` / `_senses` / `_song` / `_flow` | 同一套本章对象 |
| `_respawn` / `_worldFlow` | `1508458338` / `1508458336` |
| `_entryCheckpoint` / `_sfx` / `_entryChantCue` | `521232174` / `554293389` / `L03_FOX_CHANT` |
| `_ordinaryText` / `_lyrics` | 普通字幕 `1414276847` / 独立字幕 `880310190304` |
| `_hearingDistance` / `_musicLeadSeconds` | `8` / `1` |
| `_fadeInSeconds` / `_holdSeconds` / `_fadeSeconds` / `_gapSeconds` | `.65` / `4` / `.7` / `.4` |

专用标签 `880310190313` 为金色得意体、独立无描边材质，中心在画面高度72%，左右各留8%；不能引用普通、死亡或转场字幕实例。整句淡入不使用打字机。原持续声源通过 `L03_FOX_CHANT` 使用真实雪地吟唱素材；狐狸交谈笑声仍由原 `FOX_DIALOGUE_LAUGH_LOOP` 绑定处理。

### `Level03FallComicSequence`

挂在雪洞目标，与 `RespawnTransition 1557322339` 同对象。`_story` 引用唯一 Story，`_sources` 只接原三条假路；`_panels` 配置新 PSD 导出的四张同画布透明 Texture2D，`_page` 配完整合成图作为兼容回退。揭示时间0/1.6/3.4/5.2秒，单格淡入.35秒、整页初始淡入.25秒、最终停留2.2秒、淡出.4秒，安全区比例.8、边距24。首次门槛读取原 FallCount；没有单独“CG已播”存档。资源、回退、生命周期与逐格检查接口见 [Level03FallComic.md](Level03FallComic.md)。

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

以下为旧行为的历史验证记录（每次坠落播放 CG 的检查已被 2026-10-18 首次播放规则取代，并非本次验证结果）。

隔离 Unity 2022.3.62f3 实际 Play 专项 v3：328 PASS / 0 FAIL / 0 Error。运行时使用与待合入主工程相同的 17 份候选文件；未保存测试场景、未写正式存档或 PlayerPrefs。

- 三条假路均通过原 Rigidbody2D 实际移动穿过门框，再由后方原裂缝 Trigger 开始过渡。三路目标、触发范围和原重生坐标不变。
- 5 次 CG 开始，其中 4 次自然完成并提交（含同检查点重复坠落）、1 次中途取消；取消不传送、不计数，普通死亡也不播坠落 CG。
- 第 0/1/2/3 阶段全部对白经原 DialogueFlow、原打字机自然显示；狐狸行循环笑声且不叠声，愤怒主角行使用新半身图。会话关闭恢复原暂停。
- 引路歌词在听觉开启且交互前出现，普通字幕出现时让位；首次实际交互后吟唱停止，不因会话结束重开。
- 真气味独白、取消后同次访问不强开、离开重试、最后叫住全文，以及中途关闭听觉后的完成门控通过。真出口未加锁。
- 实际死亡/重生、原 GameSaveController 保存和恢复通过。共 4 次真实场景重载；三种旧档测试涵盖有嗅觉但无章节记录、无嗅觉无记录、已存在一个新章节记录。旧嗅觉档只恢复最低一次坠落，不猜测精确历史。
- 16:9 与 9:16 坠落截图为实际 Play 渲染，完整页等比、宽高不超过安全区 80%。第一关漫画另有 16:9 与 4:3 原流程实际截图及短回归，见 Level01Comic.md。

早期 v1/v2 的歌词失败已定位为原 NPC 启用阶段持续声源未成功启动。修复只在 OnEnable 的原 StartLoop 未成功时下一帧补一次启动，交谈/禁用取消，未改听觉条件或强制不断重开声源；v3 已通过真实歌词与会话检查。

历史歌词 v4 为 15 PASS / 0 FAIL / 0 Error，当时验证的是下方黑字打字机；该表现已被地图内金字整句淡入替代，不能作为当前金字或本次坠落改动的验收。

边界：测试为功能专项，临时关闭了无关敌人、弹幕、听觉噪声和自动区域对白，测试入口用原 TryRelocate 定位。未逐格走完整个迷宫、未进行完整游戏通关或目标平台构建。当前第二关进入第三关已改为揭幕后音乐与金字，配置和独立验收入口见 Chapter03Entrance.md；旧 Chapter03EntranceSequence 黑场对白不再挂场景。现有吟唱音轨配文字并非新增的逐字配音，最终听感仍可在主工程完整试玩中调整。


最终结果须分别记录：编译与接线检查；第二关进入第三关入口演出；三条假路实际坠落、同门重复和取消；各阶段全文及立绘；吟唱与歌词让位；气味访问锁与最后叫住；实际死亡与返回；原存档保存/重载；三种旧档最低次数兼容。完整迷宫通关、平台构建和未执行的检查必须明确标为未验证，不把接线等同于通过。


## 用户指定的雪地音乐与告别连续配乐（2026-10-18）

三份桌面 MP3 与已有 AudioCatalog 文件 SHA256 完全一致，复用原 Clip/GUID，不重复导入。

| 文件 | Cue | 实际时机 |
| --- | --- | --- |
| 第二次见狐狸CG.mp3 | `BGM_L03_FOX_REUNION_CG` | 保留首次掉洞返回的原单次会话用途；会话内不逐句重启 |
| 第二次见狐狸CG.mp3 | `BGM_L03_FOX_DEPARTURE_LOOP` | 最新指定：最后叫住开始循环，取消对白后继续，延续到第四关入场CG与落地后 |
| 雪地地下.mp3 | `BGM_L03_UNDERGROUND_SNOW` | 洞底迷宫房间的循环 BGM；视觉关闭且嗅觉开启仍使用本曲 |
| 雪地吟唱.mp3 | `L03_FOX_CHANT` / `NPC_SNOWMAN_CHANT` | 第三关揭幕后诗句及狐狸世界声场；交互后狐狸持续吟唱停止 |

`Level03FoxStory.OnConversationStarted` 仅在 stage 1、能听见且非末段警告时向原 `_reunionMusic` 请求一次。会话正常结束、取消和 Story.OnDisable 都调用 Stop；Endpoint 自身在听觉关闭或禁用时释放。重开听觉不会在同次会话补叠请求。原 `GameplayAudioDirector` 与 `MusicManager` 决定优先级、音乐音量、交叉淡化及房间恢复；狐狸笑声仍走原音效声部，不新增 AudioSource。

地下绑定使用主检查点 `43809565`，实际洞底 `1557322336` 为其子节点；原 `RoomMusicBinding.Matches` 已覆盖，地下继续使用《雪地地下》。第二关和地下房间不因本次告别循环改曲。

最新告别循环复用已导入 Clip（GUID `268cfa7aa0495719a9d657a846babbab`），新 Cue `BGM_L03_FOX_DEPARTURE_LOOP` 为 loop=true、volume=.38；旧 `BGM_L03_FOX_REUNION_CG` 仍为非循环。实际最后叫住开始且 CanHear 时，Story 标记 `_departureMusicStarted`。正常结束、取消、Story禁用不会撤销这一已持久化音乐阶段；声音实际许可仍由原 Director 计算，关闭听觉静音，用户暂停仍暂停。

`GameplayAudioDirector.RoomMusicBinding` 的 `_storyMusicStarted/_storyMusicCue` 在原解锁/听觉门控之后、感官变体之前选择音乐。第三关地上绑定 `_checkpoint=766638035`、附加 `334121949`，告别前保留原 normal 和 `_smellCue`，告别后剧情 Cue 优先；第四关工厂 `_checkpoint=2075100963`、附加 `1973909053` 的 normal 使用同一告别 Cue。两者 `_transferContinuousCue` 均为该 Cue：只有原 IsTransitioning 时临时允许跨 Listener 暂停继续，普通暂停没有该许可。同 ID 的 Play 只更新暂停许可，不重置进度，因此从第三关告别、第四关入场 CG 到工厂揭幕后保持同曲接续。

新音乐记录 `DialogueTrigger 880310190173` 位于原记录父节点，Collider禁用、组件启用、Flow接 `1703722153`、空行、requiresVision=false、无camera；同对象 SaveIdentity 为 `8328ce63a81b4d81b46c7022d99ef65a`。原保存器在 Awake 收集并保存，不新建存档格式。旧档已有 LastWarning 完成时，在读档/游玩稳定后补记音乐阶段，不重播对白。死亡/重生、重新进入地下或离开这些房间仍由原房间与听觉选择接管。

本次无新增 MonoBehaviour、AudioSource 或音乐管理器。未改三条假路、正确出口、碰撞、原脚本/meta GUID 或其它关卡玩法。

正确出口的隐蔽雪岩/雪松与通行核对见 [雪地隐蔽通路](Level03HiddenPassage.md)。


## 假门坠落冰裂音（2026-10-18）

新增原创程序合成 `Assets/Audio/Level03Ice/Level03_IceFracture.wav`，1.45秒、48kHz立体声PCM16，无外部采样；包含主裂、分叉脆响和碎冰尾音，峰值-3.5dBFS且无削波。复用 `ICE_CAVE_COLLAPSE` 和现有 `AudioCueEndpoint 88000000000000214`，音量0.6、非循环、需听觉，勾选Ignore Listener Pause。音效仍由原SfxManager及音效滑条控制。

`CheckpointTransferSequence.OnStarted` 是默认空的可选表现接点。原PlayerRespawn只在入口校验通过、占用IsTransitioning后、Cover前调用一次；拒绝和同帧重复不调用。Level03FallComicSequence的 `_fractureAudio` 显式引用上述Endpoint，起声后仍沿用原遮黑与成功提交；首次显示新PSD逐格CG，后续跳过CG但冰裂仍由同一入口播放。PlayBeforeCommit仅ResetVisual，不截断音效尾部；Clear、OnDisable/OnDestroy、源门失效或取消停掉owner声部；Endpoint在听觉关闭时停声，不补播。

仅原三条假路639287598/1066397534/947283458通过白名单触发；不改变门、裂缝、碰撞范围、落点、正确出口、普通死亡或存档。没有新增运行时类、AudioSource或全局管理器。

实际隔离Unity Play专项：145 PASS / 0 FAIL / 0 Error；含三门真实物理触发、同门再次、听觉关闭、六种清理条件、正确出口与实际死亡。没有保存主场景或写正式存档/PlayerPrefs；此结果仅覆盖冰裂音及原坠落衔接，不代表全流程通关或目标平台构建。

## 本次验证边界

新 PSD 逐格 CG 底层隔离 Play 有133项通过。后续专项已实测首落CG门槛、第二/三次揭幕后0.15秒的原框括号独白，以及最后叫住起循环曲、取消后继续、跨第四关完整CG/落地同音源进度连续。普通暂停、听觉开关、循环回环和原记录/检查点恢复通过；首轮两项测试漏开启听觉，修正测试后补测61项全部通过、运行错误0，没有为此改实现。具体证据见工作目录 Validation/Followup 与 FollowupCorrected，不能将历史328/15/145项视为新增功能验收。

独白时 NpcDialogueView 按主角Image实际绘制矩形临时增加正文左margin，避开4:3画面里的立绘；普通NPC会话、隐藏及禁用恢复原margin，窗口变化重新计算，无新Inspector字段，不改字体/字号/场景布局。此项另做真实截图与恢复验证。

测试临时关闭无关危险与自动对白；嗅觉线索用原完成令牌安排状态，读档专项使用原RestoreCompleted/RestoreCheckpoint路径，未执行完整存档菜单/跨进程读档、完整迷宫通关或目标平台构建。


## 狐狸笑声不再无限重复（2026-10-18用户确认）

问题是旧_speakingLoopCue在DialogueFlow.IsReading期间一直PlayLoop，文字打完后等待按键仍属于IsReading，因此同一句无限重复。当前唯一狐狸binding（NpcDialogueAudioFeedback906990372，npc88000000000000009）清空_speakingLoopCue与_lineCues，仅_conversationStartCue指向FOX_DIALOGUE_LAUGH_ONCE。新cue复用原笑声Clip GUID4ad8d2b93bc4456c964b2937923c9815，volume .6、loop=false，原音频未重剪。

最新修复改为整段会话第一次狐狸发言只请求一次；后续台词与听觉刷新均不重播，主角说话/取消/结束/关闭听觉/禁用立即StopOwner。完整结束后再次交互才可再响一次。NpcDialogueAudioFeedback移除PlayLoop及逐帧恢复循环分支；旧_speakingLoopCue字段保留序列化兼容，非空时仅作为一次会话引子并抑制后续逐句音。旧FOX_DIALOGUE_LAUGH_LOOP条目保留，但兼容入口也只用PlayOneShot；雪人和其它NPC绑定不改。持续到第四关的BGM_L03_FOX_DEPARTURE_LOOP是独立音乐用途，仍然循环。


上一版逐句单次语音与独白布局隔离Play：97 PASS / 0 FAIL / 0运行错误。真实等待原笑声音轨完整播完后再多等1秒，当前句持续等待按键而不重播；换狐狸句只播一次，主角接话/结束/取消/关闭听觉/禁用均清掉owner声部，独立BGM保持循环。16:9与4:3逐一显示二、三次掉落全部6句，括号/正文均可见，避免立绘遮挡，普通会话/隐藏/禁用恢复原margin。测试边界同上。同期新增的26个Inspector剧情字段与场景配置完整保留，编译双目标通过。


2026-10-18整段笑声追加隔离Play：45 PASS / 0 FAIL / 0运行错误，含换第二/第三句不重播、听觉刷新不重播、关闭/取消清理、旧loop序列化配置迁移为一次引子，以及BGM独立保持。此结果覆盖语音专项。正确路径追加隔离Play：163 PASS / 0 FAIL / 0运行错误，0/1/2/3次坠落且最终狐狸对白记录始终未完成，使用原Motor从近/中/远端真实走入，原地衔接独白/警告/BGM；完成不重复、取消离开重入可重试、嗅觉/听觉门控、真实死亡与重定位后异地不触发均通过。初轮测试中段准备点未考虑玩家真实碰撞范围，修正测试入口的真实包围盒/扫掠后通过，没有为此修改地图或运行时代码。所有测试零场景保存/正式存档/PlayerPrefs写入；未做完整关卡通关或构建。


2026-10-18笑声时长：当前FOX_DIALOGUE_LAUGH_ONCE及旧兼容FOX_DIALOGUE_LAUGH_LOOP均配置_startSeconds=0、_endSeconds=2，复用现有AudioCuePlayback片段结束逻辑，只播放原素材前2秒。原MP3/GUID保留；整段会话一次、后续句子/听觉刷新不重播及BGM持续规则保持。已核对两个Cue与场景首句绑定；本次仅播放区间配置，未重跑完整Play或构建。
