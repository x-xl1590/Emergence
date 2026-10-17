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

2026-10-15 更新：游戏现用主字体已改为霞鹜975圆体 SC；旧 Noto 字库保留用于回退与补缺。当前字体资产与使用方式见 `Typography.md`。以下 2026-10-13 内容为原字库补全记录。

2026-10-13 字体补全：原 `NotoSansSC-Medium` 和 `NotoSansJP-Regular` 都是缺少源字体的静态子集。现从 Noto 官方仓库导入完整简体中文源字体 `Assets/Art/fonts/NotoSansCJK/NotoSansCJKsc-Regular.otf`，同目录保留 SIL OFL 1.1 的 `LICENSE.txt`。新的 `NotoSansCJKsc-Regular Dynamic.asset` 使用 Dynamic、2048×2048、多图集与源字体数据，在需要时补字，不把整个 CJK 字库预先塞进一张贴图。

已有两个字体的 Fallback Font Asset Table 和 TMP Settings 的全局 Fallback 已接入该动态字库。现有主字体、金色、薄字材质及场景引用不变；中文主字体缺字时先使用新简体字库，再尝试原日文字库。直接编辑提示文案即可，无需每次生成字体。新建 TMP 标签也可以直接使用这个 Dynamic.asset；不要把 OTF 拖进 TMP 的 Font Asset 栏，也不要删除它，因为运行时补字依赖源文件。字体覆盖广泛的简繁中文与常用符号，但不保证所有 Unicode 生僻扩展字或 emoji。

编辑器维护入口 `Perception → 屏幕文字 → 接入完整中文补缺字体` 位于原 `ScreenTextSetup`，只创建/补接字体资产，不改场景、不增加运行时组件。当前已完成接线，无需再次执行。 Unity 编译与场景文案覆盖检查通过：场景序列化文本内 292 个不同汉字全部可通过后备链显示，其中原两份静态字库均没有的 2 个字已由动态字库成功生成；未进行发布构建。官方来源：https://github.com/notofonts/noto-cjk/blob/main/Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf 。

- `Screen Text / ScreenTextPresenter`：Characters Per Second 默认 12、Hold Seconds 默认 3、Fade Seconds 默认 0.8、Message Gap Seconds 默认 0.8（句间空白与手动换行停顿共用，设为 0 直接衔接）。停留时间从整句显示完开始计算。使用非缩放时间，不改动世界时间，也未增加密码面板协调规则。
- `Screen Text / Text`：TextMeshProUGUI 的 Font Asset、Font Size、Color，以及 RectTransform 的位置和尺寸。默认按 1920×1080 缩放，锚点 (0.5, 0.62)，字号 30。
- 已导入 Unity TMP Essential Resources。自带 LiberationSans 不覆盖中文，现由全局中文后备字库补齐；发布时保留新字库、源字体和许可文件。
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

弹幕致死独立文案：`Screen Text` 上 `DeathTextRelay / Projectile Death Text` 默认“若你选择触碰，便要接受疼痛”，弹幕致死时使用它，不再读取当前重生点的 RespawnHint；留空则不显示这一类死亡字幕。怪物和其他死亡仍沿用原检查点文案，暂停重试不显示死亡字幕。结局则在 `EndingView / Projectile Death Text` 配置同一句，显示于死亡选择说明上方，保留原询问和按钮。

受击画面位于 GameScenes 的 `50_UI 界面/Projectile Hit Feedback 受击反馈` 与 EndingScene 的 `51_HitFeedback 受击反馈`。`ProjectileHitPresenter` 的 Flash Color/Seconds 控制低透明红闪，Number Color/Seconds、Offset、Rise Pixels 控制玩家上方扣血浮字。主场景 Require Vision 开启、结局关闭；只在实际弹幕扣血时响应，开启无敌保护时不重复提示。不改变玩家图片、碰撞、移动或受伤音效。

2026-10-14：两场景受击 UI 增量接线与 Unity 编译通过。隔离 Play Mode 的 ProjectileFeedbackChecks 验证实际扣血、触觉/无敌/视觉过滤、结局无视觉例外、非缩放淡出、致死来源与通知顺序、专用/普通死亡字幕、重试和复活清理通过。不写玩家存档；未进行发布构建。

`Perception.EditorTests.ScreenTextChecks.RunBatch` 只用于隔离工程，检查打字与淡出、跳过开场、阶段只触发一次、死亡抢占、重生后继续播放、切换检查点、默认文案和区域一次性。文字使用临时测试字符串，不保存进正式场景。

填写正式文案并配置中文字体后，在 Unity Play 中查看长句换行、中文缺字、实际字号和开场节奏。批处理检查不能替代这些视觉验收。

2026-10-10：Unity 2022.3.62f3 隔离工程编译与上述 Play Mode 检查通过（`SCREEN_TEXT_CHECKS_PASS`）。正式场景仅合并 6 个检查点的组件列表、新增字幕对象及根列表，其他既有场景块保持原样。未进行中文字体视觉验收或发布构建。
# 开场前置文字（2026-10-11）

游戏场景新增 `Opening Prelude`（UGUI Canvas）：黑底左侧逐字累积显示五项诊断信息，文字停留并淡出后等待，再在屏幕正中央显示独白；独白完全淡出后黑幕渐退，才允许原开场响应 W。沿用原 ScreenTextPresenter 打字机与已配置金色字体，两个独立实例不会占用死亡/区域提示的队列。

- `Opening Prelude / Opening Prelude`：Diagnostics 五行文字、Narration 独白、Black Pause 两段之间黑场时间、Reveal Seconds 黑幕淡出时间、Hint Delay 字幕队列完全结束后的等待时间（2 秒）、Hint Text 默认“按 W”、Vision Off/On Hint 首次视觉开关提示。Reveal Seconds 当前为 3 秒。
- `Opening Prelude / Blackout / Diagnostics` 与 `Narration` 的 Screen Text Presenter：Characters Per Second 打字速度、Hold Seconds 打完后停留、Fade Seconds 文字淡出；TMP 组件调整字体、字号、颜色、排版。
- `Movement Hint`：下方居中提示。原开场字幕队列全部消失并进入 Waiting 后等待 2 秒，实际接受 W 输入后隐藏。首次获得视觉后复用同一标签：拾取演出与字幕结束后等待 2 秒提示关闭视觉，首次关闭后再等待 2 秒提示开启视觉，完成后不重复；死亡自动关闭不算教学操作，继续存档已有能力不补播。上下细线是标签的 Image 子对象，随文字一起显隐；距底边 20px、字号为原字幕的 75%，以 1920×1080 为基准。
- LevelFlow 的 Prelude 引用已接好。新游戏播放，继续存档跳过；直接运行 GameScenes 仍尊重原 Skip Opening 测试开关，需要预览完整开场时取消它或从标题开始新游戏。
- 前置阶段只阻挡 OpeningSequenceController 推进，不设置 Time.timeScale。OpeningTextCues 同步等待，避免旧字幕在黑幕下抢跑。控制器常驻，黑幕子对象结束后隐藏。


诊断文字锚点由 (0.12, 0.55) 改为 (0.07, 0.60)。诊断与底部提示使用独立材质 `Assets/Art/fonts/OpeningThin.mat`，Face Dilate=-0.12、无描边，收细笔画而不修改共享字体。OpeningPrelude 以 LateUpdate 250 在 OpeningTextCues 200 之后检查 ScreenTextPresenter.HasPendingMessages，句间有排队字幕时不会提前提示；新的 Screen Text/Player/Senses/Unlock Flow 引用已接好。


## 感官拾取文字与觉醒演出（2026-10-13）

四个现有感官拾取物均继续使用 SensePickup → SenseUnlockFlow → SenseUnlockPresentation。没有新增运行时管理器。

- 在每个拾取物的 **Sense Pickup / Unlock Messages** 增加条目，每项一段，支持换行；场景文案全部留空。空项跳过，空数组直接播放符号。同一段中手动换行后也等待 Message Gap Seconds，保留已显示行；自动排版折行不额外停顿。每段打完、停留、完全淡出后，按原 Message Gap Seconds 等待下一段，全部结束才开始符号。
- **10_Opening 开场演出 / Sense Unlock Presentation**：Backdrop Fade In 为黑幕进入时间（0.6 秒）；原 Draw/Hold/Fade Duration 仍管符号；Awakening Duration 管符号后收尾（2.8 秒）；Backdrop Fade Out 管非视觉感官的背景退出（0.8 秒）；Touch Compression 管轻压回弹（0.12）；Pulse Radius 管贴身细环半径（0.85 世界单位）。
- 上述对象的 **Unlock Text 解锁文字 / Centered Gold Text 中央金色文字**：Screen Text Presenter 配打字速度、停留、淡出与句间间隔；TMP 复用开场居中独白的字体、字号与金色，可独立调整，不影响原开场。
- 视觉：柔边可见区域在屏幕中央扩大、轻收，再展开至全屏，不加白闪。听觉：短暂淡青环衔接真实声源方向与淡入音量；没有声源不会虚构方向。触觉：主角图片/菱形压缩回弹和淡金细环，不动碰撞。嗅觉：轻薄气息衔接已有轨迹/固定气味从近到远显现，不新造轨迹。
- 仍由 SenseUnlockFlow 暂停世界并在符号结束时提交感官；只解锁并按拾取配置开启目标感官，不改变其他感官状态。听觉仅自己的接收 AudioSource 暂时忽略音频暂停，气味只在收尾使用非缩放时间；演出结束或取消恢复。音乐保持原听觉门控与淡化，不提前恢复世界。
- 演出中只隐藏 Game HUD、Screen Text、Opening Prelude 的 Canvas，控制器不禁用；旧生命/噪声/气味文字/蓄力 OnGUI 仅临时关闭纯表现组件，结束恢复各自原 enabled 状态。提交前取消恢复拾取物，提交后保留已获得能力。重复拾取与继续存档不补播。
- 编辑器接线入口：Perception/演出/接入感官觉醒文字与收尾；验证入口：Perception/验证/感官觉醒演出。现有场景已经接好，不需要重复运行接线工具。

本次验证：Unity 编译与 Play Mode 四感官顺序、空文案、逐句等待、暂停伤害保护、真实声源/气味、取消回滚、重复拾取、存档恢复和 HUD/缩放恢复检查通过；已查看中央文字与视觉柔边揭幕画面。未执行发布构建。


## 开场诊断机械字音（2026-10-17）

新增 `Assets/Scripts/Audio/OpeningDiagnosticAudio.cs`，挂在 Opening Prelude / Blackout / Diagnostics 的原字幕对象。依赖明确指定的 ScreenTextPresenter 和现有 SfxManager。OnEnable/OnDisable 成对订阅/退订 CharacterRevealed、MessageEnded；只负责声音，不改文案、打字速度或开场流程。

```mermaid
flowchart LR
    Diagnostics[Diagnostics / ScreenTextPresenter] -->|CharacterRevealed| Tick[OpeningDiagnosticAudio]
    Tick -->|PlayOneShot| SFX[SfxManager]
    SFX --> Library[SfxLibrary / OPENING_DIAGNOSTIC_TICK]
```

每个真实显现的汉字、字母或数字触发一次52毫秒机械咕嘟声；空白/标点、手动换行停顿、打完后的停留不发声。沿用打字机掉帧合并策略（一帧至多一次），不补播积压字音。最短间隔为0，速度只由 Diagnostics 的 Characters Per Second 决定；高速时切掉上一声尾音，避免叠响。整句结束/清除、跳过开场、禁用或切场停止；居中独白和其他字幕未挂此组件。

这是玩家可听见的系统诊断界面声，开场尚未获得听觉也允许播放；遵守全局音频暂停与 Effects 音量。初始无文字时不发声，不自动循环。默认库音量0.38，约52毫秒单声道PCM、48kHz/16位。替换素材改 SfxLibrary 中 OPENING_DIAGNOSTIC_TICK 的 Clip；保持 Loop 关闭、Minimum Interval 为0。

当前主场景已接好。给其他工程使用的小包不包含整场景或整库，导入后在游戏主场景执行 `Perception → 音频 → 接入开场机械字音`，再保存场景。工具按原 Prelude 引用定位 Diagnostics，增量注册条目；重复执行保留自定义素材/音量且不重复加组件。


### 开场科技字音与逐帧同步修订（2026-10-17）

OPENING_DIAGNOSTIC_TICK 改为36毫秒电子双脉冲，减少低频圆润滑音，保留较轻音量与不循环。ScreenTextPresenter 新增 One Character Per Frame，仅在开场 Diagnostics 开启：低帧率时延长本字幕的打字时间，每帧最多显现一个字符，不堆叠补播，也不提前淡出；其余字幕默认保持原行为。OpeningDiagnosticAudio 仍只监听真实显字事件，StopOwner 后触发唯一短声部，标点/空白、换行停顿、整句停留不响，清除/禁用停止。音量仍由 SfxLibrary 条目和 Effects 控制。导入工具同步打开诊断字幕的此开关，不修改其他字幕参数。

验证使用当前主场景的原诊断Canvas、文案、字体、打字参数和SfxManager抽取到隔离Unity场景，进入真正Play Mode核对显字/发声计数、换行停顿、低帧率、清除/禁用、暂停/恢复、音效静音、独白隔离，并检查实际音频输出。结果以随包Unity_PlayMode_结果.txt为准；不是完整游戏通关或整段开场镜头验收。


## 2026-10-17 正式剧本文案与死因

来源为用户《渐生——A pirori》.docx；软件名称按用户明确拼写为 `piror`。不改标题原画上的手绘字。

`Health.DamageSource` 保留 Other=0 / Projectile=1，新增 Shadow / HearingOverload / StoneAngel / Fall。Health 仅记录最后一次实际扣血来源及 DeathSequence；无敌/暂停/重复碰撞不推进序号。Watcher 预制体的 ContactAttack 显式标记 Shadow，静态门机关仍为 Other；HearingNoiseLoad 和 DarknessWatcher 各自标记噪声/石天使，星野终局影兽与石天使也分别标记。伤害数值、五点血量、8秒无伤回血、正常死亡保留视觉/听觉状态及重生流程不变。

新增普通 C# 类 `Assets/Scripts/UI/DeathNarrative.cs`，由 DeathTextRelay、EndingView 各持有一个实例；不需要挂新组件。它依赖 Health 的来源/序号，负责原文和本次场景会话的影兽死亡次数，并缓存同次死亡结果，避免选择菜单反复打开时跳台词。不写玩家存档；重新加载场景时递进次数重新开始。这样可让叙事独立于伤害、重生和菜单实现。

原文对应：

- 影兽第1次：文档1.1.3.2，“与怪物战斗的人，应当小心自己不要成为怪物。当你凝视深渊，深渊也在凝视你。”
- 影兽第2次：同节，“深渊不是被动的...”
- 影兽第3次及以后：同节以“‘凝视’这个词的关键在于”开头的完整段落，代码逐字保存原稿的中文引号与标点。
- 噪声过载：4.3被守卫击败，“风雪吞没一切，灰色的雪覆盖了霁的整个身躯。”
- 弹幕：4.5玩家死亡，“精神自诞生起，就是为了永世接受折磨。”
- 石天使、坠落、静态致死机关：稿中没有专属死亡旁白，留空，不挪用其他死因。主动重试不显示、不推进影兽次数。

GameScenes、独立星野场景清空非正式稿的 RespawnHint；保留 Other 来源的自定义扩展接口。普通字幕仍按原 Presenter 抢占、打字和跨重生显示；结局继续/放弃菜单保留，只在说明前显示对应死因原文。

主场景开场独白、四名雪人、阿鲁姆首次与嗅觉后对话、雪原/陷阱/出洞/赴工厂转场按4.1～4.5原文替换；保留原有触发、交互和立绘。雪人1的两句目前仍按现有一次交互的线性对话播放，不添加新的交互次数机制。EndingScene与独立星野的入场三行诗及普通/无我结局海洋文案按4.6替换；三段60秒及五次保留感官继续规则不改。

验证入口：`Perception.EditorTools.PirorScriptChecks.Run`（隔离批处理工程，须传 `-playtestOutput`）。检查交错死因、重复菜单、重试、无敌/暂停、Prefab来源与三个场景接线；ProjectileFeedbackChecks 同步使用正式原文并验证石天使不回退检查点。

普通结局的 PlayEnding 改为直接播放正式原文的夜海旁白；只有真结局播放出生感官演出。此修改只纠正叙事分支，不更改任何结局触发条件。PlaytestProbe 等待 SaveSession.Launch 返回的异步载入完成，避免在大地图加载期间查找尚不存在的玩家与开场对象。

### 2026-10-17 死亡文案恢复（覆盖上文全局死因文案映射）
用户要求恢复正式剧本替换前、最近本地恢复版本的死亡提示。撤回把第一关影兽递进台词用于所有关卡的 DeathNarrative 接入：DeathTextRelay 每次死亡重新读取当前 PlayerRespawn.CurrentRespawnPoint 上的 RespawnHint，空白回退 Default Death Text；弹幕仍用原独立 Projectile Death Text，留空不回退。主动重置不显示，死亡优先级/重生和生命规则不变。EndingView 仅恢复原弹幕专用说明，其原继续/放弃询问保留。DeathNarrative 不再被这两个运行时显示组件调用；Health 的伤害来源元数据保留，不改变敌人或伤害规则。

逐字段恢复源为 PirorRelease_20261017/InstalledBackup，与今日合并后、第四关接入及首关CG备份交叉核对一致。只恢复三场死亡配置，保留所有其他剧本文字、关卡出口、机关、素材和游戏名。原空检查点仍为空；用户可在实际重生目标的 RespawnHint 中继续编辑，不能再运行“清空全部检查点文案”的旧替换程序。

验证：隔离真实Play中32次Died，跨四检查点交错影兽/噪声/石天使/坠落/其他/弹幕；28条非空死亡字幕与原配置一致，换点及原点改字不缓存，空白回退、弹幕留空、主动重试早退和订阅生命周期均通过，不访问存档。DeathTextRestoreEditorBridge 仅编辑器一次请求同步已保存的死亡字段到当前已加载场景，完整预检GUID/FileID与磁盘SHA，不保存/重载/切换场景，保留原未保存状态；原本干净的场景只清除本次自身产生的标记。