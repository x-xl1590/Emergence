using Perception.World;
using UnityEngine;

namespace Perception.Senses
{
    public sealed class VisionPresenter : MonoBehaviour
    {
        [SerializeField] private SenseController _senses;
        [SerializeField] private WorldVisualGroup[] _worldGroups = new WorldVisualGroup[0];
        [SerializeField] private WallContactPresenter[] _wallFeedback = new WallContactPresenter[0];

        private void OnEnable()
        {
            if (_senses == null)
            {
                Debug.LogError("VisionPresenter 缺少感官状态引用。", this);
                enabled = false;
                return;
            }
            _senses.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_senses != null) _senses.Changed -= OnChanged;
        }

        private void OnChanged(SenseChange change)
        {
            if (change.Kind == SenseKind.Vision) Refresh();
        }

        public void Refresh()
        {
            bool visible = _senses.IsEnabled(SenseKind.Vision);
            foreach (WorldVisualGroup group in _worldGroups)
                if (group != null) group.SetVisible(visible);
            foreach (WallContactPresenter wall in _wallFeedback)
                if (wall != null) wall.SetFeedbackAllowed(!visible);
        }
    }
}
