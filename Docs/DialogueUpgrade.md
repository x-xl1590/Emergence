# 立绘对话、区域独白与六怪镜头

2026-10-14。NPC 与主角共用暂停式对话；区域只播放主角独白。主角左侧完整显示，不裁切；NPC 在右，发言方高亮、另一方变暗。E 或点击先补全当前句，再次继续下一句；没有 Esc 跳过或关闭入口。

## 如何编辑

- `50_UI 界面/Dialogue Presentation 对话演出` 的 `DialogueFlow`：配置 Player Name、Player Portrait 和需要隐藏的 HUD Canvas。主角引用项目已有透明立绘，不修改行走素材和场景角色尺度。
- 原 `Game HUD` 上的 `NpcDialogueView` 保留，显示引用改接独立 Canvas（排序 250）。左右 Image 开启 Preserve Aspect，主角整幅等比显示，无 Mask 裁剪。Characters Per Second 控制打字速度，Fade Seconds 控制面板进出。
- 每个 `SingingNpc` 的 `Portrait` 是 NPC 默认立绘，`Lines` 每项填写 Speaker（Player/Npc）、Text 与可选 Portrait。旧 Dialogue 字符串仍保留；首次迁移原文后加入用户确认的“我记住了。”主角回应。之后直接改 Lines，接线工具不覆盖自定义文案。
- 首个区域：`World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_SixWatchersDialogue 六个身影独白`。BoxCollider2D 控制范围，保持 Is Trigger。Lines 填独白，当前是可修改示例“前面……有六个身影。”；区域即使误选 Npc 仍按主角展示。
- 区域 Camera 留空表示普通独白。Requires Vision 开启时，闭眼进入不消耗，留区开眼即可播放；其他暂停中暂缓，实际离开后不会因残留消息误播。

## Timeline

选择区域下 `Camera Sequence 六怪镜头` 打开 Timeline。实际资源为 `Assets/Data/Dialogue/L01SixWatchers.playable` 和 `L01SixWatchers.anim`。

AnimationTrack 绑定同物体 Animator，通过 `DialogueCameraSequence._blend` 驱动镜头：0 秒为 0、2 秒为 1、4 秒回到 0，采用平滑切线。0 表示本次触发时记录的相机位置/尺寸，1 表示 Focus 位置及 Focus Size。起点不是固定世界坐标，移动玩家后仍能连续接管。

Hold Time 默认 2 秒，到此停住 Timeline，再显示独白。等待玩家阅读完最后一句后继续后半段，2 秒回原位置/尺寸，再交还原跟随。改变到达时间时需同步 Hold Time 与曲线峰值。Focus Size 默认 2.6；Focus 指向两列三排的 Watcher (1)～(6)，偏移给左立绘与下方文字留空间，另外两只分散怪物不在目标内。以后移动怪物时可直接移动 Focus。

PlayableDirector 使用 Manual，由 unscaledDeltaTime 推进，世界暂停仍能演出。没有引入 Cinemachine、第三方插件或新的感官规则。

### 第五关双压力板：先巡看，再对白

复用用户摆放的 `L05` 区域及其 `Camera Sequence`，不移动区域或机关。当前保存路径仍在 `World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L05`，按实际保存层级定位，不按关卡名猜路径。`DialogueTrigger.Lines` 保留用户原文，在这里修改巡看结束后的对白。

镜头的 `Focus` 直接引用双板装置左侧 `Pressure Plate (1)`，`Second Focus` 引用右侧 `Pressure Plate`；`Focus Size = 2.6`。直接引用真实机关，移动压力板后镜头目标随之更新。原 Focus 子对象保留但已不参与本段构图，无需调整它。

独立资源为 `Assets/Data/Dialogue/L05DualPlates.playable` 和 `.anim`，第一、二关共用的 `L01SixWatchers` 不改。10 秒时间轴如下：

| 时间 | 镜头 |
| --- | --- |
| 0～2 秒 | 玩家 → 左板 |
| 2～4 秒 | 左板停留 |
| 4～6 秒 | 左板 → 右板 |
| 6～8 秒 | 右板停留 |
| 8～10 秒 | 右板 → 玩家，恢复原位置与大小 |

返回后才打开原 UGUI 对白，按 E 补全文字/推进，全部读完后恢复世界与操作。移动、停留及对白期间世界持续暂停，镜头和打字机使用未缩放时间。巡看期间按 E 不跳段。完成标记仍在整段对白结束时写入，取消不消耗区域。

`DialogueCameraSequence` 增加可选 `Second Focus` 和动画属性 `Second Blend`，不新增运行时组件。第二目标为空时完全沿用原“抵达后读对白，再返回”流程；第二目标存在时自动播放完整 Timeline，`Hold Time` 不参与。`Blend` 负责离开/返回玩家，`Second Blend` 从 0 到 1 负责左板到右板；修改停留时间直接编辑本段动画曲线和片段时长。两个目标共用 `Focus Offset` 与 `Focus Size`。编辑预览也读取两条曲线。

`DialogueFlow` 只在镜头报告完整返回后进入 Reading，继续持有同一次暂停；对白结束不再请求返程。接线复用 `DialogueUpgradeSetup.InstallDualPlateCamera`，菜单 `Perception/对话/接线第五关双压力板镜头`；重复运行保留原文、位置和已创建 Timeline 曲线，场景需自行保存。`DualPlateTourChecks` 是隔离工程用编辑器检查，不挂场景。

2026-10-14：隔离 Unity 编译及 Play Mode 检查通过，覆盖真实 Timeline 两处持续停留、返回前不显示对白、返回后逐句阅读、完成标记、暂停恢复、演出禁用中断及原单目标往返。正式场景增量审计仅修改本段镜头组件和 Director 两个文档，没有增删场景对象或改动 Transform/碰撞/SaveIdentity；未执行平台构建。

### 编辑模式预览与复制复用

选中场景里的 `Camera Sequence`，点击 Inspector 底部的“打开此对象的 Timeline”，打开 Timeline 的 Preview，拖动时间轴即可在 Game 视图看到镜头移动。0 秒为当前相机位置，2 秒为 Focus，4 秒附近回到起点；编辑预览不播放台词，也不会等待阅读。关闭 Preview、切换到另一段 Timeline、关闭窗口或禁用组件都会恢复原相机位置和正交大小。保存场景时先恢复并退出当前 Timeline；保存后再次点击按钮可继续预览。

`DialogueCameraSequence.Preview.cs` 是原组件的编辑器专用 partial 部分，实现 Unity 的 `IAnimationWindowPreview`。StartPreview 记录相机，OnDidApplyAnimationProperties 在动画进度求值之后更新画面，StopPreview 归还相机；相机位置和大小登记为 AnimationMode 属性。编译重载、进入 Play 与退出编辑器也清理预览。它不调用运行时 Begin，不操作 DialogueFlow、感官、暂停或 SaveIdentity。

`Opening/Editor/DialogueCameraSequenceEditor` 是新增 Inspector，仅负责打开当前 Director、显示目标世界坐标/画面高度/时长和绑定诊断。没有新增需要挂载的运行时组件。`Tests/Editor/DialogueCameraPreviewChecks` 在隔离工程验证真实 Timeline 窗口拖动、退出与保存，以及主场景两个区域的运行时抵达和返回。

复制整个区域（含 Camera Sequence 与 Focus）后，调整触发范围、台词、Focus 位置、Focus Size 和副本独有的 SaveIdentity；相机和 DialogueFlow 继续共用，Director/Animator/Focus 应指向副本。Focus 是绝对的构图中心，不是相对移动量。相同节奏可共用动画资源；要独立调整某个区域的节奏，需要复制 Timeline 和动画片段，并同步 Hold Time。

本次排查确认：共享 `L01SixWatchers` 的 Fixed Length 被设为 0.3167 秒，但动画仍是 4 秒，因此 L01 和 L02 只能移动约 6.7%。已把 Duration Mode 改为 Based On Clips，保留用户的 Focus、台词及布局；运行时和 Inspector 增加时长检查，结束时间不覆盖 Hold Time 及返程时明确报错，不再把停留点静默截到动画开头。

2026-10-14：隔离 Unity 编译及 `DialogueCameraPreviewChecks` 通过。使用真实 Timeline 窗口验证拖到 2 秒、反向拖到 1 秒、关闭 Preview、切换复制对象、关闭窗口、预览中保存并重新加载；实际主场景的 L01 与用户复制的 L02 均在暂停时抵达各自 Focus，并完整返回位置及大小。正式 GameScenes 未写入，未执行平台构建。

## 可选的嗅觉解锁台词

手动把 `Assets/Scripts/World/NpcSmellDialogue.cs` 挂在目标 NPC 的 **SingingNpc 所在同一个对象** 上，或在 Add Component 菜单选择 `Perception/对话/NPC 嗅觉解锁对话`。不挂在 Body 图片子对象，也不挂在全局 DialogueFlow。此功能没有自动修改任何场景或预制体。

在新增组件的 **Lines** 填写获得嗅觉后的完整对话：每项 Speaker 选 Npc 或 Player，Text 填正文，Portrait 可选（空值沿用现有默认立绘）。这组内容会替换整段对话，原 `SingingNpc.Lines` 保留作为未获得嗅觉时的内容。不要只填写想追加的最后一句。

- 只检查 `SenseController.IsUnlocked(Smell)`：已解锁但关闭嗅觉也使用新内容，未解锁使用原文。
- 未获得或关闭听觉仍只显示 `............`，不会因为拥有嗅觉而读到原文。
- 组件禁用、Lines 为空或全部为空白时回退原文；没有挂此组件的 NPC 不受影响。
- 开始会话时选择内容，本轮不会因为开关嗅觉跳句。下一次交谈重新查询解锁状态；继续存档和新游戏沿用 SenseController 的已有状态，不增加存档字段或 SaveIdentity。
- 无需拖玩家、感官或 UI 引用，也不用新增 Layer。原交互距离、遮挡、暂停、NPC 停歌和 UI 操作保持原流程。

新增运行时类 `World/NpcSmellDialogue` 是可选内容提供者，独立出来是为了只给指定 NPC 配置条件台词；没有 Update 或事件订阅，不持有感官副本。`SingingNpc.GetConversationLines` 在会话开始时查询本地组件，返回新内容或过滤后的原文；`DialogueFlow` 负责听觉遮蔽及显示流程，旧 `InteractionController` 入口缓存本次会话台词。默认歌声的 Awake/OnEnable/OnDisable 生命周期不变。隔离验证沿用 `NpcUnheardDialogueChecks`。

2026-10-14：隔离 Unity 编译与 Play Mode 验证通过，覆盖嗅觉未解锁、已解锁但关闭、开启、替换主角回应、听觉省略号优先、组件禁用/空内容回退、其他 NPC 独立、旧交互入口及恢复未解锁状态。未修改正式场景或预制体，未执行平台构建。

## 暂停与保存

开始前要求玩家可操作、没有其他暂停。流程保存 Time.timeScale、AudioListener.pause 和原 HUD 可见状态，结束只恢复自己持有的状态。物理、怪物、弹幕与玩家暂停；世界声音暂停，配乐保留并压低，交谈时 NPC 停歌。对话字音仍受听觉限制，主角字音默认留空，不借用 NPC 音色。

NPC 交谈要求原距离/遮挡许可，不再要求听觉。未获得或关闭听觉时，可以按 E 打开相同立绘对话框，但只显示 NPC 的一句 `............`，继续后结束，不播放原台词与主角回应。开启听觉后再次交谈显示原文。若外部流程在阅读中改变听觉，立即切换到省略号或从原台词首句开始；不强制开启感官、不覆盖 NPC 的 Lines。字音仍受听觉开关限制。

2026-10-14：隔离 Unity 编译与 `NpcUnheardDialogueChecks` 通过，覆盖实际 E 提示和交互入口、未解锁/关闭/开启听觉的 TMP 文本、继续结束、外部听觉切换、原主角回应、停歌/暂停恢复、距离/墙体阻挡、无听觉区域独白和旧入口。未改场景或 NPC 原文，无需重新接线；未执行平台构建。

区域独白不受上述遮蔽影响；六怪镜头仍要求视觉。演出不会强制开启感官或改碰撞。密码、暂停菜单、感官解锁及检查点过渡互斥；控制器常驻，仅隐藏原 HUD Canvas。此次只调整 `InteractionController` 的交互许可与旧入口显示、`DialogueFlow` 的本次会话内容，以及 `SingingNpc` 中共用的省略号常量；没有新增运行时组件或场景接线。

区域在台词和镜头返回均完成后标记完成，沿用 SaveIdentity 和 GameSaveController 保存 `SavedWorldObject.DialogueCompleted`。死亡/同局重试不清除，继续存档不重播，新游戏重新加载场景清空。旧 JSON 缺少此布尔字段默认 false，无需升级版本。复制区域后需运行存档接线工具检查重复 ID。

中断、禁用或卸载会还原暂停和相机，不标记完成；成功开始过的这次进入要离区再入才可重试，避免反复强制重播。忙碌而尚未开始则留区等待。

## 类职责与生命周期

| 类 / 位置 | 职责与实际接线 |
| --- | --- |
| World/DialogueLine（新增） | 可序列化的说话人、台词、可选立绘；不处理流程。 |
| World/DialogueFlow（新增） | 独立对话 Canvas 根。引用玩家、感官、生命、运动、View、音乐；持有暂停和会话，负责逐句推进/镜头交接。OnEnable/OnDisable 对称订阅死亡与感官变化，Update 在暂停时处理 E。 |
| World/DialogueTrigger（新增） | L01 区域。碰撞回调记录玩家，Update 复核真实重叠与视觉；仅请求流程和记录完成，不画 UI、不移动镜头。 |
| Opening/DialogueCameraSequence（新增） | 区域子对象。引用相机、原跟随、Director、Focus；只管理 Timeline 和相机，正常结束/禁用均恢复。 |
| UI/NpcDialogueView（已有） | 立绘、名字、正文、非缩放打字与淡入淡出；不管理感官和存档。 |
| Player/InteractionController（已有） | 保留 E 的 NPC/密码目标判定，把交谈交给 Flow；无 Flow 的旧测试场景仍能用旧入口。 |
| 原存档/音频组件 | 增加剧情完成位和对话适配，不另建第二套管理器。 |

这些类分别回答“在哪里触发、说什么、怎么显示、镜头怎么动”，让 NPC 和区域复用同一个暂停所有者。新增数据与行为边界见 CurrentArchitecture.md。

`DialogueUpgradeSetup.InstallInScene` 是增量接线工具，菜单不自动保存当前场景，BatchInstall 只用于隔离工程。重复运行不重置位置、文案、曲线或原有 SaveIdentity。`DialogueUpgradeChecks.RunBatch` 使用隔离工程及独立测试存档，不访问玩家正式槽位。

## 手动验收

正常进入第一关，闭眼走入六怪南侧区域，再开眼：镜头移入，左侧显示完整立绘和独白。等文字结束按 E 返回，镜头归位后恢复操作；Esc 不跳过。再进入不重播，保存继续也不重播，新游戏重置。开听觉靠近 NPC 按 E，检查左右立绘、NPC 原句和最后主角回应。

## 本次验证

2026-10-14，Unity 2022.3.62f3 隔离工程 Play Mode 回归通过：实际触发器闭眼进入/留区开眼、暂停与 HUD 恢复、Timeline 实际到达/等待/返回、Esc 不跳过、听觉关闭不取消视觉独白、区域完成写入并通过原载入流程恢复、旧档缺省字段、再次进入不重播、中途取消/禁用恢复，以及 NPC 双人台词、高亮和交谈停歌。已检查 1280×720 的区域与 NPC 实际渲染截图；未执行最终平台构建，仍需正常游玩确认镜头节奏与文案。

同时修复原场景已有的复制检查点重复身份：保留 Git HEAD 中 `respawn (1)` 的原 SaveIdentity，只为后来复制的 `respawn (2)` 分配新身份。两个点的位置、引用与原检查点身份不变。重复身份会让整个存档控制器拒绝保存，并非独白保存本身造成。

## 2026-10-15 用户 PNG 对话底板

实际使用的 `Dialogue Presentation 对话演出/Conversation Content 对话内容/Dialogue Panel 对话底板` 已改用用户提供的透明 PNG：`Assets/Art/UI/NpcDialoguePanel/NPC_DialoguePanel.png`。图片文件保留原字节；Sprite 导入只裁掉透明空白，关闭压缩和 Mipmap，不重新绘图。原对话框图片与旧面板保留原位。

对话底板作为屏幕下方的布局约束容器；子对象 `Frame Surface` 使用标准 UGUI AspectRatioFitter 等比适配，边框不拉变形。其 `PNG Artwork` Image 只镜像图形，使原图左上姓名牌位于右上；文本仍正向显示。姓名、正文和继续提示沿用原 TMP 对象、霞鹜975圆体和 View 引用，按浅底改为深灰字。姓名限制在右上姓名牌内，正文与提示分别有独立内边距，不压边框。

背景与三个文字均不拦截点击，仍由原 `Continue Area 点击继续` 调用 `NpcDialogueView.Continue`。原双方立绘、说话人姓名切换、台词、打字速度、淡入淡出、E/点击推进、暂停/镜头与存档逻辑不改；区域独白继续复用同一对话视图。原上下金线仅隐藏，未删除。

编辑器一次性工具：`Assets/Tests/Editor/NpcDialoguePngInstaller.cs`，仅在编辑模式处理此视图，不挂运行时组件。修改前保存当前内存场景副本，修改后核对完整场景文档差异只落在允许的视图组件；验证与临时 UI 渲染预览保存在桌面工作区 `工作材料/20261015_NPC对话PNG替换`。预览样本文字不保存回场景。后续替图可直接选中 `PNG Artwork` 的 UGUI Image 修改 Sprite；文字在同级 TMP 组件调整。
