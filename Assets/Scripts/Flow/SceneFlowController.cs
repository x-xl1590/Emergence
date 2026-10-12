using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Flow
{
    /// <summary>每个正式场景唯一的流程入口；负责切场景和交接玩家会话，不承担关卡解谜。</summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class SceneFlowController : MonoBehaviour
    {
        [SerializeField] private GameSceneId _sceneId;
        [Tooltip("仅开场场景勾选。直接进入或返回开场时清除上一局的内存进度。")]
        [SerializeField] private bool _resetSessionOnAwake;
        [Tooltip("可留空，Awake 只在本场景中查找一次。")]
        [SerializeField] private SenseController _senses;
        [Tooltip("可留空，Awake 只在本场景中查找一次。")]
        [SerializeField] private Health _health;

        public GameSceneId SceneId => _sceneId;
        public bool ResetsSessionOnAwake => _resetSessionOnAwake;
        public bool IsLoading { get; private set; }

        private void Awake()
        {
            if (_resetSessionOnAwake) GameSessionState.Reset();
            PlayerController player = FindObjectOfType<PlayerController>(true);
            if (_senses == null && player != null) _senses = player.GetComponent<SenseController>();
            if (_health == null && player != null) _health = player.GetComponent<Health>();
        }

        private void Start()
        {
            GameSessionState.Apply(_senses, _health);
        }

        public void LoadNextScene()
        {
            if (!GameSceneCatalog.TryGetNext(_sceneId, out GameSceneId next))
            {
                Debug.LogWarning("当前已经是流程中的最后一个场景。", this);
                return;
            }

            LoadScene(next);
        }

        public void LoadScene(GameSceneId target)
        {
            LoadSceneInternal(target, true);
        }

        /// <summary>只供开发测试入口使用；可选择是否把当前玩家状态带入目标关。</summary>
        public void LoadSceneForTesting(GameSceneId target, bool preservePlayerState)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!preservePlayerState) GameSessionState.Reset();
            LoadSceneInternal(target, preservePlayerState);
#else
            Debug.LogWarning("跳关测试器只在 Unity Editor 或 Development Build 中可用。", this);
#endif
        }

        private void LoadSceneInternal(GameSceneId target, bool captureState)
        {
            if (IsLoading || Perception.Level05.Level05EntryTransition.IsRunning) return;

            string path = GameSceneCatalog.GetPath(target);
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogError("目标场景未加入 Build Settings，无法切换：" + path, this);
                return;
            }

            if (captureState) CaptureCurrentState();
            PrepareForSceneLoad();
            IsLoading = true;
            // 第五关单独分阶段进入，避免 Single 场景整合帧的集中垃圾回收。
            // 会话捕获和暂停复位仍统一走本控制器；其他目标保持原路径。
            if (target == GameSceneId.Level05StarNight && SceneManager.sceneCount == 1)
            {
                Perception.Level05.Level05EntryTransition.Begin();
                return;
            }
            AsyncOperation operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            if (operation == null)
            {
                IsLoading = false;
                Debug.LogError("Unity 未能开始加载场景：" + path, this);
            }
        }

        public void RetryCurrentScene()
        {
            LoadScene(_sceneId);
        }

        public void StartNewGame()
        {
            GameSessionState.Reset();
            LoadSceneInternal(GameSceneId.Opening, false);
        }

        public void ReturnToOpening()
        {
            GameSessionState.Reset();
            LoadSceneInternal(GameSceneId.Opening, false);
        }

        private void CaptureCurrentState()
        {
            GameSessionState.Capture(_senses, _health);
        }

        private static void PrepareForSceneLoad()
        {
            // 暂停菜单或密码面板可能仍持有暂停；场景切换是流程边界，不能把暂停泄漏到下一关。
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}

