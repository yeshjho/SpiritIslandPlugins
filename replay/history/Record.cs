// One finished game as the list shows it, and where its boards are in the picture. No Unity here, so it can be tested with the
// game's own rules engine outside the game (tools/verify/history).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SpiritIslandReplay.History
{
    public class SpiritEntry
    {
        public string Id, Aspect, Board;                                     // identifiers; Board: where the spirit started
        public string Player, Icon, Color;                                   // who played it, in a multiplayer game
    }

    public class BoardEntry
    {
        public string Id;
        public float X, Y, Angle;                                            // of its centre, in the units of Layout; degrees
        public bool Gone;                                                    // removed from the game (Cast Down into the Briny Deep)
    }

    public class NationEntry { public string Id; public int? Level; }

    public class Record
    {
        public const int CurrentFormat = 5, Readable = 3;                    // what is written, and from which on it can still be shown

        public int Format;
        public string File;
        public long Size;
        public DateTime Date;
        public bool Multiplayer, ReducedDifficulty;
        public bool Cheated;                                                 // ended with the test panel; the list leaves it out
        public string Ending;                                                // EndingResult
        public int Turn, Score, Difficulty;
        public string Scenario;
        public string Version;                                               // of the game it was played on
        public bool Wave;                                                    // goes on from another game
        public bool Tutorial;
        /// <summary>What came out when its answers were looked for: null: all of them, or nobody has looked yet. Else the last turn that was reached, 0: none. By: the version of this plugin that looked.</summary>
        public int? Reached; public string By;
        public List<SpiritEntry> Spirits = new List<SpiritEntry>();
        public List<BoardEntry> Boards = new List<BoardEntry>();
        public List<NationEntry> Adversaries = new List<NationEntry>();

        [JsonIgnore] public bool Won => Ending != null && Ending.StartsWith("Win", StringComparison.Ordinal);

        public const string Prefix = "EndGame-", MultiplayerPrefix = "EndGame-multiplayer-";

        /// <summary>The game names the files after DateTime.ToBinary of the moment they were written.</summary>
        public static bool TryDate(string file, out DateTime date)
        {
            date = default;
            var name = Path.GetFileNameWithoutExtension(file);
            var prefix = name.StartsWith(MultiplayerPrefix, StringComparison.Ordinal) ? MultiplayerPrefix : Prefix;
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || !long.TryParse(name.Substring(prefix.Length), out var ticks)) return false;
            try { date = DateTime.FromBinary(ticks); return true; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>The version of the game that wrote a file. It is only at the beginning of the file.</summary>
        public static string VersionOf(byte[] file)
        {
            const string before = "SpiritIslandEngine, Version=";
            var head = Encoding.ASCII.GetString(file, 0, Math.Min(file.Length, 2000)); int at = head.IndexOf(before, StringComparison.Ordinal);
            return at < 0 ? "" : new string(head.Skip(at + before.Length).TakeWhile(c => c == '.' || char.IsDigit(c)).ToArray());
        }

        /// <summary>The rules engine for a finished game as it was read, in the state it had when the game ended (GameController.StartGame does this for a game that goes on).</summary>
        public static GameController Controller(Game game)
        {
            var controller = new GameController(game);
            var island = controller.IslandController;
            foreach (var board in island.IslandBoardControllers.Where(b => game.Island.OutOfGameIslandBoards.Contains(b.IslandBoard)).ToList())
                island.RemoveBoardFromGame(board);
            return controller;
        }

        private static readonly string[] tutorialInvaders = { "Jungle1", "Mountain1", "Wetland1", "Mountain2", "Sands2", "Coastal2" };      // GameConstants.TutorialInvaderDeckOrder in every version

        /// <summary>
        /// What the tutorial tells is written into its record. Up to 1.0.9077 it was not: there it is known by what it is played with, and by the order in which
        /// the invaders came, which is always the same.
        /// </summary>
        public static bool WasTutorial(Game game)
        {
            if (game.Journal.JournalEntries.Any(e => e is TextJournalEntry text && text.TutorialID != null)) return true;
            var spirit = game.Spirits.Count() == 1 ? game.Spirits.First() : null;
            if (spirit == null || spirit.Identifier != "RiverSurgesInSunlight" || !spirit.SpiritUsesPowerProgression || !game.InitialBoardIdentifiers.SequenceEqual(new[] { "C" })
                || game.Scenario != null || game.LeadingAdversary != null || game.IsUsingTokens || game.IsUsingEvents) return false;
            var came = new[] { game.DiscardSlot, game.RavageSlot, game.BuildSlot }.SelectMany(l => l.Cards).Concat(game.ExploreSlot.Cards.Reverse()).Select(c => c.Identifier);
            return came.Take(tutorialInvaders.Length).SequenceEqual(tutorialInvaders);
        }

        public static Record FromGame(Game game, string file, long size, DateTime date)
        {
            var controller = Controller(game);
            var record = new Record
            {
                Format = CurrentFormat, File = Path.GetFileName(file), Size = size, Date = date,
                Multiplayer = Path.GetFileName(file).StartsWith(MultiplayerPrefix, StringComparison.Ordinal),
                ReducedDifficulty = game.UsingReducedDifficulty,
                Ending = game.EndingResult?.ToString(),
                Turn = game.TurnIndex + 1,
                Scenario = game.Scenario?.Identifier,
                Wave = game.WaveNumber > 1 || game.PreviousGameData != null && game.PreviousGameData.Any(),
                Tutorial = WasTutorial(game),
            };
            record.Difficulty = controller.GetDifficultyRating();
            record.Score = controller.GetGameScore(evenIfGameNotOver: true);
            foreach (var adversary in new[] { game.LeadingAdversary, game.SupportingAdversary })
                if (adversary != null) record.Adversaries.Add(new NationEntry { Id = adversary.Identifier, Level = adversary.Level });

            foreach (var spirit in game.Spirits)
                record.Spirits.Add(new SpiritEntry { Id = spirit.Identifier, Aspect = spirit.Aspect?.Identifier, Board = spirit.StartingIslandBoard?.Identifier });
            ReadPlayers(record, game.ViewData);

            var island = game.Island;
            var boards = island.IslandBoards.Concat(island.OutOfGameIslandBoards).Distinct().ToList();
            // the layout the game was set up with: boards that left the game later still have their place in it
            var layout = game.BoardLayout != null && game.BoardLayout.Any() ? game.BoardLayout : island.BoardLayout;
            var angles = new Dictionary<string, int>();
            foreach (var board in boards)
            {
                var angle = board.GetPropertyInt("ViewArchipelagoAngleAdjustment");
                if (angle.HasValue) angles[board.Identifier] = angle.Value;
            }
            record.Boards = Layout.Place(boards.Select(b => b.Identifier).ToList(), layout, island.IsThematic,
                island.GetPropertyInt("ViewArchipelagoSpacingPower") ?? 0, angles);
            foreach (var board in island.OutOfGameIslandBoards)
                foreach (var placed in record.Boards)
                    if (placed.Id == board.Identifier) placed.Gone = true;
            return record;
        }

        /// <summary>The players of a multiplayer game are in what the views saved: { "pl": { id: { "d": name, "i": icon, "c": color, "s": [spirits] } } }</summary>
        private static void ReadPlayers(Record record, string viewData)
        {
            if (string.IsNullOrEmpty(viewData)) return;
            JObject players;
            try { players = JObject.Parse(viewData)["pl"] as JObject; }
            catch (JsonException) { return; }
            if (players == null) return;
            foreach (var player in players)
            {
                if (!(player.Value is JObject about) || !(about["s"] is JArray spirits)) continue;
                foreach (var id in spirits.Select(s => (string)s))
                    foreach (var spirit in record.Spirits)
                        if (spirit.Id == id)
                        {
                            spirit.Player = (string)about["d"]; spirit.Icon = (string)about["i"]; spirit.Color = (string)about["c"];
                        }
            }
        }
    }

    /// <summary>
    /// Puts boards together as the game's list of multiplayer games does (IslandView.PositionAllBoardViews with the numbers of the
    /// prefab 'Game List Entry'). A board is 180 x 120 units. A layout entry is a pair of board sides: ("A1", "B2").
    /// </summary>
    public static class Layout
    {
        public const float BoardWidth = 180f, BoardHeight = 120f;
        private const float Unit = 1f / 0.01302083f;                         // IslandView.DefaultCanvasScale
        // IslandView.AdjacentBoardPositions: sides 0-3, sides 0-3 when the sum of the two sides is odd, thematic sides 0-2
        private static readonly double[,] Adjacent =
        {
            { 0.76972789, 1.31802702 }, { 1.55, 0 }, { -0.76972789, -1.31802702 }, { -2.3, 0 },
            { 0, 1.34966004 }, { 1.14932001, -0.6853742 }, { 0, -1.34966004 }, { -2.3, 0 },
            { -0.77999997, 1.34 }, { 1.55, 0.01 }, { 0.77999997, -1.34 },
        };
        private const double Turn = 90, OddTurn = -30, IsletDistance = 1.2, IsletSpacing = 1.1;

        private class Place_ { public string Id; public double X, Y, A; public int Group; }

        public static List<BoardEntry> Place(IList<string> ids, IEnumerable<KeyValuePair<string, string>> layout, bool thematic, int spacing, IDictionary<string, int> angles)
        {
            var all = ids.Select((id, i) => new Place_ { Id = id, Group = i }).ToList();
            var lagoons = new List<HashSet<string>>();
            foreach (var pair in layout ?? Enumerable.Empty<KeyValuePair<string, string>>())
            {
                if (!Side(pair.Key, all, out var bottom, out int from) || !Side(pair.Value, all, out var top, out int to)) continue;
                if (from == 3 && to == 3) { Join(lagoons, bottom.Id, top.Id); continue; }
                if (from > 2 || to > 2 || bottom.Group == top.Group) continue;
                int steps = 2 + to - from, at = from;
                double turn = Turn * steps;
                if (thematic) at += 8;
                else if ((from + to) % 2 == 1) { turn += OddTurn * (from % 2 == 1 ? 1 : -1) * Math.Sign(steps); at += 4; }
                Offset(bottom, Adjacent[at, 0] * Unit, Adjacent[at, 1] * Unit, out double x, out double y);
                Move(all.Where(b => b.Group == top.Group).ToList(), top, x, y, bottom.A + turn);
                int old = top.Group;
                foreach (var b in all) if (b.Group == old) b.Group = bottom.Group;
            }
            Islets(all, lagoons, spacing, angles);
            // every thematic board that faces east is upside down (IslandView.UpdateExtents)
            bool flip = all.Count > 0 && all.All(b => b.Id.Contains("East"));
            Bounds(all, out double left, out double bottomY, out double right, out double topY);
            double cx = (left + right) / 2, cy = (bottomY + topY) / 2;
            return all.Select(b => new BoardEntry
            {
                Id = b.Id, X = (float)((b.X - cx) * (flip ? -1 : 1)), Y = (float)((b.Y - cy) * (flip ? -1 : 1)),
                Angle = (float)Normal(b.A + (flip ? 180 : 0)),
            }).ToList();
        }

        /// <summary>Boards that share only the open sea (side 3) stand in a circle around it.</summary>
        private static void Islets(List<Place_> all, List<HashSet<string>> lagoons, int spacing, IDictionary<string, int> angles)
        {
            int SizeOf(string id) => all.Count(b => b.Group == all.First(o => o.Id == id).Group);
            var ordered = lagoons.Select(l => l.OrderByDescending(SizeOf).ThenBy(id => id, StringComparer.Ordinal).ToList())
                .OrderBy(l => string.Join("", l), StringComparer.Ordinal);
            foreach (var lagoon in ordered)
            {
                var first = all.First(b => b.Id == lagoon[0]);
                // the original distance is negative: the sea is on the left of a board
                double r = Adjacent[3, 0] * Unit * 0.5 * Math.Pow(IsletDistance, lagoon.Count - 2) * Math.Pow(IsletSpacing, spacing);
                Offset(first, r, 0, out double cx, out double cy);
                angles.TryGetValue(first.Id, out int adjust);
                double step = (360.0 + adjust) / lagoon.Count, angle = first.A;
                foreach (var id in lagoon.Skip(1))
                {
                    angle += step;
                    var board = all.First(b => b.Id == id);
                    double rad = angle * Math.PI / 180;
                    Move(all.Where(b => b.Group == board.Group).ToList(), board, cx - r * Math.Cos(rad), cy - r * Math.Sin(rad), angle);
                }
            }
        }

        private static bool Side(string side, List<Place_> all, out Place_ board, out int number)
        {
            board = null; number = -1;
            if (string.IsNullOrEmpty(side) || !char.IsDigit(side[side.Length - 1])) return false;
            number = side[side.Length - 1] - '0';
            var id = side.Substring(0, side.Length - 1);
            board = all.FirstOrDefault(b => b.Id == id);
            return board != null && number <= 3;
        }

        private static void Join(List<HashSet<string>> sets, string a, string b)
        {
            var set = sets.FirstOrDefault(s => s.Contains(a) || s.Contains(b));
            if (set == null) sets.Add(set = new HashSet<string>());
            set.Add(a); set.Add(b);
        }

        private static void Offset(Place_ from, double dx, double dy, out double x, out double y)
        {
            double r = from.A * Math.PI / 180;
            x = from.X + dx * Math.Cos(r) - dy * Math.Sin(r);
            y = from.Y + dx * Math.Sin(r) + dy * Math.Cos(r);
        }

        /// <summary>Moves boards that belong together so that one of them is at the given place.</summary>
        private static void Move(List<Place_> boards, Place_ lead, double x, double y, double angle)
        {
            double r = (angle - lead.A) * Math.PI / 180, ox = lead.X, oy = lead.Y, turn = angle - lead.A;
            foreach (var b in boards)
            {
                double dx = b.X - ox, dy = b.Y - oy;
                b.X = x + dx * Math.Cos(r) - dy * Math.Sin(r);
                b.Y = y + dx * Math.Sin(r) + dy * Math.Cos(r);
                b.A = Normal(b.A + turn);
            }
        }

        private static double Normal(double angle) => (angle % 360 + 360) % 360;

        private static void Bounds(List<Place_> all, out double left, out double bottom, out double right, out double top)
        {
            left = bottom = double.MaxValue; right = top = double.MinValue;
            foreach (var b in all) Grow(b.X, b.Y, b.A, ref left, ref bottom, ref right, ref top);
            if (all.Count == 0) left = bottom = right = top = 0;
        }

        private static void Grow(double x, double y, double a, ref double left, ref double bottom, ref double right, ref double top)
        {
            double r = a * Math.PI / 180, c = Math.Abs(Math.Cos(r)), s = Math.Abs(Math.Sin(r));
            double w = (BoardWidth * c + BoardHeight * s) / 2, h = (BoardWidth * s + BoardHeight * c) / 2;
            left = Math.Min(left, x - w); right = Math.Max(right, x + w); bottom = Math.Min(bottom, y - h); top = Math.Max(top, y + h);
        }

        /// <summary>How large the boards are together, to fit them into a cell.</summary>
        public static void Size(IEnumerable<BoardEntry> boards, out float width, out float height)
        {
            double left = double.MaxValue, bottom = double.MaxValue, right = double.MinValue, top = double.MinValue;
            foreach (var b in boards) Grow(b.X, b.Y, b.Angle, ref left, ref bottom, ref right, ref top);
            width = right > left ? (float)(right - left) : BoardWidth;
            height = top > bottom ? (float)(top - bottom) : BoardHeight;
        }
    }
}
