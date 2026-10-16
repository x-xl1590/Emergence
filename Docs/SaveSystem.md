# 三槽存档、标题与音量设置

## 场景与操作

- 标题沿用 `Assets/Scenes/Start Scene.unity` 的 UI/Panel 下 StartButton、ContinueButton、SettingButton、ExitButton；设置复用 SettingPanel 的 music、sound UGUI Slider。
- 游戏沿用用户改名后的 `Assets/Scenes/GameScenes.unity`。构建入口为 Start Scene，然后 GameScenes；不恢复已删除的 PerceptionWatcher。
- 开始游戏直接进入全新游戏并播放开场，不弹出选槽，也不沿用上局档位。继续游戏、暂停菜单存档打开三槽选择；手动保存覆盖非空槽前确认，取消不改原档。首次保存成功后绑定所选槽，之后自动存档跟随该槽。
- 标题继续按钮始终显示；没有存档时点击仍显示三个“空存档”槽位。空槽/无法读取的槽不能载入；有效槽显示检查点对象名、保存时间。
- 新游戏强制播放开场；继续强制跳过，复用 PlayerRespawn 定位、满血、保护与镜头同步，感官全部关闭，不触发死亡提示。
- 暂停期间设置、存档、确认面板不会解除暂停。Esc 依次关闭确认、设置/槽选择、暂停；原密码和 NPC 优先级保留。
- 返回标题前保存当前进度到当前槽；保存失败留在游戏并提示。直接从 GameScenes 测试且未选档时，返回标题先选择保存槽。重试仍只走死亡复活，不复位箱子。
- 退出游戏在构建中退出应用，在 Unity 编辑器中结束 Play。

## 保存范围

| 保存 | 不保存 |
| --- | --- |
| 当前检查点稳定 ID、已解锁感官、已领取能力物体 | 玩家临时位置、生命、当前感官开启组合 |
| 永久开门（包含密码门）、双板装置完成结果 | 压力板当前按压、未完成蓄力、密码输入数字 |
| 一次性检查点触发器已使用状态 | 箱子位置、怪物位置、弹丸、气味轨迹、当前对话 |
| 区域独白完整完成结果（包括镜头返回） | 未读完或中途取消的演出进度 |

更新检查点、解锁感官、永久机关完成时标记待保存，LateUpdate 合并同帧变化后自动写当前槽，避免在开门回调中保存半完成状态。重复开关感官不写盘。新游戏首次手动保存前不写入任何槽位；已有槽位绑定时，正常退出应用也尝试保存。

退出后继续会重建游戏场景，箱子回编辑期位置；本局死亡/重试不会移动箱子。

文件位于 `Application.persistentDataPath/Saves/slot-1.json` 至 `slot-3.json`。写入先生成并校验 `.tmp`，再替换正式文件、保留 `.bak`。正式文件损坏时尝试备份，两个文件都无效时禁止继续。不提供云同步、多设备同步或自动迁移未来版本。

## 新增类与职责

| 文件（Assets/Scripts 下） | 职责、挂载与依赖 |
| --- | --- |
| World/SaveData.cs | 纯数据快照和单个机关记录，无场景引用 |
| World/SaveRepository.cs | 三槽 JSON 文件读写与备份，无 MonoBehaviour |
| World/SaveSession.cs | 跨场景保存加载意图和当前槽，不持有场景对象 |
| World/SaveIdentity.cs | 挂在检查点、门、装置、拾取物及检查点触发器上的稳定序列化 ID |
| World/GameSaveController.cs | 挂 Level Flow，引用 LevelFlow、PlayerRespawn、玩家 SenseController；缓存带 ID 对象，订阅永久变化、恢复数据 |
| UI/SaveMenuController.cs | 标题 UI 与 Game HUD 各一份；引用槽位、确认、状态文本、设置与游戏存档控制器；处理按钮操作 |
| UI/AudioSettingsPanel.cs | 两个 Canvas 各一份常驻控制器，引用设置子面板及两个原生 Slider |
| UI/AudioPreferences.cs | 独立 PlayerPrefs 音量和变更事件，不随新游戏清空 |
| UI/AudioVolumeSource.cs | 普通 AudioSource 音量分类，订阅设置变更；场景 Background Music 使用 Music 分类 |

拆分使菜单不负责序列化、重生不负责文件操作、机关不依赖 UI。原有组件仅增加永久结果恢复接口和变化事件；没有构建通用任务/存档框架。

```mermaid
classDiagram
SaveMenuController --> AudioSettingsPanel
SaveMenuController --> GameSaveController : 手动保存
SaveMenuController --> SaveSession : 新游戏与继续
SaveMenuController --> SaveRepository : 槽位信息
PauseMenuController --> SaveMenuController : Esc子面板优先
SaveSession --> LevelFlow : 开场加载意图
GameSaveController --> LevelFlow : GameplayStarted
GameSaveController --> SaveIdentity : 稳定ID映射
GameSaveController --> SaveData : 快照
GameSaveController --> SaveRepository : 写入JSON
GameSaveController --> PlayerRespawn : RestoreCheckpoint
GameSaveController --> SenseController : RestoreUnlocked
GameSaveController --> Door : 永久状态
GameSaveController --> DualPlateCharge : 完成结果
GameSaveController --> SensePickup : 已领取
GameSaveController --> RespawnPointTrigger : 已触发
GameSaveController --> DialogueTrigger : 已完成独白
AudioSettingsPanel --> AudioPreferences
AudioVolumeSource --> AudioPreferences
HearingPresenter --> AudioPreferences : 音效增益
HearingNoisePresenter --> AudioPreferences : 音效增益
```

## Inspector 配置

- 两个场景的 `Background Music / AudioSource / Audio Clip` 留空，拖入各自背景音乐即可。循环和 Music 音量分类已接线。
- NPC、机关、怪物声音仍在原 SoundEmitter 等组件中配置 Clip，通过 HearingPresenter 播放并乘音效音量；噪声陷阱同样归音效。音量不影响听觉声纹、声音事件或逻辑。
- 普通新增 AudioSource 可挂 AudioVolumeSource，Channel 选 Music/Effects，Base Volume 是自身基础音量。动态 Hearing Cue 不要再挂此组件，避免重复乘增益。
- 调整布局和图片可直接编辑各 Canvas 子对象；控制器必须常驻，只隐藏子面板。新增 UI 用现有中文 TMP 字库。
- 新增或复制检查点、永久机关后运行 `Perception → UI → 接入三存档与标题设置`，为新对象生成 ID、修复重复 ID；工具先保存当前场景，再接线并保存两个场景。不要手改现有 ID，否则旧档不能匹配。
- 重命名/移动原场景对象不会更改 ID；删除已存档对象或更改场景路径后，旧档会被明确拒绝，避免静默丢失进度。
- 新增区域独白同样通过上述接线工具补齐 SaveIdentity。`DialogueCompleted` 缺省为 false，旧档兼容；继续还原，新游戏重置。具体配置见 [DialogueUpgrade.md](DialogueUpgrade.md)。

## 验证

2026-10-11：Unity 编译及 `SAVE_CHECKS_PASS` 跨场景 Play Mode 回归通过，标题设置与三槽界面已检查实际显示。尚未执行最终平台构建。

`Perception → UI → 验证三存档与标题设置` 使用独立临时目录执行跨场景 Play Mode 检查，不写玩家正式存档；测试后恢复音量。覆盖三槽独立、备份恢复、UGUI 按钮/滑条、覆盖确认、新游戏开场、继续检查点复活、机关及拾取保留、箱子复位。最终构建验证另行执行。

## 2026-10-15 封面按钮 PNG

`Start Scene / UI / Panel` 的 StartButton、ContinueButton、SettingButton、ExitButton 使用用户提供的两张透明 PNG：`Assets/Art/UI/TitleButtons/TitleButton_Normal.png`（蓝色常态）与 `TitleButton_Pressed.png`（灰色按下态）。原 PNG 字节不改；Sprite 导入只裁掉外围透明空白，两态使用同一裁剪矩形，关闭压缩及 Mipmap。

四个原 UGUI Button 继续使用 Sprite Swap：Image 默认、悬停、选中及禁用的图片引用为蓝图，Pressed Sprite 为灰图。保留按钮当前宽度、中心、顺序与点击事件，将高度统一约束为 86.3，Image 等比显示，避免边角压扁。四个标题标签保留圆体、字号28及原文案，只将文字改为适配浅底的深灰。设置、存档和覆盖确认子面板保持原样。

当前干净封面 `Assets/Art/1014/592fbde9ffd92c9ef8ff7699405ecfec.png` 与用户效果参考一致，继续沿用；不把绘画软件截图作为游戏背景。开始、继续、设置、退出与音效仍使用原 SaveMenuController 和 UiAudioFeedback，没有新增运行时逻辑。

一次性编辑期工具位于 `Assets/Tests/Editor/TitleButtonPngInstaller.cs`，只保存标题场景的目标视图字段，保留前后场景副本并验证其余组件未变。原按钮资源留在原位。常态、按下态与两种尺寸的真实 UGUI 渲染预览及检查报告放在桌面工作区 `工作材料/20261015_封面按钮PNG替换`。

## 2026-10-16 异步载入

新游戏/继续仍保留原槽位、确认与启动意图，SaveSession.Launch现在返回LoadSceneAsync的AsyncOperation。标题先显示“载入中”，按资源进度更新简短百分比，准备完毕才进入；_busy避免重复点击。未绑定槽位的返回标题仍先询问保存，没有采纳快照里绕过询问的旧版本。
