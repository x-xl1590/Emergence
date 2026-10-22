# 第一章与序章静音（2026-10-18）

按最新要求，最前面的诊断/挣脱/飞行动画、第一大关游玩、视觉符号和漫画/手图 CG 全程静音。即使测试或回访时已经开启听觉，第一关也不会出声。标题菜单原 BGM 保留。第二关检查点真正提交后恢复原音乐、音效和听觉规则，不强制获得或开启听觉。

## 实现与生命周期

没有新增玩家、感官状态或场景管理器。GameplayAudioDirector 使用原 RoomMusicBinding[] 顺序与 CurrentRespawnPoint 判定章节：索引 0 是第一关，IsOpening 是序章。标题界面独立于这一策略。`IsChapterAudioSuppressed` 只决定是否输出声音，`CanHear` 同时检查原听觉开关。

Director 在 OnEnable 订阅原 PlayerRespawn.CheckpointChanged，并立即同步策略；每帧 LateUpdate 在选择音乐前同步开场/标题状态；OnDisable 退订并解除其临时抑制。MusicManager 与 SfxManager 新增独立运行时 `PlaybackSuppressed`，开启时清掉现有声部并拒绝后续请求，解除后不补播被忽略的短音。两者不覆盖用户的 Muted/Volume、不写 PlayerPrefs、不改 AudioListener.volume。

普通空间听觉由原 HearingPresenter 执行，仅把自身 AudioSource 静音，保留世界 SoundField、HearingSensor 和方向声纹。HearingNoisePresenter 静音时停止自己的噪声源，负荷、危险提示及伤害照常运行。OpeningPrelude 读取相同策略，诊断文字不会自行绕过静音创建/播放音源。SenseUnlockAudioFeedback、Level01VisionCgSequence 无需改流程，其声音请求被现有管理器/导演拒绝。

庭院到雪地过渡的风声直接使用 AudioSource，因此也读取 SfxManager.PlaybackSuppressed：第一关检查点尚未提交时静音；进入第二关提交完成后按原封套和音量输出。它不提前修改检查点或改变原字幕/CG顺序。

## Inspector 接线

GameScenes 的既有 GameplayAudioDirector 为 fileID 906990373。以下三个组件新增 `_audioDirector` 引用，全部指向这一对象：

- HearingPresenter：817159317。
- HearingNoisePresenter：817159322。
- OpeningPrelude：1635956821。

原 `_rooms[0]` 第一关检查点为 631625562，第二关为 318071988（另有额外点 1280853454）；本次不改变这些引用。Start Scene 与 EndingScene 不添加这三项接线。

## 验证边界

专用 Editor Play 检查脚本保存在工作区 output/TitleAndChapter01_20261018/Chapter01AudioPlayChecks.cs，仅用于临时验证，不属于游戏运行内容。它针对真实场景中的现有组件检查序章、诊断、强制开启听觉后的第一关、CG音乐请求、符号音、空间声、第二关检查点提交恢复、返回第一关清声及用户音量不变；标题需单独进入 Play 调用 RunTitle。

测试结果以工作区实际产生的 JSON 报告为准；组件级检查点提交不等同于玩家步行真实出口，Editor Play 不等同于 Windows/APK 构建验证。当前分支历史中的 Docs/CurrentArchitecture.md 是误放的场景 YAML，不向损坏文件追加文本。本文件提供本次架构补充供后续整合。
