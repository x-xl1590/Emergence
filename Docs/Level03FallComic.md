# 第三关 PSD 坠落漫画

用户新资源为《未命名作品.psd》。本次从原像素分层/分格提取，不重绘人物、文字或气泡；只替换第三关假路首次坠落的 CG。现有脚本/meta GUID、三条假路、落点、碰撞与原传送流程保持。

## 画面与顺序

源画布2101×3162；运行时五张PNG为1080×1625，同一完整画布。高精度提取与检查产物留在工作区 `output/第三关PSD掉落CG_20261018`；工程只接专属资源目录 `Assets/Art/Level03FallComic`，不覆盖第一关共享漫画。

| 顺序 | 原画内容 | 图片 | 开始淡入 |
| --- | --- | --- | --- |
| 1 | 上右踩裂冰面 | `Level03_Fall_01_IceBreak.png` | 0秒 |
| 2 | 大跨格人物坠落 | `Level03_Fall_02_Falling.png` | 1.6秒 |
| 3 | 下右惊叫特写 | `Level03_Fall_03_CloseUp.png` | 3.4秒 |
| 4 | 下左地下落地 | `Level03_Fall_04_Landing.png` | 5.2秒 |

每格淡入.35秒，已出现的格子保持；最后一格完全显示后整页停留2.2秒，整页淡出.4秒。内容整体最初淡入.25秒。四张透明图共用白纸底与相同页矩形，最终叠合还原原构图，跨格人物属于第二步而不切断。整页始终等比居中，宽高不超过安全区80%，边距24参考像素；外部黑留边，不增加镜头缩放、正文、按钮或逐字效果。

`Level03_Fall_Complete.png` 为完整合成图，作为 `_page` 兼容回退；分格为空、缺图或画布尺寸不一致时完整显示它，不跳格。所有图片直接作为Texture2D用于RawImage，保留原UV。纹理使用sRGB、Alpha透明、Clamp、无MipMap，最大2048；不用更改共享图片导入设置。

## 触发与首次规则

原雪洞目标Transform1557322336（世界142.8,-2.5），保留RespawnTransition1557322339。唯一入口白名单为原LevelEnd639287598、1066397534、947283458；真出口270821398与迷宫返回674109128不加入。

1. 原PlayerRespawn接受假路请求并占用过渡；OnStarted调用原冰裂Endpoint一次。
2. 原黑幕完全覆盖后才迭代PlayBeforeCommit。若原Level03FoxStory.FallCount为0，显示四格；若已成功掉落过，直接正常完成，保留CanPlay接受重复坠落的行为。
3. 原PlayerRespawn只在序列正常完成、源/目标/生命仍有效时CommitTransfer，再向Story提交真实次数；取消、失效和死亡不提交或计数。
4. 第一次继续原黑幕台词，再揭幕。第二次起过渡文字返回空，原揭幕结束.15秒后通过原DialogueFlow对话框显示全括号内心独白；第四次起重复第三段。详见[狐狸剧情](Level03FoxStory.md)。

首次门槛只读原成功记录，不增加“CG已播”存档。首次CG取消后重新触发仍从第一格开始；已有成功次数的旧档和继续游戏不补播。普通死亡、重试、读档不进入假路演出。冰裂音仍随每次实际接受的假路过渡播放，并遵守听觉与原音效滑条。

## 职责、依赖与生命周期

没有新增MonoBehaviour。`Level03FallComicSequence`仍只负责本次画面/起始反馈，继承既有CheckpointTransferSequence。PlayerRespawn继续管理黑幕、暂停、位移、检查点提交与清理；Story负责次数与台词；原AudioCueEndpoint/SfxManager负责冰裂；没有新AudioSource或全局状态。

运行时Canvas只创建一次，在本场景中带DontSave，排序32701。整页CanvasGroup统一控制纸底与四格；各RawImage只改变自身alpha。LateUpdate按真实Screen.safeArea重新等比排版，不改地图或玩家Transform。无缩放演出时钟适用于原PlayerRespawn已暂停的黑幕阶段，序列本身不写Time.timeScale。

Clear重置代次、关闭画面并停本次音效；源失效、禁用或销毁使用同一清理。旧协程检查代次，不会在新播放中重新显示旧画面；正常完成才给FinishedNormally=true。OnDestroy释放运行时Canvas。后续跳过CG仍以正常完成交还原传送，不把“跳过画面”当拒绝过渡。

## Inspector

| 字段 | 配置 |
| --- | --- |
| `_story` | 原唯一Level03FoxStory |
| `_sources` | 三个原假路LevelEnd，顺序不影响白名单 |
| `_page` | `Level03_Fall_Complete` Texture2D |
| `_panels` | 上表四项，每项Texture和RevealSeconds |
| `_fadeInSeconds` / `_panelFadeSeconds` | .25 / .35秒 |
| `_holdSeconds` / `_fadeOutSeconds` | 2.2 / .4秒 |
| `_contentFraction` / `_pageInset` | .8 / 24 |
| `_fractureAudio` | 原AudioCueEndpoint88000000000000214 |

调参只影响表现，不改变碰撞、触发范围、落点或世界规则。`Page`和`PageAlpha`保持兼容；新增只读`PanelCount`与`CurrentPanel`用于检查，CurrentPanel从0开始，隐藏为-1。分格模式PanelCount为有效数组长度，全图回退为1。

## 落地独白与告别配乐的边界

落地对白由原Story在真实Commit时排队，不在CG脚本中写对白、暂停或计数。每次第二/三阶段使用无SaveIdentity、碰撞禁用的临时DialogueTrigger，供原DialogueFlow显示；取消/死亡/读档不留下待播。与七个持久剧情记录分开。

NpcDialogueView 仅在独白时，根据主角 Image 实际绘制范围临时增加正文左边距，防止4:3等比例下立绘遮住句首。布局随窗口变化更新；普通NPC会话、隐藏或禁用时恢复原边距，不改字体、字号、图片或场景 RectTransform，无新增 Inspector 配置。

用户《第二次见狐狸CG》的新循环用途从最后狐狸叫住开始，延续第四关入口CG及入场后。该音乐由原Story音乐记录、GameplayAudioDirector房间配置与MusicManager实现；本CG类不播放/重置BGM。告别前保留原感官曲，告别后剧情曲优先；听觉、普通暂停、音量设置保持。具体记录ID与Inspector见[狐狸剧情](Level03FoxStory.md)。

## 验证边界

新PSD逐格CG底层已在隔离工程完成133项Play检查。追加实际Play通过首落门槛、三条原假路的真实移动触发、第二/三次揭幕后对话框全文、最后叫住即起曲、取消仍播放、循环回环及进入第四关完整CG/落地的音源进度连续；普通暂停和听觉门控通过。91项通过的首轮有两项测试漏恢复听觉，保留原失败记录；修正测试后61项补测全部通过、运行错误0，实现没有为此修改。

读档相关使用原 RestoreCompleted/RestoreCheckpoint 路径并重新开启听觉，确认音乐记录恢复且不补播独白；不等同于完整存档菜单/跨进程读档验收。独白窗口防遮挡另做4:3/16:9专项截图；全部结果位于工作目录 Validation。

测试为功能专项，临时关闭无关伤害/自动对白，未修改场景文件或正式存档。第三次后继续复用第三段文本的代码路径保留；本次落地对白专项实测至第三次。未执行完整迷宫通关、完整游戏通关或目标平台构建。
