# 第二关进入第三关

2026-10-18按用户最新要求，删除进入第三关时自动弹出的整段狐狸演出：狐狸立绘、专用对话框、人名、四句红字诗、黑场风声/吟唱及其音乐接管均不再触发。

当前流程：原第二关出口 → 0.8秒渐黑 → 原CommitTransfer提交落点/检查点一次 → 0.8秒渐出 → 第三关正常游玩。目标RespawnTransition保留启用、背景为空、Messages为空；Chapter03Entrance引用已清空，空黑停留HoldSeconds改为0。

正式GameScenes已完整移除50_UI下专用“Chapter 03 Entrance 雪中行走与狐狸吟唱”子树：18个GameObject、71个序列化对象。只清理该子树的父级引用及目标检查点两项配置；原出口、目标Transform、地图/碰撞、SaveIdentity、原传送和音乐规则保持。

第三关地图内实际狐狸NPC的交互/吟唱/阶段剧情、三条假路坠落漫画和第一关至第二关雪行CG为独立内容，保留其原引用。共享雪行原画、狐狸Prefab、吟唱音频库和普通NPC对话UI仍供这些功能使用。旧Chapter03EntranceSequence脚本保留兼容，但正式场景没有实例或播放入口。

备份与逐对象改动清单：工作材料/20261018_删除二至三狐狸过场。移除前的演出验收记录属于历史版本，不用于当前流程验收。

实际验收：在Unity2022.3.62f3隔离副本真实Play，通过25项检查。原第二关出口请求正常衔接、同帧重复请求被拒绝，CheckpointChanged一次、PositionRevision只增一次，落点(69.48,55)保持；结束后TimeScale/Listener/物理和移动许可恢复，无自动NPC会话、无专用狐狸对话/音源实例。第一至二雪行CanPlay成立，实际狐狸和三假路坠落接线仍在。测试未保存Scene/Asset、无实际存档槽写入，运行时错误0，磁盘场景哈希不变。证据见上述工作目录Validation/remove-chapter03-entrance-report.json。
