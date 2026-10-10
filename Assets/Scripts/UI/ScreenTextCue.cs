using UnityEngine;

namespace Perception.UI
{
    /// <summary>一条编辑器配置的提示，供区域、演出或 UnityEvent 复用。</summary>
    [DisallowMultipleComponent]
    public sealed class ScreenTextCue : MonoBehaviour
    {
        [SerializeField] private ScreenTextPresenter _presenter;
        [Tooltip("留空表示不显示；换行直接在此输入。")]
        [SerializeField, TextArea(2, 6)] private string _text = string.Empty;

        public bool TryPlay() => isActiveAndEnabled && _presenter != null && _presenter.Show(_text);
        public void Play() => TryPlay();
    }
}
