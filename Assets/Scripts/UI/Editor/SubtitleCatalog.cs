using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTools
{
    // 只索引原组件的序列化字段；不创建第二套字幕数据，不参与游戏运行。
    public static class SubtitleCatalog
    {
        public sealed class Entry
        {
            public MonoBehaviour Target;
            public string PropertyPath, Label, Category, ObjectPath, SearchText;
            public string Preview;
            public int LineCount;
            public bool Empty;
        }

        private static readonly Dictionary<string, string[]> ExtraFields = new Dictionary<string, string[]>
        {
            { "SingingNpc", new[] { "_displayName", "_dialogue", "_lines" } },
            { "DialogueFlow", new[] { "_playerName" } },
            { "FactoryArrivalStory", new[] { "_lines", "_title" } },
            { "FirstRainHitHint", new[] { "_line" } },
            { "OpeningPrelude", new[] { "_hintText", "_visionOffHint", "_visionOnHint" } },
            { "EndingView", new[] { "_deathQuestions", "_stageMessages", "_trueTitle", "_partialTitle", "_noneTitle", "_chooseHeading", "_confirmHeading" } }
        };

        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "_text", "字幕正文" }, { "_lines", "对白列表" }, { "_dialogue", "旧版备用对白" },
            { "_displayName", "NPC 名称" }, { "_playerName", "主角名称" },
            { "_diagnostics", "开场诊断" }, { "_narration", "开场独白" },
            { "_hintText", "开场操作提示" }, { "_visionOffHint", "关闭视觉提示" }, { "_visionOnHint", "开启视觉提示" },
            { "_burstMessages", "视觉觉醒旁白" }, { "_handsMessage", "看到双手" },
            { "_comicLightMessage", "漫画光点旁白" }, { "_comicCourtyardMessage", "漫画庭院旁白" },
            { "_afterVisionMessages", "视觉 CG 后黑场旁白" }, { "_unlockMessages", "感官拾取字幕" },
            { "_messages", "转场字幕" }, { "_deathText", "检查点死亡提示" },
            { "_defaultDeathText", "默认死亡提示" }, { "_projectileDeathText", "弹幕死亡提示" },
            { "_stoneAngelDeathText", "石天使死亡提示" }, { "_snowGuardDeathText", "雪地守卫死亡提示" },
            { "_snowLostDeathText", "雪地迷失死亡提示" }, { "_snowLostHint", "雪地迷失引导" },
            { "_verses", "吟唱字幕" }, { "_title", "章节标题" }, { "_line", "独白" },
            { "_introduction", "结局入场旁白" }, { "_introductionContinuation", "结局入场续文" },
            { "_deathNarrations", "结局死亡旁白" }, { "_deathQuestions", "坚持时的提问" },
            { "_deathDescription", "死亡说明" }, { "_stageMessages", "阶段字幕" },
            { "_emptyWalk", "失去所有感官" }, { "_birth", "诞生字幕" },
            { "_trueTitle", "真结局标题" }, { "_partialTitle", "普通结局标题" }, { "_noneTitle", "无我结局标题" },
            { "_trueDescription", "真结局说明" }, { "_partialDescription", "普通结局说明" }, { "_noneDescription", "无我结局说明" },
            { "_arrivalInstruction", "结局入场提示" }, { "_chooseHeading", "放弃感官提问" },
            { "_confirmHeading", "放弃确认标题" }, { "_chooseDescription", "放弃说明" },
            { "_confirmDescription", "放弃确认说明" }, { "_pauseDescription", "暂停说明" },
            { "_firstHint", "雪人首次提示" }, { "_secondHint", "雪人第二次提示" }, { "_thirdHint", "雪人第三次提示" }
        };

        public static List<Entry> Scan()
        {
            var result = new List<Entry>();
            var seen = new HashSet<int>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                foreach (var root in scene.GetRootGameObjects()) ScanRoot(root, seen, result);
            }
            // Prefab Mode 中同样可编辑；保存仍走 Unity 的 Prefab 工作流。
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) ScanRoot(stage.prefabContentsRoot, seen, result);
            return result.OrderBy(e => e.Target.gameObject.scene.name).ThenBy(e => e.ObjectPath).ToList();
        }

        private static void ScanRoot(GameObject root, HashSet<int> seen, List<Entry> result)
        {
            foreach (var target in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (target == null || !seen.Add(target.GetInstanceID()) ||
                    !(target.GetType().Namespace ?? "").StartsWith("Perception", StringComparison.Ordinal)) continue;
                using (var serialized = new SerializedObject(target))
                {
                    var property = serialized.GetIterator();
                    bool enterChildren = true;
                    while (property.NextVisible(enterChildren))
                    {
                        enterChildren = false;
                        if (!IsTextRoot(target.GetType(), property.name)) continue;
                        var entry = new Entry
                        {
                            Target = target, PropertyPath = property.propertyPath,
                            Label = Label(target.GetType(), property.name), Category = Category(target.GetType().Name),
                            ObjectPath = ObjectPath(target.transform)
                        };
                        Refresh(entry, property);
                        result.Add(entry);
                    }
                }
            }
        }

        public static FieldInfo FindField(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        public static bool IsTextRoot(Type type, string name)
        {
            var field = FindField(type, name);
            if (field == null) return false;
            bool explicitField = ExtraFields.TryGetValue(type.Name, out var fields) && fields.Contains(name);
            if (field.FieldType == typeof(string) || field.FieldType == typeof(string[]))
                return explicitField || field.IsDefined(typeof(TextAreaAttribute), true) || field.IsDefined(typeof(MultilineAttribute), true);
            // DialogueLine / BirthMoment 等结构只读取其中的文字，不扫描引用对象。
            var elementType = field.FieldType.IsArray ? field.FieldType.GetElementType() : null;
            return elementType != null && !typeof(UnityEngine.Object).IsAssignableFrom(elementType) &&
                elementType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Any(f => f.FieldType == typeof(string) && f.IsDefined(typeof(TextAreaAttribute), true));
        }

        public static string Label(Type type, string fieldName)
        {
            if (Labels.TryGetValue(fieldName, out string label)) return label;
            var tooltip = FindField(type, fieldName)?.GetCustomAttribute<TooltipAttribute>();
            return tooltip != null ? tooltip.tooltip : ObjectNames.NicifyVariableName(fieldName);
        }

        private static string Category(string type)
        {
            if (type.StartsWith("Ending")) return "结局";
            if (type.StartsWith("Opening")) return "开场";
            if (type.Contains("Death") || type == "RespawnHint") return "死亡提示";
            if (type.Contains("Npc") || type.Contains("Dialogue") || type.Contains("Snowman") || type.Contains("FoxStory")) return "NPC 与对白";
            if (type == "SensePickup") return "感官拾取";
            if (type.Contains("Cg") || type.Contains("Comic") || type.Contains("Transition") || type.Contains("Entrance")) return "CG 与转场";
            return "关卡旁白与提示";
        }

        public static string ObjectPath(Transform transform)
        {
            string path = transform.name;
            while (transform.parent != null) { transform = transform.parent; path = transform.name + "/" + path; }
            return path;
        }

        public static List<SerializedProperty> TextLeaves(SerializedProperty root)
        {
            var result = new List<SerializedProperty>();
            if (root.propertyType == SerializedPropertyType.String) { result.Add(root.Copy()); return result; }
            var cursor = root.Copy();
            var end = root.GetEndProperty();
            while (cursor.NextVisible(true) && !SerializedProperty.EqualContents(cursor, end))
                if (cursor.propertyType == SerializedPropertyType.String) result.Add(cursor.Copy());
            return result;
        }

        public static void Refresh(Entry entry, SerializedProperty property)
        {
            var values = TextLeaves(property).Select(p => p.stringValue ?? "").ToArray();
            entry.LineCount = values.Length;
            entry.Empty = values.All(string.IsNullOrWhiteSpace);
            entry.Preview = string.Join(" / ", values.Where(v => !string.IsNullOrWhiteSpace(v))).Replace('\n', ' ').Replace('\r', ' ');
            entry.SearchText = entry.Target.gameObject.scene.name + " " + entry.ObjectPath + " " +
                entry.Target.GetType().Name + " " + entry.Label + " " + entry.PropertyPath + " " + entry.Preview;
        }

        public static string ContextNote(Entry entry)
        {
            string type = entry.Target.GetType().Name;
            if (type == "SingingNpc")
                return "NPC 可能优先使用同对象的剧情分支 / 嗅觉对白；Lines 非空时，旧版 Dialogue 只是备用。请结合原组件条件查看。";
            if (type == "DialogueTrigger") return "剧情记录对象可能由代码主动调用；对象或碰撞体禁用不一定表示台词废弃。";
            if (type == "RespawnTransition") return "字幕用于进入该检查点的转场。是否播放仍由原 Play Transition 和关卡流程决定。";
            return "文字留空的含义由原组件决定；有些会跳过，有些会回退默认提示。此窗口不改变触发条件。";
        }

        public static bool CanResize(Entry entry)
        {
            // 与阶段/感官一一对应的固定列表保持长度，避免改变程序索引语义。
            if (entry.Target.GetType().Name == "EndingView") return false;
            return entry.PropertyPath != "_verses";
        }

        public static string ExportCsv(IEnumerable<Entry> entries)
        {
            var output = new StringBuilder("场景,分类,对象路径,组件,字幕组,字段,原文\r\n");
            foreach (var entry in entries)
            {
                if (entry.Target == null) continue;
                using (var serialized = new SerializedObject(entry.Target))
                {
                    var root = serialized.FindProperty(entry.PropertyPath);
                    if (root == null) continue;
                    foreach (var leaf in TextLeaves(root))
                        output.AppendLine(string.Join(",", new[] { entry.Target.gameObject.scene.path, entry.Category,
                            ObjectPath(entry.Target.transform), entry.Target.GetType().Name, entry.Label, leaf.propertyPath, leaf.stringValue }.Select(CsvCell)));
                }
            }
            return output.ToString();
        }

        private static string CsvCell(string value)
        {
            value = value ?? "";
            // 导出供 Excel 阅读，不允许台词被当作公式执行。
            if (value.Length > 0 && "=+-@\t\r".IndexOf(value[0]) >= 0) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static void MarkChanged(MonoBehaviour target)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        }

        public static string BackupScene(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path)) return null;
            string destination = Path.Combine("Logs", "SubtitleManager", "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), scene.path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(scene.path, destination, false);
            return Path.GetFullPath(destination);
        }
    }
}
