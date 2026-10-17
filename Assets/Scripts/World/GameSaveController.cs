using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    /// <summary>检查点和永久机关的快照；事件只标记脏数据，帧末统一保存完整结果。</summary>
    [DefaultExecutionOrder(500)]
    public sealed class GameSaveController : MonoBehaviour
    {
        [SerializeField] private LevelFlow _flow;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private SenseController _senses;
        [SerializeField] private string _titleScene = "Assets/Scenes/Start Scene.unity";
        private readonly Dictionary<string, SaveIdentity> _identities = new Dictionary<string, SaveIdentity>();
        private Door[] _doors;
        private DualPlateCharge[] _charges;
        private DialogueTrigger[] _dialogues;
        private bool _dirty, _ready, _valid, _resetting;
        public string LastMessage { get; private set; }
        public event Action<string> StatusChanged;

        private void Awake()
        {
            _valid = _flow != null && _respawn != null && _senses != null;
            foreach (var item in FindObjectsOfType<SaveIdentity>(true))
            {
                if (item.gameObject.scene != gameObject.scene) continue;
                if (string.IsNullOrEmpty(item.Id) || _identities.ContainsKey(item.Id))
                { _valid = false; Debug.LogError("存档 ID 缺失或重复，请运行存档接线工具。", item); continue; }
                _identities.Add(item.Id, item);
            }
            _doors = FindObjectsOfType<Door>(true);
            _charges = FindObjectsOfType<DualPlateCharge>(true);
            _dialogues = FindObjectsOfType<DialogueTrigger>(true);
        }
        private void OnEnable()
        {
            if (_flow != null) _flow.GameplayStarted += OnGameplayStarted;
            if (_respawn != null) _respawn.CheckpointChanged += MarkDirty;
            if (_senses != null) _senses.Changed += OnSenseChanged;
            foreach (var door in _doors) door.PermanentlyUnlocked += MarkDirty;
            foreach (var charge in _charges) charge.Completed += MarkDirty;
            foreach (var dialogue in _dialogues) dialogue.Completed += MarkDirty;
        }
        private void OnDisable()
        {
            if (_flow != null) _flow.GameplayStarted -= OnGameplayStarted;
            if (_respawn != null) _respawn.CheckpointChanged -= MarkDirty;
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            foreach (var door in _doors) if (door != null) door.PermanentlyUnlocked -= MarkDirty;
            foreach (var charge in _charges) if (charge != null) charge.Completed -= MarkDirty;
            foreach (var dialogue in _dialogues) if (dialogue != null) dialogue.Completed -= MarkDirty;
        }
        private void OnSenseChanged(SenseChange change) { if (change.WasUnlocked != change.IsUnlocked) MarkDirty(); }
        private void MarkDirty() => _dirty = true;
        private void OnGameplayStarted()
        {
            var data = SaveSession.PendingLoad;
            if (data != null && !Restore(data, out string error))
            {
                SaveSession.Notice = error;
                SaveSession.ReturnToTitle(_titleScene);
                return;
            }
            if (SaveSession.ResetEnabledSenses.HasValue)
            {
                var enabled = SaveSession.ResetEnabledSenses.Value;
                foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
                    if (_senses.IsUnlocked(kind)) _senses.TrySetEnabled(kind, (enabled & kind) != 0);
            }
            _ready = true;
            SaveSession.FinishLaunch();
            _dirty = false;
        }
        private void LateUpdate()
        {
            if (!_ready || _resetting || !_dirty || SaveSession.Slot == 0) return;
            _dirty = false;
            SaveToSlot(SaveSession.Slot);
        }
        private void OnApplicationQuit()
        {
            if (_ready && !_resetting && SaveSession.Slot > 0) SaveToSlot(SaveSession.Slot);
        }
        public bool SaveToSlot(int slot)
        {
            var data = Capture(slot);
            if (data == null) { Report("保存失败：检查点或存档标识未配置"); return false; }
            bool saved = SaveRepository.Local.TryWrite(data, out string message);
            if (saved) { SaveSession.SelectSlot(slot); _dirty = false; }
            Report(message);
            return saved;
        }
        private SaveData Capture(int slot, bool requireCheckpointId = true)
        {
            if (!_valid || _respawn.CurrentRespawnPoint == null) return null;
            var checkpoint = _respawn.CurrentRespawnPoint.GetComponent<SaveIdentity>();
            if (requireCheckpointId && checkpoint == null) return null;
            var states = new List<SavedWorldObject>();
            foreach (var pair in _identities)
            {
                var item = pair.Value;
                var record = new SavedWorldObject { Id = pair.Key };
                if (item.TryGetComponent(out Door door)) record.DoorUnlocked = door.IsPermanentlyUnlocked;
                if (item.TryGetComponent(out DualPlateCharge charge)) record.ChargeCompleted = charge.IsCompleted;
                if (item.TryGetComponent(out SensePickup pickup))
                    record.PickupCollected = pickup.IsCollected && _senses.IsUnlocked(pickup.Sense);
                if (item.TryGetComponent(out RespawnPointTrigger trigger)) record.CheckpointActivated = trigger.IsActivated;
                if (item.TryGetComponent(out DialogueTrigger dialogue)) record.DialogueCompleted = dialogue.IsCompleted;
                if (record.DoorUnlocked || record.ChargeCompleted || record.PickupCollected || record.CheckpointActivated || record.DialogueCompleted) states.Add(record);
            }
            return new SaveData
            {
                Slot = slot, ScenePath = gameObject.scene.path,
                CheckpointId = checkpoint != null ? checkpoint.Id : "", CheckpointName = _respawn.CurrentRespawnPoint.name,
                SavedUtc = DateTime.UtcNow.ToString("O"), UnlockedSenses = (int)_senses.Unlocked,
                Objects = states.ToArray()
            };
        }

        /// <summary>复用已配置的检查点归属；清除当前关永久机关记录，其余关永久进度保留。</summary>
        public bool TryResetCurrentRoom()
        {
            if (!_ready || _resetting || !_valid || _respawn.IsRespawning || _respawn.IsTransitioning) return false;
            var director = FindObjectOfType<Perception.Audio.GameplayAudioDirector>();
            if (director == null) { Report("重置失败：缺少关卡检查点配置"); return false; }
            int roomIndex = -1;
            Transform entrance = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < director.RoomBindings.Count; i++)
                if (director.RoomBindings[i].MatchDistance(_respawn.CurrentRespawnPoint) < bestDistance)
                { roomIndex = i; entrance = director.RoomBindings[i].Checkpoint; bestDistance = director.RoomBindings[i].MatchDistance(_respawn.CurrentRespawnPoint); }
            if (roomIndex < 0 || entrance == null)
            { Report("重置失败：检查点未归属关卡"); return false; }
            var data = Capture(SaveSession.Slot, false);
            if (data == null) return false;
            string prefix = "L" + (roomIndex + 1).ToString("00");
            var records = new List<SavedWorldObject>();
            foreach (var record in data.Objects)
            {
                var item = _identities[record.Id];
                bool inRoom = false;
                for (Transform node = item.transform; node != null; node = node.parent)
                    if (node.name == prefix || node.name.StartsWith(prefix + " ") || node.name.StartsWith(prefix + "_"))
                    { inRoom = true; break; }
                if (inRoom)
                {
                    record.DoorUnlocked = false;
                    record.ChargeCompleted = false;
                    record.CheckpointActivated = false;
                    record.DialogueCompleted = false;
                }
                // 已获得感官和拾取物保留，防止重播觉醒或丢失能力。
                records.Add(record);
            }
            data.Objects = records.ToArray();
            // 重置是本局内存意图，不要求入口具备磁盘存档 ID，也不生成或改写任何稳定 ID。
            data.CheckpointId = "";
            data.CheckpointName = entrance.name;
            _resetting = true;
            _dirty = false;
            SaveSession.PrepareRoomReset(_senses.Enabled, roomIndex);
            // 不写玩家磁盘存档；新场景初始化所有箱子、怪物、弹幕、密码输入和临时表现。
            SaveSession.Launch(SaveSession.Slot, data, gameObject.scene.path);
            return true;
        }

        private void Report(string message) { LastMessage = message; StatusChanged?.Invoke(message); }
        private bool Restore(SaveData data, out string error)
        {
            error = "无法载入：存档中的场景或检查点已改变，请选择其他存档。";
            if (!_valid || data.ScenePath != gameObject.scene.path) return false;
            Transform checkpointTransform;
            if (SaveSession.ResetRoomIndex.HasValue)
            {
                var director = FindObjectOfType<Perception.Audio.GameplayAudioDirector>();
                int index = SaveSession.ResetRoomIndex.Value;
                if (director == null || index < 0 || index >= director.RoomBindings.Count) return false;
                checkpointTransform = director.RoomBindings[index].Checkpoint;
                if (checkpointTransform == null) return false;
            }
            else
            {
                if (!_identities.TryGetValue(data.CheckpointId, out SaveIdentity checkpoint)) return false;
                checkpointTransform = checkpoint.transform;
            }
            // 先完整检查再应用，缺失 ID 不悄悄丢弃机关进度，更不会覆盖原档。
            foreach (var record in data.Objects)
                if (!_identities.TryGetValue(record.Id, out var identity) ||
                    (record.DoorUnlocked && !identity.TryGetComponent<Door>(out _)) ||
                    (record.ChargeCompleted && !identity.TryGetComponent<DualPlateCharge>(out _)) ||
                    (record.PickupCollected && !identity.TryGetComponent<SensePickup>(out _)) ||
                    (record.CheckpointActivated && !identity.TryGetComponent<RespawnPointTrigger>(out _)) ||
                    (record.DialogueCompleted && !identity.TryGetComponent<DialogueTrigger>(out _))) return false;
            _senses.RestoreUnlocked((SenseKind)data.UnlockedSenses);
            foreach (var record in data.Objects)
            {
                var item = _identities[record.Id];
                if (record.DoorUnlocked) item.GetComponent<Door>().UnlockPermanently();
                if (record.ChargeCompleted) item.GetComponent<DualPlateCharge>().RestoreCompleted();
                if (record.PickupCollected) item.GetComponent<SensePickup>().RestoreCollected();
                if (record.CheckpointActivated) item.GetComponent<RespawnPointTrigger>().RestoreActivated();
                if (record.DialogueCompleted) item.GetComponent<DialogueTrigger>().RestoreCompleted();
            }
            return _respawn.RestoreCheckpoint(checkpointTransform);
        }
    }
}
