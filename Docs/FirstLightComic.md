# 第一关首次拾光漫画

触发链仍为首个视觉光点 → SenseUnlockFlow → SenseUnlockPresentation → Level01VisionCgSequence → 漫画前奏 → 原拾光人像/双手/明亮庭院 CG → 原 RevealWorld。

2026-10-17 横版修订：三页漫画使用 ComicInvert 材质反色，仅反转 RGB，透明度保持不变。原 14 张背景/拼片、4 张完整人物、3 张瓦片保留原尺寸、GUID 与引用；没有重绘、拆碎人物或额外贴图。材质由 GameScenes 的 Level01ComicSequence 显式引用，确保三平台构建包含 Shader。

漫画 Canvas 的设计分辨率为 1920×1080，取手机安全区域内最大的 16:9 画框，等比显示原画。第一页在左侧按四格顺序自动出现（8.5 秒）；第二页在右侧按上下两格自动出现（6 秒），左侧第一页完整保留，形成双页展开。每格淡入 0.3 秒，第二页下格的八片作为一幅完整画面同时出现，不分别旋转。

第三页单独放大至铺满横向画框，10 秒内镜头从页面顶部平移到最底部，首尾各停留 0.8 秒，中间平滑移动。背景和完整人物位于同一父级，共用等比缩放和纵向移动；RectMask2D 将超出取景框的部分裁去。没有旋转、翻地板、操作按钮、闪白或翻页输入。

第三页结束保留庭院末帧，Level01VisionCgSequence 进入新增 ComicToPortrait 阶段（枚举追加，不改变旧值）。原 Level01_LightBurst 立绘在下层先以完整透明度就绪，漫画 CanvasGroup 用 1.1 秒连续淡出。渐变完成才开始原剧情字幕；手图、世界揭幕及视觉解锁沿用原时序。取消会立即隐藏两套画面并恢复原暂停与 HUD 状态。

Level01ComicSequence 只管临时画面与漫画时序，父 Level01VisionCgSequence 提供唯一非缩放时钟。SenseUnlockFlow 继续管理暂停、HUD、提交与取消回滚；已获得视觉或读取已收集存档不补播。相对同学 main 基线只新增一个漫画组件，挂在原 CG 对象，关卡与世界表现不变。

配乐仍请求原 GameplayAudioDirector 的 L01_VISION_ON_loop_file，优先级 100；仅该演出音乐忽略听觉门控和世界音效暂停，仍遵守用户音乐设置。完成、取消或销毁释放请求，首关没有常驻房间曲，因此原 MusicManager 淡出后停止。新渐变不改变其归属和生命周期。

聚焦验证：Perception.EditorTests.ScopedMainCgMusicChecks.RunBatch（隔离工程）。覆盖左右双页、人物/背景反色、庭院顶中底取景、连续渐变、无操作控件、配乐、实际解锁暂停/HUD/提交一次与取消恢复，并保存 1920×1080 截图。测试不保存正式场景或玩家存档。
