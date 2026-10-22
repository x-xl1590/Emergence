using System.Collections;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>按真实死因选择字幕；指定死因在黑场读完后才允许重生并归还画面。</summary>
    [DisallowMultipleComponent]
    public sealed class DeathTextRelay : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField, TextArea(2, 6)] private string _defaultDeathText = string.Empty;
        [SerializeField, TextArea(2, 6)] private string _projectileDeathText = "小心躲避那些雨滴，它会浇透你的心神";
        [SerializeField, TextArea(2, 6)] private string _stoneAngelDeathText = "“绝不哀悼，直至造就人性\n孕育鸟兽花朵\n令万物卑微的黑暗\n以沉默告知最后一束光的出现”";
        [Tooltip("独立死亡黑场，复用原字幕样式，不抢普通字幕队列。")]
        [SerializeField] private CanvasGroup _blackCover;
        [SerializeField] private ScreenTextPresenter _blackText;
        [SerializeField, TextArea(2, 6)] private string _snowGuardDeathText = "风雪吞没一切，灰色的雪覆盖了霁的整个身躯。";
        [SerializeField, TextArea(2, 6)] private string _snowLostDeathText = "不要过分深入禁地";
        [SerializeField, TextArea(2, 6)] private string _snowLostHint = "寻着歌声的方向走，如果听不到同伴的声音就不要贸然前进了";
        private bool _blackActive, _blocksRespawn;
        private SenseController _senses;
        private float _previousTimeScale;
        private bool _previousAudioPause;
        public bool IsBlackScreenActive => _blackActive;
        public bool BlocksRespawn => _blocksRespawn;

        private void Awake()
        {
            _senses = _health != null ? _health.GetComponent<SenseController>() : null;
            ClearCover();
        }
        private void OnEnable() { if (_health != null) _health.Died += OnDied; }
        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
            StopAllCoroutines();
            ReleaseBlackScreen();
        }
        private void OnDied()
        {
            if (_health == null || (_respawn != null && _respawn.IsRetrying)) return;
            string text = _defaultDeathText;
            bool black = false;
            string followUp = string.Empty;
            if (_health.LastDamageSource == Health.DamageSource.Projectile) { text = _projectileDeathText; black = true; }
            else if (_health.LastDamageSource == Health.DamageSource.StoneAngel) { text = _stoneAngelDeathText; black = true; }
            else if (_health.LastDamageSource == Health.DamageSource.SnowGuard) { text = _snowGuardDeathText; black = true; }
            else if (_health.LastDamageSource == Health.DamageSource.SnowLost) { text = _snowLostDeathText; black = true; followUp = _snowLostHint; }
            else
            {
                Transform point = _respawn != null ? _respawn.CurrentRespawnPoint : null;
                if (point != null && point.TryGetComponent(out RespawnHint hint) && !string.IsNullOrWhiteSpace(hint.DeathText))
                    text = hint.RegisterDeath(_senses != null && _senses.IsUnlocked(SenseKind.Vision));
            }
            text = NarrativeQuotation.Wrap(text);
            followUp = NarrativeQuotation.Wrap(followUp);
            if (_presenter != null) _presenter.Clear();
            if (black && !string.IsNullOrWhiteSpace(text) && _blackCover != null && _blackText != null && _blackText.isActiveAndEnabled)
            {
                if (!_blackActive) StartCoroutine(PlayBlackScreen(text, followUp));
            }
            else if (_presenter != null) _presenter.Show(text, 100);
        }
        private IEnumerator PlayBlackScreen(string text, string followUp)
        {
            _blackActive = _blocksRespawn = true;
            _previousTimeScale = Time.timeScale; _previousAudioPause = AudioListener.pause;
            Time.timeScale = 0f; AudioListener.pause = true;
            _blackCover.blocksRaycasts = true;
            yield return Fade(1f, .25f);
            _blackText.Clear(); _blackText.ConfigureTiming(18f, 3f, .25f, .6f);
            if (_blackText.Show(text, 100)) while (_blackText.HasPendingMessages) yield return null;
            // 保持全黑，让原重生流程先完成定位与满血，再显露场景。
            _blocksRespawn = false;
            while (_respawn != null && _respawn.IsRespawning) yield return null;
            yield return Fade(0f, .35f);
            ReleaseBlackScreen();
            if (_presenter != null && !string.IsNullOrWhiteSpace(followUp)) _presenter.Show(followUp);
        }
        private IEnumerator Fade(float target, float seconds)
        {
            float start = _blackCover != null ? _blackCover.alpha : target;
            float elapsed = 0f;
            while (_blackCover != null && elapsed < seconds)
            { elapsed += Time.unscaledDeltaTime; _blackCover.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / seconds)); yield return null; }
            if (_blackCover != null) _blackCover.alpha = target;
        }
        private void ReleaseBlackScreen()
        {
            _blocksRespawn = false;
            ClearCover();
            if (!_blackActive) return;
            _blackActive = false;
            Time.timeScale = _previousTimeScale; AudioListener.pause = _previousAudioPause;
        }
        private void ClearCover()
        {
            if (_blackText != null) _blackText.Clear();
            if (_blackCover != null) { _blackCover.alpha = 0f; _blackCover.blocksRaycasts = false; _blackCover.interactable = false; }
        }
    }
}
