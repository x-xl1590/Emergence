# 音频需求接入状态表

本表对照原总表 AUD-00～36 共37项，记录本轮实现方式与未闭环内容。它是接线状态，不是听感、Unity运行或目标平台验收结论。正式安装与 Unity 检查结果由主任务在验证列另行补填。

最新内容口径：第二关为雪地听觉，通关掉入地下；第三关为地下雪地嗅觉。第二关使用 `SNOW_AIR_LOOP`，第三关使用 `SNOW_AIR_LOOP + INNERWORLD_AMBIENCE_LOOP`，第五关新增 `STAR_NIGHT_AIR_LOOP`。旧雨声保留候选预挂，未自动错放到雪地。第三关历史资源ID `NEW_RAIN_CANDIDATE` 只标记已收音乐候选，不代表现在是雨关。

独立第一关已迁入真实内容；其余六场仍为骨架，保留依赖与候选配置待关卡内容迁入。首两关继续使用 v3 一次性事件短句，普通探索留白，循环备选仍在库。

## 状态说明

| 状态 | 含义 |
| --- | --- |
| 已接真实触发 | 已有玩法/界面状态负责触发。混合需求中仍未实现部分写入“仍缺”列。 |
| 占位自动接入 | 当前状态可以自动播候选，但身份、用途或最终音色未定，不能算内容定稿。 |
| 预挂待玩法 | 场景有可Play/Stop或明确公开API，缺真实玩法事件；不会自己制造规则。 |
| 待语义 | 质感素材与接口已准备，但缺可传达具体信息的文案/字幕/配音。 |
| 当前不适用 | 最新玩法没有该动作，保留候选或预挂入口，不自动发声。 |

状态数量：已接真实触发 20 项；待语义 2 项；占位自动接入 6 项；预挂待玩法 7 项；当前不适用 2 项。

## 逐项接线

| 编号／项目 | 状态 | 采用／可替换音频ID | 实际触发或预挂入口 | 播放与去重规则 | 仍缺内容 | 验证 |
| --- | --- | --- | --- | --- | --- | --- |
| AUD-00 开场静默 | 已接真实触发 | 无文件；静默规则 | GameplayAudioDirector.IsOpening；进入演出先清旧音 | 场景开始立即静默；仅脚本柔光例外 | 独立开场演出内容尚未迁入；无静音WAV缺口 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-01 柔光闪现 | 已接真实触发 | `FAINT_FLICKER` | OpeningSequenceController.State.Attempts增长 | 每次实际挣脱闪现一次；非Awake自动播 | 独立开场实际演出节点待迁入 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-02 谎言听觉信息 | 待语义 | `LIE_VEIL_A`、`LIE_VEIL_B` | AudioCueTrigger.Play/Stop预挂入口 | 不自动触发；无语义质感；听觉门控 | 最终谎言文案/语义表达、区域映射缺失；音色不能透露真假 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-03 入口NPC | 占位自动接入 | `NPC_ENTRANCE_CUE`、`NPC_TEXT_ENTRANCE_A`、`NPC_TEXT_ENTRANCE_B`、`EXISTING_NPC_SONG` | NpcDialogueAudioFeedback显式NPC引用与真实CurrentSpeaker/CurrentLine | 开始交谈引子一次代替首句小字音，后续整句一次；结束清owner；歌声原规则 | A/B为临时交替音色，入口/走廊身份待确认；谜题和真假提醒台词/配音仍待语义定稿 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-04 走廊NPC | 占位自动接入 | `NPC_CORRIDOR_CUE`、`NPC_TEXT_CORRIDOR_A`、`NPC_TEXT_CORRIDOR_B` | NpcDialogueAudioFeedback显式NPC引用与真实换句 | 相同NPC/同句不重播；离开/结束清理；不开启新打字流程 | B仅占位音色，不能据对象顺序认定角色；“已经来过这里”最终语义/配音待定 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-05 攻击节奏线索 | 预挂待玩法 | `ATTACK_PREPARE`、`ATTACK_WARNING`、`ATTACK_STRIKE` | AudioCueTrigger.Play/Stop预挂 | 真实状态机到对应节点后调用；不自行定时 | 当前没有敌人预备/预警窗口；不能给接触即死怪物虚构前摇 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-06 声音方位线索 | 已接真实触发 | `DIRECTION_BEACON_MONO`、`DIRECTION_DROP_MONO`、`EXISTING_PLATE`、`EXISTING_DOOR`、`EXISTING_NPC_SONG` | 既有SoundEmitter→SoundField→HearingSensor→HearingPresenter | 真实实体方位、按距离衰减；最多六声源；听觉只管接收 | 通用定位候选另已预挂，需实际声源位置；骨架无声场不允许平面替代 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-07 弹幕预演 | 预挂待玩法 | `BULLET_LOCK`、`BULLET_PREVIEW_TICK`、`BULLET_CANCEL` | AudioCueTrigger.Play/Stop预挂 | 不自动锁定/计时/取消；不修改实际弹幕 | 当前无轨迹锁定预演规则，不新增精神能力 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-08 获得感官 | 已接真实触发 | `SENSE_UNLOCK_VISION`、`SENSE_UNLOCK_HEARING`、`SENSE_UNLOCK_TOUCH`、`SENSE_UNLOCK_SMELL` | SenseController.Changed解锁→启用的真实事件 | 同次解锁一次；不叠UI_UNLOCK；经现有听觉门控 | SPIRIT库存当前不适用；视觉最初无听觉时保持无声 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-09 感官开关 | 已接真实触发 | `UI_SENSE_ON`、`UI_SENSE_OFF` | SenseController.Changed；按钮/键盘同真实状态 | 有效状态变化一次；不叠点击；关听觉后不绕过门控补声 | 保留现有解锁/暂停/重生输入许可 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-10 旧雨幕环境声 | 当前不适用 | `RAIN_VEIL_LOOP`、`RAIN_HEAVY_LOOP`、`RAIN_HIT` | 旧雨循环保留Requirement Cues预挂 | 不自动放到第二/第三关；仅显式Play/Stop候选 | 最新确认二、三关均为雪地，第三地下雪地嗅觉；旧雨幕需求保留归档候选 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-11 影兽追击 | 已接真实触发 | `SHADOW_ROAR_NOTICE`、`SHADOW_STEP_A`、`SHADOW_STEP_B`、`SHADOW_STEP_C`、`EXISTING_HEARING_NOISE` | WorldAudioRelay真实追逐转入/刚体位移；DarknessWatcherPresenter | 发现一次、位移脚步；暂停/重生断采样；世界继续模拟 | SHADOW_LAST_POSITION仅预挂旧候选；当前失联停止规则无最后位置追踪 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-12 机关接通 | 已接真实触发 | `EXISTING_PLATE`、`PLATE_CONNECT` | MechanismSoundRelay/PressurePlate真实状态 | 一次有效接通；保留原已挂素材不叠候选 | 中央持续充能另见AUD-36 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-13 出口开门 | 已接真实触发 | `EXISTING_DOOR`、`EXIT_DOOR_OPEN` | MechanismSoundRelay/Door.Opened | 开门一次；与接通声独立；不修改通行时刻 | 原Clip优先保留；候选可在库换挂 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-14 推箱移动 | 已接真实触发 | `BOX_MOVE_START`、`BOX_MOVE_LOOP`、`BOX_MOVE_STOP` | WorldAudioRelay读取PushableBox/Rigidbody2D实际位移 | 真实移动起/循环/停；卡住停声；怪物推动仍发世界声 | 触觉关闭只影响玩家交互，不停整个箱体世界声源 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-15 失败重试 | 已接真实触发 | `NEW_DEATH_BGM`、`BULLET_HIT`、`UI_RETRY`、`RETRY_RESET` | Health.Died/Revived、TouchDamageReceiver有效伤害；重试仅UI反馈 | 真实非致死命中一次；致死不叠命中；复活按原0.65秒 | RETRY_RESET预挂待真实复位事件；UI开始/重试/返题流程请求仍原样留空 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-16 里世界转场 | 预挂待玩法 | `INNERWORLD_FALL`、`INNERWORLD_RETURN`、`INNERWORLD_AMBIENCE_LOOP` | 坠落/返回预挂Play/Stop；地下氛围已作为第三关占位 | 不对所有普通过关播坠落；氛围随听觉/死亡/切房清理 | 用户确认二关通关掉地下；真实坠落演出/成功节点仍待绑定，不能改传送或伤害规则 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-17 标题音乐 | 已接真实触发 | `BGM01` | GameplayAudioDirector观察Title Overlay.activeInHierarchy | 真实可见开始；隐藏恢复原曲；标题请求允许暂停层播放；开场静默优先 | 不负责显示标题、不绑定开始/返回流程；循环剪辑仍待后期 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-18 第二关音乐环境 | 占位自动接入 | `L02_NORMAL_cue_file`、`L02_VISION_OFF_SMELL_ON_cue_file`、`SNOW_AIR_LOOP` | 明确第二关Room；音乐要求实际解锁听觉；氛围随听觉 | v3短句本局每版本一次，雪地空气循环独立SFX层 | 音乐和雪氛围已配；正式二关内容尚未迁入；无自动风铃/门板教学 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-19 第一关音乐 | 已接真实触发 | `L01_VISION_ON_cue_file`、`L01_VISION_OFF_cue_file` | 最新已迁入独立第一关，Director实际玩家/检查点引用 | v3短句首次对应版本一次；普通探索不循环铺旋律 | 循环备选仍在库，未自动覆盖用户当前cue/参数 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-20 第三关地下雪地音乐环境 | 占位自动接入 | `NEW_RAIN_CANDIDATE`、`SNOW_AIR_LOOP`、`INNERWORLD_AMBIENCE_LOOP` | 第三关Room明确地下雪地，雪空气+地下环境双层 | 两层独立循环并听觉门控；BGM仍用户提交曲的临时候选 | NEW_RAIN_CANDIDATE是遗留资源ID，不代表当前雨关；最终音乐语义/第三关内容迁入待定 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-21 第四关音乐环境 | 已接真实触发 | `NEW_L04_THEME`、`NEW_TOUCH_OFF_BGM`、`SEA_ROOM_AIR_LOOP`、`SEA_OUTSIDE_WATER_LOOP` | 第四关Room与触觉状态；环境始终听觉门控 | 常态/触觉未获或关闭切曲；两层海底环境独立清理 | 独立海底场景内容待迁入；敲管/广播另见31/32，不能由音乐替代 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-22 第五关音乐环境 | 占位自动接入 | `BGM06`、`STAR_NIGHT_AIR_LOOP` | 第五关Room星夜BGM与新星夜空气占位 | BGM与SFX分层；环境听觉门控；不自动进结局 | 星夜曲用途候选/探索最终循环仍待后期；独立五关内容待迁入 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-23 好结局／你好世界 | 占位自动接入 | `NEW_END_VOCAL`、`NEW_END_RELIEF` | Ending场景_autoPlayEnding默认NEW_END_VOCAL占位；PlayGoodEnding公开API | 进入独立Ending可听人声候选；实际分支API互斥清旧声 | 自动候选不代表已判定好结局；中文歌词具体版本/CG/医生对白与正式分支脚本待定 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-24 坏结局／行至无我 | 预挂待玩法 | `NEW_END_SILENCE` | GameplayAudioDirector.PlaySilenceEnding/PlayEnding | 公开入口可配置调用，清旧声；不强制循环 | 当前无真实坏结局选择/撤声演出节点 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-25 HUD抽拉开合 | 已接真实触发 | `UI_DOCK_OPEN`、`UI_DOCK_CLOSE` | EmergenceHudView.UserExpansionChanged真实用户ToggleCluster | 有效开合一次；去掉拉手UiAudioFeedback重复点击；对话自动收起不冒充手势 | 听觉门控和原输入许可保留 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-26 旧两行换项 | 当前不适用 | `UI_SENSE_SELECT` | AudioCueTrigger预挂Play/Stop | 当前四固定感官槽不自动播换项声 | 无纵向两行换项规则；不得给感官开关再叠此声 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-27 通用点击／密码面板 | 已接真实触发 | `UI_TAP_01`、`UI_CONFIRM`、`UI_BACK`、`UI_UNAVAILABLE`、`UI_DOCK_OPEN` | UiAudioFeedback真实Button；PasswordPanel.Opened/ConfirmationAttempted/Closed→PasswordAudioFeedback | 按钮单路径；密码成功只确认声不叠关闭声；IMGUI关闭可暂停播放；滚轮无声 | 不改密码、暂停所有权或原按钮UnityEvent；骨架没有UI时保留依赖待迁入 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-28 死亡界面背景音乐 | 已接真实触发 | `NEW_DEATH_BGM` | GameplayAudioDirector Health.Died/Revived | 一次死亡一种入场；默认不叠DEATH_FRACTURE；原复活时间停止 | 整曲临时repeat，不等同无缝；碎裂前奏与循环段专业拆分待后期 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-29 触觉未解锁／关闭状态音乐 | 已接真实触发 | `NEW_TOUCH_OFF_BGM`、`NEW_L04_THEME` | 第四关Room读取SenseController.Touch状态 | 仅指定海底区域；触觉未获或关闭取Glass，开启取主题 | 不把Glass接成获得音/死亡音；不扩大到其他伤害免疫 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-30 死亡提示与普通字幕字音 | 已接真实触发 | `DEATH_TEXT_APPEAR`、`NPC_TEXT_ENTRANCE_A` | ScreenTextPresenter.MessageBegan与真实CharacterRevealed→Director | 死亡整句一次，默认逐字死亡声关闭；普通字幕按真实字符节流0.16秒，空白/标点不播，掉帧不补串 | 普通字音暂复用已有NPC短声可换Clip；开场/听觉/暂停门控保留 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-31 海底敲管三连 | 预挂待玩法 | `PIPE_KNOCK_A`、`PIPE_KNOCK_B`、`PIPE_KNOCK_C` | 三个空间AudioCueTrigger.Play/Stop | 每次管击独立；三次节奏由真实玩法调用，不烘焙规则 | 真实管道位置、材质、间隔待配置；无SoundField不许平面替代方位 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-32 海底旧广播 | 待语义 | `RADIO_ON`、`RADIO_OFF`、`RADIO_STATIC_LOOP` | 三个AudioCueTrigger.Play/Stop预挂 | 开/关/静噪可试听，循环可Stop；没有自动播放台词 | 最终广播语义、字幕/听觉关系、同一时刻一条信息与真实广播节点待定 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-33 海底气室／窗外水声 | 已接真实触发 | `SEA_ROOM_AIR_LOOP`、`SEA_OUTSIDE_WATER_LOOP` | 第四关Room Ambient/SecondaryAmbient | 两层独立循环，听觉关停/开恢复；死亡/切房清理，不随触觉关停 | 比例/低频/混音待试听；非游泳或可定位实体线索 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-34 普通结局 | 预挂待玩法 | `NEW_END_PARTIAL` | GameplayAudioDirector.PlayOrdinaryEnding/PlayEnding | 公开入口清死亡/旧BGM；与其他结局互斥 | 普通结局状态与演出未实现；Ending自动人声候选不会冒充普通结局判定 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-35 首次听见世界教学 | 预挂待玩法 | `WORLD_WIND_LOOP`、`WORLD_CHIME_TICK`、`WORLD_DOOR_RATTLE` | 三个AudioCueTrigger.Play/Stop；铃/门板为空间源 | 不自动定时教学；真实实体位置与触发后调用；听觉只管接收 | 最新教学节点和对象待配置；第二关当前自动底噪为SNOW_AIR_LOOP，不能假装已完成三实体教学 | 配置检查已覆盖；事件/听感范围见验证记录 |
| AUD-36 中央充能／天气进展 | 已接真实触发 | `CHARGE_START`、`CHARGE_ACTIVE_LOOP`、`CHARGE_RELEASE`、`CHARGE_COMPLETE`、`WEATHER_SHIFT_SNOW`、`WEATHER_SHIFT_PETALS` | WorldAudioRelay读取DualPlateCharge.IsCharging/IsCompleted；天气两个预挂 | 真实起/循环/中断/完成，完成不叠放开；天气不由音频定时 | 持续充能真实自动接入；当前无天气状态，天气入口待玩法调用 | 配置检查已覆盖；事件/听感范围见验证记录 |

## 场景中的候选入口

每个已知场景的 `Audio Manager/Requirement Cues` 预挂29个 `AudioCueTrigger`。它们提供 `Play()`、`Stop()`，不默认制造触发、攻击前摇、天气、预演或剧情选择。后续挂真实 UnityEvent 后再修改 Awaiting Gameplay 标记。

方向、敲管、铃片与门板候选必须挂实际空间声源并配置物件位置；有 SoundField 时安装器预挂空间子对象，位置仍待关卡配置。没有 SoundField 的骨架会拒绝以平面播放冒充方位。

| 需求 | 候选ID | 空间要求 |
| --- | --- | --- |
| AUD-02 | `LIE_VEIL_A` | 非定位；仍按听觉门控 |
| AUD-02 | `LIE_VEIL_B` | 非定位；仍按听觉门控 |
| AUD-05 | `ATTACK_PREPARE` | 非定位；仍按听觉门控 |
| AUD-05 | `ATTACK_WARNING` | 非定位；仍按听觉门控 |
| AUD-05 | `ATTACK_STRIKE` | 非定位；仍按听觉门控 |
| AUD-06 | `DIRECTION_BEACON_MONO` | 真实SoundEmitter／位置待配置 |
| AUD-06 | `DIRECTION_DROP_MONO` | 真实SoundEmitter／位置待配置 |
| AUD-07 | `BULLET_LOCK` | 非定位；仍按听觉门控 |
| AUD-07 | `BULLET_PREVIEW_TICK` | 非定位；仍按听觉门控 |
| AUD-07 | `BULLET_CANCEL` | 非定位；仍按听觉门控 |
| AUD-10 | `RAIN_VEIL_LOOP` | 非定位；仍按听觉门控 |
| AUD-10 | `RAIN_HEAVY_LOOP` | 非定位；仍按听觉门控 |
| AUD-11 | `SHADOW_LAST_POSITION` | 非定位；仍按听觉门控 |
| AUD-15 | `RETRY_RESET` | 非定位；仍按听觉门控 |
| AUD-16 | `INNERWORLD_FALL` | 非定位；仍按听觉门控 |
| AUD-16 | `INNERWORLD_RETURN` | 非定位；仍按听觉门控 |
| AUD-16 | `INNERWORLD_AMBIENCE_LOOP` | 非定位；仍按听觉门控 |
| AUD-26 | `UI_SENSE_SELECT` | 非定位；仍按听觉门控 |
| AUD-31 | `PIPE_KNOCK_A` | 真实SoundEmitter／位置待配置 |
| AUD-31 | `PIPE_KNOCK_B` | 真实SoundEmitter／位置待配置 |
| AUD-31 | `PIPE_KNOCK_C` | 真实SoundEmitter／位置待配置 |
| AUD-32 | `RADIO_ON` | 非定位；仍按听觉门控 |
| AUD-32 | `RADIO_OFF` | 非定位；仍按听觉门控 |
| AUD-32 | `RADIO_STATIC_LOOP` | 非定位；仍按听觉门控 |
| AUD-35 | `WORLD_WIND_LOOP` | 非定位；仍按听觉门控 |
| AUD-35 | `WORLD_CHIME_TICK` | 真实SoundEmitter／位置待配置 |
| AUD-35 | `WORLD_DOOR_RATTLE` | 真实SoundEmitter／位置待配置 |
| AUD-36 | `WEATHER_SHIFT_SNOW` | 非定位；仍按听觉门控 |
| AUD-36 | `WEATHER_SHIFT_PETALS` | 非定位；仍按听觉门控 |

## 本轮已补的额外真实节点

- `HearingRiskAudioFeedback`：负荷首次真正进入临界时发 `HEARING_DANGER_WARNING`，同一暴露期间不因反复开关听觉刷预警；真实自然恢复到零发可选弱提示 `HEARING_RECOVERY`，重生清零不播。风险时序仍由原 HearingNoiseLoad 决定。
- `ScreenTextPresenter.CharacterRevealed`：普通字幕真实字符节流，死亡文字默认仍只整句一次。
- `EmergenceHudView.UserExpansionChanged`：用户有效开合才播开合声，对话自动收起不冒充用户操作。
- `PasswordPanel.Opened/ConfirmationAttempted/Closed`：旧IMGUI面板现在有表现通知，成功确认不叠关闭声，保留原密码与暂停规则。

## 更换素材与验收边界

音乐与音效继续分用 MusicLibrary、SfxLibrary；保留稳定 Id，只换 Clip 即可。NPC使用显式对象绑定，安装器交替A/B仅为占位音色，Role Note保留入口/走廊身份待确认；不能按“Liar”名字用固定音色泄露真假。Ending场景自动人声只是可试听候选，不判断好/普通/坏结局。

本表依据正式工程已安装的实现和实际验证记录。对应机器数据见 `AudioRequirementStatus.json`；保留37项稳定编号、逐项缺口及29个预挂入口。正式安装成功与资源引用有效，不代表缺少真实玩法的项目已完成事件验收；主观听审、音乐无缝剪辑和目标平台构建仍待后续完成。

## 本轮实际验证记录

隔离 Unity 安装8场景成功；运行时反馈检查 55 项通过，场景引用检查 2158 项通过。候选入口仅核对引用、门控和可调用配置，缺少真实玩法的项目仍未完成实际事件验收；未完成项见每行“仍缺内容”。最终混音、音乐无缝剪辑和目标平台构建未在本轮完成。正式工程安装结果见本次交付目录 ActualInstallReport.json。


正式工程实际安装已完成：8个场景全部保存成功，音乐库18条、音效库89条，管理器引用有效；已恢复原活动场景 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`。场景与改动文件备份见本次交付目录 `BeforeInstall/20261012_022629`，完整记录见 `ActualInstallReport.json`。
