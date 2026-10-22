# 配置工具独立验证说明

验证日期：2026-10-22。范围为 `Assets/Editor/DesignerConfig` 新增的 CSV/XLSX 编辑器工具。独立检查代码位于 `Tools/Documentation`，不会进入 Unity 程序集；真实 Unity 夹具位于 `Assets/Editor/DesignerConfig/Tests`，仅在 batchmode 显式执行。前者产物写系统临时目录，后者只创建随机命名 `Assets/__DesignerConfigVerification_<unique>`，验证其绝对路径位于本工程 Assets 后再清理。本轮临时 Assets 已全部清理，不改原游戏场景、Prefab 或正式存档，不构建 Windows/APK。

## 已实际执行的检查

在工程根目录 PowerShell 运行：

```powershell
& './Tools/Documentation/Test-DesignerConfigCodec.ps1'
& './Tools/Documentation/Test-DesignerConfigSemantics.ps1'
& './Tools/Documentation/Test-DesignerConfigCompile.ps1'
```

| 检查 | 真实结果 | 证明范围 |
| --- | --- | --- |
| Codec 隔离检查 | **21 项通过，退出码 0** | 真正调用当前 `DesignerConfigTable.cs`，读写生成的 CSV/XLSX |
| 后端纯托管语义检查 | **24 项通过，退出码 0** | 真正反射调用当前 Backend 的枚举、字段类型、attribute 与完整 GlobalObjectId 格式校验 |
| Unity 引用程序集独立编译 | **3 个 Editor 源文件通过，退出码 0** | 使用本机 Unity 2022.3.62f3 自带 Roslyn 与对应 Unity 引用，不启动 Editor |
| 真实 Unity 全工程编译及隔离集成 | **11 项通过，Unity 退出码 0** | 真实创建 SO/空场景/WAV，执行 Apply、保存、Undo、重载、异常中途回滚和清理 |
| 最终成品 XLSX 与 CSV 对照 | **16,379 行、16,379 唯一 Key、0 差异** | 真实 `ReadWorkbook` 读取最终 8-sheet XLSX，逐字段比对规范 CSV；数值按 Float32 精度归一 |

独立编译只能证明这三个文件对 Unity API 的编译兼容，不能代替全工程编译。真实 Unity 曾发现 `Perception.Editor` 新命名空间遮蔽旧 `: Editor` 基类，工具已改为 `Perception.Configuration.EditorTools`；最终全工程编译、权威导出和本轮隔离集成都通过。独立 csc 的一次真实主机调用曾把 UnityEngine 目录内的额外非 UnityEngine DLL 混入，造成 UnityEditor API 双引用；这是检查脚本的引用集合问题，已将筛选改成 `UnityEngine*.dll`，最终在真实主机重跑独立编译、21 项 Codec、24 项语义检查均退出码 0。

### 21 项文件协议检查

1. 中文、引号、逗号、CRLF、多行、18 位 ObjectId 的逐单元格无修改往返；`NewValue==CurrentValue` 不变成伪修改。
2. CSV 没有末尾换行，且存在空字段/结尾空列时不丢列。
3. CSV 空白记录不制造配置行。
4. UTF-8 BOM 与严格 15 列表头可正确读取。
5. 拒绝未闭合引号。
6. 拒绝字段中间出现非转义引号。
7. 拒绝闭合引号后的垃圾字符。
8. 拒绝数据缺列。
9. 拒绝调换表头顺序。
10. XLSX 通过 workbook relationships 寻找多张工作表，跳过说明页；支持绝对/相对 package part 路径和中文 inlineStr。
11. 读取 sharedStrings 富文本多个 run，保留中文多行。
12. SpreadsheetML `_xHHHH_` 只解码一次；`_x005F_x000D_` 保留字面量 `_x000D_`，并支持代理对 emoji。
13. XLSX inlineStr 中的 18 位 ObjectId 精确保留。
14. 标准 `t=str` 单元格中的 18 位 ObjectId 精确保留，兼容成品 Artifact 导出。
15. 拒绝 18 位数值单元格的 ObjectId，防止已经发生的 Excel 精度损失被当成稳定身份。
16. 拒绝配置列公式。
17. 拒绝 XLSX 错误单元格。
18. 拒绝 sharedStrings 越界引用。
19. 没有任何协议表头的 workbook 必须报错。
20. 缺失 workbook relationships 必须报错。
21. XML DTD 必须拒绝。

这些夹具直接测试文件解析，不依赖 Excel 是否安装，也不加载用户工作簿。`ObjectId` 的科学计数法还会被 Backend 的 `long/ulong.TryParse` 拒绝；Codec 对数值 ID 的早期检查不是最后一道身份校验。

### 24 项字段语义检查

1. Flags 接受 `1|2=3`，不误用枚举列表序号。
2. Flags 拒绝未定义位 16。
3. Flags 拒绝带未定义位的负数 -1。
4. 非 Flags 枚举拒绝未声明的数值空洞。
5. 枚举数组 `Array.data[0]` 按真实元素类型校验。
6. AudioClip 数组元素解析为 `AudioClip`，不是整个 `AudioClip[]`。
7. 继承基类中的 private 字段可定位。
8. 命名 Flags 组合 `Vision, Smell` 解析为 9。
9. Min 从真实 `MinAttribute` 读取。
10. Range 从真实 `RangeAttribute` 读取。
11. 同时存在 Min/Range 时取交集。
12. 接受完整 signed long 正 ID。
13. 接受完整 signed long 负 ID。
14. 接受完整 unsigned long 最大 ID。
15. 拒绝本地 ID 0。
16. 拒绝科学计数法 ObjectId。
17. 完整 GlobalObjectId 的 target/prefab ID 支持 ulong 最大值。
18. 拒绝错版本 GlobalObjectId。
19. 拒绝非法 identifierType。
20. 拒绝与 AssetPath 不符的 GUID。
21. 拒绝非十六进制 GUID。
22. 拒绝额外 GlobalObjectId 片段。
23. 拒绝 target ID 0。
24. 拒绝超出 ulong 范围。

这些纯检查不实例化 Unity 对象，只使用普通字段声明与 Unity 属性类。`SerializedObject`、Undo 与保存另由下面的真实 Unity 夹具覆盖；Prefab overrides 及正式游戏 Play Mode 不在本轮执行范围。

## 真实 Unity 隔离集成：11 项通过

最终证据：[DesignerConfigIntegrationResult.json](DesignerConfigIntegrationResult.json)，日志 [DesignerConfig-Integration-20261022-final2.log](../../Logs/DesignerConfig-Integration-20261022-final2.log)。末尾为 `CONFIG_INTEGRATION_RESULT passed=True checks=11` 与 `Exiting batchmode successfully now!`，进程退出码 0。测试初期修正了默认 Untitled 场景不能 Additive、新场景回收资产句柄、脚本建物体须显式 MarkSceneDirty 三个夹具搭建条件；这些早期运行没有修改正式资源，也不计为功能通过。

1. 无修改 Apply 为零，目标文件字节不变。
2. 表中删去 Min 也不能放宽真实 attribute；合法行加非法行的混合批次没有任何落盘。
3. 重复 Key 整批拒绝，两个目标文件字节不变。
4. CurrentValue 过期拒绝。
5. 已明确标脏的临时场景阻止导入，未保存或覆盖原场景。
6. 第二目标只读时，第一目标也未落盘。
7. **第一资产已保存**后，通过仅 internal 的可选保存回调在第二资产前抛 I/O 异常；备份恢复两文件，字节与原始快照一致，重载值正确。正常窗口和批处理不传该回调。
8. float/bool/中文 CRLF 多行/命名 Flags/枚举数组/向量单轴/AudioClip 引用共 7 项实际保存；备份是写入前原字节。
9. 对仍加载 ScriptableObject 执行真实 Undo，恢复原配置。
10. 卸载并强制 Import 后重新加载，配置、另一向量轴和音频引用正确。
11. AudioClip 资产引用可明确写回 null。

随机临时资产目录已清理。仅验证用的备份及其 manifest 按报告保留；没有把测试对象接入正式关卡。SO 的成功不能扩大表述为所有 Prefab、场景对象和游戏玩法均已手工验证。

## 最终 XLSX 实际读入对照

```powershell
& './Tools/Documentation/Test-DesignerConfigCodec.ps1' `
  -Workbook './outputs/designer-handoff-20261022/Game-Designer-Config.xlsx' `
  -Csv './DesignerConfig/game-config.csv'
```

实际输出：`source=16379 workbook=16379 unique=16379 mismatches=0 normalizedNumericCells=18056 longIdRows=3184 emptyStringRows=53 multilineStringRows=14`。比对同时检查每个 Key 存在、15 列字段、NewValue/CurrentValue 初始语义相等，ObjectId/字符串要求精确保留。数值序列化格式差异按实际 Float32 存储精度归一，未把文本换行差异当作数值误差。

先前成品的两条狐狸剧情末尾 `CR+CR` 被 Artifact 转成 `LF+LF`，四个 C/D 格已在成品 XML 用 `&#13;` 保真修正。最终实际 `ReadWorkbook` 重跑后 0 差异，53 条空字符串与 14 条多行字符串均保留。

## 审查中已修复的具体问题

- 嵌套 AudioCue 的 `_id` 原本会被当作文案开放，已按最终字段名排除稳定 ID/GUID，避免破坏其它地方的音频编号引用。
- 同一个 local fileID 的有符号/无符号别名可能形成不同文本 Key，已增加解析后的真实对象＋属性重复检查。
- 路径大小写/别名可能在 Windows 上重复指向同一资产，已要求 AssetDatabase 返回的规范路径与输入精确相等。
- 欧拉提示 `m_LocalEulerAnglesHint` 只是 Inspector 缓存，已同时写回 Transform 真正旋转。
- 原生 `.asset` 保存 API 没有 bool 返回值，已补写权限/只读预检与保存后 dirty 标记检查，使失败进入备份回滚。
- 成功后临时打开的场景/Prefab 会卸载，不能笼统承诺 Ctrl+Z。窗口已明确：仍加载的场景对象保留 Undo；跨场景/Prefab 以磁盘备份恢复。
- 应用前源表 SHA256 改变时，重新读表/校验并要求重新查看预览，不直接提交新的未预览内容；Backend 应用时也重新核对 Unity 原值。
- XLSX 控制字符转义原先未解码，已补标准一次性解码及对应回归夹具。

## 集成边界与后续验证契约

下表是维护后的完整验证契约。其中 SO 的无修改往返、字段写回、单轴、音频/null、Min、重复、过期、脏场景、只读、故障回滚、备份和 Undo 已由上述 11 项覆盖。**Prefab Stage/Prefab overrides、Transform 欧拉旋转、窗口预览后外部改表以及正式游戏 Play Mode 仍只做代码审查，未执行对应人工交互测试**，不因其它项通过而自动视为通过。

| 场景 | 操作 | 预期证据 |
| --- | --- | --- |
| 无修改往返 | Unity 权威导出后直接校验/应用 | 有效修改数为 0；场景/Prefab/asset 字节哈希不变 |
| 真实字段写回 | 修改一个 float、bool、多行字符串与枚举 | 重载文件后 SerializedProperty 与期望一致；没有额外字段变化 |
| 向量轴 | 仅修改 position.x 或 RectTransform sizeDelta.y | 另一轴不变；欧拉角实际 Quaternion 随提示更新 |
| 音频引用 | 由 null→合法 AudioClip，再清为 null | 仅目标音频字段改变；拒绝图片、场景对象及错误 fileID |
| Min/Max 防放宽 | 删除表中 Min，仍把带 Min 的字段改成非法数 | 整批拒绝；不能靠改表格约束绕过真实 attribute |
| 重复/过期 | 相同 Key 重复；有符号/无符号 ID 别名；导出后 Unity 改原值 | 整批拒绝，不按最后一行覆盖，不静默替换新内容 |
| 脏场景保护 | 先把打开场景改脏，再导出/校验/应用 | 拒绝操作，不弹出自动保存、不丢用户修改 |
| Prefab Stage | 打开 Prefab Mode 后导入 | 拒绝，不覆盖当前未保存的 Prefab 编辑内容 |
| 预览后表变化 | 预览后在外部修改 NewValue 再点击应用 | 只更新预览并提示；第一次点击不写目标 |
| 预览后 Unity 变化 | 预览后修改并保存目标，再应用旧表 | 旧值过期报错，保留 Unity 新值 |
| 批次原子性 | 一行合法、一行类型/范围错误 | 任何目标都不落盘，文件哈希全部不变 |
| 磁盘保存失败 | 第二个目标设置只读/权限拒绝 | 预检拒绝；不能第一项已写、第二项失败却显示成功 |
| 运行中 I/O 失败 | 测试接缝模拟保存后异常 | Undo 与磁盘备份恢复全部受影响目标，备份清单可核对 |
| 备份与 Undo | 成功改已加载场景和临时 Prefab | 备份含原文件与 manifest；仅仍加载对象验证 Ctrl+Z；重开资产验证最终内容 |
| 身份/结构保护 | 试改 SaveIdentity、AudioCue._id、数组大小或 UnityEvent | 拒绝，不导出为可改项，不重建 GUID/fileID |

## 文件与运行依赖

- [DesignerConfigCodecChecks.cs](DesignerConfigCodecChecks.cs)：21 项文件协议夹具与最终 XLSX 逐字段对照入口。
- [Test-DesignerConfigCodec.ps1](Test-DesignerConfigCodec.ps1)：使用已安装 .NET SDK 的本地 csc 编译/运行，不需要 NuGet 包。
- [DesignerConfigSemanticChecks.cs](DesignerConfigSemanticChecks.cs)：24 项后端纯托管反射检查。
- [Test-DesignerConfigSemantics.ps1](Test-DesignerConfigSemantics.ps1)：加载 Unity 托管 DLL 执行纯方法，不启动 Editor。
- [Test-DesignerConfigCompile.ps1](Test-DesignerConfigCompile.ps1)：使用 Unity 自带 Roslyn 和 Unity 2022.3 API 引用独立编译所有工具源文件。
- [DesignerConfigIntegrationChecks.cs](../../Assets/Editor/DesignerConfig/Tests/DesignerConfigIntegrationChecks.cs)、[DesignerConfigFixture.cs](../../Assets/Editor/DesignerConfig/Tests/DesignerConfigFixture.cs)：真实 Unity 隔离集成夹具，仅允许 batchmode 执行。

脚本默认发现本地 .NET SDK/引用包；Unity 路径默认指向本机 `2022.3.62f3`，换电脑可用 `-EditorData` 参数传入对应 `Editor/Data`。临时输出保留以便检查，不执行递归清理、不重置项目 Git 状态。
