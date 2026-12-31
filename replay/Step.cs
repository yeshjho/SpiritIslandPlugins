using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine.Controller;

namespace SpiritIslandReplay
{
    public sealed partial class Rebuilder
    {
        public sealed class Unfit : Exception { public Unfit(string why, Exception of) : base(why, of) { } }

        // Equal pieces have numbers (Explorer2, Explorer7), and which number a piece gets depends on whether the game was opened again before.
        // So an answer also keeps what the pieces it names looked like, and where they were.
        public sealed partial class Step
        {
            internal static IEnumerable<PieceController> All(GameController gc) => gc.FindPieceControllers(p => true);

            /// The pieces an answer names: the name and what it looks like, in turn.
            public static string[] See(Decision d, GameController gc)
            {
                if (d.A.Length == 0 && d.B.Length == 0) return null;
                var ids = new HashSet<string>(d.A.Concat(d.B)); List<string> l = null;
                foreach (var p in All(gc)) if (ids.Contains(p.Identifier)) { l = l ?? new List<string>(); l.Add(p.Identifier); l.Add(p.Descriptor); }
                return l?.ToArray();
            }

            /// The answer to a question in which nothing is to be decided.
            public static Step To(Activation a) => new Step { D = new Decision { Type = a.GetType().Name, Key = a.ActivationString } };

            /// The open question of a game this is the answer to, or null. First only those with its name are asked whether they are open.
            public Activation Find(Driver d)
            {
                var alike = D.Alike(d); if (alike.Count > 0) return Find(alike);
                var open = d.Open(q => q.GetType().Name == D.Type); return Find(open) ?? Find(open, true);
            }

            /// The open question this is the answer to, or null. loose: a question that is only numbered differently will do, when there is no other.
            /// In a game that was opened again some count differently: how often a card was played, which of the things done in this phase it is.
            public Activation Find(IEnumerable<Activation> open, bool loose = false)
            {
                var list = open.Where(a => a.GetType().Name == D.Type).ToList();
                if (list.Count == 0) return null;
                // of several with the same name the one in the same place: where a game was not opened again as the recorded one was, the numbers in the names are others
                var alike = D.Alike(list);
                if (alike.Count > 0) return alike.Count == Alike ? alike[Nth] : D.Find(alike);
                var pieces = new HashSet<string>(All(list[0].GameController).Select(p => p.Identifier));
                string Kinds(string key) => Regex.Replace(Decision.Norm(key), @"\w+?\d+\b", m => pieces.Contains(m.Value) ? m.Value.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') : m.Value);
                string mine = Kinds(D.Key); list = list.Where(a => Fits(a)).ToList();
                var same = list.FirstOrDefault(a => Kinds(a.ActivationString) == mine);
                if (same != null || !loose) return same;
                // what it is about comes first in a key, and what is counted last
                string Words(string key) => Regex.Replace(key, @"\d+", "#");
                return list.Where(a => Words(Kinds(a.ActivationString)) == Words(mine)).OrderByDescending(a => Kinds(a.ActivationString).Zip(mine, (x, y) => x == y).TakeWhile(x => x).Count()).FirstOrDefault()
                    ?? Nearest(list) ?? (list.Count == 1 ? list[0] : null);
            }

            /// The question of other rules that is this one there: nearly every kind has got its name in another way once. Parts of it were added, or
            /// what the parts are, and something is called by what players read instead of by the name the rules have for it. So these are taken as the
            /// words they consist of, and it is the one that has the most of them in the same order. Where the answer does not say what is meant, every
            /// name has to be there.
            Activation Nearest(List<Activation> list)
            {
                IEnumerable<string> Names(string key) => Decision.Norm(key).Split('-').Skip(1).Select(p => p.Substring(p.IndexOf(':') + 1)).Where(p => p.Length > 1 && p.All(char.IsLetter));
                if (D.Kind == "" || D.Kind == "power")
                {
                    string growth = Decision.Growth(D.Key); var names = Names(D.Key).ToList();
                    list = list.Where(a => growth != null ? Decision.Grows(growth, Decision.Growth(a.ActivationString)) : !names.Except(Names(a.ActivationString)).Any()).ToList();
                }
                // all of the name may stand in the new one
                string About(string key) => Decision.Norm(key).Substring(key.IndexOf('-') + 1);
                var whole = list.Where(a => ("-" + About(a.ActivationString)).Contains("-" + About(D.Key))).ToList(); if (whole.Count == 1) return whole[0];
                List<string> Parts(string key) => Part.Matches(Decision.Norm(key)).Cast<Match>().Select(m => m.Value.ToLowerInvariant()).ToList();
                int Weight(string part) => char.IsDigit(part[0]) ? 1 : 3;
                var mine = Parts(D.Key); int half = mine.Sum(Weight) / 2, most = half; var best = new List<Activation>();
                foreach (var a in list)
                {
                    var other = Parts(a.ActivationString); var row = new int[other.Count + 1];
                    foreach (var part in mine)
                        for (int j = 1, before = 0; j <= other.Count; j++) { int above = row[j]; row[j] = part == other[j - 1] ? before + Weight(part) : Math.Max(above, row[j - 1]); before = above; }
                    if (row[other.Count] > most) { most = row[other.Count]; best.Clear(); }
                    if (row[other.Count] == most && most > half) best.Add(a);
                }
                return best.Count > 0 && best.Count == Alike ? best[Nth] : best.FirstOrDefault();
            }
            static readonly Regex Part = new Regex(@"[A-Z]?[a-z]+|[A-Z]+(?![a-z])|\d+", RegexOptions.Compiled);

            /// Whether that is a question to which the answer can be given: the pieces it names are there to choose from.
            bool Fits(Activation a)
            {
                if (a is SpiritPhaseActivation growth && D.Key.Contains("-Type:") && !D.Key.Contains("-Type:" + growth.GrowthType + "-")) return false;
                var d = In(a); bool Has(IEnumerable<string> choices) => d.A.Length == 0 || !d.A.Except(choices).Any();
                switch (d.Kind)
                {
                    case "index": return d.A.Length == 0 || Decision.Choices(a).Contains(d.A[0]);
                    case "pieces": return Has((a is GatherPiecesActivation g ? g.PieceChoices : ((SelectPiecesActivation)a).PieceChoices).Select(p => p.Identifier));
                    case "push": return Has(((PushPiecesActivation)a).PieceChoices.Select(p => p.Identifier));
                    case "move": return Has(((MovePresenceActivation)a).PresenceChoices.Select(p => p.Identifier));
                    case "damage": return Has(((DealDamageActivation)a).DamageTargets.Select(t => t.Identifier));
                    case "types": return Has(((ChoosePieceTypesForPiecesActivation)a).PiecesToSetTypes.Select(p => p.Identifier));
                    default: return true;
                }
            }

            /// Throws Unfit when the game has no such answer: the one on the screen may have newer rules than the recorded one.
            public void Give(Activation question)
            {
                try { In(question).Give(question); }
                catch (Exception e) when (Expected(e)) { throw new Unfit(e.Message, e); }
            }

            /// Whether that is what one piece looks like. Newer rules tell more of it than old ones, and what each part is: then all that the one says is
            /// in the other, too.
            static bool Same(string one, string other)
            {
                if (one == other) return true;
                string Labels(string s) => string.Concat(Label.Matches(s).Cast<Match>().Select(m => m.Value)); if (Labels(one) == Labels(other)) return false;
                string[] Parts(string s) => Label.Replace(s, "-").Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
                string[] a = Parts(one), b = Parts(other); if (a.Length > b.Length) { var c = a; a = b; b = c; }
                int i = 0; foreach (var part in b) if (i < a.Length && a[i] == part) i++;
                return a.Length > 0 && a[0] == b[0] && i == a.Length;
            }
            static readonly Regex Label = new Regex(@"-[A-Za-z]+:", RegexOptions.Compiled);

            /// The same answer as this question takes it. What the effects to choose from are called is a text for players, and other versions write some
            /// of them otherwise. It is the one with the same letters, else the one in the same place, when there are as many and it has half of the words.
            Decision In(Activation question)
            {
                var d = In(question.GameController); if (!(question is SelectEffectActivation) || d.Kind != "index" || d.A.Length == 0) return d;
                var all = Decision.Choices(question); if (all.Contains(d.A[0])) return d;
                string Letters(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();
                int Many(string key) => key.Split(new[] { ", " }, StringSplitOptions.None).Length;
                bool Near(string one, string other) { string[] a = Words(one), b = Words(other); return a.Intersect(b).Count() * 2 >= Math.Max(a.Length, b.Length); }
                string[] Words(string s) => Part.Matches(s).Cast<Match>().Select(m => m.Value.ToLowerInvariant()).Distinct().ToArray();
                string called = all.FirstOrDefault(c => Letters(c) == Letters(d.A[0]));
                if (called == null && d.B.Length > 0 && int.TryParse(d.B[0], out int i) && i >= 0 && i < all.Count && Many(question.ActivationString) == Many(d.Key) && Near(all[i], d.A[0])) called = all[i];
                return called == null ? d : new Decision { Type = d.Type, Key = d.Key, Kind = d.Kind, A = new[] { called }, B = d.B, Extra = d.Extra };
            }

            /// The same answer with the names the pieces have in this game.
            Decision In(GameController gc)
            {
                if (Seen == null) return D;
                var all = All(gc).ToList(); var used = new HashSet<string>(); Dictionary<string, string> other = null;
                for (int i = 0; i < Seen.Length; i += 2) if (all.Any(p => p.Identifier == Seen[i] && Same(p.Descriptor, Seen[i + 1]))) used.Add(Seen[i]);
                for (int i = 0; i < Seen.Length; i += 2)
                {
                    if (used.Contains(Seen[i])) continue;
                    var p = all.FirstOrDefault(q => Same(q.Descriptor, Seen[i + 1]) && !used.Contains(q.Identifier));
                    if (p == null) continue;
                    other = other ?? new Dictionary<string, string>(); other[Seen[i]] = p.Identifier; used.Add(p.Identifier);
                }
                if (other == null) return D;
                string Name(string s) => other.TryGetValue(s, out var n) ? n : s;
                return new Decision { Type = D.Type, Key = D.Key, Kind = D.Kind, A = D.A.Select(Name).ToArray(), B = D.B.Select(Name).ToArray(), Extra = D.Extra };
            }
        }
    }
}
