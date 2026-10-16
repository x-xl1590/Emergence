using System;
using System.Collections.Generic;
using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.Ending
{
    /// <summary>固定场地的四感官编排；走过的旧迹参与下一轮路线选择，不决定死亡选择或结局。</summary>
    public sealed class EndingBarrage : MonoBehaviour
    {
        [Serializable]
        public sealed class Pattern
        {
            public SenseKind Sense;
            [Tooltip("发射批次间隔；嗅觉按实际路径间距采样，不使用此项。")]
            [Min(.1f)] public float Interval = 2f;
            [Tooltip("相对于玩家移动速度。")][Min(0f)] public float SpeedRatio = .65f;
            [Tooltip("相对于玩家碰撞直径；粒子外光不参与碰撞。")][Min(.1f)] public float DiameterRatio = .45f;
            [Range(.1f, 1f)] public float HitRatio = .8f;
            [Min(0f)] public float WarningSeconds = .8f;
            public Color Color = Color.white;
            public AudioClip WarningClip;
        }

        [SerializeField] private EndingBattle _battle;
        [SerializeField] private EndingProjectile _projectilePrefab;
        [SerializeField] private Pattern[] _patterns =
        {
            new Pattern { Sense = SenseKind.Vision, Interval = 1.25f, SpeedRatio = .6f, DiameterRatio = .42f, HitRatio = .68f, WarningSeconds = .72f, Color = new Color(.92f,.84f,.57f) },
            new Pattern { Sense = SenseKind.Hearing, Interval = 5.4f, SpeedRatio = .72f, DiameterRatio = .42f, HitRatio = .68f, WarningSeconds = .9f, Color = new Color(.5f,.85f,.9f) },
            new Pattern { Sense = SenseKind.Touch, Interval = 1.2f, SpeedRatio = .5f, DiameterRatio = .42f, HitRatio = .64f, WarningSeconds = 1.05f, Color = new Color(.94f,.59f,.48f) },
            new Pattern { Sense = SenseKind.Smell, Interval = .1f, SpeedRatio = 0f, DiameterRatio = .42f, HitRatio = .78f, WarningSeconds = .85f, Color = new Color(.65f,.8f,.54f) }
        };
        [Header("阶段密度")]
        [Tooltip("三个阶段的发射间隔倍率；小于 1 更密集，不增加飞行速度。")]
        [SerializeField] private float[] _stageIntervalMultipliers = { 1.4f, 1f, .82f };
        [Tooltip("每轮视觉扇形的射线数；中间留一条随扇形转动的缺口。")]
        [SerializeField] private int[] _visionRayCounts = { 9, 11, 13 };
        [SerializeField, Min(40)] private int _maxProjectiles = 480;
        [SerializeField, Range(0f, .15f)] private float _variation = .04f;

        [Header("视觉：双固定光源交替扫掠")]
        [SerializeField, Range(40f, 140f)] private float _visionFanDegrees = 100f;
        [SerializeField, Range(0f, 30f)] private float _visionSweepDegrees = 22f;
        [SerializeField, Min(3f)] private float _phraseSeconds = 12f;
        [Tooltip("发射位置在场地边缘外的距离，以玩家直径为单位。")]
        [SerializeField, Min(.6f)] private float _outsideSpawnDiameters = 1.2f;

        [Header("听觉：左右交替的错落两拍")]
        [SerializeField, Min(.2f)] private float _hearingBeatGap = .72f;
        [SerializeField, Min(2f)] private float _hearingGapDiameters = 3.8f;
        [SerializeField] private AudioSource _warningAudio;
        [SerializeField, Range(0f, 30f)] private float _hearingAngleScatter = 12f;
        [SerializeField, Range(0f, .4f)] private float _hearingSpeedScatter = .18f;

        [Header("触觉：随机边缘进入、随机转向")]
        [SerializeField] private int[] _touchBurstCounts = { 5, 7, 9 };
        [Tooltip("每颗弹丸重新随机选择飞行方向的间隔范围，单位秒。")]
        [SerializeField] private Vector2 _touchTurnInterval = new Vector2(.65f, 1.4f);
        [Tooltip("向随机方向转弯的最大角速度；不会跟踪玩家。")]
        [SerializeField, Min(1f)] private float _touchTurnDegrees = 140f;

        [Header("嗅觉：旧迹先可见、后危险")]
        [SerializeField, Min(.2f)] private float _smellHistorySeconds = 2f;
        [SerializeField, Min(.2f)] private float _smellDangerSeconds = 3.4f;
        [Tooltip("停留也会留下气味，避免站在缺口内一直不动。")]
        [SerializeField, Min(.2f)] private float _smellLingerSeconds = .9f;
        [SerializeField, Min(1)] private int _maxSmell = 160;
        [Tooltip("沿实际走过的折线路径布点，间距以嗅觉弹丸直径为单位，小于 1 更密集。")]
        [SerializeField, Range(.3f, 2f)] private float _smellSpacing = .85f;

        private readonly List<EndingProjectile> _active = new List<EndingProjectile>(240);
        private readonly float[] _next = new float[4];
        private float _clock, _grace, _secondBeat = -1f, _hearingGapY, _lastTraceTime;
        private int _visionWave, _hearingWave, _side = -1;
        private Vector2 _lastTrace, _lastPathPosition;
        private float _traceDistance;
        private bool _hasTrace;

        public int ActiveCount => _active.Count;

        public int CountActive(SenseKind kind)
        {
            int count = 0;
            foreach (var projectile in _active)
                if (projectile != null && projectile.Kind == kind) count++;
            return count;
        }

        public void ResetSegment(float grace)
        {
            Clear();
            _clock = 0f; _grace = Mathf.Max(0f, grace);
            _visionWave = _hearingWave = 0;
            _hasTrace = false; _lastTraceTime = 0f;
            // 只有首阶段逐项介绍；后两段死亡重试很快恢复完整组合。
            bool first = _battle != null && _battle.Segment == 0;
            _next[0] = _grace;
            _next[1] = _grace + (first ? 3f : 1.2f);
            _next[2] = _grace + (first ? 6f : 1.8f);
            _next[3] = _grace + (first ? 8f : .5f);
        }

        public void AdvanceStage()
        {
            // 完成阶段只增加后续密度，已出现的弹幕、嗅觉旧迹和两拍节奏自然继续。
            for (int i = 0; i < _next.Length; i++)
                if (i < _patterns.Length && _patterns[i] != null)
                    _next[i] = Mathf.Min(_next[i], _clock + Interval(_patterns[i]));
        }

        public void ShatterSense(SenseKind kind)
        {
            foreach (var projectile in _active)
                if (projectile != null && projectile.Kind == kind) projectile.Shatter();
        }

        public void Clear()
        {
            foreach (var projectile in _active)
                if (projectile != null) { projectile.gameObject.SetActive(false); Destroy(projectile.gameObject); }
            _active.Clear(); _secondBeat = -1f;
            if (_warningAudio != null) _warningAudio.Stop();
        }

        public void AscendAll()
        {
            foreach (var projectile in _active) if (projectile != null) projectile.Ascend();
            _secondBeat = -1f;
        }

        private float Interval(Pattern pattern)
        {
            float scale = _stageIntervalMultipliers.Length == 0 ? 1f :
                _stageIntervalMultipliers[Mathf.Clamp(_battle.Segment, 0, _stageIntervalMultipliers.Length - 1)];
            return Mathf.Max(.1f, pattern.Interval * Mathf.Max(.25f, scale));
        }

        private void Update()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                if (_active[i] == null) _active.RemoveAt(i);
            if (_battle == null || !_battle.CanTakeHits || Time.timeScale <= 0f) return;
            _clock += Time.deltaTime;
            if (_clock < _grace) return;

            if (_secondBeat >= 0f && _clock >= _secondBeat)
            {
                _secondBeat = -1f;
                if (_patterns.Length > 1 && _patterns[1] != null && _battle.Senses.IsEnabled(SenseKind.Hearing))
                    SpawnHearing(_patterns[1], false);
            }
            for (int i = 0; i < Mathf.Min(4, _patterns.Length); i++)
            {
                Pattern pattern = _patterns[i];
                if (pattern == null || !_battle.Senses.IsEnabled(pattern.Sense) || _clock < _next[i]) continue;
                // 气味逐帧累计真实折线路程，拐角不被低频采样截成直线。
                if (i == 3) { SpawnSmell(pattern); continue; }
                _next[i] = _clock + Interval(pattern);
                if (i == 0) SpawnVision(pattern);
                else if (i == 1)
                {
                    _side = (_hearingWave++ & 1) == 0 ? -1 : 1;
                    _hearingGapY = Mathf.Sin(_clock * Mathf.PI * 2f / Mathf.Max(3f, _phraseSeconds) + .7f) * _battle.HalfHeight * .58f;
                    SpawnHearing(pattern, true);
                    _secondBeat = _clock + _hearingBeatGap * UnityEngine.Random.Range(.8f, 1.2f);
                }
                else if (i == 2) SpawnTouch(pattern);
            }
        }

        private void SpawnVision(Pattern pattern)
        {
            float d = _battle.Diameter;
            int side = (_visionWave++ & 1) == 0 ? -1 : 1;
            Vector2 source = new Vector2(side * _battle.HalfWidth * .52f, _battle.HalfHeight + d * _outsideSpawnDiameters);
            int rays = _visionRayCounts.Length == 0 ? 11 :
                _visionRayCounts[Mathf.Clamp(_battle.Segment, 0, _visionRayCounts.Length - 1)];
            rays = Mathf.Clamp(rays, 5, 31);
            float sweep = Mathf.Sin(_clock * Mathf.PI * 2f / Mathf.Max(3f, _phraseSeconds)) * _visionSweepDegrees;
            float centre = -90f - side * 14f + sweep;
            for (int i = 0; i < rays; i++)
            {
                if (i == rays / 2) continue;
                float radians = (centre + Mathf.Lerp(-_visionFanDegrees * .5f, _visionFanDegrees * .5f, i / (float)(rays - 1))) * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                Spawn(pattern, source + direction * d * .35f, direction, 14f);
            }
        }

        private void SpawnHearing(Pattern pattern, bool firstBeat)
        {
            float d = _battle.Diameter;
            float gap = _hearingGapDiameters * d * .5f;
            // 保留两拍来源与大致缺口，打散纵深、间距、角度和速度，不再同时形成两条笔直栅栏。
            for (float y = -_battle.HalfHeight + d * UnityEngine.Random.Range(.3f, 1.3f);
                y <= _battle.HalfHeight - d * .3f; y += d * UnityEngine.Random.Range(1.15f, 2f))
            {
                if (Mathf.Abs(y - _hearingGapY) < gap) continue;
                Vector2 origin = new Vector2(_side * (_battle.HalfWidth + d * UnityEngine.Random.Range(.6f, 2f)), y);
                float angle = ((_side < 0 ? 0f : 180f) + UnityEngine.Random.Range(-_hearingAngleScatter, _hearingAngleScatter)) * Mathf.Deg2Rad;
                Spawn(pattern, origin, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), 15f,
                    warning: Mathf.Max(.1f, pattern.WarningSeconds + UnityEngine.Random.Range(-.18f, .18f)),
                    speedMultiplier: UnityEngine.Random.Range(1f - _hearingSpeedScatter, 1f + _hearingSpeedScatter));
            }
            if (pattern.WarningClip != null && _warningAudio != null)
            {
                _warningAudio.panStereo = _side * .8f;
                _warningAudio.volume = .35f * AudioPreferences.Effects;
                _warningAudio.pitch = firstBeat ? 1f : 1.12f;
                _warningAudio.PlayOneShot(pattern.WarningClip);
            }
        }

        private void SpawnTouch(Pattern pattern)
        {
            int count = _touchBurstCounts.Length == 0 ? 5 :
                Mathf.Clamp(_touchBurstCounts[Mathf.Clamp(_battle.Segment, 0, _touchBurstCounts.Length - 1)], 1, 24);
            for (int i = 0; i < count; i++)
            {
                int edge = UnityEngine.Random.Range(0, 4);
                float outside = _battle.Diameter * _outsideSpawnDiameters;
                Vector2 source = edge < 2
                    ? new Vector2((edge == 0 ? -1 : 1) * (_battle.HalfWidth + outside), UnityEngine.Random.Range(-_battle.HalfHeight, _battle.HalfHeight))
                    : new Vector2(UnityEngine.Random.Range(-_battle.HalfWidth, _battle.HalfWidth), (edge == 2 ? -1 : 1) * (_battle.HalfHeight + outside));
                Vector2 target = new Vector2(UnityEngine.Random.Range(-_battle.HalfWidth * .8f, _battle.HalfWidth * .8f),
                    UnityEngine.Random.Range(-_battle.HalfHeight * .8f, _battle.HalfHeight * .8f));
                var projectile = Spawn(pattern, source, (target - source).normalized, 12f, UnityEngine.Random.Range(-40f, 40f),
                    speedMultiplier: UnityEngine.Random.Range(.75f, 1.25f));
                if (projectile != null) projectile.ConfigureRandomFlight(_touchTurnInterval, _touchTurnDegrees);
            }
        }

        private void SpawnSmell(Pattern pattern)
        {
            Vector2 position = _battle.PlayerBody.position;
            float distance = Vector2.Distance(_lastPathPosition, position);
            // 死亡继续会瞬移回中心且保留旧弹幕，不能把这个跳跃补成一整条危险线。
            if (!_hasTrace || distance > _battle.Speed * Time.deltaTime * 2f + _battle.Diameter)
            {
                _hasTrace = true; _lastPathPosition = position; _lastTrace = position; _traceDistance = 0f;
                _lastTraceTime = _clock;
                EmitTrace(pattern, position);
                return;
            }
            float spacing = Mathf.Max(.1f, pattern.DiameterRatio * _smellSpacing) * _battle.Diameter;
            int capacity = Mathf.Min(_maxSmell - CountActive(SenseKind.Smell), _maxProjectiles - _active.Count);
            Vector2 start = _lastPathPosition;
            Vector2 direction = distance > .00001f ? (position - start) / distance : Vector2.zero;
            int emitted = 0;
            while (_traceDistance + distance >= spacing && emitted < Mathf.Min(12, capacity))
            {
                float step = spacing - _traceDistance;
                start += direction * step; distance -= step; _traceDistance = 0f;
                EmitTrace(pattern, start); emitted++;
            }
            // 达到容量时不积压补发；恢复容量后只记录新走过的位置。
            _traceDistance = Mathf.Min(_traceDistance + distance, spacing * .999f);
            _lastPathPosition = position;
            if (emitted == 0 && Vector2.Distance(position, _lastTrace) < spacing && _clock - _lastTraceTime >= _smellLingerSeconds)
                EmitTrace(pattern, position);
        }

        private void EmitTrace(Pattern pattern, Vector2 position)
        {
            if (CountActive(SenseKind.Smell) >= _maxSmell) return;
            if (Spawn(pattern, position, Vector2.zero, _smellDangerSeconds, warning: _smellHistorySeconds + pattern.WarningSeconds) == null) return;
            _lastTrace = position; _lastTraceTime = _clock;
        }

        private EndingProjectile Spawn(Pattern pattern, Vector2 position, Vector2 direction, float life, float spin = 0f, float warning = -1f, float speedMultiplier = 1f)
        {
            if (_projectilePrefab == null || _active.Count >= _maxProjectiles) return null;
            var instance = Instantiate(_projectilePrefab, position, Quaternion.identity, transform);
            instance.gameObject.SetActive(true);
            float scale = UnityEngine.Random.Range(1f - _variation, 1f + _variation);
            instance.Launch(_battle, pattern.Sense,
                direction * (_battle.Speed * pattern.SpeedRatio * speedMultiplier * UnityEngine.Random.Range(1f - _variation, 1f + _variation)),
                _battle.Diameter * pattern.DiameterRatio * scale, pattern.HitRatio,
                warning >= 0f ? warning : pattern.WarningSeconds, life, pattern.Color, spin);
            _active.Add(instance);
            return instance;
        }
    }
}
