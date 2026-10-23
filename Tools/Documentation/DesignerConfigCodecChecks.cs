// 编译时与 DesignerConfigTable.cs 一起传给 csc；不放在 Assets 中，不进入游戏程序集。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Perception.Configuration.EditorTools;

internal static class DesignerConfigCodecChecks
{
    private static string _directory;
    private static int _passed;
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--compare") return CompareWorkbook(args[1], args[2]);
        _directory = args.Length == 0 ? Path.Combine(Path.GetTempPath(), "Perception-ConfigCodec-" + Guid.NewGuid().ToString("N")) : args[0];
        Directory.CreateDirectory(_directory);
        try
        {
            Check("CSV 中文/引号/逗号/CRLF/长 ObjectId 无修改往返", CsvRoundTrip);
            Check("CSV 无末尾换行、空字段与结尾空列", CsvWithoutFinalNewline);
            Check("CSV 空白记录不制造配置行", CsvBlankRecords);
            Check("CSV UTF-8 BOM 和严格表头", CsvBom);
            Check("CSV 未闭合引号拒绝", () => Reject(() => DesignerConfigTable.ParseCsv(new StringReader("\"未完成"))));
            Check("CSV 字段中间引号拒绝", () => Reject(() => DesignerConfigTable.ParseCsv(new StringReader("a\"b,c"))));
            Check("CSV 闭合引号后垃圾拒绝", () => Reject(() => DesignerConfigTable.ParseCsv(new StringReader("\"a\"x,c"))));
            Check("CSV 缺列拒绝", CsvWrongColumnCount);
            Check("CSV 调换表头拒绝", CsvWrongHeader);
            Check("XLSX 多表关系映射、跳总览、中文 inlineStr", XlsxMultipleSheets);
            Check("XLSX sharedStrings 富文本与多行", XlsxSharedStrings);
            Check("XLSX 字符逃逸只解码一次且保留字面量", XlsxEscapedText);
            Check("XLSX 18 位 ObjectId inlineStr 精确保留", XlsxLongId);
            Check("XLSX t=str 的 18 位 ObjectId 精确保留", XlsxLongStrId);
            Check("XLSX 18 位数值 ObjectId 拒绝", XlsxNumericLongId);
            Check("XLSX 配置数据公式拒绝", XlsxFormula);
            Check("XLSX 错误单元格拒绝", XlsxErrorCell);
            Check("XLSX 越界 sharedStrings 拒绝", XlsxInvalidSharedIndex);
            Check("XLSX 非配置表头拒绝", XlsxNoConfigSheet);
            Check("XLSX 工作簿关系缺失拒绝", XlsxMissingRelationships);
            Check("XLSX DTD 拒绝", XlsxDtd);
            Console.WriteLine("PASS " + _passed + " checks; fixtures=" + _directory);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine("FAIL after " + _passed + " checks; fixtures=" + _directory);
            return 1;
        }
    }

    private static void Check(string name, Action run)
    {
        run();
        _passed++;
        Console.WriteLine("PASS " + name);
    }
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }
    private static void Reject(Action run)
    {
        bool rejected = false;
        try { run(); }
        catch (Exception error) when (error is FormatException || error is System.Xml.XmlException || error is InvalidDataException)
        { rejected = true; }
        Require(rejected, "应拒绝此无效输入，但读取成功。");
    }
    private static string Fixture(string name) => Path.Combine(_directory, name);
    private static string[] Values()
    {
        return new[] { "剧情", "狐狸说：\"我,在\"\r\n第二行", "第一行\n第二行", "第一行\n第二行", "", "中文提示", "Assets/Scenes/GameScenes.unity", "9223372036854775806", "World/狐狸", "Perception.World.DialogueTrigger", "_lines.Array.data[0].Text", "String", "", "", "场景初始值" };
    }
    private static string Header() => string.Join(",", DesignerConfigRow.Headers);
    private static void CsvRoundTrip()
    {
        var expected = Values();
        string path = Fixture("roundtrip.csv");
        DesignerConfigTable.WriteCsv(path, new[] { new DesignerConfigRow(expected, "fixture") });
        byte[] bytes = File.ReadAllBytes(path);
        Require(bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf, "导出应带 UTF-8 BOM。");
        var actual = DesignerConfigTable.Read(path);
        Require(actual.Count == 1 && actual[0].Cells.SequenceEqual(expected), "逐单元格值发生改变。");
        Require(!actual[0].HasTextChange, "未修改文本往返被识别成修改。");
        Require(actual[0].ObjectId == "9223372036854775806", "ObjectId 精度丢失。");
    }
    private static void CsvWithoutFinalNewline()
    {
        var actual = DesignerConfigTable.ParseCsv(new StringReader("a,,c,"));
        Require(actual.Count == 1 && actual[0].SequenceEqual(new[] { "a", "", "c", "" }), "EOF 丢失空列。");
        actual = DesignerConfigTable.ParseCsv(new StringReader("\"a\""));
        Require(actual.Count == 1 && actual[0][0] == "a", "带引号字段 EOF 解析失败。");
    }
    private static void CsvBlankRecords()
    {
        string path = Fixture("blank.csv");
        File.WriteAllText(path, Header() + "\r\n\r\n,,,,,,,,,,,,,,\r\n", new UTF8Encoding(true));
        Require(DesignerConfigTable.Read(path).Count == 0, "空白行不应成为配置。");
    }
    private static void CsvBom()
    {
        string path = Fixture("bom.csv");
        File.WriteAllText(path, Header() + "\n", new UTF8Encoding(true));
        Require(DesignerConfigTable.Read(path).Count == 0, "BOM 表头应可读。");
    }
    private static void CsvWrongColumnCount()
    {
        string path = Fixture("wrong-columns.csv");
        File.WriteAllText(path, Header() + "\na,b,c\n", new UTF8Encoding(false));
        Reject(() => DesignerConfigTable.Read(path));
    }
    private static void CsvWrongHeader()
    {
        string[] headers = DesignerConfigRow.Headers.ToArray();
        string first = headers[0]; headers[0] = headers[1]; headers[1] = first;
        string path = Fixture("wrong-header.csv");
        File.WriteAllText(path, string.Join(",", headers), new UTF8Encoding(true));
        Reject(() => DesignerConfigTable.Read(path));
    }

    private static string Ref(int column, int row)
    {
        string result = "";
        for (int value = column + 1; value > 0; value = (value - 1) / 26) result = (char)('A' + (value - 1) % 26) + result;
        return result + row;
    }
    private static XElement TextCell(int column, int row, string text)
    {
        return new XElement(MainNs + "c", new XAttribute("r", Ref(column, row)), new XAttribute("t", "inlineStr"),
            new XElement(MainNs + "is", new XElement(MainNs + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text)));
    }
    private static XDocument ConfigSheet(Action<XElement> mutate = null)
    {
        var header = new XElement(MainNs + "row", new XAttribute("r", "1"), DesignerConfigRow.Headers.Select((v, i) => TextCell(i, 1, v)));
        var data = new XElement(MainNs + "row", new XAttribute("r", "2"), Values().Select((v, i) => TextCell(i, 2, v)));
        mutate?.Invoke(data);
        return new XDocument(new XElement(MainNs + "worksheet", new XElement(MainNs + "sheetData", header, data)));
    }
    private static XElement At(XElement row, int column) => row.Elements().Single(c => (string)c.Attribute("r") == Ref(column, 2));
    private static void SetRaw(XElement cell, string type, string value)
    {
        cell.SetAttributeValue("t", type);
        cell.RemoveNodes();
        cell.Add(new XElement(MainNs + "v", value));
    }
    private static string Workbook(string name, XDocument sheet, XDocument shared = null, bool overview = true)
    {
        string path = Fixture(name);
        using (var file = File.Create(path))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
        {
            var sheets = new XElement(MainNs + "sheets");
            if (overview) sheets.Add(new XElement(MainNs + "sheet", new XAttribute("name", "使用说明"), new XAttribute("sheetId", "1"), new XAttribute(RelNs + "id", "overview")));
            sheets.Add(new XElement(MainNs + "sheet", new XAttribute("name", "游戏参数"), new XAttribute("sheetId", "2"), new XAttribute(RelNs + "id", "config")));
            AddXml(zip, "xl/workbook.xml", new XDocument(new XElement(MainNs + "workbook", new XAttribute(XNamespace.Xmlns + "r", RelNs), sheets)));
            XNamespace packageRel = "http://schemas.openxmlformats.org/package/2006/relationships";
            AddXml(zip, "xl/_rels/workbook.xml.rels", new XDocument(new XElement(packageRel + "Relationships",
                new XElement(packageRel + "Relationship", new XAttribute("Id", "overview"), new XAttribute("Target", "/xl/worksheets/overview.xml"), new XAttribute("Type", RelNs.NamespaceName + "/worksheet")),
                new XElement(packageRel + "Relationship", new XAttribute("Id", "config"), new XAttribute("Target", "worksheets/../worksheets/config.xml"), new XAttribute("Type", RelNs.NamespaceName + "/worksheet")))));
            AddXml(zip, "xl/worksheets/overview.xml", new XDocument(new XElement(MainNs + "worksheet", new XElement(MainNs + "sheetData", new XElement(MainNs + "row", new XAttribute("r", 1), TextCell(0, 1, "只读说明页"))))));
            AddXml(zip, "xl/worksheets/config.xml", sheet);
            if (shared != null) AddXml(zip, "xl/sharedStrings.xml", shared);
        }
        return path;
    }
    private static void AddXml(ZipArchive archive, string path, XDocument doc)
    {
        using (var stream = archive.CreateEntry(path).Open())
        using (var writer = System.Xml.XmlWriter.Create(stream, new System.Xml.XmlWriterSettings
        { Encoding = new UTF8Encoding(false), NewLineHandling = System.Xml.NewLineHandling.Entitize })) doc.Save(writer);
    }
    private static void XlsxMultipleSheets()
    {
        var rows = DesignerConfigTable.Read(Workbook("multiple.xlsx", ConfigSheet()));
        Require(rows.Count == 1, "XLSX 配置记录数不一致。");
        var expected = Values();
        for (int i = 0; i < expected.Length; i++)
            Require(rows[0].Cells[i] == expected[i], "XLSX 第 " + i + " 列不一致；预期=" + expected[i].Replace("\r", "\\r").Replace("\n", "\\n") + "；实际=" + rows[0].Cells[i].Replace("\r", "\\r").Replace("\n", "\\n"));
    }
    private static void XlsxSharedStrings()
    {
        var doc = ConfigSheet(row => SetRaw(At(row, 1), "s", "0"));
        var shared = new XDocument(new XElement(MainNs + "sst", new XElement(MainNs + "si",
            new XElement(MainNs + "r", new XElement(MainNs + "t", "狐狸说：")),
            new XElement(MainNs + "r", new XElement(MainNs + "t", "你好\n第二行")))));
        var rows = DesignerConfigTable.Read(Workbook("shared.xlsx", doc, shared));
        Require(rows[0].Label == "狐狸说：你好\n第二行", "sharedStrings 富文本拼接不正确。");
    }
    private static void XlsxLongId()
    {
        var rows = DesignerConfigTable.Read(Workbook("long-id.xlsx", ConfigSheet()));
        Require(rows[0].ObjectId == Values()[7], "inlineStr 长 ID 精度丢失。");
    }
    private static void XlsxLongStrId()
    {
        var rows = DesignerConfigTable.Read(Workbook("long-str-id.xlsx", ConfigSheet(row => SetRaw(At(row, 7), "str", Values()[7]))));
        Require(rows[0].ObjectId == Values()[7], "t=str 长 ID 精度丢失。");
    }
    private static int CompareWorkbook(string workbook, string csv)
    {
        try
        {
            var source = DesignerConfigTable.Read(csv);
            var actual = DesignerConfigTable.Read(workbook);
            var expectedByKey = source.ToDictionary(r => r.Key, StringComparer.Ordinal);
            var actualByKey = actual.ToDictionary(r => r.Key, StringComparer.Ordinal);
            int mismatches = 0, normalizedNumbers = 0, longIds = 0, emptyStrings = 0, multilineStrings = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in actual)
            {
                if (!expectedByKey.TryGetValue(row.Key, out var original))
                { if (mismatches++ < 30) Console.WriteLine("MISMATCH extra key " + row.Key); continue; }
                seen.Add(row.Key);
                if (row.ObjectId.Length >= 16) longIds++;
                if (row.ValueType == "String" && original.CurrentValue == "") emptyStrings++;
                if (row.ValueType == "String" && (original.CurrentValue.Contains("\n") || original.CurrentValue.Contains("\r"))) multilineStrings++;
                for (int i = 0; i < original.Cells.Length; i++)
                {
                    if (original.Cells[i] == row.Cells[i]) continue;
                    if ((i == 2 || i == 3) && EquivalentValue(row.ValueType, original.Cells[i], row.Cells[i])) { normalizedNumbers++; continue; }
                    if ((i == 12 || i == 13) && EquivalentNumber(original.Cells[i], row.Cells[i])) { normalizedNumbers++; continue; }
                    if (mismatches++ < 30) Console.WriteLine("MISMATCH " + row.Key + " column=" + DesignerConfigRow.Headers[i] + " expected=" + EscapeConsole(original.Cells[i]) + " actual=" + EscapeConsole(row.Cells[i]));
                }
                if (row.HasTextChange && !EquivalentValue(row.ValueType, row.NewValue, row.CurrentValue))
                    if (mismatches++ < 30) Console.WriteLine("MISMATCH initial table contains semantic change " + row.Key);
            }
            foreach (var missing in expectedByKey.Keys.Where(k => !seen.Contains(k)))
                if (mismatches++ < 30) Console.WriteLine("MISMATCH missing key " + missing);
            Console.WriteLine("WORKBOOK_COMPARE source=" + source.Count + " workbook=" + actual.Count + " unique=" + actualByKey.Count + " mismatches=" + mismatches + " normalizedNumericCells=" + normalizedNumbers + " longIdRows=" + longIds + " emptyStringRows=" + emptyStrings + " multilineStringRows=" + multilineStrings);
            return mismatches == 0 && source.Count == actual.Count ? 0 : 1;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static string EscapeConsole(string value) => value.Replace("\r", "\\r").Replace("\n", "\\n");
    private static bool EquivalentNumber(string left, string right)
    {
        return double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) &&
            double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out double b) &&
            !double.IsNaN(a) && !double.IsNaN(b) && !double.IsInfinity(a) && !double.IsInfinity(b) &&
            (a == b || (float)a == (float)b);
    }
    private static bool EquivalentValue(string type, string left, string right)
    {
        if (left == right) return true;
        if (type == "Float") return EquivalentNumber(left, right);
        if (type == "Integer" || type == "Enum") return long.TryParse(left, NumberStyles.Integer, CultureInfo.InvariantCulture, out long a) && long.TryParse(right, NumberStyles.Integer, CultureInfo.InvariantCulture, out long b) && a == b;
        if (type == "Boolean") return string.Equals(left, right, StringComparison.OrdinalIgnoreCase) || (left == "1" && right == "true") || (left == "0" && right == "false");
        return false;
    }
    private static void XlsxEscapedText()
    {
        const string encoded = "中文_x000D__x000A_第二行_x005F_x000D__xD83D__xDE00_";
        const string expected = "中文\r\n第二行_x000D_\uD83D\uDE00";
        var doc = ConfigSheet(row => At(row, 2).Element(MainNs + "is").Element(MainNs + "t").Value = encoded);
        var rows = DesignerConfigTable.Read(Workbook("escaped-inline.xlsx", doc));
        Require(rows[0].NewValue == expected, "inlineStr OpenXML 字符逃逸不正确。");
        doc = ConfigSheet(row => SetRaw(At(row, 2), "s", "0"));
        var shared = new XDocument(new XElement(MainNs + "sst", new XElement(MainNs + "si", new XElement(MainNs + "t", encoded))));
        rows = DesignerConfigTable.Read(Workbook("escaped-shared.xlsx", doc, shared));
        Require(rows[0].NewValue == expected, "sharedStrings OpenXML 字符逃逸不正确。");
    }
    private static void XlsxNumericLongId() => Reject(() => DesignerConfigTable.Read(Workbook("numeric-id.xlsx", ConfigSheet(row => SetRaw(At(row, 7), "n", "9223372036854775806")))));
    private static void XlsxFormula() => Reject(() => DesignerConfigTable.Read(Workbook("formula.xlsx", ConfigSheet(row => At(row, 2).Add(new XElement(MainNs + "f", "1+1"))))));
    private static void XlsxErrorCell() => Reject(() => DesignerConfigTable.Read(Workbook("error.xlsx", ConfigSheet(row => SetRaw(At(row, 2), "e", "#VALUE!")))));
    private static void XlsxInvalidSharedIndex() => Reject(() => DesignerConfigTable.Read(Workbook("bad-shared.xlsx", ConfigSheet(row => SetRaw(At(row, 1), "s", "42")))));
    private static void XlsxNoConfigSheet()
    {
        var doc = ConfigSheet();
        doc.Descendants(MainNs + "row").First().Elements().First().Element(MainNs + "is").Element(MainNs + "t").Value = "坏表头";
        Reject(() => DesignerConfigTable.Read(Workbook("bad-table.xlsx", doc)));
    }
    private static void XlsxMissingRelationships()
    {
        string path = Workbook("missing-rels.xlsx", ConfigSheet());
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update)) zip.GetEntry("xl/_rels/workbook.xml.rels").Delete();
        Reject(() => DesignerConfigTable.Read(path));
    }
    private static void XlsxDtd()
    {
        string path = Workbook("dtd.xlsx", ConfigSheet());
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            zip.GetEntry("xl/worksheets/config.xml").Delete();
            using (var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/config.xml").Open()))
                writer.Write("<!DOCTYPE worksheet [<!ENTITY a '不允许实体'>]><worksheet>&a;</worksheet>");
        }
        Reject(() => DesignerConfigTable.Read(path));
    }
}
