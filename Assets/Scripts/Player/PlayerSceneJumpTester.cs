using Perception.Flow;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>挂在 Player 上的开发期跳关入口；所有加载仍交给场景流程控制器。</summary>
    [AddComponentMenu("Perception/Debug/Player Scene Jump Tester")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerSceneJumpTester : MonoBehaviour
    {
        [Tooltip("当前场景的流程控制器。安装工具会自动接线。")]
        [SerializeField] private SceneFlowController _flow;
        [Tooltip("按 F8 或点击 Inspector 按钮时进入的场景。")]
        [SerializeField] private GameSceneId _targetScene = GameSceneId.Level02Snowfield;
        [Tooltip("勾选时把当前生命、感官解锁与开关状态带到目标关；取消时使用目标关初始配置。")]
        [SerializeField] private bool _preservePlayerState = true;
        [SerializeField] private bool _enableKeyboardShortcuts = true;
        [SerializeField] private KeyCode _jumpToSelectedKey = KeyCode.F8;
        [SerializeField] private KeyCode _previousSceneKey = KeyCode.PageUp;
        [SerializeField] private KeyCode _nextSceneKey = KeyCode.PageDown;
        [SerializeField] private KeyCode _reloadSceneKey = KeyCode.F9;

        public GameSceneId CurrentScene => _flow != null ? _flow.SceneId : _targetScene;
        public GameSceneId TargetScene => _targetScene;
        public bool IsReady => _flow != null && !_flow.IsLoading;

        private void Reset()
        {
            CacheFlow();
        }

        private void Awake()
        {
            CacheFlow();
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!_enableKeyboardShortcuts || !IsReady) return;

            if (Input.GetKeyDown(_jumpToSelectedKey)) JumpToSelectedScene();
            else if (Input.GetKeyDown(_previousSceneKey)) JumpToPreviousScene();
            else if (Input.GetKeyDown(_nextSceneKey)) JumpToNextScene();
            else if (Input.GetKeyDown(_reloadSceneKey)) ReloadCurrentScene();
#endif
        }

        public void JumpToSelectedScene()
        {
            JumpTo(_targetScene);
        }

        public void JumpToPreviousScene()
        {
            if (!EnsureReady()) return;
            if (GameSceneCatalog.TryGetPrevious(_flow.SceneId, out GameSceneId previous)) JumpTo(previous);
            else Debug.LogWarning("当前已经是流程中的第一个场景。", this);
        }

        public void JumpToNextScene()
        {
            if (!EnsureReady()) return;
            if (GameSceneCatalog.TryGetNext(_flow.SceneId, out GameSceneId next)) JumpTo(next);
            else Debug.LogWarning("当前已经是流程中的最后一个场景。", this);
        }

        public void ReloadCurrentScene()
        {
            if (!EnsureReady()) return;
            JumpTo(_flow.SceneId);
        }

        private void JumpTo(GameSceneId target)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!EnsureReady()) return;
            _flow.LoadSceneForTesting(target, _preservePlayerState);
#else
            Debug.LogWarning("跳关测试器只在 Unity Editor 或 Development Build 中可用。", this);
#endif
        }

        private bool EnsureReady()
        {
            if (_flow != null && !_flow.IsLoading) return true;
            if (_flow == null) Debug.LogError("PlayerSceneJumpTester 没有连接 SceneFlowController。", this);
            return false;
        }

        private void CacheFlow()
        {
            if (_flow == null) _flow = FindObjectOfType<SceneFlowController>(true);
        }
    }
}
