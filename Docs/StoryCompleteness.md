# 剧情补齐与接线（2026-10-18）

以用户本次完整剧本和后续明确回复为准。实际关卡仍在 `Assets/Scenes/GameScenes.unity`，结局为 `Assets/Scenes/EndingScene.unity`；沿用地图、碰撞、检查点、感官、死亡及存档流程。

## 补齐内容

| 段落 | 本次变更与触发 |
| --- | --- |
| 序章 | 原 OpeningPrelude 混沌独白、OpeningTextCues 星尘/黑暗/渴望/挣脱旁白按原阶段排队。原接近光点区域改为未获得视觉也可触发“那是什么”；触光时间静止文字接原解锁流程。 |
| 第一章 | 原视觉漫画与庭院演出后增加黑场旁白；原首次怪物对白换为剧本原句。视觉已获得后的第三次真实死亡出现双向视觉提示，本次场景一次；主动 Retry 和未获得视觉的序章死亡不计。离开本关时先读通关诗，再播从脚下向上平移的雪行 CG 与风声，淡入黑场读第二章冬天旁白，黑场结束后恢复操作；见 Level02SnowEntrance.md。 |
| 第二章 | 第一雪人依三次完整且可听见的会话推进三句警告；其他三个雪人、首次守卫对白按原文补齐。真实听觉拾取演出完成后，原 DialogueFlow 显示声音碎片独白。 |
| 迷失山林 | 八个原错误道路 Trap 接 SnowLost，沿用原返回检查点机制。黑场完整读“不要过分深入禁地”，复位后淡开，再显示循歌提示；不新建触发区域。 |
| 雪鸮死亡 | 三只原巡逻雪鸮和原听觉负荷区接 SnowGuard；显示风雪吞没原文，播放 SNOW_BURY。听觉负荷增长、叫声加速、伤害与重生参数保持。 |
| 第三章 | 已有狐狸吟唱、三次欺骗/坠落、愤怒半身立绘、嗅觉指引、真正出口前的对白均核对完整，不重复添加。既有冰裂音、三假门、坠落CG和原目标保留。 |
| 工厂 | 原真正出口的工厂目标 RespawnTransition 启用，黑场依次读进门四句。原 FirstRainHitHint 启用，首次真实热雨存活伤害显示原句；首次受伤致死优先死亡演出。 |
| 星野与结局 | 工厂离场黑海、两诗两鼓、星野标题及 BE 正文已有；提示补“现在，”。用户在「第四关」任务随后明确：诗句按实际放弃感官对应，精神力最后且需另一次死亡/选择，替代按死亡次数轮播的旧安排。全部放弃最终也归入“迷失夜海”BE。 |

## 新增组件

### Level02SnowmanDialogue

`Assets/Scripts/Level02/Level02SnowmanDialogue.cs` 是第一雪人现有 `NpcDialogueOverride`，只提供对白内容与完成阶段，交互/暂停仍由原 `SingingNpc`、`DialogueFlow` 处理。独立组件避免把第二关剧情塞入所有 NPC 的共享实现。

Inspector：`_npc` 指第一雪人 SingingNpc；`_senses` 指玩家 SenseController；`_completedConversations` 按顺序指三个专用 DialogueTrigger 记录。`OnEnable/OnDisable` 成对订阅/退订会话及感官事件。仅会话完整结束且全程可听见时推进；省略号、取消及中途关听觉不计。三句结束后重复最后一句。

### Level02HearingMonologue

`Assets/Scripts/Level02/Level02HearingMonologue.cs` 挂在 `Level Flow/Level02 Story Records`。只监听真实拾取演出中听觉从未获得变为获得，等待原 `SenseUnlockFlow` 完成，再交给原 `DialogueFlow` 展示独白。独立组件负责这一事件衔接，不控制感官提交或传送。

Inspector：连接玩家 SenseController、SenseUnlockFlow、Health，现有 DialogueFlow 以及专用 DialogueTrigger 完成记录。`OnEnable/OnDisable` 成对监听感官和死亡；`Update` 仅等待演出释放与会话空闲；死亡/禁用清除排队。取消独白不会立即强制重开，继续存档/初始有听觉/普通开关听觉不补播。

### 记录与存档

两个组件共用四个 `DialogueTrigger + SaveIdentity`，对应雪人三阶段及听觉独白。记录对象的 BoxCollider2D 禁用，组件及对象启用，不产生额外地图区域。原 GameSaveController 的 DialogueCompleted 保存这些记录；没有新存档格式。旧档缺少记录时从第一句开始，不猜测旧交谈次数。

```mermaid
flowchart LR
    N[原 SingingNpc 会话] --> S[Level02SnowmanDialogue]
    C[原 SenseController] --> S
    C --> H[Level02HearingMonologue]
    U[原 SenseUnlockFlow] --> H
    H --> F[原 DialogueFlow]
    S --> R[原 DialogueTrigger 完成记录]
    H --> R
    R --> Save[原 GameSaveController]
```

## 共享流程的有限扩展

- Health.DamageSource 末尾增加 SnowGuard=3、SnowLost=4，既有枚举数值保持。ContactAttack 与 HearingNoiseArea 默认 Other，只由本关实例指定新来源；HearingNoiseLoad 仍在原负荷阈值调用原伤害流程。
- DeathTextRelay 按来源选择黑场原文；PlayerRespawn 对新增黑场沿用实时等待，避免暂停导致重生卡住。黑场读完才解除重生等待，定位完成后淡出，禁用清理暂停与遮幕。
- RespawnHint 新增 minimumDeaths/requiresVisionUnlock/showOnce，其他检查点默认行为保持。第一关阈值为3，计数只在当前场景内，不跨退出或读档累计。
- GameplayAudioDirector 使用死亡前听觉许可选择 SNOW_BURY，复用 SfxManager/音效滑条；黑场暂停不截断雪埋声，没有第二套音源管理器。
- Level01VisionCgSequence 在原视觉 CG 尾部增加黑场文字阶段；SenseUnlockPresentation 让视觉同样读取原拾取文字。原漫画和感官提交职责保留，取消恢复原状态。

## 新音效

`Assets/Audio/Level02Narrative/Level02_SnowBury.wav` 为本次程序合成雪埋音，1.85秒、48kHz、双声道16位PCM；风压与雪层压碎组合，无外部采样。原 SfxLibrary 注册 SNOW_BURY，音量0.6、非循环。素材与 `.meta` 同步加入。

## 规则边界

HE 沿用已确认的完整四感官五次“继续感受”或完整四感官完成180秒；不把剧本的“死5次”变成绕过死亡选择的自动判定。结局诗句按实际感官放弃对应，精神力最后需另一次选择后进入同一 BE；部分放弃仍需完成原生存阶段。此处按「第四关」任务收到的最新直接用户指令同步，以最终结局验证说明为准。“有了第一次死之后，就不会再有”属于结局正文，不修改死亡规则。所有结局继续先完整文字、再CG、再结果页。

主工程未通过本任务操作编辑器；采用隔离工程验证后按最新文件及场景块合入，保留并发修改。未打包，未将专项检查当成从序章到结局的完整人工通关。

## 实际验证

全部在隔离工程实际 Play，正式工程编辑器未操作：

- 序章/视觉演出46项通过：真实 Motor 沿原通路接近并拾取光点、原漫画及新增黑场完整播放、唯一感官提交、提交前取消及提交后禁用清理。
- 第二关/死亡组298项通过：真实听觉拾取、雪人完整/取消/中途关听觉、三阶段、实际JSON保存与重新加载；雪鸮接触、原20秒听觉满负荷、两个原错误路口、主动重试过滤及黑场中断；17次实际死亡均只复活一次。
- 八个原错误道路对象追加16项原位专项通过。首轮位置断言把 Dynamic Rigidbody2D 模拟后的坐标当作编辑布局；修订为读取原 PlayerRespawn Awake 缓存，测得两个实时解穿偏移约0.089/0.120，原始坐标均保持。另一次序章直线测试撞原墙，改为原物理通路后通过。这两项只修验证工具，未修改产品布局。
- 工厂33项、结局94项、原CG顺序回归52项通过。工厂真实原出口触发四句黑场、原雨滴真实伤害、首次存活热雨半身对白与一次性存档、首击致死优先；结局真实死亡及UGUI按钮、非默认感官丢失顺序、取消确认、最后精神选择、完整BE、五次坚持HE及原媒体顺序。
- 180秒边界用隔离计时/阶段测试验证，没有声称每项均等待180秒。BE原视频槽仍为空，没有临时用HE或旧无我CG冒充。
- 最终164个运行时源组合在PlayerRuntime及UNITY_EDITOR两种配置编译均零错误；Unity运行日志零错误。旧未使用字段警告保持。

最终候选、逐项报告、失败尝试及解决证据保存于 `output/全剧情补齐_20261018`，以 `最终验证汇总.json`、`工厂结局/RuntimeValidation/verified.json` 和 `主工程合入回执.json` 为准。未执行整局人工通关或发布构建。
