using System;
using System.IO;
using UnityEngine;

namespace Perception.World
{
    /// <summary>三个本地 JSON 槽位；先写临时文件，再替换正式文件并保留上一份备份。</summary>
    public sealed class SaveRepository
    {
        public const int SlotCount = 3;
        private readonly string _directory;
        public SaveRepository(string directory) => _directory = directory;
#if UNITY_EDITOR
        // 编辑器回归使用独立临时目录，禁止读写玩家正式槽位。
        public static string EditorTestDirectory { get; set; }
#endif
        public static SaveRepository Local
        {
            get
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(EditorTestDirectory)) return new SaveRepository(EditorTestDirectory);
#endif
                return new SaveRepository(Path.Combine(Application.persistentDataPath, "Saves"));
            }
        }
        private string FilePath(int slot) => Path.Combine(_directory, "slot-" + slot + ".json");
        public bool Exists(int slot) => ValidSlot(slot) && (File.Exists(FilePath(slot)) || File.Exists(FilePath(slot) + ".bak"));
        private static bool ValidSlot(int slot) => slot >= 1 && slot <= SlotCount;

        public bool TryRead(int slot, out SaveData data, out string message)
        {
            data = null;
            message = "空存档";
            if (!ValidSlot(slot)) { message = "无效存档槽"; return false; }
            if (ReadFile(FilePath(slot), slot, out data)) { message = ""; return true; }
            if (ReadFile(FilePath(slot) + ".bak", slot, out data)) { message = "已恢复备份"; return true; }
            if (Exists(slot)) message = "存档损坏或版本不兼容";
            return false;
        }

        private static bool ReadFile(string path, int slot, out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                var candidate = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (candidate == null || candidate.Version != 1 || candidate.Slot != slot ||
                    string.IsNullOrEmpty(candidate.ScenePath) || string.IsNullOrEmpty(candidate.CheckpointId) ||
                    candidate.Objects == null || (candidate.UnlockedSenses & ~15) != 0 ||
                    !DateTime.TryParse(candidate.SavedUtc, out _)) return false;
                foreach (var item in candidate.Objects) if (item == null || string.IsNullOrEmpty(item.Id)) return false;
                data = candidate;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            { return false; }
        }

        public bool TryWrite(SaveData data, out string message)
        {
            message = "";
            if (data == null || !ValidSlot(data.Slot) || string.IsNullOrEmpty(data.CheckpointId))
            { message = "尚未找到有效检查点"; return false; }
            try
            {
                Directory.CreateDirectory(_directory);
                string path = FilePath(data.Slot);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
                if (!ReadFile(temporary, data.Slot, out _)) { message = "存档校验失败"; return false; }
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
                message = "已保存到存档 " + data.Slot;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            { message = "保存失败，请检查磁盘空间和写入权限"; Debug.LogWarning(message + "：" + error.Message); return false; }
        }
    }
}
