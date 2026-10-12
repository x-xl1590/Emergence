using Perception.Player;
using TMPro;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>常驻 UGUI 对话与交互提示；只读取交互状态，不决定交流许可或暂停。</summary>
    [DisallowMultipleComponent]
    public sealed class NpcDialogueView : MonoBehaviour
    {
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private GameObject _dialogueRoot;
        [SerializeField] private TMP_Text _speakerName;
        [SerializeField] private TMP_Text _line;
        [SerializeField] private TMP_Text _prompt;

        private void Awake() => Hide();
        private void OnDisable() => Hide();

        private void LateUpdate()
        {
            if (_interaction == null || !_interaction.isActiveAndEnabled || Time.timeScale <= 0f)
            {
                Hide();
                return;
            }
            bool talking = _interaction.IsTalking;
            if (_dialogueRoot != null) _dialogueRoot.SetActive(talking);
            if (_speakerName != null) _speakerName.text = talking ? _interaction.CurrentSpeaker.DisplayName : "";
            if (_line != null) _line.text = _interaction.CurrentLine;
            if (_prompt != null)
            {
                _prompt.text = _interaction.Prompt;
                _prompt.gameObject.SetActive(!string.IsNullOrEmpty(_prompt.text));
            }
        }

        public void Continue() { if (_interaction != null) _interaction.HandleInput(true, false); }
        public void Close() { if (_interaction != null) _interaction.HandleInput(false, true); }

        private void Hide()
        {
            if (_dialogueRoot != null) _dialogueRoot.SetActive(false);
            if (_prompt != null) _prompt.gameObject.SetActive(false);
        }
    }
}
