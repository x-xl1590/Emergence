# 关卡出口与重生点移交

本文只描述单个关卡内部不同区域之间的传送，不加载其他 `.unity` 场景，也不重播开场。正式关卡之间已经改用 `SceneFlowController` 与 `SceneExit`，见 [独立场景流程与并行协作](SceneFlow.md)；不要把本文的 Transform 目标引用跨到另一个场景。

## 当前接线

- 保留现有 `Player Respawn Point`，同时作为当前关卡开始位置和死亡重生位置，不新增起点脚本。
- `World / Level End` 新增 BoxCollider2D（Is Trigger）与 LevelEnd。Respawn 引用 Level Flow 上原有 PlayerRespawn；Destination 目前指向现有 Player Respawn Point。
- Level End 临时放在现有起点右侧 2 个世界单位，碰撞区为 1 × 1。它没有游戏内图像，选中时在 Scene 视图显示区域、目标位置与连线。最终位置与大小由关卡编辑摆放。
- 当前默认接线是“触碰此出口 → 回到现有起点”。下一关位置确定后复制一个起点并修改 Destination，即可改为下一关传送，不需要改代码。

## 两关往返配置

1. 把现有 Player Respawn Point 放在第一关起点，可重命名为 `Level 1 Start`。
2. 复制这个空对象，放在第二关安全的起始位置，命名 `Level 2 Start`。不要放在玩家的子对象中，也不要放进墙体。
3. 把 Level End 移到第一关出口，Destination 指定 `Level 2 Start`；用 BoxCollider2D.Size / Offset 调整触发区。
4. 复制 Level End 放到第二关的返回入口，Destination 指定 `Level 1 Start`。两者的 Respawn 都引用同一个 PlayerRespawn。

以后新增关卡同样操作。每个出口只持有目标起点引用，不依赖对象名称；允许多个出口指向同一起点。出口不会消耗，回程也会把重生点更新为回程目标。

起点建议位于开阔安全处，并与出口区域分开。如果起点恰好在某个出口内部，传送或死亡重生后不会马上再次传送；玩家需要先离开该区域，再进入才能触发。

## 行为与职责

- LevelEnd 仅响应正式玩家刚体的非 Trigger 碰撞体，箱子、怪物和玩家附属触发器不触发传送。
- PlayerRespawn.TryTransfer 将目标 Transform 同时用作当前位置和新的 `_respawnPoint`。目标必须在同一场景中，且不能是玩家或玩家子对象。
- 过关保留当前生命、已解锁感官和感官开关，不重置怪物、箱子、弹幕或机关。若当时正在对话，会结束对话；清除旧位置的墙体反馈和音频表现，新位置表现由原组件重新计算。
- 玩家速度与角速度归零，位置和 Z 旋转同步到起点，摄像机立即跟随且保留原构图偏移。
- 死亡仍沿用原规则：回到最后一次传送的目标起点，恢复生命、保留解锁并关闭感官，按既有列表复位怪物。箱子与弹幕不复位。
- 对同一帧的重复回调、死亡期间触发、禁用控制期间触发、空目标和旧位置残留回调均做拒绝处理。落点重叠的出口在真正离开后才重新启用。
- 当前检查点只在这次游戏运行中生效，不写存档；重启游戏仍使用场景中配置的初始重生点。

```mermaid
classDiagram
LevelEnd --> BoxCollider2D : OnTriggerEnter2D
LevelEnd --> PlayerController : 过滤玩家
LevelEnd --> Transform : Destination 关卡起点
LevelEnd --> PlayerRespawn : TryTransfer
PlayerRespawn --> Transform : 更新 CurrentRespawnPoint
PlayerRespawn --> Rigidbody2D : 清速与传送
PlayerRespawn --> PlayerCameraFollow : SnapToTarget
PlayerRespawn --> LevelEnd : 落点触发区离开后解锁
```

运行时只新增 `Assets/Scripts/World/LevelEnd.cs`。现有 PlayerRespawn 负责重生点与传送，因此不创建第二套传送管理器或起点状态。缓存玩家碰撞体，在传送时收集重叠出口，FixedUpdate 清理已离开的出口；平常不查找整个场景。

编辑器工具 `LevelTransferSetup` 提供 **Perception → 接入关卡结束点**，当前场景已有 LevelEnd 时只选中它，不重复添加；手动菜单支持 Undo、不自动保存。测试入口 `LevelTransferChecks.RunBatch` 仅用于隔离工程，覆盖真实碰撞触发、双向往返、状态保留、速度镜头同步、死亡返回新起点和重叠出口防循环；原死亡流程由 DeathRespawnChecks 回归。

2026-10-04：Unity 2022.3.62f3 隔离工程编译、LevelTransferChecks 和 DeathRespawnChecks 均通过。主场景回写前核对哈希与既有序列化对象，仅 World 的子对象列表增加出口，原有配置和 Transform 保留。尚未进行目标平台构建；出口与下一关起点的最终摆放由用户完成。

## 仅更新重生点的区域

2026-10-09：新增 RespawnPointTrigger。挂在空对象上，调整自动添加的 BoxCollider2D 并勾选 Is Trigger；Respawn 引用现有 PlayerRespawn，Destination 指定新重生点 Transform。首次有效进入只更新重生点，不移动玩家。每个区域本局只成功触发一次，死亡后仍保持已触发状态；重新加载场景恢复。不要同时挂 LevelEnd，否则它仍会执行传送。本次按要求未测试。
