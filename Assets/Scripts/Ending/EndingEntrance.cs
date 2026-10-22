using System.Collections;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Ending
{
    /// <summary>主关卡只负责资格、入口检查点和淡出，不携带场景对象进入结局。</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class EndingEntrance : MonoBehaviour
    {
        [SerializeField] private string _scenePath = "Assets/Scenes/EndingScene.unity";
        [SerializeField] private Transform _checkpoint;
        [SerializeField] private ScreenTextPresenter _hints;
        [SerializeField] private GameSaveController _save;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField, Min(.1f)] private float _fadeSeconds = 1f;
        [SerializeField, TextArea] private string _missingMessage = "还需要与世界建立更多联系。";
        [SerializeField, TextArea] private string _unavailableMessage = "结局场景暂不可用。";
        [Tooltip("现有重生管理器在 Level Flow 上，必须明确引用，不能在玩家上查找。")]
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("工厂双箱蓄力完成后才允许离开，保留原机关与存档结果。")]
        [SerializeField] private DualPlateCharge _requiredCharge;
        [SerializeField] private ScreenTextPresenter _departureNarration;
        [SerializeField, TextArea(2, 4)] private string[] _departureMessages = new string[0];
        private bool _entering;
        public bool IsEntering => _entering;
        private PlayerController _player;
        private float _previousTime;
        private bool _previousAudio;

        public bool CanEnter(SenseController senses) => senses != null && (senses.Unlocked & SenseKind.All) == SenseKind.All;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || _entering || Time.timeScale <= 0f || other.isTrigger || other.attachedRigidbody == null ||
                (_requiredCharge != null && !_requiredCharge.IsCompleted)) return;
            var trigger = GetComponent<BoxCollider2D>();
            if (!trigger.enabled || !other.Distance(trigger).isOverlapped) return;
            var player = other.attachedRigidbody.GetComponent<PlayerController>();
            if (player == null || !player.isActiveAndEnabled || player.GetComponent<Health>().IsDead) return;
            if (!CanEnter(player.GetComponent<SenseController>())) { _hints?.Show(_missingMessage); return; }
            if (!Application.CanStreamedLevelBeLoaded(_scenePath)) { _hints?.Show(_unavailableMessage); return; }
            var respawn = _respawn;
            if (respawn == null || _checkpoint == null || !respawn.TrySetRespawnPoint(player, _checkpoint)) return;
            // 有槽位才自动保存；不替玩家选择或覆盖另一个槽位。
            if (SaveSession.Slot > 0 && (_save == null || !_save.SaveToSlot(SaveSession.Slot)))
            { _hints?.Show(_save != null ? _save.LastMessage : _unavailableMessage); return; }
            _player = player;
            StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            _entering = true;
            _previousTime = Time.timeScale; _previousAudio = AudioListener.pause;
            _player.enabled = false;
            Time.timeScale = 0f; AudioListener.pause = true;
            float elapsed = 0f;
            while (elapsed < _fadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_fade != null) { _fade.alpha = Mathf.Clamp01(elapsed / _fadeSeconds); _fade.blocksRaycasts = true; }
                yield return null;
            }
            if (_departureNarration != null)
            {
                foreach (string message in _departureMessages)
                    if (!string.IsNullOrWhiteSpace(message)) _departureNarration.Show(NarrativeQuotation.Wrap(message));
                while (_departureNarration.HasPendingMessages) yield return null;
            }
            Time.timeScale = 1f; AudioListener.pause = false;
            var operation = SceneManager.LoadSceneAsync(_scenePath);
            if (operation != null) yield return operation;
        }

        private void OnDisable()
        {
            if (!_entering) return;
            StopAllCoroutines();
            _entering = false;
            if (_departureNarration != null) _departureNarration.Clear();
            if (_player != null) _player.enabled = true;
            Time.timeScale = _previousTime; AudioListener.pause = _previousAudio;
            if (_fade != null) { _fade.alpha = 0f; _fade.blocksRaycasts = false; }
        }
    }
}
