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
        [SerializeField, Tooltip("复用本场景 Level Flow 上的 PlayerRespawn；旧入口未接线时，仅在 Awake 缓存同场景唯一实例。")]
        private PlayerRespawn _respawn;
        [SerializeField] private ScreenTextPresenter _hints;
        [SerializeField] private GameSaveController _save;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField, Min(.1f)] private float _fadeSeconds = 1f;
        [SerializeField, TextArea] private string _missingMessage = "还需要与世界建立更多联系。";
        [SerializeField, TextArea] private string _unavailableMessage = "结局场景暂不可用。";
        private bool _entering;
        private PlayerController _player;
        private float _previousTime;
        private bool _previousAudio;
        private BoxCollider2D _trigger;
        private bool _hasMissingHint;
        private SenseKind _lastHintUnlocked;

        public bool CanEnter(SenseController senses) => senses != null && (senses.Unlocked & SenseKind.All) == SenseKind.All;

        private void Awake()
        {
            _trigger = GetComponent<BoxCollider2D>();
            if (_respawn != null) return;
            PlayerRespawn candidate = null;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var respawn in root.GetComponentsInChildren<PlayerRespawn>(true))
                {
                    // 多套重生控制器时不猜测归属，保留原玩家同物体组件的兼容路径。
                    if (candidate != null) return;
                    candidate = respawn;
                }
            }
            _respawn = candidate;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Unity 仍可能向禁用的脚本派发物理消息；传送后的旧回调也不能当作当前接触。
            if (!isActiveAndEnabled || _entering || Time.timeScale <= 0f || other == null ||
                other.isTrigger || !other.enabled || other.attachedRigidbody == null ||
                _trigger == null || !_trigger.enabled || !_trigger.isTrigger ||
                !other.Distance(_trigger).isOverlapped) return;
            var player = other.attachedRigidbody.GetComponent<PlayerController>();
            if (player == null || !player.isActiveAndEnabled || player.gameObject.scene != gameObject.scene ||
                !player.TryGetComponent<Health>(out var health) || health.IsDead) return;
            var senses = player.GetComponent<SenseController>();
            if (!CanEnter(senses))
            {
                // 同一解锁状态只提示一次，避免边缘抖动/重复碰撞把字幕排队带到下一关。
                var unlocked = senses != null ? senses.Unlocked : SenseKind.None;
                if ((!_hasMissingHint || unlocked != _lastHintUnlocked) && _hints != null &&
                    !_hints.HasPendingMessages && _hints.Show(_missingMessage))
                { _hasMissingHint = true; _lastHintUnlocked = unlocked; }
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(_scenePath)) { _hints?.Show(_unavailableMessage); return; }
            var respawn = _respawn != null ? _respawn : player.GetComponent<PlayerRespawn>();
            if (respawn == null || respawn.gameObject.scene != gameObject.scene ||
                player.gameObject.scene != gameObject.scene || _checkpoint == null ||
                !respawn.TrySetRespawnPoint(player, _checkpoint)) return;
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
            Time.timeScale = 1f; AudioListener.pause = false;
            var operation = SceneManager.LoadSceneAsync(_scenePath);
            if (operation != null) yield return operation;
        }

        private void OnDisable()
        {
            _hasMissingHint = false;
            if (!_entering) return;
            StopAllCoroutines();
            _entering = false;
            if (_player != null) _player.enabled = true;
            Time.timeScale = _previousTime; AudioListener.pause = _previousAudio;
            if (_fade != null) { _fade.alpha = 0f; _fade.blocksRaycasts = false; }
        }
    }
}
