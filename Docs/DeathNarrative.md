# 死亡黑场与初见石天使

最新文案按用户原文，替代之前即时「啊，好疼」提示。

弹幕击杀，黑场：

> 小心躲避那些雨滴，它会浇透你的心神

初见石天使，普通屏幕字幕：

> 咦～好恶心，这多眼的怪物是什么东西！得快点找到密码逃出去！

石天使击杀，黑场，保留四行：

> “绝不哀悼，直至造就人性  
> 孕育鸟兽花朵  
> 令万物卑微的黑暗  
> 以沉默告知最后一束光的出现”

Health.DamageSource在Other=0、Projectile=1之后追加StoneAngel=2。DarknessWatcher的视距和无视觉接触两条致死路径都显式上报StoneAngel，不以检查点位置推断死因，不更改致死条件、活动范围、伤害或动画。

DeathTextRelay复用原普通字幕，并引用独立的死亡黑场CanvasGroup/ScreenTextPresenter；黑场样式克隆原检查点Canvas，不改原检查点组件。两类指定死亡暂停世界/环境音，0.25秒盖黑后按18字/秒、换行间隔0.6秒打字，完成后停留3秒。原PlayerRespawn等待BlocksRespawn释放，在全黑时完成原重生定位和满血，再0.35秒渐隐归还时间/音频。无继续按钮、无需额外操作。禁用或取消组件会清除黑幕和暂停，避免卡住。普通死法继续使用当前RespawnHint；主动重试不播放死亡文本。

StoneAngelEncounterHint显式引用两只现有DarknessWatcher及主角VisionSensor，在开启视觉、实际视距内且墙体无遮挡时触发；等待原字幕队列空闲，不打断其他剧情。不暂停游戏。两只共用一次性存档ID `first-stone-angel-20261018`，复用DialogueTrigger完成状态及原GameSaveController。BoxCollider2D保持禁用，只作为兼容原存档的一次性状态。

后续用户已恢复非致死首次雨伤提示，现用原半身立绘及「（好烫！这雨为什么是热的？）」。2026-10-18试玩修正为先红闪/短音、约0.5秒后对白；保留原SaveIdentity和一次性记录。独立于本文死亡链路，见[首次雨伤](FirstRainHit.md)。

隔离实际Play检查覆盖真实弹幕死亡、两条石天使击杀路径、黑场渲染/完整文字/等待重生、初见与存档、普通死亡和主动重试，以及黑场中禁用的清理。预览和检查记录位于工作目录 `output/DeathNarrative_20261018`。
