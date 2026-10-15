using System;
using System.Collections.Generic;

namespace Perception.Starfield.Valdi
{
    public sealed class MoveResult
    {
        public bool Accepted;
        public bool Dead;
        public bool Won;
        public string Reason = "";
        public List<GridPos> Removed = new List<GridPos>();
        public List<GridPos> Collected = new List<GridPos>();
        public GridPos From;
        public GridPos To;
        public List<GridPos> ShadowFrom = new List<GridPos>();
        public List<GridPos> ShadowTo = new List<GridPos>();
    }

    /// <summary>Engine-independent simulation. Shadows stop before void while the player can continue.</summary>
    public sealed class BoardModel
    {
        public Dictionary<GridPos, char> Cells { get; private set; } = new Dictionary<GridPos, char>();
        public Dictionary<GridPos, int> GreenHits { get; private set; } = new Dictionary<GridPos, int>();
        public GridPos Player { get; private set; }
        public List<GridPos> Shadows { get; private set; } = new List<GridPos>();
        public List<GridPos> Crystals { get; private set; } = new List<GridPos>();
        public GridPos Goal { get; private set; } = new GridPos(-1, -1);
        public int Moves { get; private set; }
        public bool Won { get; private set; }
        public bool Dead { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        private LevelData initial = new LevelData();

        public void LoadLevel(LevelData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            initial = data.Clone();
            Reset();
        }

        public void Reset()
        {
            Cells.Clear(); GreenHits.Clear(); Shadows.Clear(); Crystals.Clear();
            Moves = 0; Won = false; Dead = false; Width = 0;
            Goal = new GridPos(-1, -1);
            Height = initial.Rows.Count;
            for (int y = 0; y < Height; y++)
            {
                string row = initial.Rows[y];
                Width = Math.Max(Width, row.Length);
                for (int x = 0; x < row.Length; x++)
                {
                    char tile = char.ToLowerInvariant(row[x]);
                    if ("wgore".IndexOf(tile) < 0) continue;
                    var pos = new GridPos(x, y);
                    Cells[pos] = tile;
                    if (tile == 'g') GreenHits[pos] = 0;
                    else if (tile == 'e') Goal = pos;
                }
            }
            Player = initial.Start;
            Shadows.AddRange(initial.Shadows);
            foreach (var crystal in initial.Crystals) if (!Crystals.Contains(crystal)) Crystals.Add(crystal);
            RegisterGreenArrival(GreenHits, Cells, Player);
            foreach (var shadow in Shadows) RegisterGreenArrival(GreenHits, Cells, shadow);
            Crystals.Remove(Player);
            Dead = !Cells.ContainsKey(Player);
            Won = !Dead && Crystals.Count == 0 && Player == Goal;
        }

        public MoveResult TryMove(GridPos direction)
        {
            var simulation = Simulate(direction);
            var result = simulation.Result;
            if (!result.Accepted) return result;
            Cells = simulation.Cells;
            GreenHits = simulation.Hits;
            Player = result.To;
            // Keep public animation-event arrays separate from mutable model lists.
            Shadows = new List<GridPos>(result.ShadowTo);
            Crystals = simulation.Crystals;
            Moves++;
            Dead = result.Dead; Won = result.Won;
            return result;
        }

        public bool CanMove(GridPos direction)
        {
            if (!Cells.ContainsKey(Player + direction)) return false;
            var result = Simulate(direction).Result;
            return result.Accepted && !result.Dead;
        }

        public bool IsStuck()
        {
            if (Won) return false;
            if (Dead) return true;
            foreach (var direction in GridPos.Directions) if (CanMove(direction)) return false;
            return true;
        }

        private sealed class Simulation
        {
            public MoveResult Result;
            public Dictionary<GridPos, char> Cells;
            public Dictionary<GridPos, int> Hits;
            public List<GridPos> Crystals;
        }

        private Simulation Simulate(GridPos direction)
        {
            var result = new MoveResult { Dead = Dead, Won = Won, From = Player, To = Player,
                ShadowFrom = new List<GridPos>(Shadows), ShadowTo = new List<GridPos>(Shadows) };
            var simulation = new Simulation { Result = result };
            if (Won || Dead) { result.Reason = "关卡已结束"; return simulation; }
            if (Math.Abs(direction.X) + Math.Abs(direction.Y) != 1)
            { result.Reason = "需要上下左右移动"; return simulation; }
            GridPos destination = Player + direction;
            if (Shadows.Contains(destination)) { result.Reason = "影子挡住了路"; return simulation; }

            var nextCells = new Dictionary<GridPos, char>(Cells);
            var nextHits = new Dictionary<GridPos, int>(GreenHits);
            var nextCrystals = new List<GridPos>(Crystals);
            var shadowTo = new List<GridPos>();
            var departures = new List<GridPos> { Player };
            foreach (var position in Shadows)
            {
                var target = position + direction;
                // Evaluate against the active pre-move cells, then apply departures together.
                // A blocked shadow does not depart, consume durability, or arrive again.
                if (target == Goal || !Cells.ContainsKey(target)) target = position;
                else departures.Add(position);
                shadowTo.Add(target);
            }
            bool redTriggered = false;
            foreach (var position in departures)
            {
                char tile;
                Cells.TryGetValue(position, out tile);
                int visits;
                GreenHits.TryGetValue(position, out visits);
                if (tile == 'w' || (tile == 'g' && visits >= 2))
                    RemoveCell(nextCells, nextHits, result.Removed, position);
                else if (tile == 'r') redTriggered = true;
            }
            if (redTriggered)
                foreach (var entry in Cells)
                    if (entry.Value == 'r') RemoveCell(nextCells, nextHits, result.Removed, entry.Key);

            RegisterGreenArrival(nextHits, nextCells, destination);
            for (int index = 0; index < shadowTo.Count; index++)
                if (shadowTo[index] != Shadows[index]) RegisterGreenArrival(nextHits, nextCells, shadowTo[index]);
            bool fell = !nextCells.ContainsKey(destination);
            if (!fell && nextCrystals.Remove(destination)) result.Collected.Add(destination);
            bool victory = !fell && nextCrystals.Count == 0 && destination == Goal;
            result.Accepted = true; result.Dead = fell; result.Won = victory;
            result.Reason = fell ? "脚下没有地砖" : (victory ? "通关" : "");
            result.To = destination; result.ShadowTo = shadowTo;
            simulation.Cells = nextCells; simulation.Hits = nextHits; simulation.Crystals = nextCrystals;
            return simulation;
        }

        private static void RemoveCell(Dictionary<GridPos, char> cells, Dictionary<GridPos, int> hits,
            List<GridPos> removed, GridPos position)
        {
            if (!cells.Remove(position)) return;
            hits.Remove(position); removed.Add(position);
        }

        private static void RegisterGreenArrival(Dictionary<GridPos, int> hits,
            Dictionary<GridPos, char> cells, GridPos position)
        {
            char tile;
            if (!cells.TryGetValue(position, out tile) || tile != 'g') return;
            int count;
            hits.TryGetValue(position, out count);
            hits[position] = count + 1;
        }
    }
}
