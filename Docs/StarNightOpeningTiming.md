> 当前行为以文末2026-10-19“鼓声与BGM并播”章节为准；旧卡点记录仅保留作历史。

# 第五关开场原声卡点说明草案

本文件记录2026-10-18用户最新原声时序。以下设计已在Unity 2022.3.62f3隔离GPU Play验证；只引用本版两份真实报告，不沿用旧开场结果。

## 用户要求的完整顺序

1. 工厂原出口触发后，先在原黑幕中完整显示两句离场叙述，沿用原 `EndingEntrance` 和专用 `ScreenTextPresenter`：

   > 霁沿着工厂长长的排污管道，一直走到尽头。

   > 她看见脚下是黑色的大海，一直连到远处的天边；星辰的倒影映在海里，映在风止处的平稳的海面上。

2. 两句完成后才通过原入口加载 `Assets/Scenes/EndingScene.unity`。第五关继续黑场，第一段诗的首字与第一段原声音效在同一演出帧开始。三行及标点保持：

   > 光的栅栏一一倒下  
   > 除了敏捷的骑手，一切都被摔下  
   > 从世界的树梢垂落。

   第一段原声完整播放 **9.7436875 秒**，这三行的打字、停留与淡出覆盖整段原声，不提前切换到第二段。

3. 随后第二段诗的首字与第二段原声同帧开始，原文保持：

   > 我和你深入一切的禁地，一切最坏和最远的地方……我和你都学不会信仰了，言语和价值和伟大的名号

4. 第二段诗在该段原声的 **4.465 秒**结束并清空。继续播放同一原声，**4.525 秒**的鼓点出现“星”，**5.405 秒**的鼓点出现“野”；不重播音效，不换一张标题图，也不剪去后续原声。

5. 第二段原声完整长度同为 **9.7436875 秒**。标题在原声末尾 **0.6 秒**淡出，随后原黑幕用 **1 秒**揭开，再显示原引导：

   > 现在，尽你所能躲避星辰的变轨！

6. 由原 `EndingBattle` 在 `Introduction()` 返回后恢复原战斗流程。原感官、弹幕、暂停、生命、存档及结局判定不由本次字幕/音效接口接管。

以上剧情诗句通过现有 `NarrativeQuotation.Wrap` 包一对中文双引号，不改原句和换行；按钮与原引导不因此增加新的装饰性文字。

## 原声局部时间表

所有时间都从各自音源的实际播放起点计算，不能把场景加载时间或两段之间的协程调度间隔当成音轨内容。

| 段落 | 相对音源时间 | 候选表现 |
| --- | ---: | --- |
| 第一段 | 0 | `PlayOneShot` 后立即 `ShowAudioTimed`，首个汉字连同开引号可见 |
| 第一段 | 6.6257075 | 打字结束，约为全曲长度的 68% |
| 第一段 | 9.2936875～9.7436875 | 字幕淡出，曲终后结束本段 |
| 第二段 | 0 | 第二段首字与第二原声开始 |
| 第二段 | 3.2148 | 打字结束，为字幕结束时间 4.465 的 72% |
| 第二段 | 4.015～4.465 | 第二段字幕淡出 |
| 第二段 | 4.525 | 显示“星”，左引号随标题出现，右引号暂隐藏 |
| 第二段 | 5.405 | 完整显示“星野”及两侧引号 |
| 第二段 | 9.1436875～9.7436875 | 标题与引号一起淡出；原声自然保留至末尾 |
| 第二段结束后 | 原黑幕 1 秒 | 揭幕，再显示原引导 |

4.525 / 5.405 秒是根据第二段原声波形定位的起音，不是 `audio-analysis.json` 中 RMS 峰值的时间；峰值落在起音之后，不能据峰值表重新替换这两个卡点。

## 原文件与导入参数

分析来源：同目录 `audio-analysis.json`。两个源文件均为 233,898 字节，解码采样率 48,000 Hz、长度 9.7436875 秒。以下 SHA-256 同时用于核对原文件和候选工程副本，文件内容不剪切、不拼接、不均衡、不归一化。

| 原文件 | 候选资源 | SHA-256 |
| --- | --- | --- |
| `C:/Users/hecai65647/Videos/跟第一句同时出来/跟第一句同时出来.mp3` | `Assets/Audio/EndingIntroDrums/Level05_FirstVerse.mp3` | `7919e740b512438008b0c9b5d3673057ae7d9132e431f8ba889fb18825030688` |
| `C:/Users/hecai65647/Videos/跟第二句一起出来/跟第二句一起出来.mp3` | `Assets/Audio/EndingIntroDrums/Level05_SecondVerse.mp3` | `5a2d245b26bfaab9499ec4a145b58b1346a3c876097e1c392e87f46f6476691f` |

候选 AudioImporter 配置为 Decompress On Load（`loadType: 0`）、PCM（`compressionFormat: 0`）、预加载开启，`normalize: 0`、`forceToMono: 0`、`loadInBackground: 0`；没有平台覆盖。PCM 是 Unity 运行时导入配置，原磁盘 MP3 字节仍保持不变。音源继续经过现有 SFX 音量和用户音效滑条，不改全局音量设置。

## 代码职责与生命周期

### EndingView

`Introduction()` 负责顺序，不创建新的流程管理器。入口取得 `_introPlaybackVersion`，每次嵌套演出返回后核对启用状态与代次，防止取消第一段后又启动第二段。

`PlayTimedIntroduction(text, cueId, withTitle)` 先检查 View 与字幕组件可用性，再通过原 `SfxManager.PlayOneShot(cueId, this, true, true)` 播放。`this` 是音频 owner；最后两个参数允许原声在感官关闭及 `AudioListener.pause` 期间播放。字幕显示若失败则停止该 owner 的声音，不能只响鼓而没有文字。

字幕时钟闭包直接读取 `TryGetPlaybackTime`，不取上一帧缓存，也不以 `Time.timeScale` 累计。标题在同一音源采样时钟越过 4.525 / 5.405 秒时各显现一次。第二段原声音源自然结束后才退出这一段。

`CancelEndingPresentation()` 使开场和结局代次失效，停止该 View owner 的声音，清除字幕，并还原标题参数与透明度。禁用、销毁与已有返回标题入口复用清理。外部若要中断上层协程，应先调用该显式取消入口，不能只依赖 Unity 对嵌套 IEnumerator 的隐式释放。

无音效库、无对应 Cue/Clip 或播放请求失败时，退回原 `Say(text)` 和标题表现。回退的 `Say` 返回后仍须核对代次与启用状态，防止取消后再次显示标题。字幕组件不可用时不启动这段原声。

### ScreenTextPresenter

新增 `ShowAudioTimed(string text, Func<float> clock, float typingEnd, float endSeconds)` 只为当前消息配置外部音频时钟，不改实例默认打字速度、停留时长、普通消息队列规则或其他场景的序列化参数。

开始时立即显示开引号和首个汉字；后续可见字数、淡出和自然结束均读取 `clock`。该专用分支在 `Update` 中先于普通 `AudioListener.pause` 字音同步门控，因此世界暂停时仍能跟随允许播放的原声。`HideCurrent`、`Clear`、禁用都清除 `_audioClock`；自然完成保留 `MessageEnded(id, true)`，取消走原非自然结束通知。

### SfxManager

新增只读接口 `TryGetPlaybackTime(string id, Object owner, out float elapsed)`，按 Cue 编号和 owner 精确找到已有声部，返回 `AudioSource.timeSamples / clip.frequency - Cue.StartSeconds`。它不创建声部、不重播、不设置时间、不改音量或暂停状态。

原 `PlayOneShot`、有界声部池、owner 释放和 `AudioCuePlayback` 仍负责真正的音频生命周期；原声使用现有音频管理器，不增加独立 AudioSource 或全局音频时钟。

## Inspector 与标题图

`EndingScene` 原 EndingView：

| 字段 | 候选值 / 引用 |
| --- | --- |
| `_storySfx` | 原 SfxManager，场景 fileID `88000000000000014` |
| `_firstIntroDrumCue` | `L05_INTRO_DRUM_FIRST` |
| `_secondIntroDrumCue` | `L05_INTRO_DRUM_SECOND` |
| `_starBeatSeconds` | `4.525` |
| `_fieldBeatSeconds` | `5.405` |
| `_chapterTitle` | 原 UGUI Image，fileID `88000000000008104` |
| `_introduction` | 上述三行“光的栅栏……” |
| `_introductionContinuation[0]` | 上述完整“我和你……” |
| `_arrivalInstruction` | 原“现在，尽你所能躲避星辰的变轨！” |

SfxLibrary 两个新增 Cue 都为非循环、`startSeconds=0`、`endSeconds=0`（完整原曲）、`minimumInterval=0`、`priority=8`、`volume=1`。它们不替换其他剧情仍使用的 `STAR_DRUM_HIT`。

标题继续使用 `Assets/Art/UI/ChapterTitles/Starfield_Title_Gold.png`，Sprite GUID `f57cf4f5e20548deb8254482f514bd91`。不改 Sprite 引用、贴图像素、700×354 Rect 或 Preserve Aspect。卡点期间临时改为 `Image.Type.Filled`、Horizontal、左起，第一拍 `fillAmount=.47`，第二拍为 `1`。原图两字中间的空隙用于切分；星轨随原图裁切，不生成替代标题。

首次进入卡点标题时保存原 type、fillMethod、fillOrigin、fillAmount、fillClockwise。正常收束与显式取消均恢复这些参数，并将标题及引号 alpha 清零。原 `ShowChapterTitle` 仍作为缺少音源时的回退；本次正式目标为现有 Image，旧 TMP 兼容分支不改变实际接线。

## 跨场景背景音乐衔接

配乐从工厂排污首句第一个汉字开始，并按采样位置接续到星野，详细实现见下方“BGM跨场实现补充”。不改变存档与原场景所有权，也不增加常驻对象。

## 实测覆盖项目

- 从工厂真实出口进入：原排污/黑海两句先完整结束，然后加载第五关；资格、存档、黑幕与落点保持正确。
- 两段正式 MP3 均完整播放一次，首个汉字与对应原声开始处于同一演出帧；第一段不提前跳过尾部。
- 在 `Time.timeScale=0`、`AudioListener.pause=true` 下，采样时钟继续推进；用户音量静音不改变演出时长。
- 第二段字幕在 4.465 秒结束；标题“星”和“野”分别跟随 4.525 / 5.405 秒起音，最后 0.6 秒淡出。
- 低帧率/短暂卡顿时，字幕完成通知自然结束，标题按实际采样时钟追上，不重播或倒退。
- 第一段中、第二段文字中、只显示“星”时、标题尾淡时分别取消/禁用；无残余声音、标题、引号或迟到的下一段。
- 缺少 Cue、Clip、SfxManager，以及字幕组件不可用/`ShowAudioTimed` 失败的回退；无静默长等、无仅有鼓声、无取消后标题重新出现。
- Image 的 Sprite、原 Rect、Preserve Aspect 和所有 Filled 临时参数在结束/取消后恢复；再次播放不会只显示半字。
- 原引导在揭幕后出现；既有战斗阶段、感官诗、HE/BE、存档与背景音乐最终方案回归测试。

当前状态：IntroPlay与ArrivalPlay均PASS，运行时错误均为0。通过实际GPU/音源时钟和原触发器加载验证，不声称已人工听完整场音乐或重新打包。


## BGM 跨场实现补充

EndingEntrance新增Inspector引用：departureAudioDirector→本场原GameplayAudioDirector（906990373）、departureMusic→本场原MusicManager（1466244312）、departureMusicCue=BGM06。原入口组件1687930566只增加这三个字段，原机关、检查点、台词和加载流程保持。首次真实CharacterRevealed发出优先级1000的owner请求（不要求听觉、忽略演出ListenerPause），并在同帧直接Play零淡入；后一句不会重新请求。取消释放owner、停止自己的曲目、清理字幕订阅。

跨场仅保存cue、samplePosition、sampleRate和DSP时间值；EndingAudioDirector在指定EndingScene的Intro首次消费，MusicManager.ResumeAtSample按照采样率与循环范围换算并接续已走过的进度，不退回曲首。目标加载期间沿用现有Unity场景生命周期，不新增常驻对象或额外音源。直接打开EndingScene没有快照时从曲首开始；取消、非目标Single场景和新Play清理未消费值。MusicManager两个新API仅在此显式调用，不改变普通Play行为。

BGM06引用既有用户同源文件，SHA256 b38418ae27d8649a0f77872848cb75848b8d92de3d2c3d3071e606928a549ce7；没有复制或重新编码该音乐。两段鼓点以原MP3逐字节导入，PCM/DecompressOnLoad确保采样时钟稳定，关闭Normalize、不裁剪、不变速，仍经过原音效滑条。

## 本次验收记录

实际报告位于工作区output/Level05OpeningVerse_20261018。IntroPlay/verified.json负责完整原声和标题真实GPU帧、同帧首字/音效、自然结句、取消/缺cue回退、HE/BE回归；入口联测报告另列。仅结果PASS才视为通过，不将测试夹具内设置机关完成等同为完整通关机关验收。本次未重新构建安装包、未宣称共享主编辑器已热刷新。


最终实测（本版）：两段原文件SHA一致；首字与对应音源在同一帧从0秒开始，第一段完整持续约9.74秒、第二段在4.465秒附近自然结束；星/野采样位置分别4.56533/5.41866秒，对分析起音点偏差约40/14毫秒。两份报告共确认字幕完整逐字、原标题图和参数恢复、取消不重启第二段、缺cue回退取消、HE保留最终CG、BE原曲起播及取消。

真实工厂入口首先验证未完成双压板不能进入，再在测试内存恢复已完成资格，执行原碰撞入口、两句黑场、原LoadSceneAsync和EndingBattle.Start，最终进入Fighting。BGM首字帧243即起播，切场前5.440秒、目标5.824秒，DSP接续误差约21毫秒、最大倒退0秒；原180秒/五次坚持门槛保持。该夹具不等同于重玩完整双压板解谜。场景文件与BuildSettings校验未变，未写用户存档。


## 2026-10-19 最新要求：鼓声与 BGM 并播，恢复原字幕与整图标题

本节取代本文件和此前文档的“原声卡点 / 字幕与音效同长 / 星野拆字卡末尾鼓点”规则。两段诗及原两份鼓声不删改；BGM06 继续从工厂离场首字开始，原跨场采样交接保持。EndingView.Introduction 恢复原 Say 的普通 ScreenTextPresenter：12字/秒、停留3秒、淡出0.8秒、手动换行和句间间隔0.8秒；不调用 ShowAudioTimed，不读取鼓声采样，不等待音效结束。两段诗完整结束后原章节图整图1.2秒渐入、2秒停留、0.6秒渐出，之后原黑幕1秒揭开及原玩法提示；原图、引号、字号、排版与剧情不改。

原两段音效通过 SayIntroduction 订阅对应实际 MessageBegan 各一次，响后立即解除订阅；使用原 SfxManager、View owner、ignoreListenerPause=true，原声自然结束。没有新增运行组件/AudioSource/管理器，没有改音乐 MixGain、音量滑条或全局时间。两条专用 cue 的 volume 从1分别调为0.25/0.15，保留原 Clip/GUID/片段/优先级；只平衡这两份原素材，让音乐持续可闻，不改变其他音效。音乐与音效仍分别遵循用户原滑条，用户主动静音不被覆盖。

CancelEndingPresentation、禁用和销毁均取消本次起句订阅并停止 View owner；代次检查保留，取消后不启动下一段或标题。无音效库/Clip 时诗句仍按原时间自然完成，标题不依赖音效可用性。ScreenTextPresenter.ShowAudioTimed 公共接口暂留作兼容而不再用于本开场；SfxManager.TryGetPlaybackTime 保留供第二关猫头鹰防叠音及其他既有调用。坏结局按整曲播放与昼夜循环、工厂入口、原感官/弹幕/死亡选择/存档不改。

当前候选验证输出：output/StarNightMix_20261019；实际运行结果另附报告，不沿用旧卡点测试作为本版证据。
