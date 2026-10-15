using Perception.World;
using UnityEngine;

namespace Perception.UI
{
    /// <summary>只显示装置进度，不读取视觉状态、不捕获输入。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DualPlateCharge))]
    public sealed class ChargeProgressPresenter : MonoBehaviour
    {
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private Vector2 _worldOffset = new Vector2(0f, 0.8f);
        [SerializeField] private Vector2 _barSize = new Vector2(150f, 12f);
        [SerializeField] private Color _fillColor = new Color(0.85f, 0.77f, 0.45f, 0.9f);
        private DualPlateCharge _charge;
        private GUIStyle _label;

        private void Awake()
        {
            _charge = GetComponent<DualPlateCharge>();
            if (_viewCamera == null) _viewCamera = Camera.main;
        }

        private void OnGUI()
        {
            if (_charge == null || !_charge.IsActivated || _viewCamera == null) return;
            Vector3 screen = _viewCamera.WorldToScreenPoint(transform.position + (Vector3)_worldOffset);
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return;
            var rect = new Rect(screen.x - _barSize.x * 0.5f, Screen.height - screen.y, _barSize.x, _barSize.y);
            if (_label == null) _label = new GUIStyle(GUI.skin.label) { font = Resources.Load<Font>("Fonts/LXGW975YuanSC-400W"), alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            Color previous = GUI.color;
            GUI.color = new Color(0.05f, 0.07f, 0.08f, 0.8f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = _fillColor;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * _charge.Progress, rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(rect.x, rect.y - 24f, rect.width, 24f),
                _charge.IsCompleted ? "已完成" : Mathf.RoundToInt(_charge.Progress * 100f) + "%", _label);
        }
    }
}
