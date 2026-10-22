# FX 演出与声音修订（2026-10-18）

第一关 CG 已进一步接入可视编排编辑器。**当前实际顺序与配字以 `Assets/Data/Level01/Level01CgTimeline.asset` 为准**，不再读取下面介绍的旧分散字幕字段。使用入口、所有画面/黑场条目及额外对白开关见 [Level01CgEditor.md](Level01CgEditor.md)。旧字段仅为没有绑定编排资产的历史场景保留兼容。

最新工作基准为桌面的「分支FX」完整工程。此前已同步的 XX 文件保留，本次后续修改不再同步 XX。本说明补充当前实现；原 `CurrentArchitecture.md` 内容为误放的场景 YAML，未覆盖或重写它。

## 第一关画面与字幕

原 SensePickup → SenseUnlockFlow → SenseUnlockPresentation 仍负责首次拾取、暂停、感官提交、取消与恢复。光点前「那是什么？会发光的……」的 DialogueTrigger（1197190592）已停用并清空文本，不创建对话框、立绘或替代提示；视觉拾取物（1220566517）的 UnlockMessages 留空，避免在黑场重复播放彩色 CG 的台词。

`Level01VisionCgSequence` 只编排图片和字幕。`Begin` 进入彩色闪光图，其自然淡入后显示「她触碰了光点，时间在此刻仿佛停止了。」；结束后进入 `Level01ComicSequence`。三张漫画按最新逐页映射：

1. 那些暗夜中的某种情愫在翻涌，从那立足的一小片光点开始；
2. 整个世界螺旋摊开成了一副阳光明媚的庭院。
3. 光开始撕扯幕帘，一瞬间光斑涌现

前两页保持左四格、右两格依次淡入；第三页庭院保持自上向下平移。使用三张完整原稿的 UV 分格，无镜像、重绘或旧人物层叠加。字幕以原淡金色、中文双引号显示在画面下方黑边，独立字幕 Canvas 排序 32701 高于漫画 32700。每页结束会等待该页字幕自然完成，再进入下一页；最后保留原暗手→亮手→揭开庭院的演出。

Inspector：Vision CG（1621056950）的 Burst Messages、Comic Light Message、Comic Courtyard Message、Comic Shutter Message 分别对应彩色图及漫画第 1/2/3 页。Comic Sequence（1907101701）的 Pages 引用 `Assets/Art/Level01/FirstLightComic/OriginalPages20261018` 三张 JPG；原 Panels/Characters/Slabs 留空。外层传入非缩放时间，漫画自身不接管输入、音频、玩家或暂停。取消会清字幕、隐藏运行画布并释放材质副本，保留原流程回滚。

`ScreenTextPresenter` 默认整条消息显示，保留阅读停留、句间间隔及自然结束事件；所有接入它的开场、过关、诗歌、结局旁白按消息依次出现。NPC 对话正文仍走原 DialogueFlow，不改变其逐字显示。`ConfigureWholeLineFade` 仅用于狐狸诗的专用实例。

## 雪鸮与狐狸

新增独立 `Level02SnowOwlDialogueAudioFeedback`，位置 `Assets/Scripts/Level02`。它只观察现有 DialogueFlow 的实际行文本与 LineRevision，在描述守卫噪声的原句出现时请求两声雪鸮叫声。采用 LateUpdate 和非缩放时间，两个既有 cue 间隔 3.4 秒；自身 owner 声部允许在对话 Listener 暂停中继续播放，仍受原听觉开关、音效音量和首关静音约束。离开该句、关闭听觉、禁用组件时仅停止自己的声音。独立组件避免把音频规则塞进通用对白或怪物逻辑，不新增感官、暂停或移动状态。

Inspector：挂在原雪鸮介绍触发对象 1724093286；Flow 1703722153、Director 906990373、Sfx 554293389。Cue 为 `SNOW_OWL_DISTORTED_CALL` / `SNOW_OWL_DISTORTED_CALL_B`；Line 保留原守卫噪声句。

`Level03FoxChant` 保留四句原诗，改为第三关检查点生效后、玩家走进首个右转区域 `Rect(69.05,58.1,1.55,.85)`、听觉开启且可正常行动时触发。出生位置不播；已经见过狐狸不补播。每句完整淡入 0.65 秒、停留 4 秒、淡出 0.7 秒、间隔 0.4 秒，原 `NarrativeQuotation` 添加中文双引号。专用 TMP 淡金色 `(0.86,0.82,0.61)`，独立材质白色 face，避免与其他文本共享改色。

狐狸会话原 `NpcDialogueAudioFeedback` binding 保留一次 `FOX_MALE_CHUCKLE`；清空 Line Cues 与 Speaking Loop Cue。每次独立交互只触发一次，不在每行或玩家回应时循环笑声。诗与面对面会话复用既有 SfxManager 和听觉规则。

## 标题、动态瓦片与静音

FX 标题与衬底均引用 `Title_NoBubble_RightFigures.png`，删去右侧气泡并将两个人物适度右移，原手绘按钮与交互位置保持。

第一关草地、树冠材质恢复原 `Level01/Canopy World Lit` 四帧表面动画（4 FPS、WorldRepeat 1.5），保留原占格、透明轮廓及 URP 2D 光照，详见 `LevelPalettes.md`。

序章与第一大关全程静音，听觉开关也不能绕过；第二关实际提交检查点后恢复原听觉规则。音频类职责、生命周期与 Inspector 接线见 `Chapter01Silence.md`。

## 当前实际依赖

```mermaid
flowchart LR
  Pickup[SensePickup] --> Flow[SenseUnlockFlow]
  Flow --> Presentation[SenseUnlockPresentation]
  Presentation --> Vision[Level01VisionCgSequence]
  Vision --> Comic[Level01ComicSequence]
  Vision --> Text[ScreenTextPresenter]
  Dialogue[DialogueFlow] --> Owl[Level02SnowOwlDialogueAudioFeedback]
  Owl --> Sfx[SfxManager]
  Fox[Level03FoxChant] --> Text
  Fox --> Sfx
  Director[GameplayAudioDirector] --> Sfx
  Director --> Music[MusicManager]
```

验证报告保存在工作区 `output/TitleAndChapter01_20261018`，狐狸专项在 `output/FoxOwlPresentation_20261018/Play`。仅根据实际生成结果报告通过项；Editor Play、PreviewScene 不等同于 Windows/APK 构建或完整通关。
