# 第四章：原漫画逐格与工厂落地剧情

2026-10-18，按用户最后确认的两张JPG及播放顺序执行，覆盖此前PSD重组、重做气泡、拆字延后与补画方案。两张新图的人物、背景、原文字和原气泡保持原样，只切成9张PNG逐格淡入。逐格重组与原JPG解码RGB逐像素一致；原文件哈希不变，完整原JPG另存Tools/Art/Chapter04EntranceComic/Sources。未采用先前生成的补画或新气泡。

每行严格从右往左，再向下：雨结束上方大格→下方右侧雨滴人物→下方左侧看见工厂；工厂进入右上呼喊→左上回声→左侧滴答→中间横格→右下进去看看→左下叹息。原气泡/文字随整格出现，不新增箭头或改文字。第一页面保留在左，第二页在右展开；安全区80%等比布局、0.35秒逐格淡入和原入出黑场保持。页内时刻分别0/4/7.5及0/3.5/6.5/9/13.5/15.5秒，页长12/19秒。

实际顺序：第三关原正确出口270821398→原黑幕→两页漫画→原传送提交363961002并渐出黑幕，工厂场景显露→原NpcDialogueView与DialogueFlow的主角独白三句→对白完整结束、恢复移动→玩家走到上方宽阔厂区→顶部放大的金色“雨幕如帘，檐下幽暗”八字标题渐入，3.5秒后渐出。

三句由用户确认，使用原主角立绘与对话框，可用原E/点击继续推进：

1. 有人吗
2. 好像没人回话呢
3. 唉，还是要自己寻找离开这里的方法

## 类与接线

`Chapter04EntranceComicSequence`保留现有实现和9张RawImage，不增加文字图层、新气泡、绘图shader或背景生成组件。它只负责漫画和暂时隐藏HUD，沿用原PlayerRespawn的遮幕、暂停、传送/检查点提交与取消。原正确出口白名单不变，其他假门、死亡/重试和读档不播放。

新增 `Assets/Scripts/Level04/FactoryArrivalStory.cs` 实现已有 `ICheckpointTransferStory`。只在成功的正确传送OnCommitted后排队，向原转场返回空旁白列表，避免旧四句黑场文字重复。原工厂RespawnTransition的空消息停留改0；原PlayerRespawn与传送所有权不改；CheckpointTransitionPresenter仅在用户最新要求下为剧情正文外包中文引号。

FactoryArrivalStory以-200顺序在原传送归还暂停后的下一次Update、PlayerController读移动前请求原DialogueFlow。三句话全是DialogueSpeaker.Player；不依赖听觉/视觉开关，沿用原打字机、立绘、字体、继续按钮和会话暂停。原DialogueFlow完成后才恢复移动；Story等玩家走到上方宽阔厂区矩形后，再用0.35秒间隔、0.6秒淡入显示顶部76号得意体金字；入口走廊不显示。标题不占暂停、不阻挡鼠标，按安全区定位；暂停/其它会话时暂隐，恢复后继续，死亡/禁用清理。

场景只改原工厂目标的组件列表、子节点列表、holdSeconds和漫画数组/尺寸/故事引用。Story880318040010挂363961001，引用原PlayerRespawn1508458338、Player817159306、Health817159315、DialogueFlow1703722153。新增子对象880318040020～23只作为原DialogueTrigger完成令牌，BoxCollider2D始终禁用，不加入物理机关或新触发区域。这个令牌是本次场景的会话状态；没有新增SaveData字段，继续游戏不靠区域触发重播。

原传送成功之后才有入场独白；传送取消不出现。原DialogueFlow唯一拥有会话暂停，Story不写Time.timeScale。标题Canvas运行时创建并复用、DontSave，销毁时清理。所有人物、碰撞、机关、音乐、感官和存档身份保持。

## 验证

实际隔离Play证据见工作区 `output/Chapter04OriginalPagesRTL_20261018/Play`：16:9和4:3实际GameView，9格自然播放、两页最后一行RTL、工厂显露后三句完整主角对话、76号得意体金字仅在恢复移动后出现、HUD恢复、普通死亡/读档不重播、三种传送取消和Canvas复用。以verified.json为准。没有操作共享正式Unity窗口或打包。

复现分格用 `Tools/Art/Chapter04EntranceComic/export_original_pages.py`，原图保存在同目录Sources。旧PSD导出脚本仅留作历史工具，不是当前显示素材来源。

最新位置/字形/死亡引号检查见工作区output/NarrativePolish_20261018/Play，区域坐标和排版边界见[剧情双引号与标题](NarrativeQuotation.md)。

最终字形检查：标题实例单独关闭得意体预设描边，金色与76字号保持；不修改共享字库材质。实际16:9与4:3截图及字形/无溢出检查见工作区output/NarrativePolish_20261018/FontPreview。
