using System.Collections.Generic;
using UnityEngine;

namespace Perception.Audio
{
    [CreateAssetMenu(menuName = "Perception/音频/音效库", fileName = "SfxLibrary")]
    public sealed class SfxLibrary : ScriptableObject
    {
        [SerializeField, Tooltip("音效编号、素材、节流和优先级；已有空间听觉表现也可读取此库。")]
        private List<AudioCue> _cues = new List<AudioCue>();

        public IReadOnlyList<AudioCue> Cues => _cues;

        public AudioCue Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (var i = 0; i < _cues.Count; i++)
                if (_cues[i] != null && string.Equals(_cues[i].Id, id, System.StringComparison.Ordinal)) return _cues[i];
            return null;
        }
    }
}
