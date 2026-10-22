# 星天气中央引导（2026-10-18）

按用户要求，在雨雪弹幕变成金色星星后，引导玩家走进已有中央光框。触发依据为当前真实双板天气 `PressurePlateWeather.CurrentWeather == 2`，不按口头关卡编号新增另一套流程。该天气在现有层级名为 L05 Weather 双板天气。

文案：

> 星光亮了。  
> 走进中央光框，开启触觉。

复用原 `50_UI 界面 / Screen Text` 的淡金色、居中偏上、无框打字字幕；没有新增对话框、输入锁定、暂停或箭头。原中心区域由 `L05_DualPlateCharge 双板触觉蓄力` 的真实 BoxCollider2D 与 `ChargeAreaVisual` 标示，世界中心约 `(196.326, 24.577)`。

`Scripts/World/StarWeatherCenterHint` 挂原 `Weather 双板天气` 根，只读四个明确接线的引用：原 PressurePlateWeather、DualPlateCharge、PlayerController 和 ScreenTextPresenter。天气和双板真实激活、玩家可操作时累计 0.4 秒游戏时间，等现有字幕队列结束后显示一次。天气回退或根停用清等待时间；成功显示后本次场景不重复，暂停/对话/失焦/重生期间不提前消费。玩家已在中央开启触觉并正在蓄力，或机关已经完成时跳过。新游戏/重新载入场景可在未完成时再次提示；不增加存档字段或一次性剧情 ID。

组件不修改天气、压板、蓄力、门或玩家的任何规则。`OnDisable` 只清自己的延迟，保留已显示标记；不清理或抢占原字幕队列。

```mermaid
flowchart LR
  Weather[PressurePlateWeather 原星天气] --> Hint[StarWeatherCenterHint]
  Charge[DualPlateCharge 激活/蓄力/完成] --> Hint
  Player[PlayerController 移动许可] --> Hint
  Hint --> Text[原 ScreenTextPresenter.Show]
```

编辑器接线工具 `StarWeatherCenterHintSetup` 仅响应 `Logs/StarCenterHint/setup.json`，遇 GameScenes 脏状态等待，不自动停止运行。备份并逐块核对，只允许天气根新增一个组件引用和对应 MonoBehaviour 块，不覆盖其它对象或场景。

## 本次接入与验证

23 项隔离 Unity Play 检查通过，使用真实 Physics2D 压板和天气切换、原字幕 MessageBegan 事件：雨/雪不提前，双板星天气后等待原字幕/暂停/玩家恢复控制，再只显示一次；字幕期间仍能实际移动；松板再压、禁用再启用不重复；已完成和已在中央充能均跳过。batch 原生焦点为 false，检查使用仅 Editor 的私有焦点夹具并在结束恢复；中文默认文案单独断言，时序事件使用 ASCII 标记以隔离测试字库限制。没有读取正式关卡、保存场景或存档。

Unity 桌面窗口无法由工具恢复后，已在保留完整磁盘备份并核对哈希的前提下，定点追加场景组件 `2147018102`。其引用为天气 `605175946`、机关 `2053920872`、玩家 `817159306`、字幕 `1414276847`，挂原 Weather GameObject `605175944`。当时原场景 3574 块中 3573 块完全不变，仅该 GameObject 的组件列表新增一个引用，另新增一个 MonoBehaviour 块；原机关、UI、玩法及其它并发修改原样保留。无需手动接线。

代码已在隔离 Unity 编译运行，源场景接线已核对；当前主编辑器的窗口恢复和内存场景重载尚未验证。编辑器请求保留，只有能证明内存与磁盘仅差本引导组件、且场景干净时才允许重载，其他差异拒绝自动覆盖。

报告和备份位于 `工作材料/20261018_星天气中央引导/Validation` 与 `OfflineWiring`。
