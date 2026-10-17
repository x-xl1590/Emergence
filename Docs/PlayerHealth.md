# 五点生命与无伤恢复

主场景、独立结局场景和第五关原型场景中的玩家最大生命改为 5，复活恢复 5。通用 Health 默认仍为 1 且默认关闭自动回血，其他用途不会自动改成玩家规则。

玩家序列化开启 _regenerationEnabled，_regenerationDelay=8，_regenerationInterval=2。实际受伤后重新计时；连续 8 秒未受伤回复第一点，之后每 2 秒一点，最多回到 5。被无敌保护挡掉的命中不算实际受伤，不重置计时。死亡不会自动回血或复活。

计时使用 Time.deltaTime，暂停与剧情停止计时；禁用 Health 时重置等待。TryHeal 只增加活着对象的血量，Changed 通知数值变化，不触发复活和受伤事件。原 Damaged、Died、Revived、受伤保护、感官许可和重生流程保持原职责。原来明确设计为即死的敌人/过载规则仍按原伤害入口处理。

PlayerHealthPresenter 复用原玩家表现组件，创建本场景临时 UGUI 五格血条，位于安全区域左上方，不新增功能文字。只剩 1 点血时 LowHealthVignetteGraphic 绘制轻微红色屏幕边缘，中心完全透明。红边默认最大透明度 0.16，只轻缓呼吸，不使用剧烈闪烁；回复到 2 点后淡出。控件不拦截触摸。暂停、剧情、死亡、玩家控制器禁用时隐藏；组件销毁释放画布。

LowHealthVignetteGraphic 仅负责渐变网格，PlayerHealthPresenter 只读生命与游玩状态，Health 只管理数值和恢复。没有额外血量存档或新的死亡状态机。

参数可在玩家 Health 与 PlayerHealthPresenter 的 Inspector 中调整。验证入口 ComicHealthChecks 仅用于隔离工程批处理，不挂正式场景；检查 8 秒边界、再次受伤、暂停、治疗上限、死亡、复活、漫画暂停和多尺寸画面。
