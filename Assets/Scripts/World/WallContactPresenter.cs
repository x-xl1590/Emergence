using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.World
{
    [RequireComponent(typeof(WallOutline))]
    public sealed class WallContactPresenter : MonoBehaviour
    {
        [SerializeField] private LineRenderer _line;
        [SerializeField] private WallContactProbe _probe;
        [SerializeField, Min(0.01f)] private float _halfLength = 0.8f;
        [SerializeField, Min(0.01f)] private float _expandSeconds = 0.15f;
        [SerializeField, Min(0.01f)] private float _fadeSeconds = 1f;
        [Tooltip("接触中心的画面平滑时间；0 为原来的直接跟随，建议 0.03～0.06 秒。仅影响线条，不改变碰撞。")]
        [SerializeField, Min(0f)] private float _contactSmoothTime = 0.04f;
        [Tooltip("接触点跳变超过此距离时直接定位，避免传送或换墙后线条跨区域滑动。")]
        [SerializeField, Min(0.01f)] private float _contactSnapDistance = 0.5f;
        [SerializeField] private Color _gold = new Color(0.79f, 0.76f, 0.62f, 0.9f);
        private Vector3[] _points = new Vector3[6];
        private WallOutline _outline;
        private SenseController _senses;
        private Vector2 _contact;
        private Vector2 _displayContact;
        private Vector2 _contactVelocity;
        private float _firstTouch;
        private float _lastTouch = float.NegativeInfinity;
        private bool _allowed = true;

        private void Awake()
        {
            _outline = GetComponent<WallOutline>();
            if (_probe != null) _senses = _probe.GetComponent<SenseController>();
            if (_line != null) _line.enabled = false;
        }

        private void OnEnable()
        {
            if (_probe != null) _probe.Contact += OnContact;
        }

        private void OnContact(WallOutline wall, Vector2 point)
        {
            if (wall.gameObject == gameObject) ReportContact(point);
        }

        public void SetFeedbackAllowed(bool allowed)
        {
            _allowed = allowed;
            if (!allowed)
            {
                _lastTouch = float.NegativeInfinity;
                if (_line != null) _line.enabled = false;
            }
        }

        public void ReportContact(Vector2 point)
        {
            if (!_allowed || (_senses != null && _senses.IsEnabled(SenseKind.Vision))) return;
            bool freshContact = Time.time - _lastTouch >= _fadeSeconds;
            if (freshContact) _firstTouch = Time.time;
            if (freshContact || (point - _contact).sqrMagnitude > _contactSnapDistance * _contactSnapDistance)
            {
                _displayContact = point;
                _contactVelocity = Vector2.zero;
            }
            _lastTouch = Time.time;
            _contact = point;
        }

        /// <summary>传送或重生时清除旧位置的接触残影，不改变视觉反馈的允许状态。</summary>
        public void ClearContact()
        {
            _lastTouch = float.NegativeInfinity;
            _contactVelocity = Vector2.zero;
            if (_line != null) _line.enabled = false;
        }

        private void LateUpdate()
        {
            if (_line == null || _outline == null) return;
            // 直接读取玩家视觉，避免未登记到视觉表现列表的墙体仍然画线。
            if (_senses != null && _senses.IsEnabled(SenseKind.Vision)) { ClearContact(); return; }
            float age = Time.time - _lastTouch;
            _line.enabled = _allowed && age < _fadeSeconds;
            if (!_line.enabled) return;
            UpdateDisplayContact(Time.deltaTime);
            float growth = Mathf.SmoothStep(0.08f, 1f, (Time.time - _firstTouch) / _expandSeconds);
            int capacity = _outline.RequiredPointCapacity;
            if (_points.Length < capacity) _points = new Vector3[capacity];
            // 平滑的是查询中心，而不是线段顶点；轮廓仍沿真实墙边展开，不会抹平拐角。
            int count = _outline.WriteContactSpan(_displayContact, _halfLength * growth, _points);
            _line.positionCount = count;
            for (int i = 0; i < count; i++) _line.SetPosition(i, _points[i]);
            Color color = _gold;
            color.a *= 1f - Mathf.SmoothStep(0f, 1f, age / _fadeSeconds);
            _line.startColor = color;
            _line.endColor = color;
        }

        private void UpdateDisplayContact(float deltaTime)
        {
            if (_contactSmoothTime <= 0f)
            {
                _displayContact = _contact;
                _contactVelocity = Vector2.zero;
                return;
            }
            if (deltaTime <= 0f) return;
            _displayContact = Vector2.SmoothDamp(_displayContact, _contact, ref _contactVelocity,
                _contactSmoothTime, Mathf.Infinity, deltaTime);
        }

        private void OnDisable()
        {
            if (_probe != null) _probe.Contact -= OnContact;
            _lastTouch = float.NegativeInfinity;
            _contactVelocity = Vector2.zero;
            if (_line != null) _line.enabled = false;
        }
    }
}
