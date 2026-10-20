# 《感知 / Perception》项目规范

- 第一关CG字幕（2026-10-18最新用户要求）：当前主工程编排配字全部默认打字机，覆盖此前第一关CG整句要求；画面淡入后开始，默认12字/秒，Tools编辑器总设置可调。运行时与预览共用Level01CgSubtitleReveal，完整文本排版不跳动，每图重置；仅第一关CG，不全局改ScreenTextPresenter/诊断/诗歌/NPC。详见Docs/Level01CgEditor.md。

- 第一关 CG Tools 编辑器（2026-10-18最新用户更正）：已迁入当前主工程，入口 `Tools/第一关 CG 编辑器`（另有 `Tools/渐生/第一关 CG 编辑器`）。唯一编排来源为 `Assets/Data/Level01/Level01CgTimeline.asset`，原 Sequence._timeline 绑定；预览与游戏共用Layout，整句字幕按镜头同步，地图额外对话逐项修改。原 Flow/Presentation 仍拥有暂停/解锁/回滚，播放器只管临时画布。保留主工程诊断音同步、感官符号音频通知及其它玩法；不要用FX整份脚本覆盖主工程。使用与职责/实际类图见Docs/Level01CgEditor.md。

- hecai3 已按用户选择接入美术、标题/NPC 外观、首次视觉 CG 和音频；保留本地字体、菱形颜色、移动/机关/存档、第五关及结局玩法，不接星野原型、移动端或结局按钮动效。视觉 CG 由 Level01VisionCgSequence 经原 SenseUnlockPresentation/Flow 驱动，替代第一关旧拾取文字与重复 Gain vision 对话；其他感官沿用原流程。RegionalVisionMask **仅挂第四关 L04_浅色地面**，Local Area 按实际铺地矩形设置，不使用带空白的 Tilemap 包围盒，不挂第三关。死亡只播短碎裂，不播死亡 BGM；备用音频入口不自动触发。具体类职责、区域、接线与验证入口见 Docs/CurrentArchitecture.md 的“hecai3 选择性接入”。

- 第一、二关机关采用“逻辑根＋Visual 子对象”：PressurePlate/Door 保留原逻辑根、碰撞与存档身份，图片和 CartoonCourtyardMechanismVisual 收回对应机关，不再集中到 Integrated Presentation。表现只换图/显隐，不逐帧改 Transform；偏移、旋转、缩放由子层级继承。Integrated Presentation 保留地形、灯光和纯装饰。模板见 Assets/Prefabs/World/Mechanisms；使用与接线见 Docs/MechanismEditing.md。不要恢复先前集中机关美术的方案。

- 各关调色板位于 `Assets/Art/Tiles/LevelPalettes`：L01_庭院、L02_雪地、L03_洞穴、L04_浅色庭园、L05_星夜及 ALL_共用碰撞。复用场景实际使用的原 Tile/动画，按用途分组；第五关由原烘焙图集精确切片还原为外观 Tilemap，地面 16 块、墙体 15 块。调色板选择与 Active Tilemap 独立，索引见 Docs/LevelPalettes.md。LevelTilePaletteBuilder 仅为编辑器创建工具，不挂场景，不覆盖用户已有调色板排布。

- 瓦片画布已统一为「L01～L05_用途」，含共用碰撞共 17 张；原 Walls 仅改名为 `ALL_碰撞墙_全关卡`，保留同一对象的合并碰撞、遮挡与接触金线。已清理 15 张无玩法引用的空画布/禁用旧美术，同步移除 WorldVisualGroup 中对应 Renderer；第一、二关仍可见的补充地面保留。第五关 L05_地面、L05_墙体外观位于原 Artwork Grid，分别保留 Tile Anchor (0.5,0.5,0) 与 (0,0,0)，不添加碰撞；旧地面/墙体网格仅禁用渲染并移出视觉列表，星尘保持原样，不重新启用旧地形。美术与碰撞仍分离，修改通路时分别编辑；索引与操作见 Docs/TilemapRoom.md。不得按旧路径重建 Floor 或替换碰撞墙对象。

- GameScenes 层级已整理为系统、开场、玩家、相机、World、常驻区域、UI、旧对象八个入口，配置通过 `Perception/整理/场景配置导航` 定位。按 Docs/SceneHierarchy.md 查当前路径；不要恢复旧 GameObject/new set 名称。50_UI 界面为运行必需根，必须启用；编辑时使用 Scene 可见性隐藏，不关闭整个对象，避免前置文字与暂停控制器停用。依附 Walls 静态刚体的交互保留在 Static Interactions，巡逻点与移动怪物保持兄弟关系，原常驻对象不得为分类方便移入开场会禁用的 World。重分组须保留世界变换、SaveIdentity、Prefab 与 attachedRigidbody。新增整理和导航工具仅用于编辑器。

- 新游戏前置文字：Opening Prelude 用两个原 ScreenTextPresenter 实例显示黑底金色诊断与居中独白，之后黑幕用 3 秒淡出衔接原开场；此前阻挡开场推进与旧字幕，不改全局时间。开场 Waiting 等字幕队列全部消失后再等 2 秒显示下方“按 W”，实际向上挣脱后隐藏；同一底部标签复用首次视觉关闭/开启教学，上下带淡金细线。继续存档/Skip Opening 跳过前置文字，已有视觉不补播教学，参数见 Docs/ScreenText.md。

- 人物四方向行走已用 Animator 接入：PlayerWalkAnimator 在 FixedUpdate 采样刚体实际位移，较大分量决定方向，等分量沿用上次方向；顶墙/推不动箱子时停步，停止保留方向首帧，传送与重生不算行走。视觉关闭保留菱形，PlayerAppearance 只管显隐，动画只改 Sprite。使用 hecai-2 描边人物素材，保留本地切片 GUID、5 FPS 与 Playback Speed；保持原图片高度与碰撞箱。资源、职责与接线见 Docs/PlayerAnimation.md。

- 三槽本地存档已实现，入口 Start Scene，用户将游戏场景改名为 GameScenes。标题与暂停均使用 UGUI；暂停存档也打开三槽选择，覆盖非空槽需确认，另存后自动存档跟随所选槽。保存当前检查点、已解锁感官/拾取物、永久门/蓄力完成及一次性检查点触发结果；继续满血、关闭所有感官、跳过开场，新游戏播放开场。退出后箱子复位，本局重试仍不复位。返回标题时已有槽位先保存；未选槽直接回 Start Scene，不弹选槽且不自动保存。UGUI Slider 调节独立保存的音乐/音效；NPC/怪物/机关/噪声归音效。稳定 SaveIdentity 不得随意重建；复制保存对象后运行接线工具检查重复 ID。职责与配置见 Docs/SaveSystem.md。

- 箱内开启触觉时自动扫描周围实体并向远离障碍的空旷方向受控短推；空地沿当前面向，静止保留最后非零方向。Player/TouchInteractor 配置 Push Speed 和 Push Distance，PushableBox 逐步扫掠实体限距，遇阻停止，仍与玩家重叠时继续忽略这对碰撞直到分离。不得直接恢复重叠碰撞让解算器弹飞玩家。暂停菜单 Retry 经 PlayerRespawn.TryRetry 和 Health.TryEndLife 复用完整死亡重生事件，回当前检查点，保留解锁/永久开门，关闭感官，不复位箱子；主动重试绕过受伤保护，普通伤害不变。

- NPC 对话与密码面板已迁移为 Game HUD 常驻 UGUI/TMP。NpcDialogueView 只读交互状态；PasswordDigitSlot 处理拖动/滚轮，PasswordTerminal 保留数字与校验；PauseMenuController 连接用户暂停/继续按钮并统一 Esc：密码先关闭、对话先结束、普通游玩开菜单；暂停内先关设置/存档子面板，再恢复。禁止叠加夺取密码/解锁演出暂停；控制器常驻，仅隐藏显示子对象。返回标题已接入，接线见 Docs/InteractionUI.md 与 Docs/SaveSystem.md。

- 右下角感官 UI 使用 UGUI Button 原生 Sprite Swap，视觉/听觉/触觉/嗅觉对应数字键 1～4；未解锁或暂不可用隐藏按钮，不显示 locked/unavailable 图片。点击与键盘共用 PlayerController.TryToggleSense，最终调用 SenseController.TryToggle；不能绕过开场、暂停和重生限制。固定槽位避免解锁后位置跳动，暂不添加精神能力。接线见 Docs/SenseHud.md。

- 屏幕字幕已接入：Canvas + TMP 打字机，淡黄色居中偏上；不要求感官、不锁移动、不暂停世界。每个重生目标上的 RespawnHint 独立配置死亡文本，死亡读取当前检查点，空文本回退默认提示；文案由用户填写。普通字幕按触发顺序排队，前句消失后等待可调句间间隔；死亡抢占并清空队列，重生不等待字幕结束；开场按实际阶段或参考飞行秒数触发，区域可设本局一次。保留 NotoSansSC-Medium 静态主字库，新增官方 NotoSansCJKsc-Regular 完整源字体及 Dynamic 多图集作为两个旧字库和 TMP Settings 的后备；缺字自动补齐，保留源 OTF 与 OFL 许可证，见 Docs/ScreenText.md。

- 感官首次拾取沿用 SenseUnlockFlow / SenseUnlockPresentation：黑底→拾取物 SensePickup.UnlockMessages 金色居中打字机（默认留空，逐句完整结束）→原符号→2.8秒感官觉醒。视觉柔边中心扩大/轻收/全屏揭幕；听觉真实声源淡入；触觉仅图片与菱形压缩回弹；嗅觉真实旧迹由近到远。演出暂停世界并临时隐藏 HUD，符号后提交目标感官，不强制开启其他感官；取消/结束恢复临时表现与 Canvas，重复拾取/继续存档不重播。不得为演出伪造声源方向、气味路径或改动碰撞箱。配置见 Docs/ScreenText.md。

## 项目定位

- 检查点切换过渡配置在目标点 RespawnTransition：可选图片（空为黑底）、金色打字机文案及时间；LevelEnd 和首次 RespawnPointTrigger 由原 PlayerRespawn 暂停世界、遮幕完全覆盖后才提交检查点/传送、字幕结束淡出恢复。普通死亡、重试、读档和结局入口不触发。UI 常驻于 50_UI/Checkpoint Transition，复用独立 ScreenTextPresenter，不再增加重生管理器；见 Docs/LevelTransfer.md。

- 本项目围绕 **涌现（Emergence）** 主题，参加 **21 天 Game Jam**。所有技术与内容选择优先服务于按时交付可玩的完整作品。
- 游戏类型：2D 俯视角探索、解谜与轻潜行；单人；目标单局 10～20 分钟，Jam 版本目标 4～6 个主要房间。
- 玩家从几乎与世界没有联系的光点出发，逐步获得视觉、声音、触觉和嗅觉。已获得的感官可以主动开关，也可以同时开启。
- 核心体验是“什么时候感知，什么时候拒绝感知”。主要解题方式为观察、误导、规避和利用环境，弱化或不设置主动攻击。
- 原始设计依据见 `Docs/GameOutline.md`。其中示例是设计方向，不代表已经实现或每项都必须在 Jam 中完成。用户后续明确决定优先于本文，改动设计时同步相关文档。

## 协作方式

- 默认使用中文交流；代码注释使用中文，标识符使用清晰的英文。
- 用户是正在学习 Unity 和 C# 的大学生。修改代码时解释关键设计选择、涉及的 Unity 生命周期以及必要的 Inspector 配置，避免只给代码不给使用方法。
- 发现问题时先说明原因和影响，再实施修复；尚未证实的原因明确标注为推测。
- 修改前检查现有文件和版本控制状态，不覆盖、重置或清理用户未提交的修改；只改与当前任务相关的内容。
- 对可以根据现有设计确定的小型实现自主推进。涉及核心规则、范围或依赖的重大变更，先说明取舍；不要把推测当成已确认需求。
- 后续代码遵循 `Docs/Architecture.md` 的类图与职责边界；实际新增组件时同步设计说明，不将感知、表现、移动和流程重新合并为一个大类。
- 当前实现类图见 `Docs/CurrentArchitecture.md`，`Docs/Architecture.md` 保留后续目标方案。新增代码时必须说明新增类的位置、职责、依赖、为何需要独立组件，以及实际场景接线；不能只报告最终功能或 Inspector 操作。修改后同步当前类图，明确已实现与规划内容。
- 执行可能影响远程仓库的操作前先说明影响。新建远程仓库时默认建议私有仓库。
- 完成后简要说明改了什么、为什么、如何验证，以及仍需用户在 Unity 中完成的操作。未运行的测试和未验证的构建不得声称成功。

## “涌现”的设计约束

- 核心循环：探索 → 获得信息 → 选择感官组合 → 与世界互动 → 规则产生连锁结果 → 利用结果通过区域。
- 感官必须同时提供信息或交互能力，以及通过同一通道产生的暴露或风险。不能只做能力升级，也不能只做画面滤镜。
- 优先构建可复用的小规则：声音吸引怪物、实体推动箱子、箱子压下按钮、按钮控制门。
- “呼喊 → 怪物移动 → 推动箱子 → 压住按钮 → 开门”应由规则组合自然发生，不为这条解法单独编写关卡脚本。演出和教学可以脚本化，但不能代替核心系统互动。
- 玩家、怪物和环境在相同交互通道上复用基础规则；差异由能力、参数和明确的例外表达，不强制所有单位拥有全部感官。
- 关闭感官改变玩家获取信息、参与交互或被感知的条件，不等于停止整个世界的模拟。不能为了隐藏场景而禁用承载怪物逻辑的整个对象。
- 非预设但符合规则的解法应尽量保留。只有造成软锁、无法理解的反馈或破坏完整流程时才限制，并说明原因。

## 感官实现边界

| 感官 | 收益 | 对应风险 | Jam 实现重点 |
| --- | --- | --- | --- |
| 视觉 | 空间布局、物体和角色信息 | 部分怪物在玩家看见它时建立追踪 | 明确“看见”的判定；关闭后对应视觉型怪物失去视觉目标 |
| 声音 | 脚步、机关、对话和方向信息；主动呼喊 | 发声吸引怪物并暴露声源位置 | 用声源事件、范围和简单方向提示实现，不模拟复杂声学 |
| 触觉 | 推箱、按钮、门等物理交互 | 对应实体危险可以碰撞并伤害玩家 | 将移动边界、交互、受伤判定分开管理 |
| 嗅觉 | 读取历史路径与残留信息 | 玩家痕迹可被嗅觉型怪物追踪 | 用有时间戳、逐渐衰减且数量有上限的轨迹实现，不模拟气体 |

- 区分“未获得”“已获得但关闭”“已获得且开启”；未获得时不得通过普通切换输入启用。
- 感官状态由一个明确的状态组件维护；表现、交互和 AI 读取同一来源，避免各自保存一份不一致的开关。
- 关闭视觉或声音时保留必要的操作反馈、感官状态提示和替代感知线索，避免玩家无法操作或判断自身状态。
- NPC 的错误信息属于游戏内容；系统教学与反馈需要让玩家能够理解真实规则。
- 已确定的无视觉表现：保留开场风格的菱形主角与必要拾取标记；普通世界不可见，但继续模拟。撞墙仅在接触附近显示一段金色轮廓，离开后淡出；该基础空间反馈不依赖触觉解锁。
- 开场衔接：保留已有挣脱与长距离镜头演出，结束后自动撞到隐藏墙壁再交还移动控制。初次探索保持无视觉，拾取视觉后自动开启，随后可按 1 关闭。
- 注视者首版规则已确认：玩家视觉开启、全周距离范围内且墙体无遮挡时追逐；关闭视觉、超距或遮挡后停止，不持续追踪隐藏位置。当前参数和接线见 `Docs/WatcherMonster.md`。`VisionBlocker` 层只用于遮挡判定，隐藏怪物图像不禁用实体与逻辑。
- 巡逻型注视者作为独立预制体复用原视觉、攻击与移动规则；PatrolRoute 定义 A→B→C→B→A 往返路线。失联继续前往追逐前的巡逻目标，关闭视觉仍巡逻，旧怪物不变。点位必须与移动怪物分离；仍无绕墙寻路。死亡复位同时重置巡逻进度，接线见 Docs/PatrollingWatcher.md。
- 听觉首版规则已确认：拾取后自动开启，按 2 切换；关闭只影响玩家接收，不停止世界声源。声音穿墙且墙体不衰减音量，只按距离衰减；同时提供声像、音量与主角周围的方向短弧。现有压力板触发和门打开各自发声；不加入声音触发机关、呼喊或声音怪物。音频引用暂留空。NPC 持续唱歌；靠近且按 E 可交流，未获得/关闭听觉仅显示一句“............”，开启听觉显示原台词和主角回应；交谈停歌、暂停世界，结束恢复。接线与实际边界见 `Docs/HearingSystem.md`。
- 当前攻击测试规则：接触怪物即死亡，暂不依赖触觉或怪物追逐状态。死亡保留已获得感官但全部关闭，玩家回到固定重生点，开局自动登记的同场景旧版怪物回到初始位置（无需逐个加入列表，新暗视觉怪物自行复位）；不重播开场、不复原已拾取物。重生保护期间拒绝伤害，默认 1 秒。
- 区域听觉陷阱已确认：仅区域内开启听觉时积累负荷，默认 8 秒满、最后 2 秒预警；离区或关闭后按满量 6 秒渐进恢复，快速切换不清零。重叠取最强区域，共用玩家负荷；满负荷直接请求致死伤害，沿用 Health 保护，不依赖触觉，重生清零。红色危险声纹无视觉时保留，关闭听觉后残留随负荷淡出；音量封顶、适度压低普通听觉音频，世界声音继续运行。Clip 暂留空，参数与类职责见 Docs/HearingNoise.md。
- 触觉首版已确认：拾取后自动开启，按 3 切换；未获得或关闭时玩家穿过箱子，开启才可推动。墙、关闭的门与关卡边界始终阻挡。箱子本身保持实体，能被怪物推动、压板、挡弹丸并触发门洞防夹。只忽略玩家与箱子的碰撞对，禁止全局关闭箱子碰撞。箱内开启触觉时等离开重叠后恢复该碰撞对，避免弹飞。
- 已接入关卡天气：L01 花瓣，L02 大雪地与 L03 上方小迷宫下雪，L05 主区读取原 DualPlateCharge 两板数量，0/1/2 对应雨/雪/金色星芒，松开实时回退且保留已发射弹丸。第五关使用独立 Weatherstar 及 GoldenStarBarrage_Atlas 前三款切片（第四款仅作轨迹参考），StarProjectileVisual 去掉花瓣横摆/自转并控制闪烁，StarParticleField 共用一个上限 4096 的世界空间无碰撞粒子系统绘制细暗尾迹/闪点/消散；主体更亮，原装饰星尘不变，第三组名 Stars 金色星芒，兼容保留 `_petals` 序列化字段；第一关原 Weatherpetal 和花瓣不变。星芒仅替换外观，不改速度、密度、伤害与碰撞。World 根上的 ProjectileEnvironmentCollision 统一控制所有弹幕的墙、门、机关等非 Trigger 环境碰撞，当前默认开启；关闭后穿环境，箱子始终挡弹，玩家受触觉控制。已有/新弹丸实时响应；不修改环境碰撞箱或碰撞矩阵。配置位于各关 70_Areas 区域与弹幕 / Weather，采用分段发射带、批量密度及飞行范围回收，无重生安全缓冲。天气切换由 PressurePlateWeather 负责，参数与接线见 Docs/TouchSystem.md。
- 环境弹幕外观、移动不随触觉改变；以整段路径的多命中扫掠检测，跳过虚化玩家后继续检查后方障碍。玩家开启触觉时每颗扣 1 点，主场景 3 点生命，受伤保护默认 0.5 秒可调；怪物接触仍直接致死，尊重伤害保护。死亡不复位箱子、不清除弹幕、不暂停发射。

- 关卡弹幕由常驻 Level Flow 上的 LevelProjectileActivation 按五个主重生点启停对应 Weather 发射组；第四关无天气弹幕，进入时停止其它关生成。额外重生点不切换，唯一例外是第四关返回 Checkpoints/respawn (2)/Player Respawn Point 时重新开启第三关雪。第二关额外点及第五关结局前点仅在读档/初始化时恢复所属关卡。保留已发射弹丸自然回收、第五关原双板天气及原手动禁用发射器，不关闭关卡逻辑/怪物/碰撞；配置见 Docs/TouchSystem.md。
- 本轮新增箱子、弹丸和碎散效果随视觉关闭隐藏，仅隐藏渲染而保留模拟。**原有撞墙金线和听觉方向短弧继续保留，不受此次隐藏要求影响。** 说明及参数见 `Docs/TouchSystem.md`。
- 嗅觉轨迹首版：玩家实际移动始终留下有时限的世界记录，未获得或关闭嗅觉也生成；拾取后自动开启，按 4 切换，开启才显示未过期轨迹。默认每 0.18 单位采样、15 秒寿命、最多 512 个样本；静止不堆积。淡烟沿原行进方向轻微流动，新浓旧淡；无视觉仍显示。死亡保留旧迹自然消散，传送和重生断开采样不补长线。本轮没有嗅觉敌人或其他角色轨迹，见 Docs/SmellSystem.md。
- 固定气味线索由编辑器放置，ScentMarker 支持永久点/路径、颜色浓度和文字；不占玩家轨迹容量。开启嗅觉时只显示摄像机画面内线索，无视觉可见、隔墙可闻。靠近显示最近一条下方淡文字，不影响移动、不进入对话。路径可在 Scene 拖点；粒子改为柔和薄雾、默认 0.3 秒渐隐，显示层抑制轨迹重叠。保留用户主场景轨迹 1000 秒寿命和 2048 容量，见 Docs/ScentMarkers.md。
- 关卡间沿用同场景传送：LevelEnd 的 Trigger 指向目标起点 Transform；PlayerRespawn 传送玩家并将该起点设为新的重生点。可配置返回出口，往返都会更新检查点；保留过关时的生命与感官状态，不重置世界。落点与出口重叠时需离开再进入，避免循环传送。位置由用户摆放，检查点更新现接入三槽自动存档。接线见 `Docs/LevelTransfer.md` 与 `Docs/SaveSystem.md`。
- 矩形迷宫循环设施只处理玩家：左右互通保留另一轴、上下互通，保持速度方向，拐角同时映射两轴；不生成迷宫墙体、不改变重生点或感官生命。使用 RectangularWrapArea 定义范围及 PlayerRespawn.TryRelocate 执行位移，嗅觉断线、镜头同步；外部传送与重生不触发旧区域循环。场景默认新增未启用实例，范围由用户摆放后开启，见 Docs/RectangularWrapArea.md。
- 以下问题尚未由大纲完全定义，实施相关机制前说明临时方案并通过原型验证，不擅自认定最终答案：
  - 当前注视者已确定距离与墙体遮挡规则；未来视角锥、其他视觉敌人或画面遮蔽需求需另行明确。
  - 未来加入主动呼喊、脚步与声音怪物时，需明确其发声及风险规则；当前环境声音不受玩家听觉开关影响。
  - 未来新增触觉交互对象时明确其关闭规则，沿用已确定的墙门边界始终保留、玩家可穿箱规则，不扩大到所有碰撞。
  - 嗅觉关闭仍生成玩家痕迹且旧迹自然衰减已确定；未来嗅觉怪物如何识别、选择和跟随痕迹需另行确定。
  - 当前已实现固定点重生与三点生命；未来检查点与跨房间保存需另行确定，当前箱子及弹幕不因死亡重置。

## 21 天范围与推进顺序

以下为相对日程建议，不假定 Jam 已于某个日期开始；按真实进度调整。

1. 第 1～3 天：灰盒移动、感官状态与切换、一个房间中的双向感官原型；尽早验证目标平台构建。
2. 第 4～7 天：完成“声源 → 怪物 → 箱子 → 按钮 → 门”的最小涌现闭环，验证规则组合是否有趣、可读。
3. 第 8～12 天：补齐四种感官的最小收益与风险，逐步引入感官组合；优先复用已有规则和敌人模块。
4. 第 13～16 天：串联 4～6 个主要房间、教学、综合区域和结尾，确保可以从开始玩到结束。
5. 第 17～19 天：试玩、反馈调整、软锁修复、表现与音效完善；停止加入大型新系统。
6. 第 20～21 天：冻结功能，修复阻断问题，在目标平台验收最终构建并预留提交时间。

- 第一个可玩里程碑优先做小型闭环，不同时铺开四套复杂系统。
- 四种感官的基础双向规则是目标核心；复杂 NPC 分支、多种怪物变体、气味携带物、扩散模拟和额外房间属于可裁剪内容。
- 时间不足时先削减内容数量与表现复杂度，保护感官切换、规则组合、完整通关和稳定构建。
- 不为可能的后续扩展提前加入联网、开放世界、复杂背包、技能树、通用任务框架或大型存档系统。
- 发布平台、具体截止日期和最终操作映射尚未确定；需要这些信息时再确认，不自行编造。

## Unity 工程约定

- 初始技术基线：Unity **2022.3.62f3**，URP **14.0.12**，2D Renderer。以 `ProjectSettings/ProjectVersion.txt` 和 `Packages/manifest.json` 为实际依据。
- 当前使用旧版 Input Manager（`activeInputHandler: 0`）。先沿用现有输入方案；如需迁移，说明收益与影响，不同时维护两套重复输入逻辑。
- 不无故升级 Unity、切换渲染管线或新增第三方插件。优先使用现有包和 Unity 内置能力。
- 俯视角物理使用 `Rigidbody2D`、`Collider2D` 与 Physics 2D，不混用 3D 物理。按需求明确重力和旋转约束。
- 输入采集和物理移动分离：帧输入在 `Update` 采集，物理驱动在 `FixedUpdate` 处理；涉及物理碰撞的移动避免与直接写入 Transform 混用。
- Layer、Tag 和碰撞矩阵集中规划，新增时记录用途。Layer 9 `PlayerBody` 仅标识实际玩家碰撞体所在对象，见下方石天使受力隔离约定；不要递归改整棵玩家层级。玩家触觉切换应作用于对应交互，避免修改全局碰撞设置影响所有单位。
- 保持文本序列化与可见 `.meta` 文件。资源与对应 `.meta` 必须一起保存和提交；移动资源优先通过 Unity，保留 GUID。
- 不手改 `Library/`、`Temp/` 等生成目录；谨慎编辑场景、Prefab 和资产 YAML，不随意重建 GUID。
- 场景和 Prefab 引用通过 Inspector 明确配置。新增组件时交代挂载对象、必填引用和所需 Layer；不要只交付无法直接接线使用的脚本。
- 当前游戏主场景是用户改名后的 `GameScenes.unity`，标题使用用户新建的 `Start Scene.unity`；不恢复已删除的 PerceptionWatcher，不为每个功能创建新场景。Grid 大小与 Sprite PPU 以用户当前场景配置为准，不恢复旧版默认尺度。保持玩家与交互物原有尺度，不为适配瓦片统一放大对象。墙体碰撞通过 CompositeCollider2D 合并，接触线沿合并后的边界绘制。使用说明见 `Docs/TilemapRoom.md`。

## 目录与 C# 约定

- 保留已有 `Assets/Scenes` 和 `Assets/Settings`，不要为统一目录而迁移模板资源。
- 自有代码按需创建在 `Assets/Scripts/`，根据实际职责拆分为 `Player/`、`Senses/`、`AI/`、`World/`、`UI/`；不要预先生成空目录和空框架。
- 自有资源按需放入 `Assets/Prefabs/`、`Assets/Art/`、`Assets/Audio/`、`Assets/Data/`；编辑器工具放在 `Editor/` 目录。
- 设计和开发说明放在 `Docs/`。自动化测试在有明确测试价值时放在 `Assets/Tests/` 并配置相应测试程序集。
- 自有代码使用 `Perception` 根命名空间；类、方法和属性使用 PascalCase，参数与局部变量使用 camelCase，私有字段使用 `_camelCase`。
- 使用 4 空格缩进和独立行大括号；一个主要 MonoBehaviour 类对应一个同名 `.cs` 文件。
- 优先 `[SerializeField] private` 暴露 Inspector 配置；不要仅为 Inspector 配置而使用 public 字段。可调数值避免散落为魔法数字。
- 组件保持单一职责，优先组合；只有实际出现复用需求时才提取接口或公共模块。不预建复杂继承树、全局事件总线或依赖注入框架。
- 共享可调配置可按需使用 ScriptableObject；不要将角色运行时状态直接写入共享配置资产。
- 缓存常用组件引用，不在逐帧逻辑中反复执行全场景查找、GetComponent 或不必要的分配。只在测量或明确场景需要时加入对象池等优化。
- 事件订阅与退订成对处理；组件关闭、销毁及场景重载后不能留下重复回调。
- 注释重点解释规则、原因和边界条件，不逐行翻译代码。Inspector 中易误解的参数用中文 Tooltip 说明。

## 验证与交付

- 按改动范围验证：脚本编译与 Console、相关场景操作、Prefab 引用、感官状态与边界情况。不要为了低影响文档或配置改动启动整套玩法测试。
- 感官改动至少检查：未获得不能开启，开启和关闭的收益与风险同步，快速反复切换无残留效果，多感官组合互不覆盖。
- 规则改动检查：声源能否引导怪物，怪物与玩家能否按规则推动箱子，按钮与门是否正确响应，关闭感官后世界其他互动仍然运行。
- 流程改动检查：箱子或门是否造成软锁，失败后能否重试，重进场景状态是否正确，是否可以完整通关。
- 测试复杂状态逻辑和修复过的关键缺陷时，优先添加有实际价值的自动化测试；视觉、听觉反馈和真实玩法仍需 Play Mode 试玩。
- 构建验证以最终目标平台的实际运行结果为准，不能用编辑器正常运行代替。无法访问 Unity 或构建环境时明确说明，并提供最短手动验证步骤。
- 提交版本控制时只包含源资产、`.meta`、`Packages/`、`ProjectSettings/` 与必要文档，不提交缓存、日志、IDE 生成文件和构建产物。

- 暗视觉怪物已实现：固定矩形内关闭视觉激活追逐，开启视觉不解除激活，离区立即停止；激活后无视觉接触致死，有视觉进入玩家 VisionSensor.Range 致死并忽略墙体遮挡。未激活安全。两套图片与循环音频，红色声纹受听觉开关控制；死亡复位，预制体由用户摆放，见 Docs/DarknessWatcher.md。

- 石天使受力隔离（2026-10-20）：Layer 9 `PlayerBody` 仅用于实际玩家碰撞体所在的 GameObject，当前为 GameScenes 的 Player 与 EndingScene 的 Player，不递归修改子物体、UI、箱子或其它怪物。原 DarknessWatcher 移动子对象的实体 Collider2D 仅将 Force Receive Layers 排除 PlayerBody（`0xFFFFFDFF`）；Force Send Layers、Callback Layers 和全局碰撞矩阵保持。保留 Dynamic 刚体、原 ActorMotor2D/EnemyBrain、激活/伤害/死亡复位及门洞防夹，不用冻结位置或关闭碰撞防推，不新增运行时组件。配置与验证边界见 Docs/DarknessWatcher.md。

- 第一关原动态草面与树冠（2026-10-20）：按用户确认的旧参考图，`L01_草地` 的 `Level01_GrassWorldLit` 与 `L01_树冠` 的 `Level01_CanopyWorldLit` 均恢复原 `a67302d97e7f19c4eaf87f525353406e` 世界坐标 Shader，分别使用原 `Level01_GrassSurface4.png` 与 `Level01_CanopySurface4.png`，均保持 `_SurfaceFPS=4`、`_WorldRepeat=1.5`。Tile Sprite 的 Alpha 仍定义边缘，原 2D 光照与 WorldVisualGroup 显隐保持。只修原 Shader 的 UniversalForward/DEBUG_DISPLAY 中 `v.positionOS` 为 `attributes.positionOS`，不重绘纹理、不回滚当前18165格草地或3497格树冠，不换另一套旧地图。水面材质保持现状，调色板 Sprite 缩略图不代表这两层的最终世界纹理。无新增组件/计时器；草地与树冠均已通过隔离原生 GPU Play 的四帧变化与两轮重复检查。见 Docs/LevelPalettes.md、Docs/TilemapRoom.md。

- 密码门已实现：终端无感官交互要求，无视觉隐藏图片但保留提示；E 打开四位滚动数字槽，初始 0000，只有确认/关闭按钮，支持拖拽/滚轮和 Enter/Esc。面板期间世界、怪物、玩家和音频暂停；错误及退出保留输入，正确后永久开门，死亡保留、新游戏重置、继续游戏从存档恢复开门结果。见 Docs/PasswordDoor.md。

- 双压力板触觉蓄力装置已实现：两个原压力板同时按下才激活/显示进度；激活且玩家在区域内开启触觉才增长，关闭触觉或离区渐退，与视觉无关。任一板失活立即停用、清零并隐藏进度；未完成死亡清零，满后本局永久开门。两板自身 Door 应留空，由装置控制目标门。第五关原对象上 ChargeAreaVisual 读取 BoxCollider2D 的 Size/Offset 绘制淡金线，激活出现、随进度变亮/回退变暗、失活隐藏；与进度条一样无视觉仍可见，不登记到普通世界视觉隐藏列表，不改变碰撞或蓄力规则。见 Docs/DualPlateCharge.md。

- 结局使用独立 EndingScene，GameScenes 仅留第五关入口/检查点，要求四感官已解锁。有槽位时进入前保存，结局状态不覆盖关卡存档。固定矩形场地生存180秒、三个60秒阶段；死亡重试当前阶段、满血回中心、当前计时清零，完成阶段不清屏。EndingBattle 管计时/三结局，EndingBarrage/EndingProjectile 管四感官编排/共享材质粒子，EndingView 使用常驻 UGUI 和可配置文案/空 CG。放弃仅死亡选择可做、本局不可逆，原符号 PlayReverse 倒放后关闭；完整四感官五次坚持或完成180秒都是真结局，部分保留完成为普通结局，全放弃短暂过渡后行至无我。不得恢复按Y通关或四类共用固定安全走廊。普通关卡重生与触觉弹幕规则保持原样，实际类图与配置见 Docs/CurrentArchitecture.md 的独立结局章节。

- 2026-10-18 字体按用户最终范围：仅 NPC 对话正文和人名用纯黑得意黑、无描边；主标题按最新要求恢复合并前 hecai/01a3c48 的四枚原手绘 PNG 深灰字、停用旧 TMP，制作名单左下图标与长文恢复并补飞机美术，见 Docs/TitleCredits.md。其他文本沿用原样。结局“继续感受”为原生黑金框＋固定金字（用户2026-10-18最新要求，已取消七色循环），“放弃一种感官”仅外围流血，中心无血色填充；新要求替代此前不接结局按钮动效的限制。GameTypography 只对两个 NPC TMP 引用使用，不得全局套用 NPC 字体或颜色。资源/类职责/接线见 Docs/Typography.md。

- 获得感官音效（2026-10-18）：正向符号开始充能、实际绘制满时叮一次，现2.8秒；四感官共用原SfxManager及音效滑条，作为演出反馈可在未有听觉/Listener暂停时播放。SenseUnlockAudioFeedback只管owner声部，取消/禁用停声；结局倒放、静态预览、开场飞行不触发。Director仅消费本次已接管的旧获得音，普通切换和失败回退保留。资源、CC0来源和接线见Docs/SenseAcquireAudio.md。

- 疾跑与手机输入（2026-10-18）：按用户新要求接入移动端最小摇杆与交互/疾跑复用键，替代此前不接移动端的范围限制。左右Shift或无目标时按住手机动作键使用玩家1.6倍速度；原ActorMotor旧调用/怪物/开场仍倍率1。共享InteractionController候选，跑进交互范围只停跑，松开再按才交互；暂停/对话/死亡/失焦/禁用清持有。新手机层在原Game HUD下，复用PNG/非NPC字体与原EventSystem，不搬动旧感官行或桌面UI。详见Docs/PlayerSprint.md。

- 星天气中央引导（2026-10-18）：原双板天气真正切星星后0.4秒、玩家可操作且字幕空闲时，StarWeatherCenterHint通过原淡金无框ScreenTextPresenter显示“星光亮了。走进中央光框，开启触觉。”，本次场景一次；已有中央蓄力/完成跳过，不增加暂停、对话或玩法。用户口头第四关按此实际阶段接入，现有层级名L05；详见Docs/StarCenterHint.md。

- 最新手机试玩补齐（2026-10-18）：手机开场按住/松开屏幕复用原 W 四次挣脱，不跳过演出；EndingScene 原 Canvas 复用同款移动/疾跑控件并绑定结局玩家，冻结/失焦沿用现有门控。电脑原操作与所有既有美术、关卡、存档保持不变，见 Docs/PlayerSprint.md。

- 工厂至星野衔接（2026-10-18用户再次确认）：原排污管道/黑海原文后，原EndingScene Intro播放星夜，两段诗真实起句时各一次鼓声，随后独立淡金“星野”标题整图淡入。标题按用户要求改为程序化轮廓/星轨艺术字PNG，Image保留比例；Graphic字段仍兼容旧TMP，生成脚本和OFL保留Tools/Art/StarfieldTitle。通关离场专用遮幕纯黑，标题不再用普通打字机或敲鼓；保留原玩法提示到黑幕淡开后，不改资格/存档/传送/战斗规则。参数、原文与范围见Docs/StarNightArrival.md。

- 结局先文字后 CG（2026-10-18最新要求）：EndingView 在黑场完整等待原出生旁白与对应结局原文的打字/停留/淡出后，才创建分层 CG 或启动视频；普通和无我分支同序。长文按原空行分段，CG不交错字幕、不挪动或改色原旁白。结果页不重复同一结局已播原文，直接结果/字幕不可用仍保留正文回退；取消阻止旧CG继续。用户已要求暂停打包，未经后续指令不恢复构建。见 Docs/GoodEndingCG.md。

- 感官诗与精神力最后选择（2026-10-18最新用户确认）：诗句按实际确认放弃的感官对应，随玩家选择顺序播放，不再按死亡数轮播。四感官全失后原3秒无害行走只到最后二选一，必须额外确认“放弃精神力”才播精神诗并进入已有夜海BE；继续不恢复感官或累计HE。保留四感官五次坚持/180秒HE、部分放弃原180秒BE，以及先完整文字再CG。None枚举保留兼容，实际结果归Partial；不改存档或其他死因链路。见Docs/StarNightArrival.md。

- 第四章工厂入口（2026-10-18用户最终要求）：两张最新JPG原样逐格，不重画/换字/重做气泡；每行RTL，包括两页下方行。第三关正确出口→漫画→工厂显露→原主角对话框三句→恢复移动→走到上方宽阔主厂区→顶部76号得意体金色“雨幕如帘，檐下幽暗”。FactoryArrivalStory实现原ICheckpointTransferStory，只在成功落地后接原DialogueFlow，不接管传送或第二套暂停；完成令牌碰撞关闭，标题不阻挡移动。原PlayerRespawn/会话/音乐/机关/存档保持。旧拆字/新气泡/补画方案未接入。见Docs/Chapter04EntranceComic.md。

- 剧情双引号（2026-10-18最新用户要求）：NarrativeQuotation给旁白、诗句及章节/结局标题外包一对中文“……”，原有引号不重复、原文/换行保留；作者显式标记的内心独白（……）不外套引号。内心独白按实际文案补括号，不按Player或region会话一刀切；工厂“有人吗”和狐狸面对面对白保持。星野保留原PNG，只叠加同淡入淡出的引号。机器诊断、按钮、HUD、主菜单手绘Logo和原漫画内字不全局改。FactoryArrivalStory在三句原会话结束后等待玩家走进主厂区Rect，再出现原76号得意体金字，不改走廊/碰撞/暂停。见Docs/NarrativeQuotation.md。

- 夜海BE动态CG（2026-10-18）：EndingView的Partial先完整原四段黑场文字，再播放BadEndingCG.prefab；BadEndingCgSequence只管原PSD分层的昼夜/山体左上视差/静止人物，BadEndingRainGraphic只画动态装饰雨丝。三张PNG约273KiB，不带PSD/文字/气泡/静态雨合并层；取消代次与销毁检查防止旧协程访问已销毁对象。HE、实际感官丢失诗/精神力额外确认、180秒玩法、原音频/暂停/存档保持。见Docs/BadEndingCG.md；用户暂停打包仍有效。

- 坏结局恢复程序雨（2026-10-18最新用户要求）：撤回局部放大/大幅跟拍，恢复原整幅构图和轻微环境视差（far -90/65、near -28/20）；人物固定。BadEndingRainGraphic恢复170条程序生成雨丝，随原演出时钟和昼夜变化，不再滚动黑雨PNG。原14秒/原文先CG后结果顺序、HE和玩法/暂停/存档不变。用户已再次明确要求Windows与APK打包，替代此前暂停构建。见Docs/BadEndingCG.md。

- 二至三入口狐狸吟唱（2026-10-18最新更正）：旧 Chapter03Entrance 黑场对话框/狐狸立绘层级保持移除；原检查点过渡结束、地图恢复后，由现有 Level03FoxChant 先播放吟唱，1秒后用专用 ScreenTextPresenter 将原四句诗按整句淡入/停留/淡出依次播放。金色得意体、无框无描边，保留中文双引号；不使用打字机。关闭听觉/暂停/普通剧情让位时暂停并保留当前句，交谈、死亡、转去其它检查点时结束；读档不补播入场。复用原 SfxManager、玩家/检查点与地图内狐狸，不新增全局状态。普通对白、假路坠落漫画、第一至第二雪行 CG 保留。见 Docs/Chapter03Entrance.md。

- 首次雨伤反馈（2026-10-18最新试玩要求）：原FirstRainHitHint收到真实非致死雨伤后先等待0.5秒，再申请原DialogueFlow；命中当帧/暂停不计等待，重复雨伤不重置，死亡/复活/禁用取消待播，实际开对白才消费原一次性令牌。原ProjectileHitPresenter显式引用主角Renderer做0.22秒红闪并恢复原色；原GameplayAudioDirector选择专用RAIN_PLAYER_HIT短音（原素材+8dB，无削波），仍遵守听觉/音效滑条，不改全局音量或伤害。现有「（好烫！这雨为什么是热的？）」半身提示与死亡黑场独立。见Docs/FirstRainHit.md。


- 工厂 NPC（2026-10-18最新用户要求）：取消临时白狐，按用户旧包恢复 Singing NPC (4) 赤狐原世界坐标 (191.8,7.17)、原图/meta、四句原文和相关配置；复用当前脚本/原UI，保留其他关卡与机关。所有固定 ScentPath/ScentPoint 及新建默认统一淡红 #F2A3A3，原 alpha/路径/文字/嗅觉显隐不变；玩家临时轨迹保持。此前第三关狐狸回访删句、雪洞仅首次成功坠落播CG规则继续保留。见 Docs/FactoryGuideNpc.md 与 Docs/ScentMarkers.md。

- 第三关 PSD 坠落 CG 与落地独白（2026-10-18最新要求）：使用用户《未命名作品.psd》的原画四格，按踩裂冰面→跨格坠落→惊叫特写→地下落地叠加；0/1.6/3.4/5.2 秒开始、各淡入0.35秒、整页停留2.2秒，白纸底与80%安全区完整等比留边，不重绘或切断人物。保留原“仅首次成功坠落播CG”门槛，取消不计数；第二次起在原落地揭幕结束0.15秒后复用DialogueFlow对话框显示全括号内心独白，第四次起重复第三段，临时令牌不进存档。原三假路、碰撞、坐标、GUID及其它关卡保持，见Docs/Level03FallComic.md与Docs/Level03FoxStory.md。

- 狐狸告别至工厂连续配乐（2026-10-18最新要求）：最后叫住玩家的会话实际开始且听觉有效时，原Level03FoxStory标记独立DialogueTrigger/SaveIdentity音乐令牌，原GameplayAudioDirector改选BGM_L03_FOX_DEPARTURE_LOOP，复用用户《第二次见狐狸CG》音轨；取消对白不撤销音乐阶段。第三关告别前保留原感官曲，告别后剧情曲优先；同曲跨第四关入口CG与落地继续且不重头，普通暂停/听觉/音乐滑条仍沿用原门控。不新增MonoBehaviour、AudioSource或存档格式，见Docs/Level03FoxStory.md。

- 狐狸语音（2026-10-18用户更正）：对话中不能无限重复笑声。仅第三关狐狸binding改为FOX_DIALOGUE_LAUGH_ONCE，同一原MP3每段会话首个狐狸句只播一次，lineCues清空，换句与听觉刷新都不重播；主角行/取消/关听觉/禁用沿用原owner停声。反馈脚本旧loop字段仅作一次引子兼容，不再调用PlayLoop，旧编辑器绑定也不能恢复循环。用户指定跨第四关的BGM_L03_FOX_DEPARTURE_LOOP是独立音乐，继续循环；不得将语音修复误套为停掉BGM。见Docs/Level03FoxStory.md。


- 正确红色路径事件（2026-10-18最新要求）：Level03FoxStory去除三次坠落/FoxFinalDialogue前置；嗅觉开启踩到原真实ScentMarker就接原线索独白，完整结束后仍在路径且听觉开启即接狐狸叫住/原告别音乐，无需另走一步或靠近狐狸。已完整结束仍只播一次；取消离开路径再进入可重试。原路径、台词、SaveIdentity、坠落计数和BGM延续不变；旧距离字段隐藏仅作序列化兼容。见Docs/Level03FoxStory.md。

- 工厂白狐（2026-10-18用户最新更正）：截图中的工厂 NPC 与第三关重复，原 Singing NPC (4) 实例520041758仅将世界图/默认立绘换为既有 Fox/fox.png、显示名白狐、Body缩放0.47。保留原坐标、碰撞、四句密码提示、声音与交互，不恢复临时七句或新增NPC；第三关阿鲁姆及其独立立绘保持。此条取代此前工厂保留赤狐外观的说明，见Docs/FactoryGuideNpc.md。

- 第四章入口素材更新（2026-10-18用户最新要求）：使用《未命名作品(14).psd》《未命名作品(15).psd》的新原画九格，取代此前JPG显示来源；保持每行RTL、原12/19秒淡入、落地对白/主厂区标题和原检查点流程。两处跨格气泡保留完整；源PSD/导出器见Tools/Art/Chapter04EntranceComic，接线与验收见Docs/Chapter04EntranceComic.md。不得从旧JPG重新覆盖本次新稿。


- 玩家生命（2026-10-18最新要求）：GameScenes与EndingScene原玩家统一五血，连续五秒实际未受伤后恢复第一滴，之后每秒一滴；暂停/对话/失控/刚体停止不累计，死亡不复生、原复活满血。PlayerHealthRecovery只管计时，Health.TryHeal只管合法回血；原PlayerHealthPresenter接五个菱形与LowHealthVignetteGraphic，2血轻红/1血明显红，3血以上透明，演出隐藏。原瞬时受击红闪、怪物致死、存档和结局流程保持。详见Docs/PlayerHealth.md。


- 工厂漫画后配乐（2026-10-18最新用户要求）：两页工厂CG及揭幕期间沿用狐狸告别曲，原PlayerRespawn转场完成后切换用户原文件Level_4_Factory Rain.mp3对应BGM_L04_FACTORY_RAIN循环（.38）；GameplayAudioDirector的可选arrivalSequence仅保持成功入场漫画尾段的旧曲，普通读档/内部检查点不误播。原听觉、暂停、音乐滑条保持，详见Docs/FactoryArrivalMusic.md。


- 坏结局首句配乐与无限山景（2026-10-19最新用户要求）：整个坏结局文字演出首条非空实际消息起播BAD_END_CG，含保留感官出生段，连续进CG不重头；替代仅夜海四段起播。山景放大、恒定水平向左单向循环，原图镜像周期采样有界网格、保留中心羽化，不无限Instantiate；人物固定，原雨/昼夜/返回/曲终/字速/HE及判定保持，见Docs/BadEndingCG.md最新章节。


- 星野开场混音（2026-10-19最新用户更正）：两段原鼓声与BGM06并播，专用cue音量0.25/0.15；取消原声采样控制字幕及星/野末尾卡点。普通字幕恢复原12字/秒、3秒停留、.8秒淡出/间隔，两诗结束后整图标题按原1.2/2/.6淡入停留淡出。原离厂首字起BGM和跨场续播保持，不改全局管理器/滑条/别关，取消清订阅并停View owner。详见Docs/StarNightOpeningTiming.md最新覆盖章节。

- 四雪人原稿（2026-10-19最新用户要求）：原四场景NPC明确显示为雪人【1】至【4】，对应实例与逐字文案见Docs/StoryCompleteness.md最后表。雪人1沿用听觉门控及三次完整交互；2/3只显示原吟唱句，不将“吟唱词大意”写进台词；4保留双耳/阿鲁姆原句。主角声音碎片独白去旧括号，中文双引号及原四行换行保持；不要重写、添句或改狐狸同诗。

- 一至二CG寒风（2026-10-19最新要求）：原雪行CG9180202601使用专用L02_SNOW_CG_WIND_LOOP、Wind Gain=1，复用现有风雪呼啸原素材；只强化CG，不提高WORLD_WIND_LOOP/SNOW_AIR_LOOP全局或重剪共享素材。原渐入/冬天字幕/最终揭幕退声、滑条与取消清理保持，见Docs/Level02SnowEntrance.md。

- 第三关持续吟唱（2026-10-19最新反馈）：专用TMP880310190313恢复顶部72%的#DBD19C无描边得意体；原四诗整句循环。原Level03FoxChant改用GameplayAudioDirector的L03_FOX_CHANT_BGM owner持续播原雪地吟唱，首轮/远近/首次交谈不再停曲；会话/字幕/暂停只让位文字。HearingPresenter仅对原狐狸SourceId抑制重复音频呈现，保留声场/方向/AI；离地表/死亡/禁用/告别释放，原笑声一次、地下和告别跨工厂BGM不变。此条替代旧入场仅播一轮/交谈取消规则，见Docs/Chapter03Entrance.md。

- 狐狸离场到工厂CG（2026-10-19最新反馈）：原Chapter04EntranceComicSequence在已接受真出口OnStarted申请BGM_L03_FOX_DEPARTURE_LOOP（原《第二次见狐狸》、priority40/需听觉/转场暂停可播），至原揭幕完成Clear释放；已有同曲保持采样、未触发告别也能接曲，不伪造剧情token或锁真出口。失败/取消/禁用/销毁对称释放；工厂普通探索恢复Factory Rain，原arrival绑定只覆盖成功漫画尾段。原四诗吟唱、笑声一次、地下和机关保持，见Docs/FactoryArrivalMusic.md。

- 工厂雨声恢复（2026-10-19最新反馈）：RAIN_VEIL_LOOP只恢复早期Imported细雨GUIDa555dabbb2df289438558e130ff3c63c、原cue1；来源是旧程序雨幕，不能称实录或已获用户试听确认。WeatherAudioFeedback匹配主父点/子节点并显式additional1973909053，工厂Director固定ambient清空，游玩雨雪星由Weather单owner管理；主/额外同态不断声，离房/禁用清理。用户FactoryRain原曲SHA保持，狐狸告别至漫画owner40和揭幕后切工厂曲保持，其他关及共享风雪不改，见Docs/FactoryArrivalMusic.md。


本轮同时补回原漫画880318040001缺失的Sfx554293389/Senses817159307引用；原UpdateRain先前因两引用为0不工作。Weather在IsTransitioning期间明确StopOwner，直到原漫画Clear/揭幕结束才接管。只补现有字段，不新增组件；狐狸CG音乐字段及原图/时长保持。

- 工厂入场八字（2026-10-19最新反馈）：原三句完整结束、恢复操作后在入口原地显示“雨幕如帘，檐下幽暗”，取消旧必须走20单位到主厂区门槛；FactoryArrivalStory新增Show Title At Arrival=true，旧Rect保留可选模式。真实再次入场只排标题不复读已完成指导，读档/重生不伪造入场，原字体76金色/渐入/暂停让位及死亡清理保持。本次所附FactoryRain原件已重新SHA核同，CG/揭幕仍狐狸曲、揭幕结束切用户FactoryRain，原音频/GUID不重导，见Docs/Chapter04EntranceComic.md。


最终截图复核同时清理标题独立Material的_OutlinePixels=0；得意体当前是自定义像素描边shader，只清TMP _OutlineWidth不会去掉5.5px黑边。本改动仅FactoryArrivalStory创建的DontSave材质，不改共享字体/Shader/其它文字；原76号/金色/时序不变。已追加实际画面专项验证。


- 标题手机宽屏适配（2026-10-19最新反馈）：Start Scene 独立 CanvasScaler 使用 Expand，原1920×1080构图在16:9不变，超宽屏不再缩短虚拟高度。现有四按钮父Panel挂TitleMenuSafeArea，仅对越过Screen.safeArea内16参考像素边距的按钮组整体平移；极小窗口整体等比缩小，不压字图。原四PNG、按钮顺序/点击、设置、存档、制作名单和其他场景保持；OnDisable恢复原位置/比例，不接管流程。详见Docs/TitleCredits.md最后章节。


- 开场和感官原声（2026-10-19最新更正）：此前“前置/挣脱/飞行全静音”已被替代。前置诊断保留原数据字音；揭幕后用现有闷心跳轻循环(.14)，实际Attempts增长单次双心搏(.32)，不按长按帧数重复。飞行四符号与正向拾取符号复用既有L01_VISION_ON_loop_file，第一关可编辑CG补回原主题请求。听觉未解锁仅原音色音乐25%播放，解锁约.8秒恢复，不加噪音/失真/滤波、不放开世界声源。音乐owner80/90/100，结束/取消/禁用释放，不改字幕/镜头/输入/感官提交。详见Docs/OpeningIntegration.md、SenseAcquireAudio.md。

- 二/四关混音（2026-10-19最新要求）：第二房接已有L02_NORMAL_loop_file循环，房间最终音乐gain=.38，四雪人原吟唱与BGM并播，只有当前真实雪人对话的原SourceId可忽略对白暂停；其它NPC保持停唱，普通用户暂停/关听觉仍有效。第四关原FactoryRain主题房间gain=1.18，Weather及本关入口漫画雨声owner最终gain=.65；不改共享RAIN_VEIL_LOOP素材/cue或用户滑条。MusicManager的PresentationGain/RoomGain默认1，SfxManager.SetLoopGain只作用指定owner已有循环，在手机校准后相乘，离房/释放/重用恢复默认。详见Docs/HearingNoise.md、FactoryArrivalMusic.md。


- 工厂钢管纯装饰（2026-10-19最新用户要求）：本条替代旧“实体掩体/碰撞挡雨/VisionBlocker”规则。仅原雨雪双板地图的25个管束根统一等比(.7,.7,1)、朝向0/90度并移到墙边分组，保留原44个Renderer和3个既有空根；移除这25束的BoxCollider2D与专用WallOutline，Layer改Default。4个单束和1个布局Prefab同样去碰撞，不添加运行脚本、不改原图/GUID、WorldVisualGroup登记或其他墙体/机关；旧31格墙洞保持，不补墙，不重跑历史AddSolid。详见Docs/RainPipeDecoration.md。静态结构/包络及隔离Unity Preview04原生148项检查已通过，原44张图片保留，墙边布局与终端画面已核对；原生Physics检查确认25束不再阻挡。该专项未重跑完整关卡通关，证据output/FactoryPipesDecorative_20261019/Final。


- 五血红边实际接入（2026-10-19最新反馈）：最新GameScenes曾回到3血且原Presenter引用为空，本轮补回原玩家5血/5秒恢复与完整HUD；2血强度0.24、1血0.64，中心透明。Assets/Scenes/Previews/HealthFeedbackPreview.unity经Perception/预览/低血泛红打开，Play默认稳定1血、按钮5血/2血/1血/回血，不加构建、不碰存档。预览复制正式组件与真实工厂截图，不用假红滤镜；编辑器补线工具只修当前已加载GameScenes/EndingScene。不得用旧场景覆盖这组引用，见Docs/PlayerHealth.md。


- 开场飞行配乐（2026-10-19后续用户明确）：只在真实挣脱成功后播放用户Downloads/Level_1_Open.mp3标题变奏，替代主场景等待13秒四符号才放L01主题的接法；前置文字/绳索阶段不加BGM。原State第4次Attempts先Breaking，1.4秒断绳完成进入Ascending才接受一次owner80；新cueBGM_L01_OPEN_FLIGHT非循环，整曲52.8秒不重播，Playing/取消/死亡/禁用释放，尊重用户暂停。原.14轻心跳及每次实际Attempt的.32双心搏保留，自身飞行背景允许并播，其它演出仍让位；未解锁听觉音乐gain.25和拾取/CG owner90/100原主题不改。字段只在GameScenes906990373配置，其它场景空值走旧逻辑；原MP3不改音色/响度、不新建音源。来源和验证边界见Docs/OpeningIntegration.md最新节。


- 开场后CG淡化（2026-10-19最新要求）：保留雪行、坠落与工厂已有淡入淡出。第一关仅右页漫画转庭院末尾补.3秒画面淡出，不改字幕Alpha/字速/时间轴；HE/BE点击返回标题时复用各自CG作最多.8秒未缩放淡出，再走原清理与切场。原好结局保留CG和“你好世界”、坏结局自然曲终淡出不变；取消/禁用终止待返回协程，重复点击不重入。详见Docs/Level01CgEditor.md、GoodEndingCG.md、BadEndingCG.md。


- 感官双键位（2026-10-19最新用户要求）：数字1～4与ZXCV并行，按场景现有主键映射别名，不重排感官。当前GameScenes/EndingScene为视觉1/Z、听觉2/X、嗅觉3/C、触觉4/V；结局仍禁止普通切换。PlayerInputReader.GetAlternateSenseKey供ReadFrame与HUD共用；同帧两键只写一个Sense位。SenseToggleButton复用原Button，在电脑版右下自动生成24参考像素单字母框，手机编译不生成、不改触屏。子Graphic不挡点击、可用性与原Button一致、禁用重用/销毁清理，不增新组件/场景引用/GUID。详见Docs/SenseHud.md最新节。
