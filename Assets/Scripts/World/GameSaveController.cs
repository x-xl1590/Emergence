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
        private bool _dirty, _ready, _valid;
        private bool _checkpointAutoSavePending;
        private Transform _lastCheckpoint;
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
            if (_respawn != null) _respawn.CheckpointChanged += OnCheckpointChanged;
            if (_senses != null) _senses.Changed += OnSenseChanged;
            foreach (var door in _doors) door.PermanentlyUnlocked += MarkDirty;
            foreach (var charge in _charges) charge.Completed += MarkDirty;
            foreach (var dialogue in _dialogues) dialogue.Completed += MarkDirty;
        }
        private void OnDisable()
        {
            if (_flow != null) _flow.GameplayStarted -= OnGameplayStarted;
            if (_respawn != null) _respawn.CheckpointChanged -= OnCheckpointChanged;
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            foreach (var door in _doors) if (door != null) door.PermanentlyUnlocked -= MarkDirty;
            foreach (var charge in _charges) if (charge != null) charge.Completed -= MarkDirty;
            foreach (var dialogue in _dialogues) if (dialogue != null) dialogue.Completed -= MarkDirty;
        }
        private void OnSenseChanged(SenseChange change) { if (change.WasUnlocked != change.IsUnlocked) MarkDirty(); }
        private void MarkDirty() => _dirty = true;
        private void OnCheckpointChanged()
        {
            MarkDirty();
            // 读档恢复时尚未 ready；死亡/重试不发此事件。只比较实际提交的新落点。
            if (!_ready || _respawn.CurrentRespawnPoint == null || _respawn.CurrentRespawnPoint == _lastCheckpoint) return;
            _lastCheckpoint = _respawn.CurrentRespawnPoint;
            _checkpointAutoSavePending = true;
        }
        private void OnGameplayStarted()
        {
            var data = SaveSession.PendingLoad;
            if (data != null && !Restore(data, out string error))
            {
                SaveSession.Notice = error;
                SaveSession.ReturnToTitle(_titleScene);
                return;
            }
            _ready = true;
            SaveSession.FinishLaunch();
            _dirty = false;
            _lastCheckpoint = _respawn.CurrentRespawnPoint;
            _checkpointAutoSavePending = false;
        }
        private void LateUpdate()
        {
            if (!_ready) return;
            bool savedToFirstSlot = false;
            if (_dirty && SaveSession.Slot > 0)
            {
                _dirty = false;
                int slot = SaveSession.Slot;
                savedToFirstSlot = SaveToSlot(slot) && slot == 1;
            }
            FlushCheckpointAutoSave(savedToFirstSlot);
        }
        private void OnApplicationQuit()
        {
            if (!_ready) return;
            int slot = SaveSession.Slot;
            bool savedToFirstSlot = slot > 0 && SaveToSlot(slot) && slot == 1;
            FlushCheckpointAutoSave(savedToFirstSlot);
        }
        private void FlushCheckpointAutoSave(bool savedToFirstSlot)
        {
            if (!_checkpointAutoSavePending) return;
            _checkpointAutoSavePending = false;
            // 原规则照常保存当前槽；若它正好是槽 1，就不重复写盘/覆盖备份。
            if (!savedToFirstSlot) WriteSnapshot(1, false);
        }

        public bool SaveToSlot(int slot) => WriteSnapshot(slot, true);

        private bool WriteSnapshot(int slot, bool selectSlot)
        {
            if (!_valid || _respawn.CurrentRespawnPoint == null ||
                !_respawn.CurrentRespawnPoint.TryGetComponent(out SaveIdentity checkpoint))
            { Report("保存失败：检查点或存档标识未配置"); return false; }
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
            var data = new SaveData
            {
                Slot = slot, ScenePath = gameObject.scene.path,
                CheckpointId = checkpoint.Id, CheckpointName = checkpoint.name,
                SavedUtc = DateTime.UtcNow.ToString("O"), UnlockedSenses = (int)_senses.Unlocked,
                Objects = states.ToArray()
            };
            bool saved = SaveRepository.Local.TryWrite(data, out string message);
            if (saved)
            {
                // 新增检查点快照不抢占手动保存/继续游戏选中的槽位。
                if (selectSlot) SaveSession.SelectSlot(slot);
                _dirty = false;
                if (!selectSlot) message = "已自动保存到存档 " + slot;
            }
            Report(message);
            return saved;
        }
        private void Report(string message) { LastMessage = message; StatusChanged?.Invoke(message); }
        private bool Restore(SaveData data, out string error)
        {
            error = "无法载入：存档中的场景或检查点已改变，请选择其他存档。";
            if (!_valid || data.ScenePath != gameObject.scene.path ||
                !_identities.TryGetValue(data.CheckpointId, out SaveIdentity checkpoint)) return false;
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
            return _respawn.RestoreCheckpoint(checkpoint.transform);
        }
    }
}
