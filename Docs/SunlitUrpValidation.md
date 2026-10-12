# 阳光、关卡瓦片材质与死亡睁眼验收

2026-10-12，Unity 2022.3.62f3，Emergence 的 `Assets/Scenes/PerceptionWatcher.unity`。

## 已验证

- Unity 实际编译与 Shader 检查通过。地砖和草地使用低对比 Quiet Lit，树冠和外池使用官方 Sprite Lit；关闭暖阳和光斑后实际相机画面发生变化。旧人工窄阴影为空且 Renderer 关闭。
- 30 个叶形 Light2D、范围底光、三处暖阳和轻量 Bloom 已接线；闭眼同步关闭所属灯。
- 临时 Preview Scene 验证材质按组/层隔离、共享模板保护、重复归属拒绝、Undo/Redo、保存重应用及取消管理行为。
- 原包 26 帧、12 fps 睁眼动画实际显示，逐帧 Sprite 引用与原 clip 匹配。金字完整淡出前不播放，提前开启会排队；每次死亡首次睁眼只播一遍，普通反复开关不重播。
- 未解锁视觉时真实死亡不会绕过解锁；重复死亡、播放期间死亡、暂停及恢复通过。原动画中途含一次眨闭，按用户原素材保留。
- 原玩家真实进入视觉拾取触发器，完成解锁演出；世界显隐和原墙碰撞正常；压力板开门、离板关门、出口传送及更新重生点通过。
- 验收退出 Play 后，场景磁盘 Hash、玩法接线、原出生点、初始感官和开场配置保持一致。

实际报告与截图保存在本次输出目录的 `验收_最终` 和 `玩法复核`。参考图位于 `reference/第一关_阳光庭院_URP光照参考.png`，是美术方向图，和实际 Unity 截图分开保存。

## 使用

打开 `Perception > 关卡瓦片 > Shader 与材质管理`，按关卡/图层批量配置。第一关已登记，其余关卡选明确容器后加入组；不会猜测共用 Tilemap 的关卡归属。

灯光位于 `World / Room Grid / Sunlit Courtyard Level 01 / 04 URP Sunlight`。动画位于场景根 `Respawn Eye Opening`。均已接线，不需要手工安装。

本次做了编辑器实际 Play 检查；没有执行目标平台构建。运行组件职责和接线见 `Docs/CourtyardSunlight.md`、`Docs/LevelTilemapStyles.md`、`Docs/RespawnEyeOpening.md` 和 `Docs/CurrentArchitecture.md`。
