using System;
using System.Collections;
using System.Linq;
using Perception.Player;
using Perception.UI;
using Perception.World;
using Perception.Starfield.Valdi;
using UnityEngine;

namespace Perception.Starfield
{
    /// <summary>Owns one embedded puzzle and its session progress; the exploration world stays intact.</summary>
    public sealed class StarfieldIceChallenge : MonoBehaviour
    {
        [SerializeField] private int _levelId = 3;
        [SerializeField] private PlayerController _player;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Transform _successPoint;
        private static StarfieldIceChallenge _active;
        private ValdiGame _game;
        private Canvas[] _canvases;
        private bool[] _canvasStates;
        private PauseMenuController[] _menus;
        private bool[] _menuStates;
        private float _timeScale;
        private bool _audioPaused;
        private Vector2 _cancelPoint;
        public int LevelId => _levelId;
        public bool Completed { get; private set; }
        public bool Running => _game != null;

        public bool Enter(PlayerController player, Vector2 cancelPoint)
        {
            if (_active != null || player != _player || !_player.isActiveAndEnabled || Time.timeScale <= 0f ||
                _player.GetComponent<Health>().IsDead || _respawn.IsRespawning || _respawn.IsTransitioning) return false;
            if (Completed) return _respawn.TryRelocate(_player, _successPoint.position);
            _active = this;
            _cancelPoint = cancelPoint;
            _timeScale = Time.timeScale;
            _audioPaused = AudioListener.pause;
            _canvases = FindObjectsOfType<Canvas>();
            _canvasStates = _canvases.Select(c => c.enabled).ToArray();
            _menus = FindObjectsOfType<PauseMenuController>();
            _menuStates = _menus.Select(m => m.enabled).ToArray();
            foreach (var menu in _menus) menu.enabled = false;
            foreach (var canvas in _canvases) canvas.enabled = false;
            _player.GetComponent<ActorMotor2D>().Stop();
            _player.enabled = false;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            try
            {
                var host = new GameObject("冰台小游戏_" + _levelId);
                host.transform.SetParent(transform, false);
                _game = host.AddComponent<ValdiGame>();
                // 使用正在探索的同一个主角素材；即使视觉关闭也能读取已隐藏的 Sprite。
                var avatarAnimator = _player.GetComponentsInChildren<Animator>(true)
                    .FirstOrDefault(a => a.runtimeAnimatorController != null && a.GetComponent<SpriteRenderer>() != null);
                var avatarRenderer = avatarAnimator != null ? avatarAnimator.GetComponent<SpriteRenderer>() :
                    _player.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.sprite != null);
                _game.ConfigurePlayerAppearance(avatarRenderer != null ? avatarRenderer.sprite : null,
                    avatarAnimator != null ? avatarAnimator.runtimeAnimatorController : null,
                    avatarAnimator != null ? avatarAnimator.speed : 1f);
                _game.Begin(_levelId, Finish);
            }
            catch
            {
                Restore();
                throw;
            }
            return true;
        }

        private void Finish(bool won)
        {
            if (_active != this) return;
            if (won) Completed = true;
            Restore();
            // Relocate through the existing physics/camera/scent API, never change the checkpoint.
            _respawn.TryRelocate(_player, won ? (Vector2)_successPoint.position : _cancelPoint);
            _player.GetComponent<ActorMotor2D>().Stop();
        }

        private void Restore()
        {
            if (_active != this) return;
            _active = null;
            if (_game != null) { _game.gameObject.SetActive(false); Destroy(_game.gameObject); _game = null; }
            Time.timeScale = _timeScale;
            AudioListener.pause = _audioPaused;
            for (int i = 0; i < _canvases.Length; i++) if (_canvases[i] != null) _canvases[i].enabled = _canvasStates[i];
            for (int i = 0; i < _menus.Length; i++) if (_menus[i] != null) _menus[i].enabled = _menuStates[i];
            if (_player != null) _player.enabled = true;
        }

        private void OnDisable() => Restore();
    }
}
