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


## 真出口至工厂漫画配乐补齐（2026-10-19）

用户指出工厂入口漫画应当已经播放《第二次见狐狸》。核查确认告别Cue及119.64秒原MP3/GUID正确，但真出口不要求玩家先触发气味告别；旧测试预置告别音乐令牌，漏测了未告别直接离开的合法路径。该路径的吟唱会随原传送Listener暂停，CG也没有主动申请告别曲。不能据截图断言玩家具体走了哪个分支，本轮覆盖两种进入方式。

现有Chapter04EntranceComicSequence新增可选Music Director与Entrance Music Cue接线（906990373、BGM_L03_FOX_DEPARTURE_LOOP）。只在原CanPlay白名单校验、PlayerRespawn占用过渡后，OnStarted申请一次原Director音乐owner请求，priority40、requiresHearing=true、ignorePause=true；不新增AudioSource/管理器或存档状态。同曲只更新暂停许可并保持原采样，不重头；未有告别曲时接上用户原曲，不标记LastWarning或任何对白完成结果。

正常两页九格播放完仍保留owner到原提交和揭幕全部结束，Clear成对ReleaseMusic；未成功的finally、源门失效、取消、禁用和销毁同样释放。无引用的旧资产维持原行为；不逐帧申请音乐，听觉开关由原Director门控，音乐音量由原MusicManager/AudioPreferences管理。漫画雨声沿原独立SFX池，原对白、PSD图片/顺序/时长、传送、机关和碰撞保持。

工厂原房间Normal恢复BGM_L04_FACTORY_RAIN，Arrival Sequence明确指向880318040001、Arrival Transfer Cue及Transfer Continuous Cue保留告别曲；实际揭幕结束才切工厂曲。普通读档/工厂内部点不补播漫画或告别。第三关原真实告别令牌照常起曲，不能用本补齐取代告别对白；原告别到CG按同一曲目接续，原吟唱四诗循环保持。

本轮隔离原Play从无告别令牌的真实入口、实际ScentMarker独白/告别令牌和工厂完整CG两条路径核验。结果见工作区output/FoxDepartureContinuity_20261019；正式源资产只在通过后接入。未经本轮执行的整关通关/平台构建不视作已通过。


## 工厂天气雨声恢复（2026-10-19）

本次用户指出工厂BGM及雨声不对。现本地BGM_L04_FACTORY_RAIN的Clip仍与用户桌面Level_4_Factory Rain.mp3逐字节相同（SHA256 f4ed6d7d1641304b3f00adf7a4231871ec7edb77e80831f6b775802b2fc805e2），保持原volume .38，不另换曲或音轨。上一轮狐狸至工厂漫画的owner40、同曲采样延续和揭幕后切工厂曲保留。

雨声恢复git5931902中的早期RAIN_VEIL_LOOP：Assets/Audio/Imported/Sfx/RAIN_VEIL_LOOP.wav，GUID a555dabbb2df289438558e130ff3c63c，16秒/48kHz/双声道，原cue Volume=1、Loop=true。现文件与工作区“涌现_程序化音效_v1/WAV/Loops”原交付字节一致。10月15日9714c27曾换成01_雨声_连绵阴雨_循环.wav并降到.16（额外约-15.9dB），本次只恢复该cue的clip与原增益，不重剪或复制音频，不恢复备用密雨。两版来源均为程序合成，不能写成找回实录雨声或用户已试听认可。

另修复WeatherAudioFeedback只与父检查点精确相等的问题。新增可选Transform[] Additional Checkpoints：主Anchor2075100963及其子节点覆盖实际入口363961002，显式额外1973909053及其子节点覆盖结局前区域；其它资产默认空数组。匹配只读原PlayerRespawn.CurrentRespawnPoint，不按玩家距离猜房间。工厂GameplayAudioDirector固定Ambient Cue清空，游玩雨雪只由原WeatherAudioFeedback单owner按真实双板天气管理：0雨、1雪、2停止雨/雪且保留原切星提示；主点/额外点同天气不重启loop，离房/禁用清理。原压力板、门、天气发射器、伤害/AI/存档和听觉关闭世界模拟保持。

RAIN_HEAVY_LOOP、共享SNOW_AIR_LOOP、寒风CG/雪人/狐狸配乐和音效不改；漫画雨声继续复用恢复后的RAIN_VEIL_LOOP，正常Clear后交给Weather，转场期间仅漫画owner可忽略Listener暂停。普通游玩雨声继续遵守听觉、音效滑条、Sfx静音与原用户暂停。

隔离Unity原Play专项位于工作区output/FactoryAudioRestore_20261019，源场景及存档不写盘；检查实际主入口/额外点BGM、真实板天气0/1/2/回退、单雨声、暂停/听觉/死亡重生/离房清理，正式源资产在通过后窄接入。此专项不等于完整关卡通关或平台构建。


本轮同时补回原漫画880318040001缺失的Sfx554293389/Senses817159307引用；原UpdateRain先前因两引用为0不工作。Weather在IsTransitioning期间明确StopOwner，直到原漫画Clear/揭幕结束才接管。只补现有字段，不新增组件；狐狸CG音乐字段及原图/时长保持。


### 本次原件再次确认与标题（2026-10-19）

本次用户所附Desktop/歌曲精选/Level_4_Factory Rain.mp3与当前Catalog的完整SHA仍f4ed6d7d1641304b3f00adf7a4231871ec7edb77e80831f6b775802b2fc805e2；原音轨/GUID不重导，CG结束揭幕后实际切本曲。入口八字改为原三句正常结束后原地显示，不再要求向主厂区走20单位；原字号/金色/字体/渐入时长和原音乐门控保持。新增Show Title At Arrival及真实入场/读档边界见[Chapter04EntranceComic.md](Chapter04EntranceComic.md)最新章节。


最终截图复核同时清理标题独立Material的_OutlinePixels=0；得意体当前是自定义像素描边shader，只清TMP _OutlineWidth不会去掉5.5px黑边。本改动仅FactoryArrivalStory创建的DontSave材质，不改共享字体/Shader/其它文字；原76号/金色/时序不变。已追加实际画面专项验证。


## 2026-10-19：雨声降低、工厂主题增强

用户试玩后要求第四关雨声稍低、BGM更清楚。原BGM_L04_FACTORY_RAIN及Level_4_Factory Rain.mp3字节/GUID保持，房间最终RoomGain=1.18（约+1.44dB）；狐狸告别漫画的明确临时音乐owner仍RoomGain1，不借此换曲。WeatherAudioFeedback与本关Chapter04EntranceComicSequence各新增默认1的Rain Gain，只有实际工厂两个实例为.65（约-3.74dB），在SfxManager指定owner循环声部的AudioPreferences校准之后相乘。

SfxManager.SetLoopGain只修改已存在的(id,owner)循环声部，不重启播放、不改库内RAIN_VEIL_LOOP音量或原wav，不影响别的房间雨声；Voice释放/重用gain归1，雪/星天气维持1。原听觉、暂停、单owner交接、主/额外检查点匹配和所有切天气规则保持。此次两项相对调整使工厂BGM相对雨声约改善5.2dB，手机与桌面都按相同相对gain生效，用户静音/滑条不被覆盖。
