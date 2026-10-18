# 第二关进入第三关：地图内狐狸吟唱

2026-10-18 用户最终更正：进入游戏画面后先出音乐，再在地图画面上让金色文字一句一句浮现。原四句诗保留；不使用黑场狐狸对话框、人名、立绘或逐字打字机。

## 实际流程

原第二关出口 → 原目标 RespawnTransition（0.8 秒渐黑）→ PlayerRespawn.CommitTransfer 登记第三关落点 (69.48, 55) → 0.8 秒揭幕、恢复游玩 → 吟唱先响 1 秒 → 原四句诗依次整句淡入 0.65 秒、停留 4 秒、淡出 0.7 秒，句间 0.4 秒。

显示使用原得意体，浅金色 #DBD19C（RGB 0.86 / 0.82 / 0.61，与普通旁白一致），无描边；文本中心在画面高度 72% 处、左右各留 8%，不增加背景面板。诗句仍由 NarrativeQuotation 包一对中文双引号。保留原地图与碰撞、检查点/存档身份、BGM 规则及移动许可。

旧 Chapter03Entrance UI 子树已移除，继续保持无实例、无入口。目标 RespawnTransition 保持 Chapter03Entrance 为空、Messages 为空、HoldSeconds 为 0。第三关实际狐狸普通对话/立绘/阶段剧情、三条假路坠落漫画、第一至第二关雪行 CG 均保留。

## 组件职责与生命周期

没有新增 MonoBehaviour。

- `Level03FoxChant` 负责本段开始条件、诗句顺序及让位。Awake 获取既有玩家 Health；OnEnable 订阅检查点、交谈、死亡与字幕完成事件，OnDisable 退订并释放本组件持有的音源/文字。真实转场中的检查点通知只登记请求，等转场完全结束才播放。读档 RestoreCheckpoint 不登记入场请求。暂停、关听觉、普通剧情占屏时清掉当前显示并保留句序，恢复后先响乐，再从当前句重新淡入；交谈、死亡或转到其它检查点取消本段。
- `ScreenTextPresenter.ConfigureWholeLineFade` 是专用实例的运行时模式，整句只改变 alpha，不发逐字通知；其他实例默认保留打字机，ConfigureTiming 可恢复原模式。该类仍不控制移动、暂停或感官规则。
- 入场点距狐狸约 16.9 单位，超出既有听觉范围 8。入场用原 SfxManager 的 L03_FOX_CHANT owner 循环播放同一吟唱素材；走入原空间声源范围后释放该补充声部。听觉关闭不播放；不禁用狐狸或世界声源，不改声音逻辑。原 BGM 由 GameplayAudioDirector 管理。
- `Level03FoxChant-Gold.mat` 是本段独立材质副本：白 Face 与透明 Outline，金色来自 TMP 顶点颜色。原 NPC 共享纯黑得意体材质保持。

## Inspector 接线

沿用 Level03FoxChant 上原 Story/Fox/Player/Senses/Song/Flow/Respawn/WorldFlow/OrdinaryText/Lyrics。Entry Checkpoint 指向原第三关 Transform 521232174，Sfx 指向场景唯一 SfxManager 554293389，Entry Chant Cue 为 L03_FOX_CHANT。时间参数见流程；Hearing Distance 保留 8。

Lyrics 保持独立无框 ScreenTextPresenter 880310190304，TMP 880310190313 指向得意体与 Level03FoxChant-Gold 材质。RectTransform 880310190311 使用宽度随屏幕变化的锚点，文本字号 42。

## 验证边界

使用工作目录 output/狐狸入场金字_20261018 的独立 Unity 副本验证，不保存原工程场景。实际验证结果另见该目录 Validation 报告；未执行完整通关或构建。


2026-10-18颜色统一：狐狸吟唱TMP880310190313的m_fontColor与m_fontColor32已同步到开场/普通/死亡/检查点/结局旁白使用的浅金；独立材质FaceColor仍为白色且Outline为0，ScreenTextPresenter只改变alpha。只修改该文字颜色，不改原诗、字体、位置、整句淡入时序或音频。已静态核对实际序列化字段与材质，未因本次颜色配置重跑整套Play或构建。
