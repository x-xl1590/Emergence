using System;

namespace Perception.Flow
{
    public readonly struct GameSceneDefinition
    {
        public GameSceneDefinition(GameSceneId id, string path)
        {
            Id = id;
            Path = path;
        }

        public GameSceneId Id { get; }
        public string Path { get; }
    }

    /// <summary>集中维护正式场景顺序和稳定路径，避免各关脚本互相写死字符串。</summary>
    public static class GameSceneCatalog
    {
        public const string SceneRoot = "Assets/Scenes/Game";

        private static readonly GameSceneDefinition[] OrderedScenes =
        {
            new GameSceneDefinition(GameSceneId.Opening, SceneRoot + "/00_Opening.unity"),
            new GameSceneDefinition(GameSceneId.Level01SunlitCourtyard, SceneRoot + "/10_Level01_SunlitCourtyard.unity"),
            new GameSceneDefinition(GameSceneId.Level02Snowfield, SceneRoot + "/20_Level02_Snowfield.unity"),
            new GameSceneDefinition(GameSceneId.Level03UndergroundRain, SceneRoot + "/30_Level03_UndergroundRain.unity"),
            new GameSceneDefinition(GameSceneId.Level04Ocean, SceneRoot + "/40_Level04_Ocean.unity"),
            new GameSceneDefinition(GameSceneId.Level05StarNight, SceneRoot + "/50_Level05_StarNight.unity"),
            new GameSceneDefinition(GameSceneId.Ending, SceneRoot + "/60_Ending.unity")
        };

        public static int Count => OrderedScenes.Length;

        public static GameSceneDefinition GetAt(int index)
        {
            if (index < 0 || index >= OrderedScenes.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return OrderedScenes[index];
        }

        public static string GetPath(GameSceneId id)
        {
            for (int i = 0; i < OrderedScenes.Length; i++)
                if (OrderedScenes[i].Id == id) return OrderedScenes[i].Path;
            throw new ArgumentOutOfRangeException(nameof(id), id, "未知的正式场景。");
        }

        public static bool TryGetNext(GameSceneId current, out GameSceneId next)
        {
            for (int i = 0; i < OrderedScenes.Length - 1; i++)
            {
                if (OrderedScenes[i].Id != current) continue;
                next = OrderedScenes[i + 1].Id;
                return true;
            }

            next = current;
            return false;
        }

        public static bool TryGetPrevious(GameSceneId current, out GameSceneId previous)
        {
            for (int i = 1; i < OrderedScenes.Length; i++)
            {
                if (OrderedScenes[i].Id != current) continue;
                previous = OrderedScenes[i - 1].Id;
                return true;
            }

            previous = current;
            return false;
        }
    }
}
