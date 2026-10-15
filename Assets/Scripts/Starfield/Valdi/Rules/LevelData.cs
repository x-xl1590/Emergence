using System;
using System.Collections.Generic;
using System.Globalization;

namespace Perception.Starfield.Valdi
{
    public sealed class LevelCorrection
    {
        public GridPos Coordinate;
        public string Original = "";
        public string Playable = "";
        public string Reason = "";
    }

    /// <summary>The original JSON format remains readable, including nested coordinate arrays.</summary>
    public sealed class LevelData
    {
        public int Id;
        public string Title = "";
        public List<string> Rows = new List<string>();
        public GridPos Start;
        public List<GridPos> Shadows = new List<GridPos>();
        public List<GridPos> Crystals = new List<GridPos>();
        public List<string> Intro = new List<string>();
        public string Solution = "";
        public int SolutionSteps;
        public int SolverNodes;
        public List<string> OriginalRows = new List<string>();
        public List<LevelCorrection> Corrections = new List<LevelCorrection>();
        public string SourceNote = "";

        public LevelData Clone()
        {
            var copy = new LevelData
            {
                Id = Id, Title = Title, Start = Start, Solution = Solution,
                SolutionSteps = SolutionSteps, SolverNodes = SolverNodes, SourceNote = SourceNote,
                Rows = new List<string>(Rows), Shadows = new List<GridPos>(Shadows),
                Crystals = new List<GridPos>(Crystals), Intro = new List<string>(Intro),
                OriginalRows = new List<string>(OriginalRows)
            };
            foreach (var correction in Corrections)
                copy.Corrections.Add(new LevelCorrection { Coordinate = correction.Coordinate,
                    Original = correction.Original, Playable = correction.Playable, Reason = correction.Reason });
            return copy;
        }

        public static List<LevelData> ParseMany(string json)
        {
            var root = SimpleJson.Parse(json) as List<object>;
            if (root == null) throw new FormatException("Level JSON must contain an array at its root.");
            var levels = new List<LevelData>();
            foreach (object item in root)
            {
                var obj = item as Dictionary<string, object>;
                if (obj == null) throw new FormatException("Each level must be a JSON object.");
                var level = new LevelData
                {
                    Id = ReadInt(obj, "id"), Title = ReadString(obj, "title"),
                    Rows = ReadStrings(obj, "rows"), Start = ReadPosition(Get(obj, "start")),
                    Shadows = ReadPositions(obj, "shadows"), Crystals = ReadPositions(obj, "crystals"),
                    Intro = ReadStrings(obj, "intro"), Solution = ReadString(obj, "solution"),
                    SolutionSteps = ReadInt(obj, "solution_steps"), SolverNodes = ReadInt(obj, "solver_nodes"),
                    OriginalRows = ReadStrings(obj, "original_rows"), SourceNote = ReadString(obj, "source_note")
                };
                var corrections = Get(obj, "corrections") as List<object>;
                if (corrections != null)
                    foreach (object correctionItem in corrections)
                    {
                        var correction = correctionItem as Dictionary<string, object>;
                        if (correction == null) throw new FormatException("A level correction must be an object.");
                        level.Corrections.Add(new LevelCorrection { Coordinate = ReadPosition(Get(correction, "coordinate")),
                            Original = ReadString(correction, "original"), Playable = ReadString(correction, "playable"),
                            Reason = ReadString(correction, "reason") });
                    }
                levels.Add(level);
            }
            return levels;
        }

        private static object Get(Dictionary<string, object> obj, string key)
        { object value; return obj.TryGetValue(key, out value) ? value : null; }
        private static string ReadString(Dictionary<string, object> obj, string key)
        { return Get(obj, key) as string ?? ""; }
        private static int ReadInt(Dictionary<string, object> obj, string key)
        { object value = Get(obj, key); return value == null ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
        private static GridPos ReadPosition(object value)
        {
            var pair = value as List<object>;
            if (pair == null || pair.Count < 2) return GridPos.Zero;
            return new GridPos(Convert.ToInt32(pair[0], CultureInfo.InvariantCulture),
                Convert.ToInt32(pair[1], CultureInfo.InvariantCulture));
        }
        private static List<GridPos> ReadPositions(Dictionary<string, object> obj, string key)
        {
            var result = new List<GridPos>();
            var list = Get(obj, key) as List<object>;
            if (list != null) foreach (object value in list) result.Add(ReadPosition(value));
            return result;
        }
        private static List<string> ReadStrings(Dictionary<string, object> obj, string key)
        {
            var result = new List<string>();
            var list = Get(obj, key) as List<object>;
            if (list != null) foreach (object value in list)
            {
                if (!(value is string)) throw new FormatException(key + " must contain strings.");
                result.Add((string)value);
            }
            return result;
        }
    }
}
