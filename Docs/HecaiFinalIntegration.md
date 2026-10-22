# HECAI-FINAL 接入（2026-10-22）

用户决定：整体采用 0aa5b09；K全部怪物规则保留当前本地；L仅四感官教学、6秒超时与已核实的防卡顿/背景跟随修复保留本地。其余剧情、地图、CG、字体、音频、疾跑、手机和结局采用新版。未执行远程推送。

## 实现选择

- ContactAttack 使用本地视觉碰撞对管理，新增源分支 _damageSource 仅用于雪鸮/陷阱文案；不把文案需求变成攻击条件。
- DarknessWatcher 保留本地两个致死入口，仅给伤害增加 StoneAngel 来源，供新版死亡演出读取。
- VisionSensor/VisionLink 采用本地代码，主场景 View Camera 保留原 Main Camera；Watcher Prefab保留Requires Vision=true，八个固定陷阱false；巡逻Prefab继承原配置。
- OpeningPrelude 从新版合入本地四感官独立教学状态、八条提示和6秒上限；LateUpdate 遵守原字幕队列/暂停门控，读档已有能力跳过；保留新版手机按住屏幕及音频规则。
- ScreenTextPresenter 保留新版整句/独立淡入两种表现，从 BeginMessage 记录真实时间；Update 每帧最多推进0.1秒，避免加载帧吞掉整句停留。不开启另一套字幕管理器。
- OpeningSuspendedDiamond 保留本地 beginCameraRendering 订阅/退订，在最终镜头位置上同步背景四角和菱形UV，不重复推进开场模拟。
- EndingEntrance采用新版显式PlayerRespawn引用，解决本地把管理器误认为挂在Player的问题。新版精神力最终选择、两类实际结局与场景入口位置均接受。

## 场景与资源

三个场景以源分支为基础，仅补回K/L字段；保留源分支的章节、手机、CG及音频接线。碰撞墙/隐蔽出口和剧情存档标记使用新版。旧返回落点ID及旧抵达次数记录不属于新版记录体系，旧主项目和源文件备份可恢复；不覆盖或清理玩家存档，不伪造完整迁移。

现有 LevelProjectileActivation 与用户刚完成的弹幕优化相同，无需重建组件。所有源资产和meta一起接入；缓存、日志、隔离验证工程不入Git。

## 验证入口

- HecaiFinalIntegrationChecks.RunBatch：隔离编辑器实际加载三个场景，检查丢失脚本、存档ID、主摄像机、怪物例外、八条教学、结局入口、手机、CG，以及整句/逐字/淡入模式的卡顿计时。
- WatcherChecks.RunBatch：隔离真实Play检查视口、普通/巡逻碰撞许可、重叠保护、陷阱和石天使两种致死条件。
- OpeningPreludeChecks.RunHintsBatch：隔离Play检查四感官开关、暂停/字幕、6秒超时。
- LevelProjectileActivationChecks.RunBatch：原场景弹幕主检查点/返回例外与第五关双板回归。
- BlindBackgroundChecks.RunBatch：真实URP渲染背景跟随边缘回归。

2026-10-22：隔离工程使用 Unity 2022.3.62f3 完成导入和脚本编译。三个实际场景与字幕计时检查通过；怪物、四感官教学、关卡弹幕、疾跑/手机输入、真实 URP 背景渲染五组回归均以退出码 0 完成。报告保存在主工程 Logs/HecaiFinalIntegration-20261022-184726。场景检查确认第二关八个固定陷阱及原门洞 Blocker 保留无视觉实体攻击，其余对应怪物采用本地视觉规则。

测试夹具曾修正遗漏门洞 Blocker 的数量预期，以及缺少 Canvas 导致 TMP 无字符的问题；修正后重新执行通过，没有为通过测试修改对应玩法。未进行完整人工通关、手机真机试玩或发布平台构建。主工程安装后应打开 Unity 等待资源导入，并从标题新游戏抽查开场与关卡流程。

## 配置表

DesignerConfig目录和Excel是源分支快照，不能直接覆盖K/L本地例外。策划使用前先从当前工程导出新的配置表；工具会校验CurrentValue，过期值应拒绝应用。

## 安装核对

主工程源文件已与通过验证的隔离工程核对一致；接入前 3105 项源文件清单与备份保存在 Logs/HecaiFinalIntegration-20261022-184726/Before。补齐源分支缺失的 FirstLightComic 目录及 ScopedMainCgMusicChecks.cs 的 meta，沿用本次 Unity 导入生成的 GUID。未提交或推送 Git。
