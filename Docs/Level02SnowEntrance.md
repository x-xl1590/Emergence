# 第一关至第二关：雪中行走 CG

按用户 2026-10-18 最新确认，演出在 `GameScenes` 的第一关真实出口进入第二关时播放。原画文件仍沿用 `Chapter03_SnowWalk.jpg` 的历史名称与 GUID；它与本次用户附件逐字节相同，不重画、不反色、不镜像。

## 实际顺序

1. 第一关原出口触发原黑幕，原淡金打字机完整播放通关诗：“我和你深入一切的禁地，一切最坏和最远的地方——你目之所及的暗影”。
2. 雪行原画与风声用 1.6 秒渐入；画面从脚下开始，沿 Y 轴向上取景 10 秒，顶部停 0.8 秒。保持原图比例，横向不平移，不改变游戏相机。
3. 原画用 1.2 秒退回黑场，停 0.6 秒；原传送流程提交第二关落点一次，玩家仍处于暂停中。
4. 原字幕在黑场完整显示：“这是一个冬天的故事。雪落在死者的坟墓上，和生者的摇篮上。”保留每秒 8 字、全文停 2 秒及现有字体颜色。
5. 原黑幕用 0.6 秒退去，风声随之淡出；之后才恢复时间、音频暂停状态和玩家操作。

两段原文仍完整保存在第二关目标 `RespawnTransition.Messages`，没有复制或删改文字。序列只将第一段安排在 CG 前，其余段落交回原过渡字幕播放。雪行 CG 已从第二关进入第三关的演出中移除；狐狸半身、四句诗与吟唱仍留在原第三关入口。

## 接线与职责

| 项目 | 当前接线 |
| --- | --- |
| 原出口 | 第一关 `LevelEnd 1930705792`，位置 `(10.23, 18.66)` |
| 原目标 | `Level Flow/respawn1/Player Respawn Point (1)`，Transform `819465817`，位置 `(68.47, 2.17)` |
| 原配置 | `RespawnTransition 819465820`，两段原文、字速与时长保持 |
| 新表现组件 | 同目标点 `Level02SnowEntranceSequence 9180202601` |
| 原字幕 | `CheckpointTransitionPresenter 1805690237`，Cover `1369972062` |
| 风声 | 原 `SfxManager 554293389` 音量策略、专用 `L02_SNOW_CG_WIND_LOOP`，复用现有风雪呼啸循环 |
| 第三关 | `Chapter03EntranceSequence 657280668` 的 `Play Snow Walk` 关闭；原入口引用保持 |

`Assets/Scripts/Level02/Level02SnowEntranceSequence.cs` 继承已有 `CheckpointTransferSequence`，同时实现已有 `ICheckpointTransferStory`。它只负责结束语与 CG 的排列、原画取景、风声和后续字幕选择；不提交检查点，不控制全局暂停，不修改感官、音乐或存档。

Inspector 的 `Story` 引用本组件自身，`Source` 引用第一关原出口，`Settings` 引用同对象的 `RespawnTransition`；`Presenter`、`Transition Cover`、`Sfx` 引用上述现有服务。`Snow Art` 使用原 JPG Sprite，`Messages Before Cg = 1`，其余字段分别调节渐入、上移、顶端停留、退黑和风声增益。所有引用显式保存在场景中。

生命周期：`OnStarted` 记录本次入口并清理旧表现；`PlayBeforeCommit` 等第一段原字幕完全结束后，按需创建本场景的临时 Canvas、裁剪视口和 2D AudioSource。`LateUpdate` 按视口大小更新取景，并读取当前音效音量/静音及原黑幕透明度混音。成功提交后 `OnTransferCommitted` 标记进入冬天字幕阶段，`GetTransferMessages` 返回余下原文。原流程完成时 `Clear` 停声并隐藏画布；`OnDisable` 取消，`OnDestroy` 销毁临时画布。所有演出计时使用非缩放时间。

风声复用现有音量策略，包括手机端响度适配；音效滑条为 0 时保持静音。演出声部可穿过原 `AudioListener.pause`，不修改其他声源的暂停。没有添加新的音频素材或持续世界声源。

```mermaid
flowchart LR
    E[第一关原 LevelEnd] --> R[原 PlayerRespawn]
    R --> C[原 Cover 黑幕]
    C --> S[Level02SnowEntranceSequence]
    S --> T[原字幕：通关诗]
    T --> G[脚下向上 CG 与风声]
    G --> R
    R --> P[原检查点提交]
    P --> W[原字幕：冬天旁白]
    W --> F[原 Reveal 与恢复操作]
```

只有配置的真实第一关出口接受此序列；普通死亡、重试、继续存档及其他出口不调用它。取消时沿用原 `PlayerRespawn` 的单次提交与暂停清理，不能在 CG 完成前提交第二关落点。

## 验证范围

本次场景补丁只增加目标点上的一个表现组件，并关闭第三关旧组件的雪行段；其余 3627 个原场景对象块逐字节保持，包含现有出口、所有 Transform、碰撞、SaveIdentity、两段原文及其他关卡接线。

隔离副本中的实际 `GameScenes` Play 完成 40 项检查：真实第一关出口触发、通关诗自然结束后才出图、完整 10 秒脚下向上移动、真实风声与音效滑条、CG 后黑场冬天原文、两段文字各播一次、落点只提交一次、黑幕结束恢复操作、中途及结束语阶段取消清理、重试/直接读档不补播。第三关原出口仍完整播放四句狐狸诗，跳过雪行原画。正常流程在验证中约 29 秒。

结果和实际截图记录在本地 `output/Level01To02_SnowCg_20261018/Validation`。测试为隔离编辑器专项，并非从出生点完整步行通关；未执行手机实听、APK 或发布构建。

架构补充：继续复用上面的组件关系与生命周期，无需增加玩家、感官或场景管理器；当前公共架构文档为正常 Markdown，本轮仅追加本 CG 的专用响度配置说明。


## CG 寒风呼啸加强（2026-10-19）

旧风声已连接，但WORLD_WIND_LOOP的0.35与局部0.7再次相乘，桌面默认音效滑条0.5下峰值约-31.5dBFS，容易听不清。本轮只为本CG新增L02_SNOW_CG_WIND_LOOP（Volume=1、Loop=true）并将原9180202601的Wind Cue指向它、Wind Gain设1；桌面较旧组合约提高12.2dB；手机沿用现有校准钳位，按当前配置约提高6.2dB，仍有充足峰值余量。

专用cue复用原20秒48kHz双声道《3e2764d4_02_风雪呼啸_循环.wav》（GUID10512c8d090d56ab83de6a7017062943，目录来源为“截图15类程序音效”），不改原音频字节、音高、长度或WORLD_WIND_LOOP/SNOW_AIR_LOOP配置。其他关卡环境风声保持原音量。

沿用原Level02SnowEntranceSequence的临时声部与AudioPreferences：CG出现时1.6秒渐入，脚下向上移动与后续冬天字幕保持风声，原最终黑幕揭开时同步淡出；暂停中可播，音效滑条为0及Sfx静音仍静音。完成/取消/禁用仍由原Clear停声、清clip，不加新管理器或状态。仅资产/场景配置变更，无运行时脚本改动，原台词、CG、检查点、镜头和传送规则不变。
