# 架构图索引与独立 Mermaid 源文件

入口：[离线架构图导航](index.html) · [项目 README](../../README.md) · [语法检查记录](validation.json) · [实际 SVG 渲染记录](render-validation.json) · [离线导航交互检查](navigation-validation.json)。

**41 张图均已实际解析并在本机 Chromium 无头浏览器中渲染为 SVG。** 日期：2026-10-22；Mermaid 12.2.0；Chromium 151 (headless-shell revision 1234) / Playwright 1.62.1。每张图也生成了供本次视觉抽查的本地 PNG，PNG 位于临时验证目录，不作为仓库交付文件。

`index.html` 内嵌全部 SVG 和 Mermaid 源码，无 CDN、无联网脚本，断网后直接打开也能浏览、搜索、缩放。SVG 和 `.mmd` 分别保留独立文件，方便程序朋友导入自己的图工具或编辑器。

图源以对应 Markdown 的 Mermaid 代码块为权威；此目录是同一版本的导出快照。后续修改图时应同步 Markdown、`.mmd`、SVG 和导航，避免出现两份不同的架构。文件名先按 README → 玩法 → 数据 → 剧情 → ECS → 配置排序，再按各文档中的出现顺序编号。

验证范围为 Mermaid 语法、实际 SVG 生成、非空尺寸、导航基本交互，以及抽查复杂 UML / ER / 时序 / ECS 图的文字和连线可读性；不代表 Unity 玩法或代码测试通过。宽图可在离线导航放大并滚动；GitHub 的 Mermaid 版本、字体和排版可能与本地 SVG 略有不同。

| 文档组 | 数量 | 来源 |
| --- | ---: | --- |
| README 总览 | 3 | [README.md](../../README.md) |
| 玩法与组件 | 11 | [Architecture-Gameplay.md](../Architecture-Gameplay.md) |
| 数据与流程 | 13 | [Architecture-DataFlow.md](../Architecture-DataFlow.md) |
| 剧情与结局 | 11 | [Architecture-Narrative.md](../Architecture-Narrative.md) |
| ECS 视角 | 2 | [Architecture-ECS.md](../Architecture-ECS.md) |
| 策划配置 | 1 | [DesignerConfig.md](../DesignerConfig.md) |

| 序号 | 图 / 来源标题 | 类型 | 可编辑图源 | 独立 SVG |
| ---: | --- | --- | --- | --- |
| 1 | [全游戏架构总览](../../README.md)（源行 120） | flowchart TB | [01-readme-01.mmd](01-readme-01.mmd) | [查看](svg/01-readme-01.svg) |
| 2 | [核心 UML 导读](../../README.md)（源行 148） | classDiagram | [01-readme-02.mmd](01-readme-02.mmd) | [查看](svg/01-readme-02.svg) |
| 3 | [ER：游戏状态与存档的实体关系](../../README.md)（源行 204） | erDiagram | [01-readme-03.mmd](01-readme-03.mmd) | [查看](svg/01-readme-03.svg) |
| 4 | [1. 玩家输入和物理移动](../Architecture-Gameplay.md)（源行 14） | classDiagram | [02-gameplay-01.mmd](02-gameplay-01.mmd) | [查看](svg/02-gameplay-01.svg) |
| 5 | [2. 感官状态：已获得与已开启是两条轴](../Architecture-Gameplay.md)（源行 96） | classDiagram | [02-gameplay-02.mmd](02-gameplay-02.mmd) | [查看](svg/02-gameplay-02.svg) |
| 6 | [首次拾取的事务与回滚](../Architecture-Gameplay.md)（源行 148） | sequenceDiagram | [02-gameplay-03.mmd](02-gameplay-03.mmd) | [查看](svg/02-gameplay-03.svg) |
| 7 | [3. 视觉：判定、普通世界显隐和撞墙反馈分开](../Architecture-Gameplay.md)（源行 183） | classDiagram | [02-gameplay-04.mmd](02-gameplay-04.mmd) | [查看](svg/02-gameplay-04.svg) |
| 8 | [4. AI：共同移动，不同追踪来源](../Architecture-Gameplay.md)（源行 248） | classDiagram | [02-gameplay-05.mmd](02-gameplay-05.mmd) | [查看](svg/02-gameplay-05.svg) |
| 9 | [5. 触觉与生命：碰撞许可和伤害许可分开](../Architecture-Gameplay.md)（源行 311） | classDiagram | [02-gameplay-06.mmd](02-gameplay-06.mmd) | [查看](svg/02-gameplay-06.svg) |
| 10 | [6. 压力板、门、密码与双板蓄力](../Architecture-Gameplay.md)（源行 381） | classDiagram | [02-gameplay-07.mmd](02-gameplay-07.mmd) | [查看](svg/02-gameplay-07.svg) |
| 11 | [7. 天气弹丸：实际命中核心与无碰撞外观](../Architecture-Gameplay.md)（源行 454） | classDiagram | [02-gameplay-08.mmd](02-gameplay-08.mmd) | [查看](svg/02-gameplay-08.svg) |
| 12 | [8. 听觉：世界声场、接收、播放、风险各有一层](../Architecture-Gameplay.md)（源行 522） | classDiagram | [02-gameplay-09.mmd](02-gameplay-09.mmd) | [查看](svg/02-gameplay-09.svg) |
| 13 | [9. 嗅觉：历史数据一直生成，显示随感官变化](../Architecture-Gameplay.md)（源行 596） | classDiagram | [02-gameplay-10.mmd](02-gameplay-10.mmd) | [查看](svg/02-gameplay-10.svg) |
| 14 | [10. 死亡、检查点、传送和区域循环](../Architecture-Gameplay.md)（源行 652） | classDiagram | [02-gameplay-11.mmd](02-gameplay-11.mmd) | [查看](svg/02-gameplay-11.svg) |
| 15 | [2. 存档 ER 图与字段字典](../Architecture-DataFlow.md)（源行 17） | erDiagram | [03-dataflow-01.mmd](03-dataflow-01.mmd) | [查看](svg/03-dataflow-01.svg) |
| 16 | [3. 存档 UML：谁拥有数据，谁执行场景恢复](../Architecture-DataFlow.md)（源行 131） | classDiagram | [03-dataflow-02.mmd](03-dataflow-02.mmd) | [查看](svg/03-dataflow-02.svg) |
| 17 | [3.1 新游戏、继续、另存与自动保存](../Architecture-DataFlow.md)（源行 223） | sequenceDiagram | [03-dataflow-03.mmd](03-dataflow-03.mmd) | [查看](svg/03-dataflow-03.svg) |
| 18 | [3.1 新游戏、继续、另存与自动保存](../Architecture-DataFlow.md)（源行 252） | sequenceDiagram | [03-dataflow-04.mmd](03-dataflow-04.mmd) | [查看](svg/03-dataflow-04.svg) |
| 19 | [5. 重生、检查点与关卡传送](../Architecture-DataFlow.md)（源行 320） | classDiagram | [03-dataflow-05.mmd](03-dataflow-05.mmd) | [查看](svg/03-dataflow-05.svg) |
| 20 | [5.1 一次真正死亡的时序](../Architecture-DataFlow.md)（源行 397） | sequenceDiagram | [03-dataflow-06.mmd](03-dataflow-06.mmd) | [查看](svg/03-dataflow-06.svg) |
| 21 | [5.2 有章节演出的传送时序](../Architecture-DataFlow.md)（源行 435） | sequenceDiagram | [03-dataflow-07.mmd](03-dataflow-07.mmd) | [查看](svg/03-dataflow-07.svg) |
| 22 | [6.2 键盘、HUD 与手机最终走同一玩家规则](../Architecture-DataFlow.md)（源行 497） | flowchart LR | [03-dataflow-08.mmd](03-dataflow-08.mmd) | [查看](svg/03-dataflow-08.svg) |
| 23 | [7.2 首次解锁 UML 与提交时机](../Architecture-DataFlow.md)（源行 540） | classDiagram | [03-dataflow-09.mmd](03-dataflow-09.mmd) | [查看](svg/03-dataflow-09.svg) |
| 24 | [8. 开场体系与真正的玩法交接](../Architecture-DataFlow.md)（源行 592） | stateDiagram-v2 | [03-dataflow-10.mmd](03-dataflow-10.mmd) | [查看](svg/03-dataflow-10.svg) |
| 25 | [8. 开场体系与真正的玩法交接](../Architecture-DataFlow.md)（源行 609） | flowchart TD | [03-dataflow-11.mmd](03-dataflow-11.mmd) | [查看](svg/03-dataflow-11.svg) |
| 26 | [9. 音频体系：世界发声、玩家听见与非空间反馈](../Architecture-DataFlow.md)（源行 639） | classDiagram | [03-dataflow-12.mmd](03-dataflow-12.mmd) | [查看](svg/03-dataflow-12.svg) |
| 27 | [9.1 音量和平台偏好 ER](../Architecture-DataFlow.md)（源行 720） | erDiagram | [03-dataflow-13.mmd](03-dataflow-13.mmd) | [查看](svg/03-dataflow-13.svg) |
| 28 | [总体 UML](../Architecture-Narrative.md)（源行 27） | classDiagram | [04-narrative-01.mmd](04-narrative-01.mmd) | [查看](svg/04-narrative-01.svg) |
| 29 | [2. 剧情数据 ER：配置资产、引用和完成记录](../Architecture-Narrative.md)（源行 120） | erDiagram | [04-narrative-02.mmd](04-narrative-02.mmd) | [查看](svg/04-narrative-02.svg) |
| 30 | [3.1 谁驱动谁](../Architecture-Narrative.md)（源行 187） | sequenceDiagram | [04-narrative-03.mmd](04-narrative-03.mmd) | [查看](svg/04-narrative-03.svg) |
| 31 | [3.4 旧播放器仍在代码中](../Architecture-Narrative.md)（源行 260） | stateDiagram-v2 | [04-narrative-04.mmd](04-narrative-04.mmd) | [查看](svg/04-narrative-04.svg) |
| 32 | [4. 检查点漫画扩展：先完成演出，再成功落地](../Architecture-Narrative.md)（源行 300） | sequenceDiagram | [04-narrative-05.mmd](04-narrative-05.mmd) | [查看](svg/04-narrative-05.svg) |
| 33 | [5.1 状态数据与实际推进](../Architecture-Narrative.md)（源行 361） | flowchart TD | [04-narrative-06.mmd](04-narrative-06.mmd) | [查看](svg/04-narrative-06.svg) |
| 34 | [6. 第三关真正出口 → 工厂](../Architecture-Narrative.md)（源行 422） | sequenceDiagram | [04-narrative-07.mmd](04-narrative-07.mmd) | [查看](svg/04-narrative-07.svg) |
| 35 | [8. 结局 UML 与状态机](../Architecture-Narrative.md)（源行 466） | classDiagram | [04-narrative-08.mmd](04-narrative-08.mmd) | [查看](svg/04-narrative-08.svg) |
| 36 | [8.1 当前真实分支](../Architecture-Narrative.md)（源行 533） | stateDiagram-v2 | [04-narrative-09.mmd](04-narrative-09.mmd) | [查看](svg/04-narrative-09.svg) |
| 37 | [9. 四感官弹幕：调度与伤害是两个组件](../Architecture-Narrative.md)（源行 603） | flowchart LR | [04-narrative-10.mmd](04-narrative-10.mmd) | [查看](svg/04-narrative-10.svg) |
| 38 | [10.2 结局正文 → 媒体 → 结果](../Architecture-Narrative.md)（源行 637） | sequenceDiagram | [04-narrative-11.mmd](04-narrative-11.mmd) | [查看](svg/04-narrative-11.svg) |
| 39 | [2. 全游戏实体—组件—职责图](../Architecture-ECS.md)（源行 18） | flowchart LR | [05-ecs-01.mmd](05-ecs-01.mmd) | [查看](svg/05-ecs-01.svg) |
| 40 | [4. 一帧中真实发生什么](../Architecture-ECS.md)（源行 89） | flowchart TD | [05-ecs-02.mmd](05-ecs-02.mmd) | [查看](svg/05-ecs-02.svg) |
| 41 | [5. 校验、保存与恢复](../DesignerConfig.md)（源行 111） | flowchart TD | [06-config-01.mmd](06-config-01.mmd) | [查看](svg/06-config-01.svg) |

机器可读清单：[diagram-manifest.json](diagram-manifest.json)。其中 `file` 相对项目根目录，`line` 为导出时 Mermaid 内容起始行；后续正文增删可能改变行号。
