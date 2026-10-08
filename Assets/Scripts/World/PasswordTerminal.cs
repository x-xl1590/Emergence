using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>密码与本局输入记录，不读取键盘、不管理暂停或渲染。</summary>
    [DisallowMultipleComponent]
    public sealed class PasswordTerminal : MonoBehaviour
    {
        private static readonly HashSet<PasswordTerminal> Instances = new HashSet<PasswordTerminal>();
        public static IEnumerable<PasswordTerminal> Active => Instances;
        [SerializeField] private Door _door;
        [Tooltip("恰好四位数字，允许以 0 开头。")]
        [SerializeField] private string _password = "1234";
        [SerializeField, Min(0.1f)] private float _interactionRange = 1.2f;
        private readonly int[] _digits = new int[4];
        public bool IsUnlocked => _door != null && _door.IsPermanentlyUnlocked;
        public bool IsReady => isActiveAndEnabled && _door != null && _door.isActiveAndEnabled;
        public string EnteredCode => string.Concat(_digits[0], _digits[1], _digits[2], _digits[3]);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Instances.Clear();
        private void OnEnable() => Instances.Add(this);
        private void OnDisable() => Instances.Remove(this);
        public int GetDigit(int index) => _digits[Mathf.Clamp(index, 0, 3)];
        public void StepDigit(int index, int step)
        {
            if (index < 0 || index >= 4 || IsUnlocked) return;
            _digits[index] = ((_digits[index] + step) % 10 + 10) % 10;
        }
        public bool IsInRange(Vector2 point) => IsReady &&
            ((Vector2)transform.position - point).sqrMagnitude <= _interactionRange * _interactionRange;

        public bool TryUnlock()
        {
            if (!IsReady || EnteredCode != _password) return false;
            _door.UnlockPermanently();
            return true;
        }

        private void OnValidate()
        {
            bool valid = _password != null && _password.Length == 4;
            if (valid) foreach (char digit in _password) valid &= digit >= '0' && digit <= '9';
            if (!valid) Debug.LogWarning("PasswordTerminal 的密码必须是四位数字，例如 0012。", this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.8f, 0.76f, 0.5f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, _interactionRange);
        }
    }
}
