using Perception.Player;
using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>雪原内死亡后，返回第一位引路人附近且能听见时提醒一次；不更改重生点或感官。</summary>
    public sealed class SnowfieldGuide : MonoBehaviour
    {
        [SerializeField] private SingingNpc _guide;
        [SerializeField] private PlayerController _player;
        [SerializeField] private Health _health;
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private DialogueFlow _dialogue;
        [SerializeField] private ScreenTextPresenter _hints;
        [SerializeField] private Rect _snowfield = new Rect(49f, -1f, 29f, 32f);
        [SerializeField, Min(.1f)] private float _range = 2.1f;
        [SerializeField, TextArea(2,5)] private string[] _returnMessages = new string[0];
        private bool _returnPending;

        private void OnEnable()
        {
            if (_health != null) _health.Died += OnDied;
        }
        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
            _returnPending = false;
        }
        private void OnDied()
        {
            // 只记录雪原内的死亡；其他关死亡不能在日后返回时泄露旧提示。
            _returnPending = _player != null && _snowfield.Contains(_player.transform.position);
        }
        private void Update()
        {
            if (!_returnPending || Time.timeScale <= 0f || _guide == null || !_guide.isActiveAndEnabled ||
                _player == null || !_player.isActiveAndEnabled || _health == null || _health.IsDead ||
                _respawn == null || _respawn.IsRespawning || _respawn.IsTransitioning ||
                _senses == null || !_senses.IsEnabled(SenseKind.Hearing) ||
                (_dialogue != null && _dialogue.IsPlaying) || _hints == null || _hints.HasPendingMessages ||
                ((Vector2)(_player.transform.position - _guide.transform.position)).sqrMagnitude > _range * _range) return;
            bool shown = false;
            foreach (string message in _returnMessages) shown |= _hints.Show(message);
            if (shown) _returnPending = false;
        }
    }
}
