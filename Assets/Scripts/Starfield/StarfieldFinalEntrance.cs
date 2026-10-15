using Perception.Player;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>在同一场景内切换到已接线的终局系统；原探索状态与旧场景均不改写。</summary>
    public sealed class StarfieldFinalEntrance : MonoBehaviour
    {
        [SerializeField] private GameObject _endingRoot;
        [SerializeField] private GameObject _explorationRoot;
        [SerializeField] private StarfieldFinalGate[] _gates;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Transform _checkpoint;
        public bool Entered { get; private set; }
        private void OnTriggerEnter2D(Collider2D other)
        {
            var player=other.GetComponentInParent<PlayerController>();
            if(Entered||Time.timeScale<=0f||player==null||_endingRoot==null||_explorationRoot==null)return;
            foreach(var gate in _gates)if(!gate.IsOpen)return;
            if(_respawn!=null&&_checkpoint!=null)_respawn.TrySetRespawnPoint(player,_checkpoint);
            Entered=true;_explorationRoot.SetActive(false);_endingRoot.SetActive(true);
        }
    }
}
