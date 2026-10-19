# 工厂通关至星野与五段死亡原文

工厂是雨雪切换、双箱蓄力这张地图，历史层级仍叫 L05。沿用原 `40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口`，进入的正式第五关为 `Assets/Scenes/EndingScene.unity` 星夜弹幕场景。

入口调整到蓄力门后的可达通道中心 `(196.14,30.6)`，触发框 `2.4×0.9`。原存档检查点及身份保留，落点置于 `(196.14,29.25)`，在触发框之前；读档不会因出生在触发框中立刻再次载入。新增 `_requiredCharge` 引用原 DualPlateCharge，完成双箱触觉蓄力才允许离开，仍要求四感官已经解锁。只响应真实玩家的非 Trigger 碰撞体与当前有效重叠，不接收探测器、箱子或旧位置回调。

原 EndingEntrance 曾在玩家对象上 GetComponent 查找 PlayerRespawn，但管理器实际挂在 Level Flow，得到空引用后直接返回，因此不会进入下一关。现在 `_respawn` 在 Inspector 明确引用原 Level Flow 管理器，仍由原入口负责保存检查点与跨场景加载。淡黑后，专用 ScreenTextPresenter 逐句显示剧本的排污管道／黑色大海原文，完成才加载星野。它是原 Ending Fade 下新增的字幕对象，不复用日常提示队列。中途禁用会清掉字幕和遮幕，归还玩家与时间／音频。

结局原 Narration 对象处于禁用状态，Show 会直接返回，导致旧开场文字也被跳过；现已恢复启用。EndingView 的开场保留剧本“光的栅栏一一倒下……”和“我和你深入一切的禁地……”两段完整原文。现有 EndingAudioDirector 在 Intro 时播放原库 BGM06（实际为 Star Night），允许它穿过演出暂停；实际战斗仍按听觉状态控制音乐。

按用户本轮确认，通关离场的专用 Ending Fade Image 改为纯黑。进入第五关后先保持黑场一帧，让原音乐控制器启动星夜，再开始旁白。两段诗各在原 ScreenTextPresenter.MessageBegan 真正起句时播放一次原 STAR_DRUM_HIT，经过原音效音量；等待句间间隔时不提前敲鼓，标题和玩法提示均不额外敲鼓。

第二段完整结束后，原 Canvas 下的独立 `Chapter Title 星野` 当前使用程序化艺术字 PNG：`Assets/Art/UI/ChapterTitles/Starfield_Title_Gold.png`。字形来自 Noto Serif SC 530 轮廓，转路径后加入淡金平涂、星芒、切口、星轨与拉长收笔。PNG为1221×618真透明，UGUI Image中心700×354、保留比例、不接收射线、初始透明；原对象和组件fileID保留。它整图淡入1.2秒、停留2秒、淡出0.6秒。黑幕在两诗及章节标题期间始终保持；标题结束后黑幕1秒淡开，再显示原有“尽你所能躲避星辰的变轨！”提示，之后由原 EndingBattle 开始战斗。没有增加按钮、跳过键或新玩法。

EndingView 的鼓声回调在实际起句后立即退订，正常结束、禁用和销毁均清理；禁用还停止属于此 View 的声音并清标题 alpha。标题动画使用未缩放时间，不改动世界时间或原战斗暂停管理。章节标题字段使用Graphic，统一通过color.a淡入，兼容旧TMP引用；若仍引用TMP才设置“星野”文字和完整可见字符。生成脚本、轮廓SVG、路径数据及OFL保留在 `Tools/Art/StarfieldTitle`，没有图片生成模型参与。没有新增流程管理器。

EndingBattle 新增本局 DeathCount，与原 ContinueCount 分开。每次真正战斗死亡先按 DeathCount 播对应黑场原文，再显示原继续／放弃菜单；放弃感官不重置死亡诗的序号，第五段以后沿用第五段。原 180 秒（三段各 60 秒）、阶段重试、放弃感官不可恢复、保留全部感官坚持五次的真结局均不改变。

五段按用户截图保留引号、标点和换行：

1. “精神自诞生起，就是为了永世接受折磨！”
2. “透过半月形的植物眼，留意<br>新星的外壳和黄道十二宫的运行”
3. “低语的耳朵将目送爱随鼓声远去，<br>沿着微风和贝壳飘向不谐的海滩”
4. “她钟爱的伤口痛苦地愈合。<br>我的鼻孔看见她的呼吸灌木般燃烧。”
5. “当我天生的五官看见，<br>手指将忘却嫩绿的拇指”

取消叠在菜单上的旧“若你选择触碰，便要接受疼痛”，保留原询问配置和按钮。真结局标题为“你好世界”，普通结局使用用户截图的夜海、召唤与泰晤士河原文。旧界面关闭了标题／正文对象，结果页现明确启用剧情文本，并为长段落留出合适的正文区域；日常功能菜单保持原显示范围。

“继续感受”已恢复固定金字 `(0.86,0.82,0.61)`，采用原黑金框和字体。EndingContinueTextFlow 保留序列化身份及旧预览入口，但只在启用时赋固定金色，不再逐帧循环变色；不修改“放弃一种感官”的边缘表现。

验证在隔离工程完成：真实玩家从通关门后物理移动到出口、未完成禁止跳关、黑场与中途取消清理、实际跨场景加载、Star Night 开场与原文、五次真实死亡的诗／菜单先后顺序、原真结局进度及固定金字。未重新构建发布包。

```mermaid
classDiagram
EndingEntrance --> PlayerRespawn : 明确引用Level Flow管理器
EndingEntrance --> DualPlateCharge : 检查完成
EndingEntrance --> ScreenTextPresenter : 工厂离场原文
EndingEntrance --> EndingBattle : 加载原结局场景
EndingBattle --> EndingView : 死亡原文后再选择
EndingView --> ScreenTextPresenter
EndingView --> SfxManager : 原击鼓音效
EndingView --> Graphic : 星野PNG或旧TMP标题淡入
EndingAudioDirector --> EndingBattle : 读取Intro和战斗阶段
EndingAudioDirector --> MusicManager : Star Night
EndingContinueTextFlow --> TMP_Text : 固定金字
```

本轮场景修改范围：GameScenes 仅改专用离场 Image 的颜色；EndingScene 仅改原 EndingView 的演出配置、原 Canvas 子引用，并追加章节标题的四个 UGUI 块。两段离场叙述和两诗已逐字核对用户原文，原存档/资格/传送/战斗/死亡配置保留。备份、差异范围和本轮验证位于 `工作材料/20261018_工厂至星野衔接`；主编辑器当前窗口恢复与内存场景重载尚未验证。

2026-10-18 本轮验证独立于上面的旧关卡验证：27项空场景 Play 时序检查通过，使用真实字幕、音效及音乐管理器，以合成音源验证请求和声部时点（没有冒充正式音频试听）。覆盖两次击鼓与实际起句同步、入队不提前击鼓、CRLF换行兼容、暂停中配乐、整词标题完整淡入淡出、纯黑不漏底、原提示在揭幕后显示，以及禁用退订与声音 owner 清理。36项正式场景只读核对通过，生产演出相关源文件与隔离测试副本哈希一致。

另在隔离工程用正式 EndingScene 的真实 Canvas、Noto 字库和配置生成两段诗、标题半透明与全显共4张1280×720 GPU预览；四帧均无缺字、文字溢出或越出视口，已逐张目视确认。预览不进入Play、不调用剧情事件、不保存源场景。证据分别为任务目录下 `Validation/play-checks.json`、`Validation/final-scene-audit.json`、`Validation/final-source-check.json` 和 `Preview/preview-report.json`。主工程同时存在其他聊天的移动UI改动，本轮保留；没有重新验证整局通关或发布包，也没有强制重启主编辑器。

随后按用户“程序化艺术字”要求，将同一标题对象改为透明PNG Image，只改该标题Rect和Graphic组件两块，未新增场景对象。新一轮37项隔离Play检查通过：旧TMP标题与新Image标题均完整淡入淡出，两诗两鼓、暂停中演出与黑场规则不变。TMP旧引用以原生alpha赋值保证精确归零，Image用color.a且保留RGB。正式PNG/Meta、标题两块和6个衔接方法均与测试快照一致；其他聊天同步新增好结局CG已保留，没有据此宣称整份EndingView文件相同。

艺术字另有4张实际UGUI GPU预览全部通过；Image精灵为1221×618、显示Rect700×354，透明度0.5/1均正确，保留比例且不越出视口。黑场正文两帧保持原样。生成源、透明像素检查、接线范围及本轮验证分别在 `工作材料/20261018_星野艺术字` 的Source、generation-report.json、scene-art-wiring.json、Validation和UnityPreview。当前主编辑器内存重载仍未确认；无需用户手动接线。

## 感官丢失诗句与精神力最终选择（2026-10-18最新用户确认）

本节覆盖之前按死亡次数固定轮播、全放弃自动进入“行至无我”的说明。普通真实死亡仍只进入原继续/放弃选择，并保留真实 DeathCount；诗句不按死亡次数播放。实际确认放弃视觉、听觉、嗅觉、触觉后，各自播放相应原诗，顺序跟随玩家本次选择；不改写原诗、不在取消确认时消费。视觉对应植物眼、听觉对应耳朵、嗅觉对应鼻孔、触觉对应手指。保留原符号倒放、感官提交与弹幕碎散，匹配黑场诗完整结束后再恢复原阶段。

全部四感官丢失后保留原 3 秒无害行走，随后显示“继续感受”和“放弃精神力”。继续仅恢复无害行走，不恢复四感官、不累计 HE 坚持；选择放弃精神力还须原确认面板明确确认。精神诗“精神自诞生起，就是为了永世接受折磨！”仅在这最后一次确认后出现，随后归入已有 Partial/BE 夜海原文及结果。没有伪造第五次死亡。全保留四感官坚持五次、四感官完成 180 秒（三段各 60 秒）仍为 HE；部分放弃完成原阶段仍为 BE。

EndingBattle 沿用已有状态、暂停和接口；EndingView 只增加显式感官→诗映射及原按钮最后一次标签/确认，不新增场景或管理器。Outcome.None 枚举和旧媒体字段保留兼容，但实际 Finish 将旧 None 输入归入 Partial；现有 EndingAudioDirector 在 Cinematic/Result 自然选用 BE 路由，无需修改音频代码。结局内感官和精神力选择不写回关卡存档，没有新增 SaveData 字段。

两个结局均先完整黑场原文，再播放已有适用 CG，最后结果页；此前经过验证的字幕完成、取消及媒体保护逻辑保留。原 BE 媒体槽为空，全部放弃没有保留感官出生视频，不冒用好结局或旧无我 CG。功能最后二选一 9 字、确认与返回 7 字；完整诗句与旁白属于剧本。标题与玩法提示为“现在，尽你所能躲避星辰的变轨！”。

2026-10-18最新补齐：星野开场两段、死亡询问和五段感官/精神诗统一由NarrativeQuotation补中文双引号，原有引号不重复；按实际丢失顺序选诗不变。夜海Partial在原文结束后播放独立雨景昼夜CG，见[排版边界](NarrativeQuotation.md)与[坏结局CG](BadEndingCG.md)。


## 2026-10-18 最新配乐与原声时序

本节取代上文“音乐到Intro才开始”和“两段都用STAR_DRUM_HIT”的旧行为。BGM06从工厂排污黑场首字开始，黑海后按实际采样位置接续到星野。光的栅栏、我和你两段分别使用用户的新原音效；第一段首字和原声同步、整段与音效同长，第二段末尾两大鼓点分别显示原手写星/野标题。原两句工厂叙述、两段星野诗、章节图、玩法提示、机关、感官和结局判定均保留。详细时间表与测试证据见[StarNightOpeningTiming.md](StarNightOpeningTiming.md)。


## 2026-10-19 最新要求：鼓声与 BGM 并播，恢复原字幕与整图标题

本节取代本文件和此前文档的“原声卡点 / 字幕与音效同长 / 星野拆字卡末尾鼓点”规则。两段诗及原两份鼓声不删改；BGM06 继续从工厂离场首字开始，原跨场采样交接保持。EndingView.Introduction 恢复原 Say 的普通 ScreenTextPresenter：12字/秒、停留3秒、淡出0.8秒、手动换行和句间间隔0.8秒；不调用 ShowAudioTimed，不读取鼓声采样，不等待音效结束。两段诗完整结束后原章节图整图1.2秒渐入、2秒停留、0.6秒渐出，之后原黑幕1秒揭开及原玩法提示；原图、引号、字号、排版与剧情不改。

原两段音效通过 SayIntroduction 订阅对应实际 MessageBegan 各一次，响后立即解除订阅；使用原 SfxManager、View owner、ignoreListenerPause=true，原声自然结束。没有新增运行组件/AudioSource/管理器，没有改音乐 MixGain、音量滑条或全局时间。两条专用 cue 的 volume 从1分别调为0.25/0.15，保留原 Clip/GUID/片段/优先级；只平衡这两份原素材，让音乐持续可闻，不改变其他音效。音乐与音效仍分别遵循用户原滑条，用户主动静音不被覆盖。

CancelEndingPresentation、禁用和销毁均取消本次起句订阅并停止 View owner；代次检查保留，取消后不启动下一段或标题。无音效库/Clip 时诗句仍按原时间自然完成，标题不依赖音效可用性。ScreenTextPresenter.ShowAudioTimed 公共接口暂留作兼容而不再用于本开场；SfxManager.TryGetPlaybackTime 保留供第二关猫头鹰防叠音及其他既有调用。坏结局按整曲播放与昼夜循环、工厂入口、原感官/弹幕/死亡选择/存档不改。

当前候选验证输出：output/StarNightMix_20261019；实际运行结果另附报告，不沿用旧卡点测试作为本版证据。
