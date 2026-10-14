using System;

namespace Perception.World
{
    [Serializable]
    public sealed class SaveData
    {
        public int Version = 1;
        public int Slot;
        public string ScenePath;
        public string CheckpointId;
        public string CheckpointName;
        public string SavedUtc;
        public int UnlockedSenses;
        public SavedWorldObject[] Objects = Array.Empty<SavedWorldObject>();
    }

    [Serializable]
    public sealed class SavedWorldObject
    {
        public string Id;
        public bool DoorUnlocked;
        public bool ChargeCompleted;
        public bool PickupCollected;
        public bool CheckpointActivated;
        public bool DialogueCompleted;
    }
}
