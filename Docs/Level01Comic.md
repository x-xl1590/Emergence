# 第一关漫画演出

更新：2026-10-18。第一关视觉觉醒采用三页漫画：左页四格依次浮现，保留左页后展示右页上下两格，最后切到完整庭院。画页整体等比放在 `Screen.safeArea` 宽、高各 80% 的区域内，四周留边；右页出现时左页的位置、比例保持不变。庭院整页显示，不做全屏纵向取景或横滑。

用户确认坠落漫画 `Level01_ComicOriginal_02.png` 属于第三关狐狸假岔路落洞演出，文件及 GUID 保留，但不进入第一关的播放序列。第一关原对白、叙述、符号演出和觉醒后的立绘流程沿用既有内容。

## 画页与素材

复用 `Assets/Art/Level01/FirstLightComic/` 内 21 张拆层素材：14 张背景或碎片、4 张完整人物、3 张浮起地板。资源字节与 `hecai` / `origin/hecai` 的 `fd43cdc5e52a552a7cf603d37d6aca22ae562316` 一致，保留全部既有 GUID，无新增美术文件。该拆层脚本与提交 `01a3c48` 的版本一致；本次只复用其素材和构图，沿用当前工程的感官、音频及恢复流程。

| 画页 | 显示时序 | 使用资源 |
| --- | --- | --- |
| 左页四格 | 在页内 0 / 1.8 / 3.6 / 5.4 秒依次浮现；整页阶段 8.5 秒 | `P01_01`～`P01_04`，`Character01_Standing`、`Character02_InLight`、`Character03_Foreground_Complete` |
| 右页上下两格 | 左页完整保留；右上在页内 0 秒、右下在 2.5 秒浮现；阶段 6 秒 | `P02_01_Footfall`、`TileLift_01`～`03`；下格为 `P02_02_Shard`～`P02_09_Shard` 同位置叠合 |
| 庭院第三页 | 前两页隐藏，庭院居中完整显示 10 秒 | `P03_01_Courtyard` 与 `Character04_Courtyard` 的完整透明画布 |

每格浮现时间为 0.3 秒。页面逻辑尺寸为 1080×1625，双页间隔为 36。所有画层保持源纹理比例，使用原色 UI 显示，不挂 `ComicInvert` 材质，不对源图做反色处理。

`Character03_Foreground_Complete` 是跨格人物，放在左页根节点，不能分别裁进右上和中央两格的 Mask。`Character04_Courtyard` 的人物坐标已包含在整页透明画布中，必须与庭院背景共用整页位置，不可自动裁透明边后再铺满画页。右下八片均使用 1080×557 画布，在同一位置合成；静态 alpha 联合覆盖为 100%，不应将八片当成八个独立镜头。

## 组件、接线与生命周期

修改已有 `Assets/Scripts/Level01/Level01ComicSequence.cs`，保留脚本 GUID `6138a62e982e4bd6a2de117d941e62a2`，不新增全局控制类。`Assets/Scenes/GameScenes.unity` 仅调整其漫画组件 `1907101701` 的资源数组和演出参数，所在对象 `1621056949` 不变。

Inspector 配置：`_panels` 按上表顺序放入 14 张背景与碎片，`_characters` 按编号放入 4 张人物，`_slabs` 放入 3 张地板；`_firstPageSeconds=8.5`、`_secondPageSeconds=6`、`_thirdPageSeconds=10`、`_contentFraction=0.8`、`_panelFadeSeconds=0.3`。资源 GUID 和逐项哈希见交付清单 `L01Comic_合并清单与静态校验.json`。

原 `Level01VisionCgSequence` 组件 `1621056950`、`SenseUnlockPresentation` 组件 `229869746` 及其 `_comicIntro` 引用不变。`Begin` 检查素材后创建或复用属于本场景的 `HideFlags.DontSave` Canvas；上层以非缩放时间调用 `Tick` 推进画页，漫画组件不创建自己的输入、暂停、音频或感官状态。正常完成后，上层通过 `SetTransitionProgress` 淡出漫画并衔接原觉醒镜头。

`Cancel` 和 `OnDisable` 隐藏画面，中途取消不伪报自然完成，也不提交视觉解锁；`OnDestroy` 回收临时 Canvas。感官提交、取消回滚、拾取物恢复、HUD、时间与 Listener 状态仍由原解锁流程负责。音乐继续由原 `GameplayAudioDirector` 管理，使用 `L01_VISION_ON_loop_file`；漫画不额外请求音乐或新建 AudioSource。

```mermaid
flowchart LR
    Pickup[SensePickup] --> Flow[SenseUnlockFlow]
    Flow --> Presentation[SenseUnlockPresentation]
    Presentation --> Vision[Level01VisionCgSequence]
    Vision -->|Begin / Tick / Transition / Cancel| Comic[Level01ComicSequence]
    Comic --> Left[左页四格]
    Left --> Right[保留左页 · 右页上下两格]
    Right --> Courtyard[完整庭院]
    Vision --> Music[既有音乐请求与释放]
    Presentation --> Restore[既有解锁提交或取消恢复]
```

## 实际验证结果

验证在隔离工程进行，未保存场景、资源或 PlayerPrefs。原拾取组件的 `TryCollect` 使用真实玩家 Collider 进入 `SenseUnlockFlow → SenseUnlockPresentation → Level01VisionCgSequence`，保留真实 Update、字幕计时、三页时长和后续觉醒流程；没有手动调用漫画 `Tick`。隔离内存中跳过开场并关闭无关攻击、区域对白和存档组件，目标拾取 Collider 临时关闭以防取消用例自动重入。

| 批次 | 实测范围 | 结果与解释 |
| --- | --- | --- |
| `Play验证_v1` 完整流程 | 1600×900（16:9）和 1200×900（4:3）；原入口自然完成；显式取消、漫画组件禁用、上层 Presentation 禁用 | 288 PASS、2 FAIL，日志记录 2 条 Error。两项失败均定位到验证工具：通用对象查找漏掉 `DontSave` Canvas，导致唯一性断言失败；清理 GameView 时错误使用自定义相对索引，产生两条 `Invalid index` 错误并触发错误计数断言。没有因此修改运行时代码。 |
| `Play短回归_v2` 工具修正后 | 五次 `Begin` / 取消或禁用、运行期 Canvas 实例身份、两种 GameView 尺寸及清理 | 28 PASS、0 FAIL、0 Error。同一 Canvas 实例被复用且总数为 1；临时尺寸数量和原选项恢复。运行前检查两个工具专用遗留尺寸，实测未发现遗留，未改用户尺寸。此轮是定向短回归，不重复计算为完整剧情验收。 |

完整流程确认：21 张资源 GUID 无缺失；第三关坠落图未出现；左页逐格及右页上下格顺序正确；右页出现后左页不移动；八片在实际 UI 中同位置合成；庭院等比完整显示。两种比例下实际可见画层角点均在安全区 80% 内，RawImage 维持源图宽高比。静态尺寸计算另覆盖 1920×1080、2560×1440、1280×720、1024×768 和 1080×1920；这些额外尺寸不计为实际 Play。

正常完成时，Started、Completed、RevealWorld 和首次视觉解锁各发生一次，视觉和拾取状态由原流程提交。三种中断均正确回滚感官与拾取状态，恢复时间、Listener、HUD 和操作；字幕回调、队列、临时 CG 材质和音乐请求无遗留，原音频控制器退出觉醒曲。短回归进一步确认取消或禁用后画面隐藏，且反复进入没有新增叠加 Canvas。

证据位于工作区交付目录 `output/漫画CG重拆_20261018/`，不属于运行期资产：

| 证据目录 | 文件 |
| --- | --- |
| `Play验证_v1` | `第一关漫画实际Play报告.txt`、`结果.json`、`运行错误.txt`；两种比例各 8 张实际 GameView 截图，共 16 张 |
| 关键截图命名 | `16x9_` / `4x3_` 前缀下的 `left_1`～`left_4`、`right_upper`、`right_complete`、`courtyard`、`world_restored.png` |
| `Play短回归_v2` | `第一关漫画实际Play报告.txt`、`结果.json`；记录修正后的 Canvas 与 GameView 清理结果 |
| 静态资源与构图 | `L01Comic_合并清单与静态校验.json`、`独立审图/04_page1_restored_diagnostic.png`～`06_page3_restored_diagnostic.png` |

16 张实际截图已人工检查，留边、整个人物、双页保留与庭院构图合理。上述验证没有模拟玩家步行触发拾取，没有覆盖正式存档、整关通关、第三关落洞或构建；不能将隔离演出验收扩大为这些范围均已通过。

## 精确合并

`tools/prepare_comic_layout.py` 提供 `validate_sources(project_root)`、`patch_script(bytes)`、`patch_scene(bytes)`，仅返回结果，不自行写工程。脚本全文与目标组件块按源哈希核对，已集成结果可幂等识别；目标有并发变化时拒绝合并，其余场景字节原样保留。合入本说明时不应整文件覆盖 `CurrentArchitecture.md`，只替换其中第一关漫画页序、反色和取景的过时段落。
