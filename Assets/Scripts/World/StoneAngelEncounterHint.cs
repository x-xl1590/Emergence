using Perception.AI;
using Perception.Senses;
using Perception.UI;
using UnityEngine;

namespace Perception.World
{
    /// <summary>第一次真正看见任一石天使时显示原文，复用一次性剧情存档。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DialogueTrigger), typeof(SaveIdentity))]
    public sealed class StoneAngelEncounterHint : MonoBehaviour
    {
        [SerializeField] private VisionSensor _observer;
        [SerializeField] private Health _health;
        [SerializeField] private DarknessWatcher[] _watchers = new DarknessWatcher[0];
        [SerializeField] private ScreenTextPresenter _presenter;
        [SerializeField] private DialogueTrigger _completion;
        [SerializeField, TextArea(2, 4)] private string _text = "（咦～好恶心，这多眼的怪物是什么东西！得快点找到密码逃出去！）";
        public bool HasShown => _completion != null && _completion.IsCompleted;

        private void Update()
        {
            if (HasShown || Time.timeScale <= 0f || _observer == null || !_observer.HasVision || _health == null || _health.IsDead ||
                _presenter == null || _presenter.HasPendingMessages || _completion == null) return;
            foreach (var watcher in _watchers)
            {
                if (watcher == null || !watcher.isActiveAndEnabled || !_observer.CanSee(watcher.transform)) continue;
                if (_presenter.Show(_text)) _completion.MarkCompleted();
                return;
            }
        }
    }
}
