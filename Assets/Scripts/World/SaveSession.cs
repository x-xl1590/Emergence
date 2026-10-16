using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.World
{
    /// <summary>只携带跨场景加载意图与当前槽号；不持有场景对象。</summary>
    public static class SaveSession
    {
        public static int Slot { get; private set; }
        public static bool HasLaunchRequest { get; private set; }
        public static SaveData PendingLoad { get; private set; }
        public static string Notice { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Slot = 0; HasLaunchRequest = false; PendingLoad = null; Notice = null; }
        public static void SelectSlot(int slot) => Slot = slot;
        public static AsyncOperation Launch(int slot, SaveData data, string scenePath)
        {
            Slot = slot;
            PendingLoad = data;
            HasLaunchRequest = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            // 大地图分帧载入；保持同一新游戏/继续意图，供目标场景 Awake 读取。
            return SceneManager.LoadSceneAsync(scenePath);
        }
        public static void FinishLaunch() { HasLaunchRequest = false; PendingLoad = null; }
        public static void ReturnToTitle(string scenePath)
        {
            FinishLaunch();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(scenePath);
        }
    }
}
