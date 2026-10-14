using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Perception.Audio;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorAudioCatalog
{
    // 编辑器工具。只配置现有音频库，不修改场景、玩法或自动播放声音。
    public sealed class AudioCatalogCsvWindow : EditorWindow
    {
        private MusicLibrary _music;
        private SfxLibrary _sfx;
        private string _path = "";
        private bool _includeCurrent;
        private Vector2 _scroll;
        private readonly List<Entry> _pending = new List<Entry>();
        private readonly List<string> _report = new List<string>();
        private string _musicSnapshot, _sfxSnapshot, _csvSnapshot;
        private bool _valid;
        private sealed class Entry
        {
            public UnityEngine.Object Library;
            public string Id, Name;
            public AudioClip Clip;
            public float Volume, Start, End, Interval;
            public int Priority;
            public bool Loop, Add;
        }

        [MenuItem("Perception/音频/导入配置表（Excel或CSV）")]
        public static void Open() => GetWindow<AudioCatalogCsvWindow>("音频配置导入");

        private void OnEnable()
        {
            _music = AssetDatabase.LoadAssetAtPath<MusicLibrary>("Assets/Audio/Libraries/MusicLibrary.asset");
            _sfx = AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Audio/Libraries/SfxLibrary.asset");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("更新音乐库与音效库", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("先复制本包 Assets 中的资源。选择 Excel 总表或音频配置.csv，预览后应用。只读取“建议采用”的行；备用与待定行不导入。场景和剧情触发需要按表接线。", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            _music = (MusicLibrary)EditorGUILayout.ObjectField("音乐库", _music, typeof(MusicLibrary), false);
            _sfx = (SfxLibrary)EditorGUILayout.ObjectField("音效库", _sfx, typeof(SfxLibrary), false);
            _includeCurrent = EditorGUILayout.Toggle("包括保留现用行", _includeCurrent);
            if (EditorGUI.EndChangeCheck()) _valid = false;
            EditorGUILayout.LabelField("配置表", string.IsNullOrEmpty(_path) ? "未选择" : _path);
            if (GUILayout.Button("选择 Excel / CSV 配置表"))
            {
                string selected = EditorUtility.OpenFilePanelWithFilters("选择本次音频配置表", "", new[] { "音频配置表", "xlsx,csv" });
                if (!string.IsNullOrEmpty(selected)) { _path = selected; _valid = false; }
            }
            if (GUILayout.Button("预览变更")) Preview();
            using (new EditorGUI.DisabledScope(!_valid || _pending.Count == 0))
                if (GUILayout.Button("应用预览中的库配置（支持撤销）")) Apply();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (string line in _report) EditorGUILayout.SelectableLabel(line, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(36));
            EditorGUILayout.EndScrollView();
        }

        private static readonly string[] Required = { "类型", "音频ID", "音频名", "资源路径", "音量", "循环", "开始秒", "结束秒", "最短间隔秒", "播放优先级", "建议采用" };
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        private static float Number(string value, string label, float min, float max)
        {
            if (!float.TryParse(value, NumberStyles.Float, Culture, out float n) || float.IsNaN(n) || float.IsInfinity(n) || n < min || n > max)
                throw new FormatException(label + " 数值无效：" + value);
            return n;
        }

        private void Preview()
        {
            _valid = false; _pending.Clear(); _report.Clear();
            try
            {
                if (_music == null || _sfx == null) throw new FormatException("请指定正式项目的音乐库与音效库。");
                if (!File.Exists(_path)) throw new FormatException("配置表文件不存在。");
                _csvSnapshot = Fingerprint(_path);
                List<string[]> rows = Path.GetExtension(_path).Equals(".xlsx", StringComparison.OrdinalIgnoreCase) ? ReadXlsx(_path) : ReadCsv(File.ReadAllText(_path, Encoding.UTF8));
                int header = rows.FindIndex(r => r.Contains("音频ID") && r.Contains("音频名"));
                if (header < 0) throw new FormatException("找不到表头，请使用本次总表的“音频配置”工作表或对应 CSV UTF-8。");
                var cols = rows[header];
                foreach (string key in Required) if (cols.Count(c => c == key) != 1) throw new FormatException("列缺失或重复：" + key);
                var seen = new HashSet<string>();
                var existing = new HashSet<string>();
                foreach (var c in _music.Cues) if (c != null && !existing.Add("音乐/" + c.Id)) throw new FormatException("音乐库已有重复 ID：" + c.Id);
                foreach (var c in _sfx.Cues) if (c != null && !existing.Add("音效/" + c.Id)) throw new FormatException("音效库已有重复 ID：" + c.Id);
                int skipped = 0;
                for (int i = header + 1; i < rows.Count; i++)
                {
                    var row = rows[i];
                    if (row.All(string.IsNullOrWhiteSpace)) continue;
                    Func<string, string> value = key => { int col = Array.IndexOf(cols, key); return col < row.Length ? (row[col] ?? "").Trim() : ""; };
                    string choice = value("建议采用");
                    if (choice != "建议采用" && choice != "备用" && choice != "待定" && choice != "保留现用") throw new FormatException("第 " + (i + 1) + " 行采用状态无效：" + choice);
                    if (choice != "建议采用" && !(_includeCurrent && choice == "保留现用")) { skipped++; continue; }
                    string kind = value("类型");
                    if (kind != "音乐" && kind != "音效" && kind != "世界吟唱") throw new FormatException("未知类型：" + kind);
                    bool music = kind == "音乐";
                    string id = value("音频ID"), keyId = (music ? "音乐/" : "音效/") + id;
                    if (string.IsNullOrWhiteSpace(id) || !seen.Add(keyId)) throw new FormatException("空白或重复ID：" + keyId);
                    string path = value("资源路径").Replace('\\', '/');
                    if (!path.StartsWith("Assets/", StringComparison.Ordinal) || path.Split('/').Contains("..")) throw new FormatException("资源路径必须在 Assets 内：" + path);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null) throw new FormatException("找不到 AudioClip：" + path + "。先复制资源并等待 Unity 导入。");
                    string loop = value("循环");
                    if (loop != "0" && loop != "1") throw new FormatException(id + " 循环只接受0或1。");
                    float start = Number(value("开始秒"), id + " 开始秒", 0, float.MaxValue);
                    float end = Number(value("结束秒"), id + " 结束秒", 0, float.MaxValue);
                    if (start >= clip.length || (end != 0 && (end <= start || end > clip.length))) throw new FormatException(id + " 片段范围超出素材；结束秒0代表文件末尾。");
                    float priority = Number(value("播放优先级"), id + " 优先级", 0, 256);
                    if (priority != Mathf.Floor(priority)) throw new FormatException(id + " 优先级应为整数。");
                    _pending.Add(new Entry { Library = music ? (UnityEngine.Object)_music : _sfx, Id = id, Name = value("音频名"), Clip = clip,
                        Volume = Number(value("音量"), id + " 音量", 0, 1), Loop = loop == "1", Start = start, End = end,
                        Interval = Number(value("最短间隔秒"), id + " 最短间隔", 0, float.MaxValue), Priority = (int)priority, Add = !existing.Contains(keyId) });
                    _report.Add((_pending.Last().Add ? "新增 " : "更新 ") + keyId + " → " + clip.name);
                }
                _musicSnapshot = EditorJsonUtility.ToJson(_music);
                _sfxSnapshot = EditorJsonUtility.ToJson(_sfx);
                _report.Insert(0, "新增 " + _pending.Count(e => e.Add) + "，更新 " + _pending.Count(e => !e.Add) + "，跳过备用/待定/保留行 " + skipped + "。没有场景接线操作。");
                _valid = true;
            }
            catch (Exception e) { _pending.Clear(); _report.Insert(0, "未修改任何库。" + e.Message); }
        }

        private void Apply()
        {
            if (!_valid || _pending.Count == 0) return;
            try
            {
                if (EditorJsonUtility.ToJson(_music) != _musicSnapshot || EditorJsonUtility.ToJson(_sfx) != _sfxSnapshot || Fingerprint(_path) != _csvSnapshot)
                    throw new InvalidOperationException("预览后配置或音频库已变化，请重新预览。");
                if (_pending.Any(e => e.Clip == null)) throw new InvalidOperationException("预览后素材已删除，请重新预览。");
                string folder = Path.Combine("AudioCatalogBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "MusicLibrary.before.json"), _musicSnapshot, Encoding.UTF8);
                File.WriteAllText(Path.Combine(folder, "SfxLibrary.before.json"), _sfxSnapshot, Encoding.UTF8);
                foreach (var lib in new UnityEngine.Object[] { _music, _sfx })
                {
                    string source = AssetDatabase.GetAssetPath(lib);
                    if (File.Exists(source)) File.Copy(source, Path.Combine(folder, lib == _music ? "MusicLibrary.before.asset" : "SfxLibrary.before.asset"));
                }
                Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("导入音频配置表");
                Undo.RecordObjects(new UnityEngine.Object[] { _music, _sfx }, "导入音频配置表");
                try
                {
                    foreach (Entry e in _pending)
                    {
                        var so = new SerializedObject(e.Library); so.Update(); var cues = so.FindProperty("_cues");
                        SerializedProperty item = null;
                        for (int i = 0; i < cues.arraySize; i++) if (cues.GetArrayElementAtIndex(i).FindPropertyRelative("_id").stringValue == e.Id) { item = cues.GetArrayElementAtIndex(i); break; }
                        if (item == null) { int index = cues.arraySize; cues.InsertArrayElementAtIndex(index); item = cues.GetArrayElementAtIndex(index); }
                        item.FindPropertyRelative("_id").stringValue = e.Id;
                        item.FindPropertyRelative("_clip").objectReferenceValue = e.Clip;
                        item.FindPropertyRelative("_volume").floatValue = e.Volume;
                        item.FindPropertyRelative("_loop").boolValue = e.Loop;
                        item.FindPropertyRelative("_startSeconds").floatValue = e.Start;
                        item.FindPropertyRelative("_endSeconds").floatValue = e.End;
                        item.FindPropertyRelative("_minimumInterval").floatValue = e.Interval;
                        item.FindPropertyRelative("_priority").intValue = e.Priority;
                        so.ApplyModifiedProperties();
                    }
                    AssetDatabase.SaveAssetIfDirty(_music); AssetDatabase.SaveAssetIfDirty(_sfx); Undo.CollapseUndoOperations(undo);
                }
                catch
                {
                    Undo.RevertAllDownToGroup(undo);
                    EditorJsonUtility.FromJsonOverwrite(_musicSnapshot, _music); EditorJsonUtility.FromJsonOverwrite(_sfxSnapshot, _sfx);
                    EditorUtility.SetDirty(_music); EditorUtility.SetDirty(_sfx); AssetDatabase.SaveAssetIfDirty(_music); AssetDatabase.SaveAssetIfDirty(_sfx);
                    throw;
                }
                _report.Insert(0, "已应用 " + _pending.Count + " 条库配置。备份：" + Path.GetFullPath(folder) + "。场景触发未更改。");
            }
            catch (Exception e) { _report.Insert(0, "应用中止：" + e.Message); }
            _valid = false;
        }

        private static string Fingerprint(string path)
        {
            using (var hash = SHA256.Create()) using (var stream = File.OpenRead(path)) return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        private static XDocument ReadXml(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path);
            if (entry == null || entry.Length > 32 * 1024 * 1024) throw new FormatException("XLSX内容缺失或过大：" + path);
            using (var stream = entry.Open()) using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) return XDocument.Load(reader);
        }

        public static List<string[]> ReadXlsx(string path)
        {
            using (var stream = File.OpenRead(path)) using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                var sheet = ReadXml(zip, "xl/workbook.xml").Descendants(s + "sheet").FirstOrDefault(x => (string)x.Attribute("name") == "音频配置");
                if (sheet == null) throw new FormatException("Excel中需要保留“音频配置”工作表名称。");
                string rid = (string)sheet.Attribute(r + "id");
                var rel = ReadXml(zip, "xl/_rels/workbook.xml.rels").Descendants().FirstOrDefault(x => x.Name.LocalName == "Relationship" && (string)x.Attribute("Id") == rid);
                if (rel == null || (string)rel.Attribute("TargetMode") == "External") throw new FormatException("工作表关联无效。");
                string target = (string)rel.Attribute("Target");
                if (string.IsNullOrEmpty(target) || target.Contains("..")) throw new FormatException("工作表路径无效。");
                target = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
                var shared = new List<string>();
                if (zip.GetEntry("xl/sharedStrings.xml") != null) shared = ReadXml(zip, "xl/sharedStrings.xml").Descendants(s + "si").Select(x => string.Concat(x.Descendants(s + "t").Select(t => t.Value))).ToList();
                var rows = new List<string[]>();
                foreach (var row in ReadXml(zip, target).Descendants(s + "row"))
                {
                    var cells = new SortedDictionary<int, string>();
                    foreach (var c in row.Elements(s + "c"))
                    {
                        string address = (string)c.Attribute("r"); int col = 0;
                        foreach (char ch in address ?? "") { if (ch >= 'A' && ch <= 'Z') col = col * 26 + ch - 'A' + 1; else break; }
                        if (col < 1 || col > 256) throw new FormatException("单元格地址无效：" + address);
                        if (c.Element(s + "f") != null) throw new FormatException("配置页不接受公式，请将 " + address + " 粘贴为值。");
                        string type = (string)c.Attribute("t"), value = (string)c.Element(s + "v") ?? "";
                        if (type == "s") { if (!int.TryParse(value, out int index) || index < 0 || index >= shared.Count) throw new FormatException("共享文本无效。"); value = shared[index]; }
                        else if (type == "inlineStr") value = string.Concat(c.Descendants(s + "t").Select(x => x.Value));
                        else if (type == "e") throw new FormatException("配置页有错误值：" + address);
                        cells[col - 1] = value;
                    }
                    if (cells.Count == 0) continue;
                    var values = new string[cells.Keys.Max() + 1]; foreach (var c in cells) values[c.Key] = c.Value; rows.Add(values);
                    if (rows.Count > 10000) throw new FormatException("配置表最多10000行。");
                }
                return rows;
            }
        }

        public static List<string[]> ReadCsv(string text)
        {
            text = text.TrimStart('\uFEFF'); var rows = new List<string[]>(); var row = new List<string>(); var cell = new StringBuilder();
            bool quoted = false, closed = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else { quoted = false; closed = true; } }
                    else cell.Append(c);
                }
                else if (c == ',' || c == '\r' || c == '\n')
                {
                    row.Add(cell.ToString()); cell.Clear(); closed = false;
                    if (c != ',') { rows.Add(row.ToArray()); row.Clear(); if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; }
                }
                else if (c == '"') { if (cell.Length > 0 || closed) throw new FormatException("CSV引号格式错误。"); quoted = true; }
                else { if (closed) throw new FormatException("CSV引号后多余字符。"); cell.Append(c); }
            }
            if (quoted) throw new FormatException("CSV引号未闭合。");
            if (cell.Length > 0 || row.Count > 0 || closed) { row.Add(cell.ToString()); rows.Add(row.ToArray()); }
            return rows;
        }
    }
}
