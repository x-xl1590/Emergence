using Perception.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>只显示原交互控制器的台词与提示，不持有剧情、距离或听觉规则。</summary>
    public sealed class EmergenceDialogueView : MonoBehaviour
    {
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _speaker;
        [SerializeField] private TMP_Text _body;
        [SerializeField] private TMP_Text _prompt;
        [SerializeField] private Button _interactButton;
        [SerializeField] private ScrollRect _scroll;

        private void LateUpdate()
        {
            bool talking = _interaction != null && _interaction.isActiveAndEnabled && _interaction.IsTalking && Time.timeScale > 0f;
            if (_panel != null && _panel.activeSelf != talking) _panel.SetActive(talking);
            if (talking)
            {
                string speaker = _interaction.CurrentSpeaker.DisplayName;
                if (_speaker.text != speaker) _speaker.text = speaker;
                string line = _interaction.CurrentLine;
                if (_body.text != line)
                {
                    _body.text = line;
                    if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
                }
            }
            if (_prompt != null)
            {
                string prompt = !talking && _interaction != null && Time.timeScale > 0f ? _interaction.PromptText : string.Empty;
                if (_prompt.text != prompt) _prompt.text = prompt;
            }
            if (_interactButton != null)
                _interactButton.interactable = _interaction != null && _interaction.HasInteractionTarget && Time.timeScale > 0f;
        }

        private void OnDisable()
        {
            if (_panel != null) _panel.SetActive(false);
            if (_prompt != null) _prompt.text = string.Empty;
        }
    }
}
