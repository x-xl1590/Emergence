> 2026-10-22 主工程已按用户选择接入HECAI-FINAL，但怪物与教学/计时例外以 [当前架构](CurrentArchitecture.md) 和 [接入说明](HecaiFinalIntegration.md) 为准。下文源分支历史验证不等于本次验收；CurrentArchitecture已整理，旧损坏说明仅指源快照。

# 策划配置表：数值、字幕、音效、音乐、坐标

返回 [README](../README.md)。本工具把**现有 Unity 序列化字段**汇总成表格，策划修改 `NewValue` 后导回原场景、Prefab 与 ScriptableObject。游戏仍从原资产读取，不增加运行时 Excel 依赖，不在启动时覆盖另一份配置，不改变既有类的职责。

## 1. 交付入口

- [可编辑 Excel 总表](../outputs/designer-handoff-20261022/Game-Designer-Config.xlsx)：分类筛选、黄色修改列、原值与定位信息。
- [CSV 配置总表](../DesignerConfig/game-config.csv)：与成品 Excel 相同的 15 列协议和有效值，可用 Excel/WPS 打开；包含中文 BOM 与标准 CSV 引号/多行转义。
- [Unity 原始导出](../DesignerConfig/game-config-unity.csv)：保留编辑器原始分类、数值和文本，用于独立核对。
- [场景与脚本索引](Project-Source-Index.md)：对象路径、local fileID、自有组件和源码。
- [预制体覆盖记录](../DesignerConfig/prefab-overrides.json)：静态快照中的场景实例覆盖，不与源 Prefab 默认值混为一条。
- `DesignerConfig/source-text-review.json`：源码字符串审查清单，帮助程序识别尚未序列化或被代码指定的文本；不是可直接导入的字段表。

最终总表使用 **Unity 2022.3.62f3 实际导出**，覆盖三个启用构建场景、全部自有 Prefab 和 `Perception` ScriptableObject，合计 **112 个资源、16,379 个可编辑配置叶子**，包含 **770 条用完整 GlobalObjectId 定位的多实例参数**。纹理/字体像素、Tilemap 每格内容、程序生成的临时演出对象与结构接线不作为可编辑配置叶子。

另保留前期离线静态快照 `game-config-static.csv`：27 个资源、18,852 个直接序列化叶子，含需程序管理的只读标识及历史字段；它用于源码/序列化审查，**日常导入使用上面的最终总表**。两份表计数不同来自导出范围与可编辑资格不同，不能把静态行数减去最终行数解释成丢失参数。926 个 Prefab 覆盖记录是补充审查来源。

| 分类 | 初始记录数 | 主要内容 |
|---|---:|---|
| 数值与规则 | 1,322 | 移动、生命、伤害、计时、阈值、启停条件、枚举 |
| 字幕与文本 | 160 | 对白、旁白、提示、结局正文和原有路由字符串 |
| 音效 | 3,059 | 音效条目、音量/循环/节流/优先级、音源与反馈参数 |
| 音乐 | 265 | 音乐库、音量、淡变、曲目相关配置 |
| 坐标与尺寸 | 11,573 | Transform / RectTransform、区域边界、方向、偏移、尺寸 |

**模板值与实例值的区别**：每行绑定具体资源/组件。源 Prefab 的值不代表场景实例最终值；总表已读取实例有效属性，同源多实例有完整 `global:` 标识可区分。工程继续修改后，应再次“导出 Unity 当前配置 CSV”。无持久身份的程序生成对象会明确告警跳过，它们应通过持有者组件的配置控制。导入始终读取当前 Unity 值做原值比较。

## 2. 策划实际操作

1. 在 Unity **非 Play Mode** 保存当前场景、Prefab 和资产修改，等待编译完成。
2. 打开菜单 **Perception → 配置 → 游戏配置表（CSV 或 Excel）**。需要刷新配置时，先点 **导出 Unity 当前配置 CSV**。日常协作以最近一次导出为基准；不要长期拿旧快照覆盖新工程。
3. Excel/WPS 打开配置表。按 `Component`、`ObjectPath` 或 `AssetPath` 筛选，只修改黄色 **`NewValue`**。`CurrentValue` 保留导出原值。改完另存 `.xlsx`，也可以用 UTF-8 CSV；CSV 需保留全部 15 列。
4. 在工具中 **选择 CSV / XLSX**，点 **重新读取并校验**。窗口列出修改目标、旧值/新值、错误与提示。表格没有修改时显示 0 项，不会为了往返导入重存全部场景。
5. 查看对象和差异后点 **应用修改并保存**。任何一个待修改行校验失败，会阻止整个批次写入。
6. 在相关场景进行最小试玩。改速度就测移动/碰撞，改字幕就触发对应对白，换音频就测听觉/音量/暂停门控，改区域/坐标就测触发与检查点。
7. 提交变更后的原场景/Prefab/SO、表格和对应 `.meta`。多人同时改同一份大场景前先约定负责人。

表格在预览之后被修改，会要求重新预览。Unity 对象在预览之后被修改，应用时也会重新比较原值和约束；先解决冲突，再做下一次导入。

## 3. 15 列协议

| 列 | 含义 | 策划是否修改 |
|---|---|---|
| `Category` | 分类；只为导航，不决定导入类型 | 通常不改 |
| `Label` | 参数可读名称 | 通常不改 |
| `NewValue` | 期望写入的新值 | **修改这一列** |
| `CurrentValue` | 导出时的基准值，应用时防止过期覆盖 | 保持原样 |
| `Unit` | 单位或空间说明 | 参考 |
| `Hint` | 原 Tooltip、音频路径、操作说明、只读提示 | 参考 |
| `AssetPath` | 原场景/Prefab/SO 路径，工程根下 `Assets/...` | 不改 |
| `ObjectId` | 目标**组件**的 local fileID 或完整 `global:GlobalObjectId_V1-...`，非对象名称 | 不改，始终按文本存储 |
| `ObjectPath` | 人工定位的层级路径 | 参考，不作为主键 |
| `Component` | 原组件类型 | 不改 |
| `Property` | 原 SerializedProperty 路径 | 不改，不增删数组索引 |
| `Type` | Float / Integer / Boolean / String / Enum / ObjectReference | 不改，由 Unity 实际属性再核验 |
| `Min`、`Max` | 导出约束提示 | 不改；实际属性上的 Min/Range 仍会检查 |
| `Source` | 源码或 Unity 内置组件来源 | 参考 |

唯一键是 **`AssetPath + ObjectId + Property`**。`ObjectId` 可超过 Excel 15 位数字精度，必须作为文本保留全部字符；科学计数或被截断的 ID 不可用。`global:` 中包含场景 GUID、源对象和实例身份，工具只在当前 `AssetPath` 对象索引内匹配，不允许跨资源重定向。表格可以筛选排序，不能改名、合并或改变列结构。

`NewValue == CurrentValue` 的行不作为修改；数值格式变化会经过类型归一化后比较，不应把 `1` 与 `1.0` 当成不同的游戏参数。字符串比较保留真实空格、标点与换行，空字符串是合法的文案修改，不等于“忽略该行”。

## 4. 常用配置怎么找

| 需求 | 筛选目标 | 参数/实际入口 | 注意事项 |
|---|---|---|---|
| 玩家基础速度 | `GameScenes` / `Player` / `ActorMotor2D` | `_moveSpeed`，本场景当前 1.5 | 世界单位/秒；源码默认 4，不是此场景值 |
| 玩家疾跑 | `PlayerController` | `_sprintMultiplier`，当前 1.6 | 仅本次玩家移动命令；不是全局 TimeScale |
| 玩家生命 | `Health` | `_maxHealth`，当前 3 | 满血初始化/复活读取；存档不保存当前血量 |
| 世界弹丸伤害 | `AmbientProjectile` | `_damage` | 模板与实例要分清；怪物接触危险是另一条通路 |
| 受伤保护 | `TouchDamageReceiver` | `_hitProtection`，源码默认 0.5 秒 | 只处理实际触觉弹幕受击许可 |
| 重生延时/保护 | `PlayerRespawn` | 该组件相关数值 | 与受伤保护、结局重试分开 |
| 怪物速度/感知 | `ActorMotor2D` / `EnemyBrain` / `VisionSensor` | 原实例字段 | 不要误改 Player 或另一关怪物模板 |
| 听觉危险 | `HearingNoiseArea` / `HearingNoiseLoad` | 积累/恢复时间和区域 | 重叠区取最强；关听觉不瞬间清空 |
| 蓄力时长 | `DualPlateCharge` | 充能/回退等字段 | 双板/区域/触觉资格仍是原逻辑 |
| 第一关CG字幕/时间 | `Level01CgTimeline` | `_shots.Array.data[i]._subtitle` / `_duration` 等 | 同时可用“Perception/第一关 CG 编辑器”；列表仍是唯一权威数据 |
| NPC 对白 | `SingingNpc` / `DialogueTrigger` / 章节剧情组件 | DialogueLine 内 `_text` | 说话人、顺序和完成规则不靠改文本替代 |
| 死亡提示 | `RespawnHint` | `_deathText` | 读当前检查点文案；留空走默认回退 |
| 音效/音乐素材 | `SfxLibrary` / `MusicLibrary` | `_cues.Array.data[i]._clip` | 稳定 `_id` 不改，避免玩法路由断开 |
| 音频增益/截取/循环 | 同一 cue 条目 | `_volume` / `_startSeconds` / `_endSeconds` / `_loop` | 仍受用户滑条、听觉、章节静音与暂停规则制约 |
| 角色/NPC/检查点位置 | 目标对象 Transform | `m_LocalPosition.x/y/z` | 本地空间；不是直接写世界坐标 |
| 摄像机/演出偏移 | 原镜头/章节组件 | 原 Vector/Rect 字段 | 不是整个场景坐标系重置 |
| UI位置和尺寸 | 原 RectTransform | `m_AnchoredPosition` / `m_SizeDelta` / 锚点 / Pivot | CanvasScaler与父级锚点会共同影响最终像素 |

### 文本

支持逗号、双引号、中文和真实换行。XLSX 使用普通文本单元格；可编辑参数格里的公式或错误值会被拒绝，避免把缓存计算结果当作已确认配置。需要以等号开头的文案，应明确存为 Excel 文本，不使用计算公式。

旁白/诗句的引号处理由 `NarrativeQuotation` 决定，NPC 正文、内心括号与漫画内字有不同规则。不要在表里盲目为全部文本添加同一对引号。CG画面内已经烘焙的文字属于图片素材，不是可替换的字符串字段。

### 音效与音乐

引用格式：`asset:<32位资源GUID>:<local fileID>`；清空素材使用 `null`。资源需先导入 Unity，工具再按精确 GUID/fileID 加载并验证是 **AudioClip**。只填写硬盘路径或歌曲文件名不会自动导入资源，也不能把 Sprite/Prefab 当音频引用。

当前工具不开放普通场景对象引用、按钮 UnityEvent 接线或系统引用重绑。音频库 `_id` 等稳定标识由程序维护；换素材改 `_clip`，不要改一个已经被玩法调用的编号来“重命名音效”。

### 坐标轴与尺寸

- `m_LocalPosition.x/y/z`：父 Transform 空间中的位置。2D 玩法通常走 XY，Z/SortingLayer可能影响画面前后，不能随意全部清零。
- `m_LocalScale`：相对父级缩放；改变父级会同时改变子级的世界尺寸和碰撞表现。
- `m_LocalEulerAnglesHint.x/y/z`：表中用于展示本地旋转角的入口。工具会走实际 `Transform.localEulerAngles`，不能只写 Inspector 提示缓存而留下原四元数。
- `m_AnchoredPosition` / `m_SizeDelta` / Anchor / Pivot：RectTransform 布局参数，受父尺寸与 Canvas 缩放影响。
- 各组件的 Vector2 / Vector3 / Vector4 / Color 按轴拆成叶子。Rect、区域、归一化面板坐标等以具体属性/Tooltip为准，不能把所有数字都理解为世界单位。
- 改 Transform 不等于生成新瓦片/变更 Tilemap 单格内容；要改通路需同时考虑美术与合并碰撞。改检查点布局也要复核落点和出口，避免落地后立即再次触发。

## 5. 校验、保存与恢复

工具只在编辑器编译，文件位于 [Assets/Editor/DesignerConfig](../Assets/Editor/DesignerConfig)。不需要新插件或修改游戏运行时程序集。

```mermaid
flowchart TD
  Read["读取CSV或XLSX匹配表头的工作表"] --> Diff["只选NewValue与CurrentValue不同的行"]
  Diff --> Validate["路径 / fileID / 字段 / 类型 / 原值 / 范围 / 引用校验"]
  Validate --> HasError{"存在错误？"}
  HasError -->|是| Stop["报告具体行与目标，不写入"]
  HasError -->|否| Preview["显示字段级差异"]
  Preview --> Recheck["点击应用：核对文件指纹并重验Unity原值"]
  Recheck --> Backup["备份本批次涉及的原资源"]
  Backup --> Apply["Undo记录 + SerializedObject修改原字段"]
  Apply --> Save["保存原场景 / Prefab / SO"]
  Save --> Test["相关场景试玩与提交"]
```

检查包括：禁止 Play/编译/未保存场景或目标脏状态；只允许指定 `Assets` 资源类型；唯一目标与字段存在；防止改 `m_Script`、存档 ID 和结构引用；类型匹配、有限数/整数边界、合法枚举/位掩码、真实 Min/Range 与表格额外范围；原值是否已过期；重复配置键；音频 GUID/对象类型。

应用前原文件按工程相对路径备份到：

```text
DesignerConfig/Backups/<UTC时间戳>/Assets/...
DesignerConfig/Backups/<UTC时间戳>/manifest.json
```

备份是跨场景/Prefab恢复的依据。当前仍加载的对象还会注册 Unity Undo，但工具为读取而打开后再卸载的场景/Prefab，不能承诺继续保留可操作的内存 Undo。需要跨资源恢复时，以备份文件和Git提交为准。

如果写入或保存阶段抛异常，工具会尝试恢复本批次磁盘原文件并重新载入原场景设置；恢复失败会报告具体原因和备份路径。不要在看到错误后继续拿一个已过期表格反复点应用。先关闭或放弃待恢复资源的编辑状态，再按备份恢复并核对 Git diff。

## 6. 程序维护与自动化入口

| 文件 | 职责 |
|---|---|
| `DesignerConfigWindow.cs` | 菜单、文件选择、指纹、预览、操作状态与批处理入口 |
| `DesignerConfigTable.cs` | 15列协议、CSV状态机、标准XLSX ZIP/XML读取与约束 |
| `DesignerConfigBackend.cs` | 目标定位、序列化属性适配、约束、导出、应用事务和备份 |
| `Tools/Documentation/build_project_index.py` | 离线只读提取源脚本/资源配置与预制体覆盖记录 |
| `Tools/Documentation/finalize_config_data.py` | 将 Unity 原始导出按五分类整理；不推断或替换有效值 |
| `Tools/Documentation/build_designer_workbook.mjs` | 从提取数据生成分类工作簿；使用作者环境的Artifact依赖 |
| `Tools/Documentation/repair_xlsx_carriage_returns.py` | 修正表格导出引擎对 CR 换行的归一化，保留原对白字符 |
| `Tools/Documentation/Test-DesignerConfigCodec.ps1` | 无需启动Unity的协议/恶意和损坏输入边界测试 |

批处理使用 Unity `-executeMethod`：

```text
Perception.Configuration.EditorTools.DesignerConfigWindow.BatchExport
环境变量 PERCEPTION_CONFIG_EXPORT_PATH = 期望输出CSV的绝对路径

Perception.Configuration.EditorTools.DesignerConfigWindow.BatchValidate
环境变量 PERCEPTION_CONFIG_IMPORT_PATH = 待校验CSV/XLSX的绝对路径
```

`BatchExport` 只读配置并输出 CSV；`BatchValidate` 只校验待修改项，不构建游戏、不自动应用。正式编辑器导出会读取三个启用场景、全部自有Prefab和自有ScriptableObject。遇到不可唯一定位的继承对象时会告警；不得为了让表看似完整而用对象名匹配。

## 7. 当前限制与验证证据

- 本次不会把所有代码字面量自动改成可配置字段。序列化字段可解耦给策划；固定算法、运行时构造文案、数组结构和对象接线仍需程序维护。
- 静态源码字符串清单包含默认值/错误提示/固定文字，须逐条判断，不能全部当剧情文本导回。
- 表格预览不能代替实际玩法；例如合法速度仍可能让碰撞/追逐节奏不合适，合法坐标仍可能落在墙里。
- 旧工程自身合并冲突和历史失配检查在 README 记录，不由配置导入工具自动修复。

具体编译、协议测试与 Unity 验证结果见 [DesignerConfigValidation](../Tools/Documentation/DesignerConfigValidation.md)。未在结果中列明执行的场景应用/Undo/通关/目标平台构建，不宣称已通过。
