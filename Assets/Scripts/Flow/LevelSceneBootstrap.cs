using Perception.Player;
using Perception.Senses;
using UnityEngine;

namespace Perception.Flow
{
    /// <summary>独立关卡开局的玩家与镜头交接，不承担原开场演出或感官会话。</summary>
    [DefaultExecutionOrder(-9000)]
    [DisallowMultipleComponent]
    public sealed class LevelSceneBootstrap : MonoBehaviour
    {
        [SerializeField] private GameObject _world;
        [SerializeField] private PlayerController _player;
        [SerializeField] private PlayerCameraFollow _cameraFollow;
        [Tooltip("仅直接打开本关且没有跨场景会话时生效。")]
        [SerializeField] private SenseKind _standaloneUnlocked;
        [SerializeField] private SenseKind _standaloneEnabled = SenseKind.Vision;

        public void Configure(GameObject world, PlayerController player, PlayerCameraFollow cameraFollow, SenseKind standaloneUnlocked)
        {
            _world = world;
            _player = player;
            _cameraFollow = cameraFollow;
            _standaloneUnlocked = standaloneUnlocked;
        }

        private void Awake()
        {
            // 跨关时完全尊重上关会话，不能因单关测试初值凭空补发没有获得的感官。
            if (GameSessionState.HasSnapshot || _player == null) return;
            SenseController senses = _player.GetComponent<SenseController>();
            foreach (SenseKind kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell })
            {
                if ((_standaloneUnlocked & kind) == 0) continue;
                senses.Unlock(kind);
                if ((_standaloneEnabled & kind) != 0) senses.TrySetEnabled(kind, true);
            }
        }

        private void Start()
        {
            if (_world == null || _player == null || _cameraFollow == null)
            {
                Debug.LogError("独立关卡缺少 World、Player 或跟随镜头引用。", this);
                enabled = false;
                return;
            }
            _world.SetActive(true);
            _player.gameObject.SetActive(true);
            _player.enabled = true;
            _cameraFollow.BeginFollowing(_player.transform);
        }
    }
}
