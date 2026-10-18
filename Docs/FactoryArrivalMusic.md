# 工厂入场后音乐（2026-10-18）

用户最新指定：第四章漫画放完、进入工厂后，播放《Level_4_Factory Rain.mp3》。此前“告别狐狸音乐一直延续到工厂游玩”的配置被这一要求替代。

## 资源与场景接线

- 已有资源 `Assets/Audio/AudioCatalog_20261015/Music/f4ed6d7d_Level_4_Factory Rain.mp3` 与本次桌面《歌曲精选/Level_4_Factory Rain.mp3》SHA-256 完全一致：`f4ed6d7d1641304b3f00adf7a4231871ec7edb77e80831f6b775802b2fc805e2`，直接复用其 GUID `7fe7aa7336ae55c6b4b0761b78fda89e`，不重复导入。
- 原 `MusicLibrary` 的 `BGM_L04_FACTORY_RAIN` 仍为循环、音量 `.38`。
- `GameScenes` 的 `GameplayAudioDirector` 工厂房间（检查点 `2075100963`，额外检查点 `1973909053`）的 Normal Cue 改为 `BGM_L04_FACTORY_RAIN`。
- Arrival Sequence 明确引用原 `Chapter04EntranceComicSequence` `880318040001`，Arrival Transfer Cue 与 Transfer Continuous Cue 都是 `BGM_L03_FOX_DEPARTURE_LOOP`。

## 时序及职责

`GameplayAudioDirector.RoomMusicBinding` 新增可选入场演出/入场曲配置，不新增 MonoBehaviour 或 AudioSource。它仍只读取原 `PlayerRespawn.IsTransitioning` 和原演出的 `FinishedNormally`，不接管漫画、传送、暂停、对白或存档。

1. 第三关告别和第四章漫画期间，当前检查点仍属第三关，延续原狐狸告别循环。
2. 漫画成功后原流程在黑幕内提交工厂检查点；工厂房间发现这次漫画已成功、传送尚未揭幕完毕，继续同一首告别曲，原音乐管理器同曲不重头。
3. 原揭幕完成、`IsTransitioning` 结束，工厂房间改选 `BGM_L04_FACTORY_RAIN`，沿用现有 `.6` 秒交叉淡化。
4. 落地三句对白沿用原音乐压低与会话暂停例外；对白完毕恢复原音乐增益。普通暂停、听觉开关和用户音乐滑条仍然有效。
5. 工厂读档、普通复活或内部检查点没有这次成功漫画，直接选择工厂曲。退出/取消入场不会假提交工厂音乐；第二、第三关音乐与最终星夜曲不改。

石天使原追逐临时配乐保留；本次仅修改工厂正常探索背景音乐。

## 验收

已在 Unity 2022.3.62f3 隔离工程完成 PlayMode 验收，15 项检查通过，运行期错误 0：原曲文件一致、循环 Cue 与两处检查点接线；通过原 `TryTransfer` 完整播放两页漫画与揭幕时保持告别曲，揭幕完成切换工厂曲；实际 AudioSource 引用指定 Clip 且循环；关闭/恢复听觉、工厂额外检查点与无漫画的读档选曲正确。

日志位于本次工作区 `output/HealthAndFactoryMusic_20261018/MusicValidation`：`result.txt` 为 `PASS`，`checks.txt` 列出通过项，`runtime-errors.txt` 为空。未运行移动端构建，不以编辑器验收替代设备试听。
