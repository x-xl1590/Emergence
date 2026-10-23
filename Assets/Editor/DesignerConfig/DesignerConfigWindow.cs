#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace Perception.Configuration.EditorTools
{
    /// <summary>配置表入口。只编辑磁盘上现有字段，不在运行时加载电子表格。</summary>
    public sealed class DesignerConfigWindow : EditorWindow
    {
        private string _inputPath = string.Empty;
        private string _fingerprint;
        private List<DesignerConfigRow> _rows;
        private DesignerConfigReport _report;
        private Vector2 _scroll;
        private string _filter = string.Empty;
        private bool _previewReady;

        [MenuItem("Perception/配置/游戏配置表（CSV 或 Excel）")]
        private static void Open()
        {
            GetWindow<DesignerConfigWindow>("游戏配置表").minSize = new Vector2(720, 480);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("游戏配置表", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("流程：导出当前配置 → 在 CSV / XLSX 中只修改 NewValue → 读取并校验 → 查看变化 → 应用并保存。" +
                "只处理 NewValue 与 CurrentValue 确实不同的行；场景接线、SaveIdentity 与数组增删不开放。", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.TextField("输入文件", _inputPath);
                if (GUILayout.Button("选择 CSV / XLSX", GUILayout.Width(145)))
                {
                    string path = EditorUtility.OpenFilePanelWithFilters("选择游戏配置表", ProjectConfigDirectory,
                        new[] { "配置表", "csv,xlsx", "CSV", "csv", "Excel", "xlsx" });
                    if (!string.IsNullOrEmpty(path)) { _inputPath = path; ReadAndValidate(); }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("导出 Unity 当前配置 CSV"))
                {
                    string path = EditorUtility.SaveFilePanel("导出当前游戏配置", ProjectConfigDirectory, "game-config-unity", "csv");
                    if (!string.IsNullOrEmpty(path))
                    { _report = DesignerConfigBackend.Export(path); _previewReady = false; }
                }
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_inputPath)))
                    if (GUILayout.Button("重新读取并校验")) ReadAndValidate();
                using (new EditorGUI.DisabledScope(!_previewReady || _report == null || _report.Errors.Count > 0 || _report.ChangedCount == 0))
                    if (GUILayout.Button("应用修改并保存")) ApplyCurrentFile();
            }
            if (_rows != null) EditorGUILayout.LabelField("表内记录", _rows.Count + " 行；ObjectId 保留文本，可为 local fileID 或完整 global: 标识。");
            if (_report == null) return;
            EditorGUILayout.Space();
            string status = _report.Applied ? "已应用并保存 " + _report.ChangedCount + " 项" : "有效修改 " + _report.ChangedCount + " 项";
            EditorGUILayout.LabelField(status + "；错误 " + _report.Errors.Count + "；提示 " + _report.Warnings.Count, EditorStyles.boldLabel);
            if (_report.Applied) EditorGUILayout.HelpBox("磁盘备份：" + _report.BackupPath + "\n跨场景/Prefab 的恢复以磁盘备份为准；当前仍加载的场景对象另有 Undo 记录。", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                _filter = EditorGUILayout.TextField("筛选预览", _filter);
                if (GUILayout.Button("保存校验报告", GUILayout.Width(110))) SaveReport();
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawLines("错误（任一错误都会阻止整个批次写入）", _report.Errors, MessageType.Error);
            DrawLines("提示", _report.Warnings, MessageType.Warning);
            DrawLines("变化预览", _report.Changes, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private static string ProjectConfigDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DesignerConfig"));
        private void ReadAndValidate()
        {
            _previewReady = false;
            try
            {
                _rows = DesignerConfigTable.Read(_inputPath);
                _fingerprint = Fingerprint(_inputPath);
                _report = DesignerConfigBackend.Validate(_rows);
                _previewReady = _report.Errors.Count == 0;
            }
            catch (Exception error)
            { _rows = null; _report = new DesignerConfigReport(); _report.Errors.Add(error.Message); }
        }
        private void ApplyCurrentFile()
        {
            try
            {
                if (_fingerprint != Fingerprint(_inputPath))
                {
                    ReadAndValidate();
                    _report.Warnings.Add("表格自上次预览后已改变，现已重新读取和校验。请查看新的变化预览，再点击应用。");
                    return;
                }
                // 后端再次核对 Unity 当前值，捕捉预览之后的场景/资产改动。
                _report = DesignerConfigBackend.Apply(_rows);
                _previewReady = false;
                if (_report.Applied) Debug.Log("游戏配置导入成功：" + _report.ChangedCount + " 项。备份：" + _report.BackupPath);
            }
            catch (Exception error)
            { _report = new DesignerConfigReport(); _report.Errors.Add(error.Message); _previewReady = false; }
        }
        private static string Fingerprint(string path)
        {
            using (var file = File.OpenRead(path))
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(file));
        }
        private void DrawLines(string title, IEnumerable<string> lines, MessageType type)
        {
            var matching = lines.Where(line => string.IsNullOrEmpty(_filter) || line.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (matching.Count == 0) return;
            EditorGUILayout.LabelField(title + "（" + matching.Count + "）", EditorStyles.boldLabel);
            foreach (string line in matching.Take(300)) EditorGUILayout.HelpBox(line, type);
            if (matching.Count > 300) EditorGUILayout.LabelField("窗口仅显示前 300 项；可筛选或保存完整报告。");
        }
        private void SaveReport()
        {
            string path = EditorUtility.SaveFilePanel("保存配置校验报告", ProjectConfigDirectory, "config-validation", "txt");
            if (string.IsNullOrEmpty(path)) return;
            var lines = new List<string> { "修改数：" + _report.ChangedCount, "错误：" + _report.Errors.Count, "备份：" + _report.BackupPath };
            lines.AddRange(_report.Errors.Select(v => "[错误] " + v));
            lines.AddRange(_report.Warnings.Select(v => "[提示] " + v));
            lines.AddRange(_report.Changes.Select(v => "[变化] " + v));
            File.WriteAllLines(path, lines, new System.Text.UTF8Encoding(true));
        }

        /// <summary>Unity -executeMethod 只读权威导出入口；不构建、不进入 Play Mode。</summary>
        public static void BatchExport()
        {
            string path = Environment.GetEnvironmentVariable("PERCEPTION_CONFIG_EXPORT_PATH");
            if (string.IsNullOrEmpty(path)) path = Path.Combine(ProjectConfigDirectory, "game-config-unity.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            Debug.Log("CONFIG_EXPORT_BEGIN path=" + path);
            var report = DesignerConfigBackend.Export(path);
            foreach (string warning in report.Warnings) Debug.LogWarning("CONFIG_EXPORT " + warning);
            if (report.Errors.Count > 0)
            {
                foreach (string error in report.Errors) Debug.LogError("CONFIG_EXPORT " + error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw new InvalidOperationException(string.Join("\n", report.Errors));
                return;
            }
            Debug.Log("CONFIG_EXPORT_SUCCESS count=" + report.ChangedCount + " path=" + path);
        }

        public static void BatchValidate()
        {
            string path = Environment.GetEnvironmentVariable("PERCEPTION_CONFIG_IMPORT_PATH");
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("请设置 PERCEPTION_CONFIG_IMPORT_PATH。");
            var report = DesignerConfigBackend.Validate(DesignerConfigTable.Read(path));
            foreach (string error in report.Errors) Debug.LogError("CONFIG_VALIDATE " + error);
            Debug.Log("CONFIG_VALIDATE_RESULT changed=" + report.ChangedCount + " errors=" + report.Errors.Count);
            if (report.Errors.Count > 0 && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
#endif
