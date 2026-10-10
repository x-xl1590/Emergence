# 双压力板触觉蓄力装置

## 规则

- 两个不同的现有 PressurePlate 同时按下，装置才激活；任一压力板松开、禁用或销毁，立即失活、清零进度并隐藏进度条。
- 激活且玩家实体碰撞体与矩形区域重叠，并开启触觉时增长；关闭触觉或离开区域时逐渐减少。视觉不参与判定，无视觉仍能看见激活装置的进度条。
- 默认 5 秒从空充满、3 秒从满退空，分别可调。世界暂停时进度停止。
- 满进度调用现有 Door.UnlockPermanently，本局永久开门；之后压力板失活或玩家死亡都不再关门。装置失活仍隐藏进度条并显示零进度，重新激活则显示“已完成”，不要求重复蓄力。
- 未完成时玩家死亡立即清零，死亡期间不充能。完成状态不随组件禁用/启用重置；重新加载场景重置，不做存档。

## Inspector 配置

1. 创建空对象，添加 **ChargeProgressPresenter**。Unity 会同时补上 **DualPlateCharge** 和 **BoxCollider2D**。
2. 勾选 BoxCollider2D 的 **Is Trigger**，通过 Size / Offset 或 Edit Collider 调整玩家蓄力区域；无需额外 Rigidbody2D。
3. DualPlateCharge 的 **Plate A / Plate B** 拖入两个不同压力板，**Player** 拖入 PlayerController，**Door** 拖入目标门。
4. **两个压力板自身的 Door 引用留空**。如果仍直接指向目标门，原有“任意一个压力板按下即可开门”的逻辑会绕过蓄力。压力板检测、变色和声音仍然有效。
5. **Charge Seconds / Drain Seconds** 调整增减速度；ChargeProgressPresenter 的 **World Offset** 调整进度条在区域上方的位置，**Bar Size / Fill Color** 调整尺寸和颜色。View Camera 可留空，Awake 缓存 Camera.main。

进度条是屏幕上的非交互显示，跟随装置世界位置；仅装置激活且位置在摄像机画面内时显示，不影响玩家移动。不要将区域配置成墙体实体碰撞。无需新增 Layer 或修改碰撞矩阵。

## 代码与生命周期

- `World/DualPlateCharge`：保存引用、进度与完成状态。在 Awake 缓存玩家碰撞体/感官/生命；在 OnEnable 订阅压力板和死亡事件，OnDisable 退订。FixedUpdate 顺序 75，在 PressurePlate（50）之后、Door（100）之前读取状态并更新进度。实时重叠查询避免传送或重生造成 Trigger Enter/Exit 标记残留。
- `UI/ChargeProgressPresenter`：只读装置激活状态和进度，在 OnGUI 绘制条与百分比；不管理感官、伤害或开门，因此可以单独更换表现。
- `PressurePlate`：Door 明确为可选引用；禁用时若原本按下，补发 PressedChanged(false)，让订阅装置同步清零。直接开门的既有行为不变。
- 复用 `SenseController`、`Health.Died`、`Door.UnlockPermanently`，没有新建感官状态或第二套门逻辑。

## 验证

隔离检查入口：`Perception.EditorTests.DualPlateChargeChecks.RunBatch`。覆盖单板无效、双板授权、触觉未解锁不增长、视觉无关、关闭触觉/离区回退、世界暂停、压力板禁用清零、未完成死亡清零以及完成后失活/死亡保留开门。

主场景未改动，组件及区域由用户摆放。进度条位置和观感仍需在 Play Mode 中确认，未验证目标平台构建。

2026-10-09：Unity 2022.3.62f3 隔离编译通过，输出 DUAL_PLATE_CHARGE_PASS；原压力板实体检测、多来源开门、防夹与禁用/销毁回归输出 PRESSURE_PLATE_PASS。
