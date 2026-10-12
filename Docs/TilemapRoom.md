# 瓦片地图与庭院素材

游戏场景为 `Assets/Scenes/GameScenes.unity`，正常从 `Start Scene` 进入。新游戏播放开场，继续游戏跳过开场；不要按旧测试场景的说明固定跳过开场。

`World / Room Grid` 下统一使用 `Walls` 承载墙体，`Floor` 承载地面。原 `Walls (1)` 与 `Walls` 的格子没有重叠，合并后共 18,227 格；保留各格的位置、Tile、颜色与变换。开场 Arrival Wall、世界渲染和接触反馈均引用保留的 Walls。原 Wall/Floor 的碰撞类型保持不变，不重画现有关卡。

## 瓦片可以多小

瓦片不必是 1 个世界单位，也不需要统一放大现有对象。当前场景及 Room Palette 的 Grid → Cell Size 都是 `(0.25, 0.25, 1)`，Transform Scale 保持 1。图片导入的 Pixels Per Unit（PPU）要配合格子大小：

**图片世界宽度 = 图片像素宽度 ÷ PPU。**

| 单格图片 | 每格世界大小 | PPU |
| --- | --- | --- |
| 32 × 32 像素 | 0.5 × 0.5 | 64 |
| 16 × 16 像素 | 0.5 × 0.5 | 32 |
| 32 × 32 像素 | 0.25 × 0.25 | 128 |
| 640 × 640 像素（当前庭院单块纹理） | 0.25 × 0.25 | 2560 |

只缩小 Cell Size 不会自动缩小 Sprite，可能导致图片重叠；需要同时匹配 PPU。若改成 0.25，已有相同格数的房间会缩小；要维持房间尺寸，就需要每个方向绘制两倍格数。移动速度、主角大小和接触线长度都是世界单位，不随格子数自动变化。

## 直接绘制

1. 打开 `Window > 2D > Tile Palette`，选择 `Room Palette`。
2. 选中 `Room Grid / Walls`，将其设为 Active Tilemap，用墙体瓦片画墙。
3. 选中 `Room Grid / Floor`，切换 Active Tilemap，用地板瓦片铺地。
4. 移除墙体时用橡皮擦；墙体内部无需再单独添加 BoxCollider2D 或 LineRenderer。修改后保存场景。

资源位于 `Assets/Art/Tiles/PrototypeRoom`。Room Palette 包含原型 Wall/Floor，以及恢复的草地、草地2、地砖、树墙和阴影 Tile；恢复时沿用调色板原有的五个 GUID。庭院原图位于 `Assets/Art/BackGround/瓦片-阳光庭院`，每张按一个完整纹理导入为 Single Sprite，PPU 2560，保留原始图片像素和双线性过滤，不需要缩放 Grid。

新美术 Tile 的 Color 为白色，树墙 Collider Type 为 Grid，草地、草地2、地砖和阴影为 None。原型 **Wall 和 Floor 都保留 Grid**：现有墙体里有 65 格使用原型 Floor，它们仍应阻挡。Floor 地图没有 TilemapCollider2D，因此铺在地面层的原型 Floor 不会阻挡。不要为了名称一致直接更改旧 Floor 的碰撞类型。

现有关卡仍保留原型美术，避免自动替换改变用户绘制的颜色和内容。可以在 Room Palette 选择新素材，树墙画到 Walls，地面纹理画到 Floor；阴影是透明叠加素材，如要盖在已有地面上，应另建装饰 Tilemap 并登记到 WorldVisualGroup，不要覆盖原地面的同一格。

需要自动选择内角、外角和直边素材时，可以后续将美术瓦片换为 Rule Tile；碰撞与接触线系统仍可复用。合并碰撞只能消除碰撞边界内部的拼接线，素材本身画出来的边框仍需要正确的拼接美术。

## 复制房间做新地图

### 庭院美术的尺寸对比版

`Assets/Art/Tiles/CourtyardSizes` 额外提供两套独立图片、Tile 和调色板；不覆盖现有 0.25 版，不改变 GameScenes 的 Grid 或碰撞。

| 目录 / Tile Palette | 单格世界尺寸 | 640 像素原图的 PPU |
| --- | --- | --- |
| `Size0_5 / Courtyard 0.5` | 0.5 × 0.5 | 1280 |
| `Size1 / Courtyard 1` | 1 × 1 | 640 |

这里每张原图作为一个完整图案，不裁切、不缩减像素。每套包含草地2、草地、阴影、地砖、树墙，碰撞类型继承对应的 0.25 版 Tile。不同尺寸的图片使用独立 GUID，因此调整其中一套不会改变其他版本。

双击同目录的 `Courtyard Size Comparison.prefab`，在 Prefab Mode 中看三行对比：从上到下依次为 0.25、0.5、1，五列依次为草地2、草地、阴影、地砖、树墙。这个预览仅有 Grid、Tilemap 和 Renderer，不带碰撞，也未接入游戏感官系统，不要直接留在正式关卡中运行。

实际绘制时，调色板的 Cell Size 不会改变目标场景的 Grid。0.5 和 1 版本应画到对应 Cell Size 的独立 Grid 上；不要直接铺在当前 0.25 的墙图上，否则图片会分别覆盖 2×2 或 4×4 格，树墙的碰撞仍按目标 Grid 的单格生成，造成画面与碰撞不一致。先在预览中选定尺寸，再决定正式关卡的美术分层。

菜单 `Perception > 复制房间（清空瓦片并接线）`。在 Hierarchy 里选中房间根对象（通常是 `World / Room Grid`；选中 `Walls` 或 `Floor` 会自动上移到所属 Grid，避免新瓦片地图与原房间共用格子坐标），执行后：

1. 在原房间同级生成完整副本（Grid、Walls、Floor、Contact Gold 与全部组件），并保留 Layer `VisionBlocker`，注视者的墙体遮挡继续生效；
2. 清空副本里所有 Tilemap 的瓦片，得到空白画布；
3. 把副本的渲染器与接触反馈组件追加到**所有已经引用了原件**的数组字段——当前是 `WorldVisualGroup._renderers`、`VisionPresenter._wallFeedback`、`PlayerRespawn._wallFeedback`。判据是“原件已经被引用”，所以只追加、不替换，`Contact Gold` 也不会被加进渲染组；`LevelFlow._arrivalWall` 这类单对象引用保持不动。

全部操作注册了 Undo，可以 Ctrl+Z 撤销。副本与原房间位置相同并会自动被选中，先拖到新位置（建议移动 0.25 的整数倍）再开始绘制。另有一个 `Perception > 清空选中瓦片` 菜单，可单独清空某个 Tilemap。

仍需手动处理的一项：`Level Flow > Arrival Wall` 是单对象引用。若玩家出生点搬到新房间，需要把它指向新房间的 `Walls`，否则开场自动撞墙会走 6 秒超时分支。

复制只重映射副本**内部**的引用；指向副本之外对象的引用（`WallContactPresenter._probe` → 玩家的探针、`LevelFlow._worldRoot` → World）继续指向原对象，这正是需要的行为。

## 连续边界如何工作

Walls 的 TilemapCollider2D 使用 Composite 合并，Static Rigidbody2D 提供静态物理体。CompositeCollider2D 使用 Outlines，邻格之间的内部边不参与接触线绘制。WallOutline 从合并轮廓截取接触附近的一段，WallContactPresenter 控制淡黄色线条的展开和淡出。线条遇到房间拐角会沿边界转折，独立障碍物不会连到外墙。

墙与地板的 TilemapRenderer 已加入 WorldVisualGroup；关闭视觉只隐藏图像，不关闭碰撞。开场首次撞墙、拾取自动开启视觉以及按 1 切换沿用原流程。

编辑器菜单 `Perception > 从现有房间创建半单位瓦片场景` 是旧版迁移工具，依赖旧 `PerceptionStart.unity`，不用于当前 GameScenes 的维护。正常搭建关卡直接编辑 Tilemap，无需重新生成场景或恢复旧尺度。

## 已完成的验证

2026-10-11：在 Unity 2022.3.62f3 工程副本中完成本次合并与资源导入，脚本编译、场景重载、七种调色板 Tile 的 0.25 单位尺寸、连续边界和金线平滑检查通过。合并前后逐格核对 18,227 格的 Tile、颜色和标志；原 Floor 地图不变。原 Walls (1) 下的 21 个非金线直接子对象迁到 Walls，保留机关、怪物、存档身份和原局部坐标；两墙变换相同，世界布局不变。开场墙已转接，世界渲染列表清理空项和重复项。此次没有进行 Play Mode 视觉试玩或最终平台构建；仍需检查新纹理拼接及实际流程。

在隔离的 Unity 2022.3.62f3 工程中通过脚本编译、旧矩形轮廓与玩家基础检查、瓦片连续直边、内拐角、独立障碍物以及改绘后的几何缓存检查。Play Mode 验证通过真实撞墙交接、局部接触线、拾取开启视觉、关闭世界渲染与线条消退，并查看了三种状态的渲染截图。

`Perception > 复制房间（清空瓦片并接线）` 与 `Perception > 清空选中瓦片` 是后续新增的编辑器工具，**尚未在 Unity 中运行过**（编写环境无法运行 Unity，也未编译）。首次使用时请先保存场景并确认已提交，执行后检查：副本是否拿到空白瓦片、`WorldVisualGroup._renderers` 与两处 `_wallFeedback` 是否各多出副本的对应项、以及关闭视觉后新房间的墙/地板是否一起隐藏。出错可直接 Ctrl+Z 撤销。

自动检查快速推进开场状态，不替代完整人工按键试玩；最终平台构建未验证。
