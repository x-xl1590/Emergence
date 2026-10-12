# 人物与黑影动画

2026-10-12：使用用户最终指定的描边人物图和纯黑图。此前人物与第四关单只黑影接入已在 Unity 2022.3.62f3 独立工程通过编译、正式场景接线检查与隔离 Play Mode 检查；日志为 `output/人物动画Unity接入_20261012/InstallFinal.log` 和 `Checks.log`，正式编辑器安装与内存场景备份由同目录 `LiveInstallResult.json` 记录。本次增量将第一关八只普通 Watcher 也接入纯黑动画，已在独立副本通过编译、八加一怪物场景接线检查，并复跑原隔离 Play Mode 检查；正式编辑器已完成增量安装并备份当前内存场景，记录见本次工作区 output/第一关黑影动画_20261012/LiveInstallResult.json。完整通关和目标平台构建不在自动检查范围。

## 素材与范围

| 对象 | 工程资源 | 场景挂载 |
| --- | --- | --- |
| 玩家 | `Assets/Art/Characters/Player/walk_outline_3px.png` | `Player/Character Sprite` 的 SpriteRenderer、Animator；玩家根对象的 FourDirectionAnimator |
| 第一关八只普通注视者 | 复用 `Assets/Art/Characters/Shadow/walk_black.png` | 当前旧整合场景 `World/Room Grid/Walls` 下八只 Watcher 的 Body 挂 Animator，移动根节点挂 FourDirectionAnimator |
| 第四关数字谜题中央黑影 | `Assets/Art/Characters/Shadow/walk_black.png` | `DarknessWatcher/Darkness Watcher/Body` 的原 SpriteRenderer、Animator；`Darkness Watcher` 的 FourDirectionAnimator |

两图均为 4096×5632 的透明 PNG，按 4 列×4 行切成 16 张 Sprite，每格 1024×1408。上到下为正面（Down）、背面（Up）、左（Left）、右（Right）；每行按左到右播放四帧。头部与步伐同步的轻微上下运动已经画在 PNG 帧内，Animator 只换 Sprite，不再叠加 Transform 位移或额外呼吸，避免重复起伏。

纯黑图的接入范围现为第一关八只普通 Watcher，以及此前已配置的第四关数字谜题中央单只 DarknessWatcher，共九个黑影动画 driver；玩家 driver 另计。第一关复用同一 ShadowMonster.controller 和 FourDirectionAnimator，第四关既有接线保持不变。其他怪物、Watcher / DarknessWatcher 预制体资产不改。第四关编辑器定位仍同时检查层级与活动区位置约 `(185.11218, 6.33919)`；另一只约在 `(210, 84)` 的暗视觉怪物保留原表现。定位不唯一时拒绝安装，移动该谜题后需同步更新定位条件。

第一关正式独立场景为 `Assets/Scenes/Game/10_Level01_SunlitCourtyard.unity`，当前已迁入八只普通 Watcher。本次尺寸统一覆盖这里的八只，以及旧整合场景的九只黑影（第一关八只普通 Watcher 和第四关指定单只 DarknessWatcher），共十七个已有实例；不迁移关卡内容，也不新增怪物。安装器优先读取该正式第一关中已迁移的普通 Watcher；若没有，则精确回退到旧整合场景 `Assets/Scenes/PerceptionWatcher.unity` 的 `World/Room Grid/Walls` 下八只 Watcher。普通 Watcher 必须来自 `Assets/Prefabs/Enemies/Watcher.prefab` 且没有 DarknessWatcher 组件；旧组数量不是八只时拒绝执行，不扩大到其他房间。

PNG 以 Multiple Sprite、1024 PPU、Full Rect、居中 pivot、Bilinear、无压缩、无 mipmap、Clamp、最大纹理尺寸 8192 导入，保留透明通道和原始图集尺寸。玩家保留当前 Sprite Offset 与显示大小；黑影 Body 改为对齐同场景玩家最终身体 Sprite 的世界宽高，计入玩家层级缩放及 PlayerAppearance 的最终显示配置。当前玩家整格世界高度为 0.5，黑影调整前为 0.225；目标宽度也与玩家一致，而非只把高度写成固定值。仅调整怪物 Body 的局部缩放，不改变角色根 Transform、速度、碰撞体、瓦片尺度、镜头、视觉显隐、AI 或现有 5 fps / 0.8 秒动画。

## 状态机

玩家控制器为 `Assets/Art/Characters/Player/PlayerOutlined.controller`，黑影控制器为 `Assets/Art/Characters/Shadow/ShadowMonster.controller`。各自 `Animations` 目录包含四个 `Idle_方向` 和四个 `Walk_方向` 动画。

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Walk: IsMoving = true
    Walk --> Idle: IsMoving = false
```

| 参数 | 类型 | 用途 |
| --- | --- | --- |
| `IsMoving` | Bool | 真实发生位移时进入 Walk，停止时进入 Idle |
| `FacingX` | Float | 左 -1，右 1，垂直方向为 0 |
| `FacingY` | Float | 下 -1，上 1，水平方向为 0 |

Idle 和 Walk 各使用一个 Simple Directional 2D BlendTree，以 FacingX / FacingY 选择下 `(0,-1)`、上 `(0,1)`、左 `(-1,0)`、右 `(1,0)`。转场无 Exit Time、时长为 0。Walk 为 5 fps，每帧 0.2 秒，四个 Sprite 关键帧只放在 0、0.2、0.4、0.6 秒，stopTime 设为 0.8 秒，四帧循环共 0.8 秒。Unity 的 Sprite 对象引用曲线会让末帧持续一个采样间隔，因此不在 0.8 秒追加首帧，否则总时长会变为 1 秒。Idle 在 0 和 0.6 秒重复该方向第 0 帧，stopTime 同为 0.8 秒，保持静止图片。停止后记住最后朝向，斜向按实际位移较大的轴选方向，两轴相同时优先保留原朝向轴。

## 组件职责与生命周期

```mermaid
classDiagram
FourDirectionAnimator --> Rigidbody2D : FixedUpdate读取已解算位移
FourDirectionAnimator --> ActorMotor2D : 可选读取启用状态与移速
FourDirectionAnimator --> Health : 可选订阅死亡与复活
FourDirectionAnimator --> PlayerRespawn : 玩家读取PositionRevision
FourDirectionAnimator --> Animator : 写IsMoving与Facing参数
Animator --> SpriteRenderer : 只切换sprite
PlayerAppearance --> SenseController : 订阅视觉状态
PlayerAppearance --> SpriteRenderer : 控制玩家enabled
PlayerAppearance --> DiamondVisual : 闭眼显示菱形
VisionLink --> SpriteRenderer : 沿用怪物显隐
DarknessWatcherPresenter --> SoundEmitter : 动画实例切换音频
CharacterAnimationSetup ..> FourDirectionAnimator : 编辑期接线
CharacterAnimationChecks ..> FourDirectionAnimator : 隔离工程检查
```

`Scripts/World/FourDirectionAnimator` 独立承担动画适配，使玩家、第一关八只普通 Watcher 与第四关指定黑影共用同一套动停、方向和暂停行为，不把图片帧逻辑并入 PlayerController、ActorMotor2D 或敌人决策。它挂在拥有 Rigidbody2D 的角色根对象，`_animator` 引用图片子节点上的 Animator，`_body` 引用该根刚体；ActorMotor2D、Health、PlayerRespawn 均为可选依赖。Awake 缓存同根引用，OnEnable 准备 Animator 并成对订阅 Health.Died / Revived，OnDisable 退订并清除移动采样。

正式场景的 PlayerRespawn 挂在 LevelFlow，玩家 driver 的 `_respawn` 必须显式接到该组件，不能只依赖同根 GetComponent。FixedUpdate 在移动组件之后读取前一个已解算物理步的 Rigidbody2D.position 差值，避免按键仍按住却顶墙不动时继续走路，也避免高渲染帧率下误把没有新物理步的帧识别成停步。默认速度低于 0.02 单位/秒视为静止。重生与传送的 PositionRevision 变化、死亡或刚体停止模拟会重置采样，不将跳变记为脚步；没有 revision 的对象另有单步大位移过滤。

`Configure(Animator)` 用于编辑器接线，`ResetMotion()` 可供外部直接复位位置后断开采样，二者保留最后朝向。只读属性 IsMoving、ActualSpeed、FacingDirection、VisualAnimator 供检查使用。Animator 使用 Normal 时间、关闭 Root Motion、Always Animate；暂停 timeScale 为 0 时动画冻结，闭眼时仍可更新方向。

`Scripts/Player/PlayerAppearance` 的 `_renderer` 现为可序列化的 Character Sprite 引用；未接持久子节点时仍保留旧的运行时创建回退。OnEnable 仅在 Sprite 为空时提供 `_visionSprite` 初帧，之后 Refresh 不回写 Sprite，防止感官切换把动画突然重置成正面。视觉开启才显示人物，未获得或关闭视觉时隐藏人物图片并恢复原 DiamondVisual；缺少图片时同样保留菱形。Character Sprite 不加入 WorldVisualGroup，不停用玩家 GameObject、Animator、碰撞或其他感官。

怪物图片继续交由原 VisionLink 按玩家视觉开关控制；关闭视觉只隐藏图片，追逐、触发区、碰撞伤害、声音与世界模拟照常运行。仅目标实例的 DarknessWatcherPresenter 开启 `Use Animated Sprite`，由 Animator 管理 Sprite，Presenter 继续按激活状态切换循环音频。该选项默认关闭，其他实例维持待机/激活两张图。第四关原有“无视觉激活、开视觉不解除、离区停止、有视觉进范围致死”的规则保持原实现。

第一关八只普通 Watcher 不增加 DarknessWatcher 或其 Presenter，继续沿用原 EnemyBrain、VisionLink、ActorMotor2D、接触攻击与重生登记。仅 Body 的图片、颜色、局部美术缩放及 Animator 和根节点动画 driver 接线改变；视觉关闭仍按原联系事件停止追逐并隐藏，实体与伤害规则不改。安装器对原根节点组件序列化状态做前后比对，保存前确认 AI、观察者引用、刚体与碰撞等配置未变。

## 编辑期安装与检查

在 Unity 退出 Play Mode 后运行 `Perception → 接入人物与第四关黑影动画`。`Assets/Editor/CharacterAnimationSetup.cs` 完成切片、八个动画及双状态控制器生成、玩家接线和指定黑影实例接线；安装前备份主场景当前内存中的内容，包含未保存编辑，然后保存增量修改。正式入口为 `Assets/Scenes/PerceptionWatcher.unity`；不新建关卡，不重建地图。自动请求入口 `CharacterAnimationInstall.request.json` 与该菜单调用同一安装流程。

本次第一关扩展使用独立菜单 `Perception → 接入第一关黑影动画`，对应 `Perception.EditorTools.CharacterAnimationSetup.InstallLevelOne`。它复用现有纯黑图集和 ShadowMonster.controller，先确认八个剪辑仍为 5 fps / 0.8 秒，再按上述正式第一关优先、旧八实例回退规则接线；不重切图片、不重建控制器、不改玩家或第四关实例。一次性 `CharacterAnimationInstall.request.json` 新增 `levelOneOnly` 字段：为 true 时只走该增量入口，为 false 或未提供时保留原人物与第四关入口。请求执行前转为 processing，成功后消费，不成为持续更新任务。默认菜单备份写入 `LevelOneShadowBackups`，结果写入 `LevelOneShadowInstallResult.json`；自动请求可显式指定备份和报告路径。

统一怪物与玩家尺寸使用新增的统一尺寸菜单，或一次性 CharacterAnimationInstall.request.json 的 `matchMonsterSizeOnly: true` 请求；仍先备份场景后增量处理已有实例。工具共用 `MatchSpriteSizeToPlayer`，正式第一关八只和旧整合场景九只黑影分别读取自己场景中的玩家作为参照。普通 Watcher 与第四关黑影的两个动画导入路径也调用该方法，今后新增实例或重跑接入时都对齐同场景玩家，不再沿用怪物旧图片高度；不修改预制体资产或重新制作动画。

手动接线时，玩家 `_renderer` 指向 Character Sprite，`_visionSprite` 指向 `Player_down_0`，图片子 Animator 使用 PlayerOutlined，根节点 FourDirectionAnimator 的 Animator / Body / Motor / Health / Respawn 指向对应现有组件。黑影 Body 的 Animator 使用 ShadowMonster，其移动根节点 driver 引用 Body 的 Animator；原 VisionLink.Observer、DarknessWatcher.Observer、活动区、SoundEmitter 和 Presenter 引用保留。

第一关每只 Watcher 的 Body / Animator 同样使用 ShadowMonster，根节点 FourDirectionAnimator 指向该 Body Animator，并读取原 Rigidbody2D 和 ActorMotor2D；原 VisionLink.Observer 和 EnemyBrain 的所有规则引用保留，不套用第四关特殊激活逻辑。不要将这些实例美术覆盖 Apply 回 Watcher 预制体。

`Assets/Tests/Editor/CharacterAnimationChecks.cs` 的入口为 `Perception.EditorTests.CharacterAnimationChecks.RunBatch`，仅在隔离 batch 工程运行。检查资源切片、控制器及场景引用，再建立临时对象验证真实物理步中的四方向、停步保朝向、受阻待机、暂停、视觉切换、重复启用、短距离传送、死亡重生与黑影动画；该入口不保存用户场景。本轮第一关安装在独立副本输出 `LEVEL_ONE_SHADOW_ANIMATION_PASS`，随后扩展检查输出 `CHARACTER_ANIMATION_PASS`；不是沿用此前人物与第四关版本的结果。

本轮场景检查扩大为九个使用 ShadowMonster 的怪物 driver：旧整合第一关组八只普通 Watcher，以及第四关指定 DarknessWatcher 一只；对应九个 Body Animator 必须各自被 driver 引用，不出现其他怪物误用黑影控制器。各自原 VisionLink.Observer、普通/暗视觉类型、刚体和移动组件，以及玩家原 driver 接线已通过独立副本检查；原隔离 Play Mode 检查同时通过。该结果不代替正式编辑器安装和九个实例的逐只人工画面验收。

仍需在主场景 Play Mode 人工查看：开场交接后闭眼保持菱形，拾取视觉后出现描边人物，WASD 四方向与 200 毫秒步频一致，按 1 关闭后人物和怪物图片隐藏但必要感知反馈保留。第一关八只黑影分别随原追逐实际位移播放、受阻或失联待机；第四关仍只有中央指定实例使用纯黑动作，激活、开视觉致死范围和离区停步仍按原规则执行。确认暂停、对话、密码面板、传送与重生后没有额外起伏、朝向跳变或图片残留；本次只统一正式第一关和旧整合场景中已有黑影的 Body 尺寸，不迁移内容或新增实例。尺寸一致性及本轮安装结果另以实际检查日志确认，不能沿用此前动画接入的通过记录。目标平台构建与完整通关另行验收。
