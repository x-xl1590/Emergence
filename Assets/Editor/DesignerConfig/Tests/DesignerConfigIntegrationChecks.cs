#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.Configuration.EditorTools.Tests
{
    /// <summary>显式 batch 入口：只创建/清理随机临时验证资产，禁止修改正式玩法资产。</summary>
    public static class DesignerConfigIntegrationChecks
    {
        [Serializable] private sealed class Result
        {
            public bool passed;
            public string temporaryAssetRoot;
            public string error;
            public string[] checks;
            public string[] backupDirectories;
        }
        private static readonly List<string> Checks = new List<string>();
        private static readonly List<string> Backups = new List<string>();
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static void Run()
        {
            Checks.Clear(); Backups.Clear();
            string root = "Assets/__DesignerConfigVerification_" + Guid.NewGuid().ToString("N");
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string absoluteRoot = Path.GetFullPath(Path.Combine(projectRoot, root));
            if (!absoluteRoot.StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("测试路径越出本项目 Assets。");
            string reportPath = Environment.GetEnvironmentVariable("PERCEPTION_CONFIG_VERIFY_REPORT");
            if (string.IsNullOrEmpty(reportPath)) reportPath = Path.Combine(projectRoot, "Tools/Documentation/DesignerConfigIntegrationResult.json");
            var result = new Result { temporaryAssetRoot = root };
            Scene scene = default;
            string secondPath = root + "/Second.asset";
            FileAttributes originalAttributes = FileAttributes.Normal;
            bool changedAttributes = false;
            try
            {
                Require(Application.isBatchMode, "此隔离夹具仅允许 batchmode，避免改变交互编辑器当前场景布局。");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("原场景有未保存改动，验证不启动。");
                AssetDatabase.CreateFolder("Assets", root.Substring("Assets/".Length));
                string firstPath = root + "/First.asset";
                var first = ScriptableObject.CreateInstance<DesignerConfigFixture>();
                var second = ScriptableObject.CreateInstance<DesignerConfigFixture>();
                AssetDatabase.CreateAsset(first, firstPath); AssetDatabase.CreateAsset(second, secondPath);
                AssetDatabase.SaveAssetIfDirty(first); AssetDatabase.SaveAssetIfDirty(second);
                // batch 启动可能只有干净的 Untitled 场景，Unity 不允许在它旁边创建 Additive 场景。
                bool hasUntitled = Enumerable.Range(0, SceneManager.sceneCount).Any(i => string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path));
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, hasUntitled ? NewSceneMode.Single : NewSceneMode.Additive);
                Require(EditorSceneManager.SaveScene(scene, root + "/ProbeScene.unity"), "临时空场景保存失败。");
                string clipPath = root + "/Probe.wav";
                WriteWave(Path.Combine(projectRoot, clipPath));
                AssetDatabase.ImportAsset(clipPath, ImportAssetOptions.ForceSynchronousImport);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                Require(clip != null, "测试 WAV 未导入为 AudioClip。");
                // NewScene 的资源回收可销毁刚才创建的托管句柄，按磁盘资产重新取当前对象。
                first = AssetDatabase.LoadAssetAtPath<DesignerConfigFixture>(firstPath);
                second = AssetDatabase.LoadAssetAtPath<DesignerConfigFixture>(secondPath);
                Require(first != null && second != null, "测试配置资产未能重新加载。");
                byte[] firstBaseline = File.ReadAllBytes(Path.Combine(projectRoot, firstPath));
                byte[] secondBaseline = File.ReadAllBytes(Path.Combine(projectRoot, secondPath));

                var noChange = Row(first, firstPath, "_speed", "Float", "2", "2");
                var report = DesignerConfigBackend.Apply(new[] { noChange });
                Require(report.Errors.Count == 0 && report.ChangedCount == 0 && !report.Applied, "无修改往返不应写入。");
                Require(File.ReadAllBytes(Path.Combine(projectRoot, firstPath)).SequenceEqual(firstBaseline), "无修改往返改变磁盘文件。");
                Pass("无修改 Apply 为零且文件字节不变");

                var invalidRange = Row(first, firstPath, "_speed", "Float", "2", "-1");
                invalidRange.Cells[12] = ""; invalidRange.Cells[13] = "";
                var validSecond = Row(second, secondPath, "_gain", "Float", ".5", ".7");
                report = DesignerConfigBackend.Apply(new[] { validSecond, invalidRange });
                Require(!report.Applied && report.Errors.Count > 0, "删除表中 Min 后非法值应整批拒绝。");
                BaselinesUnchanged(projectRoot, firstPath, secondPath, firstBaseline, secondBaseline);
                Pass("真实 Min 不可被表格放宽，合法加非法混合批次均未落盘");

                report = DesignerConfigBackend.Apply(new[] { Row(first, firstPath, "_speed", "Float", "2", "3"), Row(first, firstPath, "_speed", "Float", "2", "4") });
                Require(!report.Applied && report.Errors.Count > 0, "重复 Key 应拒绝。");
                BaselinesUnchanged(projectRoot, firstPath, secondPath, firstBaseline, secondBaseline);
                Pass("重复 Key 整批拒绝且字节不变");
                report = DesignerConfigBackend.Apply(new[] { Row(first, firstPath, "_speed", "Float", "1", "3") });
                Require(!report.Applied && report.Errors.Count > 0, "旧值过期应拒绝。");
                Pass("旧值过期拒绝");

                var dirtyObject = new GameObject("temporary dirty-scene probe");
                SceneManager.MoveGameObjectToScene(dirtyObject, scene);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(scene.isDirty, "未能建立脏场景夹具。");
                report = DesignerConfigBackend.Validate(new[] { noChange });
                Require(report.Errors.Count > 0, "脏场景未被保护。");
                Object.DestroyImmediate(dirtyObject);
                Require(EditorSceneManager.SaveScene(scene), "临时场景清理保存失败。");
                Pass("脏场景保护拒绝操作，原场景未保存或覆盖");

                string secondAbsolute = Path.Combine(projectRoot, secondPath);
                originalAttributes = File.GetAttributes(secondAbsolute);
                File.SetAttributes(secondAbsolute, originalAttributes | FileAttributes.ReadOnly); changedAttributes = true;
                report = DesignerConfigBackend.Apply(new[] { Row(first, firstPath, "_speed", "Float", "2", "3"), validSecond });
                File.SetAttributes(secondAbsolute, originalAttributes); changedAttributes = false;
                Require(!report.Applied && report.Errors.Count > 0, "只读目标应预检拒绝。");
                BaselinesUnchanged(projectRoot, firstPath, secondPath, firstBaseline, secondBaseline);
                Pass("第二目标只读时第一目标也未落盘");

                int saveOrdinal = 0;
                report = DesignerConfigBackend.Apply(new[] { Row(first, firstPath, "_speed", "Float", "2", "3"), validSecond }, path =>
                {
                    saveOrdinal++;
                    if (saveOrdinal == 2) throw new IOException("隔离验证：模拟第二个资产保存前 I/O 失败。");
                });
                RememberBackup(report);
                Require(saveOrdinal == 2 && !report.Applied && report.Errors.Count > 0, "未执行真实中途故障回滚路径。");
                BaselinesUnchanged(projectRoot, firstPath, secondPath, firstBaseline, secondBaseline);
                first = AssetDatabase.LoadAssetAtPath<DesignerConfigFixture>(firstPath);
                second = AssetDatabase.LoadAssetAtPath<DesignerConfigFixture>(secondPath);
                Require(first != null && first._speed == 2f && second != null && second._gain == .5f, "回滚后内存/重载状态不一致。");
                Pass("第一资产保存后第二资产故障，磁盘备份恢复两文件且重载值正确");

                string clipReference = Reference(clip);
                var changes = new[]
                {
                    Row(first, firstPath, "_speed", "Float", "2", "3.5"),
                    Row(first, firstPath, "_enabled", "Boolean", "true", "false"),
                    Row(first, firstPath, "_text", "String", first._text, "新第一行\r\n新第二行，\"完整\""),
                    Row(first, firstPath, "_flags", "Enum", "1", "Vision, Smell"),
                    Row(first, firstPath, "_flagsArray.Array.data[0]", "Enum", "2", "6"),
                    Row(first, firstPath, "_vector.x", "Float", "1", "9.25"),
                    Row(first, firstPath, "_clip", "ObjectReference", "null", clipReference)
                };
                report = DesignerConfigBackend.Apply(changes); RememberBackup(report);
                Require(report.Applied && report.Errors.Count == 0 && report.ChangedCount == 7, "合法批次未完整应用：" + string.Join(";", report.Errors));
                VerifyWritten(first, clip);
                Require(File.ReadAllBytes(Path.Combine(report.BackupPath, firstPath)).SequenceEqual(firstBaseline), "备份不是写入前原文件。");
                Pass("合法数值/布尔/多行/Flags/数组/单轴/音频引用批次保存成功，备份为原字节");

                Undo.PerformUndo();
                Require(first._speed == 2f && first._enabled && first._text == "原第一行\r\n原第二行" && first._flags == FixtureSenses.Vision && first._clip == null && first._vector == new Vector3(1, 2, 3), "仍加载对象的 Undo 未恢复原配置。");
                AssetDatabase.SaveAssetIfDirty(first);
                Pass("仍加载 ScriptableObject 的 Undo 恢复原配置");
                report = DesignerConfigBackend.Apply(changes); RememberBackup(report);
                Require(report.Applied && report.Errors.Count == 0, "Undo 后重新应用失败：" + string.Join(";", report.Errors));
                Resources.UnloadAsset(first);
                AssetDatabase.ImportAsset(firstPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                first = AssetDatabase.LoadAssetAtPath<DesignerConfigFixture>(firstPath);
                VerifyWritten(first, clip);
                Pass("卸载并强制重载资产后配置/另一向量轴/音频均正确");
                report = DesignerConfigBackend.Apply(new[] { Row(first, firstPath, "_clip", "ObjectReference", clipReference, "null") });
                RememberBackup(report);
                Require(report.Applied && report.Errors.Count == 0 && first._clip == null, "音频引用清空失败。");
                Pass("AudioClip 资产引用可明确清为 null");
                result.passed = true;
            }
            catch (Exception error) { result.error = error.ToString(); Debug.LogError("CONFIG_INTEGRATION_FAILED " + error); }
            finally
            {
                if (changedAttributes && File.Exists(Path.Combine(projectRoot, secondPath))) File.SetAttributes(Path.Combine(projectRoot, secondPath), originalAttributes);
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                // 只删除本轮随机路径；先验证绝对位置与规范前缀，禁止清理其它 Assets。
                if (root.StartsWith("Assets/__DesignerConfigVerification_", StringComparison.Ordinal) &&
                    root.Length == "Assets/__DesignerConfigVerification_".Length + 32 &&
                    absoluteRoot.StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    if (AssetDatabase.IsValidFolder(root)) AssetDatabase.DeleteAsset(root);
                }
                result.checks = Checks.ToArray(); result.backupDirectories = Backups.Distinct().ToArray();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
                File.WriteAllText(reportPath, JsonUtility.ToJson(result, true), new System.Text.UTF8Encoding(true));
            }
            Debug.Log("CONFIG_INTEGRATION_RESULT passed=" + result.passed + " checks=" + Checks.Count + " report=" + reportPath);
            if (!result.passed && Application.isBatchMode) EditorApplication.Exit(1);
        }
        private static void Require(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }
        private static void Pass(string message) { Checks.Add(message); Debug.Log("CONFIG_INTEGRATION_PASS " + message); }
        private static void RememberBackup(DesignerConfigReport report) { if (!string.IsNullOrEmpty(report.BackupPath)) Backups.Add(report.BackupPath); }
        private static void BaselinesUnchanged(string projectRoot, string first, string second, byte[] firstBytes, byte[] secondBytes)
        {
            Require(File.ReadAllBytes(Path.Combine(projectRoot, first)).SequenceEqual(firstBytes), "第一目标文件发生部分落盘。");
            Require(File.ReadAllBytes(Path.Combine(projectRoot, second)).SequenceEqual(secondBytes), "第二目标文件发生部分落盘。");
        }
        private static DesignerConfigRow Row(Object target, string assetPath, string property, string type, string current, string desired)
        {
            Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string _, out long id), "测试对象没有稳定 local fileID。");
            return new DesignerConfigRow(new[] { "隔离验证", property, desired, current, "", "", assetPath, id.ToString(Invariant), target.name,
                target.GetType().Name, property, type, "", "", "isolated editor verification" }, "隔离验证");
        }
        private static string Reference(Object target)
        {
            Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string guid, out long id), "测试音频没有稳定身份。");
            return "asset:" + guid + ":" + id.ToString(Invariant);
        }
        private static void VerifyWritten(DesignerConfigFixture first, AudioClip clip)
        {
            Require(first != null && first._speed == 3.5f && !first._enabled && first._text == "新第一行\r\n新第二行，\"完整\"" &&
                first._flags == (FixtureSenses.Vision | FixtureSenses.Smell) && first._flagsArray[0] == (FixtureSenses.Hearing | FixtureSenses.Touch) &&
                first._vector == new Vector3(9.25f, 2f, 3f) && first._clip == clip, "保存/重载字段值或未修改的向量轴不正确。");
        }
        private static void WriteWave(string path)
        {
            const int samples = 2205, rate = 44100;
            using (var stream = File.Create(path))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                for (int i = 0; i < samples; i++) writer.Write((short)0);
            }
        }
    }
}
#endif
