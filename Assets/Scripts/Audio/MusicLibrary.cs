using System.Collections.Generic;
using UnityEngine;

namespace Perception.Audio
{
    [CreateAssetMenu(menuName = "Perception/音频/音乐库", fileName = "MusicLibrary")]
    public sealed class MusicLibrary : ScriptableObject
    {
        [SerializeField, Tooltip("音乐编号与素材。玩法只引用编号，后续替换 Clip 不需要改玩法脚本。")]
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
