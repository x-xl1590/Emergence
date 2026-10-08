# 嗅觉与玩家气味轨迹

## 当前规则

- 玩家实际移动时始终留下气味，未获得或关闭嗅觉也记录；开启后显示尚未过期的旧迹。
- 拾取嗅觉自动开启，按 4 切换，未获得不能开启。沿用既有 SenseController、SensePickup 与输入，不新增独立开关。
- 默认每走 0.18 世界单位记录一次，15 秒逐渐消散，最多保留 512 个样本。静止不持续堆积；达到数量上限先淘汰最旧记录。
- 烟雾沿样本记录的行进方向缓慢流动，较新的更浓、较旧的更淡；实际气味位置不随烟雾漂移，不模拟气体扩散。
- 嗅觉独立于视觉，关闭视觉仍可显示轨迹。嗅觉开关用默认 0.3 秒淡入淡出，但世界数据继续老化。
- 死亡保留未过期轨迹，重生按原规则关闭全部已获得感官；再开启可查看旧迹。重生、同场景过关或返回都显式断开采样，不跨地点补线。超过单帧位移阈值的其他跳变也断线。
- 自动记录仍只记录玩家路径；另有编辑器摆放的永久气味点和路径，见 [ScentMarkers.md](ScentMarkers.md)。未加入 NPC、怪物路径或嗅觉追踪敌人，暴露风险仍待后续实现。

## 场景和 Inspector

主场景新增根对象 **Player Scent Trail** 与 **Smell Pickup**，Player 新挂 ScentTrailEmitter、SmellPresenter。拾取物为淡绿色菱形，可以直接摆放到教学位置。无需新 Layer，不修改玩家大小或地图尺寸。

| 对象 / 组件 | 配置 |
| --- | --- |
| Player Scent Trail / ScentTrail | Lifetime 默认 15 秒；Capacity 默认 512 |
| Player / ScentTrailEmitter | Trail 引用上述记录对象；Spacing 默认 0.18；Max Segment Distance 默认 2，防止未通知的大幅位置跳变补线 |
| Player / SmellPresenter | Trail、Senses、Smoke Material 已接好；Color 默认淡绿低透明度；Width 默认 0.32；Flow Speed 默认 0.1；Drift Distance 默认 0.18 |
| Smell Pickup / SensePickup | Sense = Smell；Enable On Pickup 开启 |

烟雾资源在 `Assets/Art/Scent/ScentSmoke.shader` 和 `ScentSmoke.mat`。材质以柔软的不对称透明烟团绘制粒子，无需图片；可先调整 Color 的透明度与 Width 决定浓淡。过高密度会遮挡其他反馈，建议先调颜色透明度，再减小采样间隔。

**不要将 Scent Smoke 的 ParticleSystemRenderer 加入 WorldVisualGroup**；它在运行时由 SmellPresenter 创建，只受嗅觉控制。烟雾使用世界坐标，不会跟随玩家一起平移。

菜单 **Perception → 接入嗅觉与玩家轨迹** 支持增量接线和 Undo，重复执行不重复创建拾取物或轨迹对象；修改后自行保存场景。

## 实现职责和生命周期

- `World/ScentTrail`：保存位置、方向、创建时间和样本编号，Update 清理过期记录。无感官依赖，死亡不清空。
- `Player/ScentTrailEmitter`：LateUpdate 读取 Rigidbody2D 的实际位置并按路程采样，站立、死亡、流程禁用控制时不继续产生轨迹。位置连续段独立计算，不读取嗅觉。
- `Player/SmellPresenter`：读取同一个 SenseController，LateUpdate 从有效记录和永久标记重建薄雾，玩家每个可见采样点两个紧凑烟团，固定标记保持原薄雾样式，粒子数组只初始化一次。关闭时短暂淡出后清理粒子，重新开启重建旧样本，不修改时间戳；最新轨迹优先且抑制重复位置的叠浓。
- `PlayerRespawn.Teleport`：调用 ScentTrailEmitter.BreakTrail，保证再短的流程传送也不会留下路径。Health.Revived 同样重设采样起点，不清空世界记录。
- `Editor/SmellSetup`：材质、玩家引用和拾取物增量接线；`Editor/SmellChecks`：隔离工程验证边界，不进入游戏运行时。

## 验证与试玩

`Perception.EditorTests.SmellChecks.RunBatch` 检查未获得不能开启、不可见记录、站立不堆积、真实拾取自动开启、无视觉重现旧迹、转向、关闭只隐藏、短距离传送与大幅跳变断线、死亡保留、容量淘汰和隐藏期间过期。

2026-10-06：Unity 2022.3.62f3 隔离工程无图形测试与 Direct3D 11 图形设备测试均输出 SMELL_PASS，未报告 Shader 编译错误；原有关卡传送回归输出 LEVEL_TRANSFER_PASS。已确认粒子数量与渲染器启用状态，未以这些自动检查代替烟雾观感或方向易读性验收；尚未验证目标平台构建。

手动：先不拾取嗅觉走一段折线路线 → 拾取后查看之前路径 → 关闭视觉确认淡烟仍在 → 按 4 关闭并继续行走 → 重新开启观察新旧浓淡与方向 → 按实际 Lifetime 等待确认消散 → 过关传送或死亡后确认没有横跨地图的烟带。2026-10-07 保留用户主场景的 1000 秒寿命、2048 容量及 0.14 宽度，不恢复脚本默认值。粒子烟雾观感、方向易读性与最终平台表现仍需实际试玩调整。

## 转弯尖刺修正（2026-10-07）

玩家烟团不再随采样方向旋转成长条，显示尺寸补偿材质纵向衰减，使轮廓接近圆形。Drift Distance 对玩家轨迹的实际漂移上限为 Width × Mist Spread × 0.2，保留微弱方向流动，避免旧方向的烟片伸出转角。仅修改 SmellPresenter 的显示层；采样位置、寿命、容量、固定标记和场景参数不变，无需重新接线。SmellChecks 增加转弯后粒子形状与偏离采样位置的约束检查。
