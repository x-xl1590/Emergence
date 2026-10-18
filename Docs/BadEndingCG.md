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
