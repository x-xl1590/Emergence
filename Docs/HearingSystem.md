# 听觉与歌唱 NPC

## 本轮确定的规则

- 拾取听觉后自动解锁并开启，按 2 切换；未获得不能通过按键启用。
- 世界声源持续模拟。关闭听觉只停止玩家音频和方向提示，不取消机关或 NPC 歌唱。
- 声音穿墙，墙体不衰减音量；距离按 `(1 - 距离 / 范围)²` 衰减，范围外不可听。
- 压力板从未按到按下、门从关到开时各自产生一次声音。持续踩板不重复播放；释放/关门本轮不发声。门初始化防夹时的临时开放不发声。
- NPC 默认持续唱歌；玩家已解锁且开启听觉、距离不超过 1.2、按 E 才开始交谈。首版交互需与 NPC 同侧，使用 VisionBlocker 检查近距离通路；这不影响隔墙听歌。
- E 继续，末句后结束，Esc 提前结束。交谈时玩家停止移动，NPC 停歌；结束后恢复。关闭听觉、离开距离、NPC 禁用或玩家死亡同样退出。世界与怪物继续运行。
- 暂不增加听觉怪物、主动呼喊、脚步声、分支对话或任务系统。现阶段建立信息与交互收益，声音暴露风险尚未接入，不能视为已完成听觉涌现闭环。

## 当前场景与 Inspector

沿用 `Assets/Scenes/PerceptionWatcher.unity`，保持现有房间、出生点、压力板与门的位置。Sound Field 是独立场景对象，不放在玩家下面。

| 选择对象 / 组件 | 可以配置的内容 |
| --- | --- |
| World / Hearing Pickup → SensePickup | Sense 为 Hearing，Enable On Pickup 开启；拾取物是淡青色菱形 |
| World / Singing NPC → SingingNpc | Display Name、Dialogue（按数组顺序显示） |
| Singing NPC、Pressure Plate、Door → SoundEmitter | Clip 暂时全部为空；Radius 默认 8 世界单位、Loudness、Duration；Origin 可指向视觉对象中心 |
| Player → HearingPresenter | Volume、Show Directions、Indicator Radius、Color；Line Material 已引用开场线条材质 |
| Player → InteractionController | Talk Range 默认 1.2；Interaction Blockers 引用 VisionBlocker |
| Sound Field → SoundField | Capacity 默认最多 64 个有效事件；同一声源的新事件替换旧事件 |

NPC 的 Body 当前使用占位图片，替换 SpriteRenderer.sprite 即可；只有 Body 渲染器加入 WorldVisualGroup。关闭视觉隐藏 NPC 图片，不关闭它的 Collider、脚本或歌声。无视觉时仍可循听觉与 NPC 对话。

新增机关后选择菜单 **Perception → 接入听觉与歌唱 NPC**，为当前场景已有压力板和门补上 SoundEmitter / MechanismSoundRelay。重复执行不重复创建拾取物、NPC 或声场，不清空已有 Clip；菜单不自动保存，完成后正常保存场景。新建其他地图时每个场景配置自己的 Sound Field。

## 表现方案及限制

声道左右由声源方向在摄像机右向量上的投影计算，距离控制音量。采用 2D AudioSource 手动声像，避免俯视摄像机高度改变衰减；不使用 3D 墙体声学。未来填入音效优先使用单声道素材，先以耳机试听并调整 Radius / Loudness。

玩家周围显示朝向声源的淡青色短弧，远处更细、更暗，近处更宽、更亮，缓慢向外呼吸。主角淡黄菱形、撞墙淡黄线与听觉提示颜色区分；短弧不揭露房间轮廓。立体声本身无法完整表达屏幕上下，短弧补足上下方位。最多呈现最强的六个声源，其余仍保留在声场。

没有音频素材时仍发出逻辑声音与短弧，AudioSource 不播放空 Clip。拿到资源后填入对应 SoundEmitter.Clip 即可。一次声音生命周期至少覆盖音频长度；重新打开听觉从事件当前播放进度接入，不从头回放过期声音。交谈结束恢复唱歌时从一轮新歌声开始。

目前对话框使用 IMGUI 作为轻量原型，不新增 Canvas 或对话框架。后续若制作美术 UI，可将 InteractionController 的 OnGUI 提取为独立呈现组件；不改变 NPC 和声场规则。

## 验证入口与手动体验

`Perception.EditorTests.HearingChecks.RunBatch` 只供隔离工程运行：包含场景接线、真实拾取、远近和左右、穿墙无衰减、空音频提示、反复切换、事件过期、压力板与门独立发声、对话中死亡及复活状态。机关的多来源与防夹由现有 `PressurePlateChecks.RunBatch` 回归检查。

2026-10-04：Unity 2022.3.62f3 隔离工程脚本编译、HearingChecks 与 PressurePlateChecks 均通过（日志分别包含 HEARING_PASS、PRESSURE_PLATE_PASS）。场景回写前核对了源文件哈希；全部既有对象保留，原有 Transform 的位置、旋转、缩放和父级未改变。未进行目标平台构建或最终听感验收。

手动在主场景 Play：拾取淡青色听觉 → 关闭视觉只留听觉 → 沿短弧接近 NPC → E 交谈/继续、Esc 退出 → 按 2 关闭再开启 → 在压力板与门附近观察各自短暂方向提示。实际声音方向、混音和弧线观感必须等填入音频后再试听调整；无音频自动检查不能替代听感验收。
