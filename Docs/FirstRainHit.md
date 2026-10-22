# 首次雨滴受伤反馈

2026-10-18 最新试玩修正：先扣血、角色红闪和短促命中音，再等待约 0.5 秒进入原半身立绘对白。文案保持 `（好烫！这雨为什么是热的？）`；不恢复旧「啊，好疼」。这个非致死提示与原弹幕/石天使死亡黑场独立。

## 运行链路

雨组发射器 → AmbientProjectile保留雨滴来源 → TouchDamageReceiver成功扣血 → 原Health.Damaged即时驱动ProjectileHitPresenter红闪 → 原GameplayAudioDirector在同次调用中请求一次RAIN_PLAYER_HIT → FirstRainHitHint等待0.5秒 → 原DialogueFlow暂停并展示原立绘/台词。

FirstRainHitHint只负责提示时序，新增可序列化Feedback Delay=0.5；不在命中当帧申请对话，不把命中前的帧时间算入等待，Time.timeScale为0时不计时。重复命中不重置待播时间。死亡、复活/读档、禁用清掉尚未播放的提示，不提前消费存档。成功打开原会话才MarkCompleted，已有完成记录不重播；旧SaveIdentity `first-rain-hit-20261018` 和原DialogueTrigger保持，区域碰撞继续禁用。

ProjectileHitPresenter复用原0.22秒全屏轻闪，增加原角色SpriteRenderer的短暂红色染色，结束/禁用/复活恢复命中前颜色。只改Renderer.color，不改共享材质、Sprite、位置、尺度、碰撞或显隐；普通关卡仍遵守原视觉开关。主场景原组件1298489834显式引用角色710533905；结局原组件没有新角色引用，保持原表现。

TouchDamageReceiver新增只读LastProjectileWasRain供原事件选择音频，不改变伤害量、无敌挡弹、触觉虚化及事件顺序。GameplayAudioDirector仅将雨滴非致死命中路由到RAIN_PLAYER_HIT，其他弹幕仍用BULLET_HIT；无独立音频管理器、无重叠播放。新短音由原0.38秒命中录音提高8dB生成，峰值约-3dBFS，无削波；局部音量1、声部优先级40，继续使用原SfxManager、音效滑条、听觉和暂停门控。素材位于Assets/Audio/RainHitFeedback20261018；原RAIN_HIT保留未改。

## 场景与资源

GameScenes既有First Rain Hit对象2049432315上的FirstRainHitHint2049432317保留Receiver/Senses/Health/DialogueFlow/NpcDialogueView/完成令牌/半身切片与原文，仅增Feedback Delay。沿用原NpcDialogueView.UseHalfBodyPortrait与退出时布局归还。Player_RainPain.png及Sprite切片、其他剧情和死亡诗均不改。

## 验证

隔离工程使用最新主场景和脚本，真实AmbientProjectile碰撞验证红闪/单次声音在先、约0.5秒后原对白；另外检查一次性存档、重复命中、暂停等待、死亡/复活/禁用取消、听觉/触觉/无敌门控及原色恢复。运行结果和实际GameView截图记录于工作目录output/FirstRainFeedback_20261018/Play；最终结果以result.txt和checks.txt为准。此次不打包。
