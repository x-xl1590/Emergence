using UnityEngine;
using UnityEngine.Rendering;

namespace Perception.World
{
    /// <summary>开场第一幕的纯表现组件，不修改玩家、感官或物理状态。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class OpeningSuspendedDiamond : MonoBehaviour
    {
        [Header("必填引用")]
        [SerializeField] private Camera _viewCamera;
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private Material _backgroundMaterial;

        [Header("构图")]
        [Tooltip("开场设计区域的世界高度，独立于摄像机 Size。10 保持原来的默认尺寸。")]
        [SerializeField, Min(0.1f)] private float _layoutHeight = 10f;
        [Tooltip("固定设计区域的宽高比，避免镜头或窗口变化拉伸悬线布局。")]
        [SerializeField, Min(0.1f)] private float _layoutAspect = 1.7777778f;
        [Tooltip("菱形在固定设计区域中的位置，(0,0) 为左下角，(1,1) 为右上角；不是实时屏幕坐标。")]
        [SerializeField] private Vector2 _viewportPosition = new Vector2(0.56f, 0.49f);
        [Tooltip("以下尺寸以设计区域高度为 10 单位的基准表示。")]
        [SerializeField, Min(0.01f)] private float _diamondRadius = 0.20f;
        [SerializeField, Min(0.001f)] private float _diamondWidth = 0.024f;
        [Tooltip("远景最小像素线宽；0 保留原表现。仅镜头修订测试场景启用。")]
        [SerializeField, Min(0f)] private float _minimumDiamondPixelWidth;
        [Tooltip("远景最小像素半径；0 保留原表现，不改变实际位置与约束。")]
        [SerializeField, Min(0f)] private float _minimumDiamondPixelRadius;
        [Tooltip("用背景颜色填充菱形内部，遮住后方引导线；旧场景默认关闭。")]
        [SerializeField] private bool _fillDiamondBackground;
        private Mesh _diamondFillMesh;
        private Material _diamondFillMaterial;
        private MeshRenderer _diamondFillRenderer;
        private readonly Vector2[] _diamondFillUvs = new Vector2[4];
        [SerializeField, Min(0.001f)] private float _threadWidth = 0.025f;
        [SerializeField] private Color _diamondColor = new Color(0.79f, 0.76f, 0.62f, 0.90f);
        [Tooltip("联系的冷色基调。靠近菱形略暖，远端渐隐；五条线仅作抽象联系，不对应已解锁感官。")]
        [SerializeField] private Color _threadColor = new Color(0.38f, 0.53f, 0.54f, 0.25f);

        [Header("律动与摇曳")]
        [SerializeField, Min(0.1f)] private float _breathPeriod = 4.8f;
        [SerializeField, Range(0f, 0.3f)] private float _breathAmount = 0.07f;
        [SerializeField, Min(0f)] private float _floatAmplitude = 0.035f;
        [SerializeField, Min(0f)] private float _swayAmplitude = 0.065f;
        [SerializeField, Min(0.1f)] private float _swayPeriod = 8f;
        [SerializeField, Min(0f)] private float _fadeInDuration = 2.5f;

        private const int SegmentCount = 48;
        private const int ThreadCount = 5;
        private Transform _visualRoot;
        private Transform _backdrop;
        private LineRenderer _diamond;
        private LineRenderer _halo;
        private readonly LineRenderer[] _threads = new LineRenderer[ThreadCount];
        private readonly OpeningThreadDynamics[] _threadDynamics = new OpeningThreadDynamics[ThreadCount];
        private readonly Vector3[] _smoothThreadPoints = new Vector3[SegmentCount * 4 + 1];
        private float _previousRenderTime;
        private readonly Vector3[] _diamondPoints = new Vector3[4];
        private readonly Gradient _threadGradient = new Gradient();
        private readonly GradientColorKey[] _threadColorKeys = new GradientColorKey[3];
        private readonly GradientAlphaKey[] _threadAlphaKeys = new GradientAlphaKey[4];
        private Mesh _backgroundMesh;
        private readonly Vector3[] _backgroundPoints = new Vector3[4];
        private float _elapsed;
        private float _designHeight;
        private float _designWidth;
        private Vector2 _sequenceOffset;
        private float _tension;
        private float _flash;
        private float _breakProgress;
        private float _ringVisibility;
        private bool _sequenceActive;
        private readonly LineRenderer[] _rings = new LineRenderer[2];
        private readonly Vector3[] _ringPoints = new Vector3[256];
        [Header("双层圆环")]
        [SerializeField, Min(1f)] private float _ringRadius = 8.2f;
        [SerializeField, Min(0.01f)] private float _ringSpacing = 0.23f;
        private static readonly float[] AnchorAngles = { 125f, 65f, 175f, 15f, -40f };
        public Vector3 OriginWorldPosition => SequenceWorldPosition(Vector2.zero);

        public Vector3 CurrentWorldPosition => SequenceWorldPosition(_sequenceOffset);

        /// <summary>序列偏移 (0,0) 为开场原点，终点取 Vector2.up * 飞行距离。返回世界坐标。</summary>
        public Vector3 SequenceWorldPosition(Vector2 offset)
        {
            // 直接按宿主变换换算：生成图形的根节点与宿主同位置同旋转，因此不依赖它是否已经创建。
            float height = Mathf.Max(0.1f, _layoutHeight);
            float width = height * Mathf.Max(0.1f, _layoutAspect);
            return transform.TransformPoint(ViewPoint(_viewportPosition, width, height) + (Vector3)offset);
        }

        /// <summary>整体平移本演出。流程层用它把序列终点对齐到玩家出生点，而不是反过来搬动玩家。</summary>
        public void ShiftHost(Vector3 delta)
        {
            if (delta == Vector3.zero) return;
            transform.position += delta;
            SyncVisualRoot();
        }

        private void SyncVisualRoot()
        {
            if (_visualRoot != null) _visualRoot.SetPositionAndRotation(transform.position, transform.rotation);
        }

        public void HandOffDiamond(DiamondVisual target)
        {
            float unit = _designHeight / 10f;
            target.Configure(_lineMaterial, _diamondRadius * unit, _diamondWidth * unit,
                _diamondColor, _breathPeriod, _breathAmount, _elapsed);
            // 保留背景与远处圆环，仅移交主角图形，避免镜头或背景突然复位。
            if (_diamond != null) _diamond.enabled = false;
            if (_halo != null) _halo.enabled = false;
            if (_diamondFillRenderer != null) _diamondFillRenderer.enabled = false;
        }

        public void ResetSequence()
        {
            if (_diamond != null) _diamond.enabled = true;
            if (_halo != null) _halo.enabled = true;
            _elapsed = 0f;
            SetSequencePose(Vector2.zero, 0f, 0f, 0f, 1f);
            _previousRenderTime = 0f;
            for (int i = 0; i < ThreadCount; i++) _threadDynamics[i] = null;
        }

        public void SetSequencePose(Vector2 offset, float tension, float flash,
            float breakProgress, float ringVisibility)
        {
            _sequenceActive = true;
            _sequenceOffset = offset;
            _tension = Mathf.Clamp01(tension);
            _flash = Mathf.Clamp01(flash);
            _breakProgress = Mathf.Clamp01(breakProgress);
            _ringVisibility = Mathf.Clamp01(ringVisibility);
        }

        // 不等距的联系伸入未知空间，避免均匀放射的徽章感。控制点采用视口坐标。
        private static readonly Vector2[] FirstHandles =
        {
            new Vector2(0.47f, 0.64f), new Vector2(0.60f, 0.67f),
            new Vector2(0.37f, 0.22f), new Vector2(0.75f, 0.37f),
            new Vector2(0.61f, 0.27f)
        };
        private static readonly Vector2[] SecondHandles =
        {
            new Vector2(0.30f, 0.81f), new Vector2(0.74f, 0.86f),
            new Vector2(0.12f, 0.08f), new Vector2(0.93f, 0.62f),
            new Vector2(0.67f, 0.12f)
        };
        private static readonly float[] ThreadPresence = { 1f, 0.68f, 0.82f, 0.48f, 0.60f };

        private void OnEnable()
        {
            _elapsed = 0f;
            _previousRenderTime = 0f;
            for (int i = 0; i < ThreadCount; i++) _threadDynamics[i] = null;
            if (_viewCamera == null || _lineMaterial == null || _backgroundMaterial == null)
            {
                Debug.LogWarning("开场菱形需要指定正交摄像机、线条材质和背景材质。", this);
                return;
            }

            if (!_viewCamera.orthographic)
            {
                Debug.LogWarning("开场菱形需要使用正交摄像机。", this);
                return;
            }

            UpdateLayoutDimensions();
            CreateVisuals();
            RenderFrame(0f, Application.isPlaying ? 0f : 1f);
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _viewCamera || !isActiveAndEnabled) return;
            // 跟随和 Timeline 都可能在本组件的 LateUpdate 之后移动镜头。
            // 渲染前只同步屏幕背景与填充 UV，不重复推进悬线模拟或开场计时。
            SyncCameraBackground();
            SyncDiamondFillUvs();
        }

        private void SyncCameraBackground()
        {
            if (_backdrop == null || _backgroundMesh == null || _viewCamera == null) return;
            // 使用最终视口四角，兼容变焦、窗口比例以及宿主的缩放/旋转。
            for (int i = 0; i < 4; i++)
            {
                float x = i >= 2 ? 1f : 0f;
                float y = i == 1 || i == 2 ? 1f : 0f;
                Vector3 world = _viewCamera.ViewportToWorldPoint(new Vector3(x, y, 10.1f));
                _backgroundPoints[i] = _backdrop.InverseTransformPoint(world);
            }
            _backgroundMesh.vertices = _backgroundPoints;
            _backgroundMesh.RecalculateBounds();
        }

        private void SyncDiamondFillUvs()
        {
            if (_diamondFillMesh == null || _viewCamera == null || _visualRoot == null) return;
            for (int i = 0; i < 4; i++)
                _diamondFillUvs[i] = _viewCamera.WorldToViewportPoint(_visualRoot.TransformPoint(_diamondPoints[i]));
            _diamondFillMesh.uv = _diamondFillUvs;
        }

        private void LateUpdate()
        {
            if (_visualRoot == null || _viewCamera == null)
            {
                return;
            }

            // 纯表现不参与物理；编辑态保留静态构图，播放时按实际秒数驱动。
            if (Application.isPlaying)
            {
                _elapsed += Time.deltaTime;
            }
            else
            {
                // 编辑模式直接预览构图参数；摄像机变焦不再改变几何尺寸。
                UpdateLayoutDimensions();
            }

            // 宿主可能在 Awake 阶段被流程层整体平移，图形每帧跟随，避免只在创建时定位一次。
            SyncVisualRoot();

            float fade = !Application.isPlaying || _fadeInDuration <= 0f
                ? 1f : Mathf.SmoothStep(0f, 1f, _elapsed / _fadeInDuration);
            RenderFrame(_elapsed, fade);
        }

        private void UpdateLayoutDimensions()
        {
            _designHeight = Mathf.Max(0.1f, _layoutHeight);
            _designWidth = _designHeight * Mathf.Max(0.1f, _layoutAspect);
        }

        private void CreateVisuals()
        {
            var root = new GameObject("Opening Visuals (Generated)");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.transform.SetParent(transform, false);
            _visualRoot = root.transform;
            // 世界构图跟随宿主，摄像机位置与 Size 都不能重新定义世界布局。
            _visualRoot.SetPositionAndRotation(transform.position, transform.rotation);

            var background = new GameObject("Charcoal Background", typeof(MeshFilter), typeof(MeshRenderer));
            background.hideFlags = HideFlags.HideAndDontSave;
            background.transform.SetParent(_visualRoot, false);
            _backdrop = background.transform;
            _backgroundMesh = new Mesh { name = "Opening Background Quad", hideFlags = HideFlags.HideAndDontSave };
            _backgroundMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f),
                new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f)
            };
            _backgroundMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            _backgroundMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _backgroundMesh.RecalculateBounds();
            background.GetComponent<MeshFilter>().sharedMesh = _backgroundMesh;
            var backgroundRenderer = background.GetComponent<MeshRenderer>();
            backgroundRenderer.sharedMaterial = _backgroundMaterial;
            backgroundRenderer.sortingOrder = -20;

            for (int i = 0; i < ThreadCount; i++)
            {
                _threads[i] = CreateLine("Suspension Thread " + (i + 1), _smoothThreadPoints.Length, 0, false);
                _threads[i].widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0.75f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.85f));
            }

            _halo = CreateLine("Diamond Soft Edge", 4, 1, true);
            _diamond = CreateLine("Diamond Outline", 4, 2, true);
            if (_fillDiamondBackground)
            {
                var fill = new GameObject("Diamond Background Fill", typeof(MeshFilter), typeof(MeshRenderer));
                fill.hideFlags = HideFlags.HideAndDontSave;
                fill.transform.SetParent(_visualRoot, false);
                _diamondFillMesh = new Mesh { name = "Diamond Fill", hideFlags = HideFlags.HideAndDontSave };
                _diamondFillMesh.vertices = new Vector3[4];
                _diamondFillMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                fill.GetComponent<MeshFilter>().sharedMesh = _diamondFillMesh;
                _diamondFillMaterial = new Material(_backgroundMaterial) { renderQueue = 3000, hideFlags = HideFlags.HideAndDontSave };
                _diamondFillRenderer = fill.GetComponent<MeshRenderer>();
                _diamondFillRenderer.sharedMaterial = _diamondFillMaterial;
                _diamondFillRenderer.sortingOrder = 0;
            }
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i] = CreateLine("Outer Ring " + i, _ringPoints.Length, -2, true);
            }
        }

        private LineRenderer CreateLine(string objectName, int count, int order, bool loop)
        {
            var child = new GameObject(objectName, typeof(LineRenderer));
            child.hideFlags = HideFlags.HideAndDontSave;
            child.transform.SetParent(_visualRoot, false);
            var line = child.GetComponent<LineRenderer>();
            line.sharedMaterial = _lineMaterial;
            line.useWorldSpace = false;
            line.positionCount = count;
            line.loop = loop;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 3;
            line.numCapVertices = loop ? 0 : 3;
            line.sortingOrder = order;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void RenderFrame(float time, float fade)
        {
            // 线条和菱形使用初始世界尺度；只有背景继续覆盖摄像机视野。
            float height = _designHeight;
            float width = _designWidth;
            float unit = height / 10f;
            float cameraHeight = _viewCamera.orthographicSize * 2f;
            SyncCameraBackground();

            float breath = Mathf.Sin(time * Mathf.PI * 2f / Mathf.Max(0.1f, _breathPeriod));
            float radius = _diamondRadius * unit * (1f + breath * _breathAmount);
            float pixelUnit = cameraHeight / Mathf.Max(1, _viewCamera.pixelHeight);
            radius = Mathf.Max(radius, _minimumDiamondPixelRadius * pixelUnit);
            float diamondWidth = Mathf.Max(_diamondWidth * unit, _minimumDiamondPixelWidth * pixelUnit);
            Vector3 origin = ViewPoint(_viewportPosition, width, height);
            Vector3 center = origin + (Vector3)_sequenceOffset;
            center += new Vector3(Mathf.Sin(time * 0.63f) * 0.55f, Mathf.Sin(time * 0.87f), 0f)
                * (_sequenceActive ? 0f : _floatAmplitude * unit);
            _diamondPoints[0] = center + Vector3.up * radius;
            _diamondPoints[1] = center + Vector3.right * radius;
            _diamondPoints[2] = center + Vector3.down * radius;
            _diamondPoints[3] = center + Vector3.left * radius;
            _diamond.SetPositions(_diamondPoints);
            _halo.SetPositions(_diamondPoints);
            if (_diamondFillMesh != null)
            {
                // 使用屏幕位置对应的背景 UV，连暗角颜色也一致，避免出现一块异色菱形。
                _diamondFillMesh.vertices = _diamondPoints;
                SyncDiamondFillUvs();
                _diamondFillMesh.RecalculateBounds();
            }
            SetAppearance(_diamond, diamondWidth, _diamondColor, fade * (0.88f + breath * 0.12f));
            SetAppearance(_halo, diamondWidth * 3.5f, _diamondColor, fade * (0.055f + (breath + 1f) * 0.015f));
            DrawEnvironment(origin, unit, fade);

            float elapsed = Mathf.Max(0f, time - _previousRenderTime);
            _previousRenderTime = time;
            for (int i = 0; i < ThreadCount; i++)
            {
                _threads[i].enabled = _breakProgress < 1f;
                if (_breakProgress >= 1f) continue;
                Vector3 anchor = RingPoint(origin, unit, AnchorAngles[i] * Mathf.Deg2Rad, 0);
                Vector3 p1 = ViewPoint(FirstHandles[i], width, height);
                Vector3 p2 = ViewPoint(SecondHandles[i], width, height);
                p2 = origin + Vector3.ClampMagnitude(p2 - origin, _ringRadius * unit * 0.9f);
                Vector3 direction = (_threadDynamics[i] == null ? p1 - center : _threadDynamics[i].Points[1] - center).normalized;
                if (direction.sqrMagnitude < 0.001f) direction = (anchor - center).normalized;
                Vector3 start = center + direction * (radius / Mathf.Max(0.001f, Mathf.Abs(direction.x) + Mathf.Abs(direction.y)));
                if (_threadDynamics[i] == null)
                    _threadDynamics[i] = new OpeningThreadDynamics(start, p1, p2, anchor, SegmentCount);
                _threadDynamics[i].Step(start, anchor, elapsed, time * 8f / Mathf.Max(0.1f, _swayPeriod), _swayAmplitude * (1f - _tension * 0.7f), _breakProgress > 0f);
                SmoothThread(_threadDynamics[i].Points);
                _threads[i].SetPositions(_smoothThreadPoints);
                _threads[i].enabled = _breakProgress < 1f;
                SetThreadAppearance(_threads[i], _threadWidth * unit,
                    fade * Mathf.Lerp(ThreadPresence[i], 1f, _flash) * (1f - _breakProgress));
            }
        }

        private Vector3 RingPoint(Vector3 origin, float unit, float angle, int index)
        {
            float radius = (_ringRadius + index * _ringSpacing) * unit;
            return origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
        }

        private void SmoothThread(Vector3[] points)
        {
            // 只平滑绘制，不改变模拟位置；首尾直接使用约束端点，避免接头偏离。
            for (int i = 0; i < _smoothThreadPoints.Length - 1; i++)
            {
                int segment = i / 4;
                float t = (i % 4) / 4f;
                Vector3 a = points[Mathf.Max(0, segment - 1)];
                Vector3 b = points[segment];
                Vector3 c = points[segment + 1];
                Vector3 d = points[Mathf.Min(points.Length - 1, segment + 2)];
                _smoothThreadPoints[i] = 0.5f * ((2f * b) + (-a + c) * t
                    + (2f * a - 5f * b + 4f * c - d) * t * t
                    + (-a + 3f * b - 3f * c + d) * t * t * t);
            }
            _smoothThreadPoints[_smoothThreadPoints.Length - 1] = points[points.Length - 1];
        }

        private void DrawEnvironment(Vector3 origin, float unit, float fade)
        {
            // 恰好两个同心圆：内圈亮、外圈暗。悬线复用内圈的同一坐标函数。
            for (int i = 0; i < _rings.Length; i++)
            {
                for (int j = 0; j < _ringPoints.Length; j++)
                    _ringPoints[j] = RingPoint(origin, unit, j * Mathf.PI * 2f / _ringPoints.Length, i);
                _rings[i].SetPositions(_ringPoints);
                SetAppearance(_rings[i], (i == 0 ? 0.055f : 0.035f) * unit,
                    _diamondColor, fade * (_sequenceActive ? _ringVisibility : 1f) * (i == 0 ? 0.55f : 0.19f));
            }
        }

        private void SetThreadAppearance(LineRenderer line, float width, float fade)
        {
            // 近处保留一点生命的暖色，远处融入冷色未知。复用数组，避免逐帧分配。
            Color lit = Color.Lerp(_threadColor, new Color(1f, 0.9f, 0.62f), _flash);
            _threadColorKeys[0] = new GradientColorKey(Color.Lerp(lit, _diamondColor, 0.32f * (1f - _flash)), 0f);
            _threadColorKeys[1] = new GradientColorKey(lit, 0.22f);
            _threadColorKeys[2] = new GradientColorKey(lit, 1f);
            float alpha = Mathf.Lerp(_threadColor.a, 1f, _flash) * fade;
            _threadAlphaKeys[0] = new GradientAlphaKey(alpha * 0.72f, 0f);
            _threadAlphaKeys[1] = new GradientAlphaKey(alpha, 0.18f);
            _threadAlphaKeys[2] = new GradientAlphaKey(alpha * 0.75f, 0.65f);
            _threadAlphaKeys[3] = new GradientAlphaKey(alpha * 0.72f, 1f);
            _threadGradient.SetKeys(_threadColorKeys, _threadAlphaKeys);
            line.colorGradient = _threadGradient;
            line.widthMultiplier = width;
        }

        private static Vector3 ViewPoint(Vector2 viewport, float width, float height)
        {
            return new Vector3((viewport.x - 0.5f) * width, (viewport.y - 0.5f) * height, 0f);
        }

        private static void SetAppearance(LineRenderer line, float width, Color color, float alpha)
        {
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
            line.widthMultiplier = width;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            // 临时对象不写入场景；退出播放、脚本重载或重复开关时回收。
            if (_visualRoot != null)
            {
                _visualRoot.gameObject.SetActive(false);
                Release(_visualRoot.gameObject);
            }

            if (_backgroundMesh != null)
            {
                Release(_backgroundMesh);
            }

            _visualRoot = null;
            _backgroundMesh = null;
            if (_diamondFillMesh != null) Release(_diamondFillMesh);
            if (_diamondFillMaterial != null) Release(_diamondFillMaterial);
            _diamondFillMesh = null;
            _diamondFillMaterial = null;
            _diamondFillRenderer = null;
        }

        private static void Release(Object value)
        {
            if (Application.isPlaying)
            {
                Destroy(value);
            }
            else
            {
                DestroyImmediate(value);
            }
        }
    }
}
