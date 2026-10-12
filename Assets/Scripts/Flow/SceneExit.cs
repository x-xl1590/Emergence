using Perception.Player;
using UnityEngine;

namespace Perception.Flow
{
    /// <summary>跨场景出口。原 LevelEnd 继续只处理同场景传送和检查点。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class SceneExit : MonoBehaviour
    {
        [SerializeField] private SceneFlowController _flow;
        [Tooltip("按正式顺序进入下一场景；取消后使用 Target Scene。")]
        [SerializeField] private bool _loadNextScene = true;
        [SerializeField] private GameSceneId _targetScene = GameSceneId.Ending;
        private BoxCollider2D _trigger;

        private void Reset()
        {
            _trigger = GetComponent<BoxCollider2D>();
            _trigger.isTrigger = true;
            _flow = FindObjectOfType<SceneFlowController>(true);
        }

        private void Awake()
        {
            _trigger = GetComponent<BoxCollider2D>();
            if (_flow == null) _flow = FindObjectOfType<SceneFlowController>(true);
            if (!_trigger.isTrigger)
            {
                Debug.LogError("SceneExit 的 Collider2D 必须勾选 Is Trigger。", this);
                enabled = false;
            }
            else if (_flow == null)
            {
                Debug.LogError("SceneExit 所在场景缺少 SceneFlowController。", this);
                enabled = false;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || _flow == null || _flow.IsLoading || other.isTrigger ||
                other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out PlayerController _)) return;
            if (!_trigger.enabled || !other.Distance(_trigger).isOverlapped) return;

            if (_loadNextScene) _flow.LoadNextScene();
            else _flow.LoadScene(_targetScene);
        }

        private void OnDrawGizmosSelected()
        {
            Collider2D area = GetComponent<BoxCollider2D>();
            if (area == null) return;
            Gizmos.color = new Color(0.35f, 0.85f, 1f, 0.9f);
            Gizmos.DrawWireCube(area.bounds.center, area.bounds.size);
        }
    }
}
