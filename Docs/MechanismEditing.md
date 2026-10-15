# 机关摆放与美术配置

## 当前组织方式

第一、二关的原逻辑对象仍位于 `World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关` 或 `L02 第二关` 下。保留原父级是为了不改变 Collider2D 依附墙体静态刚体的关系。

```text
Pressure Plate and Door（可整体移动）
├─ Pressure Plate：检测、声音、CartoonCourtyardMechanismVisual
│  ├─ Visual：真正要编辑的压力板图片
│  └─ Legacy Visual 原状态图：保留原逻辑/声音引用，不用编辑
└─ Door：开门、声音、存档；第一关有独立换图组件
   ├─ Blocker：实体碰撞
   ├─ Clearance：防夹检测
   ├─ Visual：真正要编辑的门图片
   └─ Legacy Visual 原状态图：仅第一关保留原状态 Renderer
```

第二关门保留其原 Visual，没有替换其素材。第一关旧美术容器中仍有未关联的禁用拾取物占位，本次没有删除它；第二关已清理空的 Mechanism Visuals 分组。第五关及其他对象暂不迁移。

- 移动/旋转/缩放机关根，图片与碰撞一起跟随；移动组合根，门和压力板一起跟随。
- 只改图片的位置或大小，修改 Visual 的局部 Transform。它不改变碰撞框，进入游戏后也不会被强行重置。
- 压力板目标门和检测仍在 PressurePlate 上；Plate Idle / Plate Pressed 在同一根上的 CartoonCourtyardMechanismVisual 配置。
- 第一关门的 Gate Closed / Gate Open 在 Door 根的换图组件配置。开启图片是独立外观，Door 的原 Renderer 引用仍保留用于状态兼容。
- 新表现不要求集中放在 Integrated Presentation。WorldVisualGroup 通过引用和组件读状态控制显隐，不要求所有图片共用直接父对象。

## 新建机关

模板位于 `Assets/Prefabs/World/Mechanisms`：

- `PressurePlate.prefab`：带两态图片、检测与声音组件；拖入后在 PressurePlate / Door 指定要控制的门。
- `Door.prefab`：带门图片、Blocker、防夹区与存档组件。模板 SaveIdentity 为空，不能直接复用第一关门的 ID。

将模板放到 World 内合适的关卡分组，选中实例根，运行 **Perception → 整理 → 接线选中机关的声场与存档标识**。它连接当前场景 SoundField 和父级 WorldVisualGroup，仅为选中实例补齐空或重复的 SaveIdentity，不修改其他机关。完成后保存场景。新美术组件运行时还会从父级查找 WorldVisualGroup 作为空引用后备。

模板不是现有场景对象的替代品：场景实例未重新生成、未重新关联 Prefab，原存档 ID 和门引用保持不变。制作工具重跑不会覆盖已存在的模板；可以直接编辑模板用于后续房间。

## 实现与验证

没有新增运行时类。`CartoonCourtyardMechanismVisual` 仍读取 PressurePlate/Door 状态，只写 Sprite 与 forceRenderingOff，不写世界坐标、不调用图片 SetActive；子层级天然继承机关的启用状态，避免关闭图片把控制器一起停掉。OnEnable 缓存旧 Renderer 状态，OnDisable 还原；LateUpdate 在机关状态更新后刷新图片。

新增编辑器类 `Assets/Tests/Editor/MechanismVisualOrganizer.cs`：在 Unity 编辑器迁移图片、拆分原复合控制器、删除确认无引用的空容器，并导出独立 Prefab；不参与游戏运行、不挂场景。旧 PresentationSceneWiring 菜单转发到它，避免旧工具恢复错误结构。

```mermaid
classDiagram
PressurePlate --> Door : 原开门信号
CartoonCourtyardMechanismVisual --> PressurePlate : 只读按下状态
CartoonCourtyardMechanismVisual --> Door : 只读开门状态
CartoonCourtyardMechanismVisual --> WorldVisualGroup : 只读视觉状态
CartoonCourtyardMechanismVisual --> SpriteRenderer : 子对象换图与显隐
MechanismVisualOrganizer --> PrefabUtility : 导出独立模板
MechanismVisualOrganizer --> Undo : 可撤销迁移
```

迁移比较原组件序列化数据、世界变换及 Collider2D.attachedRigidbody，保留瓦片、物理、存档和引用。备份与结果在 `Logs/MechanismOrganization`。隔离 Prefab 检查覆盖自定义局部偏移、旋转、缩放、压板压下/释放、门开启图片及视觉开关；未进入 Play Mode 或执行构建。
