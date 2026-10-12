using Perception.Flow;
using Perception.World;
using UnityEngine;

namespace Perception.Level05
{
    /// <summary>只汇合第五关两个已有机关的完成状态；切场景仍由 SceneExit 负责。</summary>
    [DefaultExecutionOrder(200)]
    public sealed class Level05CompletionGate : MonoBehaviour
    {
        [SerializeField] private PasswordTerminal _password;
        [SerializeField] private DualPlateCharge _charge;
        [SerializeField] private BoxCollider2D _exitTrigger;
        [SerializeField] private SceneExit _exit;
        [SerializeField] private LineRenderer _ring;
        [SerializeField] private LineRenderer[] _seals;
        public bool IsReady => _password != null && _charge != null && _password.IsUnlocked && _charge.IsCompleted;
        private void Awake()
        {
            if (_password == null || _charge == null || _exitTrigger == null || _exit == null)
            {
                if (_exitTrigger != null) _exitTrigger.enabled = false;
                if (_exit != null) _exit.enabled = false;
                Debug.LogError("Level05CompletionGate 缺少本场机关或出口引用。", this);
                enabled = false;
                return;
            }
            _exitTrigger.enabled = false;
        }
        private void Update()
        {
            bool ready = IsReady;
            _exitTrigger.enabled = ready;
            float glow = ready ? .75f + .2f * Mathf.Sin(Time.time * 1.8f) : .22f;
            if (_ring != null) _ring.startColor = _ring.endColor = new Color(.95f,.83f,.5f,glow);
            for (int i=0;i<_seals.Length;i++)
            {
                bool lit = i == 0 ? _password.IsUnlocked : _charge.IsCompleted;
                if (_seals[i] != null) _seals[i].startColor = _seals[i].endColor = lit ? new Color(1f,.85f,.45f,.9f) : new Color(.6f,.7f,.85f,.25f);
            }
        }
        private void OnDisable() { if (_exitTrigger != null) _exitTrigger.enabled = false; }
    }
}
