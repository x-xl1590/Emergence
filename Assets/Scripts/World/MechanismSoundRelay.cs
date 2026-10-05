using UnityEngine;

namespace Perception.World
{
    /// <summary>只把机关状态变化转为声音，不改变压力板、门或防夹规则。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SoundEmitter))]
    public sealed class MechanismSoundRelay : MonoBehaviour
    {
        private SoundEmitter _emitter;
        private PressurePlate _plate;
        private Door _door;
        private void Awake()
        {
            _emitter = GetComponent<SoundEmitter>();
            _plate = GetComponent<PressurePlate>();
            _door = GetComponent<Door>();
        }
        private void OnEnable()
        {
            if (_plate != null) _plate.PressedChanged += OnChanged;
            if (_door != null) _door.OpenChanged += OnChanged;
        }
        private void OnDisable()
        {
            if (_plate != null) _plate.PressedChanged -= OnChanged;
            if (_door != null) _door.OpenChanged -= OnChanged;
            if (_emitter != null) _emitter.Stop();
        }
        private void OnChanged(bool active)
        {
            if (active && _emitter != null) _emitter.EmitOnce();
        }
    }
}
