# 固定气味点、路径与淡提示

## 当前规则

- 由关卡作者在编辑器放置，永久存在，不进入 ScentTrail 的临时记录列表，不被寿命或容量淘汰。
- 已解锁并开启嗅觉时，显示摄像机画面内的气味；不使用 VisionSensor 的距离或墙体判定，无视觉仍显示，隔墙可感知。
- 支持点和路径，两者可配置颜色、宽度、浓度、缓慢流速与文字。它们只提供线索，不触发机关、拾取、伤害或对话。
- 靠近且开启嗅觉才显示下方淡文字，多个线索中选择最近的一条。路径以到整条折线的最近距离计算，不要求靠近根对象或端点；空文字标记不参与提示。
- 文字离开范围或关闭嗅觉后淡出，不弹面板、不拦截按键、不暂停、不修改移动或对话状态。

## 摆放和编辑

主场景新增 **Scent Marker Examples**，包含点与路径示例。位置和示例文字都只是编辑起点，请根据关卡移动、更换或删除。

- `Assets/Prefabs/World/ScentPoint.prefab`：拖入场景后移动根对象。Shape = Point，Radius 控制覆盖范围，Width 控制单个雾片宽度。
- `Assets/Prefabs/World/ScentPath.prefab`：Shape = Path。选中后可在 Scene 直接拖动编号路径点；Inspector 的 Path 数组存储局部坐标，提供“在末尾添加路径点”按钮。移动、旋转或复制根对象会携带整条路径。
- 两种预制体都无需场景玩家引用或 Collider，直接复制即可使用；永久标记通过活动注册表被玩家表现读取。
- 根对象或组件禁用后，雾与提示不再显示；重启后恢复。路径为空时按根位置的单个点处理，重复点不会导致无限循环。

| 参数 | 用途 |
| --- | --- |
| Shape | Point 气味点 / Path 路径 |
| Color | 气味颜色，Alpha 也影响透明度 |
| Radius | 气味点覆盖半径（世界单位） |
| Width | 薄雾宽度（世界单位） |
| Density | 浓度，默认 1；不修改玩家轨迹 |
| Flow Speed | 沿局部朝向或路径顺序的缓慢流动速度 |
| Hint | 下方描述，例如“空气中有一丝铁锈般的腥味。”，可留空 |
| Hint Range | 提示触发距离，默认 1.5 世界单位 |

Player 上新挂 **SmellHintPresenter**，Senses 和 View Camera 已接好。Opacity 默认 0.65，Fade Seconds 默认 0.3，Bottom Margin 默认 105，可调下方文字位置避免与未来 HUD 重叠。使用不接收输入的 GUI.Label，不创建捕获点击的 UI 面板。

菜单 **Perception → 接入固定气味标记与路径** 可补齐引用和预制体，已有任意 ScentMarker 时不会继续添加示例。手动菜单支持场景 Undo，不自动保存场景。

## 玩家烟雾调整

SmellPresenter 统一渲染玩家轨迹和固定线索，使用拉长、柔边、缓慢流动的薄雾，减少独立圆团与持续旋转。开关用默认 0.3 秒淡入淡出。场景中原有 Width = 0.14 未覆盖；新增 Mist Spread = 1.8、Trail Opacity = 0.55 控制显示层扩散与透明度。

玩家轨迹同一显示格只绘制最新记录，Overlap Cell Size 默认 0.14，防止长期来回行走叠成浓烟。只限制显示密度，不删除数据或重置创建时间。固定线索优先分配粒子，最长路径每个标记最多显示 512 个采样位置，总粒子上限 8192；不在运行中无限创建对象。

**用户当前主场景轨迹 Lifetime = 1000、Capacity = 2048 原样保留。** 容量仍会淘汰最旧记录；固定标记不受其影响。未增加嗅觉怪物或改变死亡、传送、解锁规则。

## 类职责与生命周期

- World/ScentMarker：永久点/折线数据、颜色与文字、活动注册、最近点计算；不依赖玩家和感官。
- World/Editor/ScentMarkerEditor：Scene 路径控制点和数组编辑，支持 Undo；不进入运行时。
- Player/SmellPresenter：读取 SenseController、ScentTrail 和 ScentMarker，LateUpdate 进行画面过滤、淡入淡出、重叠抑制和粒子绘制；复用已有 ScentSmoke 材质。
- UI/SmellHintPresenter：Update 选取最近有效文字，OnGUI 绘制；独立于粒子，可单独调整或关闭提示，不影响气味与移动。
- Editor/ScentMarkerSetup：预制体与示例接线；Editor/ScentMarkerChecks：永久线索与提示回归。原 SmellChecks 已按短暂淡出更新预期。

2026-10-18 用户统一配色：所有固定 ScentPath / ScentPoint 使用淡红色 `#F2A3A3`。主场景两条路径和一个气味点的 RGB 覆盖、两个源预制体、ScentMarker 新建默认与原接线菜单默认同步；各对象原 Alpha、Density、路径坐标、范围、文字及嗅觉显隐规则保留。玩家临时行走轨迹是独立的 ScentTrail，仍沿用原配色。

## 验证结果

2026-10-07：Unity 2022.3.62f3 / Direct3D 11 隔离场景验证输出 SCENT_MARKER_PASS，覆盖点和路径、隔墙、相机范围、最近一条提示、移动不中断、关闭渐隐及重叠抑制。已查看摄像机实际渲染的点/路径薄雾截图，未报告 Shader 错误；该截图不包含 OnGUI 文字，文字状态由测试验证，实际字号和动态流动仍需试玩。原玩家轨迹回归输出 SMELL_PASS，保留真实拾取、寿命、容量、死亡与传送边界。尚未执行目标平台构建。
