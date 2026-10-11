# 蟹爪兰圆形 UI 接入（2026-10-11）

界面沿用已确认的 v18：深灰底、灰白开启态、浅青流光、原蟹爪兰花边和原感官图案。正式接在唯一主场景 `Assets/Scenes/PerceptionWatcher.unity`，不是另建演示关卡。PSD 已按功能组件精简，每个界面 5–9 层；PSD 是设计稿，运行时使用拆好的 PNG 与现有 TMP 字体。

## 已接入的内容

- 四感在右侧固定圆形扇区，数字键仍是视觉 1、听觉 2、触觉 3、嗅觉 4。未解锁或暂不可用仍隐藏，槽位不跳动；没有新增精神能力。
- 所有感官点击仍经 `SenseToggleButton → PlayerController.TryToggleSense → SenseController.TryToggle`，原生 Button 的 Sprite Swap 负责悬停、按下和选中反馈，关闭状态仍可点击。
- 右侧交互按钮走原交互入口，继续沿用 NPC 听觉、距离、遮挡和密码终端条件。NPC 对话内用框内继续键；角色名和完整台词分开，长台词在正文区域滚动。
- 生命由原 `Health` 读取，条形显示，保护期间有明暗反馈。已绑定新视图时关闭旧生命/NPC 的 IMGUI 外观，未绑定时保留旧显示作为兼容。
- 暂停保留继续、重试、返回标题的外观。继续仍恢复本 UI 取得的暂停；重试、返回标题及标题开始仅保留可配置 UnityEvent 请求，默认未绑定，不重载关卡、不重置进度、不切换伪标题流程。后续应由已有流程组件接线。
- 普通旁白框跟随已有 `ScreenTextPresenter`；死亡优先提示显示原淡金色、屏幕正中、无框的文字。播放器仅增加只读 CurrentPriority 供样式观察，原打字速度、队列、死亡抢占、文本与触发时机保持不变。字幕本身不锁移动、不暂停世界；原 NPC 对话仍沿用原交谈规则。

当前工程沿用键鼠输入，移动仍为 WASD/方向键。本次把原设计接到已有 PC 玩法，未添加移动端摇杆输入。手机外观仍保留在设计稿中。

## 层级与调节位置

`Sense HUD` 是原 Canvas，使用 1920×1080 参考尺寸。`Game HUD` 下是四感、交互、收展把手、暂停、生命和游戏花边；`Pause Overlay`、`Title Overlay` 与 `Dialogue HUD` 分别承担暂停、标题和 NPC 对话。原 `Screen Text` 的 Presenter/Cue 继续使用，只增加旁白花边和跟随可见度的组件。

美术资源集中在 `Assets/Art/UI/EmergenceV18`。`AssetLayout.json` 记录每张图的尺寸和九宫格边距，顺序为左、下、右、上。面板和普通按钮不含剧情文字，UI 的动态中文继续使用原项目 NotoSansSC/NotoSansJP TMP 字库。标题、圆形交互键，以及继续、重试、返回标题、开始的固定短字样沿用设计稿艺术字。

流光材质 `Assets/Materials/UI/EmergenceV18Flow.mat` 提供 `_BaseColor`、`_FlowColor`、`_FlowSpeed` 等参数，默认轻微浅青白。流光只贴在透明圆环和花边上，不在面板底色上整片扫光；图标原图案不经过重新着色。Shader 支持 UGUI 裁剪、Stencil 和透明混合。`EmergenceFlowClock` 使用非缩放时间，暂停菜单仍可显示动效。

`EmergenceButtonMotion` 的 Pressed Scale 控制轻微凹陷，Enter Seconds 控制进入回弹。它只缩放视觉子物体，点击区域由 `EmergenceCircleRaycast` 保持为圆形，四角不应响应。

## 新类职责与生命周期

| 类 | 位置与职责 | 引用与生命周期 |
| --- | --- | --- |
| EmergenceHudView | UI 表现，统一 HUD、收展和生命 | 缓存 Player/Senses/Interaction/Health；LateUpdate 读取状态，不保存另一套感官状态 |
| EmergenceDialogueView | NPC 姓名、台词、提示与继续区域 | 读取 InteractionController 的只读状态，不决定剧情或交谈条件；禁用时隐藏 |
| EmergenceNarrationFrame | 普通旁白花框与死亡纯文字的样式切换 | 读取 IsShowing、只读 CurrentPriority 和 TMP alpha；缓存/恢复普通排版，不修改队列、输入或时间 |
| EmergencePauseMenu | 仅管理自己取得的暂停 | 记录并恢复原 timeScale/音频暂停；禁用时释放；Esc 给 NPC/密码面板优先处理 |
| EmergenceButtonMotion | 多种按钮共用的轻回弹 | OnEnable 开始，非缩放 Update 推进，OnDisable 恢复视觉尺寸 |
| EmergenceCircleRaycast | 可复用圆形点击过滤 | 仅通过 RectTransform 判断点是否在圆内，不要求纹理 Read/Write |
| EmergenceFlowClock | UI 材质共享时钟 | Update 设置非缩放时间，避免逐按钮生成材质或计时器 |

这些组件分别隔离表现、输入过滤和暂停所有权，没有把移动、感官或剧情规则合到 UI 类里。`PlayerController.TryInteract` 是按钮到原交互逻辑的受控入口。`InteractionController` 暴露只读台词/提示给视图；`PlayerHealthPresenter` 保留未接新 UI 时的兼容显示。

## 接线工具与验证

编辑器工具在 `Assets/Scripts/UI/Editor`。菜单 `Perception → UI → 接入蟹爪兰圆形界面` 用于接线；正式场景交付时已经接好，无需用户手动重搭 Canvas。再次运行会检查已有接入对象，避免叠加多套界面。

`EmergenceUISetup.BuildBatch` 用于首次批处理接线；已有界面的几何与标签调整使用 `RefineLayoutBatch`，不会重建世界对象。两者都应先在隔离副本运行。`EmergenceUIChecks.RunBatch` 用于专项检查，已有 `SenseHudChecks` 与 `ScreenTextChecks` 继续负责感官和字幕的旧规则回归。

运行时文字按用途核对：短按钮、状态和操作提示计入功能文字；角色台词和字幕正文完整保留，不套用功能文字长度上限。开发说明不放入游戏 HUD。

验证结果与未验证的平台见同目录 `EmergenceUI-Validation.md`。
