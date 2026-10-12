using UnityEngine;
namespace Perception.Level05
{
    /// <summary>石天使独立图片的轻微漂浮；只移动图像子节点，不接管敌人移动或碰撞。</summary>
    public sealed class Level05EnemyFloat : MonoBehaviour
    {
        [SerializeField] private float _amplitude = .035f;
        [SerializeField] private float _speed = 1.5f;
        private Vector3 _origin;
        private float _phase;
        private void Awake() { _origin = transform.localPosition; _phase = transform.position.x * 1.7f; }
        private void LateUpdate() { transform.localPosition = _origin + Vector3.up * (Mathf.Sin(Time.time * _speed + _phase) * _amplitude); }
        private void OnDisable() { transform.localPosition = _origin; }
    }
}
