using UnityEngine;

namespace Perception.World
{
    /// <summary>NPC 的持续歌声与可编辑线性对话；玩家许可和距离由交互控制器判断。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SoundEmitter))]
    public sealed class SingingNpc : MonoBehaviour
    {
        [SerializeField] private string _displayName = "歌者";
        [TextArea(2, 5)]
        [SerializeField] private string[] _dialogue =
        {
            "闭上眼睛，也可以循着歌声找到我。",
            "踩住压力板，门就会打开。留意机关和门传来的声音。"
        };
        private SoundEmitter _song;
        public bool IsTalking { get; private set; }
        public string DisplayName => _displayName;
        public int LineCount => _dialogue != null ? _dialogue.Length : 0;

        private void Awake() => _song = GetComponent<SoundEmitter>();
        private void OnEnable()
        {
            IsTalking = false;
            if (_song != null) _song.StartLoop();
        }
        private void OnDisable()
        {
            IsTalking = false;
            if (_song != null) _song.Stop();
        }
        public bool BeginConversation()
        {
            if (!isActiveAndEnabled || IsTalking || LineCount == 0) return false;
            IsTalking = true;
            _song.Stop();
            return true;
        }
        public void EndConversation()
        {
            if (!IsTalking) return;
            IsTalking = false;
            if (isActiveAndEnabled && _song != null) _song.StartLoop();
        }
        public string GetLine(int index) => index >= 0 && index < LineCount ? _dialogue[index] : "";
    }
}
