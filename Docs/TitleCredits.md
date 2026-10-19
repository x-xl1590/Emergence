# hecai 标题手绘字与制作名单恢复（2026-10-18）

本次按用户要求恢复合并前 `hecai / 01a3c48` 的标题表现。`fd43cdc` 合并 main 后，制作名单与四个手绘字子对象被移除，标题改为显示 TMP；恢复灰色值并不能恢复手绘轮廓。此次仅补回标题字图与制作名单，不回退整场景或关卡。

## 标题字图

原 StartButton、ContinueButton、SettingButton、ExitButton 的背景、Sprite Swap 按下态、坐标、尺寸与点击事件均已与来源逐块核对，保持当前配置。补回 `TitleStart/Continue/Settings/ExitLettering.png` 与原 Image 子对象，使用原深灰 `#1F2A2D`；对应四个 `Menu Label` TMP 恢复停用，避免重叠。

继续、设置、退出及名单标题复用原 `TitleLetteringInk.mat / .shader`，将原图黑色笔触转为透明字形，再由 Image 着色。开始游戏原图沿用默认 UGUI 材质。图片、材质、Shader 与 `.meta` 均保留原 GUID。

## 制作名单

恢复 `UI / CreditsButton`、`CreditsOverlay`、`CreditsController` 与 `Scripts/UI/CreditsPanel.cs`。`CreditsPanel` 沿用原实现：Awake 创建左下 100×100 游戏图标入口与可拖拽/滚轮滚动的名单，Open 关闭标题的设置/存档子面板、打开不透明名单并回到顶部；Close 或 Esc 返回并选中图标。OnEnable/OnDisable 成对绑定/移除入口和返回监听，不改新游戏、存档或关卡逻辑。

按用户最新要求，制作名单已精简为职责与姓名：程序｜尊下一式；美术｜芥岛、飞机、热风、阿妍；UI｜阿妍；文案｜热风；策划｜喝彩。保留全部六位成员，序列化文案与组件默认文案同步更新。原长文仅在任务备份中保留。

当前工程未保留旧分支 GamepadInput；名单滚动改为读取现有 Input Manager 的 `Vertical`（键盘与摇杆），避免为名单恢复整套旧玩家输入。拖拽、滚轮、方向键和 Esc 沿用原实现。

## 场景范围与工具

仅对 `Start Scene.unity` 补回 53 个纯 UI 序列化块，修改原 Canvas/四按钮的五处子引用，以及四个旧 TMP GameObject 显隐。其余 254 个既有场景块不变。新对象沿用源 fileID，已验证无冲突、无悬空的场景内引用。

`HecaiTitleRestoreApply` 只响应 `Logs/HecaiTitleRestore/apply.json`：检查准备补丁前哈希、严格核对允许的 53+9 块范围、备份标题，遇运行/导入或标题未保存则等待。保留其它加载场景及脏状态，不自动停止运行。

`HecaiTitleRestorePreview` 只响应同目录 `preview.json`：在独立 PreviewScene 的实际 Canvas 副本检查手绘 PNG、灰字色值、Sprite Swap、名单入口/返回与滚动布局。仅调用副本事件，不进入 Play、不保存正式场景。

```mermaid
flowchart LR
  Icon[左下游戏图标 Button] --> Credits[CreditsPanel]
  Credits --> Overlay[CreditsOverlay / ScrollRect / TMP 名单]
  Back[返回 Button / Esc] --> Credits
  Credits --> Menu[现有 SaveMenuController.ClosePanels]
  PNG[原手绘 PNG + TitleLetteringInk] --> Labels[四标题按钮 Image 子对象]
```

恢复备份、来源清单和预览位于 `工作材料/20261018_恢复hecai标题与制作名单`。

## 验证结果

Unity 2022.3.62f3 已编译并导入。恢复报告确认 53 个新增 UI 块、9 个既有子引用/显隐块，其余 254 块原样保留；目标标题当时未加载，EndingScene 的活动与加载状态保持。所有原 PNG、材质、Shader 和 `.meta` 与 `01a3c48` 字节一致。

实际 UGUI 副本的五张 GPU 预览通过：1280×720 标题常态/按下态、名单顶部/底部，以及 2340×1080 名单顶部。核对四枚字图 GUID、深灰色值、旧 TMP 停用、名单六人、缺字、视口与副本打开/返回按钮调用通过，缺失脚本数为 0。预览结束后正式标题文件哈希、加载场景、活动场景、脏状态和 EventSystem 均保持；未进入 Play、未调用正式场景事件、未保存正式场景。尚未做真机或完整标题 Play 试玩。


## 手机超宽屏与安全区修复（2026-10-19）

用户3168×1440横屏截图的退出按钮下半被裁。原标题CanvasScaler使用1920×1080、MatchWidthOrHeight=.5，该比例下虚拟Canvas高约970.85，而退出按钮原底边为-519.15，实际屏幕底边约-50像素。字图和QuitGame事件完整；问题在画布缩放与固定居中坐标，不是素材缺失。

仅将Start Scene的CanvasScaler.ScreenMatchMode改为Expand（1）：按宽、高缩放的较小值适配，画布各轴均不小于原参考构图；16:9比例与原布局完全相同。保留Reference Resolution及全部原按钮坐标、字图、材质和点击事件，不修改共享CanvasScaler或其他场景。原m_MatchWidthOrHeight=.5保留为未使用的配置，不再决定当前缩放。

`Assets/Scripts/UI/TitleMenuSafeArea.cs`是标题专用表现组件，挂在四枚原按钮的共同Panel上，Inspector Buttons依次引用StartButton、SettingButton、ContinueButton、ExitButton，Padding为16参考像素。它只读取实际Screen.safeArea和容器几何，不处理触摸、存档、声音、菜单状态或场景切换；没有新增Canvas、EventSystem或按钮。Awake缓存原锚点位置/比例，OnEnable及屏幕、安全区或容器尺寸变化时刷新；正常布局完整时保持原值，超出安全区时整体平移，区域过小时整体等比缩小，保留按钮间距和字形比例。每次从缓存计算，分辨率变化不累计偏移；禁用恢复原布局，销毁随场景结束，无额外事件订阅或常驻对象。不在编辑模式自动运行。

原SaveMenuController继续处理新游戏/继续/设置/退出，CreditsPanel继续管理自己的安全区和滚动名单，旧原图GUID不变。新脚本及.meta必须一起提交；场景仅追加一个组件及父对象引用。测试的模拟安全区是明确传入布局函数的夹具输入，不代表真实刘海设备。验收与构建证据见工作区output/MobileTitleFit_20261019的实际报告，不能沿用上方旧副本预览作为本次真Play证据。
