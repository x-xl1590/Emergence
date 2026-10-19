# 获得感官：充能与完成音（2026-10-18）

现有四种感官的正向获得演出共用一组声音：符号开始环绕绘制时充能，符号第一次完整出现时停止充能并“叮”一次。目前绘制为 2.8 秒，之后原 1.2 秒停留、0.8 秒淡出和视觉 CG 时序保持。完成音不等到能力真正提交或 CG 结束才响。

## 素材和配置

素材在 `Assets/Audio/SenseAcquire20261018`，来源和 SHA256 记录在同目录 `Sources.json`，选择 CC0 1.0 许可并保留自愿署名。

| Cue | 音频 | 音量 / 优先级 | 用途 |
| --- | --- | --- | --- |
| SENSE_ACQUIRE_CHARGE | SenseAcquire_Charge.wav，2.8 秒 | 0.55 / 32 | 能量渐强，单次播放，完成或取消时停止尾音 |
| SENSE_ACQUIRE_COMPLETE | SenseAcquire_Complete.wav，1.78 秒 | 0.65 / 24 | 图标首次绘制满时的金属铃音和光环余韵，单次播放 |

- 充能来源：[Overloading Sound — jwiese](https://opengameart.org/content/overloading-sound)。取前 2.8 秒，削弱高频电噪、平滑局部响度后渐强，加入短淡入淡出；单声道 44.1kHz PCM16，峰值约 -7dBFS。
- 完成来源：[Pleasing Bell Sound Effect — Julie Damsgaard / Spring Spring / Spring Enterprises](https://opengameart.org/content/pleasing-bell-sound-effect)。保留原短铃音，转单声道 44.1kHz PCM16，统一峰值约 -6dBFS并淡出末尾。

两项追加到原 SfxLibrary，不修改既有音效条目。音量仍乘以 SfxManager 音量、用户音效滑条和静音状态。声音是本次获得演出的非空间反馈：明确允许在听觉尚未获得、Listener 因演出暂停时播放；世界实体声音的听觉门控没有改变。

## 类职责、接线与生命周期

- `SenseUnlockPresentation`（Scripts/UI）：只新增两个正向阶段事件 `SymbolDrawingStarted(index, drawDuration)`、`SymbolDrawingCompleted(index)`。首次跨过实际绘制时长的帧只发一次完成事件，不调整演出、解锁或暂停规则。
- `SenseUnlockAudioFeedback`（Scripts/Audio）：挂原 `Sense Unlock Presentation` 对象，引用原 Presentation 和 SfxManager。OnEnable 订阅事件，Started 清理上轮；符号开始请求充能，画满时 StopOwner 后请求短铃；取消、Completed 和 OnDisable 清理本组件声部并成对退订。没有新增 AudioSource 管理器。
- `GameplayAudioDirector`：可选 `_senseUnlockAudio` 指向该反馈。只有本次目标感官的反馈确实成功请求声音，才消费对应旧获得音，避免后续能力提交时重复或晚响。素材缺失、组件未接入、请求失败时保留原获得音回退；普通感官开关音不变。

```mermaid
flowchart LR
  Flow[原 SenseUnlockFlow] --> Presentation[SenseUnlockPresentation]
  Presentation -->|正向符号开始 / 第一次绘制满| Feedback[SenseUnlockAudioFeedback]
  Feedback -->|原 owner 声部| Sfx[SfxManager]
  Sfx --> Library[原 SfxLibrary 的两个新 Cue]
  Director[GameplayAudioDirector] -->|只消费本次已接管的旧获得音| Feedback
```

开场飞行、黑底文字等待、静态 `Evaluate` 预览、结局 `PlayReverse` 倒放都不触发这组获得音。首次视觉先走同样的符号充能与完成音，再进入原视觉 CG；重复拾取和读档仍由原 Flow 控制，不新增重播入口。

## 编辑器工具和验证

`Tests/Editor/SenseAcquireAudioSetup` 只响应 `Logs/SenseAcquireAudio/setup.json` 的明确接线请求。它备份场景和音效库，追加两个 Cue，连接现有对象，并在保存前严格比对已有场景块和既有 Cue；遇到已加载且未保存的 GameScenes 会等待保存，不切运行模式。

`Tests/Editor/SenseAcquireAudioChecks` 仅在显式的隔离 batch 工程运行空场景 Play 检查。检查四感官事件边界、暂停且无听觉仍有音源请求、取消/禁用清理、倒放/静态预览静默、音效静音和音量、以及旧获得音的对应消费与回退。不加载正式关卡，不调用存档 API 或音量偏好 Setter；不是全流程通关验收。

已在 Unity 2022.3.62f3 完成73项隔离 Play 检查，全部通过；正式场景接线比对通过，原130条音效Cue逐项保持，仅追加2条。检查未加载正式GameScenes或调用存档API，未执行全流程通关与平台构建。

## 金色光环音色更新（2026-10-18）

用户要求金属质感，并明确为“金色光环”。充能改为暖金属共振逐渐聚拢，加入克制的高频光点和少量原充能纹理；完成瞬间用铜铃起音、不整倍泛音、轻微拍频及短扩散余韵。高频先衰减，暖主体收尾。只原位替换两个 WAV，原 GUID、场景、代码、Cue 音量和音效滑条保持。

充能仍精确 2.8 秒，峰值 -7dBFS，55ms 尾部淡出；完成声 1.78 秒，峰值 -6dBFS，300ms 尾部淡出，短于符号画满后的原 1.2 秒停留＋0.8 秒淡出窗口。PCM16/44.1kHz/mono。新金属声部离线程序化生成，无新增第三方素材；两项原 CC0 来源和原始 SHA 保留在 Sources.json，importedClips 更新为本次成品。

试听、原版备份、生成脚本与检查报告：桌面工作材料/20261018_金色光环音效。该目录不导入游戏，不重复添加 Cue。


## 2026-10-19：符号配乐与可编辑CG漏播修复

正向SymbolDrawingStarted现在同时由原SenseUnlockAudioFeedback向GameplayAudioDirector申请L01_VISION_ON_loop_file（priority90，false/true，复用原第一关主题），原充能与完成铃仍各一次。只停止充能尾音不释放音乐；Completed、Reset、取消、禁用和销毁对称释放真正接受请求的Director。PlayReverse内部虽会触发Started，但不发正向SymbolDrawingStarted，因此结局倒放不误申请获得配乐；没有提前从Started起播。

第一关Level01VisionCgSequence的旧Begin已有priority100音乐申请，可编辑timeline分支此前直接return而遗漏。现在仅在有效timeline真正开始后补同样的原请求，结束/取消沿原释放路径；符号90→CG100同曲不重头，原CG编排/字幕/镜头/感官提交不改。四个地图正向获得与开场四符号均有曲子，听觉尚未解锁时只降音乐gain=.25，原音色不失真；完成真实听觉解锁后平滑恢复。
