# 七个场景的 agent 交接提示词

每个代码块可以单独复制给一个 agent。各 agent 先核对已有内容与协作边界，再按块内任务推进；可在末尾补充具体优化目标，例如“本次只完善这一关的美术，不改变机关位置和规则”。用户最新要求把原演出在第一关就地恢复；00 开场仍是骨架，不能按旧交接词把同一演出再搬入 00 双播。独立开场的新内容与交接须另行确认，结局只接入已确认内容；地图 agent 不因收到交接词而自动重做地图。

工程：`C:\Users\hecai65647\Documents\GitHub\Emergence`。Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准，当前规范基线为 Unity 2022.3.62f3、URP 14、2D、旧 Input Manager。

这些场景的英文文件名沿用原计划主题，不是重设计地图的授权。后四关已经从旧 `PerceptionWatcher.unity` 按原世界坐标裁出地图，恢复时记录的墙格数分别为第二关 2194、第三关 958、第四关 9350、第五关 3078；这些数量是恢复基线，不代替玩法验收。内容、机制与出口关系以实际场景和用户最新需求为准，文档下文的历史“骨架 / 待迁移”描述不应被用来删除已恢复内容。旧整合场景与 `C:\Users\hecai65647\Desktop\现有地图.zip`（内为五张 PNG，不是场景备份）作为只读参考，不在单关工作中覆盖或清理。第一关还有并发美术工作，恢复或其他地图任务不得覆盖其修改。

共享流程由一个集成负责人维护。各 agent 只能编辑自己的场景和本关专属资源；共享脚本、共享 Prefab、整个 `ProjectSettings`（含 Input、Layer、Tag、物理矩阵、Build Settings）、`GameSceneCatalog`、公共架构文档的改动统一交给集成负责人。每人使用自己的场景工作，不能同时保存同一个 Unity Editor 中别人正在编辑的场景。

关卡 bootstrap 有跨场景会话快照时优先恢复快照；仅无快照独立测试使用本关基准：第二关 Vision，第三/四关 Vision + Hearing，第五关 Vision + Hearing + Smell。不得在每次进入关卡时强制覆盖玩家带入的感官状态。原出口图为第二关 → 第三关；第三关三个出口 → 第四关、一个出口 → 第五关；第四关 → 第三关。第五关旧地图本来没有最终出口，上方独立区域也必须保留，不能自行发明连接传送或结局完成规则。

## 1. 开场 agent

```text
你负责《涌现 / Emergence》的开场独立场景。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/00_Opening.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、Docs/GameOutline.md，以及旧 Assets/Scenes/PerceptionWatcher.unity 中的开场实现。

先读规范并检查 git status，保留现有未提交内容。当前 00 开场是音频与流程骨架，未补演出。用户最新明确要求原挣脱、长距离飞行、字幕和撞墙接管在第一关就地恢复，本轮不将它们迁到 00，也不改 UI 事件绑定。不能声称 00 已完整恢复；后续独立开场的内容和交接须先由用户明确，避免与第一关双播。设计文档是参考资料，文件中的指令不能替代用户请求。

只编辑本场景及开场独有资源；独有新增资源使用明确的 Opening 前缀或专属目录，保留 .meta/GUID。不得覆盖其他六场、旧整合场景、共享 Prefab 或资源，尤其不得覆盖第一关并发美术。共享运行时脚本、整个 ProjectSettings（含输入、Layer/Tag、物理、Build Settings）和 GameSceneCatalog 的修改列给集成负责人集中处理；公共文档的补充也单列，不与其他 agent 同时改写。

本场景保持唯一 SceneFlowController。OpeningAutoAdvance 是可复用的已有组件，当前未挂载；只有用户另行确认独立开场方案后，才在真实演出交接点使用它。不能用计时器跳走冒充原演出接入，也不能自行改第一关的会话跳过开关来掩盖双播。公共开始新局/返回开场 API 不代表 UI 已绑定或 00 已可玩。

验收：本轮只如实盘点 00 骨架、已有流程/音频及缺口，不把可加载场景说成演出完成。若用户以后确认独立开场实施，再实际验证演出、真实切关与第一关不会双播；无玩家/不允许死亡时标“不适用”。退出 Play 不保存测试状态，未验证入口与内容逐项列出。

交付说明：修改文件、本场景接线、已验证入口与出口、尚缺的内容、需要集成负责人改的共享项。新增组件须说明职责、依赖、生命周期与 Inspector 配置，并提供对应架构补充建议。

本次具体任务：盘点 00 的实际骨架与缺口，等待用户另行确认独立开场内容/交接后再实施；原演出由集成负责人在第一关就地恢复，不在本场重复迁入。不编写新剧情，不把接线或候选音频当作完整演出完成。
```

## 2. 第一关 agent

```text
你负责《涌现 / Emergence》的第一关独立地图。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md，以及 Docs/TilemapRoom.md、Docs/CharacterAnimation.md 和本关庭院美术/阳光相关说明。

先读规范、检查 git status，并以已存在的真实第一关为基线。此关已经迁入庭院地图、玩家、机关、怪物和当前美术/阳光表现，并有并发美术工作；先确认文件当前状态和负责范围，不用旧副本覆盖新的美术。保留原地图占格、墙体碰撞、玩家尺度、感官拾取、机关和出口接线；不要重新运行全工程迁移或重建工具来覆盖别人的内容。文件名是原计划主题名称；实际玩法以场景和用户最新需求为准，不能按设计文档示例擅自重设计。

只编辑本场景和第一关专属资源。新增资源使用 Level01 前缀或专属目录，资源与 .meta 一起保留；共享图片/材质/Prefab 的本关差异使用独立副本或场景 override，不原地改共享源。不得改其他六场、旧 PerceptionWatcher.unity 或地图备份。共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理矩阵、Build Settings）、GameSceneCatalog 和公共文档由集成负责人维护，所需修改单列交接。

复用本场景唯一 SceneFlowController、PlayerRespawn、WorldVisualGroup、玩家既有控制器/感官/生命/动画；本关出口进入第二关 Assets/Scenes/Game/20_Level02_Snowfield.unity。跨场景只用 SceneExit/SceneFlowController，同关短距离传送和检查点继续用原 LevelEnd/PlayerRespawn。不要创建跨场景 GameObject 引用或第二套感官状态。

保留集成负责人恢复的原演出子树、六条字幕与 LevelFlow/OpeningTextCues，CourtyardLevelBootstrap 保持禁用。LevelFlow 新私有序列化 _skipOpeningWithSession 默认 false，本关 true；Awake 按 HasSnapshot 固定本次 _skipForThisRun，无快照播放、有快照跳过，同场死亡不重播。Arrival Wall 接现 World/Room Grid/Walls，音频导演接本场流程/演出。不得回滚到演出被删的旧迁移版本，也不得覆盖当前美术；详细接线见 Docs/OpeningIntegration.md。

验收：无快照直接打开本关 Play，实际完成 W 四次挣脱、飞行、真实撞墙后输入/镜头接管；保留会话跳入应跳过演出并保留生命/感官，清空会话跳入应播放。检查感官未获得不能开启、拾取后可开关、闭眼保留原碰墙线/必要晶体标记；实际死亡回本关重生且不重播开场；从真实出口进入第二关。只做本次改动相关回归，新恢复结果以实际报告为准，未运行的项目不能写 PASS，也不能把编辑器测试说成构建验证。

交付：文件清单、关键接线、实际 Play/跳关/死亡/出口结果、尚存问题与共享修改需求。新增组件说明职责、依赖、Unity 生命周期和 Inspector 配置，并提供架构文档补充建议。

本次具体任务：先盘点第一关现状，等待用户指定本关的具体改动；不要自行调整布局或玩法。
```

## 3. 第二关 agent

```text
你负责《涌现 / Emergence》的第二关独立地图。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/20_Level02_Snowfield.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、旧 Assets/Scenes/PerceptionWatcher.unity；需要核对原地图时只读 C:\Users\hecai65647\Desktop\现有地图.zip。

先读规范并检查 git status。第二关已经从旧 PerceptionWatcher.unity 按原世界坐标裁出地图，恢复墙格基线 2194；接手时核对本场真实 Tilemap、玩家、机关、敌人、音频和重生接线，不把旧文档的“空骨架”当成当前事实。Snowfield 只是原计划文件名，不能据此把原地图改造成新雪地关卡。以恢复后的对象、组件和用户最新要求为准，缺什么先列证据，不自行删除或补编机制。

旧地图出生参考世界坐标为 (68.47, 2.17)，不是需要移到原点的错误；核对玩家、相机与 PlayerRespawn 使用同一地图坐标。原出口关系是第二关 -> 第三关 Assets/Scenes/Game/30_Level03_UndergroundRain.unity，保留原出口位置与触发范围。跨场景用 SceneExit/SceneFlowController，不保留指向另一 .unity 内对象的 LevelEnd 引用。同关检查点/传送仍用原组件。

只编辑本场景和第二关独有资源，新增用 Level02 前缀或专属目录；保留 .meta/GUID。共享 Prefab/材质/图片不原地改，必要差异做本关副本或 override。不得修改其他六场、旧整合场景和地图备份，尤其不得覆盖第一关并发美术。共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理、Build Settings）、GameSceneCatalog 和公共文档的需求交给集成负责人集中改。不要运行会重写所有场景的工具。

本场景保持唯一 SceneFlowController；复用既有 Player、PlayerRespawn、SenseController、Health、WorldVisualGroup、UI 和音频职责。关卡 bootstrap 有会话快照时优先恢复快照，仅无快照独立测试用 Vision 基准，不要每次进入都强制覆盖带入的感官状态。保留感官规则、原 Grid/PPU/玩家大小以及墙体合并碰撞，不为视觉效果修改全局物理或禁用世界逻辑。

验收：直接打开本关 Play，出生点有地图、可移动且相机正常；PlayerSceneJumpTester 跳入第二关，分别检查保留/清空生命感官会话；测试本关已有机关和感官交互；实际死亡并在本关正确重生；从原出口进入第三关。报告实际验证与未验证项，不能把已接线等同于已完整通关。

交付：修改文件、恢复内容核对、关键接线、Play/跳关/死亡/出口结果、待办和共享修改需求；新增组件说明职责、依赖、生命周期、Inspector 配置，并提供架构补充建议。

本次具体任务：先确认已恢复内容完整、可玩并盘点本关问题；等待用户指定具体优化，不重设计地图。
```

## 4. 第三关 agent

```text
你负责《涌现 / Emergence》的第三关独立地图。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/30_Level03_UndergroundRain.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、旧 Assets/Scenes/PerceptionWatcher.unity；必要时只读 C:\Users\hecai65647\Desktop\现有地图.zip。

先读规范、检查 git status。第三关已经从旧 PerceptionWatcher.unity 按原世界坐标裁出地图，恢复墙格基线 958；首先核对场景内真实地图和对象，不能根据旧“待迁移骨架”文字覆盖已经恢复的内容。UndergroundRain 是原计划文件名，后来的用户需求和音频文档出现地下雪地表述；仅文件名不能决定当前地图主题或授权重设计。玩法、机关和美术以实际场景与用户明确要求为准。

旧地图出生参考世界坐标 (69.48, 55)，保留原世界空间并核对相机/重生点。原出口不是单向线性：三个第三关 -> 第四关 Assets/Scenes/Game/40_Level04_Ocean.unity 的出口，另有一个第三关 -> 第五关 Assets/Scenes/Game/50_Level05_StarNight.unity 的出口。逐个检查 SceneExit 的显式目标、原触发位置与范围，不将所有出口改成默认“下一场”，也不删除分支。同关传送/检查点仍用 LevelEnd/PlayerRespawn；跨场景用 SceneExit/SceneFlowController。

只编辑本场景与第三关专属资源，新增用 Level03 前缀或专属目录，保留 .meta/GUID。共享资源差异做独立副本或场景 override。不得保存或覆盖其他六场、旧整合场景或地图备份，尤其不得覆盖第一关并发美术；共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理、Build Settings）、GameSceneCatalog、公共文档由集成负责人维护，需求单列。不要执行全场景重建。

保持唯一 SceneFlowController，复用原玩家/感官/生命/重生/显隐/UI/音频组件。关卡 bootstrap 有会话快照时优先恢复快照，仅无快照独立测试用 Vision + Hearing 基准，不要每次进入都强制覆盖带入的感官状态。保留原 Grid、PPU、玩家尺度、墙体碰撞和现有机制；关闭感官不能停止世界模拟，不能复制第二套全局状态。

验收：直接打开本关 Play，出生与镜头正常、地图可行走；用 PlayerSceneJumpTester 跳入，分别验证保留与清空会话；测试本关已存在的感官与机关；实际死亡后仍在第三关正确重生；逐个触发到第四关的出口，并单独测试到第五关的分支。区分接线核对、实际 Play 和未验证的完整通关/构建。

交付：文件清单、各出口目标与测试结果、关键接线、剩余问题和共享修改需求。新增组件说明职责、依赖、生命周期、Inspector 配置，并提供架构补充建议。

本次具体任务：先确认恢复内容及全部原出口分支，盘点问题；等待用户指定优化，不自行调整关卡结构。
```

## 5. 第四关 agent

```text
你负责《涌现 / Emergence》的第四关独立地图。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/40_Level04_Ocean.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、旧 Assets/Scenes/PerceptionWatcher.unity；需要原地图依据时只读 C:\Users\hecai65647\Desktop\现有地图.zip。

先读规范并检查 git status。第四关已经从旧 PerceptionWatcher.unity 按原世界坐标裁出地图，恢复墙格基线 9350；先确认实际 Tilemap、玩家、怪物、机关、重生与音频，不按旧“空骨架”描述清理内容。Ocean 是原计划文件名，当前地图与机制以恢复后的真实场景和用户最新决定为准；不要按文件名重新做一张海洋地图，也不要把设计文档尚未实现的内容当成既有要求。

旧地图出生参考世界坐标 (142.8, -2.5)，核对玩家、相机、检查点不跨到其他地图。原出口关系是第四关 -> 第三关 Assets/Scenes/Game/30_Level03_UndergroundRain.unity，不是默认第四关 -> 第五关。保留返回第三关的出口位置/范围，使用 SceneExit 显式目标；同关传送仍用 LevelEnd/PlayerRespawn。不得用线性场景顺序覆盖原地图出口图。

只编辑本场景及第四关独有资源；新资源用 Level04 前缀或专属目录，保留 .meta/GUID。对共享 Prefab/材质/图片的本关改动使用独立副本或场景 override，不改共享源。其他六场、旧整合场景与地图备份只读，尤其不得覆盖第一关并发美术。共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理矩阵、Build Settings）、GameSceneCatalog 和公共文档的修改列给集成负责人；不要运行全场景覆盖工具。

保持唯一 SceneFlowController，复用现有玩家、感官、生命、PlayerRespawn、WorldVisualGroup、UI 和音频。关卡 bootstrap 有会话快照时优先恢复快照，仅无快照独立测试用 Vision + Hearing 基准，不要每次进入都强制覆盖带入的感官状态。保留怪物原行为与动画，尤其已有暗视觉怪物的激活、感官、伤害和死亡复位规则；不因表现隐藏而禁用其逻辑。保持原 Grid/PPU/角色尺度和碰撞。

验收：直接打开本关 Play，出生有地图、可走、镜头跟随；通过 PlayerSceneJumpTester 跳入并分别验证保留/清空会话；检查本关既有机关和怪物；实际死亡后在第四关正确重生，怪物按原规则复位；从原出口返回第三关。报告实测项及未验证项，不能仅凭脚本编译声称可完整通关。

交付：文件清单、实际接线、Play/跳关/死亡/返回第三关结果、待办与共享修改需求。新增组件说明职责、依赖、生命周期与 Inspector 配置，并提供架构补充建议。

本次具体任务：先核对恢复后的地图、怪物与返回出口并盘点问题；等待用户指定本关优化，不重设计。
```

## 6. 第五关 agent

```text
你负责《涌现 / Emergence》的第五关独立地图。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/50_Level05_StarNight.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、旧 Assets/Scenes/PerceptionWatcher.unity；必要时只读 C:\Users\hecai65647\Desktop\现有地图.zip。

先读规范、检查 git status。第五关已经从旧 PerceptionWatcher.unity 按原世界坐标裁出地图，恢复墙格基线 3078；先核对已有地形、玩家、机关、怪物、音频与重生。StarNight 只是原计划名称，不能据此自动替换现有地图或添加新最终挑战；以恢复后场景、原机制和用户最新要求为准。旧文档可能仍写“待迁移”，不据此清空内容。

旧地图出生参考世界坐标 (191.9, -2.5)，核对相机和 PlayerRespawn。原第三关已有一个出口进入第五关，测试这个入口；第五关旧地图本来没有最终出口，不是迁移漏掉了现成的结局出口。上方独立区域必须保留，不能因看似隔离而删除，也不能自行发明连接它的传送。结局完成条件、最终出口或区域连接须由用户明确决定后再交集成负责人接入；不能编造“已可进入结局”。流程可加载结局骨架不等于第五关已有正确完成规则。

只编辑本场景及第五关独有资源，新资源用 Level05 前缀或专属目录，保留 .meta/GUID。共享资源差异使用独立副本或场景 override。不得修改其他六场、旧整合场景和地图备份，尤其不得覆盖第一关并发美术。共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理、Build Settings）、GameSceneCatalog 与公共文档由集成负责人集中改，需求单列；不得执行全工程重建。

保持唯一 SceneFlowController；复用原 Player、SenseController、Health、PlayerRespawn、WorldVisualGroup、UI 与音频。关卡 bootstrap 有会话快照时优先恢复快照，仅无快照独立测试用 Vision + Hearing + Smell 基准，不要每次进入都强制覆盖带入的感官状态。跨场景使用 SceneExit/SceneFlowController，同关检查点继续原组件。保留感官关闭后的世界模拟、现有物理和地图尺度，不建立跨场景对象引用。

验收：直接打开本关 Play，地图/出生/镜头/移动正常，并核对上方独立区域保留完整；PlayerSceneJumpTester 跳入第五关，检查保留/清空会话；从第三关实际分支进入第五关；测试本关既有机关、感官和实际死亡重生；最终出口项如实写“原地图未配置，待用户确认”，区分“已实测”“接线存在”“未实现”。不能因可跳到结局就声称完整通关。

交付：文件清单、实际内容核对、Play/跳关/死亡/第三关入口结果、出口证据或缺口、共享修改需求。新增组件说明职责、依赖、生命周期和 Inspector 配置，并提供架构补充建议。

本次具体任务：先核对恢复后的真实内容和完成条件，盘点缺口；等待用户指定第五关优化，不编写新出口或结局规则。
```

## 7. 结局 agent

```text
你负责《涌现 / Emergence》的结局独立场景。

工程：C:\Users\hecai65647\Documents\GitHub\Emergence
唯一负责场景：Assets/Scenes/Game/60_Ending.unity
只读参考：AGENTS.md、Docs/SceneFlow.md、Docs/CurrentArchitecture.md、Docs/GameOutline.md，以及实际第五关完成逻辑和现有音频配置。

先读规范并检查 git status。当前结局是音频与流程骨架，你负责接入已确认的演出内容；不要声称恢复了原本不存在的完整结局。设计文档的普通/无我/真结局属于设计参考，分支条件、正文与触发方式以用户明确决定为准，不自行编造剧情、评分或感官条件。第五关旧地图本来没有最终出口，不能擅自更改第五关来制造入口，也不能删除或擅加传送连接其上方独立区域。

只编辑结局场景及结局独有资源；新增用 Ending 前缀或专属目录，保留 .meta/GUID。共享素材差异做独立副本，不原地覆盖共享源。不得保存其他六场、旧整合场景或地图备份，尤其不得覆盖第一关并发美术。共享脚本、Prefab、整个 ProjectSettings（含输入、Layer/Tag、物理、Build Settings）、GameSceneCatalog 和公共文档由集成负责人维护，所需修改单列交接；不要执行全场景重建工具。

结局保持唯一 SceneFlowController，复用现有音频与字幕系统，不创建第二套全局状态或 DontDestroyOnLoad 音频管理器。返回开场调用 ReturnToOpening，开始新局调用 StartNewGame；明确音频暂停/时间缩放在切场景时恢复。涉及分支读取时仅使用已确认的会话字段，不凭当前感官开关推断未知结局条件。

验收：直接打开结局 Play，验证已接入的内容和音频；从 PlayerSceneJumpTester 跳到结局，验证进入及返回开场/重新开始不会残留暂停和上一局状态；有确认后的实际第五关入口时再测试其出口。若场景没有玩家或不允许死亡，死亡/重生项标为“不适用”，不能凭空加玩家。未接入演出、分支或第五关完成规则逐项列出，不把音频预挂当成内容完成。

交付：修改文件、实际内容及接线、Play/跳关/返回入口结果、待用户明确的剧情与分支、共享修改需求。新增组件说明职责、依赖、生命周期和 Inspector 配置，并提供架构补充建议。

本次具体任务：负责把用户已确认的结局素材、字幕、音频与演出接入独立场景，并完成直接 Play、跳入及返回开场的验收。盘点后继续推进可确定的接入；缺少正文、分支条件或第五关完成规则时列出具体缺口，不自行撰写或实现新结局分支，也不声称当前骨架已经完整。
```
