# 第一关阳光长光束与薄雾

第一关使用平行长条 Light2D 照亮地砖和人物，上方辅以轻薄空气光束，光带之外保留较暗的环境底光。下列参数已保存并通过独立第一关 Play 验收。

## 当前作用场景

当前试玩入口为正式独立第一关：`Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`。并行迁移已将 World、玩家、庭院地图及本组完整灯光引用带入该场景，降低过曝后的参数也已同步。请打开这份场景查看和调整第一关。

旧整合场景 `Assets/Scenes/PerceptionWatcher.unity` 保留相同调光配置，作为旧版内容与迁移参考。此次照明没有重拼其他关卡；当前第一关的光束外环境适当压暗，其他关卡不调整。

## 层级与渲染顺序

原先零散光斑所在的 `04 URP Sunlight` 组停用，保留在层级中便于回看。新的照明组位于庭院根节点下：

```text
Sunlit Courtyard Level 01
├─ 04 URP Sunlight                    （停用的原光斑组）
└─ 90 Top Sun Shafts                  CourtyardSunShafts
   ├─ 00 Environment Fill            有范围的环境补光 Light2D
   ├─ 10 Long Sun Shafts
   │  ├─ Sun Shaft 01
   │  └─ … Sun Shaft 13              平行长条 Freeform Light2D
   ├─ 20 Upper Air - Above Characters MeshRenderer + 薄雾材质
   └─ 30 Sun Bloom                   Volume
```

13 个光带槽位为固定配置。组件会将长条多边形裁剪到第一关范围，裁剪后没有面积的槽位强度置零；当前默认范围与间距下约有 9 条有效光带，并非让 13 条光同时挤进镜头。单个镜头实际可见的数量随位置变化。

雾层与人物使用同一 Sorting Layer，雾层 Order in Layer 为 **30000**，人物当前为 **12**。因此空气中的光束盖在地图与角色图像之上；Screen Space Overlay HUD 仍位于世界渲染之上。雾层不增加碰撞，也不接收实体阴影。

## 调整入口

在 Hierarchy 选中 **90 Top Sun Shafts**，调整 Inspector 中的 **CourtyardSunShafts**。通常只改此组件，避免单独移动某一盏灯造成雾和照明错位。

| 参数 | 当前初值 | 作用 |
| --- | --- | --- |
| Origin | `(0, 0)` | 整组光带的世界坐标基准；移动它可以平移整组光带。 |
| Direction | `(0.42, -0.9075)` | 光带延伸方向，组件会归一化；当前从左上向右下。 |
| Bounds | `(-15, -25, 15, 24)` | 第一关照明范围，依次为最小 X、最小 Y、最大 X、最大 Y。 |
| Spacing | `5.5` | 相邻光带中心线距离，使用世界单位。 |
| Width | `1.55` | 光带主体全宽，使用世界单位。 |
| Soft Edge | `0.65` | Light2D 外侧衰减距离，同时传给雾层控制边缘柔化。 |
| Ambient Intensity | `0.54` | 暗部底光；调低能增强明暗，但仍需保证通路可读。 |
| Sun Intensity | `0.30` | 长条阳光强度，实际改变 Lit 地砖与人物的受光。 |
| Ambient Color | `(0.88, 0.94, 1)` | 略冷的环境底色。 |
| Sun Color | `(1, 0.95, 0.79)` | 暖色阳光。 |
| Shaft Opacity | `0.05` | 上层空气光带可见度，与真实照明强度分开。 |
| Mist Opacity | `0.005` | 光带之外的薄雾浓度，建议维持很低。 |

本轮降低阳光与雾的叠加强度，保留原光带方向、宽度、间距和暗部底光，目标是长条阳光仍清楚，同时让光带中心的地砖纹理与人物细节可见。需要更明确的长光束时，先调整 `Sun Intensity` 与 `Ambient Intensity` 的差异，再少量增加 `Shaft Opacity`。只增加雾层透明度会遮淡地砖与角色，不能替代真正的受光。

组件在 `OnValidate` 后更新灯的形状与雾层参数，编辑状态可预览。代码也可显式调用 `ApplySettings()`。默认使用正间距且宽度明显小于间距；不要用极端宽度把所有光带连成一整片亮区。

## 实际光照与上层空气感

`00 Environment Fill` 和各条长光带都是 URP **Freeform Light2D**。环境光是有范围的矩形补光，不是照亮整个场景的 Global Light2D。光带使用同一方向，裁剪到 `Bounds` 后才交给 Light2D；此次不使用原先的树影条或 ShadowCaster 制造树墙硬影。

瓦片须使用能接收 Light2D 的材质。人物使用独立的 `PlayerSunlit.mat`，Shader 为 `Universal Render Pipeline/2D/Sprite-Lit-Default`，使人物走入光带时与地砖一起变亮。没有修改人物尺寸、动画或位置来适配灯光。

`CourtyardShaftFog.shader` 只负责空气中能看见的柔边光束和薄雾，不负责替代 Light2D。它使用世界坐标，不随镜头移动贴在屏幕上；不需要噪声贴图，也不是后处理。

光带与雾的共同中心轴为：

```text
direction = normalize(Direction)
across = (-direction.y, direction.x)
第 n 条中心轴 = Origin + across × n × Spacing
沿 direction 延伸
```

雾只在条带内部缓慢改变浓淡，不摇晃中心轴，因此不会与真实受光区域脱节。Shader 在关卡范围内侧柔和退隐，并用圆角与低频扰动减轻矩形边缘；实际 Light2D 另有自身衰减。

`CourtyardShaftFog.mat` 中还可调整 `Beam Color`、`Mist Color`、`Mist Scale`、`Mist Drift`、`Level Edge Fade` 和 `Overall Opacity`。当前 `Beam Color` 为 `(1, 0.94, 0.82)`，不使用大于 1 的超亮通道。方向、原点、间距、宽度、光带和薄雾强度由组件通过 MaterialPropertyBlock 覆盖，应从组件入口调整这些参数。Shader 的边缘柔化值会限制在 0.05～1，Light2D 的 Soft Edge 则是世界距离，两者效果相关但量纲不同。

Bloom 继续使用 `SunlightVolume.asset`，本轮强度为 `0.03`，阈值为 `1.1`，避免光带整片泛白。组件根据摄像机是否位于第一关范围以及玩家视觉状态调整 Volume 权重；不会在运行时一直对旧整合场景的其他关卡施加此组 Bloom。

## 玩家视觉、区域切换与生命周期

`CourtyardSunShafts` 只做表现。它读取原有 `SenseController` 的视觉状态，不能解锁感官、修改死亡流程、开启或暂停世界模拟。

- **OnEnable**：运行时订阅感官变化，并把雾层 Renderer 注册到 `WorldVisualGroup`；只标记参数待刷新，由下一次 Update 应用灯光和显示状态。
- **OnValidate / ApplySettings**：Inspector 参数改变后重新裁剪灯光多边形，设置颜色和强度，并给雾层写入同一组世界坐标参数。无需每帧重建光带形状。
- **Update**：有参数变化时应用配置，同时更新局部 Bloom 的权重。
- **感官变化**：视觉开启时恢复有效灯槽的配置强度并显示雾；视觉关闭时把本组 Light2D 强度置零，隐藏雾层 Renderer，并将 Bloom 权重归零。无效光槽始终保持零强度。角色移动、碰撞和其他感官继续由原组件处理。
- **LateUpdate**：运行时以人物位置检查第一关范围。位于范围内时使用专用 Lit 材质；离开范围恢复安装前缓存的原材质，避免其他关卡尚未配置这组灯时人物变黑。
- **OnDisable**：退订感官事件、解除雾层注册，运行时将灯强度归零并收起本组表现，同时恢复人物原材质。

灯光显隐切换使用 `Light2D.intensity = 0` 与恢复配置强度，不反复修改 Light2D 的 `enabled`。这样既能隐藏光照，也能避免 ExecuteAlways 组件启停与 URP 灯光注册生命周期发生重入。人物材质切换与 Volume 判断使用的目标不同：人物材质依据人物位置，Volume 依据摄像机位置。组件不通过禁用玩家、敌人、墙体或整个世界对象来隐藏视觉。

## 职责与依赖

```text
CourtyardBeamSetup（编辑器）
  └─ 创建/复用灯、雾网格、材质与 Volume，给场景接线并保存

CourtyardSunShafts（运行时及编辑预览）
  ├─ 读取 SenseController → 同步视觉开关
  ├─ 注册 WorldVisualGroup → 雾层沿用世界视觉隐藏机制
  ├─ 控制 Light2D[] → 环境底光与长条真实受光
  ├─ 控制 Renderer / MaterialPropertyBlock → 上层光束与薄雾
  ├─ 控制人物 SpriteRenderer → 第一关 Lit / 区外原材质
  └─ 读取 Camera 并控制 Volume → 第一关 Bloom 范围

CourtyardShaftFog（GPU Shader）
  └─ 根据世界位置计算柔边光带、噪声薄雾和区域边缘淡出
```

编辑器安装、运行时状态同步与像素绘制分开，是为了让重新接线与保存只发生在编辑器操作中，让感官系统保持唯一规则入口，并让光雾表现不承担人物控制、碰撞或关卡流程。安装工具对原物理组件和瓦片状态做前后比对；这项比对不能替代后续实际试玩。

## 已验证行为与当前复验范围

2026-10-12 02:07:58，独立第一关临时 Play 验收通过：

- 关闭雾层后，分别拍摄“长光束开启”和“仅环境底光”的同帧对照；原地砖与真实人物的独有像素均有亮度贡献，证明受光来自 Light2D，并非只靠上层雾片染色。
- 原零散光斑组停用，新雾层在同一 Sorting Layer 中高于人物，且不属于 Canvas。
- 通过原 `TryRelocate` 临时移出庭院范围，人物恢复安装前材质；移回范围后恢复专用 Lit。此操作未修改重生点。
- 主相机临时移出第一关范围后，Volume 权重归零。
- 通过真实 `SenseController` 入口执行视觉“关 → 开 → 关”，人物、Light2D 与雾层同步隐藏和恢复。
- 退出 Play 后正式场景的磁盘 Hash 与进入前一致；没有保存临时位置、感官或测试灯光状态。

本轮无雾对照中，地砖采样 29,944 个像素，其中 12,422 个明显变亮，平均明度增量 0.0641；人物独有像素采样 17,381 个，其中 15,704 个明显变亮，平均明度增量 0.1747（明度归一化到 0–1）。实机检查保留了亮区地砖和人物细节。退出 Play 后场景 Hash 一致。

报告和 8 张实机对照图位于本机工作区 `output/阳光光束重做_20261012/独立第一关验收`。本轮修复了编辑生命周期中反复启停 Light2D 的注册问题，并在独立场景重新进入、退出 Play 后完成上述检查。此光照专项没有重测完整死亡睁眼时序或全部机关、出口流程，也没有进行目标平台构建。
