# 第一关独立美术预览

`Assets/Scenes/PoolcoreArtPreview.unity` 是第一关池核美术的独立副本，用于换墙面、阴影和调整视觉层次。预览沿用原来的 0.25 网格与各层位置，使用专属 Tile、纹理、材质和 Mesh 资产，换图只影响这份预览。主场景仍是 `PerceptionWatcher.unity`；预览中的调整不会自动同步回主场景。

## 打开和查看

在 Project 双击 `Assets/Scenes/PoolcoreArtPreview.unity` 单独打开。若原场景有未保存修改，按 Unity 的正常保存提示处理，选择保存可保留刚才的编辑。

也可使用 `Perception > 池核独立预览 > 打开独立场景`，按 Unity 的正常保存提示处理未保存内容。初次自动创建时会保留已加载主场景和未保存标记，并另存一份恢复副本。使用同组菜单的 `查看下庭`、`查看全关` 快速取景；在 Scene 窗口开启 2D，中键拖动、滚轮缩放，选中具体美术层后按 F 聚焦。

直接在 2D Scene 查看和编辑即可，无需进入 Play Mode。预览场景仅包含美术与查看相机。

## 替换两张图

专属图片位于：

- `Assets/Art/PoolcoreArtPreview/Textures/WallFace.png`：墙面。
- `Assets/Art/PoolcoreArtPreview/Textures/WallShadow.png`：阴影。

将美术导出的新图直接覆盖对应 PNG，保留同名 `.meta` 文件。保持原图尺寸和导入设置，返回 Unity 后会自动刷新。

也可选中 `Assets/Art/PoolcoreArtPreview/Tiles/WallFace.asset` 或 `WallShadow.asset`，在 Inspector 的 Sprite 栏换成新的 Sprite。两者均为完整单格瓦片，Tile 的 Color 保持白色；墙面和阴影图层初始颜色也为白色，显示所提供图片本身的颜色。

## 手工绘制

使用 `Perception > 池核独立预览 > 编辑墙面（单格）` 或 `编辑阴影（单格）`，工具会打开专属 `预览_墙面与阴影` 画板、预选单格笔刷并切到对应预览 Tilemap。浅色在左，深色在右。确认 Tile Palette 的 Active Tilemap 是预览内的 `04 Wall Face` 或 `03 Wall Shadow`，再在 Scene 左键绘制。按 Ctrl+S 保存预览场景。地砖和水面分别预选完整 2×2 / 8×8 图案；墙顶与墙面、阴影均用无缝单格。只有地砖保留瓷砖网格，岸边、墙顶、墙面均显示连续色面。

独立预览请使用这一组菜单。原 `Perception > 池核画板` 面向主场景；原“按当前地图拼装瓦片”会重铺主场景美术，日常换图不需要运行它。
