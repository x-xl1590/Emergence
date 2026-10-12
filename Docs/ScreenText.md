# 屏幕字幕

## 已实现规则

- 主场景 `Screen Text` 是独立的屏幕 Canvas，默认淡黄色、居中偏上、无底框。没有感官要求，不锁移动、不暂停世界，不拦截鼠标。
- 逐字显示 → 完整停留 → 淡出。重生仍按原有延迟执行，字幕可在重生后继续播放。原有死亡 IMGUI 提示框已移除；死亡流程本身的短暂冻结保持原样。
- 普通提示按触发顺序排队：前一句打字、停留、淡出完成，再经过可调句间间隔，才播放下一句。死亡提示立即抢占并清空待播队列，播放期间拒绝普通提示；禁用显示组件也会清空队列。
- 所有剧情文案初始为空，由 Inspector 配置。空文本不会显示。死亡点文本为空时使用默认死亡文本，两者都为空则不显示。
- 每次死亡读取 `PlayerRespawn.CurrentRespawnPoint`，因此过关传送、返回出口和只更新检查点的区域自然切换死亡文案。

## Inspector 配置

1. **死亡提示**：在实际重生目标对象（Player Respawn Point 或出口 Destination 指向的对象）上编辑 `RespawnHint / Death Text`。不是在死亡怪物或出口碰撞区上填写。已有引用的重生点已自动添加该组件；以后新建重生点也需要添加，可再次运行 `Perception → 屏幕文字 → 接入字幕与重生点提示`，不会清空已有文案。
2. **默认死亡提示**：`Screen Text / DeathTextRelay / Default Death Text`。
3. **开场提示**：编辑 `Screen Text` 下的 `OpeningStarted`、`Waiting`、`Breaking`、`FlightStarted`、`ReferenceFlightTime`、`GameplayStarted` 子对象的 `ScreenTextCue / Text`。
4. **开场时机**：根对象 `OpeningTextCues / Entries` 配置 Moment 和 Cue。`ReferenceFlightTime / Flight Seconds` 默认 20，表示挣脱后正式参考飞行开始第 20 秒，不包含等待玩家按 W 的时间。可添加多条不同秒数的条目，各自引用独立 Cue。触发时机表示最早可以播放的时刻；上一句未结束时会排队等待，实际显示可能晚于该阶段。超过演出长度的时间不会播放。跳过开场时整组开场提示不播放。
5. **特殊区域**：菜单 `Perception → 屏幕文字 → 添加区域提示` 创建已接线的对象，移动并调整 BoxCollider2D 范围，在同对象 ScreenTextCue 填文案。`ScreenTextTrigger / Once` 默认勾选，表示本局一次；关闭则离开后再次进入可以播放。空文案或死亡优先级拒绝不会消耗一次性触发，但需重新进入重试。碰撞矩阵需允许该区域与玩家接触。
6. **其他事件**：UnityEvent 绑定某个 ScreenTextCue 的 `Play()`。无需把具体机关逻辑放进字幕组件。

## 字体与外观

2026-10-10 字体修复：用户已导入 `Assets/Art/fonts/fonts/NotoSansSC-Medium.asset`，主场景 Text 已改用它及其配套材质。该资产是静态 TMP 字库，源字体未随包导入；当前文案的“沌”缺失，因此在其 Fallback Font Asset Table 中加入同包 `NotoSansJP-Regular`（该字已确认存在）。主字体能覆盖的字仍优先使用简体字体。以后新增文案若缺字，需补充支持该字的后备字库，或导入完整源字体重新生成；不要只把现有静态资产切为 Dynamic。下面导入源字体的步骤仅用于未来替换或扩充字体，不是当前运行的前置要求。

- `Screen Text / ScreenTextPresenter`：Characters Per Second 默认 12、Hold Seconds 默认 3、Fade Seconds 默认 0.8、Message Gap Seconds 默认 0.8（句间空白间隔，设为 0 直接衔接）。停留时间从整句显示完开始计算。使用非缩放时间，不改动世界时间，也未增加密码面板协调规则。
- `Screen Text / Text`：TextMeshProUGUI 的 Font Asset、Font Size、Color，以及 RectTransform 的位置和尺寸。默认按 1920×1080 缩放，锚点 (0.5, 0.62)，字号 30。
- 已导入 Unity TMP Essential Resources。**自带 LiberationSans 仅用于基础接线，不能完整显示中文。** 项目此前没有中文字体，请导入你有使用授权的中文 `.ttf/.otf`，右键字体 `Create → TextMeshPro → Font Asset`，使用 Dynamic 图集并允许 Multi Atlas Textures（较多中文时），再把生成的 TMP 字体赋给 `Text / Font Asset`。发布时保留源字体、图集和授权文件；也可用 Font Asset Creator 预生成全部最终文案的静态字库。
- 不要把 Screen Text 放到会被开场关闭的 World Root 或玩家对象下面。不要把 UI 纳入世界视觉隐藏组。保持 Raycast Target 关闭。

## 类职责与生命周期

| 类与目录 | 职责和依赖 | 独立原因 |
| --- | --- | --- |
| UI/ScreenTextPresenter | 仅控制 TMP 文本与时间；Awake 清空，Update 推进，OnDisable 清理 | 让所有提示共用表现，不耦合死亡或感官 |
| UI/ScreenTextCue | 保存一条可编辑文案，引用 Presenter | 演出、区域、UnityEvent 复用同一个播放入口 |
| World/RespawnHint | 重生点上的死亡文案数据 | 每个检查点独立编辑，不改变 PlayerRespawn 的位置职责 |
| UI/DeathTextRelay | 订阅 Health.Died，读取当前点并请求高优先级字幕 | 隔离流程与 UI；OnEnable/OnDisable 成对订阅 |
| World/ScreenTextTrigger | BoxCollider2D 进入检测，引用 Cue，一次性规则 | 区域规则不混进字幕计时；处理多碰撞体与传送残留消息 |
| Opening/OpeningTextCues | 读取 OpeningSequenceController 和 LevelFlow，触发 Cue | 保留现有镜头与开场代码，用 LateUpdate 在流程更新后观察阶段 |

编辑器工具 `Assets/Tests/Editor/ScreenTextSetup.cs` 增量接线；`ScreenTextChecks.cs` 为隔离工程检查入口。它们不进入发布构建。

## 验证入口

`Perception.EditorTests.ScreenTextChecks.RunBatch` 只用于隔离工程，检查打字与淡出、跳过开场、阶段只触发一次、死亡抢占、重生后继续播放、切换检查点、默认文案和区域一次性。文字使用临时测试字符串，不保存进正式场景。

填写正式文案并配置中文字体后，在 Unity Play 中查看长句换行、中文缺字、实际字号和开场节奏。批处理检查不能替代这些视觉验收。

2026-10-10：Unity 2022.3.62f3 隔离工程编译与上述 Play Mode 检查通过（`SCREEN_TEXT_CHECKS_PASS`）。正式场景仅合并 6 个检查点的组件列表、新增字幕对象及根列表，其他既有场景块保持原样。未进行中文字体视觉验收或发布构建。
# 开场前置文字（2026-10-11）

游戏场景新增 `Opening Prelude`（UGUI Canvas）：黑底左侧逐字累积显示五项诊断信息，文字停留并淡出后等待，再在屏幕正中央显示独白；独白完全淡出后黑幕渐退，才允许原开场响应 W。沿用原 ScreenTextPresenter 打字机与已配置金色字体，两个独立实例不会占用死亡/区域提示的队列。

- `Opening Prelude / Opening Prelude`：Diagnostics 五行文字、Narration 独白、Black Pause 两段之间黑场时间、Reveal Seconds 黑幕淡出时间、Hint Delay 开场等待多久提示、Hint Text 默认“按 W”。
- `Opening Prelude / Blackout / Diagnostics` 与 `Narration` 的 Screen Text Presenter：Characters Per Second 打字速度、Hold Seconds 打完后停留、Fade Seconds 文字淡出；TMP 组件调整字体、字号、颜色、排版。
- `Movement Hint`：下方居中提示。文字结束并进入原开场 Waiting 后开始计时，实际开始向上挣脱后隐藏，本轮不重复出现；替换原英文 OnGUI 按键提示。
- LevelFlow 的 Prelude 引用已接好。新游戏播放，继续存档跳过；直接运行 GameScenes 仍尊重原 Skip Opening 测试开关，需要预览完整开场时取消它或从标题开始新游戏。
- 前置阶段只阻挡 OpeningSequenceController 推进，不设置 Time.timeScale。OpeningTextCues 同步等待，避免旧字幕在黑幕下抢跑。控制器常驻，黑幕子对象结束后隐藏。

