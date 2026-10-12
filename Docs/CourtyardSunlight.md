# 第一关 URP 阳光（原光斑方案记录）

当前第一关已改为长条阳光与上层薄雾，原 04 URP Sunlight 组已停用。试玩入口是 Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity；在 90 Top Sun Shafts 调整环境底光、光束和薄雾，详见 [CourtyardSunShafts.md](CourtyardSunShafts.md)。以下保留原光斑方案及 Quiet Lit 的接线说明。

正式场景是 `Assets/Scenes/PerceptionWatcher.unity`。第一关继续使用用户阳光庭院地砖、草地与灌木瓦片，原地图占格、玩家、碰撞、感官、敌人和机关沿用已有接线。原 `02 Thin Hedge Shade` 窄暗条已清空并关闭 Renderer；保存地图仍重建树冠，但检测到阳光组件后不再生成这层人工树影。

## 调整入口

在 Hierarchy 展开：

```text
World / Room Grid / Sunlit Courtyard Level 01 / 04 URP Sunlight
  00 Ambient - Courtyard Bounds
  01 Sun - Lower Courtyard
  02 Sun - Upper Hall
  03 Sun - Entrance
  04 Dappled Sunlight
    Leaf 01-1 … Leaf 06-5
  05 Warm Bloom
```

环境底光是有范围的 Freeform Light2D，三盏暖阳是 Point Light2D，六组共三十片叶形光斑是 Freeform Light2D。选中灯可在 Inspector 改颜色、Intensity、范围和位置。环境/暖阳使用 Multiply 混合，叶形光斑使用 Additive；全部仅作用于当前 Default Sorting Layer。没有新增 Global Light2D，也没有用 ShadowCaster 制造硬树影。

`04 URP Sunlight` 上的 `CourtyardSunlight` 可调光斑移动距离、速度、亮度变化及第一关后处理范围。运行时会按编辑状态初始位置轻微摆动光斑；退出运行模式后，继续编辑灯的原位置。第一关的漂移默认很轻，不改变瓦片、碰撞或地图几何。

`05 Warm Bloom` 引用 `Assets/Art/SunlitCourtyard/Lighting/SunlightVolume.asset`。其中 Bloom 提供暖亮边缘，Color Adjustments 轻调对比与饱和度。主相机启用 HDR 与后处理。若画面太亮，先降低相应灯的 Intensity 或 Bloom Intensity；不要通过改源 PNG 压暗所有关卡。

瓦片材质入口：`Perception > 关卡瓦片 > Shader 与材质管理`。第一关已登记草地、地砖、树冠、原阴影层及外池五个 TilemapRenderer；阴影层为空且 Renderer 关闭，登记不等于重新显示。地砖和草地使用独立 `Perception/Sunlit Courtyard Quiet Lit` 材质，树冠和外池使用官方 `Universal Render Pipeline/2D/Sprite-Lit-Default`。其他关卡和原碰撞 Walls 留在未分组清单，工具不猜测它们的归属。详见 [LevelTilemapStyles.md](LevelTilemapStyles.md)。

`CourtyardQuietLit.shader` 基于项目现有 URP 14 的官方 Sprite-Lit Shader，保留 Light2D 混合、Mask、Normal 和三个渲染 Pass，只将受光之前的纹理 RGB 收敛到统一底色，再保留少量明度细节。透明轮廓、瓦片颜色及光照计算不变，原 PNG 不修改。当前地砖与草地的参数为：

| 图层 | `_BaseColor` RGB | `_DetailStrength` | `_DetailCenter` | `_BaseMix` |
| --- | --- | --- | --- | --- |
| 地砖 | `(0.851, 0.843, 0.745)` | `0.12` | `0.5` | `1` |
| 草地 | `(0.46, 0.58, 0.32)` | `0.04` | `0.24` | `1` |

降低 Texture Contrast 会减少地砖线条与草斑的对比；Surface Color 改底色；Surface Color Mix 为 1 时完全采用收敛后的底色，降到 0 会恢复原图 RGB。通过材质工具点击对应层的材质即可调整。若直接使用面板的“URP 2D Lit”预设，该层会切回官方原图着色；要保留简化效果，选 Quiet Lit Shader 或复制已有 Quiet Lit 材质模板。

## 组件职责和显隐

`Assets/Scripts/World/CourtyardSunlight.cs` 只负责光照呈现：Awake 缓存光斑初始位置/强度；OnEnable 订阅玩家 `SenseController.Changed`；LateUpdate 更新轻微摆动及 Volume 权重；OnDisable 退订、关闭所属灯并复位初始状态。它不修改感官状态、世界时间、移动、生命或碰撞。

视觉关闭时，阳光灯随之关闭，后处理权重归零；瓦片和其他世界渲染继续由原 `WorldVisualGroup` 控制。视觉开启时恢复所属局部灯。后处理仅在主相机位于第一关设定的世界 Bounds 内生效，离开第一关后归零，避免把暖色处理带到后续主题。

局部灯仍按自身几何范围照明，Bounds 只限制后处理，不裁切灯。将来把其他关卡搬到第一关附近或更换 Sorting Layer 时，应相应调整灯范围/目标 Sorting Layer；每关材质工具不会自动替每关生成灯。

`Assets/Editor/SunlitUrpSetup.cs` 负责编辑期接入：备份主场景和未保存状态，创建/复用局部灯与 Volume，登记第一关专用材质，清理旧人工阴影并连接运行时组件。该脚本校验原墙体、地面、刚体和碰撞体未变，再保存正式场景。它不重铺草地/地砖，不修改原图片或关卡规则。

`SunlitCourtyardHedgeStyle.Rebuild(scene)` 保留已有 Renderer 材质，并在重建末尾调用 `LevelTilemapStyleWindow.ReapplyScene(scene)`。因此编辑原 Walls 后保存，树冠形状会更新，已选的 Lit 材质仍会保留。

## 验证边界

检查实际 Game 画面中的下庭、上厅、光斑和闭眼效果；验证视觉开关不显示残留光效，离开第一关后 Volume 权重归零，并复查原拾取、碰撞、压力板/门及出口流程。具体通过结果以本轮 Unity 验收报告为准；Editor 编译和截图不等于目标平台构建验证。
