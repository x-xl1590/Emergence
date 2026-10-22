// 只执行后端纯托管的字段/枚举/attribute辅助函数；不启动Unity、不实例化Unity对象。
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Perception.Configuration.EditorTools;
using UnityEngine;

internal static class DesignerConfigSemanticChecks
{
    [Flags] private enum FourSenses { None = 0, Vision = 1, Hearing = 2, Touch = 4, Smell = 8, All = 15 }
    private enum PlainChoice { First = 0, Third = 3 }
    // 字段只供反射解析；不创建实例，不需要运行时赋值。
#pragma warning disable 0649, 0169
    private class ParentProbe { private FourSenses _inherited; }
    private class Probe : ParentProbe
    {
        public FourSenses _flags;
        public FourSenses[] _flagsArray;
        public PlainChoice _choice;
        public AudioClip[] _clips;
        [Min(0.5f)] public float _minimum;
        [Range(0.2f, 0.8f)] public float _range;
        [Min(0.4f), Range(0.2f, 0.8f)] public float _intersection;
    }
#pragma warning restore 0649, 0169
    private static int _passed;
    public static int Main(string[] args)
    {
        string editorData = args[0];
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            foreach (string directory in new[] { Path.Combine(editorData, "Managed"), Path.Combine(editorData, "Managed", "UnityEngine") })
            {
                string path = Path.Combine(directory, name.Name + ".dll");
                if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
            }
            return null;
        };
        return RunChecks();
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int RunChecks()
    {
        try
        {
            Check("Flags 接受组合值而非枚举序号", () => Invoke("ValidateEnum", typeof(Probe), "_flags", 3));
            Check("Flags 拒绝未定义位", () => Reject(() => Invoke("ValidateEnum", typeof(Probe), "_flags", 16)));
            Check("Flags 拒绝负值非法位", () => Reject(() => Invoke("ValidateEnum", typeof(Probe), "_flags", -1)));
            Check("非 Flags 拒绝枚举空洞", () => Reject(() => Invoke("ValidateEnum", typeof(Probe), "_choice", 1)));
            Check("数组枚举按真实元素类型校验", () => Invoke("ValidateEnum", typeof(Probe), "_flagsArray.Array.data[0]", 5));
            Check("数组音频引用解析为AudioClip元素", () => Require((Type)Invoke("FindFieldType", typeof(Probe), "_clips.Array.data[0]") == typeof(AudioClip), "数组元素类型错误。"));
            Check("继承的private序列化字段可找到", () => Require((Type)Invoke("FindFieldType", typeof(Probe), "_inherited") == typeof(FourSenses), "继承字段解析失败。"));
            Check("命名Flags组合解析为真实位值", NamedFlags);
            Check("Min从真实attribute读取", () => Bounds("_minimum", 0.5, null));
            Check("Range从真实attribute读取", () => Bounds("_range", 0.2, 0.8));
            Check("Min与Range取交集", () => Bounds("_intersection", 0.4, 0.8));
            const string guid = "1234567890abcdef1234567890abcdef";
            const string validGlobal = "global:GlobalObjectId_V1-2-1234567890abcdef1234567890abcdef-18446744073709551615-18446744073709551615";
            Check("本地signed ID完整接受", () => Invoke("ValidateObjectIdentifier", "9223372036854775807", guid));
            Check("本地negative ID完整接受", () => Invoke("ValidateObjectIdentifier", "-9223372036854775808", guid));
            Check("本地unsigned最大ID完整接受", () => Invoke("ValidateObjectIdentifier", "18446744073709551615", guid));
            Check("ObjectId拒绝零", () => Reject(() => Invoke("ValidateObjectIdentifier", "0", guid)));
            Check("ObjectId拒绝科学计数法", () => Reject(() => Invoke("ValidateObjectIdentifier", "9.223E+18", guid)));
            Check("完整GlobalID支持ulong最大值", () => Invoke("ValidateObjectIdentifier", validGlobal, guid));
            Check("GlobalID拒绝错版本", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal.Replace("_V1", "_V2"), guid)));
            Check("GlobalID拒绝非法类型", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal.Replace("_V1-2-", "_V1-0-"), guid)));
            Check("GlobalID拒绝跨资产GUID", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")));
            Check("GlobalID拒绝非hex GUID", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal.Replace("1234567890abcdef1234567890abcdef", "1234567890abcdef1234567890abcdeg"), guid)));
            Check("GlobalID拒绝额外片段", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal + "-1", guid)));
            Check("GlobalID拒绝零targetID", () => Reject(() => Invoke("ValidateObjectIdentifier", "global:GlobalObjectId_V1-2-" + guid + "-0-1", guid)));
            Check("GlobalID拒绝ulong溢出", () => Reject(() => Invoke("ValidateObjectIdentifier", validGlobal + "0", guid)));
            Console.WriteLine("PASS " + _passed + " semantic checks; no Unity process launched.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static object Invoke(string name, params object[] values)
    {
        return typeof(DesignerConfigBackend).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, values);
    }
    private static void NamedFlags()
    {
        object[] args = { typeof(Probe), "_flags", "Vision, Smell", 0 };
        bool accepted = (bool)typeof(DesignerConfigBackend).GetMethod("TryNamedEnum", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
        Require(accepted && (int)args[3] == 9, "命名Flags不能按位组合。");
    }
    private static void Bounds(string fieldName, double? expectedMin, double? expectedMax)
    {
        FieldInfo field = typeof(Probe).GetField(fieldName);
        object[] args = { field, null, null };
        typeof(DesignerConfigBackend).GetMethod("GetDeclaredBounds", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
        Compare((double?)args[1], expectedMin);
        Compare((double?)args[2], expectedMax);
    }
    private static void Compare(double? actual, double? expected)
    {
        Require(actual.HasValue == expected.HasValue && (!actual.HasValue || Math.Abs(actual.Value - expected.Value) < 0.000001), "Attribute范围不一致。");
    }
    private static void Check(string name, Action run) { run(); _passed++; Console.WriteLine("PASS " + name); }
    private static void Require(bool condition, string detail) { if (!condition) throw new InvalidOperationException(detail); }
    private static void Reject(Action run)
    {
        bool rejected = false;
        try { run(); }
        catch (TargetInvocationException error) when (error.InnerException is FormatException || error.InnerException is InvalidOperationException) { rejected = true; }
        Require(rejected, "应拒绝非法枚举值。");
    }
}
