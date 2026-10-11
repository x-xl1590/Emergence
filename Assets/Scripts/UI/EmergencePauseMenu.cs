using Perception.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.UI
{
    /// <summary>只持有自己发起的暂停，避免覆盖密码面板和解锁演出的暂停恢复。</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class EmergencePauseMenu : MonoBehaviour
    {
        [SerializeField] private PlayerController _player;
        [SerializeField] private InteractionController _interaction;
        [SerializeField] private PasswordPanel _password;
        [SerializeField] private GameObject _pausePanel;
        [SerializeField] private GameObject _titlePanel;
        private bool _ownsPause;
        private bool _escapeWasReserved;
        private float _previousScale;
        private bool _previousAudioPause;
        public bool IsOpen => _ownsPause;

        private void Awake()
        {
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (_titlePanel != null) _titlePanel.SetActive(false);
        }

        private void Update()
        {
            // 在原控制器消费 Esc 之前记住归属；密码/NPC 关闭的同一帧不能再打开暂停。
            _escapeWasReserved = !_ownsPause && (Time.timeScale <= 0f ||
                (_password != null && _password.IsOpen) || (_interaction != null && _interaction.IsTalking));
        }

        private void LateUpdate()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            // 在 PlayerController.Update 后恢复，避免恢复的 Esc 又被读作取消对话。
            if (_ownsPause)
            {
                if (_titlePanel == null || !_titlePanel.activeSelf) Resume();
            }
            else if (!_escapeWasReserved) Open();
        }

        public void Open()
        {
            if (_ownsPause || _player == null || !_player.CanToggleSenses ||
                (_password != null && _password.IsOpen)) return;
            _previousScale = Time.timeScale;
            _previousAudioPause = AudioListener.pause;
            _ownsPause = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (_pausePanel != null) _pausePanel.SetActive(true);
        }

        public void Resume()
        {
            if (!_ownsPause) return;
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (_titlePanel != null) _titlePanel.SetActive(false);
            RestorePause();
        }

        public void Retry()
        {
            if (!_ownsPause) return;
            string sceneName = gameObject.scene.name;
            Resume();
            SceneManager.LoadScene(sceneName);
        }

        public void ReturnToTitle()
        {
            if (!_ownsPause) return;
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (_titlePanel != null) _titlePanel.SetActive(true);
        }

        public void StartGame() => Retry();

        private void RestorePause()
        {
            if (!_ownsPause) return;
            _ownsPause = false;
            Time.timeScale = _previousScale;
            AudioListener.pause = _previousAudioPause;
        }

        private void OnDisable() => Resume();
    }
}
