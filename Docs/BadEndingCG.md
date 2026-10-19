> 当前参数与流程以文末“首句配乐与单向循环山景”章节为准，旧往返/夜海首句记录为历史。

# 坏结局 CG：原曲、昼夜循环与提前返回

2026-10-18 用户最新要求：使用《坏结局.mp3》，背景白昼和黑夜平滑往返，直到歌曲播完；CG 期间允许提前返回标题。本说明取代此前固定 14 秒单向演出的正式流程，14 秒仅保留为音频配置缺失时的有限回退。

## 播放顺序

原 EndingBattle 完成坏结局判定后，EndingView 仍先完整播放四段原文。文字完成才创建 BadEndingCG 并请求 BAD_END_CG，从原曲开头播放一遍。前置 EmptyWalk 与原文阶段不提前播放同一首歌。歌曲约 162 秒，实际结束由 MusicManager 的音源状态决定，不用写死的 162 秒计时器。静音或音乐滑条调至零不会提前完成演出。

画面淡入 1 秒后循环：白昼停留 1.5 秒 → 7 秒逐渐入夜 → 夜景停留 3.5 秒 → 7 秒回到白昼。每轮 19 秒，颜色 SmoothStep、山体余弦往返，周期边缘连续。远景最大源像素位移 (-90,65)，近景 (-28,20)；原人物位置、缩放与方向固定。雨沿连续时钟运动，不随昼夜重置。歌曲自然结束后画面淡出 1 秒，进入原结果页，不自动重播。

CG 始终显示原“返回标题”按钮，复用原 UGUI EventSystem 和场景返回流程。点击先取消 View 演出、停止本次歌曲，再交 EndingBattle.ReturnToTitle 恢复暂停状态并切换原 Start Scene。按钮是本段唯一功能文案，共 4 字；原四段剧情文字完整保留。

## 资源与 Inspector

- MusicLibrary 增加 BAD_END_CG，直接引用既有 Assets/Audio/AudioCatalog_20261015/Music/667643db_坏结局.mp3；与用户桌面原文件 SHA256 相同：667643db461879526d176e0524b7903d8c2abd54e14654157e693ded3a8d08fc。原声未裁剪、未变速、非循环，无重复导入。
- EndingScene 中原 EndingView._endingAudio 指向本场原 EndingAudioDirector（fileID 88000000000000015）。Director._badEndingCgMusic=BAD_END_CG。
- BadEndingCG.prefab 的 Sequence 增加 Night To Day=7；原图、宽图、Rain 与人物参数保持原值。没有新增场景、音源或运行时管理器。
- 保留原 MusicManager 音乐滑条与设置；CG 音源允许在世界暂停时播放。没有写全局音量、PlayerPrefs 或存档格式。

## 类职责与生命周期

EndingBattle 仍拥有结果判定、流程阶段、暂停和返回标题。EndingView 在原文结束后申请一次音乐、播放 CG，并配置原透明菜单及返回按钮；CancelEndingPresentation 使播放代次失效、清理字幕订阅、释放所属音乐并销毁临时图层，禁用和提前返回复用此入口。保留 HE 最终 CG、呼吸和“你好世界”结果布局。

EndingAudioDirector 只读阶段/结果，通过 BeginBadEndingCgMusic(owner)、IsBadEndingCgMusicPlaying(owner)、BadEndingCgElapsed(owner)、StopBadEndingCgMusic(owner) 管理原 MusicManager 的单次请求。重复申请不重头，其他 owner 不能抢占或停止；曲终保留 ownership 到 View 收尾，不由 LateUpdate 重新请求。取消仅停止该曲，避免迟到清理误停后续音乐。

BadEndingCgSequence 是纯视觉组件，PlayLoop 接收两个只读委托，使用实际播放进度驱动颜色、山体和雨；不决定音乐或结局。歌曲结束后淡出，取消/禁用/销毁令代次失效。缺少音频配置时保留有限 PlaySequence 回退；缺少 CG 时仅完成原文，不留下整曲音源。

BadEndingLandscapeGraphic 是被动 RawImage 网格：宽屏使用两张扩绘侧翼，中央 1717 源像素保留原画，左右各 192 源像素羽化。宽图齐全时按 Canvas 高度等比铺满；缺任一宽图则回原安全区构图。BadEndingRainGraphic 保留当前 170 条程序雨，以原连续未缩放时钟绘制，不影响碰撞、伤害或玩法。

```mermaid
flowchart LR
  Battle[EndingBattle 原结果与暂停] --> View[EndingView 原文完整结束]
  View --> Director[EndingAudioDirector 单次 owner 请求]
  Director --> Music[原 MusicManager / BAD_END_CG]
  Music -->|状态与播放位置| CG[BadEndingCgSequence 昼夜循环]
  CG -->|曲终淡出| Result[原结果页]
  View -->|原返回按钮 / 取消清理| Title[原 Start Scene]
```

## 验证

正式资源沿用原 GUID。隔离 Unity GPU Play 验证报告放在本次工作区 output/BadEndingMusicLoop_20261018/Play/verified.json；只有该报告结果为 PASS 才作为本版本完成证据。测试使用真实 EndingScene View/Director、原曲原速完整播放、实际按钮射线和切回原标题场景，并覆盖 HE 与配置缺失回退。测试不替代完整三阶段结局战斗验收，也不代表重新构建安装包或已刷新共享编辑器。

原 PSD 导出来源见 Tools/Art/BadEndingCG/export_psd_layers.py、layers.json；宽屏侧翼来源见 Tools/Art/BadEndingCG/wide-prompts.md。此前 14 秒验收仅对应旧演出，不用于证明当前整曲循环。


## 坏结局黑场正文配乐补齐（2026-10-19最新反馈）

本节取代此前“夜海四段文字静默、CG才起播”的规则。截图“奔腾的泰晤士河水无悲痛的祷告着。”是原_partialDescription第三段；缺BGM源于旧起播点，不是原音轨丢失。现在第一段“你迷失在布满夜色的海洋”真实MessageBegan时由原EndingView owner申请BAD_END_CG一次，四段正文及CG保持同一首用户《坏结局.mp3》连续播放、不重头。原.birth保留感官段/选择/EmptyWalk不提前申请，原文字速度/时长/顺序不改。只修改现有View及Director说明，原曲、.45音量、MusicManager、场景接线、滑条、判定和存档保持。

View新增一个起句订阅与本演出是否成功申请音乐的bool；实际起句立即退订，取消/禁用/销毁经CancelGoodEndingCg对称清理并StopBadEndingCgMusic(this)。CG不重复申请已有歌曲；视觉委托使用“当前曲目进度减去CG开始时进度”，让原1秒淡入和昼夜动画从0开始，音轨自身不跳转，真实曲终后仍原1秒收束。配置缺失才有限回退，曾成功起播而已曲终不能误播14秒回退或重播原曲。没有新增类、AudioSource、全局状态、Inspector接线或音乐设置。

本轮实际证据在output/BadEndingNarrativeMusic_20261019。旧“CG才响”测试作历史，不能用作本次黑场配乐修复证据。星野开场v08并播/正常字幕、原HE演出与其他关卡保持。


## 坏结局首句配乐与单向循环山景（2026-10-19最新用户要求）

本节替代旧轻微往返/原构图限制，也替代此前只在夜海四段首句起播的规则。BAD_END_CG从整个坏结局文字演出的第一条非空实际MessageBegan起播：有保留感官出生片段时从它的首句起，没有则从“你迷失在布满夜色的海洋”起。原文/速度/停留不改，同owner连续进CG、不重头、真实曲终收束；选择/EmptyWalk/淡黑等待不提前，HE保持。起句订阅和取消生命周期继续原View实现，没有第二音频管理器。

山景改为放大且恒定水平向左移动的无限循环，原画不重新生成。原BadEndingLandscapeGraphic负责有界镜像周期网格采样，原BadEndingCgSequence只提供当前原CG时钟、放大与速度；原中心与宽图翼在同一格同步、保留羽化衔接，不逐帧生成对象或无限累积副本。人物仍固定，雨与昼夜保持原时间、返回按钮仍可用。具体最终Inspector参数及跨周期画面验证见本轮output/BadEndingMountainLoop_20261019实际报告；没有改机关、结局判定、存档或其他关卡。


本轮最终山景参数：Landscape Scale=1.32，Far Velocity=(-148,0)、Near Velocity=(-222,0)原构图单位/秒；中心与宽图共用每格8078.4×2692.8源构图尺寸（16:9），固定4个Graphic、当前水平模式最多2个可见格，无新增GameObject池或贴图。近景横向回收约18.19/54.58/90.97秒，远景约27.29/81.88/136.46秒；Y偏移为0，不产生上下倒置的山或树，原画/GUID不改。属性只读输出Offset/TileSize/回收计数用于专项验收，原曲终/雨/人物与返回生命周期保持。


## 2026-10-19：提前返回时的画面收束

自然曲终仍使用原1秒淡出。用户提前点击返回时，EndingView改为最多.8个未缩放秒的FadeOutForReturn；BadEndingCgSequence递增原generation，阻止PlayLoop旧帧及finally回写或提前取消新淡出，继续原山景/雨时钟到尾帧后统一清理。原BGM保持到既有取消路径，无新音乐时钟或判定。隔离Play在原四段文字正常结束后，经真实按钮和原Battle加载标题一次，检查了原歌曲不提前中断、旧循环不覆盖透明度、取消/禁用/重复点击与无残留。该专项不重跑完整162秒歌曲或战斗通关，证据output/CgFadeAudit_20261019/Play01。
