# 项目架构与资源审查

审查日期：2026-10-12。范围为当前本地源码、`GameScenes`、`Start Scene`、展开后的场景预制体、Project 资源及导入设置。**本轮只整理与提出建议，不修改玩法、场景接线、对象位置或素材 GUID。**

当前基础架构仍然合理：输入、感官状态、世界规则和表现分开；新增美术与音频大多通过适配组件接入。现阶段最值得处理的是碰撞与新图片的对应关系、表现层重复职责、少数逐帧重复计算，以及资源与场景的组织方式。没有必要在 21 天 Jam 中重写整体框架。

## 1. 当前规模与检查结果

| 项目 | 当前结果 | 如何理解 |
| --- | --- | --- |
| 自有 Scripts | 122 个 C# 文件 | World 43、Opening 18、Player 17、UI 16、Audio 12、Senses 10、AI 6；包含数据类型与辅助类，不等于 122 个挂载组件 |
| GameScenes 层级 | 695 个对象、29 个根、最多 8 层 | Unity 打开后展开的快照，包含编辑期生成的开场图形；不是同时运行/渲染数量 |
| Start Scene 层级 | 59 个对象、5 个根、最多 5 层 | 标题、设置、存档 UI 和音频 |
| 游戏场景渲染 | 195 SpriteRenderer、55 MeshRenderer、10 LineRenderer、30 TilemapRenderer | 组件数量不是 Draw Call；显隐、材质和摄像机剔除会影响实际提交 |
| 游戏场景灯光 | 48 Light2D、2 Volume | 第一关两组表现；两控制器的灯引用没有交集，不是同一盏灯被重复配置 |
| 玩法对象 | 25 EnemyBrain、2 DarknessWatcher、5 NPC、3 箱子、5 压力板、5 门、1 蓄力、1 密码终端 | 暗视觉组件与 EnemyBrain 组合，不能直接把两者数量相加当怪物总数 |
| 音频对象 | 130 SoundEmitter、29 WorldAudioRelay | 大多是事件源，不是 130 个 AudioSource 同时播放 |
| 存档标识 | 17 个 SaveIdentity | 非空且互不重复 |
| 场景脚本及对象引用 | 未发现 Missing Script 或失效的序列化引用 | 可选字段为空、运行时补引用不算失效；不代表每个参数都正确 |
| 资源身份 | 未发现重复 GUID 或缺少对应 meta 的源文件 | 保持现有 GUID，不能因整理而重新导入替换身份 |
| Build Settings | Start Scene → GameScenes | 其余测试/导入场景未列为启动场景 |

当前完整类图见 [CurrentArchitecture.md](CurrentArchitecture.md)，逐文件索引见 [CodeInventory.md](CodeInventory.md)。本报告中的数量取自审查快照，后续编辑可能改变。

## 2. 代码职责与耦合

### 应保留的职责边界

- `PlayerInputReader → PlayerController → ActorMotor2D`：输入、限制条件、物理移动分开。按钮与数字键共用切换入口。
- `SenseController + SenseState`：感官唯一状态源。关闭感官限制接收/交互，不停止整个世界。
- `EnemyBrain + IChaseTarget + ActorMotor2D`：追逐决策复用移动；`VisionLink` 与 `DarknessWatcher` 提供不同目标规则。
- `Health → PlayerRespawn`：死亡、重试、检查点、传送集中处理；存档通过它恢复位置，不能另写一套复活。
- `SoundEmitter → SoundField → HearingSensor → HearingPresenter`：世界声源与玩家接收分离。新 `MusicManager/SfxManager` 负责配乐和反馈，不应代替需要方向短弧的世界声音。
- `PlayerAppearance` 控制显隐与尺寸，`PlayerWalkAnimator` 只控制 Sprite 帧；美术不写碰撞与移动。
- 门/压力板/蓄力/密码终端保留规则，UGUI 和声音监听状态。机关不直接依赖存档菜单。

### 重复职责与建议

| 位置 | 已观察到的情况 | 建议与优先级 |
| --- | --- | --- |
| `PropAppearance` 与 `CartoonCourtyardMechanismVisual` | 都读取机关状态、隐藏白盒图、显示新图；前者逐对象，后者同时管理第一关门和板 | P2：后续合并为可配置的小型机关表现组件。先保留第一关开门图片与固定偏移，不能简单删掉其中一个 |
| `WorldVisualGroup`、`VisionLink`、各 Appearance | 同一显示结果由 `enabled`、`forceRenderingOff` 和部分 `SetActive` 共同决定 | P1：先明确属性所有者。规则写实体状态，视觉门控写渲染可见，动画写 sprite。当前适配依赖 LateUpdate 600/610 顺序，不宜继续增加更晚的脚本补救 |
| `PlayerWalkAnimator` 与 `FourDirectionAnimator` | 都计算实际位移与主方向，但 Animator 参数和等分量处理不同 | P2：可提取小的纯方向计算方法；保留两个参数适配器。不要为了复用强行合并两个 Animator Controller |
| `PauseMenuController`、`PasswordPanel`、`SenseUnlockFlow` | 各自保存/恢复时间和音频暂停；当前通过条件防止重叠 | P2：若再增加模态界面，才引入小型暂停所有权协调器。当前尚未证实重复暂停故障，暂不建大型流程框架 |
| `GameplayAudioDirector` | 汇集感官、检查点、死亡、文字、标题及预留结尾音频 | P2：先去掉逐帧无效选曲工作，保留只读适配边界；结尾实际接入时再拆，不让它负责转场或结束游戏 |
| `GameSaveController.Awake` | SaveIdentity 按场景过滤，Door/Charge 搜索未过滤场景 | P2：当前单游戏场景可用；未来 additive 加载时补同场景过滤，避免保存另一场景机关 |
| 编辑器接线工具 | 安装/迁移工具与验证工具都放在 `Tests/Editor`；部分迁移工具常驻轮询请求文件并监听日志 | P2：安装工具归 `Editor/Setup`，审查归 `Editor/Audit`，测试留 Tests。自动轮询应仅在明确工作期间启用 |

不建议为了目录整洁迁移所有命名空间、引入通用事件总线、DI、Addressables 或拆成大量 asmdef。当前先保证规则稳定和容易定位配置。

## 3. 场景连线与实际配置

| 对象/链路 | 核对结果 |
| --- | --- |
| `Level Flow` | 引用玩家、Opening Sequence、Opening Prelude、相机和唯一 Walls 轮廓；当前 `_skipOpening=true` 是编辑器测试配置。标题新游戏通过 SaveSession 覆盖为播放，继续覆盖为跳过，不能误判为新游戏必定跳过 |
| `PlayerRespawn` | 当前点 `Level Flow/respawn/Player Respawn Point`；显式数组只有两只旧怪物，但 Awake 会补收集同场景怪物，暗视觉自行复位，不是漏接其余怪物 |
| 7 个 `LevelEnd` | 都接入同一个 PlayerRespawn，目标分布在 respawn1～4 子点；多出口到同一点允许，不应当成重复组件删除 |
| `new set` | 一次性 RespawnPointTrigger，目标为根对象 `respawn (1)`；只改检查点、不传送 |
| `GameObject` | 双压力板蓄力装置，引用子板 A/B 和自己的 Door。两块板的 Door 均为空，符合只由装置开门的规则 |
| 音乐房间绑定 | 五区绑定 respawn～respawn4，第二区额外绑定 `respawn (1)`；Matches 接受点位是绑定根的子对象，所以绑定父对象而出口指向子对象没有矛盾 |
| 暗视觉怪物 | 两个实例由 DarknessWatcher 判断致死，没有 ContactAttack 是有意设计；不能机械补上，否则未激活也可能造成接触死亡 |
| 标题音频 | GameplayAudioDirector 的玩家引用为空，标题使用 titleOverlay 分支；不是忘记接玩家 |
| 旧 Background Music | 两场景旧 AudioSource 均禁用；对象和 AudioVolumeSource 仍存在。可后续归档，不构成当前双重背景音乐证据 |
| 第一关灯光 | CourtyardSunlight 引用 34 盏，CourtyardSunShafts 引用另外 14 盏；灯引用不重合，但视觉开启时第一组仍逐帧更新灯斑，应采样远离庭院时的开销 |
| 旧白盒图 | 部分仍 enabled，由适配脚本在运行时隐藏；编辑模式看见旧图不能直接判定运行时叠图，但会增加摆放歧义 |

### 优先核对的配置问题

**P1：第五关门的防夹范围没有完整包住碰撞体。**

位置：`GameObject/Door`。Unity 导出的世界 AABB：Blocker 中心约 `(196.22,27.21)`，半尺寸 `(1.78,0.27)`；Clearance 中心约 `(196.25,27.16)`，半尺寸 `(1.72,0.37)`。防夹区 X 两端未完全覆盖门，左侧缺口更明显。`Door` 明确要求 Clearance 完整覆盖并留余量；`ActorOverlapArea` 只检查 Clearance。当前蓄力门最终永久开启，降低了正常通关中再次关门的风险，但配置仍不适合作为可重复开关门的模板。建议只调整 Clearance 的中心和尺寸，保留门位置/碰撞尺寸；不直接把所有 Transform 重置为 1。

**P1：8 个 Trap 的致死碰撞范围与新图片差异明显。**

`World/Room Grid/Walls/Trap` 及副本根缩放约 `5.4283`，圆碰撞半径世界值约 `1.19`；Body 图片世界半宽/半高约 `0.44/0.61`。该组仍为 Dynamic Rigidbody2D、ActorMotor2D 的 MoveSpeed=0，带 EnemyBrain、VisionLink、Animator、接触致死及多种声音中继。玩家可能在图像外很远就死亡；这是实际几何差异，是否有意保留大危险范围需要试玩确认。建议先用 Collider Gizmos 对照图片：若本意是静止接触陷阱，后续精简追逐/脚步组件并同步可见危险范围；若它应是怪物，确认速度为零是否正确。不能仅因名字叫 Trap 就擅自改为静态刚体。

**P2：根 Grid 留有空 Tilemap。**

`Grid/Tilemap` 的 `GetUsedTilesCount()` 为 0；不带当前 Walls 的合并碰撞职责。建议确认是临时画布后再删除或移入编辑草稿组，当前未删除。

## 4. Hierarchy 的父子关系、位置和缩放

8 层嵌套本身不是性能结论。更明显的问题是**父对象名称与实际职责不一致，以及物理实体依附在用于绘制墙的对象下**。

| 现状 | 问题或合理原因 | 整理建议 |
| --- | --- | --- |
| NPC、巡逻怪物、Trap、门挂在 `World/Room Grid/Walls` 下 | 编辑/禁用墙体容易连带整套玩法；动态刚体也会受父变换影响 | 实体移至对应关卡 Entities/Mechanisms，墙保留 Tilemap、合并碰撞、轮廓反馈；父级不随意缩放 |
| 第一关机关规则在 Walls 下，图片在 Integrated Presentation 深层 | 查找一个机关的逻辑和图像要跨两棵树 | 后续让机关自身拥有 Visual 子对象，主题美术只提供资源；首轮不改变引用 |
| 第五区怪物、`GameObject`、`new set` 分散在根 | 不知道属于哪关，容易误删/误复制 | 先命名 `L05_DualPlateCharge`、`L02_CheckpointTrigger` 等，再分组 |
| `World=(-4.54,19.72)`，Room Grid 世界位置 `(-4.79,19.47)` | 当前碰撞布局的既有偏移 | 不归零，改动会移动碰撞与出口 |
| Integrated Presentation 本地 `(4.54,-19.72)`，世界 `(0,0)` | 有意抵消 World 偏移；五区 Artwork Grid 与碰撞 Grid 世界位置匹配 | 保留；整理父级必须保持世界变换，否则美术整体错位 |
| Door/Visual 多层非单位缩放 | 部分用于把新图片匹配旧占位图；碰撞有独立尺寸 | 后续新预制体根使用单位缩放、仅 Visual 调整图片。既有实例需要先记录世界 bounds 再迁移 |
| `respawn (1)` 缩放约 0.726 | 纯 Transform 重生点的位置决定落点，不自动缩放玩家 | 可统一为单位缩放提升可读性，但须先检查子对象是否依赖其缩放 |
| Canvas 在批处理快照中缩放约 0.3849 | Screen Space CanvasScaler 随窗口尺寸产生的值 | 不当作世界对象错误缩放，不手动改成 1 |
| Patrol Points 是移动怪物的兄弟对象 | 点位不会随怪物移动 | 保留这一关系；分组时不能拖到 Watcher 子级 |

建议的逻辑分组如下；这是后续整理方案，不是已修改的场景。新增组织父级应保持单位缩放，并保留子对象世界位置、旋转、缩放和序列化身份。

```text
GameScenes
├─ Systems                  Level Flow / Sound Field / Player Scent Trail / Presentation Audio
├─ Player                   保留逻辑根和 Character Sprite
├─ Main Camera
├─ Opening                  原开场对象与符号
├─ World                    仍为开场统一启用的世界根
│  ├─ Collision             当前 Room Grid / Walls 合并碰撞，不急于拆图
│  ├─ Artwork               五区静态瓦片、背景、纯装饰光效
│  └─ Levels
│     ├─ L01_Courtyard      Entities / Mechanisms / Transfers
│     ├─ L02_SnowGarden
│     ├─ L03_SnowCave
│     ├─ L04_Rain
│     └─ L05_StarNight
├─ Checkpoints              初期保留现有点位父子身份及音乐绑定
└─ UI                       Game HUD / Screen Text / Opening Prelude / EventSystem
```

重分组并非纯美化：`LevelFlow` 会禁用/启用 World，`GetComponentInParent`、`GetComponentsInChildren`、音乐点位 `IsChildOf` 等逻辑依赖层级。移动根上的怪物进 World 会改变开场生命周期，必须单独验证。不要把“整理层级”与“修改启用时机”混在一次批量拖动中。

## 5. 性能检查

以下区分已经存在的重复工作与需要测量的候选项。本次没有 CPU/GPU Profiler 或目标平台帧率数据，不能给出 FPS 提升承诺。

| 优先级 | 证据 | 建议 |
| --- | --- | --- |
| P1 | `WallContactPresenter.LateUpdate` 先取 RequiredPointCapacity 再 WriteContactSpan，两次进入 RefreshPaths；WallOutline 即便形状未变也转换所有路径点，之后遍历全部边找最近线段 | 缓存世界路径、周长和边长，形状/Transform 改变时才重建；同帧刷新一次。再根据采样决定是否需要路径 bounds 粗筛。保持合并墙无拼接线的行为 |
| P1 | 场景弹丸间隔 0.02～0.05 秒，寿命 12 秒，上限 1000，生成间距仅 0.05；每颗做沿途物理检测并实例化/销毁 | 先采样 AliveCount 和 Physics2D/GC，再调整预算。按平均间隔、不碰障碍估算约 343 颗，实际受帧间隔、碰撞、采样失败影响；不是实测数量。需要时加入对象池，不关闭无视觉下的模拟 |
| P1 | `GameplayAudioDirector.UpdateRoomMusic` 每次 LateUpdate 拼接 `index + ":" + id`，之后才判断相同状态 | 缓存上次房间索引与曲目 ID，状态未变直接返回；仅需很小改动。不必先建立全局事件系统 |
| P2 | 48 个灯、透明光束/雾层、2 Volume，以及多层 Tilemap | 用 Frame Debugger 看灯覆盖、blend style、透明过绘；纯表现可按摄像机/区域停更。不要将隐藏图像与禁用怪物/机关混用 |
| P2 | ScentTrail 当前寿命 1000 秒/容量 2048，SmellPresenter 开启时每帧遍历旧迹和固定线索，最多 8192 显示粒子 | 保留用户设置的长记忆；优先缓存静态气味路径采样与屏幕范围计算，仅绘制范围内记录。容量不是必须削减的第一项 |
| P2 | PropAppearance 每帧复制原图片状态并写 forceRenderingOff；第一关专用表现也逐帧换图/跟随位置 | 门/板事件驱动状态更新，移动物体仅更新必要位置；14 个组件当前不是已证实的主要耗时 |
| P2 | 多种角色声音源和29个中继 | 关注事件频率、场容量和实际 voices，不按130个组件推断130路混音。Hearing 的定位声道与 Sfx 的反馈声道分别预算 |
| P3 | 少量 OnGUI 提示与 UGUI 混用 | 后续迁移生命/噪声/嗅觉/蓄力提示到已有 UGUI，统一字体/分辨率；优先是维护一致性，不宣称能显著提升性能 |

值得保留的优化：大量物理查询与粒子使用可复用缓冲；旧怪物重生列表在 Awake 收集一次；音乐已有选曲去重；世界隐藏主要作用在 Renderer；感官状态没有复制成多份。

### 建议采样场景

按独立场景操作记录 CPU 主线程、GC Alloc、Physics2D、Draw Calls/SetPass 和 GPU 时间：无视觉沿复杂墙角移动；弹幕持续运行超过 12 秒；往返嗅觉迷宫使旧迹达到容量；第一关开视觉同时显示雾和灯；第五区多个怪物追逐。比较开/关感官前后而不改变世界逻辑，才能定位表现开销。

## 6. Project 分类与各类资源

Assets 源文件约 **492.9 MiB**（不含 meta/Library）；这不是包体或运行内存。主要资源：520 PNG、107 音频、24 AnimationClip、3 Animator Controller、16 Prefab、10 Scene、27 Material、22 Shader。

| 资源类别 | 当前情况 | 优化建议 |
| --- | --- | --- |
| 字体 | `Art/fonts` 约167.9 MiB；JP 静态字体资产131.45 MiB，SC 33.82 MiB；两者都在主场景静态引用闭包中 | 优先按实际中文/日文文案整理字表，检查 atlas 数量、尺寸和 fallback 必要性；保留缺字覆盖。不能直接删 JP，它是已接入的补字库 |
| 音频 | Imported约99.4 MiB、Generated约13.3 MiB；导入设置已有12个 Streaming、9个 CompressedInMemory、86个 DecompressOnLoad | 分类已做，不必一刀切。长 BGM 流式、短频繁音效解压、环境循环按CPU/内存权衡；当前全部 preloadAudioData=false，首次播放加载延迟需要实机试听。声音方向依赖有意义的声像，不盲目强制全部 mono |
| 人物图片 | 两张7.07 MiB PNG像素完全相同，但 PPU分别5632/1024、压缩配置不同；本地 PlayerWalk 仍被动画引用 | 保留本地 GUID/切片/尺寸；导入来源图可归档。原图4096×5632、默认 maxTextureSize=2048，实际平台覆盖与画质应在目标平台确认 |
| 瓦片 | 旧庭院5种图片各有多个完全相同的像素副本，但不同路径/PPU可能表达不同规格 | 先确认现用 Tile 及 PPU，再迁移引用；不要用哈希相同直接自动删除 |
| 雪地 | 第二/三区雪地图片像素相同，两张均被引用 | 可合并到共享环境纹理，重定向 Tile/Material 后再移除副本；收益小于字体和场景整理 |
| 场景 | GameScenes YAML约65 MiB；五份 `_IntegrationSources` 场景约67.4 MiB | 后者是接入来源，不是游戏流程入口。归档原场景而保留来源信息，能减少工程噪声；是否减少包体要看 Build Report，不能相加当作运行负担 |
| UI | `ui_symbol`、`Art/UI/EmergenceV18` 与其他旧 UI 并存，UGUI Sprite Swap与新皮肤共用 | 收敛至 Art/UI 下按用途分组，保留 Button 的各态Sprite映射；仅确认不用的示例大图进入 Archive |
| Prefab | 规则预制体与场景追加表现并存，复制时可能没有新增美术/音频覆盖 | 先把当前正确的怪物、箱子、门整理成可复用 Variant；SaveIdentity必须在实例上唯一，不能把重复ID批量传播 |
| Animation/Animator | 24个动画资产、3个Controller；玩家与怪物的参数名不同，当前分离有理由 | 保留玩家切片GUID、5 FPS和播放速率；按角色归档Controller与Clip。替换图片时只绑定Sprite曲线，不给动画加入根Transform或Collider曲线 |
| 材质/Shader | 既有主题内材质又有 Materials 根；透明装饰多 | 保留主题相关材质近邻，公共材质才收敛；复用材质资产、避免无意实例化。材质数不是 Draw Call 数 |
| 参考图片/GIF | 人物四方向预览、旧原图、Reference 与可运行资源混放 | 参考与制作源可归档；先核查编辑工具是否硬编码路径，避免接线工具失效 |

发现 **7 组像素/文件完全重复的图片**，这不等于7组可立即删除资源。已做从两张正式场景出发的 GUID 文本递归核对：描边人物来源副本、CourtyardSizes 多个尺寸副本没有出现在该静态闭包；两张雪地均在闭包。该检查不能覆盖 Unity 隐式包依赖、Resources 自动收集、编辑器路径加载和未来计划使用，不作为自动删除依据。

### 建议目录

```text
Assets/
  Scripts/                  保留现有 Player Senses AI World UI Audio Opening
  Editor/
    Setup/                  后续归拢一次性接线/迁移
    Audit/                  审查与只读导出
  Tests/Editor/             有断言的检查
  Art/
    Characters/             Player 与敌人，保留动画资源身份
    Environments/           后续收敛重复的 Level01/SunlitCourtyard 等命名
    UI/                     SenseIcons / Menus
    Fonts/                  消除 fonts/fonts 的重复层
    Shared/                 真正跨主题复用的贴图与材质
  Audio/                    保留 Imported / Generated / Libraries
  Prefabs/                  规则实体与主题变体
  Scenes/                   两个正式场景；测试场景单独分类
  Settings/                 保留项目设置资产
Docs/                       架构、接线、审查
```

以上是渐进整理目标，**不要求立即搬动现有全部资源**。`Audioi` 与 `Audio`、`Level01` 与 `SunlitCourtyard`、`UI` 与 `ui_symbol`、`fonts/fonts` 是首批应统一的命名。移动通过 Unity 保留 meta；同时更新编辑器脚本硬编码路径与文档。对于需要复现迁移的来源场景，先留归档再清理，不混进正式场景列表。

## 7. 实施顺序与验证范围

1. **配置核对**：门的防夹包围、Trap 的危险边界；这一轮只输出位置与原因，未改变用户摆放。
2. **小范围代码优化**：WallOutline 缓存和选曲字符串去重，分别验证接触线连续性、传送后轮廓、切感官/死亡/换房选曲。
3. **测量再调预算**：弹丸、灯光、气味和透明材质；不改变核心感官规则来掩盖开销。
4. **整理维护成本**：先给根对象/关卡组命名，再逐组保持世界变换调整层级，最后整理资源路径和Prefab；不要一次同时做全部。
5. **最终构建核对**：Build Report区分源资源、实际包体和加载内存；完整走新游戏、继续、重试、返回标题与五区机关。

本次完成源码/导入配置扫描、Unity批处理场景导出、序列化引用和存档ID检查。初次导出已成功并编译审查工具；补充 AssetDatabase 依赖导出的再次启动遇到工程占用，未强制关闭编辑器或删除锁文件，改用静态GUID闭包辅助核对。当前最终工具增加了手动入口防护和依赖导出字段，未再次完成Unity编译验证。未运行 Play Mode、性能采样或发布构建，不能据此声称完整玩法或性能已通过。

本轮新增 `Assets/Tests/Editor/ProjectAuditReport.cs`：仅编辑器手动工具，依赖 UnityEditor 的场景、序列化与资源 API；没有运行时对象、不需要 Inspector 接线。菜单 `Perception/审查/导出场景层级与引用（只读）` 将结果写入忽略提交的 `Logs/ProjectAudit/scenes.json`，不保存场景。它会临时打开尚未加载的场景，编辑期 ExecuteAlways 脚本仍按Unity生命周期执行；在非Play状态使用。没有新增后台轮询。
