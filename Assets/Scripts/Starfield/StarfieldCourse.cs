using System.Collections;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>第五关的独立启动配置，随后将控制交给原玩家与关卡引导。</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class StarfieldCourse : MonoBehaviour
    {
        public PlayerController Player;
        public PlayerCameraFollow CameraFollow;
        public ScreenTextPresenter Narration;
        public SoundEmitter[] Sources;
        [SerializeField] private Transform _worldRoot;
        [SerializeField] private OpeningSuspendedDiamond[] _retiredOpening;
        public void ReturnToTitle() { Time.timeScale = 1f; AudioListener.pause = false; SaveSession.ReturnToTitle("Assets/Scenes/Start Scene.unity"); }
        private void Awake()
        {
            if (Player == null || CameraFollow == null || _worldRoot == null)
            {
                Debug.LogError("第五关独立启动缺少玩家、世界或相机引用。", this);
                enabled = false;
                return;
            }
            // 只在本关启动一次，不等待其他场景的旧开场接管，也不读取正式存档。
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _worldRoot.gameObject.SetActive(true);
            Player.gameObject.SetActive(true);
            Player.enabled = true;
            CameraFollow.gameObject.SetActive(true);
            CameraFollow.enabled = true;
            CameraFollow.GetComponent<Camera>().enabled = true;
            CameraFollow.transform.position = Player.transform.position + Vector3.back * 10f;
            CameraFollow.BeginFollowing(Player.transform);
        }
        private IEnumerator Start()
        {
            // 等原玩家的感官、动画和 UI 完成 Awake/OnEnable，再初始化独立试玩状态。
            yield return null;
            if(_retiredOpening!=null)foreach(var opening in _retiredOpening)if(opening!=null)opening.enabled=false;
            var senses = Player.GetComponent<SenseController>();
            foreach (var kind in new[] { SenseKind.Vision, SenseKind.Hearing, SenseKind.Touch, SenseKind.Smell }) senses.Unlock(kind);
            senses.TrySetEnabled(SenseKind.Vision, true);
            senses.TrySetEnabled(SenseKind.Touch, true);
            foreach (var source in Sources) if (source != null) source.StartLoop();
            // 不在这里再次启用控制：出生区域仍负责完整的 7 秒到达引导。
            Narration?.Show("光的栅栏一一倒下\n除了敏捷的骑手，一切都被摔下\n从世界的树梢垂落。");
            Narration?.Show("我和你深入一切的禁地，一切最坏和最远的地方……我和你都学不会信仰了，言语和价值和伟大的名号");
        }
    }
}
