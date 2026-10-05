using UnityEngine;

namespace Perception.World
{
    /// <summary>挣扎与长距离镜头演出。固定小步积分使不同帧率下的回弹一致。</summary>
    public sealed class OpeningSequenceState
    {
        public enum Phase { FadeIn, Waiting, Rising, Recoil, Breaking, Ascending, Returning, Settled }
        public Phase CurrentPhase { get; private set; } = Phase.FadeIn;
        public int Attempts { get; private set; }
        public float Height { get; private set; }
        public float Zoom { get; private set; }
        public float CameraHeight { get; private set; }
        public float Flash { get; private set; }
        public float BreakProgress { get; private set; }
        public float Tension => Mathf.Clamp01(Height / _limit);
        public float RingVisibility => 1f;
        public bool AwaitingRelease => CurrentPhase == Phase.Waiting && !_armed;
        public float TravelDistance { get; }
        private readonly float _normalZoom;
        private readonly float _limit;
        private readonly float _riseSpeed;
        private readonly float _fadeDuration;
        private readonly float _flightDuration;
        private readonly float _peakZoom;
        private float _phaseTime;
        private float _flightTime;
        private float _velocity;
        private float _zoomVelocity;
        private float _cameraVelocity;
        private float _flightStartZoom;
        private bool _armed = true;

        public OpeningSequenceState(float normalZoom, float limit, float riseSpeed, float fadeDuration,
            float travelDistance = 150f, float flightDuration = 28f, float peakZoom = 95f)
        {
            _normalZoom = normalZoom;
            _limit = Mathf.Max(0.1f, limit);
            _riseSpeed = Mathf.Max(0.1f, riseSpeed);
            _fadeDuration = fadeDuration;
            TravelDistance = Mathf.Max(_limit + 1f, travelDistance);
            _flightDuration = Mathf.Max(4f, flightDuration);
            _peakZoom = Mathf.Max(normalZoom + 1f, peakZoom);
            Zoom = normalZoom;
        }

        public void Step(float deltaTime, bool held)
        {
            float remaining = Mathf.Clamp(deltaTime, 0f, 0.25f);
            while (remaining > 0.000001f)
            {
                float dt = Mathf.Min(remaining, 1f / 120f);
                Tick(dt, held);
                remaining -= dt;
            }
        }

        private void Tick(float dt, bool held)
        {
            _phaseTime += dt;
            Flash *= Mathf.Exp(-dt * 5f);
            float zoomTarget = _normalZoom + Attempts * 1.35f;
            float cameraTarget = Height * 0.12f;
            switch (CurrentPhase)
            {
                case Phase.FadeIn:
                    if (_phaseTime >= _fadeDuration) Enter(Phase.Waiting);
                    break;
                case Phase.Waiting:
                    if (!held) _armed = true;
                    if (held && _armed)
                    {
                        _armed = false;
                        Enter(Phase.Rising);
                    }
                    break;
                case Phase.Rising:
                    // 先加速，接近约束时减速，线的形变有时间传递到固定端。
                    float speed = held ? _riseSpeed * Mathf.Lerp(1f, 0.30f, Tension * Tension) : -_riseSpeed * 0.65f;
                    _velocity = Mathf.Lerp(_velocity, speed, 1f - Mathf.Exp(-dt * 5f));
                    Height += _velocity * dt;
                    if (Height >= _limit)
                    {
                        Height = _limit;
                        Attempts++;
                        Flash = 1f;
                        Enter(Attempts == 4 ? Phase.Breaking : Phase.Recoil);
                    }
                    else if (!held && Height <= 0f)
                    {
                        Height = 0f;
                        _velocity = 0f;
                        _armed = true;
                        Enter(Phase.Waiting);
                    }
                    break;
                case Phase.Recoil:
                    // 欠阻尼弹簧先拉回、轻微越过原点，再自然收敛；不按曲线硬插值。
                    _velocity += (-22f * Height - 6.5f * _velocity) * dt;
                    Height += _velocity * dt;
                    if (_phaseTime > 1.5f && Mathf.Abs(Height) < 0.012f && Mathf.Abs(_velocity) < 0.045f)
                    {
                        Height = 0f;
                        _velocity = 0f;
                        Enter(Phase.Waiting);
                    }
                    break;
                case Phase.Breaking:
                    BreakProgress = Smoother((_phaseTime - 0.1f) / 1.3f);
                    if (_phaseTime >= 1.4f)
                    {
                        _flightStartZoom = Zoom;
                        _flightTime = 0f;
                        Enter(Phase.Ascending);
                    }
                    break;
                case Phase.Ascending:
                case Phase.Returning:
                    _flightTime += dt;
                    float flight = Mathf.Clamp01(_flightTime / _flightDuration);
                    // 一条完整轨迹跨过拉远/拉近的分界，避免中途停车再起步。
                    Height = Mathf.Lerp(_limit, TravelDistance, Smoother(flight));
                    zoomTarget = flight < 0.5f
                        ? Mathf.Lerp(_flightStartZoom, _peakZoom, Smoother(flight * 2f))
                        : Mathf.Lerp(_peakZoom, _normalZoom, Smoother((flight - 0.5f) * 2f));
                    cameraTarget = Height;
                    if (flight >= 0.5f) CurrentPhase = Phase.Returning;
                    if (flight >= 1f) Enter(Phase.Settled);
                    break;
                case Phase.Settled:
                    Height = TravelDistance;
                    cameraTarget = Height;
                    zoomTarget = _normalZoom;
                    break;
            }
            // 镜头不读取阶段重置速度，在拉回、挣脱和变焦之间保留连续跟随。
            Zoom = Mathf.SmoothDamp(Zoom, zoomTarget, ref _zoomVelocity, 1.25f, Mathf.Infinity, dt);
            CameraHeight = Mathf.SmoothDamp(CameraHeight, cameraTarget, ref _cameraVelocity, 0.85f, Mathf.Infinity, dt);
        }

        private static float Smoother(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private void Enter(Phase phase)
        {
            CurrentPhase = phase;
            _phaseTime = 0f;
        }
    }
}
