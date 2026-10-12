using Perception.World;
using UnityEngine;

namespace Perception.Flow
{
    /// <summary>开场演出达到既有交接点后进入第一关；不把第一关玩家或世界对象带入开场场景。</summary>
    [DisallowMultipleComponent]
    public sealed class OpeningAutoAdvance : MonoBehaviour
    {
        [SerializeField] private OpeningSequenceController _opening;
        [SerializeField] private SceneFlowController _flow;
        [SerializeField] private bool _allowSkip;
        [SerializeField] private KeyCode _skipKey = KeyCode.Return;

        private void Awake()
        {
            if (_opening == null) _opening = FindObjectOfType<OpeningSequenceController>(true);
            if (_flow == null) _flow = FindObjectOfType<SceneFlowController>(true);
            if (_opening != null && _flow != null) return;
            Debug.LogError("OpeningAutoAdvance 缺少 OpeningSequenceController 或 SceneFlowController。", this);
            enabled = false;
        }

        private void LateUpdate()
        {
            if (_flow.IsLoading) return;
            if (_opening.IsReadyForHandoff || (_allowSkip && Input.GetKeyDown(_skipKey))) _flow.LoadNextScene();
        }
    }
}
