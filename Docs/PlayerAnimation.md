# 人物四方向行走动画

主场景 `Assets/Scenes/GameScenes.unity` 已接线，无需再手动添加组件。开启视觉显示人物，关闭视觉显示原菱形；不改变碰撞箱、移动速度、开场或感官规则。

## 资源与调节

- 原始素材 `Assets/Art/人物行走/` 保留。动画使用 `Assets/Art/PlayerAnimation/PlayerWalk.png`，现接入 hecai-2 的描边素材，保留本地切片 GUID；按 4×4 切片，每帧 1024×1408，统一中心点，不裁掉各帧不同的透明边距。
- 行顺序：正面/下、背面/上、左、右。每方向 4 帧，按参考 GIF 的 5 FPS 循环。
- `Player / Player Walk Animator / Playback Speed`：动画速度倍率，1 为原速，2 为两倍；不改变移动速度。
- `Player / Player Appearance / Sprite Scale` 和 `Sprite Offset`：人物图片大小与偏移。初次接入按旧图片高度匹配 PPU，保持原有高度 0.25 单位和比例，不拉伸人物；碰撞箱仍是原来的配置。
- `Player / Character Sprite / Animator`：引用 `PlayerWalk.controller`，8 个状态为四方向 Walk/Idle。各 `.anim` 可直接在 Animation 窗口编辑。
- 不在动画里录制 Transform、Renderer.enabled 或感官属性；动画只控制 Sprite。

## 职责与生命周期

```mermaid
classDiagram
PlayerController --> ActorMotor2D : 设置移动意图
PlayerWalkAnimator --> Rigidbody2D : FixedUpdate采样实际位置
PlayerWalkAnimator --> PlayerRespawn : 排除PositionRevision变化
PlayerWalkAnimator --> ActorMotor2D : 只读启用状态和速度上限
PlayerWalkAnimator --> Animator : Direction与Walking
Animator --> SpriteRenderer : 切换图片帧
PlayerAppearance --> SenseController : 监听视觉状态
PlayerAppearance --> SpriteRenderer : 显隐与尺寸
PlayerAppearance --> DiamondVisual : 切换菱形
```

`Assets/Scripts/Player/PlayerWalkAnimator.cs` 是独立的表现组件：Awake 缓存刚体、移动与生命组件；FixedUpdate 读取上一物理步已经完成碰撞解算的位置差，Update 设置 Animator。确实移动才走路，顶墙或推不动箱子时停步；成功推箱仍有位移，因此继续走路。较大位移分量决定方向，等大保持上一方向，初始朝下。低于 0.02 单位/秒的微小抖动忽略。通过 Level Flow 上的 PlayerRespawn.PositionRevision 排除传送/重生，另有大幅位置跳变兜底。

`ActorMotor2D` 仅新增只读 MoveIntent；物理仍由 FixedUpdate 处理。`PlayerAppearance` 支持引用场景内的图片子对象，仍保留旧的动态创建方式；OnEnable/OnDisable 成对订阅感官事件，切换视觉只改显隐，不覆盖 Animator 当前图片。Animator 使用 Normal 时间和 Always Animate：暂停随世界冻结，隐藏时也能保持朝向更新。

编辑器工具 `Assets/Tests/Editor/PlayerWalkSetup.cs` 位于菜单 `Perception → 人物 → 接入四方向行走动画`，负责导入、生成资源及接线；正常游玩不需要再次执行。已有控制器不会重建，重新切片保留 Sprite 标识。`验证四方向行走动画` 使用临时角色运行 Play 检查，不修改存档。

首版没有单独推箱、受伤或死亡动画，仍沿用既有流程。

## 本次验证

本轮 Play Mode 临时角色检查通过：位移采样驱动四方向真实动画帧、有输入但无位移时停步、停步首帧、斜向选择、大幅传送不走路、视觉显隐和暂停保持。检查主动设置刚体位置验证表现输入，仍需真人试玩观察碰墙/推箱的手感。未进行目标平台构建。
