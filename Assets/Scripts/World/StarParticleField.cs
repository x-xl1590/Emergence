using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>同一世界的星芒共用一个有上限的粒子系统，仅显示轨迹和消散，不做命中检测。</summary>
    public sealed class StarParticleField : MonoBehaviour
    {
        private static readonly Dictionary<WorldVisualGroup, StarParticleField> Fields = new Dictionary<WorldVisualGroup, StarParticleField>();
        private WorldVisualGroup _group;
        private ParticleSystem _particles;
        private ParticleSystemRenderer _renderer;
        private readonly List<TrailRenderer> _tails = new List<TrailRenderer>();
        private readonly List<float> _tailExpires = new List<float>();

        public TrailRenderer CreateTail(Transform source, Material material, float width, float opacity, float lifetime)
        {
            var root = new GameObject("Meteor Tail");
            root.transform.SetParent(source, false);
            var tail = root.AddComponent<TrailRenderer>();
            tail.sharedMaterial = material;
            tail.time = lifetime;
            tail.minVertexDistance = .015f;
            tail.widthMultiplier = width;
            tail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, .94f, .72f), 0f),
                new GradientColorKey(new Color(1f, .67f, .23f), .5f), new GradientColorKey(new Color(.7f, .35f, .08f), 1f) },
                new[] { new GradientAlphaKey(opacity, 0f), new GradientAlphaKey(opacity * .55f, .45f), new GradientAlphaKey(0f, 1f) });
            tail.colorGradient = gradient;
            tail.textureMode = LineTextureMode.Stretch;
            tail.alignment = LineAlignment.View;
            // 端点停在星核内，避免圆帽越过亮核形成一块突出的亮斑。
            tail.numCapVertices = 0;
            tail.sortingOrder = 58;
            tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tail.receiveShadows = false;
            tail.Clear();
            _group.Register(tail);
            _tails.Add(tail);
            _tailExpires.Add(float.PositiveInfinity);
            return tail;
        }

        public void ReleaseTail(TrailRenderer tail)
        {
            if (tail == null) return;
            int index = _tails.IndexOf(tail);
            if (index < 0 || !float.IsPositiveInfinity(_tailExpires[index])) return;
            // 命中后只留下无碰撞光尾；主体立即销毁，尾巴按原时间自然消退。
            tail.emitting = false;
            // 父层级停用时 Unity 禁止换父对象；清空不可见尾迹，交给统一回收或父对象销毁。
            // 正常命中仍走下面的脱离流程，保留可见尾迹的自然渐隐。
            if (!tail.gameObject.activeInHierarchy)
            {
                tail.Clear();
                _tailExpires[index] = Time.time;
                return;
            }
            tail.transform.SetParent(transform, true);
            _tailExpires[index] = Time.time + tail.time;
        }

        private void LateUpdate()
        {
            for (int i = _tails.Count - 1; i >= 0; i--)
            {
                if (_tails[i] != null && Time.time < _tailExpires[i]) continue;
                if (_group != null) _group.Unregister(_tails[i]);
                if (_tails[i] != null) Destroy(_tails[i].gameObject);
                _tails.RemoveAt(i);
                _tailExpires.RemoveAt(i);
            }
        }

        public static StarParticleField GetOrCreate(WorldVisualGroup group, Material material)
        {
            if (group == null || material == null) return null;
            if (Fields.TryGetValue(group, out var existing) && existing != null) return existing;
            var root = new GameObject("Star Particle Field");
            root.transform.SetParent(group.transform, false);
            var field = root.AddComponent<StarParticleField>();
            field.Initialize(group, material);
            Fields[group] = field;
            return field;
        }

        private void Initialize(WorldVisualGroup group, Material material)
        {
            _group = group;
            _particles = gameObject.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.maxParticles = 4096;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = _particles.emission; emission.enabled = false;
            var shape = _particles.shape; shape.enabled = false;
            var collision = _particles.collision; collision.enabled = false;
            var trigger = _particles.trigger; trigger.enabled = false;
            var color = _particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.45f, .45f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var size = _particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .18f));
            _renderer = GetComponent<ParticleSystemRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.renderMode = ParticleSystemRenderMode.Billboard;
            _renderer.alignment = ParticleSystemRenderSpace.World;
            _renderer.sortingOrder = 59;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            group.Register(_renderer);
            _particles.Play();
        }

        public void Emit(Vector3 position, Vector2 velocity, Vector2 size, Color color, float lifetime, float angle)
        {
            if (_particles == null || !isActiveAndEnabled || _particles.particleCount >= 4096) return;
            var particle = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize3D = new Vector3(size.x, size.y, 1f),
                startColor = color,
                startLifetime = lifetime,
                rotation = angle,
                applyShapeToPosition = false
            };
            _particles.Emit(particle, 1);
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(_group, null))
            {
                if (_group != null) _group.Unregister(_renderer);
                foreach (var tail in _tails)
                {
                    if (_group != null) _group.Unregister(tail);
                    if (tail != null) Destroy(tail.gameObject);
                }
                if (Fields.TryGetValue(_group, out var field) && field == this) Fields.Remove(_group);
            }
        }
    }
}
