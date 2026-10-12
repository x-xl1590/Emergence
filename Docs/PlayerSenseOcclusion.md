# 人物感官遮挡与显示大小

2026-10-12：按用户要求，玩家身上的马赛克保留为独立 `PlayerSenseOcclusion` 组件，挂在 `Player` 根节点，默认取消组件勾选并隐藏全部五个遮挡层。正式第一至第五关与旧整合场景 `PerceptionWatcher` 共六名玩家采用同一配置。开场、结局及美术预览没有此组件，不额外创建。怪物的 `ShadowMosaicBands` 上下长条保持原设置。

五个遮挡子层仍位于 `Player/Character Sprite` 下：口罩 `mask` 对应嗅觉；双耳罩 `ear_left/right` 对应听觉；双手套 `arm_left/right` 对应触觉。保留原图库、八帧素材、锚点和所有子渲染器，方便以后恢复，不重新绘制或删除资产。

如需重新预览，选中 `Player`，在 Inspector 勾选 `Player Sense Occlusion` 组件即可。启用时恢复原表现规则：感官未获得或关闭时覆盖，开启时露出；视觉关闭沿用菱形主角，同时隐藏五层。背面口罩与被人物遮住的远侧部位不显示。再次取消组件勾选会隐藏全部遮挡并退订感官事件，后续感官切换和人物动画不会重新显示它们。

`Scripts/Player/PlayerSenseOcclusion` 继续只负责表现，仅读取 `SenseController`，不切换感官、不改变玩家规则。`OnEnable` / `OnDisable` 成对订阅和退订 `Changed`；`LateUpdate` 读取 Animator 已采样的身体 Sprite，选取方向和步态锚点。迁到 Player 根节点后通过既有序列化引用找到 `PlayerAppearance`、`FourDirectionAnimator` 与 Character Sprite；遮挡子层仍跟随身体材质、颜色、排序层及整体缩放。没有新增运行时开关或第二套感官状态。

`PlayerSenseOcclusionLibrary` 配置资产保存五组八帧 Sprite 与四方向、四步态锚点，不保存运行状态。人物每帧 200ms、0.8 秒循环，遮挡每帧 100ms、八帧同周期，使用同一 Animator 的归一化时间。待机保持身体初帧、红点继续慢闪；暂停沿用 Animator Normal 时间。所有这些配置保留，默认停用时不绘制遮挡。

人物整格高度保持此前已配置的 0.5 个 Unity 单位，`PlayerAppearance._spriteScale` 约 0.363636；保留原落脚偏移。此次关闭不改变玩家根 Transform、CircleCollider2D 半径 0.2、刚体、移动速度、传送或人物 Animator。

`Editor/PlayerSenseOcclusionSetup` 提供菜单 `Perception/玩家马赛克/整理为玩家组件并关闭`：优先处理编辑器中当前已加载的玩家实例，未加载的正式关卡则临时 Additive 打开；修改前另存当前内存场景副本，包含未保存编辑。把旧 Character Sprite 上的组件迁到 Player 根节点，复用五个遮挡子层，将组件与五个 SpriteRenderer 一并关闭，再保存场景。旧的“接入感官遮挡与放大人物”入口今后也在 Player 根节点接入并默认关闭，避免重新安装后意外恢复遮挡。人物大小的原接入功能继续采用目标高度，重复执行不会累积放大或补偿。

本次 `Tests/Editor/PlayerSenseOcclusionChecks.RunBatch` 在隔离 Unity 编译与真实 Play Mode 中通过：连续执行两次迁移仍只有一个根组件，五层引用保留且默认隐藏；停用时全部16种感官组合保持隐藏，重新启用恢复原映射；四向32个 Walk 与32个 Idle 采样、八帧锚点、快速启停、暂停及实际渲染通过。运行时脚本与实际工程一致。实际场景保存与增量检查记录位于工作区 `output/玩家马赛克组件关闭_20261012`，以 `LiveInstallResult.json` 和本次场景审查报告为准；完整通关与目标平台构建未在本次执行。

实际保存审查已通过：六名玩家各自只有一个默认关闭的 Player 根组件，30个遮挡层关闭并保留原引用、素材、层级与其他属性；玩家原尺寸、碰撞、其他根组件、身体变换及 Animator 未变。18个怪物马赛克组件与36个长条子层完全未改。六个场景对比各自的当前内存备份，仅有本次组件迁根与遮挡关闭的预期差异，详见 PersistedSceneAudit.json。
