# 四角灌木素材

素材目录：`Assets/Art/SunlitCourtyard/Shrubs`。

| 名称 | 朝向 | 原文件前缀 |
| --- | --- | --- |
| `Shrub_OuterCorner_TopLeft` | 左上外角 | `8AC30649` |
| `Shrub_OuterCorner_TopRight` | 右上外角 | `B510839E` |
| `Shrub_OuterCorner_BottomLeft` | 左下外角 | `B910861F` |
| `Shrub_OuterCorner_BottomRight` | 右下外角 | `A14F7AE9` |
| `Shrub_Full` | 完整灌木 | `E7807FE6` |

五张 PNG 只改文件名，保留原始像素和透明背景。四张独立角图为 640×640，完整图为 1280×1280。独立左上图相对完整图向上偏了 8 像素，所以正式四角 Tile 统一引用完整图的四象限 Sprite；原图仍保留。

Unity 菜单 **Perception → 庭院第一关 → 打开四角灌木画板** 可打开 `Shrub Corners`。画板按左上、右上、左下、右下排为 2×2，可以选单角，也可以框选整组。每角对应当前 Grid 的一格（0.25 世界单位）；2×2 整株为 0.5 世界单位。完整 Sprite 也可单独使用。采用 Point 过滤、无压缩、不生成 mipmap，保留像素边缘。

新灌木已用于正式第一关的树墙。`SunlitCourtyardHedgeStyle.Rebuild` 读取原 `Walls` 的 2647 格，每格放一块树冠 Tile；原墙体、碰撞与通路不变。两个原 Tilemap 实例移到 `Sunlit Courtyard Level 01/02 Shrub Wall Tiles` 下，视觉 Grid 沿用 0.25 世界单位，并保留 `WorldVisualGroup` 的 Renderer 引用。

地图树冠使用 `Tiles/Map` 中的 16 个 Tile：四个外角、四条边、中央，以及七种窄墙端帽、长条与孤格。全部从 `Shrub_Full.png` 裁片并保持 PPU 2560；普通边角为 640×640、transform 为 1，中央取 256×256 纯亮绿色区域并放大 2.5 倍，窄墙切片按宽高适配 0.25 单位墙格。原四角画板 Tile 保留。重建按邻格选择边角与窄墙样式，凹角保留实心中央，避免透明裂缝。

新素材使用普通 `ShrubUnlit`（URP 2D Sprite-Unlit）显示原图色。第 17 个地图 Tile `Shrub_ShadeContinuous` 使用原图中央 64×64 纯色切片染暗，只铺在下方没有墙的格子底边。短条高 0.12 世界单位，上端藏在树冠下，墙格底下只露出 0.04；相邻条重叠 0.002 消除接缝，端点缩进 0.025。阴影 Tilemap 本身不做 Y 偏移。全部新 Tile 为 ColliderType=None。旧绿篱 Shader 和材质保留，但正式树冠不再使用它们。

修改树墙仍用“正式第一关”窗口的 **画树墙 · 同步原碰撞**，编辑原 `Walls` 后按 **Ctrl+S** 自动更新灌木。不要手画派生的 `02 Thin Hedge Shade` / `03 Hedge Top`，它们会在保存时重建；独立装饰可另建 Tilemap，使用四角画板和 `ShrubUnlit`。

`Perception.Editor.SunlitShrubAssets` 是独立的 Editor 导入器，负责纹理设置、完整图切片、四个普通角 Tile、17 个地图 Tile、材质和独立画板；使用预览 Scene 制作画板，导入本身不修改地图。正式实铺与保存重建由 `SunlitCourtyardHedgeStyle` 负责。现有 `SunlitCourtyardAssets` 继续管理旧庭院素材。素材包不包含正式关卡或编辑器菜单脚本。
