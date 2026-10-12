using Perception.Senses;
using Perception.World;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>把感官关闭状态映射到独立遮挡层；读取人物实际动画帧，不干预状态、移动或 Animator。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PlayerSenseOcclusion : MonoBehaviour
    {
        private const int DirectionCount = 4;
        private const int PoseCount = 4;
        private const int EffectFrameCount = 8;
        private const string LayerPrefix = "Sense Occlusion - ";

        [SerializeField] private PlayerSenseOcclusionLibrary _library;
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerAppearance _appearance;
        [SerializeField] private FourDirectionAnimator _fourDirectionAnimator;
        [SerializeField] private SpriteRenderer _character;
        [SerializeField] private SpriteRenderer[] _layerRenderers = new SpriteRenderer[0];

        private SenseController _subscribedSenses;

        public PlayerSenseOcclusionLibrary Library => _library;
        public SpriteRenderer[] LayerRenderers => _layerRenderers;

        private void Awake() => CacheReferences();

        private void OnEnable()
        {
            CacheReferences();
            EnsureLayerRenderers();
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            HideLayers();
        }

        private void OnDestroy() => Unsubscribe();

        /// <summary>编辑期安装器可调用；所创建的子渲染器和引用会随场景持久化。</summary>
        public void Configure(PlayerSenseOcclusionLibrary library, SenseController senses,
            PlayerAppearance appearance, FourDirectionAnimator fourDirectionAnimator)
        {
            Unsubscribe();
            _library = library;
            _senses = senses;
            _appearance = appearance;
            _fourDirectionAnimator = fourDirectionAnimator;
            _character = appearance != null ? appearance.CharacterRenderer : null;
            CacheReferences();
            EnsureLayerRenderers();
            if (isActiveAndEnabled) Subscribe();
            Refresh();
        }

        private void CacheReferences()
        {
            if (_appearance == null) _appearance = GetComponentInParent<PlayerAppearance>();
            if (_senses == null && _appearance != null) _senses = _appearance.GetComponent<SenseController>();
            if (_senses == null) _senses = GetComponentInParent<SenseController>();
            if (_fourDirectionAnimator == null && _appearance != null)
                _fourDirectionAnimator = _appearance.GetComponent<FourDirectionAnimator>();
            if (_fourDirectionAnimator == null)
                _fourDirectionAnimator = GetComponentInParent<FourDirectionAnimator>();
            if (_character == null && _appearance != null) _character = _appearance.CharacterRenderer;
            if (_character == null) _character = GetComponent<SpriteRenderer>();
        }

        private void Subscribe()
        {
            if (_senses == null || _subscribedSenses == _senses) return;
            Unsubscribe();
            _subscribedSenses = _senses;
            _subscribedSenses.Changed += OnSenseChanged;
        }

        private void Unsubscribe()
        {
            if (_subscribedSenses != null) _subscribedSenses.Changed -= OnSenseChanged;
            _subscribedSenses = null;
        }

        private void OnSenseChanged(SenseChange change) => Refresh();

        // Animator 在 Update 后采样 Sprite；这里读取实际结果，防止动画边界的锚点抢跑一帧。
        private void LateUpdate() => Refresh();

        private void EnsureLayerRenderers()
        {
            if (_library == null || _library.parts == null || _character == null) return;
            SpriteRenderer[] previous = _layerRenderers ?? new SpriteRenderer[0];
            var next = new SpriteRenderer[_library.parts.Length];
            for (int i = 0; i < next.Length; i++)
            {
                PlayerSenseOcclusionLibrary.Part part = _library.parts[i];
                if (part == null) continue;
                string partId = string.IsNullOrEmpty(part.id) ? i.ToString() : part.id;
                string childName = LayerPrefix + partId;
                SpriteRenderer layer = i < previous.Length ? previous[i] : null;
                if (layer == null)
                {
                    Transform child = _character.transform.Find(childName);
                    if (child != null) layer = child.GetComponent<SpriteRenderer>();
                }
                if (layer == null)
                {
                    var child = new GameObject(childName, typeof(SpriteRenderer));
                    child.transform.SetParent(_character.transform, false);
                    layer = child.GetComponent<SpriteRenderer>();
                }
                if (layer.transform.parent != _character.transform)
                    layer.transform.SetParent(_character.transform, false);
                layer.gameObject.name = childName;
                layer.gameObject.layer = _character.gameObject.layer;
                layer.enabled = false;
                layer.drawMode = SpriteDrawMode.Simple;
                next[i] = layer;
            }
            // 重接较少的部位时只隐藏旧层，不删除可能包含用户编辑的对象。
            for (int i = 0; i < previous.Length; i++)
            {
                SpriteRenderer oldLayer = previous[i];
                if (oldLayer == null) continue;
                bool retained = false;
                for (int j = 0; j < next.Length; j++)
                    if (next[j] == oldLayer) { retained = true; break; }
                if (!retained) oldLayer.enabled = false;
            }
            _layerRenderers = next;
        }

        /// <summary>同时响应感官事件和逐帧身体显隐；缺少接线或素材时安全隐藏，不逐帧报错。</summary>
        public void Refresh()
        {
            if (!isActiveAndEnabled || _library == null || _library.parts == null || _senses == null ||
                !_senses.isActiveAndEnabled || _character == null || !_character.enabled ||
                !_character.gameObject.activeInHierarchy || _character.sprite == null ||
                !IsExtentValid(_library.characterCellSize) ||
                !TryGetCharacterPose(_character.sprite, out int direction, out int pose))
            {
                HideLayers();
                return;
            }

            float phase = GetAnimationPhase();
            bool walking = _fourDirectionAnimator != null && _fourDirectionAnimator.IsMoving;
            int effectFrame;
            if (walking)
            {
                float withinPose = Mathf.Repeat(phase * PoseCount, 1f);
                effectFrame = pose * 2 + (withinPose >= 0.5f ? 1 : 0);
            }
            else
            {
                pose = 0;
                effectFrame = Mathf.Min(EffectFrameCount - 1, Mathf.FloorToInt(phase * EffectFrameCount));
            }

            if (_layerRenderers == null) return;
            for (int i = 0; i < _layerRenderers.Length; i++)
            {
                SpriteRenderer layer = _layerRenderers[i];
                if (layer == null) continue;
                PlayerSenseOcclusionLibrary.Part part = i < _library.parts.Length ? _library.parts[i] : null;
                PlayerSenseOcclusionLibrary.Placement placement = part != null && part.directions != null &&
                    direction < part.directions.Length ? part.directions[direction] : null;
                if (part == null || !IsSingleSense(part.sense) || _senses.IsEnabled(part.sense) ||
                    placement == null || !placement.visible || !IsExtentValid(part.baseArtExtent) ||
                    !IsExtentValid(placement.artExtent) || placement.centers == null ||
                    pose >= placement.centers.Length || !IsPointValid(placement.centers[pose]) ||
                    part.frames == null || effectFrame >= part.frames.Length || part.frames[effectFrame] == null)
                {
                    layer.enabled = false;
                    continue;
                }

                Sprite bodySprite = _character.sprite;
                Vector2 spriteSize = bodySprite.rect.size;
                float ppu = bodySprite.pixelsPerUnit;
                if (!IsExtentValid(spriteSize) || !IsFinite(ppu) || ppu <= 0f)
                {
                    layer.enabled = false;
                    continue;
                }
                Vector2 center = placement.centers[pose];
                Vector2 cell = _library.characterCellSize;
                // 图库坐标从左上起算；Sprite pivot 使用当前原画格的原生像素，不能把它当世界坐标。
                Vector2 relative = new Vector2(center.x / cell.x - bodySprite.pivot.x / spriteSize.x,
                    1f - center.y / cell.y - bodySprite.pivot.y / spriteSize.y);
                layer.transform.localPosition = new Vector3(relative.x * spriteSize.x / ppu,
                    relative.y * spriteSize.y / ppu, 0f);
                layer.transform.localScale = new Vector3(placement.artExtent.x / part.baseArtExtent.x,
                    placement.artExtent.y / part.baseArtExtent.y, 1f);
                float angle = placement.angles != null && pose < placement.angles.Length ? placement.angles[pose] : 0f;
                layer.transform.localRotation = Quaternion.Euler(0f, 0f, IsFinite(angle) ? angle : 0f);
                layer.sprite = part.frames[effectFrame];
                layer.flipX = placement.mirrorX;
                layer.flipY = false;
                layer.sharedMaterial = _character.sharedMaterial;
                layer.sortingLayerID = _character.sortingLayerID;
                layer.sortingOrder = _character.sortingOrder + placement.sortingOffset;
                layer.spriteSortPoint = _character.spriteSortPoint;
                layer.color = _character.color;
                layer.enabled = true;
            }
        }

        private bool TryGetCharacterPose(Sprite sprite, out int direction, out int pose)
        {
            direction = 0;
            pose = 0;
            if (_library.characterFrames == null) return false;
            int count = Mathf.Min(DirectionCount * PoseCount, _library.characterFrames.Length);
            for (int i = 0; i < count; i++)
            {
                if (_library.characterFrames[i] != sprite) continue;
                direction = i / PoseCount;
                pose = i % PoseCount;
                return true;
            }
            return false;
        }

        private float GetAnimationPhase()
        {
            Animator animator = _fourDirectionAnimator != null ? _fourDirectionAnimator.VisualAnimator : null;
            if (animator == null || animator.runtimeAnimatorController == null || !animator.isInitialized ||
                animator.layerCount == 0) return 0f;
            float normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            return IsFinite(normalizedTime) ? Mathf.Repeat(normalizedTime, 1f) : 0f;
        }

        private void HideLayers()
        {
            if (_layerRenderers == null) return;
            for (int i = 0; i < _layerRenderers.Length; i++)
                if (_layerRenderers[i] != null) _layerRenderers[i].enabled = false;
        }

        private static bool IsSingleSense(SenseKind kind) => kind == SenseKind.Vision || kind == SenseKind.Hearing ||
            kind == SenseKind.Touch || kind == SenseKind.Smell;

        private static bool IsExtentValid(Vector2 extent) => IsPointValid(extent) && extent.x > 0f && extent.y > 0f;
        private static bool IsPointValid(Vector2 point) => IsFinite(point.x) && IsFinite(point.y);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
