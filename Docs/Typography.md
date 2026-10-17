# 游戏字体

2026-10-15 按用户要求，使用免费圆角中文字体 **霞鹜975圆体 SC / LXGW 975 Yuan SC**。作者原版 26.07.26，SIL Open Font License 1.1，可随游戏嵌入和分发，完整许可随字体保留。

- UGUI/TMP：`Assets/Art/fonts/LXGW975Yuan/LXGW975YuanSC-Regular SDF.asset`。
- 原生 Font/IMGUI：`Assets/Art/fonts/LXGW975Yuan/Resources/Fonts/LXGW975YuanSC-400W.ttf`，Resources 键 `Fonts/LXGW975YuanSC-400W`。
- `Source/LXGW975YuanSC-500W.ttf` 作为备用字重保留在 Resources 外（GUID不变，不强制进入包体），现有文本的权重、字号和样式保持原值。
- 动态 SDF、2048×2048、多图集，预热当前游戏文案；完整 NotoCJK 仍作为生僻字补缺。
- 开场薄字使用同目录 `LXGW975YuanSC-OpeningThin.mat`，保留原 Face Dilate 等样式，图集对应新字体。
- 旧 Noto 字体及 `OpeningThin.mat` 保留原位，不删除。

本次范围为现有场景字体/材质引用、TMP 默认字体、原有 IMGUI 样式字体，以及编辑器接线入口的字体路径。对话文本、NPC 姓名、旁白/死亡提示、按钮事件、布局、配色和玩法逻辑保持原样。

一次性编辑器工具 `Assets/Tests/Editor/RoundedGameFontImporter.cs` 负责创建字体资产、预热缺字检查、替换现有文字引用和保存前非字体字段检查。它没有运行时组件，也不在每帧强制覆盖字体。菜单入口：`Perception → 字体 → 仅替换全部游戏文字为975圆体`；已有资产和引用成功导入后无需重复运行。

官方来源：https://github.com/lxgw/975Yuan/releases/tag/26.07.26 。许可文件和下载来源清单位于字体目录。字体导入及场景引用检查结果记录在工作区 `工作材料/20261015_Unity圆角字体导入/Validation`；视觉试玩与发布构建应单独验收。
