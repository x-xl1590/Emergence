using System;
using System.Collections.Generic;
using System.Text;

namespace Perception.Starfield.Valdi
{
    public sealed class RuleCheckReport
    {
        public int Checks;
        public int Failures;
        public int OriginalChecks;
        public readonly StringBuilder Detail = new StringBuilder();
        public override string ToString()
        {
            return (Failures == 0 ? "PASS" : "FAIL") + ": " + Checks + " board-rule checks (" +
                OriginalChecks + " migrated Godot cases), " + Failures + " failures\n" + Detail;
        }
    }

    /// <summary>Engine-independent parity suite and replay of all five authored solution paths.</summary>
    public sealed class BoardRuleChecks
    {
        private readonly RuleCheckReport report = new RuleCheckReport();

        public static RuleCheckReport Run(string levelJson)
        {
            var suite = new BoardRuleChecks();
            suite.TestWhiteAndVoid();
            suite.TestGreenDurability();
            suite.TestRedChainAndPreview();
            suite.TestShadows();
            suite.TestCrystalsExitReset();
            suite.TestStuckAndInvalidInput();
            suite.TestAuthoredLevels(levelJson);
            suite.report.OriginalChecks = suite.report.Checks;
            suite.TestBoundaryAndDataPreservation(levelJson);
            return suite.report;
        }

        private void Check(bool condition, string description)
        {
            report.Checks++;
            if (!condition) report.Failures++;
            report.Detail.Append(condition ? "  OK " : "FAIL ").Append(description).Append('\n');
        }

        private static BoardModel Board(string[] rows, GridPos start,
            GridPos[] shadows = null, GridPos[] crystals = null)
        {
            var data = new LevelData { Rows = new List<string>(rows), Start = start };
            if (shadows != null) data.Shadows.AddRange(shadows);
            if (crystals != null) data.Crystals.AddRange(crystals);
            var board = new BoardModel(); board.LoadLevel(data); return board;
        }
        private static GridPos P(int x, int y) { return new GridPos(x, y); }
        private static bool IsList(List<GridPos> actual, params GridPos[] expected)
        {
            if (actual.Count != expected.Length) return false;
            for (int i = 0; i < expected.Length; i++) if (actual[i] != expected[i]) return false;
            return true;
        }

        private void TestWhiteAndVoid()
        {
            var board = Board(new[] { "ww.e" }, P(0, 0));
            var result = board.TryMove(GridPos.Right);
            Check(result.Accepted && !result.Dead, "A step onto an existing white tile is safe");
            Check(!board.Cells.ContainsKey(P(0, 0)), "White tile breaks on departure");
            Check(IsList(result.Removed, P(0, 0)), "Removal events include the broken white tile");
            result = board.TryMove(GridPos.Right);
            Check(result.Accepted && result.Dead, "Walking into void is a committed lethal step");
            Check(board.Moves == 2, "Lethal moves still increment the move counter");
        }

        private void TestGreenDurability()
        {
            var board = Board(new[] { "ogoe" }, P(0, 0));
            board.TryMove(GridPos.Right);
            Check(board.GreenHits[P(1, 0)] == 1, "First green arrival registers one visit");
            Check(board.CanMove(GridPos.Left), "Preview finds the surviving orange return tile");
            Check(board.GreenHits[P(1, 0)] == 1 && board.Moves == 1,
                "Preview leaves green visits and move count unchanged");
            board.TryMove(GridPos.Left);
            Check(board.Cells.ContainsKey(P(1, 0)), "Green survives its first departure");
            board.TryMove(GridPos.Right);
            Check(board.GreenHits[P(1, 0)] == 2, "Second green arrival registers two visits");
            board.TryMove(GridPos.Right);
            Check(!board.Cells.ContainsKey(P(1, 0)), "Green breaks on its second departure");
            board = Board(new[] { "goge" }, P(0, 0));
            Check(board.GreenHits[P(0, 0)] == 1, "Green under initial player counts as the first visit");
            Check(board.GreenHits[P(2, 0)] == 0, "Green durability is independent per coordinate");
        }

        private void TestRedChainAndPreview()
        {
            var board = Board(new[] { "rror", "oooe" }, P(0, 0));
            Check(!board.CanMove(GridPos.Right), "Preview detects red-to-red moves as lethal");
            Check(board.Cells.Count == 8 && board.Moves == 0, "Preview does not mutate the board");
            var result = board.TryMove(GridPos.Down);
            Check(!result.Dead, "Red departure onto orange is safe");
            Check(result.Removed.Count == 3, "Red departure removes all and only red tiles");
            Check(board.Cells.ContainsKey(P(1, 1)), "Red chain does not remove orange tiles");
            board = Board(new[] { "rre" }, P(0, 0));
            result = board.TryMove(GridPos.Right);
            Check(result.Dead, "A red chain can remove the player's destination");
        }

        private void TestShadows()
        {
            var board = Board(new[] { "oooe", "wgoo" }, P(0, 0), new[] { P(0, 1) });
            board.TryMove(GridPos.Right);
            Check(board.Shadows[0] == P(1, 1), "Shadow follows the player's movement");
            Check(!board.Cells.ContainsKey(P(0, 1)), "Shadow triggers white departure");
            Check(board.GreenHits[P(1, 1)] == 1, "Shadow visits count toward green durability");
            // Returning to the destroyed white tile is now blocked; use orange for the second-visit test.
            board = Board(new[] { "oooe", "ogoo" }, P(0, 0), new[] { P(0, 1) });
            board.TryMove(GridPos.Right);
            board.TryMove(GridPos.Left); board.TryMove(GridPos.Right); board.TryMove(GridPos.Right);
            Check(!board.Cells.ContainsKey(P(1, 1)), "Shadow breaks green on its second departure");
            board = Board(new[] { "ooooe" }, P(0, 0), new[] { P(1, 0) });
            var result = board.TryMove(GridPos.Right);
            Check(!result.Accepted, "Adjacent shadow blocks the player before synchronous movement");
            Check(board.Player == GridPos.Zero && board.Moves == 0, "Blocked input does not commit a move");
            board = Board(new[] { "oowe" }, P(0, 0), new[] { P(2, 0) }, new[] { P(1, 0) });
            board.TryMove(GridPos.Right);
            Check(board.Shadows[0] == P(2, 0), "Shadow cannot enter the exit and remains in place");
            Check(board.Cells.ContainsKey(P(2, 0)), "A shadow blocked by the exit does not trigger a departure");
            board = Board(new[] { "oooe" }, P(0, 0), new[] { P(0, 1) }, new[] { P(1, 1) });
            result = board.TryMove(GridPos.Right);
            Check(!result.Dead && board.Shadows[0] == P(0, 1), "Shadow stops before void while the player continues");
            Check(board.Crystals.Contains(P(1, 1)), "Shadow does not collect a crystal");
            board = Board(new[] { "oooe", "roor" }, P(0, 0), new[] { P(0, 1) });
            result = board.TryMove(GridPos.Right);
            Check(result.Removed.Count == 2, "Shadow departure triggers the global red chain");
        }

        private void TestCrystalsExitReset()
        {
            var board = Board(new[] { "oeoo" }, P(0, 0), null, new[] { P(2, 0) });
            board.TryMove(GridPos.Right);
            Check(!board.Won, "Exit does not win before every crystal is collected");
            var result = board.TryMove(GridPos.Right);
            Check(IsList(result.Collected, P(2, 0)) && board.Crystals.Count == 0,
                "Player collects the crystal at the destination");
            board.TryMove(GridPos.Left);
            Check(board.Won, "Collecting all crystals and entering the exit wins");
            result = board.TryMove(GridPos.Left);
            Check(!result.Accepted, "Further moves are disabled after victory");
            board.Reset();
            Check(board.Moves == 0 && !board.Won && !board.Dead, "Reset clears move, death, and victory state");
            Check(board.Player == GridPos.Zero && IsList(board.Crystals, P(2, 0)), "Reset restores player and crystals");
            board = Board(new[] { "wgoe", "wooo" }, P(0, 0), new[] { P(0, 1) }, new[] { P(2, 0) });
            board.TryMove(GridPos.Right); board.TryMove(GridPos.Down); board.Reset();
            Check(board.Cells.Count == 8 && IsList(board.Shadows, P(0, 1)), "Reset restores broken tiles and shadow positions");
            Check(board.GreenHits[P(1, 0)] == 0, "Reset restores green visit counts");
        }

        private void TestStuckAndInvalidInput()
        {
            var board = Board(new[] { "o.e" }, P(0, 0));
            Check(board.IsStuck(), "A player surrounded by void is stuck");
            board = Board(new[] { "ooe" }, P(0, 0), new[] { P(1, 0) });
            Check(board.IsStuck(), "An adjacent shadow can remove the last safe direction");
            board = Board(new[] { "ooe" }, P(0, 0));
            Check(!board.IsStuck(), "An existing safe path is not a dead end");
            var result = board.TryMove(P(1, 1));
            Check(!result.Accepted && board.Moves == 0, "Diagonal input is invalid");
            result = board.TryMove(GridPos.Zero);
            Check(!result.Accepted, "Zero-length input is invalid");
        }

        private void TestAuthoredLevels(string json)
        {
            List<LevelData> levels = null;
            try { levels = LevelData.ParseMany(json); }
            catch (Exception exception) { report.Detail.AppendLine(exception.Message); }
            Check(levels != null, "Authored level data is a valid JSON array");
            if (levels == null) return;
            Check(levels.Count == 5, "There are exactly five authored levels");
            foreach (var level in levels)
            {
                Check(level.Solution.Length > 0, "Level " + level.Id + " has a verified solution");
                if (level.Solution.Length == 0) continue;
                var board = new BoardModel(); board.LoadLevel(level);
                bool safePath = true;
                var trace = new StringBuilder();
                for (int step = 0; step < level.Solution.Length; step++)
                {
                    GridPos direction;
                    if (!GridPos.TryDirection(level.Solution[step], out direction) || !board.CanMove(direction))
                    { safePath = false; trace.Append(" UNSAFE at step ").Append(step + 1); break; }
                    var result = board.TryMove(direction);
                    trace.Append(step == 0 ? "" : " ").Append(level.Solution[step]).Append(result.To);
                    if (!result.Accepted || result.Dead) { safePath = false; break; }
                }
                Check(safePath && board.Won && board.Crystals.Count == 0,
                    "Level " + level.Id + " solution wins in the Unity C# model");
                Check(board.Moves == level.Solution.Length,
                    "Level " + level.Id + " solution uses its recorded number of moves");
                report.Detail.Append("LEVEL ").Append(level.Id).Append(": ").Append(board.Won ? "WIN" : "FAIL")
                    .Append(", ").Append(board.Moves).AppendLine(" moves, all crystals collected");
                report.Detail.Append("REPLAY ").Append(level.Id).Append(": ").AppendLine(trace.ToString());
            }
        }

        private void TestBoundaryAndDataPreservation(string json)
        {
            report.Detail.AppendLine("Additional regression checks:");
            // The player moves normally while the right-edge shadow remains on its live tile.
            var board = Board(new[] { "oooooe", "....g." }, P(0, 0), new[] { P(4, 1) });
            var result = board.TryMove(GridPos.Right);
            Check(result.Accepted && !result.Dead && board.Shadows[0] == P(4, 1),
                "Shadow stops at the right void edge while player movement commits");
            result = board.TryMove(GridPos.Right);
            Check(result.Accepted && board.Shadows[0] == P(4, 1) && board.GreenHits[P(4, 1)] == 1,
                "Repeated blocked shadow steps do not consume a green visit");
            board.TryMove(GridPos.Left); result = board.TryMove(GridPos.Left);
            Check(result.Accepted && !board.Dead && board.Shadows[0] == P(4, 1) && board.Moves == 4,
                "Player can turn back while the shadow remains stopped");
            result.ShadowTo.Clear();
            Check(board.Shadows.Count == 1 && board.Shadows[0] == P(4, 1),
                "Presentation event arrays cannot accidentally mutate model shadows");
            var levels = LevelData.ParseMany(json);
            Check(levels.Count == 5 && levels[4].OriginalRows.Count == 8 && levels[4].Corrections.Count > 0,
                "The original fifth map and documented playable corrections are preserved");
            bool allCorrectionsMatch = true;
            foreach (var correction in levels[4].Corrections)
                allCorrectionsMatch &= levels[4].OriginalRows[correction.Coordinate.Y][correction.Coordinate.X].ToString() == correction.Original
                    && levels[4].Rows[correction.Coordinate.Y][correction.Coordinate.X].ToString() == correction.Playable;
            Check(allCorrectionsMatch, "Every fifth-level tile adjustment matches its original and playable map");
            var source = new LevelData { Rows = new List<string> { "ooe" }, Start = GridPos.Zero };
            board.LoadLevel(source); source.Rows[0] = "..."; board.Reset();
            Check(board.Cells.Count == 3 && !board.Dead, "Reset uses a snapshot independent of caller mutations");
            board = Board(new[] { "oooo", "oooo", "oooe", "....", "....", ".....g" }, P(1, 1), new[] { P(5, 5) });
            bool fourDirectionsAccepted = true;
            foreach (var direction in new[] { GridPos.Right, GridPos.Down, GridPos.Left, GridPos.Up })
                fourDirectionsAccepted &= board.TryMove(direction).Accepted;
            Check(fourDirectionsAccepted && board.Player == P(1, 1) && board.Shadows[0] == P(5, 5)
                && board.GreenHits[P(5, 5)] == 1 && board.Moves == 4,
                "Shadow stops before void in all four directions without blocking independent player moves");
            board = Board(new[] { "oooe", "..r." }, P(0, 0), new[] { P(2, 1) });
            result = board.TryMove(GridPos.Right);
            Check(result.Accepted && result.Removed.Count == 0 && board.Cells.ContainsKey(P(2, 1)),
                "A stopped shadow does not trigger red departure");
        }
    }
}
