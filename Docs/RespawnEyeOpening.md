# 死亡后的首次睁眼

2026-10-12：正式场景使用用户提供的 `An_EyeOpen_1.unitypackage`。原素材保存在 `Assets/Art.v4/Eye/open`，原 prefab `Assets/Eye_Open.prefab` 也保留。没有重绘或换成程序生成的眼睑。

## 播放规则

每次死亡登记一次待播放状态。玩家仍按原流程在 0.65 秒后复活，死亡提示仍是正中淡金色纯文字；这段提示不锁移动、不暂停世界。视觉未解锁时不会自动解锁或开启。

该次复活第一次请求开启视觉时，如果死亡提示还在打字、停留或淡出，先记住请求，视觉保持关闭；字幕完全消失后自动开始原睁眼动画。若字幕已结束，则第一次睁眼立即播放。动画保持原始 26 帧、12 fps、约 2.167 秒的节奏；原 clip 虽设置循环，播放组件只取一遍。一次死亡只播放一次，后续普通开关视觉不重播；新死亡会中断旧动画并重新登记。

眼睑只负责呈现。玩家可在动画中移动、开关其他感官，也可主动闭眼提前收起动画。暂停时收起眼睑让出菜单并保留当前帧，恢复后继续。视觉是否开启仍由原 `SenseController` 维护，怪物读取的是同一状态。

## 组件与接线

- `UI/RespawnEyeOpening` 是独立表现组件，挂在场景根 `Respawn Eye Opening`，引用玩家的 `Health` / `SenseController`、独立 `Level Flow` 节点上的 `PlayerRespawn`，原 `DeathTextRelay` / `ScreenTextPresenter`，子节点 `Eye Overlay/Image` 与原 `Eye_Open.anim`。
- `ScreenTextPresenter` 为每条实际开始的字幕生成序号，并在完整淡出后发送 `MessageEnded(id, true)`。显式清除发送 `false`，防止被清除的字幕留下永久等待；普通队列和死亡优先级不变。
- `DeathTextRelay` 在每次死亡文案提交后发送 `DeathHintRequested(id)`；无文案时 id 为 0，可以直接等待首次睁眼。
- `SenseController.EnableRequested` 在已解锁感官由关闭变开启之前通知订阅者。仅本次死亡的首次视觉开启需要等待，其余状态路径不变。
- `Editor/RespawnEyeOpeningSetup.Install(scene)` 负责可重复安装和明确引用，不修改原玩家、重生点、字幕文案、感官初始状态或开场设置。

新增组件按字幕请求、感官状态与表现分开，是为了让睁眼时序不侵入重生、移动、AI 或原始片段。没有新增全局状态系统。

覆盖层使用 Screen Space Overlay Canvas，排序 32700，Image 全屏拉伸，`raycastTarget = false`，无需 GraphicRaycaster。原 clip 绑定 SpriteRenderer，因此安装器通过 `AnimationUtility` 直接读取原 clip 的 26 张 Sprite 和关键帧时间，保存到组件的 `_frameSprites` / `_frameTimes`。运行时按原时间依次交给 UGUI，不依赖运行时对象引用曲线采样，也不创建世界渲染对象。原 clip 仍提供完整动画时长，帧资源和序列保持原样。

## 验收

运行时只读 `Pending`、`IsPlaying`、`PlayCount`、`DeathGeneration`、`WaitingForDeathHint`、`HasQueuedOpening`、`AnimationElapsed` / `AnimationDuration`、`CurrentSprite` / `FrameCount` 可用于观察真实流程。`RespawnEyeOpeningChecks.AssertOriginalFrame` 对照原 clip 每帧检查实际 Image 的 Sprite 非空且完全匹配，避免只验证计时而遗漏白屏。

1. 正常开局和首次拾取视觉不播放死亡动画。
2. 死亡后提前按 1：提示仍可见时，世界不出现、动画不开始；玩家在原重生后能行动。打字、停留、淡出全部结束后开始动画。
3. 本次完成后再次开关视觉：播放次数不增长。
4. 再次死亡：获得新的待播放次数；未按睁眼时不自动开启视觉。
5. 新死亡中断旧动画和旧请求，不会随后补播上一次。
6. 视觉尚未获得时，死亡与按 1 都不能解锁；之后真正拾取视觉时才可以消费待播放。
7. 检查动画期间无时间暂停、无输入遮挡，暂停菜单和其他感官仍沿原规则工作。

本功能无需用户手工重新接线；主场景安装后即可运行。编辑器验证不能代替目标平台构建验证。

`RespawnEyeOpeningChecks.Run(scene, report)` 是可调用的 Play 验收迭代器，驱动真实 Health、原重生流程、原字幕和原玩家输入入口。可由统一编辑器验收器逐帧调用 MoveNext；yield 全为 null。它只在临时 Play 中加速原字幕、设置回退文案并解锁用于检查的视觉，完成后必须退出 Play，不保存这些临时状态。
