using System.Collections;
using System.Linq;
using Perception.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Level05
{
    /// <summary>第五关专用分阶段加载；会话由调用方先保存，不关闭垃圾回收。</summary>
    public sealed class Level05EntryTransition : MonoBehaviour
    {
        public static bool IsRunning { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => IsRunning=false;
        public static void Begin()
        {
            if(IsRunning)return;
            IsRunning=true;
            var host=new GameObject("Level05 Entry Transition");
            DontDestroyOnLoad(host);
            host.AddComponent<Level05EntryTransition>().StartCoroutine(Load());
        }
        private static IEnumerator Load()
        {
            var oldScenes=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var oldHandles=oldScenes.Select(s=>s.handle).ToArray();
            // 捕获会话之后退出旧场景模拟，避免新旧玩家同时参与物理和静态注册表。
            var activeRoots=oldScenes.SelectMany(s=>s.GetRootGameObjects()).Where(g=>g.activeSelf).ToArray();
            foreach(var root in activeRoots)root.SetActive(false);
            yield return null;
            var operation=SceneManager.LoadSceneAsync(GameSceneCatalog.GetPath(GameSceneId.Level05StarNight),LoadSceneMode.Additive);
            if(operation==null)
            {
                foreach(var root in activeRoots)if(root!=null)root.SetActive(true);
                IsRunning=false;yield break;
            }
            yield return operation;
            Scene loaded=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Single(s=>!oldHandles.Contains(s.handle));
            SceneManager.SetActiveScene(loaded);
            yield return null;
            foreach(var old in oldScenes)if(old.IsValid()&&old.isLoaded)yield return SceneManager.UnloadSceneAsync(old);
            // 不在进场帧主动 UnloadUnusedAssets；Unity 在后续 Single 加载时自然回收未引用资产。
            IsRunning=false;
            var host=Object.FindObjectOfType<Level05EntryTransition>();if(host!=null)Object.Destroy(host.gameObject);
        }
    }
}
