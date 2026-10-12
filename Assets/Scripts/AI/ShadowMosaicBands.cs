using Perception.World;
using UnityEngine;

namespace Perception.AI
{
    /// <summary>将独立马赛克长条贴到黑影实际动画帧上，只读取身体和动画状态。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(250)]
    public sealed class ShadowMosaicBands : MonoBehaviour
    {
        private const int PoseCount = 4;
        private const int BodyFrameCount = 16;
        private const int EffectFrameCount = 8;
        private const string UpperName = "Mosaic Band - Upper";
        private const string LowerName = "Mosaic Band - Lower";

        [Tooltip("同一身体节点上的黑影渲染器；这里只读取，不修改身体。")]
        [SerializeField] private SpriteRenderer _body;
        [Tooltip("怪物根节点已有的四方向动画驱动，只读取行走状态和 Animator 时间。")]
        [SerializeField] private FourDirectionAnimator _fourDirectionAnimator;
        [Tooltip("四方向各四帧，顺序必须与身体图集一致，用实际 Sprite 判断方向和姿势。")]
        [SerializeField] private Sprite[] _shadowFrames = new Sprite[BodyFrameCount];
        [Tooltip("紫红碎块马赛克长条的八帧，按图集从左到右、从上到下排列。")]
        [SerializeField] private Sprite[] _effectFrames = new Sprite[EffectFrameCount];
        [Tooltip("持久化的上部长条渲染器，由配置方法创建或复用。")]
        [SerializeField] private SpriteRenderer _upper;
        [Tooltip("持久化的下部长条渲染器，与上部长条错开四个效果帧。")]
        [SerializeField] private SpriteRenderer _lower;
        [Tooltip("每个身体帧的上部长条中心，单位是身体原图像素，原点在左上角。")]
        [SerializeField] private Vector2[] _upperAnchors = new Vector2[BodyFrameCount];
        [Tooltip("每个身体帧的下部长条中心，单位是身体原图像素，原点在左上角。")]
        [SerializeField] private Vector2[] _lowerAnchors = new Vector2[BodyFrameCount];
        [Tooltip("上部长条整格尺寸，单位是身体原图像素，包含效果格子的透明留白。")]
        [SerializeField] private Vector2 _upperSizePixels = new Vector2(780f, 70f);
        [Tooltip("下部长条整格尺寸，单位是身体原图像素，包含效果格子的透明留白。")]
        [SerializeField] private Vector2 _lowerSizePixels = new Vector2(520f, 60f);

        public SpriteRenderer UpperRenderer => _upper;
        public SpriteRenderer LowerRenderer => _lower;

        private void Awake() => CacheReferences();

        private void OnEnable()
        {
            CacheReferences();
            EnsureRenderers();
            Refresh();
        }

        private void OnDisable() => HideLayers();

        // Animator 已经采样出身体 Sprite；随后更新锚点，避免姿势切换时抢跑一帧。
        private void LateUpdate() => Refresh();

        /// <summary>编辑期接线入口；子节点和引用会随场景保存，重复配置不新增长条。</summary>
        public void Configure(SpriteRenderer body, FourDirectionAnimator fourDirectionAnimator,
            Sprite[] shadowFrames, Sprite[] effectFrames, Vector2[] upperAnchors,
            Vector2[] lowerAnchors, Vector2 upperSizePixels, Vector2 lowerSizePixels)
        {
            HideLayers();
            _body = body;
            _fourDirectionAnimator = fourDirectionAnimator;
            _shadowFrames = CopySprites(shadowFrames, BodyFrameCount);
            _effectFrames = CopySprites(effectFrames, EffectFrameCount);
            _upperAnchors = CopyAnchors(upperAnchors);
            _lowerAnchors = CopyAnchors(lowerAnchors);
            _upperSizePixels = upperSizePixels;
            _lowerSizePixels = lowerSizePixels;
            CacheReferences();
            EnsureRenderers();
            Refresh();
        }

        private static Sprite[] CopySprites(Sprite[] source, int count)
        {
            if (source == null || source.Length != count) return new Sprite[0];
            var result = new Sprite[count];
            System.Array.Copy(source, result, count);
            return result;
        }

        private static Vector2[] CopyAnchors(Vector2[] source)
        {
            if (source == null || source.Length != BodyFrameCount) return new Vector2[0];
            var result = new Vector2[BodyFrameCount];
            System.Array.Copy(source, result, BodyFrameCount);
            return result;
        }

        private void CacheReferences()
        {
            if (_body == null) _body = GetComponent<SpriteRenderer>();
            if (_fourDirectionAnimator == null)
                _fourDirectionAnimator = GetComponentInParent<FourDirectionAnimator>();
        }

        private void EnsureRenderers()
        {
            if (_body == null) return;
            _upper = EnsureRenderer(_upper, UpperName);
            _lower = EnsureRenderer(_lower, LowerName);
        }

        private SpriteRenderer EnsureRenderer(SpriteRenderer existing, string childName)
        {
            Transform parent = _body.transform;
            if (existing == _body || existing == null || existing.transform.parent != parent ||
                existing.gameObject.name != childName)
            {
                Transform child = parent.Find(childName);
                if (child == null)
                {
                    var childObject = new GameObject(childName);
                    child = childObject.transform;
                    child.SetParent(parent, false);
                }
                existing = child.GetComponent<SpriteRenderer>();
                if (existing == null) existing = child.gameObject.AddComponent<SpriteRenderer>();
            }
            existing.gameObject.layer = _body.gameObject.layer;
            existing.transform.localRotation = Quaternion.identity;
            return existing;
        }

        /// <summary>供现场接线和隔离验证调用；不分配数组，不寻找组件，不更改动画或物理。</summary>
        public void Refresh()
        {
            if (!isActiveAndEnabled || _body == null || !_body.enabled ||
                !_body.gameObject.activeInHierarchy || _body.forceRenderingOff ||
                _body.sprite == null || _upper == null || _lower == null ||
                _fourDirectionAnimator == null || !HasValidData() ||
                !TryFindBodyFrame(_body.sprite, out int bodyFrame))
            {
                HideLayers();
                return;
            }

            float phase = ReadAnimationPhase();
            int pose = bodyFrame % PoseCount;
            int effectFrame;
            if (_fourDirectionAnimator.IsMoving)
            {
                // 身体每姿势持续 0.2 秒，长条每 0.1 秒换帧；两者共用 0.8 秒周期。
                float withinPose = Mathf.Repeat(phase * PoseCount, 1f);
                effectFrame = pose * 2 + (withinPose >= 0.5f ? 1 : 0);
            }
            else
            {
                effectFrame = Mathf.Min(EffectFrameCount - 1,
                    Mathf.FloorToInt(phase * EffectFrameCount));
            }

            Sprite upperSprite = _effectFrames[effectFrame];
            Sprite lowerSprite = _effectFrames[(effectFrame + EffectFrameCount / 2) % EffectFrameCount];
            if (!HasValidSprite(upperSprite) || !HasValidSprite(lowerSprite) ||
                !HasValidSprite(_body.sprite))
            {
                HideLayers();
                return;
            }

            ApplyLayer(_upper, upperSprite, _upperAnchors[bodyFrame], _upperSizePixels, 1);
            ApplyLayer(_lower, lowerSprite, _lowerAnchors[bodyFrame], _lowerSizePixels, 2);
        }

        private bool HasValidData()
        {
            return _shadowFrames != null && _shadowFrames.Length == BodyFrameCount &&
                _effectFrames != null && _effectFrames.Length == EffectFrameCount &&
                _upperAnchors != null && _upperAnchors.Length == BodyFrameCount &&
                _lowerAnchors != null && _lowerAnchors.Length == BodyFrameCount &&
                IsPositiveSize(_upperSizePixels) && IsPositiveSize(_lowerSizePixels);
        }

        private bool TryFindBodyFrame(Sprite sprite, out int frame)
        {
            for (int i = 0; i < BodyFrameCount; i++)
            {
                if (_shadowFrames[i] != sprite) continue;
                frame = i;
                return IsFinite(_upperAnchors[i]) && IsFinite(_lowerAnchors[i]);
            }
            frame = 0;
            return false;
        }

        private float ReadAnimationPhase()
        {
            Animator animator = _fourDirectionAnimator.VisualAnimator;
            if (animator == null || animator.runtimeAnimatorController == null ||
                !animator.isInitialized || animator.layerCount == 0) return 0f;
            float normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            return IsFinite(normalizedTime) ? Mathf.Repeat(normalizedTime, 1f) : 0f;
        }

        private void ApplyLayer(SpriteRenderer layer, Sprite effectSprite, Vector2 anchor,
            Vector2 sizePixels, int sortingOffset)
        {
            Sprite bodySprite = _body.sprite;
            float bodyPpu = bodySprite.pixelsPerUnit;
            Rect bodyRect = bodySprite.rect;
            Rect effectRect = effectSprite.rect;
            float effectPpu = effectSprite.pixelsPerUnit;
            Vector2 localScale = new Vector2(
                sizePixels.x * effectPpu / (bodyPpu * effectRect.width),
                sizePixels.y * effectPpu / (bodyPpu * effectRect.height));
            Vector2 position = new Vector2(
                (anchor.x - bodySprite.pivot.x) / bodyPpu,
                (bodyRect.height - anchor.y - bodySprite.pivot.y) / bodyPpu);
            if (_body.flipX) position.x = -position.x;
            if (_body.flipY) position.y = -position.y;

            // 锚点指向整格中心；补偿效果自身的 pivot，非中心 pivot 也不会错位。
            Vector2 effectCenter = new Vector2(
                (effectRect.width * 0.5f - effectSprite.pivot.x) * localScale.x / effectPpu,
                (effectRect.height * 0.5f - effectSprite.pivot.y) * localScale.y / effectPpu);
            if (_body.flipX) effectCenter.x = -effectCenter.x;
            if (_body.flipY) effectCenter.y = -effectCenter.y;
            position -= effectCenter;

            Transform layerTransform = layer.transform;
            layerTransform.localPosition = new Vector3(position.x, position.y, 0f);
            layerTransform.localRotation = Quaternion.identity;
            layerTransform.localScale = new Vector3(localScale.x, localScale.y, 1f);
            layer.gameObject.layer = _body.gameObject.layer;
            layer.sprite = effectSprite;
            layer.drawMode = SpriteDrawMode.Simple;
            layer.sharedMaterial = _body.sharedMaterial;
            layer.color = _body.color;
            layer.sortingLayerID = _body.sortingLayerID;
            layer.sortingOrder = _body.sortingOrder + sortingOffset;
            layer.spriteSortPoint = _body.spriteSortPoint;
            layer.maskInteraction = _body.maskInteraction;
            layer.flipX = _body.flipX;
            layer.flipY = _body.flipY;
            layer.forceRenderingOff = _body.forceRenderingOff;
            layer.enabled = true;
        }

        private static bool HasValidSprite(Sprite sprite)
        {
            return sprite != null && sprite.pixelsPerUnit > 0f &&
                IsFinite(sprite.pixelsPerUnit) && sprite.rect.width > 0f && sprite.rect.height > 0f &&
                IsFinite(sprite.rect.width) && IsFinite(sprite.rect.height) && IsFinite(sprite.pivot);
        }

        private static bool IsPositiveSize(Vector2 value)
        {
            return IsFinite(value) && value.x > 0f && value.y > 0f;
        }

        private static bool IsFinite(Vector2 value) => IsFinite(value.x) && IsFinite(value.y);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void HideLayers()
        {
            if (_upper != null && _upper != _body) _upper.enabled = false;
            if (_lower != null && _lower != _body) _lower.enabled = false;
        }
    }
}
