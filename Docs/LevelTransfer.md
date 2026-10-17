# 关卡出口与重生点移交

同一 Unity 场景中的关卡切换继续复用 `PlayerRespawn`，不加载其他 `.unity` 场景。现在可在**目标重生点**配置黑幕、背景图片和金色打字机演出。

## 配置入口

- `Level Flow` 上的 `PlayerRespawn` 仍统一管理玩家重生与传送。通过出口或区域组件的 **Respawn** 引用可以定位它。
- 选择现有 `LevelEnd` 或 `RespawnPointTrigger`，双击 Inspector 的 **Destination** 定位实际目标起点；多个出口可以共用一个目标。文案配置放在目标点的 `RespawnTransition` 上，不放在出口上。
- 常驻 UI 由菜单 **Perception → 接入检查点过渡** 创建或复用：`50_UI 界面 / Checkpoint Transition 检查点过渡`。根上挂 `CheckpointTransitionPresenter` 和独立的 `ScreenTextPresenter`，`Cover 黑幕与图片文字` 内包含黑底、可选背景图片及居中 TMP 文字。
- 接线工具只补充缺失引用和实际目标点上的配置，保留原位置、碰撞、存档身份和已有文案；排除拥有独立跨场景演出的结局入口检查点。手动菜单支持 Undo，不自动保存场景。

`RespawnTransition` 的 Inspector 内容：

| 配置 | 默认值 | 用途 |
| --- | --- | --- |
| Play Transition | 关闭 | 关闭或禁用此组件时沿用即时切换 |
| Background | 空 | 拖入 Sprite；空则纯黑，有图则保持比例，未覆盖区域仍为黑色 |
| Messages | 空数组 | 按顺序播放的金色文字；每个元素是一句，手动换行会停顿 |
| Fade In Seconds | 0.6 秒 | 背景由透明到完全遮住游戏画面 |
| Fade Out Seconds | 0.6 秒 | 播完文字后背景退去 |
| Hold Seconds | 2 秒 | 每句打完后的停留；无文字时是完整背景的停留时间 |
| Characters Per Second | 16 | 打字速度 |
| Message Gap Seconds | 0.8 秒 | 上句完全消失后的间隔，同时用于手动换行停顿 |

文字完全消失后才开始下一句，正文淡出为 0.25 秒。字体、字号、颜色和排版在过渡 UI 的 `Narration 金色打字机` 上调整。控制器与字幕实例保持启用，只通过 CanvasGroup 透明度隐藏画面；不要禁用整个常驻根。

## 哪些情况会播放

- `LevelEnd`：真实玩家进入 Trigger，前往**不同于当前检查点**的目标时播放；往返都可以播放。目标同时成为传送落点和新的死亡重生点。
- `RespawnPointTrigger`：本次首次有效进入时播放，然后只更新检查点，**不移动玩家**；只有检查点实际提交后才标记已触发。
- 目标缺少 `RespawnTransition`、配置关闭、目标已是当前检查点或表现引用不可用时，沿用即时提交。
- 普通死亡、暂停菜单重试、继续存档、矩形循环位移不播放。旧 `TrySetRespawnPoint` 保持同步；`RestoreCheckpoint` 及 `RestoreActivated` 不触发演出。结局入口继续使用自己的黑幕流程。

两个区域都只响应正式玩家刚体上的非 Trigger 碰撞体，不响应箱子、怪物或玩家附属探测器。碰撞区由原 `BoxCollider2D` 的 **Size / Offset** 调整并勾选 **Is Trigger**；本次没有改动现有关卡区域的尺寸或位置。目标必须属于同一场景，不能是玩家或玩家子对象。

## 切换顺序与保存

1. `PlayerRespawn` 先标记 `IsTransitioning` 防止重入，结束交谈并停止移动，保存原时间与音频暂停状态，再暂停世界。UI 使用非缩放时间播放。
2. `CheckpointTransitionPresenter.Cover` 淡入黑底和可选图片。完全遮住后才提交目标检查点；`LevelEnd` 同时清速、传送、断开气味采样并同步镜头，`RespawnPointTrigger` 只提交检查点。
3. 提交时先完成一次性触发标记，再发出 `CheckpointChanged`。已有 `GameSaveController` 在帧末将检查点及机关状态保存到当前选中的槽位；尚未选择槽位时不自动创建存档。
4. `ShowMessages` 复用独立字幕队列逐句播放；空文案按 Hold Seconds 停留。随后 `Reveal` 淡出，释放遮罩点击阻挡并恢复原时间、音频与玩家操作。

过关保留生命、已解锁感官及当前开关，不重置怪物、箱子或机关。暂停期间世界停止模拟，结束后继续。目标或表现端在遮幕完成前被移除时不提交检查点；中途禁用流程组件会清理演出并解除本次暂停。

检查点和 `RespawnPointTrigger` 已触发结果都属于三槽存档内容；读档会恢复它们，避免继续游戏时重复激活一次性区域。新目标点及需要保存的区域必须保留独立有效的 `SaveIdentity`，不要重建原 ID；详见 [SaveSystem.md](SaveSystem.md)。

## 往返与防循环

复制目标起点并放在安全位置，将去程出口的 Destination 指向下一关起点，回程出口指向上一关起点；两者共用原 PlayerRespawn。出口可重复使用，`RespawnPointTrigger` 则只成功触发一次，不要在同一区域同时挂两种组件。

落点建议与出口区域分开。如果传送或死亡重生后仍在某个出口内部，必须先真正离开，再进入才能触发，避免两端循环传送。同帧重复回调、旧位置残留消息、死亡、暂停和过渡期间的再次请求均被拒绝。

## 类职责

```mermaid
classDiagram
LevelEnd --> PlayerRespawn : TryTransfer
RespawnPointTrigger --> PlayerRespawn : TryActivateCheckpoint
PlayerRespawn --> RespawnTransition : 读取目标点配置
PlayerRespawn --> CheckpointTransitionPresenter : Cover / ShowMessages / Reveal
PlayerRespawn --> Rigidbody2D : 传送与清速
PlayerRespawn --> PlayerCameraFollow : 同步镜头
CheckpointTransitionPresenter --> ScreenTextPresenter : 独立字幕队列
GameSaveController --> PlayerRespawn : 监听 CheckpointChanged
```

- `Assets/Scripts/World/RespawnTransition.cs`：仅保存目标点的演出参数，不处理碰撞、暂停或存档。
- `Assets/Scripts/UI/CheckpointTransitionPresenter.cs`：仅负责 UGUI 图片、遮幕与字幕；不修改全局时间。`Clear` 会使尚未完成的旧表现协程失效，防止再次盖住画面。
- 原 `PlayerRespawn` 继续掌握唯一的提交顺序、传送、暂停恢复与重入限制。新增 `TryActivateCheckpoint` 供一次性区域使用，不改变其他同步设置检查点的调用。

## 本轮验证（2026-10-13）

Unity 2022.3.62f3 主工程编译和增量接线通过，已为 GameScenes 中 7 个实际目标点添加空白配置并连接常驻 UI。隔离空场景 Play Mode 验证通过：真实出口/一次性区域、遮幕后提交、生命感官保留、纯黑/图片、暂停中字幕、重入拒绝、激活标记先于保存事件、提交前后取消恢复，以及死亡/重试/读档不播放。场景增量核对确认原对象无删除，732 个原 Transform 的变换/父引用、61 个碰撞/刚体文档及 19 个 SaveIdentity 均保持原值。未运行发布构建；具体文案、图片与阅读节奏仍由用户配置后在游戏内确认。

## 2026-10-16 朋友场景调整

主场景第三关出口end4和配套气味路线接受朋友快照位置；第四关嗅觉引导的位置、触发范围及文案接受快照；第五关旧地图入口上移。仍使用原LevelEnd/PlayerRespawn位移与检查点流程。独立Level05_Starfield_Prototype继续保留已验证的启动、相机、Valdi两关和原引导，不被压缩包缺失文件覆盖。


## 2026-10-17 嗅觉迷宫出口纠正

地下嗅觉迷宫 (147,16.82) 的 LevelEnd 恢复启用，继续指向原落点 (72.2,62.4)，并由 PlayerRespawn 移交检查点。该处此前误接的 EndingEntrance 停用；玩家此时尚未到雨关获得触觉，不应检查结局四感官资格。雨关后的真正结局入口保持原条件与原 EndingScene 接线。

EndingEntrance 对禁用状态和已经远离的旧碰撞回调立即返回，缺感官提示只在已解锁集合变化后允许再次显示；已有剧情队列未结束时不插入。不要再通过历史 Level04EndingSetup 将嗅觉迷宫出口改成结局门。

地下迷宫出口额外配置 LevelEnd.Required Unlocked Senses = Smell：未解锁嗅觉无法离开，解锁后沿原气味路径触碰出口即可传送（不要求触觉或四感官齐开）。站在出口内解锁也允许正常完成；原位置循环边界、气味路径和黑暗效果保留。旧 Level04EndingSetup 接线入口已停用以防再次误接。
