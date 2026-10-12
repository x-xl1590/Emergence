using Perception.Player;
using UnityEngine;

namespace Perception.World
{
    /// <summary>独立第一关的移动与镜头交接。感官/生命移交由 SceneFlowController 负责。</summary>
    [DisallowMultipleComponent]
    public sealed class CourtyardLevelBootstrap : MonoBehaviour
    {
        [SerializeField] private GameObject _world;
        [SerializeField] private PlayerController _player;
        [SerializeField] private PlayerCameraFollow _cameraFollow;
        public bool IsReady { get; private set; }

        public void Configure(GameObject world, PlayerController player, PlayerCameraFollow cameraFollow)
        {
            _world = world;
            _player = player;
            _cameraFollow = cameraFollow;
        }

        private void Start()
        {
            if (_world == null || _player == null || _cameraFollow == null)
            {
                Debug.LogError("独立庭院缺少 World、主角或跟随镜头。", this);
                enabled = false;
                return;
            }
            _world.SetActive(true);
            _player.gameObject.SetActive(true);
            _player.enabled = true;
            _cameraFollow.BeginFollowing(_player.transform);
            IsReady = true;
        }
    }
}
