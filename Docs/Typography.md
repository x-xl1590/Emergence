> 2026-10-18 最新要求：“继续感受”已改回固定金字，取消七色循环。原黑金框和字体保留；下面旧版变色记录不再作为当前行为，见 [星野剧情接入](StarNightArrival.md)。

# NPC 文字与结局按钮外观（2026-10-18）

按用户最终确认，**仅 NPC 对话正文和 NPC 人名**使用得意黑 Smiley Sans Oblique、纯黑字面、无描边。源字体自带倾斜，TMP 不额外叠加斜体或粗体。字号、位置、内容、打字机、淡入淡出和对话交互仍使用原配置。

主标题按用户最新要求恢复合并前 hecai / `01a3c48` 的四枚手绘文字 PNG 与原深灰 `#1F2A2D`，对应四个 TMP 标签停用；此前 hecai-3 圆体方案已被此要求替代。封面、蓝色常态/灰色按下态 PNG、布局和点击事件保持。其它菜单、旁白、开场金字、交互提示及旧 UGUI Text 均保留原字体与颜色，没有全局白字覆盖。制作名单与字图恢复见 `Docs/TitleCredits.md`。

## 资源与接线

- `Resources/UI/SmileySans-Oblique.ttf` 及 `OFL-SmileySans.txt`：得意黑源字体和许可证。
- `Resources/UI/SmileySans-Oblique SDF.asset`：72 点、48px padding、动态图集、允许多图集，保留后备字库。
- `Resources/UI/SmileySans-PlainBlack.mat`：NPC 专用纯黑无描边材质，独立于旧白边材质；沿用 `Perception/UI/SmileySans Pixel Outline` Shader 的无描边配置，不改其他文本材质。
- `_OutlinePixels=0`、`_OutlineWidth=0`、Outline Color 透明；Face Color 与两个目标 TMP 的 RGB 均为黑色。保留原字体图集 padding、UGUI Stencil、裁剪及软遮罩；验收确认纯黑字面、无额外轮廓，字号和布局不变。
- `Art/fonts/LXGW975Yuan`：标题旧版圆体及许可证，保留原 GUID。

`GameScenes` 中仅通过原 `NpcDialogueView` 的 `_speakerName` 和 `_line` 引用配置两处文本。Canvas 保留 TMP 需要的 TexCoord1、Normal、Tangent 通道。不得扫描全部 TMP 后强行套用 NPC 风格。

## 结局两个按钮

“继续感受”使用原黑底、四边金线，与其它结局黑金框同款；四边线宽设为 2 个参考像素，避免缩放后不足一个屏幕像素而漏显底线。原字体不变，`EndingContinueTextFlow` 只修改 TMP 顶点 RGB，按未缩放时间统一经过红、橙、黄、绿、青、蓝、紫，默认完整周期 7 秒；同一时刻所有字同色。保留 Button 原点击事件、尺寸和按下变暗反馈。

“放弃一种感官”保留原黑底及金色文字。原按钮下独立的 `Blood Edge 流血边缘` Image 使用 `EndingBloodBorder` 和 `EndingBloodEdge` Shader，基础边缘 2–4 个 Canvas 本地像素，局部短滴最大 6px，中央透明。Image 不接收射线；没有新增感官、输入或结局规则。

## 类职责与生命周期

| 类 | 位置与职责 | 生命周期与依赖 |
| --- | --- | --- |
| GameTypography | Scripts/UI；只设置传入的两个 NPC TMP 为纯黑得意体 | 缓存 Resources 字体和独立 PlainBlack 材质，保留文本 alpha；不逐帧扫描，不接管内容和流程 |
| EndingContinueTextFlow | Scripts/Ending；继续按钮文字统一七色循环 | OnEnable/Update 读取非缩放时间；只修改颜色，保留透明度 |
| EndingBloodBorder | Scripts/Ending；放弃按钮独立边缘 Image | 启用创建独享材质；Update 推进时间；尺寸变化更新 Rect；停用/销毁释放并恢复原材质 |
| SmileyPixelOutlineSetup | Scripts/UI/Editor；沿用原类名维护字体图集与纯黑无描边参数 | 仅编辑器明确请求；保留图集 padding/GUID，配置零描边；材质更新不保存场景 |
| TypographyAppearanceInstaller | Tests/Editor；有备份和严格对象差异核对的一次性迁移 | 只在编辑模式请求执行；按快照恢复非 NPC 样式并配置两个 NPC 引用 |
| TypographyAppearancePreview | Tests/Editor；只读渲染真实 UGUI 副本 | 独立 Preview Scene；核对字库、标题颜色、溢出、纯黑字面和零描边及血边中央透明；恢复原场景状态 |

```mermaid
flowchart LR
  Installer[编辑器一次性接线] --> Dialogue[NpcDialogueView 两个原 TMP 引用]
  Dialogue --> Style[GameTypography / NPC 纯黑无描边]
  Continue[原继续按钮 TMP] --> Flow[EndingContinueTextFlow]
  Abandon[原放弃按钮的子 Image] --> Blood[EndingBloodBorder]
  Blood --> Shader[EndingBloodEdge]
```

编辑器安装、参数更新和预览只响应忽略目录 `Logs/Typography1018` 内的明确请求，运行构建不包含这些 Editor 工具。不要运行旧界面搭建工具覆盖当前 PNG、布局或恢复已经撤回的全局字体迁移。
