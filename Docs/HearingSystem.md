# 听觉与歌唱 NPC

## 本轮确定的规则

- 拾取听觉后自动解锁并开启，按 2 切换；未获得不能通过按键启用。
- 世界声源持续模拟。关闭听觉只停止玩家音频和方向提示，不取消机关或 NPC 歌唱。
- 声音穿墙，墙体不衰减音量；距离按 `(1 - 距离 / 范围)²` 衰减，范围外不可听。
- 压力板从未按到按下、门从关到开时各自产生一次声音。持续踩板不重复播放；释放/关门本轮不发声。门初始化防夹时的临时开放不发声。
- NPC 默认持续唱歌；距离不超过配置范围（默认 1.2）、按 E 开始交谈，无需解锁或开启听觉。交互需与 NPC 同侧，使用 VisionBlocker 检查近距离通路；这不影响隔墙听歌。
- 主场景使用暂停式立绘对话：E 补全文字/继续，末句后结束，无 Esc 跳过。未获得或关闭听觉只显示一句 `............`；开启听觉才显示原台词和主角回应。交谈时世界暂停、NPC 停歌，结束恢复；NPC 禁用或玩家死亡会清理会话。阅读中外部关闭听觉改显省略号，不再直接退出。旧无 DialogueFlow 的测试入口同样支持省略号，保留原距离退出方式。详细规则见 [DialogueUpgrade.md](DialogueUpgrade.md)。
- 暂不增加听觉怪物、主动呼喊、脚步声、分支对话或任务系统。已接入区域型听觉陷阱，让持续接收声音本身承担负荷风险，见 [HearingNoise.md](HearingNoise.md)；发声吸引怪物仍未实现。

## 当前场景与 Inspector

沿用 `Assets/Scenes/PerceptionWatcher.unity`，保持现有房间、出生点、压力板与门的位置。Sound Field 是独立场景对象，不放在玩家下面。

| 选择对象 / 组件 | 可以配置的内容 |
| --- | --- |
| World / Hearing Pickup → SensePickup | Sense 为 Hearing，Enable On Pickup 开启；拾取物是淡青色菱形 |
| World / Singing NPC → SingingNpc | Display Name、Dialogue（按数组顺序显示） |
| Singing NPC、Pressure Plate、Door → SoundEmitter | Clip 可配置音频，也可留空；Radius 默认 8 世界单位、Loudness、Duration；Origin 可指向视觉对象中心 |
| Player → HearingPresenter | Volume、Show Directions、Indicator Radius、Color；Line Material 已引用开场线条材质 |
| Player → InteractionController | Talk Range 默认 1.2；Interaction Blockers 引用 VisionBlocker |
| Sound Field → SoundField | Capacity 默认最多 64 个有效事件；同一声源的新事件替换旧事件 |

NPC 的 Body 当前使用占位图片，替换 SpriteRenderer.sprite 即可；只有 Body 渲染器加入 WorldVisualGroup。关闭视觉隐藏 NPC 图片，不关闭它的 Collider、脚本或歌声。无视觉时仍可循听觉与 NPC 对话。

### 复制 NPC

- 在同一场景 Hierarchy 复制完整 Singing NPC 根对象，可保留 SoundEmitter.Field 与 Clip；每个实例使用独立声源 ID、位置和对话状态，不需要给玩家配置 NPC 列表。
- 每次新增或复制后，将新 NPC 的 Body（SpriteRenderer）加入 World → WorldVisualGroup → Renderers 数组。这个列表属于外部对象，复制 NPC 不会自动扩展它。现有听觉接入菜单也不会补登记已有 NPC。
- 从 Project 拖入 Singing NPC.prefab 时，需指定场景 Sound Field，并填写 Clip。当前预制体这两项为空；预制体资产不能保存场景声场引用。Origin 可留空，表示使用 NPC 自身位置。
- 可分别修改 SingingNpc 的 Display Name、Dialogue 和 SoundEmitter 的 Clip、Radius、Loudness；保留根对象的非 Trigger 碰撞体供 E 交互检测。

2026-10-06 检查：主场景四个 NPC 的 Field 均与玩家 HearingSensor 指向同一有效 Sound Field，Clip 均引用 bg.ogg，交互碰撞体齐全。已补齐三个复制体缺失的 Body 显隐引用；隔离 Unity 检查四个 NPC 隐藏/显示均通过。仅修改场景显隐列表及必要的图片引用，不新增脚本或修改 NPC 位置、音频和对话。

新增机关后选择菜单 **Perception → 接入听觉与歌唱 NPC**，为当前场景已有压力板和门补上 SoundEmitter / MechanismSoundRelay。重复执行不重复创建拾取物、NPC 或声场，不清空已有 Clip；菜单不自动保存，完成后正常保存场景。新建其他地图时每个场景配置自己的 Sound Field。

## 表现方案及限制

声道左右由声源方向在摄像机右向量上的投影计算，距离控制音量。采用 2D AudioSource 手动声像，避免俯视摄像机高度改变衰减；不使用 3D 墙体声学。未来填入音效优先使用单声道素材，先以耳机试听并调整 Radius / Loudness。

玩家周围显示朝向声源的淡青色短弧，远处更细、更暗，近处更宽、更亮，缓慢向外呼吸。主角淡黄菱形、撞墙淡黄线与听觉提示颜色区分；短弧不揭露房间轮廓。立体声本身无法完整表达屏幕上下，短弧补足上下方位。最多呈现最强的六个声源，其余仍保留在声场。

没有音频素材时仍发出逻辑声音与短弧，AudioSource 不播放空 Clip。拿到资源后填入对应 SoundEmitter.Clip 即可。一次声音生命周期至少覆盖音频长度；重新打开听觉从事件当前播放进度接入，不从头回放过期声音。交谈结束恢复唱歌时从一轮新歌声开始。

2026-10-11 对话框已迁移为 Game HUD 下常驻 UGUI：NpcDialogueView 读取 InteractionController 的名字、正文和交互提示，使用 TMP 显示；InteractionController 不再包含 OnGUI。NPC 内容与声场规则保留，配置见 [InteractionUI.md](InteractionUI.md)。

## 验证入口与手动体验

### 循环歌声启动恢复（2026-10-06）

NPC 在 OnEnable 请求循环歌声。如果当时 SoundField 尚未启用，Emit 会忽略该请求，但旧版 SoundEmitter 已记为正在循环，之后只更新不存在的事件位置，导致音频与短弧均缺失；结束对话重新发布事件才恢复。隔离测试确定性复现了这一顺序问题，普通场景启动未自然复现。

现在 SoundField.MoveSource 返回是否找到事件，SoundEmitter 在 LateUpdate 中发现事件缺失且声场已启用时补发循环。已有事件只更新位置，保留播放序号与起始时间；Stop 和交谈会取消循环，不会被自动恢复。一次性机关音效不补发。类依赖和 Inspector 接线不变，无需调整音频导入设置。

新增 `Assets/Tests/Editor/NpcHearingStartupChecks.cs`，仅供隔离工程批处理，使用场景实际 Clip 检查首次开启听觉、交谈停歌恢复、听觉切换、声场晚启用及重启。播放状态自动检查不能代替耳机听感验收。

Unity 2022.3.62f3 隔离验证：修复前延迟启用测试出现 `loop=True registered=False playing=False`；修复后 `registered=True playing=True`，并输出 `NPC_HEARING_STARTUP_PASS`。已有 `HearingChecks` 回归输出 `HEARING_PASS`。本次未修改主场景或音频资产，未进行目标平台构建。

`Perception.EditorTests.HearingChecks.RunBatch` 只供隔离工程运行：包含场景接线、真实拾取、远近和左右、穿墙无衰减、空音频提示、反复切换、事件过期、压力板与门独立发声、对话中死亡及复活状态。机关的多来源与防夹由现有 `PressurePlateChecks.RunBatch` 回归检查。

2026-10-04：Unity 2022.3.62f3 隔离工程脚本编译、HearingChecks 与 PressurePlateChecks 均通过（日志分别包含 HEARING_PASS、PRESSURE_PLATE_PASS）。场景回写前核对了源文件哈希；全部既有对象保留，原有 Transform 的位置、旋转、缩放和父级未改变。未进行目标平台构建或最终听感验收。

手动在主场景 Play：未获得听觉时靠近 NPC 按 E，应只显示 `............`，继续结束；拾取听觉后沿短弧接近 NPC，按 E 交谈/补全/继续直到结束，应显示原文和主角回应；结束后关闭听觉再次交谈，应恢复省略号。主场景对话没有 Esc 跳过。在压力板与门附近观察各自短暂方向提示；实际声音方向、混音和弧线观感仍需试听，自动检查不能替代听感验收。
