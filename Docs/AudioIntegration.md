# 音频接入与需求表补齐

2026-10-12 更新。正式工程为 `C:/Users/hecai65647/Documents/GitHub/Emergence`。本次按 `音效与音乐总表_20261010.xlsx` 的 AUD-00～36 共 37 项核对；逐项结果见 [AudioRequirementStatus.md](AudioRequirementStatus.md)。候选入库、预挂入口和真实玩法自动触发分别记录。

## 场景结构与集中换挂

八个已有场景均增量安装以下结构；不使用跨场景单例，不复制旧整合场景覆盖新关卡。

```text
Audio Manager                         GameplayAudioDirector
  Music                               MusicManager
    Primary / Secondary               两个独立 AudioSource
  SFX                                 SfxManager
  Requirement Cues                     待玩法候选的显式 Play / Stop 入口
```

- `Assets/Audio/Libraries/MusicLibrary.asset`：18 条音乐候选/状态版本。
- `Assets/Audio/Libraries/SfxLibrary.asset`：89 条音效（80 条已有导入、4 条原工程引用、5 条本轮程序占位）。
- 更换条目的 **Clip**，保留 **Id**，现有触发继续有效。Volume、Loop、Start/End Seconds、Minimum Interval 和 Priority 均可在库内配置；Priority 数值越小越优先。
- 两类管理器的 Volume / Muted 独立。音乐两个声部仅用于换曲淡化，音效池默认 12 声部；原世界听觉另有最强 6 路，不混为一个播放器。
- `SoundEmitter` 的本地 Clip 优先，留空后读取 Library + Cue Id；未知本地覆盖和原陷阱 `mao.wav` 保留。原 NPC 歌声、门、压力板集中引用四条 `EXISTING_*`，不替换原音色。

第一关正式独立场景已经迁入真实玩家和地图，音频引用使用本场对象。其余六个正式场景目前仍为内容骨架：音乐/环境配置及候选入口已预挂，缺少玩家、声场和真实事件时不会伪造玩法。迁入内容后执行 `Perception > 音频 > 安装或补齐音频管理器` 补齐明确引用；已有 Clip、参数和房间配置保留。

## 本轮新增的占位音频

源文件、生成器、哈希及技术检查位于本次交付目录 `output/音频补齐_20261012`，Unity 导入位置为 `Assets/Audio/Generated`。

| Id | 长度/播放 | 功能和实际连接 |
| --- | --- | --- |
| HEARING_DANGER_WARNING | 0.62 秒，一次 | 真实听觉负荷处于暴露且进入临界时提示；同一未归零负荷周期不重复。 |
| HEARING_RECOVERY | 0.38 秒，一次 | 自然恢复归零的弱反馈；关闭听觉不是恢复完成，重生归零不播。 |
| SNOW_AIR_LOOP | 24 秒，循环 | 第二关薄雪风；第三关地下雪地的风层。 |
| INNERWORLD_AMBIENCE_LOOP | 20 秒，循环 | 第三关地下空腔底噪；里世界独立入口也预挂，是否为同一叙事状态待确认。 |
| STAR_NIGHT_AIR_LOOP | 28 秒，循环 | 第五关稀薄环境层。 |

均为 48 kHz / PCM16 WAV。环境为非定位双声道，短音为单声道；平滑起止、无语义/旋律、保留峰值余量。程序周期边界技术检查通过，不等同于主观听审或最终混音。

## 配乐、环境和听觉规则

首两关沿用 v3 的默认短句：首次视觉展开/首次闭眼及听觉获得等状态短句，各房间/版本本局一次，普通探索不持续循环旋律。库内 `_loop_file` 仍是可选版本，不自动替换设计留白。标题音乐只跟已有 `Title Overlay` 的实际显示，不打开菜单、不替用户绑定开始/重试/返回标题流程；只有标题曲可以忽略该菜单持有的音频暂停。开场静默始终优先。

| 关卡/用途 | 音乐 | 非定位环境层 |
| --- | --- | --- |
| 开场 | 清理上一场景；脚本柔光事件才播 FAINT_FLICKER | 无 |
| 第一关 | L01_VISION_ON/OFF_cue_file | 无新增持续底噪 |
| 第二关 | L02_NORMAL / VISION_OFF_SMELL_ON_cue_file；实际解锁听觉后出现 | SNOW_AIR_LOOP |
| 第三关地下雪地 | NEW_RAIN_CANDIDATE 暂保留为待确认曲目，不因旧名称认定为雨关 | SNOW_AIR_LOOP + INNERWORLD_AMBIENCE_LOOP |
| 第四关海底 | NEW_L04_THEME；触觉未获/关闭时 NEW_TOUCH_OFF_BGM | SEA_ROOM_AIR_LOOP + SEA_OUTSIDE_WATER_LOOP |
| 第五关星夜 | BGM06 候选 | STAR_NIGHT_AIR_LOOP |
| 死亡 | NEW_DEATH_BGM；复活按原时序停止 | 清理房间底噪 |
| 标题 | BGM01 | 菜单暂停时由原 Listener 暂停房间音频 |
| 结局场景 | 自动播放 NEW_END_VOCAL 作为试听占位，可在 Inspector 关闭或换曲 | 无；不是好结局判定 |

第三关按用户后来确认的“第二、三关都是雪地，第三关为地下雪地嗅觉关”补环境；场景旧路径 `30_Level03_UndergroundRain.unity` 和旧曲 Id 保留兼容。雨声仍在库和候选入口，未自动错放到地下雪地。

房间环境始终随真实听觉开关；不提供方向弧，不冒充敌人/管道/广播的方位线索。场景配乐默认作为玩家呈现，已解锁后不强制随听觉关闭；Rooms.Gate With Hearing 可改，第二关 Require Hearing Unlock 独立控制获得前后的出现。

旧整合场景仍使用 `PlayerRespawn.CurrentRespawnPoint` 的明确引用分房间；第二关额外检查点 `respawn (1)` 显式登记。正式独立场景按 Scene ID 配本关，不用距离猜测。死亡、切房间、禁用、结局和标题显隐清理/恢复各自请求。

世界声音继续 `SoundEmitter → SoundField → HearingSensor → HearingPresenter`：关闭听觉仅停止接收，世界继续运行；重开不补播过期声音。声音穿墙，只按距离衰减，声像/方向弧仍是原规则。混音音量不会改变声源 Loudness、空间范围或玩法感知强度。

## 真实事件补齐与职责

| 类（Assets/Scripts 下） | 职责、明确依赖与接线 |
| --- | --- |
| Audio/GameplayAudioDirector | 读取真实感官、生命、重生、开场、HUD用户开合、字幕、标题显隐；管理房间配乐/底噪。挂 Audio Manager，字段引用本场对象。 |
| Audio/NpcDialogueAudioFeedback | 独立的 NPC 表现适配，读取 InteractionController.CurrentSpeaker/CurrentLine；显式绑定 NPC、交流引子和句音，不修改歌声或台词。挂 Audio Manager。 |
| Audio/HearingRiskAudioFeedback | 只读 HearingNoiseLoad.IsExposed/IsCritical/Load 和 Health；临界一次、归零恢复；不改变负荷、20秒区域参数、伤害或暂停。挂 Audio Manager。 |
| Audio/PasswordAudioFeedback | 订阅原 PasswordPanel 的 Opened/ConfirmationAttempted/Closed，覆盖 OnGUI 无 Button 的交互；挂密码面板所在对象。 |
| Audio/AudioCueTrigger | 一个候选的可配置 Play/Stop 入口；不自行发明区域、计时、攻击或剧情。空间线索必须引用实际 SoundEmitter。挂 Requirement Cues 子项。 |
| Audio/WorldAudioRelay | 原推箱实际位移、双板真实蓄力、影兽真实状态/步伐；挂实体，引用独立空间声源，不改 AI/物理。 |
| UI/ScreenTextPresenter | 保留 MessageBegan/Ended，新增实际 TMP 字符显现通知；跳过空白标点，掉帧一帧最多通知一次，不补刷漏字。 |
| UI/EmergenceHudView | 只在成功的用户 ToggleCluster 后通知开合，NPC自动收起不冒充用户操作。 |
| UI/PasswordPanel | 只新增表现事件，密码判断和暂停恢复所有权不变。正确确认只播确认声，不同时叠自动关闭声。 |

NPC 两组现成音色逐个显式引用作为占位；Inspector 的 Role Note 明确“入口/走廊身份和正式台词待确认”。不根据台词猜真假，不把无语义短音当录音。实际对话是整句显示，因此每次真实换句一次；交流结束/换人清旧声，交谈仍由原 SingingNpc 停歌/恢复歌。

死亡保持原 `Health.Died / Revived` 和约 0.65 秒复位，不为听完音乐延长；死亡曲开头不再叠独立碎裂。`DEATH_TEXT_APPEAR` 在实际死亡字幕开始时整句一次；死亡逐字音默认关闭。普通字幕的真实字符声节流且受听觉门控，开场不额外加字音。声音不锁移动、不延迟字幕、不改变重生后感官状态。

## 未实现需求的预挂入口

每场景 `Audio Manager/Requirement Cues` 下有 29 个候选入口，素材编号及管理器引用已挂。对象名带 AUD 编号与“待玩法”，Awaiting Gameplay 标记保留。后续真实脚本或 UnityEvent 调用 `AudioCueTrigger.Play()` / `Stop()` 即可；单次/循环在 Inspector 配置。方向、敲管、铃片、门板条目在有 SoundField 的场景预挂空间声源，但最终位置需要关卡指定；无声场时不会回退成平面音伪装方位。

这些入口涵盖谎言质感、攻击三阶段、方位、弹幕锁定预演/取消、雨层、最后观测位置候选、重试复位、里世界进出/环境、旧换项、海底三次敲管、广播开关/静噪、首次听见世界三素材和天气变化。它们默认不会自动播放，不能算真实玩法验收通过。

目前仍缺的内容是：谎言/NPC/广播的最终语义文案或配音、实际攻击预备/预演规则、管道时序与声源点、里世界明确出入节点、天气状态以及结局分支脚本。现有 7 个 LevelEnd 是普通房间传送，不将坠落声错绑其上。当前敌人失联即停/巡逻，无“到最后观测点”状态。当前四固定感官槽没有旧两行换项，不给数字键再叠换项音。

结局已有 `PlayGoodEnding()`、`PlayOrdinaryEnding()`、`PlaySilenceEnding()`、`PlayEnding(string)`、`ResumeGameplayMusic()`；后续真实结局脚本调用，彼此共用唯一音乐管理器。自动结局候选只是便于目前空场景听到音乐。

## 安装与验证

编辑器安装器 `AudioIntegrationSetup` / `AudioIntegrationGameplay` / `AudioIntegrationRequirements` 只在编辑期导入、备份、补引用，不进入运行时。重复安装只补缺；正式安装备份当前内存场景，增量修改后恢复原活动场景，不复制 staging 的 .unity。

验证记录由本轮实际 Unity 结果补入；不能把库文件存在等同于真实触发完成。最终还需专业音频处理音乐循环接缝、整体验听与目标平台混音。程序技术检查和自动化检查不代替这些项目。

本轮隔离 Unity 2022.3.62f3 实际结果：8 场景补装成功，18 条音乐、89 条音效引用有效；运行时反馈检查 55 项通过，场景引用检查 2158 项通过。运行时检查覆盖 NPC 句音去重、临界/恢复、用户开合、密码正确/错误与暂停所有权、标题暂停、死亡整句、TMP 字符通知和音乐编辑期缓存安全；场景检查核对对应资源引用和每场29个待玩法入口，不代表37项全部已完成。


正式工程实际安装已完成：8个场景全部保存成功，音乐库18条、音效库89条，管理器引用有效；已恢复原活动场景 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`。场景与改动文件备份见本次交付目录 `BeforeInstall/20261012_022629`，完整记录见 `ActualInstallReport.json`。
