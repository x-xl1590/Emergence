# 玩家五滴血、无伤恢复与红边

2026-10-18，按用户要求：普通关卡与最终战的玩家均为 **5 点生命**。最后一次实际扣血后，累计 **5 秒正常游戏时间**恢复第一点；之后每秒恢复一点，最多恢复到5点。新的实际伤害重新开始5秒等待，无敌挡下的伤害不重置计时。

剩余2点时屏幕边缘柔和泛红（强度0.24）；剩余1点时明显泛红（0.64）；3点及以上透明。中心保持透明，避免遮挡人物与弹幕。左上角五个小菱形表示当前血量，不新增可见功能文字。原0.22秒受击红闪和首次雨伤延迟对白保留。

## 职责与接线

- `World/Health` 仍负责生命、伤害、死亡和复活，只新增 `TryHeal(int)`，拒绝无效值、死亡、停用、暂停与满血，不触发受伤/复活事件。
- 新增 `Player/PlayerHealthRecovery` 挂在原玩家上，显式引用原 Health、PlayerController、Rigidbody2D。订阅实际受伤、死亡、复活；Update 使用缩放后的 deltaTime。玩家失控、刚体停止、暂停、应用挂起期间冻结计时；禁用会清计时并退订，重新启用重新等待，不会补结算后台时间。
- 原 `Player/PlayerHealthPresenter` 读取血量并更新五个 Image 与红边。主场景原组件复用，结局玩家增加同一组件，不恢复原结局的旧文字HUD。
- 新增 `UI/LowHealthVignetteGraphic` 只是被动UGUI网格，圆滑边缘渐变，中心透明；没有材质/纹理资源、独立伤害或全局流程。

`GameScenes.unity` 原玩家 Health fileID817159315、`EndingScene.unity` 原玩家 Health fileID1535431064，均将 Max Health 由3改5。各自在原50_UI根下增加 `Player Health HUD` Canvas（排序39，1920×1080缩放），未加 GraphicRaycaster，所有图元 Raycast Target=false，不拦触屏。原玩家根增加恢复组件，Presenter明确引用同场景新UI。

暂停、对话、过场、死亡和结局选择期间隐藏本次HUD/红边；恢复控制后根据实际血量重现。原重生/读档满血规则自然变为五血，不修改存档格式。过关仍保留血量。原怪物接触、石天使和听觉负荷使用当前生命值的致死逻辑保持，不因最大血量提高而改变。

## 验证

隔离Unity2022.3验证：真实5秒首滴、1秒后续、再受伤重置、无敌拒伤、暂停与禁用、玩家/刚体冻结、死亡不复生、复活五血、两档红边、恢复清除、五格数量和原场景引用。新增功能HUD文字为0，原剧情未修改；未将本次检查扩称为所有界面或移动端整包验收。

参数直接在玩家的 Player Health Recovery / Player Health Presenter 上调整，不需要手工再挂组件。


## 2026-10-19：主场景补线与可见预览

排查最新实际文件发现：GameScenes 原 Health 回到3血、原 Presenter 的 Canvas/红边/血滴引用为空、恢复组件与 HUD 层级缺失；EndingScene 的上次接线仍在。仅有代码不能让主场景出现红边。本轮对当前原玩家补回5血、恢复组件和完整 HUD，保留其他关卡配置；2血/1血强度明确为0.24/0.64，中心始终透明。

- `Assets/Prefabs/UI/PlayerHealthHUD.prefab`：实际五滴血与红边的复用布局，挂回主场景原50_UI。
- `Assets/Scripts/Player/Editor/PlayerHealthWiringRepair.cs`：仅编辑器菜单 `Perception/玩家生命/修复当前场景`。只处理已打开的 GameScenes/EndingScene 原玩家，通过 Undo 和 SerializedObject 补现有引用；不切换场景、不改存档、不删除原对象。正常工程已接好，无需再手工调用。
- `Assets/Scenes/Previews/HealthFeedbackPreview.unity`：编辑器菜单 `Perception/预览/低血泛红`。点击 Play 默认保持1血且暂停自动回血，持续显示真实红边，按钮为“5血 / 2血 / 1血 / 回血”。回血按钮启动正式恢复组件，5秒后第一滴、之后每秒一滴。预览不列入构建场景。
- `HealthFeedbackPreviewController` 仅在该预览场景，通过原 Health.Revive/TryApplyDamage 和 PlayerHealthRecovery 切换状态，不伪造红边强度、不连接游戏存档/重生/剧情。
- `HealthFeedbackPreviewBuilder` 仅编辑器，从主场景实际 Presenter/Canvas/Recovery 克隆参数和引用，背景使用真实工厂相机截图；预览画面中红边仍由正式 PlayerHealthPresenter/LowHealthVignetteGraphic 实时绘制。

主场景真实 Play、预览按钮和5秒回血的本次报告及截图位于工作区 `output/HealthVisiblePreview_20261019/Validation`；仅后台隔离工程验收，不把这项视觉验收扩称为移动端真机或完整通关测试。
