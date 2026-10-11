# 正式第一关：阳光庭院

正式场景是 `Assets/Scenes/PerceptionWatcher.unity`。在 Unity 菜单选择 **Perception → 庭院第一关 → 打开正式关卡**，打开后按 Play 进入原关卡流程。原主角、开场、感官解锁、敌人、拾取、压力板、门和出口接线继续使用。`SunlitCourtyardLevel01.unity` 是旧美术展示场景，不是正式试玩入口。

正式开场仍受感官状态控制。庭院美术已登记到原 `WorldVisualGroup`，视觉未解锁或关闭时会随原规则隐藏；先按原流程取得并开启视觉再观察地图。

## 修改地图

“正式第一关”窗口提供三种画笔：

- **画地砖 · 完整 4×4**：修改 `01 Garden Floor`，一次选取 `FloorSimple` 的完整图案。
- **画草地 · 完整 4×4**：修改 `00 Garden Grass`，一次选取 `GrassCalm` 的完整图案。
- **画树墙 · 同步原碰撞**：直接修改原 `World/Room Grid/Walls`。墙的原碰撞、遮挡与机关仍在此层。

修改后按 **Ctrl+S**，或点 **保存并更新树墙**。保存会委托 `SunlitCourtyardHedgeStyle.Rebuild` 从原 `Walls` 用新灌木的边角、中央及窄墙 Tile 重拼树冠，只沿下方暴露边生成连续窄暗下沿，不会重铺已经画好的地砖、草地。不要手画派生的 `02 Thin Hedge Shade` 和 `03 Hedge Top`，它们会在保存时更新。

## 层级与遮挡

新增美术位于原 `World/Room Grid/Sunlit Courtyard Level 01` 下，共四个 Tilemap，不带额外 Collider。草地、地砖沿用原 Grid；树冠、阴影两个原实例移到子 Grid `02 Shrub Wall Tiles` 下，沿用 0.25 世界单位视觉格，原 Renderer 引用保持：

| Tilemap | 排序 | 用途 |
| --- | ---: | --- |
| `00 Garden Grass` | -1 | 草地底色，直接编辑 |
| `01 Garden Floor` | 0 | 地砖，直接编辑 |
| `02 Thin Hedge Shade` | 2 | 只铺下方没有墙的底边，用连续暗色短条，墙格底下露出 0.04 世界单位 |
| `03 Hedge Top` | 3 | 从原 Walls 派生，用新灌木边角拼接树冠，覆盖阴影主体 |

树冠使用新灌木的原图颜色与叶缘，底部只露出窄暗下沿。原 `Walls` 当前 2647 格，每格对应一块树冠 Tile；阴影只生成在向下暴露的边缘。正式墙体的碰撞仍由原 `Walls` 管理；树顶和阴影只负责显示，不应另加碰撞组件。庭院内部没有水格；两处水池位于树墙外草地，只作造景，继续复用原水 Tilemap 引用。

## 瓦片与材质

地砖、草地继续使用普通 `CourtyardUnlit`（URP 2D Sprite-Unlit）和原图颜色，材质不变。正式树冠与暗下沿改用 `Shrubs/Materials/ShrubUnlit.mat`，直接显示新灌木切片；旧 `CourtyardHedge.shader`、`HedgeCanopy.mat` 和 `HedgeUnderside.mat` 保留，但正式树冠不再使用。

新灌木五张 PNG 只改名称，没有修改像素。正式树冠用 `Shrub_Full.png` 的四角、四边、中央和七种窄墙切片，共 16 种 Tile，按邻格自动选择，凹角保留实心中央。下沿使用第 17 个地图 Tile `Shrub_ShadeContinuous`，取原图中央 64×64 纯色切片，Tilemap 色为 `(0.45, 0.55, 0.35, 1)`。每条高 0.12 世界单位，上端藏在树冠下、墙格底下露出 **0.04**；相邻条重叠 0.002，端点缩进 0.025。阴影 Tilemap 的 Y 位置为 0，短条位置由每格 transform 设置。

原 Grid 与灌木视觉 Grid 每格均为 **0.25 世界单位**。`FloorSimple`、`GrassCalm` 完整图案为 **4×4 格 = 1×1 世界单位**；`Hedge` 和其余旧瓦片的资源切片仍为 **2×2 格 = 0.5×0.5 世界单位**。新灌木 Sprite 保持 PPU 2560，普通边角使用 640×640 切片和 transform 1；中央取 256×256 纯亮绿色区域并放大 2.5 倍，窄墙切片按宽高缩放以适配一格，原四角画板尺度保留。`GrassCalm.png` 是原 `GrassDark.png` 的字节副本，通过扩大完整图案减小重复密度，没有改图像像素。

地砖、草地和原墙体编辑使用 **Sunlit Courtyard Simplified** 画板；基础资源包含 13 张 PNG、76 个 Tile、2 个画板。新 `Shrubs` 目录另有 5 张 PNG、4 个普通角 Tile、17 个地图 Tile 和 1 个四角画板。只有旧 Hedge 的 4 个 Tile 使用 Grid ColliderType，其余均为 None。在正式场景，Hedge 画到原 `Walls`，由该层现有碰撞组件生效，保存时自动生成新灌木外观。

## 维护接线

`SunlitCourtyardAssets` 负责旧素材、画板；`SunlitShrubAssets` 负责新灌木切片、普通/地图 Tile、材质和独立画板，导入本身不修改关卡。`SunlitPlayableLevel01` 负责正式场景美术接入、编辑入口，并在保存时调用 `SunlitCourtyardHedgeStyle.Rebuild`。后者读取原 Walls 占格，按邻接从 16 种树冠 Tile 中为每格选择一块，并只沿向下暴露边拼连续暗色短条；不修改原 Walls 或玩法组件，也不再使用颜色通道编码邻接数据。`SunlitPlayableValidation` 比较接入前后玩法签名，并在临时 Play 中验证真实拾取、视觉切换、压力板开门及出口流程；具体通过结果以本次验收报告为准。

素材 ZIP 包含 `Assets/Art/SunlitCourtyard`、对应 `.meta`、材质和素材使用说明；不包含正式场景、编辑器工具或玩法代码。灌木 Tile 可用普通 Sprite-Unlit 材质直接显示，按原墙体自动选择边角仍需要本工程的 `SunlitCourtyardHedgeStyle.Rebuild`；单独导入 ZIP 不会自动获得保存重建、菜单或完整关卡。

正式第一关已移除小黄鸭、救生圈和鱼，庭院内部没有水格，保留连续地砖；两处小水池只在树墙外草地造景，合计 167 格。`Perception.Editor.SunlitCourtyardExteriorPonds`（`Assets/Editor`）负责清理 `07 Duck - Decoration`、`06 Ring - Decoration`、`08 Fish - Decoration` 三个装饰 GameObject 及其附属组件，并从原 `WorldVisualGroup` 移除对应 Renderer 引用。它在原水 Tilemap 上重排外部水格，保留该 Tilemap 实例和 `PlayerWaterSplash` 引用；原墙体、地面布局、主角、感官、敌人、拾取、压力板、门及出口接线继续保留，正式关卡沿用完整玩法流程。绿篱重拼只改变顶部与下沿的表现，原碰撞占格、地砖草地、水景与完整功能保持。
