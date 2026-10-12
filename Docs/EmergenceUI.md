# 蟹爪兰圆形 UI 接入（2026-10-12 更新）

界面沿用已确认的 v18：深灰底、灰白开启态、浅青流光、原蟹爪兰花边和原感官图案。正式接在唯一主场景 `Assets/Scenes/PerceptionWatcher.unity`，不是另建演示关卡。PSD 已按功能组件精简，每个界面 5–9 层；PSD 是设计稿，运行时使用拆好的 PNG 与统一得意黑斜体 TMP 字体。

## 已接入的内容

- 四感在右侧固定圆形扇区，数字键仍是视觉 1、听觉 2、触觉 3、嗅觉 4。未解锁或暂不可用仍隐藏，槽位不跳动；没有新增精神能力。
- 所有感官点击仍经 `SenseToggleButton → PlayerController.TryToggleSense → SenseController.TryToggle`，原生 Button 的 Sprite Swap 负责悬停、按下和选中反馈，关闭状态仍可点击。
- 右侧交互按钮走原交互入口，继续沿用 NPC 听觉、距离、遮挡和密码终端条件。NPC 对话内用框内继续键；角色名和完整台词分开，长台词在正文区域滚动。
- 生命由原 `Health` 读取，条形显示，保护期间有明暗反馈。已绑定新视图时关闭旧生命/NPC 的 IMGUI 外观，未绑定时保留旧显示作为兼容。
- 暂停保留继续、重试、返回标题的外观。继续仍恢复本 UI 取得的暂停；重试、返回标题及标题开始仅保留可配置 UnityEvent 请求，默认未绑定，不重载关卡、不重置进度、不切换伪标题流程。后续应由已有流程组件接线。
- 开场及其他 `ScreenTextPresenter` 普通字幕恢复原淡金色 RGB(0.86,0.82,0.61)、无框、居中排版，位置在屏幕中上方；死亡优先提示仍是相同淡金色、屏幕正中、无框。播放器仅增加只读 CurrentPriority 供样式观察，原打字速度、队列、死亡抢占、文本与触发时机保持不变。字幕本身不锁移动、不暂停世界；原 NPC 对话仍沿用原交谈规则。
- NPC 对话框保留四角蟹爪兰花边和浅青流光，移除顶部正中的花冠；顶部花冠仅保留在暂停面板，不用于开场字幕或 NPC 对话框。

当前工程沿用键鼠输入，移动仍为 WASD/方向键。本次把原设计接到已有 PC 玩法，未添加移动端摇杆输入。手机外观仍保留在设计稿中。

## 层级与调节位置

`Sense HUD` 是原 Canvas，使用 1920×1080 参考尺寸。`Game HUD` 下是四感、交互、收展把手、暂停、生命和游戏花边；`Pause Overlay`、`Title Overlay` 与 `Dialogue HUD` 分别承担暂停、标题和 NPC 对话。原 `Screen Text` 的 Presenter/Cue 继续使用，普通字幕与死亡提示均不显示旁白框；保留样式组件以区分普通字幕与死亡提示的位置。

美术资源集中在 `Assets/Art/UI/EmergenceV18`。`AssetLayout.json` 记录每张图的尺寸和九宫格边距，顺序为左、下、右、上。面板和普通按钮不含剧情文字，UI 的动态中文、数字键位使用 `Assets/Art/fonts/SmileySans-Oblique SDF.asset`。标题、交互、继续、重试、返回标题和开始游戏的七张文字 PNG 也统一用同一官方斜体字形，保留原画布与配色；原感官图案和蟹爪兰花边不变。

流光材质 `Assets/Materials/UI/EmergenceV18Flow.mat` 提供 `_BaseColor`、`_FlowColor`、`_FlowSpeed` 等参数，默认轻微浅青白。流光只贴在透明圆环和花边上，不在面板底色上整片扫光；图标原图案不经过重新着色。Shader 支持 UGUI 裁剪、Stencil 和透明混合。`EmergenceFlowClock` 使用非缩放时间，暂停菜单仍可显示动效。

`EmergenceButtonMotion` 的 Pressed Scale 控制轻微凹陷，Enter Seconds 控制进入回弹。它只缩放视觉子物体，点击区域由 `EmergenceCircleRaycast` 保持为圆形，四角不应响应。

## 新类职责与生命周期

| 类 | 位置与职责 | 引用与生命周期 |
| --- | --- | --- |
| EmergenceHudView | UI 表现，统一 HUD、收展和生命 | 缓存 Player/Senses/Interaction/Health；LateUpdate 读取状态，不保存另一套感官状态 |
| EmergenceDialogueView | NPC 姓名、台词、提示与继续区域 | 读取 InteractionController 的只读状态，不决定剧情或交谈条件；禁用时隐藏 |
| EmergenceNarrationFrame | 淡金色无框字幕的排版：普通字幕中上方、死亡提示正中 | 读取 IsShowing、只读 CurrentPriority 和 TMP alpha；恢复普通排版并保持框隐藏，不修改队列、输入或时间 |
| EmergencePauseMenu | 仅管理自己取得的暂停 | 记录并恢复原 timeScale/音频暂停；禁用时释放；Esc 给 NPC/密码面板优先处理 |
| EmergenceButtonMotion | 多种按钮共用的轻回弹 | OnEnable 开始，非缩放 Update 推进，OnDisable 恢复视觉尺寸 |
| EmergenceCircleRaycast | 可复用圆形点击过滤 | 仅通过 RectTransform 判断点是否在圆内，不要求纹理 Read/Write |
| EmergenceFlowClock | UI 材质共享时钟 | Update 设置非缩放时间，避免逐按钮生成材质或计时器 |

这些组件分别隔离表现、输入过滤和暂停所有权，没有把移动、感官或剧情规则合到 UI 类里。`PlayerController.TryInteract` 是按钮到原交互逻辑的受控入口。`InteractionController` 暴露只读台词/提示给视图；`PlayerHealthPresenter` 保留未接新 UI 时的兼容显示。

## 接线工具与验证

编辑器工具在 `Assets/Scripts/UI/Editor`。菜单 `Perception → UI → 接入蟹爪兰圆形界面` 用于接线；正式场景交付时已经接好，无需用户手动重搭 Canvas。再次运行会检查已有接入对象，避免叠加多套界面。

`EmergenceUISetup.BuildBatch` 用于首次批处理接线；已有界面的几何与标签调整使用 `RefineLayoutBatch`，不会重建世界对象。修复现有场景字幕样式时使用 `Perception → UI → 恢复原金色字幕与对话框样式`，仅恢复字幕呈现；NPC 对话框沿用原素材引用。上述工具都应先在隔离副本运行。`EmergenceUIChecks.RunBatch` 用于专项检查，已有 `SenseHudChecks` 与 `ScreenTextChecks` 继续负责感官和字幕的旧规则回归。

运行时文字按用途核对：短按钮、状态和操作提示计入功能文字；角色台词和字幕正文完整保留，不套用功能文字长度上限。开发说明不放入游戏 HUD。

验证结果与未验证的平台见同目录 `EmergenceUI-Validation.md`。

## 普通字幕与 NPC 对话的区分（2026-10-12）

`Screen Text / Text` 的普通字幕固定使用锚点 (0.5,0.62)、中心轴心、零偏移、1300×240、字号 30、Center 对齐和原淡金色。priority 100 的死亡提示临时使用锚点 (0.5,0.5)、Midline 对齐，结束后恢复普通字幕排版。原播放器继续独立控制透明度、逐字显示和队列。

NPC 对话仍由独立 `Dialogue HUD` 呈现；不把开场旁白放进 NPC 面板。对话框的 PNG 只去掉顶部花冠，保持原画布尺寸、四角花纹与流光，沿用原 GUID 和布局。暂停面板素材与花冠保留。

## 得意斜体统一（2026-10-12）

主界面、未激活菜单、NPC 对话、开场/普通字幕与死亡提示统一使用官方得意黑 `SmileySans-Oblique`。字体自带倾斜，不再附加 TMP Italic。原字号、颜色、排版和交互规则不变，开场仍为淡金无框，NPC 去冠、暂停留冠。

完整原字体在 `Assets/Resources/UI/SmileySans-Oblique.ttf`，原授权在同目录 `OFL-SmileySans.txt`；无需系统安装。TMP 使用动态 SDF 和多图集，预填当前文案与常用界面字符；已有 Noto 字库仅作为未覆盖字符的后备。TMP Settings 的默认字体也指向此资产。字体接线工具 `EmergenceFontSetup.InstallBatch` 与专项检查 `EmergenceFontChecks.RunBatch` 位于 UI/Editor，批处理只在隔离副本运行，导出字段替换报告，不整场景重存。

新增 `UI/EmergenceUIFont` 静态提供类仅缓存同一源字体，供原 IMGUI 的密码、气味、蓄力、危险、开场提示及兼容界面共用，不挂载场景、不接管状态或输入。各提示在首次创建 GUIStyle 时指定 Font；密码按钮沿用原 skin.button 的样式，仅替换字体。编辑器 Inspector 的字体保持 Unity 默认。

来源：[官方 Smiley Sans v2.0.1](https://github.com/atelier-anchor/smiley-sans/releases/tag/v2.0.1)。保留 SIL Open Font License 1.1 原文件；未修改源字体。

## 当前五关双端布局（2026-10-12）

暂停面板下方新增 UI 电脑/手机选项，跨场景保存布局偏好。电脑两侧各两个原感官槽位及独立点击/拖动把手；右下显示已获得感官的图案与1～4开关键位；交互圆键保留。手机沿用当前右侧扇区和原把手。原花边、流光、字体、开关规则及NPC/字幕排版不变。

新增 EmergenceUILayout/ EmergenceDrawerHandle；原 HUD 统一拥有左右展开状态。当前五关已配置，可用 Editor 菜单 Perception/UI/为当前正式关卡接入双端布局 增量补接；专项检查为 EmergenceUILayoutChecks.RunBatch。旧 EmergenceUISetup 首次搭建工具与 PerceptionWatcher 仅供历史参考，不用于覆盖五个正式关卡。详见 EmergenceUILayout.md 的职责、Inspector 引用与平台边界，以及 EmergenceUILayout-Validation.md 的实际验收结果。
