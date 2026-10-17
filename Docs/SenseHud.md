# 右下角感官按钮（UGUI）

## 主场景配置

`PerceptionWatcher.unity` 新增独立根对象 **Sense HUD**，使用 Canvas、CanvasScaler、GraphicRaycaster。右下角 `Sense Buttons` 按视觉、听觉、触觉、嗅觉排列，对应原数字键 1、2、3、4。素材复用项目内 `Assets/Art/ui_symbol/states`，与用户指定 Downloads/ui_symbol 对应素材一致；不重复导入，也不执行素材目录中的生成脚本。

当前只支持四种感官；精神没有现有感官逻辑，未创建占位按钮。未解锁或暂不可用直接隐藏按钮，不使用 locked/unavailable 图片；槽位保留，因此按钮不会因解锁重新排列。关闭视觉时仍显示这些操作 UI。

每个按钮背后使用独立不透明圆盘，底色取自开场 `OpeningBackground` 材质的 `_Color`（RGB 0.10、0.135、0.145）。圆盘与状态图同为 512×512，中心一致，半径 240 像素，对齐开启图片的外圈，随按钮缩放和隐藏。圆盘仅为底色，不带开场全屏暗角，不铺方形底板。

## 原生 Button 状态

每个槽位的 Button 子对象使用标准 UGUI `Button`，Transition 为 **Sprite Swap**。

| UGUI 配置 | 图片及行为 |
| --- | --- |
| Icon 子对象 Image / Source Image（Normal） | 组件按实际感官状态选择 `*_off` / `*_on` |
| Highlighted Sprite | `*_focused`，鼠标悬停反馈 |
| Pressed Sprite | `*_pressed`，按下反馈 |
| Selected Sprite | 跟随实际 off/on 图片，UI 选中不代表感官开启 |
| Disabled Sprite | 留空；不可用时隐藏整个 Button 子对象 |
| On Click | 持久事件指向对应槽位 `SenseToggleButton.Toggle()` |

鼠标离开后恢复实际开关图片。没有自行实现指针事件或 Button 状态机。Navigation 设为 None，EventSystem 关闭导航事件，保留 WASD/方向键移动及数字键切换，不让 UI 抢走移动键或 Enter。场景仅在缺少 EventSystem 时新增使用旧输入系统的 StandaloneInputModule。

## 代码职责与接线

- 新增 `Assets/Scripts/UI/SenseToggleButton.cs`：挂在始终激活的槽位父对象，引用 Button 子对象、玩家 PlayerController、同一 SenseController、单个 SenseKind，以及 off/on 两张图。它只负责可见性、基础状态图片和点击转接；隐藏子按钮不禁用槽位，因此恢复可用时还能重新显示。OnEnable/OnDisable 成对订阅 SenseController.Changed；LateUpdate 仅检查缓存引用对应的可用性，无场景搜索。
- 修改 `Player/PlayerController`：新增 `CanToggleSenses` 与 `TryToggleSense`，键盘和 UI 共用该入口，最终仍调用原 `SenseController.TryToggle`。没有复制感官状态。玩家尚不可控、组件停用、输入停用或 Time.timeScale 为零时，UI 隐藏且不能绕过限制切换感官。
- `Assets/Tests/Editor/SenseHudSetup.cs` 是菜单接线工具 `Perception → UI → 接入右下角感官按钮`；当前主场景已接入，重复执行会提示已有按钮，不覆盖配置。
- `SenseHudChecks.cs` 在隔离工程检查原生指针状态、实际点击、未解锁隐藏、暂停/恢复、玩家禁用/恢复与状态同步；不会把测试解锁结果保存进正式场景。

## 调整位置与大小

- `Sense HUD / Sense Buttons / RectTransform`：锚点与 Pivot 为右下角，默认 Pos X = -32、Pos Y = 32、Width = 420、Height = 96（1920×1080 参考尺寸）。修改 Pos X/Pos Y 调整边距。
- 各 `Slot / RectTransform` 默认 96×96；按钮拉伸填满槽位。修改槽位尺寸即可调整按钮大小，保持正方形。
- `Sense Buttons / HorizontalLayoutGroup / Spacing` 默认 12；改尺寸或间距时同步调整行 Width = 四个槽位宽度之和 + 三个间距。
- CanvasScaler 使用 Scale With Screen Size，参考 1920×1080，Match = 0.5；不用改变世界摄像机或玩家缩放。
- 若替换悬停/按下素材，直接在各 Button 的 Sprite Swap 中调整；正常开关图在父槽位 SenseToggleButton 的 Off Sprite / On Sprite 中调整。
- 圆盘颜色与透明度在各 **Button 对象自身的 Image / Color** 调整；`Button / Target Graphic` 保持引用 **Icon 子对象的 Image**，这样 Sprite Swap 不会把背景替换掉。原有点击事件不变。

## 本次验证

Unity 2022.3.62f3 隔离工程编译和四感官 Button 专项运行检查通过（`SENSE_HUD_CHECKS_PASS`），已检查 1280×720 渲染预览中的右下角布局。正式场景只追加 HUD、EventSystem 和根列表，保留原有对象、文案和布局。未执行发布构建。


## 2026-10-17 显隐与焦点修正

前文“暂停／临时禁用即隐藏”的策略已更新：进入游玩后已解锁感官保留状态图，暂时不可操作只禁用 Button；开场、未解锁和结局禁止切换仍隐藏。对白可继续由其流程隐藏 Canvas 并恢复。鼠标悬停／按下仍由原生 SpriteSwap 负责，状态变化时重算过渡；离开恢复真实开关图。`UiPointerFeedback` 提供独立的 Xbox 焦点角标。当前主场景名称为 GameScenes，旧 PerceptionWatcher 名称不再使用。完整操作与回归入口见 `Docs/UiInput.md`。
