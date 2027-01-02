// Draws a game. First everything that decides about its difficulty is put together in all ways there are, each with its chance: how many spirits, the
// scenario, the map, the adversaries. So it is known how likely every difficulty is, and one of those that are wanted can be drawn at once, without trying.
// The rest, which boards and which spirits, comes after that.
//  - What is drawn first stays, and what does not go with it is left out of what is drawn later: spirits, scenario, map, adversaries.
//  - What the player has locked is as it is in the lobby. Redoing one thing means that all others are locked.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.View;

namespace SpiritIslandRandomizer
{
    internal sealed class Draw
    {
        private struct Way { public int Spirits; public Scenario Scenario; public bool Thematic, Extra, Islands; public double Chance; public int Boards => Spirits + (Extra ? 1 : 0); }
        private sealed class Foes { public string First, Second; public int Level, SecondLevel, Difficulty; public bool Tokens, Inland; public double Chance; }
        /// <summary>All adversaries that come to the same. On: with the balanced map, Thematic: with the other one.</summary>
        private sealed class Same { public int Difficulty; public bool Tokens; public double Balanced, Thematic; public readonly List<Foes> All = new List<Foes>(); }

        private readonly Chances c; private readonly Situation s; private readonly Locks locks; private readonly Setup now; private readonly bool seated, mapped, any;        // the spirits and the map stay; any difficulty will do
        private readonly List<Way> ways = new List<Way>(); private readonly List<Same> foes = new List<Same>(); private double balanced, thematic;
        private readonly double[] tokens = new double[16];                                          // how likely the spirits need them, by how many they are

        public const int Top = 40;
        /// <summary>How likely each difficulty is, whether it is wanted or not.</summary>
        public readonly double[] Each = new double[Top + 1];
        /// <summary>How likely one is that is wanted, without having looked for it.</summary>
        public double Fits;
        private double could;                                                                       // and everything that may have one, as long as nobody knows about the tokens
        /// <summary>Why nothing can be drawn. Null if it can.</summary>
        public string Missing;
        public bool Works => Missing == null;

        /// <summary>any: whatever difficulty is asked for.</summary>
        public Draw(Chances c, Situation s, Locks locks, bool any = false)
        {
            this.c = c; this.s = s; this.locks = locks = s.Wave ? locks.Wave() : locks; this.any = any || s.Wave || !c.Is("fit"); now = s.Now; seated = locks.Spirits && now.Seats.Count > 0; mapped = s.Wave || locks.Map && now.Boards.Count > 0 && now.Seats.Count > 0; Know(); Adversaries(); if (Works) Ways(); if (!Works) return;
            if (ways.Any(w => w.Thematic) && !s.Tokens) foreach (int n in ways.Select(w => w.Spirits).Distinct()) tokens[n] = Need(n);
            void Put(int d, double chance) { if (chance <= 0) return; Each[d] += chance; if (Wanted(d)) Fits += chance; }
            All((way, same, chance) => { double with = Tokens(way, same); Put(Of(way, same, true), chance * with); Put(Of(way, same, false), chance * (1 - with)); if (Could(way, same)) could += chance; return false; });
            if (s.Wave) { Array.Clear(Each, 0, Each.Length); Each[Math.Max(0, Math.Min(Top, now.Difficulty))] = Fits; }        // the game knows more about that than can be counted here
            if (Fits > 0) return; var can = Enumerable.Range(0, Top + 1).Where(d => Each[d] > 0).ToList();
            Missing = can.Count == 0 ? Words.Of("지금 설정으로는 나올 수 있는 조합이 없습니다.", "Nothing fits together with these settings.") : Words.Of($"이 설정으로는 난이도가 {Span(can, "~")}만 나옵니다.", $"These settings only give a difficulty of {Span(can, "-")}.");
        }
        private static string Span(List<int> all, string to) => all.Count == 1 ? all[0].ToString() : all[0] + to + all[all.Count - 1];
        private bool Wanted(int difficulty) => any || difficulty >= c["from"] && difficulty <= c["to"];
        private static int Of(Way way, Same same, bool with) => Math.Max(0, Math.Min(Top, Of(way.Scenario, same.Difficulty, way.Thematic, way.Islands, way.Extra, with)));
        private static int Of(Scenario scenario, int foes, bool thematic, bool islands, bool extra, bool tokens)
        {
            int d = (scenario?.Difficulty ?? 0) + foes; if (thematic) d += GameController.GetThematicDifficultyModifier(tokens); if (islands) d++; if (extra) d += GameController.GetExtraBoardDifficultyModifier(d); return d;
        }
        /// <summary>How difficult the game finds it.</summary>
        public static int Of(Setup x) => Of(Facts.Scenario(x.Scenario), Both(x.Adversary, x.Level, x.Second, x.SecondLevel), x.Thematic, x.Islands, x.Extra && x.Seats.Count > 0, x.Tokens);
        private static int Both(string first, int level, string second, int secondLevel)
        {
            int D(string id, int at) { var a = id == null ? null : Facts.Adversary(id); return a == null ? 0 : a.Difficulty[Math.Min(at, a.Difficulty.Length - 1)]; }
            int one = D(first, level), two = D(second, secondLevel); return second == null ? one : Math.Max(one, two) + (int)Math.Round(Math.Min(one, two) * .625f);
        }

        /// <summary>Everything that can come, until it is enough.</summary>
        private void All(Func<Way, Same, double, bool> each)
        {
            foreach (var way in ways) foreach (var same in foes) { double chance = way.Chance * (way.Thematic ? same.Thematic / thematic : same.Balanced / balanced); if (chance > 0 && each(way, same, chance)) return; }
        }
        /// <summary>How likely there are tokens with it. The spirits decide about that, and it only matters on the thematic map: that is more difficult without.</summary>
        private double Tokens(Way way, Same same) => s.Tokens || same.Tokens ? 1 : way.Thematic ? tokens[way.Spirits] : 0;
        /// <summary>Whether it can have a difficulty that is wanted.</summary>
        private bool Could(Way way, Same same) { double with = Tokens(way, same); return with > 0 && Wanted(Of(way, same, true)) || with < 1 && Wanted(Of(way, same, false)); }

        public Setup Next(Random random)
        {
            for (int i = 0; i < 5000; i++)
            {
                double at = random.NextDouble() * could; Way way = default; Same same = null; All((w, f, chance) => { if (!Could(w, f)) return false; way = w; same = f; at -= chance; return at < 0; });
                // When it is too easy or too difficult with these spirits, all of it is drawn again. With other spirits only, some of them would come more often than they should.
                var seats = Sit(way.Spirits, random); if (seats == null) continue; bool with = s.Tokens || same.Tokens || Needs(seats); int difficulty = Of(way, same, with); if (!Wanted(difficulty)) continue;
                var who = Pick(same.All, f => way.Thematic && f.Inland && soft ? 0 : f.Chance, random);
                var to = new Setup { Seats = seats, Scenario = way.Scenario?.Id, Thematic = way.Thematic, Tokens = with, Difficulty = s.Wave ? now.Difficulty : difficulty, Adversary = who.First, Level = who.Level, Second = who.Second, SecondLevel = who.SecondLevel };
                if (mapped) { to.Boards = now.Boards.ToList(); to.Layout = now.Layout?.ToList(); } else Island(way, to, random);
                return to;
            }
            return null;
        }

        private static T Pick<T>(IList<T> from, Func<T, double> weight, Random random)
        {
            double all = 0; foreach (var x in from) all += weight(x); if (all <= 0) return default; double at = random.NextDouble() * all; T last = default;
            foreach (var x in from) { double w = weight(x); if (w <= 0) continue; last = x; at -= w; if (at < 0) break; } return last;
        }
        private static void Shuffle<T>(IList<T> all, Random random) { for (int i = all.Count - 1; i > 0; i--) { int k = random.Next(i + 1); var x = all[i]; all[i] = all[k]; all[k] = x; } }

        // ---- adversaries

        /// <summary>The thematic map without France from level 2 on, unless there is nothing else.</summary>
        private bool soft;

        private void Adversaries()
        {
            if (locks.Adversary) { var d = new Foes { First = now.Adversary, Second = now.Second, Level = now.Level, SecondLevel = now.SecondLevel, Chance = 1 }; Add(d); Sum(); return; }
            var there = Facts.Adversaries.Where(a => s.Owned(a.Id) && c["adversary." + a.Id] > 0).ToList(); double[] number = { c["adversaries.0"], there.Count == 0 && !Facts.Adversaries.Any(a => s.Owned(a.Id)) ? 0 : c["adversaries.1"], s.Two ? c["adversaries.2"] : 0 }, level = Enumerable.Range(0, 7).Select(i => (double)c["level." + i]).ToArray();
            double all = number.Sum(), levels = level.Sum();
            if (all <= 0) { Missing = Words.Of("적대국 수의 확률이 모두 0입니다.", "All chances for the number of adversaries are 0."); return; }
            if (number[1] + number[2] > 0 && levels <= 0) { Missing = Words.Of("적대국 레벨의 확률이 모두 0입니다.", "All chances for the level of an adversary are 0."); return; }
            int needed = number[2] > 0 ? 2 : number[1] > 0 ? 1 : 0; if (there.Count < needed) { Missing = Words.Of(there.Count == 0 ? "고를 수 있는 적대국이 없습니다." : "적대국 2개를 고르려면 확률이 0이 아닌 적대국이 2개는 있어야 합니다.", there.Count == 0 ? "There is no adversary to choose." : "Two adversaries need at least two with a chance above 0."); return; }
            if (number[0] > 0) Add(new Foes { Chance = number[0] / all }); double sum = there.Sum(a => c["adversary." + a.Id]);
            foreach (var a in there)
            {
                double first = c["adversary." + a.Id] / sum; for (int i = 0; i < 7; i++)
                {
                    double chance = first * level[i] / levels; if (chance <= 0) continue;
                    if (number[1] > 0) Add(new Foes { First = a.Id, Level = i, Chance = chance * number[1] / all }); if (number[2] <= 0) continue;
                    foreach (var b in there) if (b != a) for (int k = 0; k < 7; k++) if (level[k] > 0) Add(new Foes { First = a.Id, Level = i, Second = b.Id, SecondLevel = k, Chance = chance * number[2] / all * c["adversary." + b.Id] / (sum - c["adversary." + a.Id]) * level[k] / levels });
                }
            }
            Sum();
        }
        private readonly Dictionary<int, Same> cells = new Dictionary<int, Same>();
        private void Add(Foes f)
        {
            f.Difficulty = Both(f.First, f.Level, f.Second, f.SecondLevel);
            f.Tokens = f.First != null && (Facts.Adversary(f.First)?.Tokens ?? false) || f.Second != null && (Facts.Adversary(f.Second)?.Tokens ?? false); f.Inland = f.First == Facts.France && f.Level >= 2 || f.Second == Facts.France && f.SecondLevel >= 2;
            int key = f.Difficulty * 2 + (f.Tokens ? 1 : 0); if (!cells.TryGetValue(key, out var same)) foes.Add(cells[key] = same = new Same { Difficulty = f.Difficulty, Tokens = f.Tokens });
            same.All.Add(f); same.Balanced += f.Chance; if (!f.Inland) same.Thematic += f.Chance;
        }
        private void Sum()
        {
            balanced = foes.Sum(f => f.Balanced); thematic = foes.Sum(f => f.Thematic); soft = c.Is("advised") && thematic > 1e-12;
            if (!soft) { foreach (var f in foes) f.Thematic = f.Balanced; thematic = balanced; }
        }

        // ---- spirits, scenario and map

        private void Ways()
        {
            var numbers = new Dictionary<int, double>(); bool kept = seated || mapped || now.Seats.Count > 0 && c.Is("spirits.keep");
            if (kept) numbers[seated ? now.Seats.Count : Math.Max(s.Stay, Fewest())] = 1;
            else { for (int n = Math.Max(1, Fewest()); n <= s.Most; n++) if (c["spirits." + n] > 0) numbers[n] = c["spirits." + n]; if (numbers.Count == 0) { Missing = Words.Of(s.People.Count > 1 ? $"{s.People.Count}명이 할 수 있는 정령 수의 확률이 모두 0입니다." : "정령 수의 확률이 모두 0입니다.", "All chances for a possible number of spirits are 0."); return; } }
            double all = numbers.Values.Sum();
            foreach (var n in numbers)
            {
                if (Sit(n.Key, new Random(1)) == null) { Missing = Words.Of($"정령을 {n.Key}명 뽑아야 하는데, 고를 수 있는 정령이 모자랍니다.", $"There are not enough spirits to choose {n.Key}."); return; }
                var scenarios = Scenarios(n.Key); if (!Works) return; double some = scenarios.Sum(x => x.Value); foreach (var x in scenarios) { Maps(n.Key, x.Key, n.Value / all * x.Value / some); if (!Works) return; }
            }
        }
        /// <summary>A player has one spirit at least, and the locked ones.</summary>
        private int Fewest() => s.People.Count == 0 ? 1 : s.People.Sum(p => Math.Max(1, now.Seats.Count(x => Stays(x) && x.Player == p.Actor)));
        private bool Stays(Seat seat) => locks.Spirits || locks.One.Contains(seat.Spirit);

        private List<KeyValuePair<Scenario, double>> Scenarios(int n)
        {
            var all = new List<KeyValuePair<Scenario, double>>(); void Add(Scenario x, double chance) { if (chance > 0) all.Add(new KeyValuePair<Scenario, double>(x, chance)); }
            // each player has exactly one spirit then, and alone that would be none to speak of; the river lies in its own way
            bool Goes(Scenario x) => (x.Id != Facts.Diversity || n > 1 && (!s.Room || s.People.Count == n)) && (!mapped || (x.Thematic || !now.Thematic) && (x.Archipelago || !now.Islands) && (x.Id != Facts.River || now.Scenario == x.Id));
            if (locks.Scenario) { var x = Facts.Scenario(now.Scenario); if (x == null || Goes(x) || now.Scenario == x.Id && mapped) Add(x, 1); return all; }
            double one = c["scenarios"] / 100.0; var there = Facts.Scenarios.Where(x => s.Owned(x.Id)).ToList(); if (there.Count == 0) one = 0;
            if (one > 0 && there.All(x => c["scenario." + x.Id] == 0)) { Missing = Words.Of("고를 수 있는 시나리오가 없습니다.", "There is no scenario to choose."); return all; }
            double sum = there.Where(Goes).Sum(x => c["scenario." + x.Id]); if (sum <= 0) one = 0; Add(null, 1 - one); if (one > 0) foreach (var x in there.Where(Goes)) Add(x, one * c["scenario." + x.Id] / sum);
            return all;
        }

        private void Maps(int n, Scenario scenario, double chance)
        {
            if (mapped && n > now.Boards.Count) { Missing = Words.Of($"정령이 {n}명 있어야 하는데, 그대로 두는 섬에는 보드가 {now.Boards.Count}개뿐입니다.", $"{n} spirits are needed, but the island that stays has only {now.Boards.Count} board{(now.Boards.Count == 1 ? "" : "s")}."); return; }
            if (mapped) { ways.Add(new Way { Spirits = n, Scenario = scenario, Thematic = now.Thematic, Extra = now.Boards.Count > n, Islands = now.Islands, Chance = chance }); return; }
            double extra = s.Extra ? c["extra"] / 100.0 : 0; if (extra < 1) Map(n, scenario, false, chance * (1 - extra)); if (extra > 0 && Works) Map(n, scenario, true, chance * extra);
        }
        private void Map(int n, Scenario scenario, bool extra, double chance)
        {
            int boards = n + (extra ? 1 : 0); double other = c["map"] / 100.0, islands = s.Islands && boards > 1 && (scenario?.Archipelago ?? true) ? c["islands"] / 100.0 : 0; int There(bool which) => Facts.Boards.Count(b => b.Thematic == which && s.Owned(b.Id));
            if (!(scenario?.Thematic ?? true) || There(true) < boards) other = 0; else if (There(false) < boards) other = 1;
            if (locks.Adversary && soft == false && c.Is("advised") && other < 1 && foes.Any(f => f.All.Any(x => x.Inland))) other = 0;        // France is there already
            if (other > 0 && Sets(boards).Count == 0) { Missing = Words.Of($"고를 수 있는 테마 보드로는 {boards}개짜리 섬을 만들 수 없습니다.", $"The thematic boards to choose from make no island of {boards}."); return; }
            if (other < 1 && Balanced().Count < boards) { Missing = Words.Of($"균형 보드를 {boards}개 뽑아야 하는데, 고를 수 있는 보드가 모자랍니다.", $"There are not enough balanced boards to choose {boards}."); return; }
            if (other < 1 && islands < 1 && boards > 1 && scenario?.Id != Facts.River && !Layouts.Shown(boards).Any(x => c[Key(x)] > 0) && !(Layouts.More(boards) && c[Key(boards)] > 0)) { Missing = Words.Of($"보드 {boards}개의 배치 확률이 모두 0입니다.", $"All chances for the layout of {boards} boards are 0."); return; }
            if (other > 0) ways.Add(new Way { Spirits = n, Scenario = scenario, Thematic = true, Extra = extra, Chance = chance * other });
            if (other < 1 && islands < 1) ways.Add(new Way { Spirits = n, Scenario = scenario, Extra = extra, Chance = chance * (1 - other) * (1 - islands) });
            if (other < 1 && islands > 0) ways.Add(new Way { Spirits = n, Scenario = scenario, Extra = extra, Islands = true, Chance = chance * (1 - other) * islands });
        }
        public static string Key(Shape shape) => $"shape.{shape.Boards}.{shape.Code}";
        /// <summary>For all others with so many boards.</summary>
        public static string Key(int boards) => $"shape.{boards}.*";

        // ---- the island

        private List<Board> balancedBoards; private List<Board> Balanced() => balancedBoards ?? (balancedBoards = Facts.Boards.Where(b => !b.Thematic && s.Owned(b.Id) && c["board." + b.Id] > 0).ToList());
        private readonly Dictionary<int, List<List<Board>>> sets = new Dictionary<int, List<List<Board>>>();
        /// <summary>The islands of so many boards that the thematic map has.</summary>
        private List<List<Board>> Sets(int boards)
        {
            if (sets.TryGetValue(boards, out var known)) return known; var all = Facts.Boards.Where(b => b.Thematic && s.Owned(b.Id) && c["board." + b.Id] > 0).ToList(); var found = sets[boards] = new List<List<Board>>();
            for (int i = 1; i < 1 << all.Count; i++) { var some = all.Where((_, k) => (i >> k & 1) == 1).ToList(); if (some.Count == boards && Facts.Together(some)) found.Add(some); } return found;
        }

        private void Island(Way way, Setup to, Random random)
        {
            int n = way.Boards; List<Board> boards;
            if (way.Thematic) boards = Pick(Sets(n), x => x.Aggregate(1.0, (w, b) => w * c["board." + b.Id] / 100), random).ToList();
            else
            {
                boards = new List<Board>(); var left = Balanced().ToList();
                while (boards.Count < n)
                {
                    var good = n > 4 || !c.Is("advised") ? left : left.Where(b => !boards.Any(o => o.Against.Contains(b.Id))).ToList(); if (good.Count == 0) good = left;
                    var one = Pick(good, b => c["board." + b.Id], random); boards.Add(one); left.Remove(one);
                }
            }
            Shuffle(boards, random); to.Boards = boards.Select(b => b.Id).ToList(); if (way.Thematic || n == 1) return;
            if (!way.Islands) { to.Layout = way.Scenario?.Id == Facts.River ? NewGameDataContainer.GetDefaultBoardLayout(to.Boards, Facts.River)?.ToList() : Lie(n, random).With(to.Boards); return; }
            // an archipelago: in how many parts, how large they are, and at which boards they face each other
            int parts = random.Next(2, n + 1); var size = Enumerable.Repeat(1, parts).ToArray(); for (int i = parts; i < n; i++) size[random.Next(parts)]++;
            to.Layout = new List<KeyValuePair<string, string>>(); var coasts = new List<string>(); int from = 0;
            foreach (int k in size)
            {
                var own = to.Boards.GetRange(from, k); from += k; var shape = k == 1 ? new Shape("") : Lie(k, random); to.Layout.AddRange(shape.With(own)); var open = Enumerable.Range(0, k).Where(b => Open(shape.Places, b)).ToList();
                coasts.Add(own[open.Count > 0 ? open[random.Next(open.Count)] : random.Next(k)]);
            }
            for (int i = 0; i < parts; i++) for (int k = i + 1; k < parts; k++) to.Layout.Add(new KeyValuePair<string, string>(coasts[i] + "3", coasts[k] + "3"));
        }
        private Shape Lie(int boards, Random random)
        {
            var shown = Layouts.Shown(boards); var all = new List<Shape>(shown); if (Layouts.More(boards)) all.Add(null);
            double Weight(Shape x) => c[x == null ? Key(boards) : Key(x)]; if (all.All(x => Weight(x) == 0)) return shown[0]; return Pick(all, Weight, random) ?? Layouts.Other(boards, random);
        }
        /// <summary>Whether another island could lie before the ocean of this board: no board of its own is in the way.</summary>
        private static bool Open(Place[] places, int which)
        {
            places[which].Corner(3, out float ax, out float ay); places[which].Corner(4, out float bx, out float by); float nx = by - ay, ny = ax - bx;        // outward, as the corners are counted clockwise and y goes down
            for (float far = .2f; far < 4; far += .2f) for (float along = .1f; along < 1; along += .2f) { float x = ax + (bx - ax) * along + nx * far, y = ay + (by - ay) * along + ny * far; foreach (var p in places) if (Inside(p, x, y)) return false; }
            return true;
        }
        private static bool Inside(Place place, float x, float y)
        {
            for (int i = 0; i < 4; i++) { place.Corner(i, out float ax, out float ay); place.Corner(i + 1, out float bx, out float by); if ((bx - ax) * (y - ay) - (by - ay) * (x - ax) < 0) return false; } return true;
        }

        // ---- the spirits

        private double[][] can; private double[][][] how;                                            // by person and spirit: how likely it is for them, and each of its aspects
        private bool alike;
        private void Know()
        {
            can = new double[s.People.Count][]; how = new double[s.People.Count][][];
            for (int p = 0; p < s.People.Count; p++)
            {
                can[p] = new double[Facts.Spirits.Count]; how[p] = new double[Facts.Spirits.Count][];
                for (int i = 0; i < Facts.Spirits.Count; i++)
                {
                    var x = Facts.Spirits[i]; how[p][i] = x.Aspects.Select(a => s.People[p].Can(x, a) ? c[$"aspect.{x.Id}_{a.Id}"] : 0.0).ToArray(); if (x.Aspects.Count == 1 && s.People[p].Can(x, x.Aspects[0])) how[p][i][0] = 1;
                    can[p][i] = how[p][i].Sum() > 0 ? c["spirit." + x.Id] : 0;
                }
            }
            alike = can.All(x => x.SequenceEqual(can[0]));
        }

        /// <summary>Spirits for so many seats, each in the place of its board. Null if there are not enough.</summary>
        private List<Seat> Sit(int n, Random random)
        {
            if (seated) return now.Seats.Select(x => x.Copy()).ToList();
            var seats = new Seat[n]; var late = new List<Seat>(); var used = new HashSet<int>(); int Index(string id) => Facts.Spirits.FindIndex(x => x.Id == id);
            for (int i = 0; i < now.Seats.Count; i++) if (Stays(now.Seats[i])) { used.Add(Index(now.Seats[i].Spirit)); if (i < n) seats[i] = now.Seats[i].Copy(); else late.Add(now.Seats[i].Copy()); }
            foreach (var x in late) { int free = Array.IndexOf(seats, null); if (free < 0) return null; seats[free] = x; }

            // who gets how many: as many as they have, or one each and the rest spread evenly
            int people = s.People.Count; var has = s.People.Select(p => seats.Count(x => x != null && x.Player == p.Actor)).ToArray(); var gets = new int[people];
            if (people > 1 && s.People.All(p => p.Spirits > 0) && s.People.Sum(p => p.Spirits) == n) for (int p = 0; p < people; p++) gets[p] = s.People[p].Spirits;
            else for (int p = 0; p < people; p++) gets[p] = Math.Max(1, has[p]);
            var turns = new List<int>(); for (int p = 0; p < people; p++) for (int i = has[p]; i < gets[p]; i++) turns.Add(p);
            for (int rest = n - gets.Sum(); rest > 0; rest--)
            {
                var order = Enumerable.Range(0, people).ToList(); Shuffle(order, random); int to = -1; foreach (int p in order.OrderBy(p => gets[p])) { turns.Add(p); if (alike || Enough(turns, 0, used)) { to = p; break; } turns.RemoveAt(turns.Count - 1); }
                if (to < 0) return null; gets[to]++;
            }
            var places = Enumerable.Range(0, n).Where(i => seats[i] == null).ToList(); if (turns.Count != places.Count) return null;

            // whoever has the least to choose from goes first, and nobody takes what another one cannot do without
            Shuffle(turns, random); Shuffle(places, random); if (!alike) turns = turns.OrderBy(p => can[p].Where((w, i) => w > 0 && !used.Contains(i)).Count()).ToList();
            for (int t = 0; t < turns.Count; t++)
            {
                int p = turns[t], got = -1; HashSet<int> not = null;
                while (true)
                {
                    double all = 0; for (int i = 0; i < can[p].Length; i++) if (!used.Contains(i) && (not == null || !not.Contains(i))) all += can[p][i]; if (all <= 0) return null;
                    double at = random.NextDouble() * all; got = -1; for (int i = 0; i < can[p].Length; i++) if (can[p][i] > 0 && !used.Contains(i) && (not == null || !not.Contains(i))) { got = i; at -= can[p][i]; if (at < 0) break; }
                    used.Add(got); if (alike || Enough(turns, t + 1, used)) break; used.Remove(got); (not ?? (not = new HashSet<int>())).Add(got);
                }
                var x = Facts.Spirits[got]; var ways = how[p][got]; seats[places[t]] = new Seat { Spirit = x.Id, Player = s.People[p].Actor, Aspect = x.Aspects[Pick(Enumerable.Range(0, ways.Length).ToList(), i => ways[i], random)].Id };
            }
            return seats.ToList();
        }
        /// <summary>Whether everybody who is still to choose can get something.</summary>
        private bool Enough(List<int> turns, int from, HashSet<int> used)
        {
            var taken = new Dictionary<int, int>();
            bool Find(int t, HashSet<int> seen) { for (int i = 0; i < Facts.Spirits.Count; i++) if (can[turns[t]][i] > 0 && !used.Contains(i) && seen.Add(i) && (!taken.TryGetValue(i, out int by) || Find(by, seen))) { taken[i] = t; return true; } return false; }
            for (int t = from; t < turns.Count; t++) if (!Find(t, new HashSet<int>())) return false; return true;
        }

        private static bool Needs(List<Seat> seats) => seats.Any(x => Facts.Aspect(x.Spirit, x.Aspect)?.Tokens ?? false);
        /// <summary>
        /// About how likely so many spirits need the tokens, for what the window shows. It is counted in some draws, always the same ones, so that the number does not flicker, and
        /// kept as long as nothing about the spirits changes.
        /// </summary>
        private double Need(int n)
        {
            if (!can.Any(x => x.Where((w, i) => w > 0 && Facts.Spirits[i].Aspects.Any(a => a.Tokens)).Any())) return Needs(now.Seats.Where(Stays).ToList()) ? 1 : 0;
            var key = new System.Text.StringBuilder(); key.Append(n).Append(' ').Append(now.Seats.Count); foreach (var x in now.Seats) key.Append(' ').Append(x.Player).Append(Stays(x) ? x.Spirit + "_" + x.Aspect : ""); for (int p = 0; p < can.Length; p++) for (int i = 0; i < can[p].Length; i++) if (can[p][i] > 0) { key.Append(' ').Append(i).Append(':').Append(can[p][i]); foreach (double w in how[p][i]) key.Append(',').Append(w); }
            string asked = key.ToString(); if (known.TryGetValue(asked, out double had)) return had;
            const int tries = 250; var random = new Random(7); int need = 0; for (int i = 0; i < tries; i++) { var x = Sit(n, random); if (x != null && Needs(x)) need++; }
            if (known.Count > 30) known.Clear(); return known[asked] = need / (double)tries;
        }
        private static readonly Dictionary<string, double> known = new Dictionary<string, double>();
    }
}
