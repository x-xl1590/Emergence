# 压力板与独立门

## 当前规则

压力板区域与玩家或怪物的实体 Collider2D 重叠时开门，最后一个实体离开后关门。这里的“碰撞箱”指角色的碰撞体，不新增可推动箱子。当前通过刚体上的 ActorMotor2D 识别角色，不要求触觉解锁，也不依赖视觉、怪物追逐状态或移动速度。

门洞仍有角色时延迟关闭，直到角色全部离开。已关闭的门不会因为角色靠近就自动打开。多块压力板可以引用同一扇门，任一按下即可打开。门启用时先打开，第一次物理检查确认信号与门洞占用后才允许关闭，避免出生时夹住角色。

这次交付脚本与当前场景的接线菜单，尚未将机关摆入主场景或更改瓦片布局。

## 在 Unity 中使用

1. 打开 `Assets/Scenes/PerceptionWatcher.unity`，退出 Play Mode，等待脚本编译。
2. 可先选中一个位于目标位置的场景对象，然后点击 **Perception → 添加压力板与门**。未选中对象时创建在 World 原点。操作可整体 Undo，不自动保存场景，也不会改变现有对象。
3. Hierarchy 出现 `World / Pressure Plate and Door`，其下包含 `Pressure Plate` 和 `Door`。分别移动两者。默认压力板 0.8 × 0.8 世界单位，门 0.5 × 1；这些只是占位尺寸，不改变 Grid 或现有角色尺度。
4. 在墙壁 Tilemap 中留出真实门洞，把 Door 对齐门洞。不能仅将门图片盖在墙上，否则隐藏门之后墙体碰撞仍然挡路。门两侧需要墙体，才能防止绕过。
5. 调整尺寸时，门的 `Blocker` 是实体范围，`Clearance` 是防夹范围，后者必须覆盖前者并略大。默认每边多 0.1 世界单位。可一起缩放 Door 父对象，也可以分别修改 Collider Size 和 Visual 的显示尺寸。
6. 保存场景后 Play。压力板按下变金色，门打开时图片与阻挡消失；关闭视觉时两者隐藏，但检测、阻挡和开关仍运行。

菜单使用现有 Tile32 和 TileUnlit 制作占位图形，按 Sprite 的实际尺寸计算缩放，不改 PPU。没有新增 Layer；只有 `Door / Blocker` 使用现有 VisionBlocker 层。Clearance 保持 Default 且为 Trigger，不遮挡视觉。没有修改全局碰撞矩阵。

## 组件职责与接线

| 类及位置 | 独立职责 | 引用与挂载位置 |
| --- | --- | --- |
| `Assets/Scripts/World/ActorOverlapArea.cs` | 共用实体占用检测，避免板与门各自实现查询与过滤 | 挂在 Pressure Plate、Door/Clearance；本对象 BoxCollider2D 必须是 Trigger |
| `Assets/Scripts/World/PressurePlate.cs` | 将占用转换为持续的开门信号与按下颜色 | 挂在 Pressure Plate；Door 指向目标门，Visual 指向板图片，Area 缺省时缓存本对象组件 |
| `Assets/Scripts/World/Door.cs` | 汇总信号，执行开关与防夹 | 挂在 Door；Blocker 指向子对象实体碰撞体，Clearance 指向防夹组件，Visual 指向门图片 |
| `Assets/Tests/Editor/PressurePlateSetup.cs` | 给当前场景创建已接线的一组机关，支持撤销 | Editor 菜单；自动向 WorldVisualGroup 追加两张图片 |
| `Assets/Tests/Editor/PressurePlateChecks.cs` | 隔离批处理中的物理与生命周期验证 | 不参与游戏运行 |

没有把机关行为写入 EnemyBrain、PlayerController 或 LevelFlow。怪物只按已有规则移动，恰好站上压力板时与玩家产生同样的结果。当前只有门一种信号接收器，使用直接引用，没有提前加入通用接口。

## 生命周期与物理

- Awake 缓存引用；压力板在 FixedUpdate 查询重叠并发送持续信号，门在更晚的 FixedUpdate 汇总后更新碰撞。响应通常在下一次物理步进完成，默认约 0.02 秒。
- ActorOverlapArea 复用列表和角色引用缓存，查询非 Trigger 的角色碰撞体。多个 Collider 或多个实体不会导致“离开一个就松开”的错误。停止移动不影响重量。
- 每次重新读取实际重叠，因此销毁、禁用、重生传送以及 Rigidbody2D.simulated=false 都不会留下永久按下状态。
- PressurePlate.OnDisable 撤回自己的信号；Door 清理已经禁用或销毁的来源。门禁用时保持打开，重新启用后重新检查，不残留实体阻挡。
- Door 用 Renderer.enabled 管理开关，现有 WorldVisualGroup 用 forceRenderingOff 管理视觉，两者可以同时成立，开关门不会强行显示无视觉的世界。
- 首版防夹只检测玩家和怪物，不包含未来可推动箱子；引入箱子时应统一扩展实体资格规则。

## 最短试玩步骤

1. 玩家踩板开门，离开关门；让怪物踩板，闭眼后怪物停止但板保持按下。
2. 两个角色同时接触板，移走一个仍保持开门。
3. 一人开门，另一人站在门洞中；松板不夹人，离开门洞才关。
4. 闭眼期间开关门，确认世界继续隐藏；睁眼时显示正确的门状态。
5. 在板上或门洞中死亡重生，确认旧位置的占用释放。

自动化检查不代替真实房间摆放、人工手感和目标平台构建验收。

## 本次验证结果

2026-10-04：隔离 Unity 2022.3.62f3 中完成编译，并在 Play Mode 使用真实 Physics2D.Simulate 和组件生命周期执行 PressurePlateChecks，输出 PRESSURE_PLATE_PASS。覆盖菜单接线、空板关门、实体踩板、多碰撞体、多实体交替占用、暂停模拟与恢复、传送离开、门洞防夹、禁用与销毁、多压力板信号、门的视觉遮挡、世界显隐与开关互不覆盖。

测试使用带 ActorMotor2D 的代表性实体，未在用户主场景中实际触发完整死亡重生流程；已验证该流程依赖的传送和 simulated 切换边界。没有验收真实房间布局、人工操作体验或最终平台构建。
