# 半单位瓦片房间

测试阶段已在此场景启用 `Level Flow > Level Flow > Skip Opening`。按 Play 后跳过开场与自动撞墙，直接进入可移动、未获得视觉的状态；拾取与按 1 切换照常工作。取消该勾选即可恢复完整开场，无需删除或重新接线。

打开 `Assets/Scenes/PerceptionTilemap.unity` 即可运行。它保留原整合场景的开场、镜头、玩家和拾取物配置，墙体转换成 0.5 单位网格；旧 `PerceptionStart.unity` 未修改。墙的位置与厚度会对齐半单位网格，并非完全保持原来任意小数尺寸。

## 瓦片可以多小

瓦片不必是 1 个世界单位，也不需要统一放大现有对象。当前 `World / Room Grid` 的 Grid → Cell Size 是 `(0.5, 0.5, 1)`，Transform Scale 保持 1。图片导入的 Pixels Per Unit（PPU）要配合格子大小：

**图片世界宽度 = 图片像素宽度 ÷ PPU。**

| 单格图片 | 每格世界大小 | PPU |
| --- | --- | --- |
| 32 × 32 像素 | 0.5 × 0.5 | 64 |
| 16 × 16 像素 | 0.5 × 0.5 | 32 |
| 32 × 32 像素 | 0.25 × 0.25 | 128 |

只缩小 Cell Size 不会自动缩小 Sprite，可能导致图片重叠；需要同时匹配 PPU。若改成 0.25，已有相同格数的房间会缩小；要维持房间尺寸，就需要每个方向绘制两倍格数。移动速度、主角大小和接触线长度都是世界单位，不随格子数自动变化。

## 直接绘制

1. 打开 `Window > 2D > Tile Palette`，选择 `Room Palette`。
2. 选中 `Room Grid / Walls`，将其设为 Active Tilemap，用墙体瓦片画墙。
3. 选中 `Room Grid / Floor`，切换 Active Tilemap，用地板瓦片铺地。
4. 移除墙体时用橡皮擦；墙体内部无需再单独添加 BoxCollider2D 或 LineRenderer。修改后保存场景。

资源位于 `Assets/Art/Tiles/PrototypeRoom`。调色板内左侧是 Wall，右侧是 Floor；目前使用纯色占位图片。替换美术时选中 Wall/Floor 的 Tile 资产，在 Sprite 字段指定切好的素材，并设置正确 PPU；当前 Tile 的 Color 会继续给素材染色，需要原色时改为白色。Wall 的 Collider Type 保持 Grid，Floor 保持 None。

需要自动选择内角、外角和直边素材时，可以后续将美术瓦片换为 Rule Tile；碰撞与接触线系统仍可复用。合并碰撞只能消除碰撞边界内部的拼接线，素材本身画出来的边框仍需要正确的拼接美术。

## 复制房间做新地图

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

编辑器菜单 `Perception > 从现有房间创建半单位瓦片场景` 可以从已保存的 `PerceptionStart.unity` 再生成一份新场景和对应资源，同名时创建新名字。它用于当前轴对齐矩形墙的迁移；旋转墙会按外包矩形栅格化。正常搭建关卡直接编辑 Tilemap，无需重复生成。

## 已完成的验证

在隔离的 Unity 2022.3.62f3 工程中通过脚本编译、旧矩形轮廓与玩家基础检查、瓦片连续直边、内拐角、独立障碍物以及改绘后的几何缓存检查。Play Mode 验证通过真实撞墙交接、局部接触线、拾取开启视觉、关闭世界渲染与线条消退，并查看了三种状态的渲染截图。

`Perception > 复制房间（清空瓦片并接线）` 与 `Perception > 清空选中瓦片` 是后续新增的编辑器工具，**尚未在 Unity 中运行过**（编写环境无法运行 Unity，也未编译）。首次使用时请先保存场景并确认已提交，执行后检查：副本是否拿到空白瓦片、`WorldVisualGroup._renderers` 与两处 `_wallFeedback` 是否各多出副本的对应项、以及关闭视觉后新房间的墙/地板是否一起隐藏。出错可直接 Ctrl+Z 撤销。

自动检查快速推进开场状态，不替代完整人工按键试玩；最终平台构建未验证。
