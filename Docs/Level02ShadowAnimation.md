# 第二关黑影素材补接

第二关 `Assets/Scenes/Game/20_Level02_Snowfield.unity` 的11个原敌人此前仍用 Watcher 预制体的红色方块：`World/Room Grid/Walls (1)` 下8个 `Trap` 与3个 `PatrollingWatcher/Watcher`。本次只替换这些对象的表现，雪人歌者和玩家不属于接入目标。

复用已存在的 `ShadowMonster.controller`、十六张纯黑身体帧和八张紫红马赛克帧。敌人的 `Body` 挂 Animator 和 `ShadowMosaicBands`，原 Rigidbody2D / EnemyBrain 所在对象挂 `FourDirectionAnimator`；巡逻预制体的驱动挂内部 Watcher，而非外层路径容器。上下两个条带子节点随实际身体帧、方向、原 Animator 相位和显隐变化；身体5fps、0.8秒循环，条带8帧同周期。

身体世界宽高按本关玩家最终图片配置计算，当前为约 `0.36363637 × 0.5`。只调整 Body 的 XY 缩放；8个 Trap 原根缩放约5.4283，因此 Body 缩小到约0.066989以抵消父级缩放，巡逻怪 Body 约0.36363637。原碰撞范围与根 Transform 保留。

8个 Trap 的原 Motor 速度继续为0，保持固定陷阱，只播放待机姿态及条带；3个巡逻怪继续按原巡逻路线和追逐规则行动。视觉关闭时仍通过既有 VisionLink / WorldVisualGroup 隐藏图像，怪物逻辑与物理继续运行。玩家 `PlayerSenseOcclusion` 保持停用，四个雪人歌者保留原素材、声音和对白。

新增 `Editor/Level02ShadowAnimationSetup` 是仅供编辑器使用的接线工具，菜单为 `Perception/补齐第二关黑影与马赛克动画`。它按11个确定路径预检，仅读取现有资源，不重新切图或重建状态机。优先修改当前已加载场景，未加载时临时 Additive 打开；保存前备份当前内存场景，保护所有原 AI、碰撞、巡逻、玩家、NPC和地图组件。独立请求 `.Level02ShadowAnimation.request.json` 避免被其他旧安装入口提前处理。

```mermaid
classDiagram
Level02ShadowAnimationSetup ..> FourDirectionAnimator : 绑定原刚体根与Body动画
Level02ShadowAnimationSetup ..> ShadowMosaicBandsSetup : 复用原条带接线
FourDirectionAnimator --> Rigidbody2D : 读取实际位移
FourDirectionAnimator --> Animator : 四向Idle与Walk
ShadowMosaicBands --> Animator : 读取原循环相位
ShadowMosaicBands --> SpriteRenderer : 跟随Body帧与显隐
VisionLink --> SpriteRenderer : 原视觉显隐
EnemyBrain --> ActorMotor2D : 原追逐与巡逻
```

本次没有新增运行时职责。隔离 Unity 编译与真实 Play 检查通过：11个原敌人接线和尺寸、8个Trap速度0、3个巡逻原配置、玩家遮挡关闭、4NPC保留、真实视觉隐藏与恢复、闭眼物理继续运动、四向Walk/Idle八帧以及暂停。已人工查看相机实景近景。正式编辑器已备份当前内存场景并保存11个黑影，836个原组件的保护检查通过；实际报告为 `LiveInstallResult.json`，独立场景持久化检查为 `PersistedSceneAudit.json`，均位于工作区 `output/第二关黑影补接_20261012`。本次未执行完整解谜通关或独立构建。
