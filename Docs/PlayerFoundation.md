# 玩家输入移动与感官状态基础

第一阶段已实现独立的输入、命令分发、2D 刚体移动和四种感官状态。保留现有开场演出与场景；两套控制暂不接管彼此。当前感官开关仅改变状态，不隐藏画面、不影响声音与碰撞，后续由具体玩法组件读取。

## 运行验证场景

1. 等待 Unity 编译完成，打开已生成的 `Assets/Scenes/PlayerFoundation.unity`。如需新副本，菜单 `Perception > 创建玩家基础验证场景` 会先询问是否保存当前有修改的场景，再创建独立测试场景；同名场景已存在时自动使用新名字，不覆盖。
2. 场景包含正交摄像机、白色玩家和四面碰撞墙。玩家根对象已挂载并接好所有基础组件。进入 Play，点击 Game 窗口获得焦点。
3. 使用 WASD 或方向键移动，松开停止；斜向与直向速度相同，玩家应被墙挡住。
4. 选中 `Player Root`，查看 `SenseController` Inspector。初始四种感官均未获得，按数字键 1～4 不应解锁。
5. 在运行时 Inspector 点击某种感官的“解锁”，其状态变为已获得但关闭。回到 Game 窗口，按 1 视觉、2 听觉、3 触觉、4 嗅觉切换；按住不会反复切换，可以同时开启多个。
6. 禁用 PlayerController 应立即停止移动；重新启用后重新采样输入。切换窗口、暂停和停止播放后检查没有残留移动。
7. 退出 Play 后使用菜单 `Perception > 验证玩家基础` 运行状态、事件与刚体速度检查。它不代替真实按键和碰撞试玩。

Inspector 中的初始解锁和初始开启配置只在状态第一次初始化时读取，运行时被锁定；调试按钮直接调用正式接口，停止播放不保存运行时解锁。

## 手动接入角色

在单位缩放的角色根对象上添加 `PlayerController`，Unity 会补齐 PlayerInputReader、ActorMotor2D、SenseController 和 Rigidbody2D。补上 CircleCollider2D 或合适的 Collider2D，并给子对象添加 SpriteRenderer。控制器为空的引用会在 Reset 或 Awake 中从同一对象获取，也可以在 Inspector 显式指定。

Rigidbody2D 应为 Dynamic、Gravity Scale 为 0、冻结 Z 旋转，建议 Interpolate 与 Continuous。ActorMotor2D 添加时会设置默认参数，Awake 再确保无重力与冻结旋转；发现非 Dynamic 刚体会报错并停用移动组件，不悄悄改变用户选择的刚体类型。移动速度在 ActorMotor2D 上调整，默认每秒 4 个世界单位。

现阶段不要把它挂到 `OpeningSuspendedDiamond` 的演出对象上。该演出独立控制位置和镜头；后续接管需要明确的控制权移交，避免同一对象被演出与刚体同时驱动。

## 代码职责

| 类型 | 职责 |
| --- | --- |
| PlayerInputReader | 通过旧版 Input Manager 读取方向轴与 GetKeyDown，生成输入快照；按键可在 Inspector 配置 |
| PlayerInputFrame | 保存单次输入的方向与感官切换请求；限制方向长度，保留模拟输入的小幅度 |
| PlayerController | 在 Update 调用 ReadFrame 并分发命令；统一处理暂停、失焦和禁用时停止 |
| ActorMotor2D | 保存移动意图，在 FixedUpdate 设置 Rigidbody2D.velocity；不依赖玩家输入，后续 AI 可直接复用 |
| SenseKind | 四个感官的位标记；None 和 All 只用于集合配置，单项操作不接受组合值 |
| SenseState | 无 Unity 依赖的状态模型；保证开启集合始终属于解锁集合 |
| SenseController | 唯一运行时修改入口，初始化、查询、解锁、切换与变化通知 |
| SenseChange | 只读事件数据，包含感官及解锁、开启状态的旧值与新值 |

输入组件不自行运行 Update，由控制器在自己的 Update 中同步读取，避免“输入先更新还是控制先更新”的隐性顺序。一次性切换仅在这一帧处理，物理更新只消费移动方向。velocity 已是每秒速度，不再乘以 fixedDeltaTime。

ActorMotor2D 目前每个物理帧覆盖主动移动速度，适合直接响应的俯视角角色；未来加入击退时需要明确叠加外力的方式。它不负责关闭触觉后的碰撞过滤，当前墙壁阻挡始终有效。

## 感官接口示例

```csharp
// 获得和开启是两个独立动作，教学流程可以按需要组合。
senses.Unlock(SenseKind.Vision);
senses.TrySetEnabled(SenseKind.Vision, true);

// 已解锁才允许切换；失败返回 false，不改变状态。
bool accepted = senses.TryToggle(SenseKind.Hearing);
bool canSee = senses.IsEnabled(SenseKind.Vision);
```

`Unlock` 仅在首次解锁返回 true；`TrySetEnabled` 在已解锁且请求有效时返回 true，即使值没有变化；只有实际变化才触发 `Changed`。未解锁的设置返回 false；None、All、组合值或非法枚举用于单项查询或修改时抛出 ArgumentOutOfRangeException，以便暴露调用错误。

订阅 `Changed` 的组件应在 OnEnable 读取完整当前状态并订阅，在 OnDisable 退订。事件发出前状态已更新；不要在回调中反复切换同一感官造成递归。

`SenseRules`、CanEmit 等通道许可和呼喊、交互输入将在相关机制实际加入时实现，本阶段不猜定这些规则。默认按键是原型配置，不代表最终发布映射。

## 已执行的验证

- 使用本机 Unity 2022.3.62f3 程序集分别编译运行时代码和编辑器代码，通过。
- 在隔离临时 Unity 工程中执行 `PlayerFoundationChecks.Run`，状态、事件、输入幅度与刚体速度检查通过，批处理退出码为 0。
- 使用 Unity 编辑器生成验证场景与纹理精灵资产，保留 GUID 放回项目；原有开场文件未修改。
- 纯 C# 状态检查覆盖全部 256 种初始组合、连续开关、状态隔离及非法值拒绝，通过。
- 尚未执行人工 Play Mode 按键、失焦体验、URP 画面和墙壁接触试玩；请按上面的场景步骤验证。这些不由编辑模式方法调用代替。
