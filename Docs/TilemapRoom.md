# 瓦片地图与庭院素材

游戏场景为 `Assets/Scenes/GameScenes.unity`，正常从 `Start Scene` 进入。新游戏播放开场，继续游戏跳过开场；不要按旧测试场景的说明固定跳过开场。

2026-10-12：瓦片画布由 30 张整理为 15 张，名称按「关卡编号_用途」区分。`World / Room Grid / ALL_碰撞墙_全关卡` 是原 Walls 对象，只改名，继续承载所有关卡的合并碰撞、视觉遮挡和撞墙金线；开场引用保持原对象。旧灰盒 Floor 已移除，当前外观来自 `World / Integrated Presentation` 下的五区美术。

2026-10-16 加载优化：经确认清理该碰撞画布中 399,540 块 `Level03_Ground_CompactedSnow`。这些格子的 Collider Type 为 None，画布 Renderer 原本关闭，不参与画面或碰撞；18,504 块其余瓦片保留。保留同一 Tilemap、静态刚体、合并碰撞器与金线引用；清理前后的合并轮廓均为 89 条路径、974 个顶点，全部边界指纹一致。GameScenes 从 172,723,839 字节降至 66,551,739 字节。不要再向碰撞专用画布填充无碰撞地面；外观使用各关美术画布。

清理备份位于 `Logs/StartupLoading/GameScenes.before-tile-cleanup.unity`，报告为同目录 `collision-cleanup.txt`，两者不提交 Git。`Assets/Tests/Editor/CollisionTileCleanup.cs` 仅为本次编辑器清理工具，使用 Unity Tilemap API，执行前检查目标与数量、备份，执行后检查轮廓与剩余格子；不挂场景、不在游戏运行时扫描地图。

## 当前画布索引

| 区域 | Active Tilemap 名称 | 所在美术分组 |
| --- | --- | --- |
| 全关卡 | `ALL_碰撞墙_全关卡` | World / Room Grid |
| 第一关 | `L01_地面`、`L01_草地`、`L01_树冠`、`L01_水面`、`L01_补充地面` | 10_Level01_SunlitCourtyard |
| 第二关 | `L02_雪地`、`L02_道路`、`L02_雪地边缘`、`L02_树篱外观`、`L02_补充地面` | 20_Level02_Snowfield |
| 第三关 | `L03_洞穴地面`、`L03_岩壁外观` | 30_Level03_UndergroundRain |
| 第四关 | `L04_浅色地面`、`L04_植被地块` | 40_Level04_Ocean |
| 第五关 | `L05_地面`、`L05_墙体外观` | 50_Level05_StarNight / Artwork Grid |

第一、二关的补充地面仍有可见内容，不能因为原名同为 Floor Artwork 就删除。清理对象是无玩法引用的空画布及关闭 Renderer 的旧美术叶节点，WorldVisualGroup 注册表同步移除了对应 Renderer。没有删除 Project 中的 Tile、图片、材质或源场景。完整清单、核对结果与整理前场景备份在 `Logs/TilemapOrganization/`。

## 第五关外观编辑

2026-10-14：第五关增加两张外观画布，当前共 17 张 Tilemap。路径是 `World / Integrated Presentation / 50_Level05_StarNight / Artwork Grid`，原 Grid 位置、大小及世界布局保持不变。`Level05 Baked Terrain` 中 28 个原地面/墙体 MeshRenderer 已关闭并移出 WorldVisualGroup 的显示列表，保留作迁移来源；`Level05StarDust` 继续显示，不改动星尘装饰。

第五关地面 Tile Anchor 为 `(0.5, 0.5, 0)`，墙体外观为 `(0, 0, 0)`，这是原网格地面与墙体相差半格的对齐方式，不要统一修改。两张画布只带 Tilemap 和 TilemapRenderer，不带碰撞器；开启/关闭视觉仍由原 WorldVisualGroup 控制。机关、怪物、巡逻点、存档身份及全关卡碰撞墙均沿用原对象。不要重新开启旧网格渲染器，否则会重叠显示。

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

已按当前场景实际使用的 Tile 创建 `Assets/Art/Tiles/LevelPalettes`：`L01_庭院`、`L02_雪地`、`L03_洞穴`、`L04_浅色庭园`、`L05_星夜`、`ALL_共用碰撞`。在 Tile Palette 左上角选择，内部按目标画布分组并留空行；各行用途见 [LevelPalettes.md](LevelPalettes.md)。第一至四关复用原 Tile，保留原图片与动画，不改变 Tile 碰撞配置；第五关使用原图集的独立切片副本。

调色板仅决定“用哪块素材”，Active Tilemap 决定“画到哪里”，切换调色板不会自动切换目标画布。改外观使用 L01～L05 调色板及对应外观画布；改阻挡使用 ALL_共用碰撞及 ALL_碰撞墙_全关卡。调色板中的素材不是 Rule Tile，边角仍需自行选择；第二关道路含四块拼图的切片，需拼接使用。

第一关2026-10-20按用户旧参考图恢复草地与树冠：仅将原 `Level01_GrassWorldLit`、`Level01_CanopyWorldLit` 材质恢复为原世界坐标Shader，并修其 UniversalForward/DEBUG_DISPLAY变量名；原18165格草地、3497格树冠及当前用户绘制不回滚。这两层的Tile负责形状/Alpha，原 `Level01_GrassSurface4`、`Level01_CanopySurface4` 世界纹理分别负责连续RGB与4FPS动画，重复尺度均为1.5世界单位；因此Tile Palette缩略图与最终草面/树冠并非逐像素同图。刷边缘继续选对应的 `L01_草地` 或 `L01_树冠` 与原Tile，不要为恢复动画重新生成地图、调整Grid/PPU、覆盖其它材质或铺碰撞层。水面材质保持原样。草地与树冠均已通过原生GPU四帧变化与两轮重复检查；参数与验证范围见 [LevelPalettes.md](LevelPalettes.md)。

1. 打开 `Window > 2D > Tile Palette`。从上表选择目标画布，并确认 Active Tilemap 的名称；不要仅依靠 Hierarchy 的选中状态。
2. 修改道路、地面或墙体图片时选择对应关卡的外观画布。例如第二关道路选 `L02_道路`。可以把 `Assets/Art/Level02SnowGarden/Tiles` 中已有 Tile 资产加入调色板。
3. 修改阻挡范围时选择 `ALL_碰撞墙_全关卡`，使用 `Room Palette` 中有 Grid 碰撞类型的墙瓦片。此层 Renderer 保持关闭，仍参与物理与视觉遮挡。
4. 外观与碰撞不自动同步。新增墙或挖出口，要分别修改该关墙体外观与全关卡碰撞墙。用橡皮擦删除，不要给每格再加 BoxCollider2D 或 LineRenderer；完成后保存场景。

资源位于 `Assets/Art/Tiles/PrototypeRoom`。Room Palette 包含原型 Wall/Floor，以及恢复的草地、草地2、地砖、树墙和阴影 Tile；恢复时沿用调色板原有的五个 GUID。庭院原图位于 `Assets/Art/BackGround/瓦片-阳光庭院`，每张按一个完整纹理导入为 Single Sprite，PPU 2560，保留原始图片像素和双线性过滤，不需要缩放 Grid。

上述原型调色板中的 Tile Color 为白色，树墙 Collider Type 为 Grid，草地、草地2、地砖和阴影为 None。原型 **Wall 和 Floor 都保留 Grid**：碰撞墙里仍有使用原型 Floor 的格子，它们应继续阻挡。美术画布没有 TilemapCollider2D，铺在其中不会产生碰撞。不要为了名称一致直接更改旧 Floor Tile 资产的碰撞类型。

现有关卡已接入独立主题美术，原型调色板主要用于碰撞绘制。阴影等透明叠加素材如需独立层，应创建带关卡编号和用途名称的装饰 Tilemap，并登记到 WorldVisualGroup，不要覆盖原地面的同一格。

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
