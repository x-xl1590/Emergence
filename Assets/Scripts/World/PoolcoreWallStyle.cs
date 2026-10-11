using UnityEngine;

namespace Perception
{
    /// <summary>
    /// 第一关墙体的编辑器表现配置；不保存或修改关卡运行时状态。
    /// </summary>
    [CreateAssetMenu(fileName = "WallStyle", menuName = "Perception/第一关/墙体二分样式")]
    public sealed class PoolcoreWallStyle : ScriptableObject
    {
        [SerializeField, InspectorName("浅色墙顶")]
        [Tooltip("墙顶独立材质的颜色；不会改变地砖、水面或其他装饰。")]
        private Color _topColor = new Color(198f / 255f, 192f / 255f, 168f / 255f, 1f);

        [SerializeField, InspectorName("暗色立面")]
        [Tooltip("朝画面下方的墙立面颜色。与浅色墙顶形成二分效果。")]
        private Color _faceColor = new Color(155f / 255f, 151f / 255f, 142f / 255f, 1f);

        [SerializeField, InspectorName("投影颜色")]
        [Tooltip("墙脚投影的颜色；投影浓度由下方透明度单独控制。")]
        private Color _shadowColor = new Color(90f / 255f, 94f / 255f, 84f / 255f, 1f);

        [SerializeField, InspectorName("标准立面厚度"), Range(0.02f, 0.23f)]
        [Tooltip("世界单位。标准横墙厚 0.5 时，默认浅顶 0.28、暗立面 0.22；从已有墙格内部划分，不扩张地图。")]
        private float _faceDepth = 0.22f;

        [SerializeField, InspectorName("薄墙立面厚度"), Range(0.02f, 0.13f)]
        [Tooltip("世界单位。较薄的墙使用此厚度，并至少保留 0.12 的浅色墙顶，避免墙顶被暗面全部盖住。")]
        private float _thinFaceDepth = 0.13f;

        [SerializeField, InspectorName("投影偏移")]
        [Tooltip("世界单位。X 为向右、Y 为向上；默认向右 0.045、向下 0.07。只移动派生投影，不移动墙格。")]
        private Vector2 _shadowOffset = new Vector2(0.045f, -0.07f);

        [SerializeField, InspectorName("投影透明度"), Range(0f, 1f)]
        [Tooltip("0 为完全透明，1 为不透明。默认 0.22，保留墙脚下方的地砖和水面细节。")]
        private float _shadowOpacity = 0.22f;

        public Color TopColor => _topColor;
        public Color FaceColor => _faceColor;
        public Color ShadowColor => _shadowColor;
        public float FaceDepth => _faceDepth;
        public float ThinFaceDepth => _thinFaceDepth;
        public Vector2 ShadowOffset => _shadowOffset;
        public float ShadowOpacity => _shadowOpacity;
    }
}
