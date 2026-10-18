using System.Collections;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEngine;

namespace Perception.Ending
{
    /// <summary>固定场地生存阶段、死亡选择与三结局；不接管普通关卡的重生。</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class EndingBattle : MonoBehaviour
    {
        public enum Phase { Intro, Fighting, Death, Choosing, Relinquishing, Paused, Ascent, EmptyWalk, Cinematic, Result }
        public enum Outcome { None, Partial, True }
        [SerializeField] private PlayerController _player;
        [SerializeField] private Camera _camera;
        [SerializeField] private EndingBarrage _barrage;
        [SerializeField] private EndingView _view;
        [SerializeField] private SenseUnlockPresentation _symbols;
        [SerializeField] private Material _openingBackground;
        [SerializeField] private Renderer[] _worldLines;
        [Tooltip("左、右、下、上四个边界；运行时按场地尺寸同步，不移动玩家的碰撞箱。")]
        [SerializeField] private BoxCollider2D[] _boundaries;
        [Header("固定场地与阶段")]
        [SerializeField, Min(12f)] private float _widthDiameters = 26f;
        [SerializeField, Min(10f)] private float _heightDiameters = 16f;
        [Tooltip("各阶段实际存活秒数。暂停、死亡选择和演出不计时；死亡只清零当前阶段。")]
        [SerializeField] private float[] _segmentSeconds = { 60f, 60f, 60f };
        [Header("受伤与重试")]
        [SerializeField, Min(.1f)] private float _retryProtection = 1.5f;
        [SerializeField, Min(0f)] private float _spawnGrace = 1.2f;
        [SerializeField, Min(0f)] private float _hitProtection = .7f;
        [SerializeField, Min(1)] private int _requiredContinues = 5;
        [SerializeField, Min(0f)] private float _deathWait = .6f;
        [SerializeField, Min(1f)] private float _ascentSeconds = 5.5f;
        [SerializeField, Min(1f)] private float _emptyWalkSeconds = 3f;
        [SerializeField] private string _titleScene = "Assets/Scenes/Start Scene.unity";
        private ActorMotor2D _motor;
        private CircleCollider2D _collider;
        private bool _ownsPause, _previousAudio;
        private float _previousTime, _stageElapsed, _emptyElapsed;
        private SenseKind _retained = SenseKind.All;
        public Phase CurrentPhase { get; private set; } = Phase.Intro;
        public Outcome Result { get; private set; }
        public int Segment { get; private set; }
        public int ContinueCount { get; private set; }
        public int DeathCount { get; private set; }
        public Health Health { get; private set; }
        public SenseController Senses { get; private set; }
        public Rigidbody2D PlayerBody { get; private set; }
        public bool CanTakeHits => CurrentPhase == Phase.Fighting && !Health.IsDead;
        public SenseKind Retained => _retained;
        public float Speed => _motor.MoveSpeed;
        public float PlayerRadius => _collider.radius * Mathf.Max(Mathf.Abs(_collider.transform.lossyScale.x), Mathf.Abs(_collider.transform.lossyScale.y));
        public float Diameter => PlayerRadius * 2f;
        public float HalfWidth => _widthDiameters * Diameter * .5f;
        public float HalfHeight => _heightDiameters * Diameter * .5f;
        public int StageCount => _segmentSeconds != null && _segmentSeconds.Length > 0 ? _segmentSeconds.Length : 3;
        public float StageElapsed => _stageElapsed;
        public float StageDuration => _segmentSeconds != null && Segment < _segmentSeconds.Length ? Mathf.Max(1f, _segmentSeconds[Segment]) : 60f;
        public float StageRemaining => Mathf.Max(0f, StageDuration - _stageElapsed);
        public float HitProtection => _hitProtection;
        public float ViewTop => _camera.transform.position.y + _camera.orthographicSize;

        private void Awake()
        {
            Health = _player.GetComponent<Health>(); Senses = _player.GetComponent<SenseController>();
            PlayerBody = _player.GetComponent<Rigidbody2D>(); _collider = _player.GetComponent<CircleCollider2D>();
            _motor = _player.GetComponent<ActorMotor2D>();
            _camera.backgroundColor = Color.black;
            ConfigureArena();
            Health.Died += OnDied;
        }

        private IEnumerator Start()
        {
            // 开场沿用已配置的黑幕打字机，期间冻结玩家和弹幕；结束后才启动阶段计时。
            RestoreSenses(); Freeze();
            yield return _view.Introduction();
            RestartSegment();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CurrentPhase == Phase.Choosing) _view.ShowDeath(ContinueCount, _retained);
            }
            if (CurrentPhase == Phase.EmptyWalk)
            {
                _emptyElapsed += Time.deltaTime;
                if (_emptyElapsed >= _emptyWalkSeconds)
                { CurrentPhase = Phase.Choosing; Freeze(); _view.ShowDeath(ContinueCount, _retained); }
                return;
            }
            if (!CanTakeHits) return;
            _stageElapsed += Time.deltaTime;
            if (_stageElapsed < StageDuration) return;
            if (Segment >= StageCount - 1) { CompleteCourse(); return; }
            _stageElapsed -= StageDuration;
            Segment++;
            // 只推进编排，不清除旧弹幕、不恢复生命；阶段边界不会凭空制造安全期。
            _barrage.AdvanceStage();

        }

        public void CompleteCourse()
        {
            if (CurrentPhase != Phase.Fighting || Segment < StageCount - 1 || StageRemaining > 0f) return;
            if (_retained == SenseKind.All) BeginTrueEnding();
            else { CurrentPhase = Phase.Cinematic; StartCoroutine(Finish(Outcome.Partial)); }
        }

        private void LateUpdate()
        {
            if (_camera == null || PlayerBody == null) return;
            // 镜头不随玩家移动；宽高比变化时仍完整显示四边和发射预警。
            _camera.orthographicSize = Mathf.Max(HalfHeight + Diameter * 1.8f, (HalfWidth + Diameter * 1.8f) / Mathf.Max(.2f, _camera.aspect));
            _camera.transform.position = new Vector3(0f, 0f, -10f);
        }

        private void OnDied()
        {
            if (CurrentPhase != Phase.Fighting) return;
            DeathCount++;
            CurrentPhase = Phase.Death; Freeze();
            StartCoroutine(DeathChoice());
        }

        private IEnumerator DeathChoice()
        {
            yield return new WaitForSecondsRealtime(_deathWait);
            CurrentPhase = Phase.Choosing;
            _view.ShowDeath(ContinueCount, _retained);
        }

        public void ContinueAfterDeath()
        {
            if (CurrentPhase != Phase.Choosing) return;
            // 四感官全失后仍需一次明确选择；继续只归还原无害行走，不自动放弃精神力。
            if (_retained == SenseKind.None)
            {
                _view.HideMenu(); _view.ClearText();
                _emptyElapsed = 0f; CurrentPhase = Phase.EmptyWalk; Unfreeze();
                return;
            }
            if (_retained == SenseKind.All) ContinueCount++;
            if (_retained == SenseKind.All && ContinueCount >= _requiredContinues) BeginTrueEnding();
            else RestartSegment(true);
        }

        public void ChooseAbandon()
        {
            if (CurrentPhase != Phase.Choosing) return;
            if (_retained == SenseKind.None) _view.ShowSpiritConfirm();
            else _view.ShowSenses(_retained);
        }

        public void Abandon(SenseKind kind)
        {
            if (CurrentPhase == Phase.Choosing && _retained == SenseKind.None && kind == SenseKind.None)
            {
                CurrentPhase = Phase.Relinquishing;
                StartCoroutine(RelinquishSpirit());
                return;
            }
            if (CurrentPhase != Phase.Choosing || (_retained & kind) == 0 || (kind != SenseKind.Vision && kind != SenseKind.Hearing && kind != SenseKind.Touch && kind != SenseKind.Smell)) return;
            CurrentPhase = Phase.Relinquishing;
            StartCoroutine(Relinquish(kind));
        }

        private IEnumerator Relinquish(SenseKind kind)
        {
            _view.HideMenu(); _view.ClearText();
            int symbol = kind == SenseKind.Vision ? 0 : kind == SenseKind.Hearing ? 1 : kind == SenseKind.Smell ? 2 : 3;
            if (_symbols != null && _symbols.PlayReverse(symbol))
                while (_symbols.IsPlaying) yield return null;
            _retained &= ~kind; ContinueCount = 0;
            Senses.TrySetEnabled(kind, false);
            _barrage.ShatterSense(kind);
            // 仅实际确认并提交的感官丢失播对应诗句，顺序由本次选择决定。
            yield return _view.SenseLossNarration(kind);
            // 保留现存弹丸，让目标感官碎散，其余感官继续；不能重置系统吞掉特效。
            if (_retained != SenseKind.None) RestartSegment(true);
            else
            {
                Health.Revive(_retryProtection); RestoreSenses();
                _emptyElapsed = 0f;
                CurrentPhase = Phase.EmptyWalk; Unfreeze();
            }
        }

        private IEnumerator RelinquishSpirit()
        {
            _view.HideMenu(); _view.ClearText();
            yield return _view.SenseLossNarration(SenseKind.None);
            yield return Finish(Outcome.Partial);
        }

        private void RestartSegment(bool preserveBarrage = false)
        {
            _view.HideMenu(); _view.ClearText();
            _stageElapsed = 0f;
            _motor.Stop(); PlayerBody.position = Vector2.zero;
            _player.transform.position = Vector3.zero;
            Health.Revive(_retryProtection); RestoreSenses();
            // 死亡继续只重算生存时间；弹丸、残留与发射节奏沿冻结前的状态恢复。
            if (!preserveBarrage) _barrage.ResetSegment(_spawnGrace);
            CurrentPhase = Phase.Fighting; Unfreeze();

        }

        private void RestoreSenses()
        {
            foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
            { Senses.Unlock(kind); Senses.TrySetEnabled(kind, (_retained & kind) != 0); }
        }
        private void ConfigureArena()
        {
            float w = HalfWidth, h = HalfHeight, thickness = Diameter;
            var positions = new[] { new Vector2(-w-thickness*.5f,0), new Vector2(w+thickness*.5f,0), new Vector2(0,-h-thickness*.5f), new Vector2(0,h+thickness*.5f) };
            var sizes = new[] { new Vector2(thickness,2*h+2*thickness), new Vector2(thickness,2*h+2*thickness), new Vector2(2*w,thickness), new Vector2(2*w,thickness) };
            for (int i = 0; _boundaries != null && i < Mathf.Min(4, _boundaries.Length); i++)
                if (_boundaries[i] != null)
                { _boundaries[i].transform.position = positions[i]; _boundaries[i].size = sizes[i]; }
            if (_worldLines != null)
                foreach (var renderer in _worldLines) if (renderer != null) renderer.enabled = false;
            var starts = new[] { new Vector3(-w,-h), new Vector3(w,-h), new Vector3(-w,-h), new Vector3(-w,h) };
            var ends = new[] { new Vector3(-w,h), new Vector3(w,h), new Vector3(w,-h), new Vector3(w,h) };
            for (int i = 0; _worldLines != null && i < Mathf.Min(4, _worldLines.Length); i++)
                if (_worldLines[i] is LineRenderer line)
                { line.useWorldSpace = true; line.positionCount = 2; line.SetPosition(0,starts[i]); line.SetPosition(1,ends[i]); }
        }
        public bool IsOutsideView(Vector2 position, float margin) => Mathf.Abs(position.x) > HalfWidth + Diameter * margin ||
            Mathf.Abs(position.y) > HalfHeight + Diameter * margin;

        private void BeginTrueEnding()
        {
            CurrentPhase = Phase.Ascent; _view.HideMenu(); _view.ClearText();
            // 先关闭伤害，再转向；不复用普通死亡重生，以保留屏幕中的弹幕光流。
            _barrage.AscendAll(); Health.Revive(_retryProtection); Unfreeze();
            StartCoroutine(Ascent());
        }
        private IEnumerator Ascent()
        {
            yield return new WaitForSeconds(_ascentSeconds);
            yield return Finish(Outcome.True);
        }
        private IEnumerator Finish(Outcome outcome)
        {
            // 保留旧枚举与接口兼容，但实际全放弃结果统一归入迷失夜海。
            if (outcome == Outcome.None) outcome = Outcome.Partial;
            CurrentPhase = Phase.Cinematic; Result = outcome; Freeze(); _barrage.Clear(); _view.HideMenu();
            yield return _view.PlayEnding(outcome, _retained);
            CurrentPhase = Phase.Result;
            _view.ShowResult(outcome);
        }

        private void Freeze()
        {
            _player.enabled = false; _motor.Stop();
            if (_ownsPause) return;
            _ownsPause = true; _previousTime = Time.timeScale; _previousAudio = AudioListener.pause;
            Time.timeScale = 0f; AudioListener.pause = true;
        }
        private void Unfreeze()
        {
            if (_ownsPause) { Time.timeScale = _previousTime; AudioListener.pause = _previousAudio; _ownsPause = false; }
            _player.enabled = true;
        }
        public void ReturnToTitle()
        {
            StopAllCoroutines(); if (_symbols != null) _symbols.Cancel();
            Unfreeze(); SaveSession.ReturnToTitle(_titleScene);
        }
        private void OnDestroy()
        {
            if (Health != null) Health.Died -= OnDied;
            if (_ownsPause) { Time.timeScale = _previousTime; AudioListener.pause = _previousAudio; }
        }
    }
}
