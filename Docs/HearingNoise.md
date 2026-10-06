# 区域型听觉陷阱

## 已确认规则

- 区域一直存在；只有玩家与区域重叠且听觉开启时累积负荷，不依赖视觉或触觉。
- 默认持续聆听 8 秒达到满负荷，75% 起进入临界预警，即默认最后 2 秒。区域内不论是否正在对话都累积。
- 离开区域或关闭听觉后逐渐恢复，默认满负荷恢复到零需 6 秒；快速切换不清零，再进入继承余量。
- 多个区域共用玩家的一份负荷，只取积累速度最快的区域，不叠加。
- 满负荷向 Health 请求当前剩余生命值的伤害，走既有死亡重生流程；沿用伤害与重生保护，保护结束后若仍持续接收满负荷噪声才死亡。关闭听觉或离开可以停止伤害请求。
- 任意原因重生都会清零负荷。过关传送不清零，在落点重新判断区域并正常恢复或积累。
- 红色短弧从稀疏发展到密集、抖动和近乎闭合的红环。无视觉仍保留；关闭听觉停止音频和新声纹，现有声纹停止抖动并随恢复缩短、淡出。
- 噪声音量默认上限 0.35；普通听觉音频在满负荷时降至原接收音量的 30%，仍受原距离衰减。离开噪声或关闭听觉后停止噪声遮蔽。青色方向短弧仍准确，不改变声场与世界逻辑。
- 本版不增加声音怪物、切换冷却、复杂失真或程序合成噪声；音频引用留空，红弧和死亡规则仍生效，最终遮蔽程度需填入音频后试听。

## Inspector 与复制

主场景 `PerceptionWatcher` 已接入两个玩家组件，并新增根对象 **Hearing Noise Area**。初始 8×6 范围覆盖一名已有歌者，作为有信息可听的测试区域；请结合岔路布局调整位置和大小。不移动 NPC 或其他地图对象。

| 对象 / 组件 | 参数与用途 |
| --- | --- |
| Hearing Noise Area / BoxCollider2D | Is Trigger 必须开启；Edit Collider 或 Size、Offset 控制区域范围 |
| Hearing Noise Area / HearingNoiseArea | Overload Seconds 默认 8；Clip 留空，后续填写可循环的噪声音频 |
| Player / HearingNoiseLoad | Recovery Seconds 默认 6；Warning Threshold 默认 0.75；Senses、Health 已引用本玩家 |
| Player / HearingNoisePresenter | Max Volume 默认 0.35；Radius 默认 0.82；Color 红色；Line Material 使用 OpeningLine |
| Player / HearingPresenter | Noise Load 已引用负荷组件；Minimum Noise Gain 默认 0.3 |

可以直接复制整个 Hearing Noise Area 并修改范围、时长和 Clip，不需要玩家逐个引用区域，也不需要新 Layer。选中区域时 Scene 视图显示红色范围；运行时没有实体可见图片，不要将玩家的 Noise Arc 加入 WorldVisualGroup。

菜单 **Perception → 接入区域听觉陷阱** 可在缺失时补齐组件；重复运行不重复创建区域，不覆盖已有区域参数。菜单支持 Undo，需自行保存场景。当前只面向一个活动玩家的主场景。

## 实现职责与生命周期

- `World/HearingNoiseArea`：范围、积累速度、音频配置与活动区域注册；OnEnable/OnDisable 成对注册，不知道玩家感官状态。
- `Player/HearingNoiseLoad`：Update 查询活动区域与缓存玩家实体碰撞体的实际重叠，避免传送、禁用区域或多碰撞体产生陈旧 Trigger 计数；计算负荷并请求伤害。订阅 Health.Revived 清零，不直接控制重生。
- `Player/HearingNoisePresenter`：LateUpdate 读取负荷，以固定 16 个缓存短弧与一个循环 AudioSource 呈现；感官关闭事件立即停音频。区域噪声没有唯一方向，故独立表现，不向点声源 SoundField 注入虚假的中心方向。
- `HearingPresenter`：仅增加接收音频的负荷衰减；不修改原声事件、方向或音频播放进度。
- `Health`：新增 Revived 通知，供负荷在真正重生时复位；未改变伤害保护、死亡与 PlayerRespawn 流程。

区域位置、Clip 或组件启用状态可以独立调整；首版没有逐帧全场景查找与逐帧创建声音/线条对象。

## 验证

`Perception.EditorTests.HearingNoiseChecks.RunBatch` 仅在隔离工程运行，检查重叠取强、快速切换、离开和关闭后的恢复、区域禁用、无视觉与残留声纹、音量上限、触觉关闭时死亡、实际重生清零。

2026-10-06：Unity 2022.3.62f3 隔离工程脚本编译通过；噪声集成检查输出 HEARING_NOISE_PASS，既有听觉及触觉回归分别输出 HEARING_PASS、TOUCH_PASS。测试音频使用临时生成的静音 Clip 检查播放状态和增益上限，不代表实际听感通过。尚未验证目标平台构建和最终声纹观感。

手动体验：调整区域覆盖岔路和有用的 NPC → 开启听觉观察红弧积累 → 临界前按 2，观察余量缓慢消退 → 重新开启验证继承余量 → 持续聆听至死亡，确认回到当前重生点且负荷清零。填入 Clip 后，用耳机确认歌声仍可辨认，调节 Max Volume 与 Minimum Noise Gain。自动测试不能替代实际听感、视觉观感及目标平台构建验收。
