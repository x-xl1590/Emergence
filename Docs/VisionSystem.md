# 无视觉探索与开场衔接

2026-10-12 增量：当前唯一主场景为 `PerceptionWatcher.unity`，描边人物动画及第四关纯黑怪物接线见 [CharacterAnimation.md](CharacterAnimation.md)。本文保留早期整合场景和视觉规则的历史说明；下文既有验证结果不代表本轮动画验证已经通过。

整合入口为 `Assets/Scenes/PerceptionStart.unity`。它复制当前开场的构图、双圆环、悬线与镜头参数，并追加无视觉探索。原 `OpeningActOne.unity` 保留为独立演出；其当前序列化飞行距离为 100，整合时沿用，不用脚本默认值 150 覆盖。

目前建议打开 `Assets/Scenes/PerceptionTilemap.unity`：它从上述整合场景复制当前配置，将矩形墙转换成半单位瓦片，保留原场景。新版本开启视觉时显示墙体与地板瓦片，绘制与大小设置见 `Docs/TilemapRoom.md`。

## 体验流程

1. 播放开场，按住 W 挣扎；前三次回落后松开并重新按，第四次挣脱。
2. 保留约 28 秒拉远拉近。镜头停稳后，菱形在同一位置、以同样颜色和呼吸相位交给正式玩家对象；该位置就是 Player 在场景中的坐标。
3. 菱形沿 LevelFlow 的 Approach Direction（默认向上）自动移动，直到真实碰到指定墙壁；接触附近展开金色短线，短暂停留后开放 WASD 与方向键。
4. 无视觉时仅显示主角、视觉拾取标记及接触墙体的局部金线。可贴墙探索，离开墙后金线约 1 秒淡出。
5. 初始位置左下方有发光拾取物，接近即可获得并自动开启视觉，不要求先获得触觉。
6. 按 1 关闭或开启视觉。开启时显示整个原型房间的墙体与地面线；关闭时这些世界渲染消失，碰撞仍在。

当前房间是验证机制的灰盒布局，不代表最终关卡和美术。声音、怪物视觉锁定、气味和实体伤害未在本次加入。

## 类图与职责

```mermaid
classDiagram
LevelFlow --> OpeningSequenceController : 等待并释放开场控制
LevelFlow --> ActorMotor2D : 自动接近墙体
LevelFlow --> PlayerController : 撞墙后开放输入
LevelFlow --> PlayerCameraFollow : 开始跟随
OpeningSequenceController --> OpeningSuspendedDiamond : 转移菱形表现
OpeningSuspendedDiamond --> DiamondVisual : 复制样式与呼吸相位
VisionPresenter --> SenseController : 读取视觉状态
VisionPresenter --> WorldVisualGroup : 控制普通渲染
VisionPresenter --> WallContactPresenter : 控制无视觉反馈
WallContactPresenter --> WallContactProbe : 订阅接触事件
LevelFlow --> WallContactProbe : 订阅首次撞墙
WallContactPresenter --> WallOutline : 提取局部轮廓
SensePickup --> SenseController : 解锁并开启
```

- `LevelFlow` 对应总架构的流程层，仅编排开场与控制交接。开场期间玩家与房间不参与模拟；位置以场景为准——Awake 只把 Player 坐标交给开场，由 `OpeningSequenceController` 把菱形与镜头起点整体平移到该点，使演出终点落在出生点，运行时不再搬迁玩家或房间。交接后原开场不再写镜头与主角位置。接管帧同时启用房间与玩家、并当场锁定镜头跟随偏移（早于自动接近），之后镜头随玩家一起走过接近段。
- `DiamondVisual` 只绘制菱形与柔光。开场通过配置复制实现外观一致；原表现组件继续绘制背景和远处圆环，避免背景瞬间消失。
- `VisionPresenter` 对应原 `PlayerFeedback` 的视觉职责。它订阅感官状态，控制世界渲染组及无视觉反馈，不承担敌人感知。
- `PlayerAppearance` 独立订阅同一 SenseController：视觉开启且角色 SpriteRenderer 有图片时显示人物并关闭 DiamondVisual；视觉关闭时恢复菱形。没有图片时保留菱形，防止主角消失；不改变碰撞、移动或拾取物外观。已接动画时只控制 Renderer.enabled，不反写 Sprite，也不禁用 Animator；帧动画由独立 FourDirectionAnimator 与 Unity Animator 负责。
- `WorldVisualGroup` 使用 Renderer.forceRenderingOff 隐藏配置的图形，不改 Renderer.enabled 的原本状态，不禁用 GameObject 或 Collider。一个渲染器只交给一个渲染组管理；新增世界渲染对象需要显式加入组。菜单 `Perception > 复制房间` 会按“原件已被哪些数组字段引用”把副本的对应渲染器与接触反馈自动追加进这些列表，不需要重新拖动脚本。
- `WallContactProbe` 只报告真实碰撞，不决定怎么画线。墙体表现与流程各自订阅并过滤需要的事件。
- `WallOutline` 支持 BoxCollider2D 和 CompositeCollider2D 的闭合轮廓。Tilemap 的相邻墙格先合并边界，再按真实周长截取局部线段，拐角加入顶点；多条路径只选距离接触点最近的一条，避免跨接独立障碍物。几何形状变化后更新路径缓存，不直接支持任意 PolygonCollider2D 或开放折线。
- `WallContactPresenter` 保存最近接触位置、展开时间及最后接触时间；持续接触刷新亮度，离开淡出。不绘制整面墙，也不留下永久地图。
- `SensePickup` 使用玩家刚体上的状态组件执行解锁；拾取后自动开启并隐藏自身，后续可复用给其他单一感官。

## 可调参数与接线

Player 的 PlayerAppearance 保留 `Vision Sprite` 作为初帧和静态回退；正式主场景现使用描边 4×4 图集，`Renderer` 引用持久 `Character Sprite` 子对象，Animator 与 FourDirectionAnimator 播放四方向 Idle/Walk。`Sprite Scale` 和 `Sprite Offset` 只调整图片大小与位置，玩家碰撞箱不受影响。Character Sprite 仅用于表现，不加入 WorldVisualGroup；开启视觉时使用已配置的 URP Unlit 材质。完整图集、状态机参数及编辑器安装入口见 [CharacterAnimation.md](CharacterAnimation.md)。

| 组件 | 参数 | 当前值与用途 |
| --- | --- | --- |
| WallContactPresenter | Half Length | 0.8，完整金线最长约 1.6 个世界单位 |
| WallContactPresenter | Gold | RGBA 为 0.79、0.76、0.62、0.9，与主角菱形一致的淡黄色 |
| WallContactPresenter | Expand Seconds | 0.15 秒，从接触附近向两侧展开 |
| WallContactPresenter | Fade Seconds | 1 秒，离开后淡出 |
| WallContactPresenter | Contact Smooth Time | 0.04 秒，在渲染帧平滑物理接触中心；0 恢复直接跟随，增大会更柔和但也更滞后 |
| WallContactPresenter | Contact Snap Distance | 0.5 世界单位，超过此跳变直接定位；首次接触也直接定位 |
| LevelFlow | Approach Input | 0.45，乘以 ActorMotor2D 移速后为自动接近速度 |
| LevelFlow | Approach Direction | 默认 (0, 1) 向上，应指向 Arrival Wall；改动出生点或墙体位置后需同步调整 |
| LevelFlow | Impact Pause | 0.3 秒，首次撞墙后交还控制前的停留 |
| OpeningSequenceController | Travel Distance | 100（场景值），断线后终点相对开场原点的高度，也是对齐出生点用的序列终点 |
| OpeningSequenceController | Peak Zoom | 50（场景值），最远正交视野半高 |
| PlayerCameraFollow | Smooth Time | 0.3 秒，保留接管瞬间的镜头偏移并平滑跟随；偏移在接管那一帧锁定（早于自动接近），否则接近位移会被算进偏移，角色会偏在画面一侧 |

每面墙由 BoxCollider2D、WallOutline、WallContactPresenter，以及两个独立 LineRenderer 组成：完整墙体轮廓加入世界渲染组，Contact Gold 不加入。WallContactPresenter 引用玩家的 WallContactProbe 和自己的 Contact Gold；金线使用世界坐标。

以上为旧矩形墙场景。瓦片场景中，整个 Walls Tilemap 共用 Static Rigidbody2D、TilemapCollider2D、CompositeCollider2D（Outlines）、WallOutline 与 WallContactPresenter。Walls/Floor 的 TilemapRenderer 加入世界渲染组，Contact Gold 仍独立显示；不再逐格绘制完整矩形轮廓。

玩家及拾取物的 DiamondVisual 不加入世界渲染组。VisionPresenter 显式引用状态、渲染组及各墙体反馈。编辑器菜单 `Perception > 创建开场与视觉整合场景` 可基于当前开场生成新的接好引用的场景，同名时生成新名字，不覆盖已有场景。

## 验证范围

`Perception > 验证墙体轮廓` 检查直边、拐角与旋转缩放后的世界长度。`VisionIntegrationChecks.RunBatch` 仅供隔离批处理工程，进入真实 Play Mode，快速推进开场状态后验证实际物理撞墙、接管、镜头跟随偏移与接管瞬间一致、拾取、视觉开关和金线消失，并输出预览图片。它不模拟用户键盘，也不替代人工确认完整开场节奏。

手动验收时重点看交接处菱形是否跳位、镜头是否复位、角落是否出现斜线、关闭视觉是否仍能撞墙，以及沿墙移动时线段是否始终保持局部。

贴墙线条的接触点由物理步进提供（当前 0.02 秒），显示在 LateUpdate 更新。WallContactPresenter 对查询中心使用 SmoothDamp，再由 WallOutline 投影到真实轮廓；没有对拐角顶点直接插值。首次接触、淡出结束后的再次接触及超过阈值的跳变重置平滑状态。此改动针对接触点阶梯更新引起的视觉顿挫，尚不能据此认定或排除 CPU/GPU 掉帧；实际帧耗时需通过 Profiler 另行判断。

2026-10-04：隔离 Unity 工程已通过 `Perception > 验证接触线平滑` 的确定性检查（50 Hz 接触点、120 Hz 显示采样），以及瓦片边界和旧矩形轮廓回归。检查证明位移突变减少、首次接触及大幅跳变直接定位；未进行实际画面流畅度验收或 Profiler 性能测量。

本次还补齐了 `Assets/Settings/Renderer2D.asset` 中缺失的 URP 内置 BlitHDROverlay 和 CoreBlitColorAndDepth 着色器引用，避免初始化渲染器时出现空材质报错；未更换渲染管线或升级包。

已在隔离 Unity 2022.3.62f3 工程中通过开场原有检查、玩家基础检查、轮廓几何检查，以及上述真实 Play Mode 整合检查。已查看撞墙、开启视觉、关闭视觉三种状态的实际渲染预览；复验日志无脚本编译错误、断言失败或上述空着色器错误。完整开场的人工按键节奏与最终平台构建尚未验证。
