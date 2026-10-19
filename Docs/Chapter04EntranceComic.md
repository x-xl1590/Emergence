# 第四章：原漫画逐格与工厂落地剧情

2026-10-18，用户最新上传《未命名作品(14).psd》《未命名作品(15).psd》，本次以两份新 PSD 的内嵌合成替换此前 JPG 切片。保留全部原画、人物新增细节、文字和气泡，只导出九格 PNG；完成页与源 PSD 合成的 RGBA 逐像素一致，最大差值 0。原 PSD 只读，副本保存在 Tools/Art/Chapter04EntranceComic/Sources/P01_RainEnd_20261018.psd、P02_FactoryEntry_20261018.psd；旧 JPG 保留作历史来源。

每行严格从右往左，再向下：雨结束上方大格→下方右侧雨滴人物→下方左侧看见工厂；工厂进入右上呼喊→左上回声→左侧滴答→中间横格→右下进去看看→左下叹息。原气泡/文字随整格出现，不新增箭头或改文字。第一页“雨滴”、第二页右上“请问有人吗”跨过竖格线，右格使用原气泡轮廓和内部的透明扩展，先出现时也保持完整；左格随后仍在原坐标出现。第一页面保留在左，第二页在右展开；安全区80%等比布局、0.35秒逐格淡入和原入出黑场保持。页内时刻分别0/4/7.5及0/3.5/6.5/9/13.5/15.5秒，页长12/19秒。

实际顺序：第三关原正确出口270821398→原黑幕→两页漫画→原传送提交363961002并渐出黑幕，工厂场景显露→原NpcDialogueView与DialogueFlow的主角独白三句→对白完整结束、恢复移动→玩家走到上方宽阔厂区→顶部放大的金色“雨幕如帘，檐下幽暗”八字标题渐入，3.5秒后渐出。

三句由用户确认，使用原主角立绘与对话框，可用原E/点击继续推进：

1. 有人吗
2. 好像没人回话呢
3. 唉，还是要自己寻找离开这里的方法

## 类与接线

`Chapter04EntranceComicSequence`保留现有实现和9张RawImage，不增加运行时脚本、文字图层、新气泡、绘图shader或背景生成组件。原九张 PNG 与 .meta GUID 不变，场景只更新该组件的 Bounds、Page Size（2101×3162）和 Page Gap（70）；原时序/出口/Story/HUD 引用不变。导入各平台 Max Size=4096，以容纳2101像素宽格，关闭 Read Write，Clamp/Trilinear 并生成 Mipmap（全分辨率线稿缩到画面时抗锯齿），保留原压缩策略；两张气泡扩展启用 Alpha Is Transparency。它只负责漫画和暂时隐藏HUD，沿用原PlayerRespawn的遮幕、暂停、传送/检查点提交与取消。原正确出口白名单不变，其他假门、死亡/重试和读档不播放。

新增 `Assets/Scripts/Level04/FactoryArrivalStory.cs` 实现已有 `ICheckpointTransferStory`。只在成功的正确传送OnCommitted后排队，向原转场返回空旁白列表，避免旧四句黑场文字重复。原工厂RespawnTransition的空消息停留改0；原PlayerRespawn与传送所有权不改；CheckpointTransitionPresenter仅在用户最新要求下为剧情正文外包中文引号。

FactoryArrivalStory以-200顺序在原传送归还暂停后的下一次Update、PlayerController读移动前请求原DialogueFlow。三句话全是DialogueSpeaker.Player；不依赖听觉/视觉开关，沿用原打字机、立绘、字体、继续按钮和会话暂停。原DialogueFlow完成后才恢复移动；Story等玩家走到上方宽阔厂区矩形后，再用0.35秒间隔、0.6秒淡入显示顶部76号得意体金字；入口走廊不显示。标题不占暂停、不阻挡鼠标，按安全区定位；暂停/其它会话时暂隐，恢复后继续，死亡/禁用清理。

场景只改原工厂目标的组件列表、子节点列表、holdSeconds和漫画数组/尺寸/故事引用。Story880318040010挂363961001，引用原PlayerRespawn1508458338、Player817159306、Health817159315、DialogueFlow1703722153。新增子对象880318040020～23只作为原DialogueTrigger完成令牌，BoxCollider2D始终禁用，不加入物理机关或新触发区域。这个令牌是本次场景的会话状态；没有新增SaveData字段，继续游戏不靠区域触发重播。

原传送成功之后才有入场独白；传送取消不出现。原DialogueFlow唯一拥有会话暂停，Story不写Time.timeScale。标题Canvas运行时创建并复用、DontSave，销毁时清理。所有人物、碰撞、机关、音乐、感官和存档身份保持。

## 验证

实际隔离Play证据见工作区 `output/Chapter04OriginalPagesRTL_20261018/Play`：16:9和4:3实际GameView，9格自然播放、两页最后一行RTL、工厂显露后三句完整主角对话、76号得意体金字仅在恢复移动后出现、HUD恢复、普通死亡/读档不重播、三种传送取消和Canvas复用。以verified.json为准。没有操作共享正式Unity窗口或打包。

当前复现分格使用 `Tools/Art/Chapter04EntranceComic/export_new_psd.py`（依赖 Pillow、numpy、psd-tools），默认读取同目录 Sources 中两份新 PSD；`--out` 指定导出目录，`--deps` 可指定 psd-tools 依赖目录。panels.json 记录源SHA、原坐标、透明扩展和时序。旧 JPG/旧 PSD 导出脚本仅留作历史工具。

最新位置/字形/死亡引号检查见工作区output/NarrativePolish_20261018/Play，区域坐标和排版边界见[剧情双引号与标题](NarrativeQuotation.md)。

最终字形检查：标题实例单独关闭得意体预设描边，金色与76字号保持；不修改共享字库材质。实际16:9与4:3截图及字形/无溢出检查见工作区output/NarrativePolish_20261018/FontPreview。


## 新 PSD 接入验收（2026-10-18）

工作区 output/Chapter04NewPSD_20261018/Verification 保存无损重组和跨界气泡预览；Play/verified.json 保存隔离副本实际从第三关正确出口进入、两种比例的九格淡入与落地对白/暂停恢复、取消恢复的结果。验收副本禁用了伤害和自动存档以隔离演出，不代表重新验证全关卡玩法；未操作正式 Unity 的运行状态、未构建安装包。


## 入口漫画雨声（2026-10-18）

第四关第一格开始淡入时即播放现有 `RAIN_VEIL_LOOP`（沿用工厂雨声音量），持续到传送揭幕结束。`Chapter04EntranceComicSequence` 新增 Inspector 引用原 `SfxManager`、玩家 `SenseController` 与 Rain Cue；不增加全局音频组件。仍由原音效音量控制，关闭听觉停止，恢复听觉后继续本次雨声。

漫画以自身作为声部 owner，只允许该雨声忽略原转场的 ListenerPause。正常漫画结束暂不停止，原 PlayerRespawn 在揭幕后调用 Clear 时停止该 owner；同帧解除暂停，原 Director 的工厂环境雨声接手，避免两条可听雨声叠加。取消、失效或禁用也清理 owner 和请求，不能重启遗留雨声。普通暂停仍暂停工厂雨声。狐狸离开 BGM、漫画九格/时序、落地对白与传送规则保持原配置。

验证：隔离工程实际从原正确出口走入，完整播放12+19秒两页；首格雨声、原BGM同音源连续、提交/揭幕无可听雨声叠加、房间接手与暂停、听觉切换、取消/禁用、取消后实际死亡重生均通过。证据在工作区 `output/第四关CG雨声_20261018/verification.json` 与 `Play01`、`Play02Cleanup`。171份运行时代码的Player/Editor两种编译均零错误；未操作共享正式Unity、未重新验证全关卡或打包。


### 入口配乐owner（2026-10-19）

Chapter04EntranceComicSequence在原OnStarted申请原Director的BGM_L03_FOX_DEPARTURE_LOOP（40、需听觉、仅本转场允许Listener暂停），直到揭幕后的Clear释放。已播同曲保持进度，未触发告别的合法出口也接原《第二次见狐狸》，不伪造对白完成；非成功finally/失效/禁用/销毁对称清理。没有新增运行时类/声源；原雨声/图片/顺序/对白/碰撞保留。场景新增Music Director906990373、Entrance Music Cue；工厂正常探索恢复Factory Rain，详细边界见[FactoryArrivalMusic.md](FactoryArrivalMusic.md)。


## 工厂入口八字直接显示（2026-10-19最新要求）

用户再次明确本次《Level_4_Factory Rain.mp3》是工厂CG结束进入后的配乐，并反馈入口没有“雨幕如帘，檐下幽暗”。本次重新计算原件/当前导入/旧归档完整SHA相同，均f4ed6d7d1641304b3f00adf7a4231871ec7edb77e80831f6b775802b2fc805e2，223.80秒；不重复导入或换原声。CG及揭幕继续原第二次见狐狸曲，实际IsTransitioning结束后切BGM_L04_FACTORY_RAIN，.38循环，现有听觉/暂停/滑条/石天使激活配乐规则保持。

八字没有丢，是原规则要求三句结束后再走到世界x182～214/y19～25主厂区；入口在(192.13,-1.42)，需要再向上走约20单位，且先死亡会取消待播。本次按最新入场反馈取消这段额外步行门槛：保留原三句完整对白与继续操作，结束并归还控制后，站在原入口就以原0.35秒延时、0.6秒渐入、3.5秒停留、1秒渐出显示“雨幕如帘，檐下幽暗”。保持得意体76号、原金色、无描边、顶部安全区和中文引号；不增加暂停、面板或移动阻挡。

现有FactoryArrivalStory新增可选Show Title At Arrival（场景880318040010=true）；旧Title Area字段保留为关闭开关时的区域模式。真实OnTransferCommitted仍只接受原source270821398。首次成功入场且completion未完成继续原三句；completion已完成的再次真实入场只排标题，等揭幕结束可操作才显示，不复读指导。普通读档/RestoreCheckpoint、重生不会伪造OnCommitted或自动补标题；Cancel/死亡/禁用清理，暂停/其它会话时隐藏并保留原标题时间，恢复接续。无新增类、存档字段、剧情token或全局管理器，原传送/雨声交接/机关与美术保持。

旧“必须进入主厂区”的验收仅作历史记录。本轮在隔离原Play完整进入CG，实测实际音乐Clip、原三句和不移动即可显示标题，并以原相机/AudioListener录下；具体结果位于output/FactoryArrivalTitle_20261019。旧APK快照确实仍是工厂normal狐狸曲/arrival未接的过时配置，本次源码验收后更新试玩快照；不能把旧包表现当成新源码结果。


最终截图复核同时清理标题独立Material的_OutlinePixels=0；得意体当前是自定义像素描边shader，只清TMP _OutlineWidth不会去掉5.5px黑边。本改动仅FactoryArrivalStory创建的DontSave材质，不改共享字体/Shader/其它文字；原76号/金色/时序不变。已追加实际画面专项验证。
