#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Configuration.EditorTools
{
    internal sealed class DesignerConfigReport
    {
        internal readonly List<string> Errors = new List<string>();
        internal readonly List<string> Warnings = new List<string>();
        internal readonly List<string> Changes = new List<string>();
        internal int ChangedCount;
        internal bool Applied;
        internal string BackupPath;
    }

    /// <summary>只编辑已序列化的配置叶子；结构引用和稳定身份不属于此导入协议。</summary>
    internal static class DesignerConfigBackend
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly HashSet<string> AudioProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_audioClip", "m_Volume", "m_Pitch", "Loop", "m_PlayOnAwake", "Mute", "Priority", "Pan2D",
            "MinDistance", "MaxDistance", "DopplerLevel", "m_SpatialBlend", "Spatialize", "SpatializePostEffects"
        };
        private static readonly HashSet<string> TransformProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_LocalPosition", "m_LocalScale", "m_LocalEulerAnglesHint", "m_AnchoredPosition", "m_SizeDelta",
            "m_AnchorMin", "m_AnchorMax", "m_Pivot"
        };
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        internal static DesignerConfigReport Validate(IReadOnlyList<DesignerConfigRow> rows)
        {
            var report = new DesignerConfigReport();
            if (!CanOperate(report)) return report;
            try { using (var contexts = new ContextSet()) Inspect(rows, contexts, report); }
            catch (Exception error) { report.Errors.Add("读取目标失败：" + error.Message); }
            return report;
        }

        internal static DesignerConfigReport Apply(IReadOnlyList<DesignerConfigRow> rows, Action<string> beforeSaveForVerification = null)
        {
            var report = new DesignerConfigReport();
            if (!CanOperate(report)) return report;
            SceneSetup[] originalSetup = EditorSceneManager.GetSceneManagerSetup();
            Dictionary<string, string> backups = null;
            int undoGroup = -1;
            try
            {
                using (var contexts = new ContextSet())
                {
                    // 应用当下重新解析对象、原值和约束；预览结果不作为写入授权缓存。
                    List<Change> changes = Inspect(rows, contexts, report);
                    if (report.Errors.Count > 0 || changes.Count == 0) return report;
                    backups = CreateBackups(changes, out string backupPath);
                    report.BackupPath = backupPath;
                    Undo.IncrementCurrentGroup();
                    undoGroup = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("导入游戏配置表");
                    Undo.RegisterCompleteObjectUndo(changes.Select(c => c.Target).Distinct().ToArray(), "导入游戏配置表");
                    foreach (var objectGroup in changes.GroupBy(c => c.Target))
                    {
                        var serialized = new SerializedObject(objectGroup.Key);
                        serialized.Update();
                        foreach (var change in objectGroup)
                        {
                            var slot = PropertySlot.Find(serialized, change.Row.Property);
                            if (slot == null) throw new InvalidOperationException("写入前字段已失效：" + change.Row.Key);
                            slot.Write(change.Value);
                        }
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        // m_LocalEulerAnglesHint 是 Inspector 提示缓存；必须同步真正 Quaternion，才会转动物体。
                        if (objectGroup.Key is Transform transform && objectGroup.Any(c => c.Row.Property.StartsWith("m_LocalEulerAnglesHint.", StringComparison.Ordinal)))
                        {
                            var euler = serialized.FindProperty("m_LocalEulerAnglesHint");
                            if (euler != null) transform.localEulerAngles = euler.vector3Value;
                        }
                        if (PrefabUtility.IsPartOfPrefabInstance(objectGroup.Key))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(objectGroup.Key);
                        EditorUtility.SetDirty(objectGroup.Key);
                    }
                    foreach (string path in changes.Select(c => c.Row.AssetPath).Distinct())
                    {
                        // 仅隔离验证传入故障注入；正常窗口与批处理均为 null。
                        beforeSaveForVerification?.Invoke(path);
                        contexts.Get(path).Save();
                    }
                    Undo.CollapseUndoOperations(undoGroup);
                    report.Applied = true;
                }
                AssetDatabase.Refresh();
            }
            catch (Exception error)
            {
                report.Errors.Add("导入失败：" + error.Message);
                if (undoGroup >= 0)
                {
                    try { Undo.RevertAllDownToGroup(undoGroup); }
                    catch (Exception undoError) { report.Errors.Add("Undo 回滚失败：" + undoError.Message); }
                }
                if (backups != null)
                {
                    try
                    {
                        // 所有原场景都已在入口验证为干净；关闭失败批次的目标，避免内存旧副本覆盖磁盘回滚。
                        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                        {
                            Scene scene = SceneManager.GetSceneAt(i);
                            if (scene.IsValid() && backups.ContainsKey(scene.path)) EditorSceneManager.CloseScene(scene, true);
                        }
                        foreach (var backup in backups) File.Copy(backup.Value, FullAssetPath(backup.Key), true);
                        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                        EditorSceneManager.RestoreSceneManagerSetup(originalSetup);
                        report.Warnings.Add("已从本批次磁盘备份恢复目标文件；可在备份目录检查原始文件。");
                    }
                    catch (Exception restoreError)
                    {
                        report.Errors.Add("磁盘恢复未全部完成，请使用备份恢复：" + restoreError.Message);
                    }
                }
                report.Applied = false;
            }
            finally { EditorUtility.ClearProgressBar(); }
            return report;
        }

        internal static DesignerConfigReport Export(string outputPath)
        {
            var report = new DesignerConfigReport();
            if (!CanOperate(report)) return report;
            var rows = new List<DesignerConfigRow>();
            var exportedKeys = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var paths = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), StringComparer.Ordinal);
                if (AssetDatabase.IsValidFolder("Assets/Prefabs"))
                    foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
                        paths.Add(AssetDatabase.GUIDToAssetPath(guid));
                foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) &&
                        AssetDatabase.LoadAllAssetsAtPath(path).Any(IsOwnScriptableObject)) paths.Add(path);
                }
                using (var contexts = new ContextSet())
                {
                    int index = 0;
                    foreach (string path in paths.OrderBy(p => p, StringComparer.Ordinal))
                    {
                        EditorUtility.DisplayProgressBar("导出游戏配置", path, (float)index++ / Math.Max(1, paths.Count));
                        if (Application.isBatchMode) Debug.Log("CONFIG_EXPORT_ASSET " + index + "/" + paths.Count + " " + path);
                        var context = contexts.Get(path);
                        foreach (Object target in context.Objects)
                        {
                            if (!IsConfigTarget(target)) continue;
                            string objectId = context.CanonicalId(target);
                            if (string.IsNullOrEmpty(objectId) || !context.IsUnique(objectId, target))
                            {
                                report.Warnings.Add(path + " / " + ObjectPath(target) + "：无可唯一定位的本资产 local fileID 或完整 GlobalObjectId，已跳过。");
                                continue;
                            }
                            if (EditorUtility.IsDirty(target)) throw new InvalidOperationException(path + " 存在未保存对象，请先保存或撤销再导出。");
                            var serialized = new SerializedObject(target);
                            var iterator = serialized.GetIterator();
                            bool enterChildren = true;
                            while (iterator.NextVisible(enterChildren))
                            {
                                enterChildren = true;
                                string type = ScalarType(iterator);
                                string[] axes = Axes(iterator.propertyType);
                                if (axes != null)
                                {
                                    enterChildren = false;
                                    foreach (string axis in axes)
                                        AddExportRow(rows, exportedKeys, target, context, objectId, serialized, iterator.propertyPath + "." + axis, "Float");
                                }
                                else if (type != null)
                                {
                                    enterChildren = false;
                                    AddExportRow(rows, exportedKeys, target, context, objectId, serialized, iterator.propertyPath, type);
                                }
                            }
                        }
                    }
                }
                DesignerConfigTable.WriteCsv(outputPath, rows);
                report.ChangedCount = rows.Count;
                report.Changes.Add("已导出 " + rows.Count + " 个配置叶子到 " + outputPath);
            }
            catch (Exception error) { report.Errors.Add("导出失败：" + error.Message); }
            finally { EditorUtility.ClearProgressBar(); }
            return report;
        }

        private static void AddExportRow(List<DesignerConfigRow> rows, HashSet<string> keys, Object target,
            AssetContext context, string objectId, SerializedObject serialized, string property, string type)
        {
            var slot = PropertySlot.Find(serialized, property);
            if (slot == null || !IsEditable(target, property, slot, out _)) return;
            string value = slot.Read();
            FieldInfo field = FindField(target.GetType(), property);
            GetDeclaredBounds(field, out double? minimum, out double? maximum);
            string hint = field?.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? string.Empty;
            string category = target is Transform ? "坐标与尺寸" : type == "ObjectReference" ||
                target is AudioSource || target.GetType().Name.IndexOf("Audio", StringComparison.OrdinalIgnoreCase) >= 0 ||
                target.GetType().Name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0 ? "音效与音乐" :
                type == "String" ? "文案与字幕" : "数值与规则";
            string source = ScriptPath(target);
            var cells = new[] { category, slot.DisplayName, value, value, string.Empty, hint, context.Path, objectId,
                ObjectPath(target), target.GetType().Name, property, type,
                minimum?.ToString("R", Invariant) ?? string.Empty, maximum?.ToString("R", Invariant) ?? string.Empty, source };
            var row = new DesignerConfigRow(cells, "Unity 导出");
            if (keys.Add(row.Key)) rows.Add(row);
        }

        private sealed class Change
        {
            internal DesignerConfigRow Row;
            internal Object Target;
            internal Value Value;
        }
        private sealed class Value
        {
            internal string Type, Text, Normalized;
            internal double Number;
            internal long Integer;
            internal bool Boolean;
            internal Object Reference;
        }

        private static List<Change> Inspect(IReadOnlyList<DesignerConfigRow> rows, ContextSet contexts, DesignerConfigReport report)
        {
            var changes = new List<Change>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var resolvedKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (!keys.Add(row.Key)) report.Errors.Add(row.Location + "：重复 Key：" + row.Key);
                if (!row.HasTextChange) continue;
                try
                {
                    ValidateAssetPath(row.AssetPath);
                    ValidateObjectIdentifier(row.ObjectId, AssetDatabase.AssetPathToGUID(row.AssetPath));
                    if (string.IsNullOrEmpty(row.Property)) throw new FormatException("Property 不能为空。");
                    var context = contexts.Get(row.AssetPath);
                    Object target = context.Find(row.ObjectId);
                    if (target == null) throw new InvalidOperationException("找不到 ObjectId=" + row.ObjectId + "，可能对象已删除或此项来自无法唯一定位的 Prefab 继承对象。");
                    if (target.GetType().Name != row.Component && target.GetType().FullName != row.Component)
                        throw new InvalidOperationException("Component 不匹配；实际为 " + target.GetType().FullName);
                    if (EditorUtility.IsDirty(target)) throw new InvalidOperationException("目标对象有未保存修改，请先保存或撤销。");
                    var serialized = new SerializedObject(target);
                    serialized.Update();
                    var slot = PropertySlot.Find(serialized, row.Property);
                    if (slot == null) throw new InvalidOperationException("字段不存在：" + row.Property);
                    if (!resolvedKeys.Add(target.GetInstanceID().ToString(Invariant) + "|" + row.Property))
                        throw new InvalidOperationException("多个行实际指向同一对象/字段（可能使用了 fileID 的有符号/无符号别名），整个批次拒绝写入。");
                    if (!IsEditable(target, row.Property, slot, out string reason)) throw new InvalidOperationException(reason);
                    if (slot.Type != row.ValueType) throw new InvalidOperationException("Type 不匹配；Unity 字段类型为 " + slot.Type);
                    Value expected = Parse(row.CurrentValue, row.ValueType, target, row.Property, slot);
                    Value actual = Parse(slot.Read(), row.ValueType, target, row.Property, slot);
                    Value desired = Parse(row.NewValue, row.ValueType, target, row.Property, slot);
                    if (expected.Normalized != actual.Normalized)
                        throw new InvalidOperationException("原值已过期。表中 CurrentValue=" + Abbreviate(row.CurrentValue) + "；Unity 当前=" + Abbreviate(slot.Read()) + "。请重新导出后合并改动。");
                    if (desired.Normalized == actual.Normalized) continue;
                    ValidateBounds(row, target, desired);
                    changes.Add(new Change { Row = row, Target = target, Value = desired });
                    report.Changes.Add(row.AssetPath + " / " + row.Cells[8] + " / " + row.Property + "：" +
                        Abbreviate(slot.Read()) + " → " + Abbreviate(row.NewValue));
                }
                catch (Exception error) { report.Errors.Add(row.Location + " [" + row.Component + "." + row.Property + "]：" + error.Message); }
            }
            report.ChangedCount = changes.Count;
            return changes;
        }

        private static string Abbreviate(string value) => value.Length > 100 ? value.Substring(0, 100).Replace("\n", "↵") + "…" : value.Replace("\n", "↵");
        /// <summary>完整 GlobalObjectId 只作当前资产内的精确索引别名，绝不解析到别的资产。</summary>
        internal static void ValidateObjectIdentifier(string id, string expectedGuid)
        {
            const string prefix = "global:";
            if (!id.StartsWith(prefix, StringComparison.Ordinal))
            {
                bool isSigned = long.TryParse(id, NumberStyles.Integer, Invariant, out long signed);
                bool isUnsigned = ulong.TryParse(id, NumberStyles.Integer, Invariant, out ulong unsigned);
                if (!isSigned && !isUnsigned)
                    throw new FormatException("ObjectId 必须是完整 local fileID 文本或导出的 global:GlobalObjectId_V1-…，不能使用科学计数法。");
                if ((isSigned && signed == 0) || (!isSigned && unsigned == 0))
                    throw new FormatException("ObjectId 不能是 0。");
                return;
            }
            string[] parts = id.Substring(prefix.Length).Split('-');
            if (parts.Length != 5 || parts[0] != "GlobalObjectId_V1" ||
                !int.TryParse(parts[1], NumberStyles.None, Invariant, out int identifierType) || identifierType < 1 || identifierType > 3 ||
                parts[2].Length != 32 || parts[2].Any(ch => !Uri.IsHexDigit(ch)) ||
                !ulong.TryParse(parts[3], NumberStyles.None, Invariant, out ulong targetId) || targetId == 0 ||
                !ulong.TryParse(parts[4], NumberStyles.None, Invariant, out _))
                throw new FormatException("GlobalObjectId 格式无效；请保留 Unity 导出的完整 global: 标识。");
            if (!string.Equals(parts[2], expectedGuid, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("GlobalObjectId GUID 与 AssetPath 不符，禁止跨资产重定向。");
        }
        private static bool CanOperate(DesignerConfigReport report)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                report.Errors.Add("请退出 Play Mode，并等待脚本编译完成后操作配置表。");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                    report.Errors.Add("场景有未保存修改：" + (string.IsNullOrEmpty(scene.path) ? scene.name : scene.path) + "。请先自行保存或撤销。");
            }
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                report.Errors.Add("请先保存并退出 Prefab Mode，再导出、校验或导入，避免覆盖预制体编辑内容。");
            return report.Errors.Count == 0;
        }

        private static void ValidateAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.Split('/').Any(part => part == ".." || part == ".") || !File.Exists(FullAssetPath(path)))
                throw new InvalidOperationException("AssetPath 必须是当前工程内已存在的 Assets 相对路径。");
            string canonicalPath = AssetDatabase.GUIDToAssetPath(AssetDatabase.AssetPathToGUID(path));
            if (!string.Equals(canonicalPath, path, StringComparison.Ordinal))
                throw new InvalidOperationException("AssetPath 大小写或路径形式与 Unity 资产索引不一致；请使用重新导出的标准路径。");
            string extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".unity")
            {
                if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path))
                    throw new InvalidOperationException("仅允许修改 Build Settings 已启用的场景。");
            }
            else if (extension == ".prefab")
            {
                if (!path.StartsWith("Assets/Prefabs/", StringComparison.Ordinal))
                    throw new InvalidOperationException("仅允许修改 Assets/Prefabs 中的预制体。");
            }
            else if (extension != ".asset") throw new InvalidOperationException("仅支持 .unity、.prefab 和自有 .asset 配置。");
        }
        private static string FullAssetPath(string path)
        {
            string full = Path.GetFullPath(Path.Combine(ProjectRoot, path));
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("路径越出 Assets。");
            return full;
        }
        private static bool IsOwnScriptableObject(Object target) => target is ScriptableObject && IsOwnType(target.GetType());
        private static bool IsOwnType(Type type) => type.Namespace != null &&
            (type.Namespace == "Perception" || type.Namespace.StartsWith("Perception.", StringComparison.Ordinal));
        private static bool IsConfigTarget(Object target) => target != null &&
            (target is Transform || target is AudioSource || (target is MonoBehaviour && IsOwnType(target.GetType())) || IsOwnScriptableObject(target));
        private static bool IsEditable(Object target, string path, PropertySlot slot, out string reason)
        {
            reason = string.Empty;
            string leaf = path.Substring(path.LastIndexOf('.') + 1);
            if (!IsConfigTarget(target)) reason = "目标不是本工具开放的自有玩法配置、Transform 或 AudioSource。";
            else if (target.GetType().Name == "SaveIdentity") reason = "SaveIdentity 稳定身份不可修改。";
            else if (path == "m_Script" || leaf == "_id" || leaf == "id" || leaf == "_guid" || leaf == "guid" ||
                path.IndexOf("m_PersistentCalls", StringComparison.Ordinal) >= 0 || path.EndsWith(".Array.size", StringComparison.Ordinal))
                reason = "脚本、稳定身份、数组结构和 UnityEvent 接线不属于可编辑配置。";
            else if (target is Transform && !TransformProperties.Contains(path.Split('.')[0])) reason = "Transform 只开放位置、欧拉角提示、缩放与 RectTransform 布局。";
            else if (target is AudioSource && !AudioProperties.Contains(path)) reason = "AudioSource 此属性未开放配置编辑。";
            else if (!(target is Transform) && !(target is AudioSource) && path.StartsWith("m_", StringComparison.Ordinal))
                reason = "Unity 内置身份/编辑器结构字段不可修改。";
            else if (slot.Type == null) reason = "不支持此字段的序列化类型。";
            else if (slot.Type == "ObjectReference" && !IsAudioReference(target.GetType(), path, slot.Property))
                reason = "只开放 AudioClip 资产引用；场景对象、材质、图片与结构接线引用不可改。";
            return reason.Length == 0;
        }
        private static bool IsAudioReference(Type type, string path, SerializedProperty property)
        {
            Type fieldType = FindFieldType(type, path);
            return fieldType == typeof(AudioClip) || property.type.IndexOf("AudioClip", StringComparison.Ordinal) >= 0;
        }

        private static Value Parse(string text, string type, Object target, string path, PropertySlot slot)
        {
            var value = new Value { Type = type, Text = text };
            switch (type)
            {
                case "String": value.Normalized = text; return value;
                case "Float":
                    if (!double.TryParse(text.Trim(), NumberStyles.Float, Invariant, out double number) || double.IsNaN(number) || double.IsInfinity(number))
                        throw new FormatException("需要有限数值，使用英文小数点。");
                    // Unity 中 Float 字段通常为 single；按真实存储精度归一，避免 Excel 往返造成伪修改。
                    if (slot.IsDouble) { value.Number = number; value.Normalized = number.ToString("R", Invariant); }
                    else
                    {
                        float single = (float)number;
                        if (float.IsNaN(single) || float.IsInfinity(single)) throw new FormatException("数值超过 Unity float 范围。");
                        value.Number = single; value.Normalized = single.ToString("R", Invariant);
                    }
                    return value;
                case "Integer":
                case "Enum":
                    if (!long.TryParse(text.Trim(), NumberStyles.Integer, Invariant, out long integer))
                    {
                        if (type == "Enum" && TryNamedEnum(target.GetType(), path, text, out int named)) integer = named;
                        else throw new FormatException("需要十进制整数（枚举也可填有效枚举名称）。");
                    }
                    if ((type == "Enum" || !slot.IsLong) && (integer < int.MinValue || integer > int.MaxValue))
                        throw new FormatException("整数超出该 Unity 字段的 32 位范围。");
                    if (type == "Enum") ValidateEnum(target.GetType(), path, (int)integer);
                    value.Integer = integer; value.Number = integer; value.Normalized = integer.ToString(Invariant); return value;
                case "Boolean":
                    string boolean = text.Trim();
                    if (boolean == "1") value.Boolean = true;
                    else if (boolean == "0") value.Boolean = false;
                    else if (!bool.TryParse(boolean, out value.Boolean)) throw new FormatException("布尔值请用 true/false 或 1/0。");
                    value.Normalized = value.Boolean ? "true" : "false"; return value;
                case "ObjectReference":
                    string reference = text.Trim();
                    if (reference == "null") { value.Normalized = "null"; return value; }
                    string[] parts = reference.Split(':');
                    if (parts.Length != 3 || parts[0] != "asset" || parts[1].Length != 32 || parts[1].Any(ch => !Uri.IsHexDigit(ch)) ||
                        !long.TryParse(parts[2], NumberStyles.Integer, Invariant, out long localId))
                        throw new FormatException("引用格式应为 asset:<32位guid>:<fileID>；清空请填 null。");
                    string asset = AssetDatabase.GUIDToAssetPath(parts[1]);
                    if (string.IsNullOrEmpty(asset)) throw new InvalidOperationException("引用 GUID 不存在。");
                    foreach (Object item in AssetDatabase.LoadAllAssetsAtPath(asset))
                        if (item != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long id) && id == localId &&
                            string.Equals(guid, parts[1], StringComparison.OrdinalIgnoreCase)) { value.Reference = item; break; }
                    if (!(value.Reference is AudioClip)) throw new InvalidOperationException("引用必须能解析到 AudioClip 资产，且 fileID 匹配。");
                    Type declared = FindFieldType(target.GetType(), path);
                    if (declared != null && !declared.IsAssignableFrom(value.Reference.GetType())) throw new InvalidOperationException("AudioClip 与目标字段类型不兼容。");
                    value.Normalized = ReferenceText(value.Reference); return value;
                default: throw new FormatException("未知 Type：" + type);
            }
        }
        private static void ValidateBounds(DesignerConfigRow row, Object target, Value value)
        {
            if (value.Type != "Float" && value.Type != "Integer") return;
            GetDeclaredBounds(FindField(target.GetType(), row.Property), out double? minimum, out double? maximum);
            if (row.Minimum.Length > 0) minimum = Math.Max(minimum ?? double.NegativeInfinity, ParseBound(row.Minimum));
            if (row.Maximum.Length > 0) maximum = Math.Min(maximum ?? double.PositiveInfinity, ParseBound(row.Maximum));
            if (minimum.HasValue && maximum.HasValue && minimum.Value > maximum.Value) throw new FormatException("Min 不能大于 Max，且不能放宽脚本声明的约束。");
            if (minimum.HasValue && value.Number < minimum.Value) throw new FormatException("小于最小值 " + minimum.Value.ToString(Invariant));
            if (maximum.HasValue && value.Number > maximum.Value) throw new FormatException("大于最大值 " + maximum.Value.ToString(Invariant));
        }
        private static double ParseBound(string text)
        {
            if (!double.TryParse(text, NumberStyles.Float, Invariant, out double value) || double.IsNaN(value) || double.IsInfinity(value))
                throw new FormatException("Min/Max 必须是有限数值。");
            return value;
        }
        private static void GetDeclaredBounds(FieldInfo field, out double? minimum, out double? maximum)
        {
            minimum = null; maximum = null;
            var min = field?.GetCustomAttribute<MinAttribute>();
            var range = field?.GetCustomAttribute<RangeAttribute>();
            if (min != null) minimum = min.min;
            if (range != null) { minimum = Math.Max(minimum ?? double.NegativeInfinity, range.min); maximum = range.max; }
        }
        private static FieldInfo FindField(Type type, string path)
        {
            FieldInfo field = null;
            string[] parts = path.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == "Array" && i + 1 < parts.Length && parts[i + 1].StartsWith("data[", StringComparison.Ordinal))
                { type = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : null; i++; continue; }
                if (type == null) return null;
                field = null;
                for (Type current = type; current != null && field == null; current = current.BaseType)
                    field = current.GetField(parts[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null) return null;
                type = field.FieldType;
            }
            return field;
        }
        private static bool TryNamedEnum(Type targetType, string path, string text, out int value)
        {
            value = 0;
            Type type = FindFieldType(targetType, path);
            if (type == null || !type.IsEnum) return false;
            try { value = Convert.ToInt32(Enum.Parse(type, text.Trim(), false), Invariant); return true; }
            catch { return false; }
        }
        private static void ValidateEnum(Type targetType, string path, int value)
        {
            Type type = FindFieldType(targetType, path);
            if (type == null || !type.IsEnum) throw new InvalidOperationException("无法取得真实枚举类型，拒绝猜测枚举序号。");
            if (!type.IsDefined(typeof(FlagsAttribute), false))
            {
                if (!Enum.IsDefined(type, Enum.ToObject(type, value))) throw new FormatException("枚举值不在脚本定义中。");
                return;
            }
            ulong mask = 0;
            foreach (object item in Enum.GetValues(type)) mask |= unchecked((ulong)Convert.ToInt64(item, Invariant));
            if ((unchecked((ulong)(long)value) & ~mask) != 0) throw new FormatException("Flags 枚举包含未定义的位。");
        }
        private static Type FindFieldType(Type type, string path)
        {
            string[] parts = path.Split('.');
            foreach (string part in parts)
            {
                if (part == "Array") continue;
                if (part.StartsWith("data[", StringComparison.Ordinal))
                { type = type != null && type.IsArray ? type.GetElementType() : type != null && type.IsGenericType ? type.GetGenericArguments()[0] : null; continue; }
                if (type == null) return null;
                FieldInfo field = null;
                for (Type current = type; current != null && field == null; current = current.BaseType)
                    field = current.GetField(part, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null) return null;
                type = field.FieldType;
            }
            return type;
        }
        private static string ScriptPath(Object target)
        {
            MonoScript script = target is MonoBehaviour behaviour ? MonoScript.FromMonoBehaviour(behaviour) :
                target is ScriptableObject asset ? MonoScript.FromScriptableObject(asset) : null;
            return script != null ? AssetDatabase.GetAssetPath(script) : target.GetType().FullName;
        }
        private static string ObjectPath(Object target)
        {
            var component = target as Component;
            if (component == null) return target.name;
            var names = new List<string>();
            for (Transform current = component.transform; current != null; current = current.parent) names.Add(current.name);
            names.Reverse(); return string.Join("/", names);
        }
        private static string ScalarType(SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Float: return "Float";
                case SerializedPropertyType.Integer: return "Integer";
                case SerializedPropertyType.Boolean: return "Boolean";
                case SerializedPropertyType.String: return "String";
                case SerializedPropertyType.Enum: return "Enum";
                case SerializedPropertyType.ObjectReference: return "ObjectReference";
                default: return null;
            }
        }
        private static string[] Axes(SerializedPropertyType type)
        {
            if (type == SerializedPropertyType.Vector2) return new[] { "x", "y" };
            if (type == SerializedPropertyType.Vector3) return new[] { "x", "y", "z" };
            if (type == SerializedPropertyType.Vector4) return new[] { "x", "y", "z", "w" };
            if (type == SerializedPropertyType.Color) return new[] { "r", "g", "b", "a" };
            return null;
        }
        private static string ReferenceText(Object reference)
        {
            if (reference == null) return "null";
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(reference, out string guid, out long id))
                throw new InvalidOperationException("非资产引用无法写入配置协议。");
            return "asset:" + guid + ":" + id.ToString(Invariant);
        }

        private sealed class PropertySlot
        {
            internal SerializedProperty Property;
            private int _axis = -1;
            internal string Type => _axis >= 0 ? "Float" : ScalarType(Property);
            internal string DisplayName => Property.displayName + (_axis >= 0 ? "." + "xyzw"[_axis] : string.Empty);
            internal bool IsDouble => _axis < 0 && Property.type == "double";
            internal bool IsLong => _axis < 0 && (Property.type == "long" || Property.type == "SInt64");
            internal static PropertySlot Find(SerializedObject serialized, string path)
            {
                var property = serialized.FindProperty(path);
                if (property != null) return new PropertySlot { Property = property };
                int split = path.LastIndexOf('.');
                if (split < 0 || split != path.Length - 2) return null;
                property = serialized.FindProperty(path.Substring(0, split));
                string[] axes = property != null ? Axes(property.propertyType) : null;
                if (axes == null) return null;
                int axis = Array.IndexOf(axes, path.Substring(split + 1));
                return axis >= 0 ? new PropertySlot { Property = property, _axis = axis } : null;
            }
            private float ReadAxis()
            {
                if (Property.propertyType == SerializedPropertyType.Vector2) return Property.vector2Value[_axis];
                if (Property.propertyType == SerializedPropertyType.Vector3) return Property.vector3Value[_axis];
                if (Property.propertyType == SerializedPropertyType.Vector4) return Property.vector4Value[_axis];
                return Property.colorValue[_axis];
            }
            internal string Read()
            {
                if (_axis >= 0) return ReadAxis().ToString("R", Invariant);
                switch (Type)
                {
                    case "Float": return IsDouble ? Property.doubleValue.ToString("R", Invariant) : Property.floatValue.ToString("R", Invariant);
                    case "Integer": return IsLong ? Property.longValue.ToString(Invariant) : Property.intValue.ToString(Invariant);
                    case "Enum": return Property.intValue.ToString(Invariant);
                    case "Boolean": return Property.boolValue ? "true" : "false";
                    case "String": return Property.stringValue;
                    case "ObjectReference": return ReferenceText(Property.objectReferenceValue);
                    default: throw new InvalidOperationException("无法读取配置类型。");
                }
            }
            internal void Write(Value value)
            {
                if (_axis >= 0)
                {
                    float number = (float)value.Number;
                    if (Property.propertyType == SerializedPropertyType.Vector2) { var v = Property.vector2Value; v[_axis] = number; Property.vector2Value = v; }
                    else if (Property.propertyType == SerializedPropertyType.Vector3) { var v = Property.vector3Value; v[_axis] = number; Property.vector3Value = v; }
                    else if (Property.propertyType == SerializedPropertyType.Vector4) { var v = Property.vector4Value; v[_axis] = number; Property.vector4Value = v; }
                    else { var v = Property.colorValue; v[_axis] = number; Property.colorValue = v; }
                    return;
                }
                switch (value.Type)
                {
                    case "Float": if (IsDouble) Property.doubleValue = value.Number; else Property.floatValue = (float)value.Number; break;
                    case "Integer": if (IsLong) Property.longValue = value.Integer; else Property.intValue = (int)value.Integer; break;
                    case "Enum": Property.intValue = (int)value.Integer; break;
                    case "Boolean": Property.boolValue = value.Boolean; break;
                    case "String": Property.stringValue = value.Text; break;
                    case "ObjectReference": Property.objectReferenceValue = value.Reference; break;
                }
            }
        }

        private sealed class ContextSet : IDisposable
        {
            private readonly Dictionary<string, AssetContext> _contexts = new Dictionary<string, AssetContext>(StringComparer.Ordinal);
            internal AssetContext Get(string path)
            {
                if (!_contexts.TryGetValue(path, out AssetContext context))
                { ValidateAssetPath(path); context = new AssetContext(path); _contexts.Add(path, context); }
                return context;
            }
            public void Dispose()
            {
                foreach (var context in _contexts.Values.Reverse()) context.Dispose();
            }
        }
        private sealed class AssetContext : IDisposable
        {
            internal readonly string Path;
            internal readonly List<Object> Objects = new List<Object>();
            private readonly Dictionary<string, List<Object>> _index = new Dictionary<string, List<Object>>(StringComparer.Ordinal);
            private readonly Dictionary<Object, string> _canonical = new Dictionary<Object, string>();
            private readonly Dictionary<Object, string> _globalAliases = new Dictionary<Object, string>();
            private Scene _scene;
            private bool _openedScene;
            private GameObject _prefab;
            private readonly string _guid;
            internal AssetContext(string path)
            {
                Path = path; _guid = AssetDatabase.AssetPathToGUID(path);
                try
                {
                    if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    {
                        _scene = SceneManager.GetSceneByPath(path);
                        if (!_scene.IsValid() || !_scene.isLoaded)
                        { _scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); _openedScene = true; }
                        foreach (GameObject root in _scene.GetRootGameObjects()) Objects.AddRange(root.GetComponentsInChildren<Component>(true).Where(c => c != null));
                    }
                    else if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    {
                        _prefab = PrefabUtility.LoadPrefabContents(path);
                        Objects.AddRange(_prefab.GetComponentsInChildren<Component>(true).Where(c => c != null));
                    }
                    else Objects.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).Where(IsOwnScriptableObject));
                    // 一次取完整列表，避免对大场景逐组件反复触发慢速原生 GlobalObjectId 查询。
                    Object[] indexedObjects = Objects.ToArray();
                    var globalIds = new GlobalObjectId[indexedObjects.Length];
                    GlobalObjectId.GetGlobalObjectIdsSlow(indexedObjects, globalIds);
                    for (int i = 0; i < indexedObjects.Length; i++) Index(indexedObjects[i], globalIds[i]);
                }
                catch { Dispose(); throw; }
            }
            private void Index(Object target, GlobalObjectId global)
            {
                string canonical = null;
                if (global.targetObjectId != 0 && global.assetGUID.ToString() == _guid)
                {
                    canonical = global.targetObjectId.ToString(Invariant);
                    Add(canonical, target);
                    Add(unchecked((long)global.targetObjectId).ToString(Invariant), target);
                    string alias = "global:" + global.ToString();
                    Add(alias, target);
                    _globalAliases[target] = alias;
                }
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string guid, out long local) && guid == _guid && local != 0)
                { Add(local.ToString(Invariant), target); if (canonical == null) canonical = local.ToString(Invariant); }
                if (_prefab != null)
                {
                    Object source = PrefabUtility.GetCorrespondingObjectFromSource(target);
                    if (source != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string sourceGuid, out long sourceId) && sourceGuid == _guid && sourceId != 0)
                    { Add(sourceId.ToString(Invariant), target); if (canonical == null) canonical = sourceId.ToString(Invariant); }
                }
                _canonical[target] = canonical;
            }
            private void Add(string id, Object target)
            {
                if (!_index.TryGetValue(id, out List<Object> objects)) { objects = new List<Object>(); _index.Add(id, objects); }
                if (!objects.Contains(target)) objects.Add(target);
            }
            internal string CanonicalId(Object target)
            {
                // 同一 Prefab 多个场景实例可能共享 targetObjectId；targetPrefabId 才能区分实例。
                if (_canonical.TryGetValue(target, out string id) && !string.IsNullOrEmpty(id) && IsUnique(id, target)) return id;
                if (_globalAliases.TryGetValue(target, out string alias) && IsUnique(alias, target)) return alias;
                return null;
            }
            internal bool IsUnique(string id, Object target) => _index.TryGetValue(id, out List<Object> items) && items.Count == 1 && items[0] == target;
            internal Object Find(string id)
            {
                if (!_index.TryGetValue(id, out List<Object> objects)) return null;
                if (objects.Count != 1) throw new InvalidOperationException("对象标识存在多个候选，拒绝按名称猜测；请用重新导出的完整 GlobalObjectId：" + id);
                return objects[0];
            }
            internal void Save()
            {
                if (_scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(_scene);
                    if (!EditorSceneManager.SaveScene(_scene)) throw new IOException("场景保存失败：" + Path);
                }
                else if (_prefab != null)
                {
                    PrefabUtility.SaveAsPrefabAsset(_prefab, Path, out bool success);
                    if (!success) throw new IOException("Prefab 保存失败：" + Path);
                }
                else
                {
                    foreach (Object target in Objects)
                    {
                        if (!EditorUtility.IsDirty(target)) continue;
                        AssetDatabase.SaveAssetIfDirty(target);
                        // SaveAssetIfDirty 没有 bool 返回值；原生保存错误有时只写 Console，不能误报成功。
                        if (EditorUtility.IsDirty(target)) throw new IOException("配置资产保存后仍为脏状态：" + Path);
                    }
                }
            }
            public void Dispose()
            {
                if (_prefab != null) { PrefabUtility.UnloadPrefabContents(_prefab); _prefab = null; }
                if (_openedScene && _scene.IsValid() && _scene.isLoaded) { EditorSceneManager.CloseScene(_scene, true); _openedScene = false; }
            }
        }

        [Serializable]
        private sealed class BackupManifest
        {
            public string createdUtc;
            public string[] assetPaths;
            public string[] changedKeys;
        }
        private static Dictionary<string, string> CreateBackups(List<Change> changes, out string directory)
        {
            directory = Path.Combine(ProjectRoot, "DesignerConfig", "Backups", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Invariant));
            Directory.CreateDirectory(directory);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in changes.Select(c => c.Row.AssetPath).Distinct())
            {
                string original = FullAssetPath(path);
                if ((File.GetAttributes(original) & FileAttributes.ReadOnly) != 0)
                    throw new IOException("目标文件为只读，尚未修改任何配置：" + path);
                // 仅申请写访问再立即关闭，不改内容；在实际修改前发现权限或独占锁错误。
                using (var probe = new FileStream(original, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
                string backup = Path.Combine(directory, path);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(original, backup, false);
                result.Add(path, backup);
            }
            var manifest = new BackupManifest { createdUtc = DateTime.UtcNow.ToString("O", Invariant), assetPaths = result.Keys.ToArray(), changedKeys = changes.Select(c => c.Row.Key).ToArray() };
            File.WriteAllText(Path.Combine(directory, "manifest.json"), JsonUtility.ToJson(manifest, true), new System.Text.UTF8Encoding(true));
            return result;
        }
    }
}
#endif
