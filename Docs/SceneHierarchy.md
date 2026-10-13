# 场景层级与配置入口

2026-10-12：已整理 `GameScenes`。本轮仅整理层级、命名和编辑器配置入口，没有移动 Project 素材、修改碰撞尺寸或改变玩法参数。`Start Scene` 保持原状。

## 快速找配置

第一、二关机关配置直接选择 Room Grid 原逻辑机关：图片在自身 Visual 子对象，换图组件在机关根，移动/旋转/缩放自然跟随。不再到 Integrated Presentation 找压力板或第一关门的图片。第二关门保留原 Visual，详见 [MechanismEditing.md](MechanismEditing.md)。

打开 Unity 菜单 **Perception → 整理 → 场景配置导航**，选择分类，再点 **定位配置**。Inspector 显示原对象的组件，并非另一份配置；窗口可像 Console 一样拖到编辑器侧边停靠。

| 想调整什么 | 导航分类 | 主要组件 |
| --- | --- | --- |
| 是否跳过开场、自动撞墙 | 开场与流程 | LevelFlow |
| 开场诊断文字、黑幕独白、按 W 提示 | 开场与流程 | OpeningPrelude |
| 开场镜头和飞行 | 开场与流程 | OpeningSequenceController、OpeningSuspendedDiamond |
| 移速、感官开关、玩家图像 | 玩家与感官 | ActorMotor2D、SenseController、PlayerAppearance |
| 各关重生位置、死亡提示 | 重生与传送 | PlayerRespawn、RespawnHint |
| 出口目标、仅更新检查点 | 重生与传送 | LevelEnd、RespawnPointTrigger |
| 追逐、巡逻、NPC 文案 | 怪物与NPC | EnemyBrain、PatrolRoute、DarknessWatcher、SingingNpc |
| 密码、门、压力板、蓄力 | 机关与箱子 | PasswordTerminal、Door、PressurePlate、DualPlateCharge |
| 弹幕密度、听觉危险、气味线索 | 区域与气味 | AmbientProjectileEmitter、HearingNoiseArea、ScentMarker |
| 字幕速度、暂停与存档 UI | 界面与字幕 | ScreenTextPresenter、PauseMenuController、SaveMenuController |
| 各关配乐、音效素材和声源 | 音乐与世界声音 | GameplayAudioDirector、MusicManager、SfxManager、SoundEmitter |
| 灯光、机关换图、撞墙金线 | 美术与灯光 | CourtyardSunlight、PropAppearance、WallContactPresenter |

## 当前根层级

根对象从 29 个收拢为 8 个入口：

```text
GameScenes
├─ 00_Systems 系统配置
│  ├─ Level Flow                       开场流程、重生与存档
│  │  └─ respawn、respawn1～4           原五关起点，保留内部父子关系
│  ├─ Sound Field
│  ├─ Player Scent Trail
│  ├─ Presentation Audio               音乐/音效和反馈适配
│  └─ Checkpoints 额外重生点
├─ 10_Opening 开场演出
│  ├─ Opening Sequence
│  ├─ Opening Suspended Diamond
│  └─ Sense Unlock Presentation
├─ Player
├─ Main Camera
├─ World                               保留原开场统一启用边界
│  ├─ Room Grid
│  │  └─ ALL_碰撞墙_全关卡               原 Walls，合并碰撞与撞墙金线
│  │     ├─ Contact Gold
│  │     └─ Static Interactions 静态交互
│  │        └─ L01 / L02 / L05          门、NPC、部分拾取物
│  ├─ Integrated Presentation          保留五区美术内部结构
│  ├─ 20_Levels 关卡玩法
│  │  └─ L01～L05                      怪物、箱子、出口、气味、弹幕等
│  └─ 90_Legacy 停用占位图
├─ 40_Independent 常驻区域
│  └─ 按位置所属关卡分组                 原来位于场景根的玩法对象
├─ 50_UI 界面
│  ├─ Game HUD
│  ├─ Screen Text
│  ├─ Opening Prelude                  Canvas 黑幕和前置字幕
│  └─ UI EventSystem
└─ 90_Legacy 保留旧对象
   ├─ Background Music                原音源仍禁用
   └─ Grid                            保留空 Grid 容器，旧 Tilemap 已删除
```

关卡下只创建有内容的分类：`10_Enemies` 怪物、`15_Traps` 接触陷阱、`20_NPC` 对话、`30_Mechanisms` 机关、`35_Boxes` 箱子、`40_Pickups` 感官拾取、`50_Scent` 气味、`60_Transfers` 出口与检查点、`70_Areas` 区域与弹幕。

第五区上方、Y 大于 45 的现有独立敌人归入 `L05_Upper 上方附加区域`。这是摆放位置的编辑分组，不增加关卡判定或存档区域。组织工具按当前五区坐标分类，只用于这次布局；未来搬动关卡后不要把这一规则当作运行时房间系统。

## 两处重要命名

- `new set` → `40_Independent 常驻区域/L02 第二关/60_Transfers 出口与检查点/L02_CheckpointTrigger 更新重生点`。
- `GameObject` → `40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力`。

旧对象名中用于编辑器接线的 `World`、`Level Flow`、`Presentation Audio`、`respawn` 等保留。存档 SaveIdentity、对象 fileID、Prefab GUID 都没有重建。音乐识别检查点的原父子关系保留，相关音频接线工具改为场景内递归查找，避免整理后再运行时错误创建第二套音频根。

## 为什么仍有静态交互放在 Walls 下

原来的部分 NPC、门、压力板和拾取物没有独立 Rigidbody2D，其 Collider2D 归属于父级 Walls 的静态刚体。单纯拖到 World 下会改变 `attachedRigidbody`。本轮将它们归入 Walls 下清楚命名的静态交互分组，以保持物理关系。

拥有独立刚体的普通怪物、巡逻怪物和接触陷阱已移出 Walls。巡逻路线整体搬动，Patrol Points 与怪物依然是兄弟节点。

同样，原先独立于 World 的听觉区域、嗅觉拾取、矩形循环、暗视觉怪物和蓄力装置放在 `40_Independent` 中。不能为了目录统一将它们全部塞进 World，否则 `LevelFlow` 在开场关闭 World 时会改变这些组件的生命周期。

## 位置与缩放约定

组织父节点采用单位缩放；移动旧对象时保持世界变换。World 的既有位置偏移、美术 Grid 对齐、机关子图片缩放和碰撞尺寸均保留，不能使用 Reset Transform 来“修正”它们。

不要禁用 `00_Systems` 或 `50_UI` 来隐藏内容；应通过已有控制器操作子面板。不要把巡逻点拖进移动怪物下面。Inspector 中参数含义仍见各系统文档。

## 新增编辑器工具及验证

- `Assets/Tests/Editor/SceneHierarchyOrganizer.cs`：场景专用的一次性整理器，使用 UnityEditor Undo、Prefab 和场景 API；保存当前编辑内容并备份，创建分组，保持世界变换，验证后保存。已有顶层分组时不重复整理。没有运行时组件或 Inspector 接线。
- `Assets/Tests/Editor/SceneConfigurationWindow.cs`：读取当前场景原组件的分类导航，仅在窗口打开时订阅 `hierarchyChanged` 刷新缓存，关闭即退订。没有新的一份玩法状态。
- 原 `PresentationIntegrationSetup` 增加整理/审查命令，复用已有编辑器入口；音频接线辅助适配新的父级，没有改运行时规则。

验证通过：原对象世界矩阵误差不超过 0.001；activeSelf/activeInHierarchy、World 归属、组件序列化配置（包含引用/存档ID）、Prefab 来源、Collider2D 的刚体归属一致。保存文件比较未删除任何原有对象 fileID；差异限于组织 GameObject/Transform、Prefab 层级覆盖、Canvas 的 RectTransform 父级与 SceneRoots。场景资源和接线检查通过。未运行完整 Play Mode 通关测试。

本次整理前完整备份：`Logs/HierarchyOrganization/GameScenes-before-20261012-172439.unity`。对应逐对象路径变更在 `changes.txt`，完整整理层级在 `hierarchy.txt`。Logs 不提交版本控制。当前编辑会话可用 Unity Undo 撤销本次分组；如之后还修改了场景，不要直接用旧备份覆盖新进度。
