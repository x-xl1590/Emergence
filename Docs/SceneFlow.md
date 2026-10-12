# 独立场景流程与并行协作

## 结论

正式内容保留七个场景文件：一个预留开场、五个关卡和一个结局。按用户最新要求，原挣脱、飞行、字幕和撞墙演出在第一关就地恢复，保留其当前独立美术；第二至第五关于 2026-10-12 从旧整合场景恢复真实地图、玩家、机关、怪物、检查点与音频。`00_Opening` 与结局仍是流程/音频骨架，不能称为完整演出；本次不改 UI 事件绑定，也不让 00 与第一关重复播放原演出。`PerceptionWatcher.unity` 保留只读参考，第一关仅增量接回演出，不覆盖其地图或现美术。

## 正式场景顺序

| 顺序 | 场景 | 主要内容 | 建议负责范围 |
| --- | --- | --- | --- |
| 0 | `Assets/Scenes/Game/00_Opening.unity` | 预留独立开场，目前仍是流程/音频骨架 | 开场 agent（独立内容待确认） |
| 1 | `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity` | 原开场演出、撞墙接管、阳光庭院与视觉 | 第一关 agent |
| 2 | `Assets/Scenes/Game/20_Level02_Snowfield.unity` | 原第二关地图与听觉拾取 | 第二关 agent |
| 3 | `Assets/Scenes/Game/30_Level03_UndergroundRain.unity` | 原第三关地图与出口分支 | 第三关 agent |
| 4 | `Assets/Scenes/Game/40_Level04_Ocean.unity` | 原第四关迷宫与嗅觉拾取 | 第四关 agent |
| 5 | `Assets/Scenes/Game/50_Level05_StarNight.unity` | 原第五关、触觉拾取及上方独立区 | 第五关 agent |
| 6 | `Assets/Scenes/Game/60_Ending.unity` | 普通、无我与真结局演出 | 结局 agent |

五个关卡加开场和结局实际是七个内容场景。场景名和顺序由 `GameSceneCatalog` 集中维护，其他脚本不要再写场景字符串。

英文文件名沿用早期主题名，不代表重新设计地图的授权；实际内容以场景和用户最新要求为准。可复制的七段交接词见 [SceneAgentHandoffs.md](SceneAgentHandoffs.md)。

## 后四关恢复基线（2026-10-12）

之前只创建了空骨架，跳关已指向空场景，导致后四关没有地图与玩家。本次从仍完整的旧源复制后裁分；保留原 Grid、瓦片资源、角色尺度、碰撞参数与世界坐标，不重新生成地图。地图压缩包只有五张 PNG，不是 Unity 场景备份。

| 关卡 | 原墙格数 | 出生世界坐标 XY | 原出口显式目标 |
| --- | ---: | --- | --- |
| 第二关 | 2194 | (68.47, 2.17) | 第三关，1 个 |
| 第三关 | 958 | (69.48, 55) | 第四关，3 个；第五关，1 个 |
| 第四关 | 9350 | (142.8, -2.5) | 第三关，1 个 |
| 第五关 | 3078 | (191.9, -2.5) | 旧源未配置最终出口 |

`World/Room Grid/Walls (1)` 不只承载瓦片，还含其他关的敌人、线索和机关。本次同时按完整直接子树裁分，保留本关预制体内部巡逻路径/机关引用，避免四份其他关实体残留。墙体服务 `Contact Gold` 不按旧坐标删除；玩家 `VisionPresenter` 和 `PlayerRespawn` 的墙反馈数组改接本场墙体。删除后关无水面引用的第一关专用 `PlayerWaterSplash`。第五关上方 y 约 79～95 的独立区域及暗视觉怪物保留，原源无现成连接/最终出口，不臆造传送或通关规则。

完整恢复前备份在桌面 `5人聚光灯/scene_recovery/restored_final/Backups_20261012_031622021`。后续实体隔离清理也另备份；工具比较每次操作前后旧源与第一关哈希，确认该次操作没有写它们，其他 agent 的并发美术更新保留。恢复工具再次执行 `recover` 会拒绝覆盖已经有内容的目标场景。

真实 Unity Play 验收已通过：后四关通过 PlayerSceneJumpTester 清空会话跳入，逐关校验地图、出生点、输入、墙反馈及感官基准，实际物理移动、致死后正确回本关重生、满血且保留解锁/关闭感官；原出口实际 Collider 重叠触发切关并保留快照。报告保存在桌面 `5人聚光灯/scene_recovery/play_validation_01/playmode_report.txt`。未声称完整解谜通关或独立构建已通过。

## 运行时职责

- `SceneFlowController`：每个正式场景只放一个。它加载下一场、重试当前场、开始新游戏或返回开场，并在加载前捕获玩家会话。
- `GameSessionState`：只在当前运行期间保存已解锁感官、当前开启的感官和生命值。它不写磁盘，也不保存敌人、箱子、门、弹幕或 NPC 状态。
- `SceneExit`：挂在关卡最终出口的 Trigger 上。默认进入流程中的下一场，也可在 Inspector 指定跳转目标。
- `LevelFlow`：第一关原演出与撞墙接管，替代已禁用的 `CourtyardLevelBootstrap`。本关 `_skipOpeningWithSession=true`，Awake 读取 HasSnapshot 并固定 `_skipForThisRun`；无快照播放、有快照直接接管，同场死亡不重播。该新字段默认 false，不改变旧测试/整合场景默认行为。
- `OpeningTextCues`：按真实演出阶段与 LevelFlow 阶段触发六条原字幕，复用第一关现 ScreenTextPresenter。
- `OpeningAutoAdvance`：已有独立开场适配组件，可在演出真实交接点请求下一场；当前 00 骨架没有接入演出或此组件。本次第一关恢复不使用它，不以空场景计时跳走冒充演出完成。
- `PlayerSceneJumpTester`：只用于 Editor 或 Development Build，挂在 Player 上，通过同场景的 `SceneFlowController` 跳到指定关卡，不进入正式发布版玩法输入。
- `LevelSceneBootstrap`：后四关唯一流程对象上的独立入口。Awake 仅在无会话快照时补独立测试感官，Start 激活本关 World/玩家并接上原相机跟随；不管理死亡、出口或全局存档。
- `LevelEnd`：继续处理同一场景内部的短距离传送和重生点移交。不要用它跨 `.unity` 场景。

切场景前会强制恢复 `Time.timeScale = 1` 和 `AudioListener.pause = false`，防止暂停菜单、密码面板或演出暂停泄漏到下一关。有快照时优先使用玩家实际携带状态，不赠送本关基准感官。无快照直接单关测试时，第二关基准为视觉，第三/四关为视觉+听觉，第五关为视觉+听觉+嗅觉；只默认开启视觉，未获得的本关感官仍需原拾取。生命使用原 Health 初始配置。

第一关就地恢复只克隆演出根/字幕并重映射到本场现对象，Arrival Wall 接现 `World/Room Grid/Walls`，音频导演接本场 LevelFlow/OpeningSequenceController；地图几何和玩家物理签名须保持不变。Editor-only `FirstLevelOpeningRecovery` 负责备份与 `inspect/restore/validate` 请求，`FirstLevelOpeningChecks` 负责运行时边界检查。新恢复结果以独立实际报告为准，不能由后四关或旧整合场景的历史 PASS 推定。详见 [OpeningIntegration.md](OpeningIntegration.md)。

## 创建与验证

Unity 菜单 `Perception > 场景流程 > 创建缺失的七个场景` 会执行以下操作：

1. 只创建尚不存在的场景，绝不覆盖已经由 agent 编辑的场景。
2. 每个新场景创建正交 Main Camera、唯一 Scene Flow 和内容根对象。
3. 把七个正式场景按顺序放到 Build Settings 前七项，同时保留原有测试或参考场景。

菜单 `Perception > 场景流程 > 验证场景结构` 检查文件、Build Settings 顺序、每场唯一控制器和开场重置规则。`Perception > 场景流程 > 运行流程检查` 还会验证场景路由，以及感官和生命的跨场景往返。

## Player 跳关测试器

打开含正式 Player 的场景，执行 `Perception > 场景流程 > 给当前 Player 挂跳关测试器`。工具只增量添加缺失组件：测试器挂在 Player；若旧整合场景还没有 `SceneFlowController`，则把它补到既有 `Level Flow` 对象并按第一关接线。工具不会重建 Player 或覆盖关卡内容。

进入 Play Mode 后，在 Player 的 `PlayerSceneJumpTester` Inspector 选择 `Target Scene`，再使用以下入口：

- `F8` 或“跳到选择场景”：直接进入所选场景。
- `PageUp` / `PageDown`：进入流程中的上一场 / 下一场。
- `F9`：重载当前流程场景。
- `Preserve Player State`：勾选时保留生命和感官状态；取消时清空会话，让目标关使用自己的初始配置。

Inspector 按钮只在 Play Mode 可用。普通非 Development Build 中跳关逻辑不执行，避免测试快捷键进入正式发布玩法。

## 每关接线

1. 后四关沿用恢复后的 `World`、`Player`、`Level Flow` 与 UI 根路径，保证旧组件引用完整；不要为套用空骨架的 `Level Content` 层级强行移动对象，也不要把另一个关卡作为子对象放进来。
2. 确认场景中只有一个 `SceneFlowController`。玩家上的 `SenseController` 和 `Health` 可显式拖入；留空时控制器只在本场景查找一次。
3. 最终出口添加 `Collider2D`，勾选 Is Trigger，再添加 `SceneExit`。普通房间门或本关检查点继续使用原组件。
4. 公共流程提供 `RetryCurrentScene`、`ReturnToOpening` 和 `StartNewGame`，但当前 UI 明确只保留待绑定事件；地图 agent 不擅自接上这些按钮，实际绑定交由用户确认后的 UI/集成负责人处理。
5. 单独打开本关运行，确认初始配置；第一关无快照应播放原演出，有快照跳入应直接接管。再从真实出口或跳关测试器带会话进入，确认状态与目标正确。独立 00 仍是骨架，不能把“可加载它”当作已完成开场到第一关验证。

## 多 agent 边界

每个关卡 agent 只修改自己负责的一个 `.unity` 场景和该关独有资源。共享脚本、Prefab、输入、Layer、Tag、物理矩阵、Build Settings 与 `GameSceneCatalog` 由流程负责人集中修改。需要共享 Prefab 变更时先单独提交，再让各关同步，避免多个场景同时产生不可读的 YAML 冲突。

旧 `PerceptionWatcher.unity` 继续作为只读恢复参考，不因地图已迁移就删除旧副本。多个 agent 不能同时保存同一个 Unity Editor 当前加载的场景；每个 agent 在自己的目标场景作业，公共脚本、Prefab 和 Build Settings 统一集成。
