# 第一关灌木瓦片独立预览（2026-10-12）

`Assets/Scenes/Previews/Level01_BushTilesPreview.unity` 从正式第一关复制生成，仅用于比较用户灌木包与原阳光庭院地砖、草地的搭配。正式场景 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity` 未改动；本次制作前有独立磁盘备份，SHA-256 为 `769EE18292981FB31A3C56CE850E4BDFFEBF033326CCE049A24A2F1E768A7F7D`。

`Assets/Editor/BushLevel01PreviewBuilder.cs` 是编辑器工具，不进入运行时。它依赖现有 `CartoonHedgeTopology` 读取原 `World/Room Grid/Walls` 的八邻接形状，依赖 `SunlitCourtyardAssets` 取得原包 `FloorSimple` 和 `GrassCalm` Tile；用 `Assets/Art/SunlitCourtyard/BushPreview/Textures/Tiles256/Hedge47_###.png` 建立 47 个静态无碰撞 Tile，铺在复制场景的 `03 Hedge Top`。它还复用原 `01b Ground Under Hedge Edges` 补底层、原材质/灯光/排序与 `WorldVisualGroup` 登记，不新增感官、流程或物理组件。编辑器请求只用于生成或截图；场景保存时正式场景专用的 `CartoonCourtyardApply.Rebuild` 不会作用于此预览路径。

原包12张 PNG 已与 `Assets/Art/SunlitCourtyard/Textures` 做逐字节比较，全部相同，不重复导入或更换 GUID。预览场景中原墙体2,647格、地砖4,114格、草地17,888格、墙下补底1,044格占格不变；新树冠2,647格，纯美术层无 Collider。新灌木源包只有静态一帧；该对照版使用静态原包草地，水动画沿用原场景。截图与拼接 QA 位于 `C:/Users/hecai65647/Desktop/5人聚光灯/output/第一关_灌木瓦片对照版_20261012`。这轮验证覆盖 Unity 编译、场景保存、Tile/Sprite 连接、墙角拼接和编辑器相机画面；未对该变体执行完整通关或最终构建。
