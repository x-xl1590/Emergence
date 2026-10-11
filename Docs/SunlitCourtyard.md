# 阳光庭院：简化地砖与树墙分面

原工程中的地图仍为 `Assets/Scenes/SunlitCourtyardLevel01.unity`。打开 **Perception → 阳光庭院 → 打开第一关地图**，在独立 Scene 编辑；素材集中在 `Assets/Art/SunlitCourtyard`。

新版以简化地砖铺通路，降低草地和树墙的纹理对比，给画面留下更多整块表面。两层草地保留原布局，但共用同一材质，淡化原先明显的深浅宽环。树墙保持浅顶与深色侧影的二分关系。原 PNG 没有改写，简化显示由新增地砖和材质完成。

## 画地图与保存

使用 **Sunlit Courtyard Simplified** 画板。工具窗口的“画简化地砖”会选完整 4×4 地砖，“画树墙”选 2×2 树墙，“画草地边缘”选 2×2 草地，并切到对应 Tilemap。

| 图案 | 框选大小 | 完整图案尺寸 | Sprite PPU |
| --- | --- | --- | --- |
| `FloorSimple` 简化地砖 | 4×4 格 | 1×1 世界单位 | 640 |
| 树墙、树影、两色草地、旧地砖、六种石砖 | 2×2 格 | 0.5×0.5 世界单位 | 1280 |

Grid 每格仍为 **0.25×0.25 世界单位**。六种石砖放在简化画板第二排作为备选，没有大面积铺进地图。原 **Sunlit Courtyard** 画板继续保留原布局；全部资源共 **12 张 PNG、60 个 Tile、2 个 Palette**。

树墙在 `04 Walls - Collision` 绘制。树墙四个 Tile 自带 Grid Collider，这一层接了 Static `Rigidbody2D`、`TilemapCollider2D` 和 `CompositeCollider2D`，绘制和擦除会同时更新实体边界。

按 **Ctrl+S** 或“保存地图并更新树影”保存。`03 Hedge Shadow` 从当前树墙重算，采用硬边、不透明的深色侧影，局部偏移为 **X +0.04、Y -0.12**。不要直接画派生树影，保存时会覆盖；保存不会重新铺掉手工编辑的地面和草地。

## 调整纹理强度与颜色

在 Project 的 `Assets/Art/SunlitCourtyard/Materials` 选择材质，修改 Inspector：

- **Texture Contrast**：调纹理明暗强度；越小越接近整块表面色，0 时只保留原图透明轮廓。
- **Surface Color**：调表面颜色。保持 Alpha 为 1，可维持树墙侧影的不透明效果。

这些材质使用 `Shaders/CourtyardQuiet.shader`，Shader 名称为 **Perception/Sunlit Courtyard Quiet**。修改某个材质会影响使用它的图层，不必重绘 PNG。画板仍显示原图裁片，地图里的简化颜色以 Tilemap Renderer 所用材质为准。

| Tilemap | 材质 |
| --- | --- |
| `02 Ground - Pattern Tiles` | `FloorQuiet.mat` |
| `00 Grass - Background` 与 `01 Grass - Courtyard Border` | 共用 `GrassQuiet.mat` |
| `04 Walls - Collision` | `HedgeTopQuiet.mat` |
| `03 Hedge Shadow` | `HedgeShadeQuiet.mat` |

## 走动预览与规划点位

按 **Play** 后点击 Game 窗口：**WASD / 方向键**移动，**滚轮**缩放，**R**回本次起点。预览玩家保留墙体碰撞与跟随镜头，没有 HUD，也不初始化感官、生命和开场流程。停止 Play 后再编辑并保存。

8 个敌人、视觉拾取点、压力机关和出口仍是可以移动的视觉规划图标，尚未接成完整玩法。它们与预览玩家的位置沿用现有地图。

## 素材 ZIP 导入其他项目

ZIP 只提供素材，包含 `Assets/Art/SunlitCourtyard` 及 `.meta`：原图与切片、60 个 Tile、2 个 Palette、普通与简化材质、**CourtyardQuiet.shader**、布局数据与规划图标网格。它不包含地图 Scene、Editor 工具或运行时 C# 脚本，也不会替换目标工程原主 Scene。

在 **Unity 2022.3、URP 14 的 2D Renderer** 项目中，保留 2D Tilemap Editor 与 2D Sprite 相关包，将 ZIP 内同路径素材连同所有 `.meta` 复制到项目。文件夹同级的 `Assets/Art/SunlitCourtyard.meta` 也应保留；已有同名目录先备份再合并。

目标地图使用 0.25 Grid，在 Tile Palette 选择 **Sunlit Courtyard Simplified**。给不同 Tilemap 按上表分别指定材质，两草层共用 `GrassQuiet`，才能获得新版的颜色与纹理强度；只复制 PNG 或统一使用普通材质，不会得到相同显示。

其他项目需要树墙碰撞时，给树墙 Tilemap 配 Static `Rigidbody2D`、`TilemapCollider2D`、`CompositeCollider2D`，打开 **Used By Composite**。素材 ZIP 没有保存时重算树影或预览玩家的代码；这些自动编辑与试玩功能由原工程提供。
