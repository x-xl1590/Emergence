# 雨关钢管装饰

## 已接入的位置

`Assets/Scenes/GameScenes.unity` → `World / Integrated Presentation / 50_Level05_StarNight / Rain Pipes 雨关钢管装饰`。

这里是当前工程中实际带下雨、双箱压板和雨雪切换的地图，层级仍叫 L05。L04 浅色庭园与独立第五关原型未改。只添加装饰，没有重刷地面、墙体、弹幕或改机关。

共 22 束钢管，分北墙西侧、北墙东侧、南墙西侧、南墙东侧、左侧储藏室和终端室墙边六组。每束钢管有一个低透明接地阴影。用旋转、镜像、0.75～1.35 倍缩放打破重复；终端、压板、箱子、拾取物与大厅中央通道保持清楚。

钢管没有 Collider、Rigidbody、交互或挡弹功能。玩家与弹幕可以穿过，表现层级低于墙体、机关、人物和弹幕。44 个 SpriteRenderer 已加入原 World / WorldVisualGroup 的 Renderers 列表，关闭视觉时连同阴影一起隐藏。

## 素材与预制体

资源：`Assets/Art/RainPipes20261017/`。

- `SteelPipeBundle.png` 是用户原图的原始字节，透明背景与手绘线条保留。
- Sprite 切片使用左下角坐标 `(690,125)`、大小 `640×840`，排除大块透明留白和左侧小杂点。原图片没有裁写或重画。
- PPU 512、中心 Pivot、Full Rect、Bilinear、无 Mipmap、Clamp，显式 Texture2D。纹理不压缩以保留管口与线条；桌面导入约 8 MiB，只共享一张原图。
- `Prefabs/` 有四种单束外观，及完整 `RainMapDecorationLayout.prefab`。主场景中的装饰保留为可直接编辑的普通层级。

在场景拖动每束钢管的父物体即可同时移动原画和阴影；只旋转 Z，缩放建议保持 X/Y 的绝对值相等。不要挪动 Artwork Grid 或原碰撞画布。

从 Project 新拖预制体或复制实例后，要把新增的两个 SpriteRenderer（Steel Pipes、Contact Shadow）补入原 WorldVisualGroup 的 Renderers 列表。预制体不创建第二套感官状态，不自动搜索全场景。

## 三款变色 Shader、四种配色

| Shader | 材质 | 效果 |
| --- | --- | --- |
| `Perception/Rain Pipes/SteelPalette` | ColdSteel 冷灰钢 | 按原图明暗映射冷灰金属，保留管口、黑线与高光 |
| `Perception/Rain Pipes/OxidizedMetal` | TealPatina 青绿旧漆 | 局部坐标的大块旧漆斑，跟随旋转和缩放 |
| 同上 | RustCopper 锈铜 | 少量暖锈色与冷地面形成层次 |
| `Perception/Rain Pipes/RainSheen` | WetIndigo 雨湿蓝紫 | 仅在原高光上缓慢变化的湿润反光 |

三个 Shader 共用 `Shaders/RainPipeSurface.hlsl`，避免 Sprite 透明度、调色规则分叉。使用 URP 14 的 Universal2D Pass，保留 alpha 与 SpriteRenderer.color。支持镜像、透明混合和已有世界显隐。不创建光源、不改变地形材质。

Inspector 的 Shadow/Mid/Highlight 控制原画暗部、中间调和高光；Accent 控制锈色或湿润色；Accent Strength 控制强度；Pattern Scale 调旧漆斑块大小；Sheen Speed 调反光变化速度（0 为静止）。Preview Time 默认 -1 使用 Unity 游戏时间，只用于制作截图时指定固定时刻，不要把非负预览值留在需要动画的材质上。

没有新增运行时 C# 类。静态 SpriteRenderer 交给原 WorldVisualGroup；颜色变化由 GPU 材质负责。制作与验证工具只留在任务输出及隔离工程，没有装进正式项目。

## 验证范围

Unity 2022.3.62f3 / URP 14 隔离副本验证：三种 Shader 编译与实际渲染、22 束位置位于原地面、装饰包围盒避开机关与箱子出生点、未增加任何碰撞、44 个渲染器随视觉开关统一隐藏/恢复、整体与局部截图。正式场景通过局部 YAML 接入，只改变美术父节点的子列表与 WorldVisualGroup 的渲染列表，原对象和玩法组件保持原内容。

没有进行 Android/iOS 真机构建或完整通关验收。
