# 第一关卡通庭院素材接入

正式第一关为 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`；`Assets/Scenes/PerceptionWatcher.unity` 保留为只读迁移参考。新素材单独保存在 `Assets/Art/SunlitCourtyard/Cartoon20261012`，旧庭院图片、材质、画板与关卡碰撞保持原位置。

## 新增类与职责

| 类 | 位置 | 职责与依赖 |
| --- | --- | --- |
| `CartoonCourtyardAssets` | `Assets/Editor` | 机械切分生成图片，导入256像素 Sprite、备用 URP 2D Unlit 材质、Tile 和独立画板。不会重新绘制图片像素。 |
| `CartoonCourtyardApply` | `Assets/Editor` | 备份、替换地面/树墙表现、在不可通行的外侧草地摆无碰撞道具、注册 `WorldVisualGroup`、核对原玩法签名、截图与导出素材包。 |
| `CartoonCourtyardMechanismVisual` | `Assets/Scripts/World` | 只读第一关原 `PressurePlate`、`Door`、`SensePickup`，在 `LateUpdate` 切换机关图片并遵循视觉显隐。逻辑组件与碰撞不变。 |
| `CartoonAnimatedTile` | `Assets/Scripts/World` | 原生 Tile 动画数据，四帧、每秒四帧、统一零起始偏移；草、叶和水由 Tilemap 动画系统播放，不新增逐对象 Update。 |
| `CartoonLevel01Migration` | `Assets/Editor` | 备份来源磁盘与当前编辑状态，只在已确认的第一关空骨架上迁移；删除后四关和旧开场，核对原占格、角色尺度与机关坐标，安装原 SceneFlow/SceneExit。 |
| `CourtyardLevelBootstrap` | `Assets/Scripts/World` | 第一关 Start 接管原 World、PlayerController 和 PlayerCameraFollow；感官/生命移交仍归 SceneFlowController。 |
| `CartoonLevel01Validation` | `Assets/Editor` | 独立第一关玩法签名、真实拾取/视觉/压板与门测试、出口路由断言，以及临时开启视觉预览。 |

分开资源导入、场景编辑和运行时表现，避免让绘图工具承载游戏规则。角色由独立 `CourtyardCharacterInstaller` 校验并复用工程已有 FourDirectionAnimator、PlayerOutlined.controller 与16帧，保持主角 Transform、Animator、刚体与 Collider 不变。

兼容同日新增的URP阳光与分关材质管理：接入和后续保存保留已有Tilemap材质，只有未指定材质时才补默认CartoonUnlit；树墙重建后调用`LevelTilemapStyleWindow.ReapplyScene`。存在`CourtyardSunlight`时不恢复旧窄下沿阴影，保留灯、Volume、材质注册器与全部参数。截图相机复制原URP相机附加配置，避免绕过现有渲染设置。

## 场景接线与保存

原 `World/Room Grid/Walls` 继续管理墙体碰撞与遮挡。原庭院的草地、地面、树冠、下沿 Tilemap 实例和 Renderer 引用保留；新道具及机关图片位于 `World/Room Grid/Sunlit Courtyard Level 01/Cartoon 20261012 Active`。新增美术组件均没有 Collider。

地面仍是 0.25 格。全部交付 PNG 都是 256×256；地砖和草地整幅图案先机械切成 4×4 再把每片重采样到256，每片在地图里占 0.25 格，完整图案仍占 1×1 世界单位。树墙用 16 种邻接切片匹配原 2647 格；新工具仅监听独立第一关的 Ctrl+S 保存，从原 Walls 重新派生视觉墙，不改原占格；不修改旧 SunlitCourtyardHedgeStyle 或旧 SunlitPlayableValidation。草、树墙和水面分别使用四帧动画；四个帧图均为平涂图片，动画速度统一4fps，没有随机起始偏移。原外部水面 Tilemap 实例和167个占格保留，以免改变踩水引用。

原机关渲染器不修改序列化字段：运行时纯表现桥在 `LateUpdate` 暂时设置 `forceRenderingOff`，避免原 `Door` 的 enabled 和 `PressurePlate` 的颜色刷新覆盖新外观；禁用桥时恢复进入时的状态。普通新渲染器注册到原 WorldVisualGroup。第一关视觉晶体明确沿用原必要拾取菱形的例外：未收集时无视觉也可见，收集后隐藏，不登记到普通世界隐藏列表。桥在Start只缓存一次原DiamondVisual运行时创建的LineRenderer并隐藏其旧外观，没有扩大到其他拾取。视觉关闭不影响压板/门/拾取逻辑。

## Live 编辑器作业

先复制新脚本和图片到工程；若运行中 Unity 没自动刷新，可在工程根写 `.PoolWaterSplashRequest.json`：

```json
{"action":"reload","outputPath":"绝对输出目录"}
```

现有入口只刷新 AssetDatabase，不修改关卡。编译结束后，第一次迁移保持只打开旧整合来源场景且退出 Play，在工程根写 `.CartoonCourtyardRequest.json`：

```json
{"action":"migrate","outputPath":"绝对输出目录","installCharacter":true}
```

迁移只接受SHA256已确认且7996字节的空第一关骨架；其他修改会中止以保护并发工作。工具先备份来源磁盘、来源当前编辑状态与目标空骨架，复制来源到独立第一关，再移除其它关实体与开场（保留原PlayerRespawn对象及首检查点）。首关出口原Collider改接SceneExit到第二关；不改变Build Settings，也不执行尚未完善第二关的整条流程测试。随后替换表现、比较玩法签名、调用角色安装器，保存并生成全地图、下庭、上庭、人物比例截图。迁移后只打开独立第一关，`action:"apply"` 可重新导入外观；`action:"capture"` 只截图；`action:"export"` 导出新素材文件夹和独立动画Tile类的 `.unitypackage`，此素材包不包括正式关卡/其余玩法代码。

新 `.CartoonLevel01ValidationRequest.json` 支持 `action:"validate-playable"`，可在独立第一关验证拾取、视觉开关、压板门和跨场景出口配置。`action:"play"` 按保存的无视觉初值进入正式试玩；停止 Play 恢复编辑期配置。

给用户直接查看角色与地图时，用同一文件的 `action:"preview-visible"`。它等 CourtyardLevelBootstrap 交还控制后，仅在本次Play中通过SenseController API解锁并开启视觉，再聚焦Game窗口；WASD、碰撞、怪物、机关和动画仍走原正式逻辑。工具不改变保存的初始感官字段，并验证磁盘场景Hash一致后写 `Preview_READY.txt`；停止Play恢复第一关正式无视觉初值。

`.CartoonCourtyardRequest.json` 的 `action:"validate-animation"` 在临时Play中逐项确认草、叶、水Tile均引用四张不同的256Sprite，并读取三个Tilemap真实推进的帧索引，拍摄A/B两时刻后退出Play、检查正式场景磁盘Hash不变。原玩法验证还单独断言“收集前新晶体可见”“收集后晶体隐藏”，只将桥显式引用的这一个必要标记从普通世界显隐断言中排除。

## 256像素图片输入

`Textures/Tiles256` 下的每张图片必须严格256×256，导入器逐张检查尺寸。地图瓦片PPU1024、单格0.25世界单位；道具PPU256，由场景表现尺寸确定缩放。

- `Ground_Floor_A_x_y.png` / `Ground_Floor_B_x_y.png`，x/y为0到3，y=0是图案下方。
- `Grass_frame_x_y.png`，frame为0到3，x/y为0到3。
- `Water_frame_x_y.png`，frame为0到3、x/y为0到3；完整水波图案占1世界单位。
- `Hedge_frame_key.png`，frame为0到3，key为四外角、四边、中心和七种窄墙共16种。
- `Prop_key.png`，key为GateClosed、GateOpen、PlateIdle、PlatePressed、Bench、FlowerPlanter、Cypress、Lantern、WhiteFlowers、GrassClumps、VisionCrystal、SteppingStone。

Sources里保留各256原始帧以便换图维护；它们只做输入，不以高分辨率概念图冒充地图Tile。

新增资源带独立 GUID，原资源 `.meta` 不重建。接入脚本不升级 Unity、不更改项目设置、不新增依赖。

迁移异常时只回滚本次独立第一关目标至空骨架备份，保存失败编辑现场；旧整合来源文件不写回。若前置依赖预检失败，目标尚未修改。需重新打开来源后再次提交 migrate。暂停菜单的重试、返回标题、开始事件遵守既有用户范围，仍保持原待绑定状态。

音频骨架兼容：额外接受已逐项核对的18769字节骨架（SHA256 EBACF47697CFA39F310E9A8E9CBDB69C0341C0D6EB85F901EBC3D7F6C06F125B），同时确认没有Tilemap且LevelContent为空。`CartoonLevel01AudioPreservation`（Editor）在临时PreviewScene保存目标Audio Manager整棵，迁移目标通过Additive打开并显式关闭来源，避免临时树受Single打开影响。目标单关曲目与来源五关曲目不等价，以目标配置为准；全树的资源GUID/内部路径序列化签名前后匹配后才补原来为空的玩家引用。源UI对manager的引用按同层级同组件转接；不保留已删除旧LevelFlow/Opening的音频引用。该类独立用于编辑期跨场景保留，不进入运行时。


## 2026-10-12 原素材重绘 v2 与墙角修正

本轮按用户原有六种方砖、两种菱形地砖、草地、树墙直接重绘。交付 PNG 单张 256×256；草地、树叶及沿用水面保持四帧，Unity 为 4fps。正式场景为 Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity，原玩家尺度、感官、音频、阳光参数和碰撞保留。

新增编辑器纯计算类 CartoonHedgeTopology（Assets/Editor）读取八邻接，规范化为47种墙形；CartoonCourtyardAssets 校验188张绿篱帧后创建动画Tile；CartoonCourtyardApply 只按原2647墙格选择外观。原规则遗漏的57格、59个内凹象限得到明确的角块选择。六种 OriginalBrick_01～06 已加入现有画板。旧版16种资源保留供回退，部分新资源缺失会在清空地图前报错。

新美术层 01b Ground Under Hedge Edges 不含 Collider。仅为周围8格都属于墙或原地砖、且至少邻一格地砖的1044个内部墙格补底，避免透明叶缘露出直角草地格；10个朝向外部草地/空区的混合格不补。原 Floor 4114格、Grass 17888格和原 Walls 均不改。补底沿用Floor网格、材质、排序，登记 WorldVisualGroup，关闭视觉时一起隐藏。

Level Flow/respawn 仅关闭其纯调试 SpriteRenderer.enabled，保留GO、子检查点、重生和音频引用；该单项变化单独记录，并临时恢复后与原完整签名比较，不放宽验证器。原 Walls Renderer 已关闭，不禁用草地或碰撞对象。

接线：CartoonCourtyardApply → CartoonHedgeTopology（选图）；CartoonCourtyardAssets → CartoonAnimatedTile（四帧）；补底 TilemapRenderer → 原 Floor 材质与 WorldVisualGroup。没有新增运行时感官或流程组件。

素材包、采用的 image_gen 提示词、角块检查和Unity现场截图位于桌面5人聚光灯/output/第一关_原素材重绘_v2_20261012。Unity编辑态截图与Play实际光照可能不同，以“运行态”截图核对画面。纹理仍保留原树墙的对称重复特点；未声称完成独立构建或全流程通关验证。
