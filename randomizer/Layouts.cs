// The ways to put balanced boards together. A board is a rhombus of two triangles; its sides are counted clockwise, 3 is the ocean and touches nothing.
// Which shapes there are is in layouts.gz (tools/randomizer/layouts.py): every one that the game's rules take, for 2 to 6 boards. For 7 there would be
// some 25,000; these are made when one is drawn.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandRandomizer
{
    /// <summary>One way to put boards together. Code: two letters for two sides that touch, a = side 0 of the first board, b = its side 1, d = side 0 of the second one.</summary>
    internal sealed class Shape
    {
        public readonly string Code; public readonly int Boards; private Place[] places;
        public Shape(string code) { Code = code; Boards = code.Length == 0 ? 1 : code.Max(c => c - 'a') / 3 + 1; }

        public IEnumerable<KeyValuePair<int, int>> Joins { get { for (int i = 0; i + 1 < Code.Length; i += 2) yield return new KeyValuePair<int, int>(Code[i] - 'a', Code[i + 1] - 'a'); } }
        /// <summary>As the game writes it, with these boards.</summary>
        public List<KeyValuePair<string, string>> With(IList<string> boards) => Joins.Select(j => new KeyValuePair<string, string>(boards[j.Key / 3] + j.Key % 3, boards[j.Value / 3] + j.Value % 3)).ToList();

        /// <summary>Where the boards are, the first one as the game shows a board alone.</summary>
        public Place[] Places
        {
            get
            {
                if (places != null) return places;
                var at = new Place?[Boards]; at[0] = new Place(0, 0, 0); var left = Joins.ToList();
                while (left.Count > 0)
                {
                    int had = left.Count;
                    foreach (var j in left.ToList())
                    {
                        int a = j.Key, b = j.Value; if (at[a / 3] == null) { int c = a; a = b; b = c; }
                        if (at[a / 3] == null) continue;
                        if (at[b / 3] == null) at[b / 3] = Place.Beside(at[a / 3].Value, a % 3, b % 3);
                        left.Remove(j);
                    }
                    if (left.Count == had) break;
                }
                return places = at.Select(p => p ?? new Place(0, 0, 0)).ToArray();
            }
        }
    }

    /// <summary>A board on a lattice of triangles: the corner at which its side 0 begins, and how often that side is turned by 60 degrees.</summary>
    internal struct Place
    {
        private static readonly int[] stepX = { 1, 0, -1, -1, 0, 1 }, stepY = { 0, 1, 1, 0, -1, -1 }, turns = { 0, 2, 3, 5 };
        public readonly int X, Y, Turn;
        public Place(int x, int y, int turn) { X = x; Y = y; Turn = ((turn % 6) + 6) % 6; }

        /// <summary>The corner at which a side begins; 4 is 0 again.</summary>
        public void Corner(int side, out int x, out int y) { x = X; y = Y; for (int i = 0; i < side % 4; i++) { int d = (Turn + turns[i]) % 6; x += stepX[d]; y += stepY[d]; } }
        /// <summary>The same corner in a picture, as wide as a side is long. y goes down.</summary>
        public void Corner(int side, out float x, out float y) { Corner(side, out int i, out int j); x = i + j * .5f; y = j * .8660254f; }

        /// <summary>The board that has its side there at the side of this one.</summary>
        public static Place Beside(Place board, int side, int its)
        {
            board.Corner(side + 1, out int x, out int y); int turn = board.Turn + turns[side] + 3 - turns[its]; new Place(0, 0, turn).Corner(its, out int fromX, out int fromY); return new Place(x - fromX, y - fromY, turn);
        }

        private long Edge(int side) { Corner(side, out int x, out int y); Corner(side + 1, out int u, out int v); return ((x + u + 64L) << 8) + y + v + 64; }        // its middle, twice
        /// <summary>The two triangles that it covers, each by its middle, three times.</summary>
        private IEnumerable<long> Ground() { for (int i = 0; i < 2; i++) { Corner(0, out int a, out int b); Corner(2, out int c, out int d); Corner(1 + 2 * i, out int e, out int f); yield return ((a + c + e + 128L) << 9) + b + d + f + 128; } }

        /// <summary>The sides that touch when all these boards are there; null if they cannot be.</summary>
        public static List<KeyValuePair<int, int>> Joined(IList<Place> boards)
        {
            var ground = new HashSet<long>(); var edges = new Dictionary<long, int>(); var joins = new List<KeyValuePair<int, int>>();
            for (int b = 0; b < boards.Count; b++)
            {
                foreach (var g in boards[b].Ground()) if (!ground.Add(g)) return null;
                for (int s = 0; s < 4; s++) { long e = boards[b].Edge(s); if (!edges.TryGetValue(e, out int other)) { edges[e] = 4 * b + s; continue; } if (s == 3 || other % 4 == 3) return null; joins.Add(new KeyValuePair<int, int>(3 * (other / 4) + other % 4, 3 * b + s)); }
            }
            return joins;
        }
    }

    internal static class Layouts
    {
        public const int Most = 7;
        private static readonly List<Shape>[] shown = new List<Shape>[Most + 1]; private static readonly string[][] others = new string[Most + 1][];
        static Layouts()
        {
            for (int n = 0; n <= Most; n++) { shown[n] = new List<Shape>(); others[n] = new string[0]; }
            using (var file = typeof(Layouts).Assembly.GetManifestResourceStream("layouts.gz")) using (var open = new GZipStream(file, CompressionMode.Decompress)) using (var text = new StreamReader(open))
                for (string line; (line = text.ReadLine()) != null;)
                {
                    var part = line.Split('\t'); int n = int.Parse(part[0]); string[] Codes(string of) => of.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    shown[n].Add(new Shape(part[1])); shown[n].AddRange(Codes(part[2]).Select(c => new Shape(c))); others[n] = Codes(part[3]);
                }
        }

        /// <summary>Those that the player can choose one by one, the game's own first.</summary>
        public static IReadOnlyList<Shape> Shown(int boards) => boards >= 0 && boards <= Most ? shown[boards] : shown[0];
        /// <summary>Whether there are more than these.</summary>
        public static bool More(int boards) => boards == Most || others[boards].Length > 0;

        /// <summary>One of all the others, each as likely.</summary>
        public static Shape Other(int boards, Random random)
        {
            if (boards < Most) return new Shape(others[boards][random.Next(others[boards].Length)]);
            for (int i = 0; i < 200; i++)
            {
                int which = random.Next(others[Most - 1].Length + shown[Most - 1].Count); var less = which < shown[Most - 1].Count ? shown[Most - 1][which] : new Shape(others[Most - 1][which - shown[Most - 1].Count]);
                int side = random.Next(3 * less.Boards); if (less.Joins.Any(j => j.Key == side || j.Value == side)) continue;
                var places = less.Places.ToList(); places.Add(Place.Beside(places[side / 3], side % 3, random.Next(3))); var joins = Place.Joined(places); if (joins == null) continue;
                var made = new Shape(string.Concat(joins.Select(j => $"{(char)('a' + j.Key)}{(char)('a' + j.Value)}"))); if (Legal(made)) return made;
            }
            return shown[Most][0];
        }

        /// <summary>Whether the game takes it: then its own list of the sides that touch is the same.</summary>
        public static bool Legal(Shape shape)
        {
            var boards = Constants.AllNonThematicBoardsInOrder.Take(shape.Boards).ToList(); var layout = shape.With(boards); string Key(KeyValuePair<string, string> p) => string.CompareOrdinal(p.Key, p.Value) < 0 ? p.Key + p.Value : p.Value + p.Key;
            var error = Log.ErrorDelegate; Log.ErrorDelegate = m => { };                          // it would write down what is wrong with it
            try { return new HashSet<string>(IslandBoardFactory.CreateIsland(boards, layout, false, false).BoardLayout.Select(Key)).SetEquals(layout.Select(Key)); } catch (Exception) { return false; } finally { Log.ErrorDelegate = error; }
        }
    }
}
