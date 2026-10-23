using System;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>按实际演出进度触发字幕；等待玩家按 W 不会消耗飞行阶段的提示时间。</summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class OpeningTextCues : MonoBehaviour
    {
        public enum Moment { OpeningStarted, Waiting, FirstRecoil, Breaking, FlightStarted, ReferenceFlightTime, ApproachWall, GameplayStarted }

        [Serializable]
        public sealed class Entry
        {
            public Moment Moment;
            [Tooltip("仅 ReferenceFlightTime 使用：从挣脱后正式参考飞行开始计时。")]
            [Min(0f)] public float FlightSeconds;
            public ScreenTextCue Cue;
            [NonSerialized] internal bool Fired;
        }

        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private LevelFlow _flow;
        [SerializeField] private Entry[] _entries = new Entry[0];
        private bool _sawOpening;
        private bool _finished;

        private void LateUpdate()
        {
            if (_finished || _flow == null || _opening == null || _opening.State == null) return;
            if (_opening.PreludeBlocked) return;
            // 在 LevelFlow 之后检查，开局跳过演出时不会闪出开场文案。
            if (_flow.CurrentPhase == LevelFlow.Phase.Opening) _sawOpening = true;
            if (!_sawOpening) { _finished = true; return; }
            foreach (var entry in _entries)
            {
                if (entry == null || entry.Fired || !Reached(entry)) continue;
                entry.Fired = true;
                if (entry.Cue != null) entry.Cue.TryPlayQuotedTypewriter();
            }
            if (_flow.CurrentPhase == LevelFlow.Phase.Playing) _finished = true;
        }

        private bool Reached(Entry entry)
        {
            var phase = _opening.State.CurrentPhase;
            switch (entry.Moment)
            {
                case Moment.OpeningStarted: return _flow.CurrentPhase == LevelFlow.Phase.Opening;
                case Moment.Waiting: return phase == OpeningSequenceState.Phase.Waiting;
                case Moment.FirstRecoil: return phase == OpeningSequenceState.Phase.Recoil;
                case Moment.Breaking: return phase == OpeningSequenceState.Phase.Breaking;
                case Moment.FlightStarted: return phase == OpeningSequenceState.Phase.Ascending;
                case Moment.ReferenceFlightTime: return _opening.UsesReferenceFlight &&
                    phase == OpeningSequenceState.Phase.Ascending && _opening.ReferenceTime >= entry.FlightSeconds;
                case Moment.ApproachWall: return _flow.CurrentPhase == LevelFlow.Phase.ApproachWall;
                case Moment.GameplayStarted: return _flow.CurrentPhase == LevelFlow.Phase.Playing;
                default: return false;
            }
        }
    }
}
