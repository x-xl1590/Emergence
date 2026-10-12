# 黑影上下两道马赛克长条

2026-10-12：按用户确认复用最早的紫红碎块马赛克，不使用后来仅有微弱红点的平涂 Unity 版。本轮新增组件已通过编译、隔离 Play Mode 和四方向 RenderTexture 预览。正式场景安装与增量核对记录以本次 output/怪物马赛克长条_20261012/LiveInstallResult.json 和 Validation.json 为准。

## 素材与播放

源素材为工作区 `序列帧动画/马赛克遮挡8帧/独立粒子/mask_8f.png`，说明依据同包 `mosaic_8f.json` 和 `使用说明.txt`。图片为透明 RGBA、1536×512，按 4 列×2 行切成八张 384×256 Sprite，逐行从左向右播放。上排是第 0～3 帧，下排是第 4～7 帧，图集两行不是两个不同部位；组件用同一套八帧分别绘制上、下两道长条。

马赛克以黑色为主，边缘包含紫、红、粉碎块，八帧间边缘形状和点块会变化。建议保持 Point/Nearest 采样、无压缩和 Straight Alpha，保留像素边缘与透明背景，不使用带灰底的预览图作为游戏素材。

原怪物身体动画继续为每步态 0.2 秒、四帧共 0.8 秒。长条读取 Body 上原 Animator 的实际循环相位，每 0.1 秒换一次，共八帧、周期 0.8 秒；行走时按实际身体步态取对应的两张特效，再按当前步态的前后半段选择其中一张；待机时上条使用 `floor(loopPhase × 8)`。下条使用 `(upperFrame + 4) % 8`，错开半个周期。没有另起不受暂停控制的计时器，因此暂停、动画重新进入状态和正常播放时沿用身体 Animator 的相位。

## 挂载与职责

新增 `Perception.AI.ShadowMosaicBands` 挂在已接入黑影动画的 Body 图片对象，持有该 Body 的 SpriteRenderer 和原 Animator，在 Body 下创建或复用两个只含 SpriteRenderer 的表现子节点，分别绘制上条与下条。编辑期接线复用已有怪物，不添加 AI、刚体、碰撞器、伤害或新的感官规则。

```mermaid
classDiagram
ShadowMosaicBands --> Animator : 读取原循环相位
ShadowMosaicBands --> SpriteRenderer : 读取Body实际sprite与显隐
ShadowMosaicBands --> Sprite : 16身体帧与8马赛克帧
ShadowMosaicBands --> UpperRenderer : 上条Sprite与锚点
ShadowMosaicBands --> LowerRenderer : 下条偏移4帧
VisionLink --> SpriteRenderer : 原怪物视觉显隐
FourDirectionAnimator --> Animator : 原四方向Idle与Walk
```

配置包含 16 张身体 Sprite、8 张马赛克 Sprite，以及四方向×四步态的上下锚点。身体索引顺序沿用精灵图：正面 Down、背面 Up、左 Left、右 Right，每方向四帧。通过 Body 当前实际 Sprite 确定方向与步态，以 `direction × 4 + pose` 选择对应锚点，再用 Animator 相位选择特效帧；特效第 0～7 帧对应身体步态 `[0,0,1,1,2,2,3,3]`。锚点随当前身体帧切换，避免角色抬手、侧身或头部起伏时长条留在上一位置；原 Sprite 已烘焙的起伏不再重复叠加。

两条均跟随 Body 的实际可见性，包括 Renderer.enabled、forceRenderingOff 与对象启用状态，并继承其材质、颜色与排序层；相对 Body 在上方排序。组件禁用时隐藏自身两条，重新启用或重复配置时复用原子节点，不堆出重复图层。VisionLink 仍是怪物视觉显隐来源，闭眼后 Body 与两条一起隐藏，怪物原世界模拟继续。

尺寸统一结果仍保留：Body 的整格世界高度为 0.5，与同场景玩家身体世界宽高一致。两条只是 Body 的装饰子层，不缩放或挪动 Body、怪物根节点、玩家、碰撞体与镜头；不因装饰边缘或透明留白重新调整角色尺寸。原 EnemyBrain、DarknessWatcher、ActorMotor2D、接触攻击和重生逻辑保持不变。

范围沿用已接纯黑动画实例（当前旧整合九只、正式第一关八只及数字谜题正式迁移实例一只；以实际安装报告为准）。数字谜题正式迁移实例目前位于 `Assets/Scenes/Game/50_Level05_StarNight.unity`，与旧整合场景保留的实例分别接入表现。本次不创建新怪物、不迁移关卡内容、不把数字谜题黑影的特殊激活规则套到普通 Watcher，也不覆盖其他怪物或预制体资产。

## 验证记录

隔离 Unity 2022.3 已完成真实 Play Mode 检查并输出 SHADOW_MOSAIC_BANDS_PASS：四方向均实际经过全部四个身体姿势及八个条带帧，待机也经过八帧；锚点、下条偏四帧、Body.enabled 与 forceRenderingOff 隐藏/恢复、组件停用/恢复、暂停和重复配置均通过。原根组件、Body 变换、身体 Renderer 与 Animator 的配置前后相同。

Preview/four_directions.png 与 walk_00..07.png 是 Unity 实际 RenderTexture 输出，同时核对黑影像素与紫红像素，排除空白预览。ChecksResult.json 记录实际取样帧。测试使用隔离临时角色，保留正式身体高度 0.5；实际玩家感官、AI 和整关流程继续沿用原系统，本轮只检查条带对身体显隐的响应。正式安装先保存当前内存场景备份，场景范围与实际差异另见安装及核验报告。
