#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Perception.Configuration.EditorTools
{
    /// <summary>文件协议保持独立于 Unity 对象读写，可使用 UTF-8 CSV 或标准 XLSX。</summary>
    internal sealed class DesignerConfigRow
    {
        internal static readonly string[] Headers =
        {
            "Category", "Label", "NewValue", "CurrentValue", "Unit", "Hint", "AssetPath", "ObjectId",
            "ObjectPath", "Component", "Property", "Type", "Min", "Max", "Source"
        };
        internal readonly string[] Cells;
        internal readonly string Location;
        internal DesignerConfigRow(string[] cells, string location)
        {
            if (cells.Length != Headers.Length) throw new FormatException(location + "：必须恰好有 15 列。");
            Cells = cells;
            Location = location;
        }
        internal string Category => Cells[0];
        internal string Label => Cells[1];
        internal string NewValue => Cells[2];
        internal string CurrentValue => Cells[3];
        internal string AssetPath => Cells[6].Replace('\\', '/');
        internal string ObjectId => Cells[7].Trim();
        internal string Component => Cells[9].Trim();
        internal string Property => Cells[10].Trim();
        internal string ValueType => Cells[11].Trim();
        internal string Minimum => Cells[12].Trim();
        internal string Maximum => Cells[13].Trim();
        internal string Key => AssetPath + "|" + ObjectId + "|" + Property;
        internal bool HasTextChange => !string.Equals(NewValue, CurrentValue, StringComparison.Ordinal);
    }

    internal static class DesignerConfigTable
    {
        internal static List<DesignerConfigRow> Read(string path)
        {
            return string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase)
                ? ReadWorkbook(path) : ReadCsv(path);
        }

        internal static List<DesignerConfigRow> ReadCsv(string path)
        {
            using (var reader = new StreamReader(path, new UTF8Encoding(false, true), true))
            {
                var records = ParseCsv(reader);
                if (records.Count == 0 || !IsHeader(records[0]))
                    throw new FormatException("CSV 首行必须严格使用配置表的 15 个列名，顺序不能改变。");
                var result = new List<DesignerConfigRow>();
                for (int i = 1; i < records.Count; i++)
                    if (records[i].Any(c => !string.IsNullOrEmpty(c)))
                        result.Add(new DesignerConfigRow(records[i], "CSV 记录 " + (i + 1)));
                return result;
            }
        }

        // 状态机支持逗号、双引号转义及字段内换行，拒绝未闭合引号而不是默默错列。
        internal static List<string[]> ParseCsv(TextReader reader)
        {
            var rows = new List<string[]>();
            var cells = new List<string>();
            var value = new StringBuilder();
            bool quoted = false, closedQuote = false, started = false;
            int next;
            while ((next = reader.Read()) >= 0)
            {
                char ch = (char)next;
                started = true;
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (reader.Peek() == '"') { reader.Read(); value.Append('"'); }
                        else { quoted = false; closedQuote = true; }
                    }
                    else value.Append(ch);
                    continue;
                }
                if (ch == ',' || ch == '\r' || ch == '\n')
                {
                    cells.Add(value.ToString()); value.Length = 0; closedQuote = false;
                    if (ch != ',')
                    {
                        if (ch == '\r' && reader.Peek() == '\n') reader.Read();
                        rows.Add(cells.ToArray()); cells.Clear(); started = false;
                    }
                    continue;
                }
                if (closedQuote) throw new FormatException("CSV 闭合引号后只能出现分隔符或换行。");
                if (ch == '"')
                {
                    if (value.Length != 0) throw new FormatException("CSV 引号只能出现在字段开头。");
                    quoted = true;
                }
                else value.Append(ch);
            }
            if (quoted) throw new FormatException("CSV 存在未闭合的双引号。");
            if (started || cells.Count > 0 || value.Length > 0)
            { cells.Add(value.ToString()); rows.Add(cells.ToArray()); }
            return rows;
        }

        internal static void WriteCsv(string path, IEnumerable<DesignerConfigRow> rows)
        {
            using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                WriteRecord(writer, DesignerConfigRow.Headers);
                foreach (var row in rows) WriteRecord(writer, row.Cells);
            }
        }
        private static void WriteRecord(TextWriter writer, IEnumerable<string> values)
        {
            writer.WriteLine(string.Join(",", values.Select(Escape)));
        }
        private static string Escape(string value)
        {
            value = value ?? string.Empty;
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
        private static bool IsHeader(string[] cells)
        {
            return cells.Length == DesignerConfigRow.Headers.Length &&
                cells.Select((s, i) => s.Trim().TrimStart('\uFEFF') == DesignerConfigRow.Headers[i]).All(v => v);
        }

        private static XDocument ReadXml(ZipArchive archive, string name)
        {
            var entry = archive.GetEntry(name);
            if (entry == null) throw new FormatException("XLSX 缺少 " + name);
            if (entry.Length > 64L * 1024L * 1024L) throw new FormatException("XLSX 工作表过大：" + name);
            using (var stream = entry.Open())
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64L * 1024L * 1024L }))
                return XDocument.Load(reader);
        }
        private static IEnumerable<XElement> Elements(XContainer node, string name) =>
            node.Descendants().Where(e => e.Name.LocalName == name);
        private static string Attr(XElement node, string name) =>
            node.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value ?? string.Empty;
        private static string ChildValue(XElement node, string name) =>
            node.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value ?? string.Empty;
        private static string CellText(XElement cell, List<string> shared)
        {
            string kind = Attr(cell, "t");
            if (kind == "inlineStr") return DecodeSpreadsheetText(string.Concat(Elements(cell, "t").Select(e => e.Value)));
            string raw = ChildValue(cell, "v");
            if (kind == "s")
            {
                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) || index < 0 || index >= shared.Count)
                    throw new FormatException("XLSX sharedStrings 下标无效。");
                return shared[index];
            }
            if (kind == "b") return raw == "1" ? "true" : "false";
            if (kind == "e") throw new FormatException("XLSX 存在错误单元格：" + raw);
            return kind == "str" ? DecodeSpreadsheetText(raw) : raw;
        }
        // SpreadsheetML 对 CR 等字符使用 _xHHHH_；必须只解码一遍。
        // _x005F_x000D_ 表示字面量 _x000D_，不能再次递归转成回车。
        private static string DecodeSpreadsheetText(string value) => Regex.Replace(value,
            "_x([0-9A-Fa-f]{4})_", match => ((char)ushort.Parse(match.Groups[1].Value,
                NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)).ToString());
        private static int ColumnIndex(string reference)
        {
            int result = 0;
            foreach (char ch in reference)
            {
                if (ch < 'A' || ch > 'Z') break;
                result = result * 26 + ch - 'A' + 1;
            }
            return result - 1;
        }
        private static string ResolvePart(string workbookPart, string target)
        {
            target = target.Replace('\\', '/');
            if (target.StartsWith("/", StringComparison.Ordinal)) return target.TrimStart('/');
            var root = new Uri("https://xlsx.invalid/" + workbookPart);
            return new Uri(root, target).AbsolutePath.TrimStart('/');
        }
        private static List<DesignerConfigRow> ReadWorkbook(string path)
        {
            var result = new List<DesignerConfigRow>();
            using (var file = File.OpenRead(path))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var shared = new List<string>();
                if (archive.GetEntry("xl/sharedStrings.xml") != null)
                    foreach (var si in Elements(ReadXml(archive, "xl/sharedStrings.xml"), "si"))
                        shared.Add(DecodeSpreadsheetText(string.Concat(Elements(si, "t").Select(e => e.Value))));
                var relationships = Elements(ReadXml(archive, "xl/_rels/workbook.xml.rels"), "Relationship")
                    .Where(e => Attr(e, "TargetMode") != "External")
                    .ToDictionary(e => Attr(e, "Id"), e => Attr(e, "Target"));
                int matchingSheets = 0;
                foreach (var sheet in Elements(ReadXml(archive, "xl/workbook.xml"), "sheet"))
                {
                    string name = Attr(sheet, "name"), relationId = Attr(sheet, "id");
                    if (!relationships.TryGetValue(relationId, out string target)) continue;
                    string part = ResolvePart("xl/workbook.xml", target);
                    var xmlRows = Elements(ReadXml(archive, part), "row").ToList();
                    if (xmlRows.Count == 0) continue;
                    var header = new string[15];
                    for (int i = 0; i < header.Length; i++) header[i] = string.Empty;
                    foreach (var cell in xmlRows[0].Elements().Where(e => e.Name.LocalName == "c"))
                    {
                        int column = ColumnIndex(Attr(cell, "r"));
                        if (column >= 0 && column < 15) header[column] = CellText(cell, shared);
                    }
                    // 总览/说明页没有协议表头，自然跳过；匹配页的数据错误则全部阻止导入。
                    if (!IsHeader(header)) continue;
                    matchingSheets++;
                    foreach (var xmlRow in xmlRows.Skip(1))
                    {
                        string location = "工作表「" + name + "」第 " + Attr(xmlRow, "r") + " 行";
                        var values = Enumerable.Repeat(string.Empty, 15).ToArray();
                        foreach (var cell in xmlRow.Elements().Where(e => e.Name.LocalName == "c"))
                        {
                            int column = ColumnIndex(Attr(cell, "r"));
                            if (column < 0 || column >= 15) continue;
                            if (cell.Elements().Any(e => e.Name.LocalName == "f"))
                                throw new FormatException(location + "：配置列不接受公式，请粘贴为值。");
                            values[column] = CellText(cell, shared);
                            string cellType = Attr(cell, "t");
                            if (column == 7 && cellType != "s" && cellType != "inlineStr" && cellType != "str" && values[column].Length >= 16)
                                throw new FormatException(location + "：ObjectId 必须保留为文本，Excel 数值单元格可能损失 fileID 精度。");
                        }
                        if (values.Any(v => !string.IsNullOrEmpty(v))) result.Add(new DesignerConfigRow(values, location));
                    }
                }
                if (matchingSheets == 0) throw new FormatException("XLSX 没有首行匹配 15 列配置表头的工作表。");
            }
            return result;
        }
    }
}
#endif
