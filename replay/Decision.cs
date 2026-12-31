using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// One answer a player gave: which question (type and the engine's own key) and what was chosen.
    /// It holds only text and numbers, so it can be saved, and it works on any GameController that is at the same point.
    public sealed class Decision
    {
        public string Type, Key;
        public string Kind = "";              // "", index, auto, power, pieces, damage, push, move, elements, number, types, adjacency, board, scenario
        public string[] A = new string[0];    // ids
        public string[] B = new string[0];    // second ids or amounts
        public string About; public int At; public bool Told;   // only used while searching: another thing it is about, where the record has the question, and whether the answer was read off it
        /// Also only while searching: the record says nothing about it, and it can take long until it shows whether it was right.
        public bool Unsaid;
        /// Also only while searching: which of the open questions with this very name. Up to 1.0.9020 a name does not say what a question comes from.
        public int Twin;
        public string Extra;                  // energy and apart (Give), the lands in which pieces count as a sacred site, or (OfLand) land
        /// The question is which of its neighbours an isolated land keeps, and not which lands are joined.
        public bool OfLand => Type == nameof(SetAdjacencyActivation) && Extra == "land";

        /// What was chosen cannot be chosen here.
        internal const string No = "no such choice: ";

        public override string ToString() => $"{Type} {Key} {Kind} [{string.Join(",", A)}] [{string.Join(",", B)}] {Extra}{(Twin > 0 ? "~" + Twin : "")}";

        static readonly Regex Numbers = new Regex(@"(InstanceNumber: |JournalIndex=)\d+|Action-\d+|\d+/(?=Select|Use|Spirit|Move)|(?<![A-Za-z\d])\d+/(?=[A-Z][A-Za-z]*-)", RegexOptions.Compiled);
        public static string Norm(string s) => s == null ? null : Kept(ref _norm, s, x => Numbers.Replace(x, m => Regex.Replace(m.Value, @"\d+", "#")));
        // the same names come again and again
        [ThreadStatic] static Dictionary<string, string> _norm, _uncounted, _words;
        static string Kept(ref Dictionary<string, string> t, string s, Func<string, string> make)
        {
            if (t == null || t.Count >= 5000) t = new Dictionary<string, string>();
            return t.TryGetValue(s, out var r) ? r : t[s] = make(s);
        }
        /// Opening a game again begins a growth once more that was not through, and counts it once more. These numbers are part of the names, too,
        /// but nothing in the game depends on them.
        static readonly Regex Counts = new Regex(@"(?<=-OptionUsed:)\d+-OptionUndone:\d+-GroupUsed:\d*|(?<=SpiritPhaseActivation-\w+-\d*-\d*-[^- ]*-\w+-\d*-)\d+-\d+-\d*|(?<=(?:MovePresenceActivation|SelectLocation)-)\d+(?=-)|(?<=layPowerCard-\w+-\d+-)\d+-\d+|(?<=-)(?<!^GrowthGroup-\w+(?:-\d+)*-)\d+(?=-*$)", RegexOptions.Compiled);
        /// Whether the growth was begun less often than when that name was written down.
        public static bool Behind(string name, string recorded)
        {
            IEnumerable<int> Of(string s) => Counts.Matches(s).Cast<Match>().SelectMany(m => Regex.Matches(m.Value, @"\d+").Cast<Match>()).Select(m => int.Parse(m.Value));
            return Of(name).Zip(Of(recorded), (x, y) => x < y).Any(x => x);
        }
        static readonly Regex OfGrowth = new Regex(@"SpiritPhaseActivation-(?:Spirit:)?(\w+)-(?:Group:)?(\d*)-(?:OptionIndex:)?(\d*)-(?:Node:)?([^- ]*)-(?:Type:)?(\w+)(?:-(?:OptionNumber:)?(\d*)(?=-|$)|$)", RegexOptions.Compiled);
        /// Which growth the name of a question is about, or null.
        public static string Growth(string name) { var m = OfGrowth.Match(name ?? ""); return m.Success ? string.Join("-", m.Groups.Cast<Group>().Skip(1).Select(g => g.Value)) : null; }
        /// Whether two of these are the same. Up to 1.0.9020 a name does not say how much there is to have, which comes last.
        public static bool Grows(string one, string other) => one != null && other != null &&
            (one == other || one.EndsWith("-") != other.EndsWith("-") && one.Substring(0, one.LastIndexOf('-')) == other.Substring(0, other.LastIndexOf('-')));
        public static string Uncounted(string s) => s == null ? null : Kept(ref _uncounted, s, x => Counts.Replace(x, "#"));
        /// Everything that a name lists, in no order of its own. names: the pieces that have changed places, see Record.Near.
        public static string Words(string s, Dictionary<string, string> names)
        {
            if (s == null) return null;
            string all = Kept(ref _words, s, x => Sorted(x.Split(Between, StringSplitOptions.RemoveEmptyEntries))), now = Record.Rename(all, names);
            return now == all ? all : Sorted(now.Substring(1, now.Length - 2).Split(','));
        }
        static string Sorted(string[] l) { Array.Sort(l, StringComparer.Ordinal); return "[" + string.Join(",", l) + "]"; }
        static readonly char[] Between = { '-', '/', ',', ' ', '[', ']', '{', '}', '(', ')' };
        /// How far the numbers are apart that Norm leaves out, when those of the first one are higher by so many.
        public static long Apart(string a, string b, int higher)
        {
            IEnumerable<long> Of(string s) => Numbers.Matches(s).Cast<Match>().SelectMany(m => Regex.Matches(m.Value, @"\d+").Cast<Match>()).Select(m => long.Parse(m.Value));
            return Of(a).Zip(Of(b), (x, y) => Math.Abs(x - higher - y)).Sum();
        }

        public Activation Find(IEnumerable<Activation> open)
        {
            var list = Alike(open); var same = list.Where(a => a.ActivationString == Key).ToList();
            return same.Count > Twin ? same[Twin] : same.Concat(list).FirstOrDefault();
        }

        /// The same of a game, in which only those with this name are asked whether they are open.
        public List<Activation> Alike(Driver d)
        {
            string mine = Norm(Key); var r = d.Open(a => a.GetType().Name == Type && Norm(a.ActivationString) == mine);
            return r.Count > 0 ? r : d.Open(a => a.GetType().Name == Type && Uncounted(Norm(a.ActivationString)) == Uncounted(mine));
        }

        /// The open questions with this name, whatever their numbers are. Two growths that were chosen together may ask the same at once.
        public List<Activation> Alike(IEnumerable<Activation> open)
        {
            string mine = Norm(Key); var same = open.Where(a => a.GetType().Name == Type).ToList(); var r = same.Where(a => Norm(a.ActivationString) == mine).ToList();
            // the counts in it are others when the game was opened again since the answer was found
            return r.Count > 0 ? r : same.Where(a => Uncounted(Norm(a.ActivationString)) == Uncounted(mine)).ToList();
        }

        static List<PieceController> Pieces(IEnumerable<PieceController> from, string[] ids) => ids.Select(i => from.First(p => p.Identifier == i)).ToList();

        /// Gives the answer to the question. Throws when it does not fit.
        public void Give(Activation a)
        {
            a.HasViewGivenInfo = true;
            switch (Kind)
            {
                case "": return;
                case "auto": a.AutoResolve(); return;
                case "index":
                    {
                        var choices = Choices(a);
                        int i = A.Length == 0 ? -1 : choices.IndexOf(A[0]);
                        if (A.Length > 0 && i < 0)
                        {
                            var other = Named(a, ((IEnumerable)a.GetType().GetMethod("GetChoices").Invoke(a, null)).Cast<BaseController>().ToList(), A[0]) ?? throw new InvalidOperationException(No + A[0]);
                            a.GetType().GetMethods().First(m => m.Name == "GiveInfo" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsInstanceOfType(other)).Invoke(a, new object[] { other });
                            return;
                        }
                        if (A.Length > 0 && B.Length > 0) { int k = int.Parse(B[0]); if (k < choices.Count && choices[k] == A[0]) i = k; }
                        a.GetType().GetMethod("GiveInfo", new[] { typeof(int) }).Invoke(a, new object[] { i });
                        return;
                    }
                case "power":
                    {
                        var p = (UsePowerActivation)a;
                        var t = Target(p);
                        if (t == null && A.Length > 0) throw new InvalidOperationException($"{No}{A[0]} among {string.Join(" ", p.PowerTargetChoices?.Select(c => c.Identifier) ?? new string[0])}");
                        var more = (Extra ?? "").Split(' '); ElementSet es = null;
                        // without any elements is something else than nothing said about them, and for the aspect Dark Fire some stand in for each other
                        if (B.Length > 0) es = Older.Set(more.Contains("apart") ? null : p.SpiritUsingPower?.Alike(), B.Where(e => e != "none").Select(e => (ElementType)Enum.Parse(typeof(ElementType), e)));
                        p.GiveInfo(t, es, more.Contains("energy"));
                        return;
                    }
                case "pieces":
                    if (a is GatherPiecesActivation g) g.GiveInfo(Pieces(g.PieceChoices, A));
                    else { var s = (SelectPiecesActivation)a; s.GiveInfo(Pieces(s.PieceChoices, A)); }
                    return;
                case "damage":
                    {
                        var d = (DealDamageActivation)a;
                        var r = new Dictionary<DamageTargetController, int>();
                        for (int i = 0; i < A.Length; i++) r[d.DamageTargets.First(t => t.Identifier == A[i])] = int.Parse(B[i]);
                        d.GiveInfo(r);
                        return;
                    }
                case "push":
                    {
                        var p = (PushPiecesActivation)a;
                        var r = new Dictionary<PieceController, LocationController>();
                        for (int i = 0; i < A.Length; i++) r[p.PieceChoices.First(t => t.Identifier == A[i])] = Named(p, p.PushDestinationChoices, B[i]) ?? throw new InvalidOperationException(No + B[i]);
                        p.GiveInfo(r);
                        return;
                    }
                case "move":
                    {
                        var m = (MovePresenceActivation)a;
                        if (A.Length == 0) m.GiveInfo(null, null);
                        else m.GiveInfo(m.PresenceChoices.First(p => p.Identifier == A[0]), Named(m, m.DestinationChoices, B[0]) ?? throw new InvalidOperationException(No + B[0]));
                        return;
                    }
                case "elements":
                    ((ChooseElementsActivation)a).GiveInfo(A.Select(e => (ElementType)Enum.Parse(typeof(ElementType), e)).ToList());
                    return;
                case "number": ((ChooseNumberActivation)a).GiveInfo(int.Parse(A[0])); return;
                case "types":
                    {
                        var t = (ChoosePieceTypesForPiecesActivation)a;
                        var r = new Dictionary<PieceController, PieceTypeGroup>();
                        for (int i = 0; i < A.Length; i++) r[t.PiecesToSetTypes.First(p => p.Identifier == A[i])] = Only(t.PotentialPieceTypes, B[i].Split('/'));
                        // lands that a card has joined are one key here, whichever of them was named
                        var sites = Extra == null ? null : t.Places().Where(l => l != null).ToDictionary(l => l, l => false); var said = Extra?.Split('/');
                        if (sites != null) foreach (var l in t.Places().Where(l => l != null)) sites[l] |= said.Contains(l.Identifier);
                        t.GiveInfo(r, sites);
                        return;
                    }
                case "board":
                    {
                        var n = (AddNewBoardActivation)a; var at = new KeyValuePair<string, string>(A[0], B[0]);
                        if (!n.GetAllLegalPairs().Contains(at)) throw new InvalidOperationException("no such place: " + at);
                        n.GiveInfo(new[] { at });
                        return;
                    }
                case "adjacency":
                    {
                        var s = (SetAdjacencyActivation)a;
                        var from = s.Allowed() ?? s.GameController.Places(a).ToList();
                        s.GiveInfo(A.Select(i => from.First(l => l.Identifier == i)).ToList());
                        return;
                    }
                case "scenario":
                    {
                        // the screen says nothing when there is only one player
                        var s = (ScenarioActivation)a; var spirits = s.GameController.SpiritControllers.Where(x => A.Contains(x.Identifier)).ToArray();
                        s.GiveInfo(spirits.Length == 0 ? null : spirits);
                        return;
                    }
                default: throw new InvalidOperationException(Kind);
            }
        }

        /// The kinds a piece can be said to count as. "Token" and "island piece" are no kinds of their own, they come with the others.
        public static IEnumerable<string> Kinds(PieceTypeGroup g) =>
            g.PieceTypes.Where(t => t != PieceType.Token && t != PieceType.IslandPiece).Select(t => t.ToString()).Concat(g.TokenTypes.Select(t => t.ToString())).Concat(g.IslandPieceTypes.Select(t => t.ToString()));
        static PieceTypeGroup Only(PieceTypeGroup all, string[] kinds)
        {
            var g = new PieceTypeGroup(all);
            foreach (var t in all.PieceTypes.ToList()) if (t != PieceType.Token && t != PieceType.IslandPiece && !kinds.Contains(t.ToString())) g.RemovePieceType(t);
            foreach (var t in all.TokenTypes.ToList()) if (!kinds.Contains(t.ToString())) g.RemoveTokenType(t);
            foreach (var t in all.IslandPieceTypes.ToList()) if (!kinds.Contains(t.ToString())) g.RemoveIslandPieceType(t);
            return g;
        }

        /// What a power is used on: a land or a spirit.
        public PowerTargetController Target(UsePowerActivation p) => A.Length == 0 ? null :
            Named(p, p.PowerTargetChoices, A[0]) ?? Named(p, p.Extra(), A[0]);

        /// Of lands that a card has joined to one the rules offer only the first, and take each of them for it. Players can click any.
        static T Named<T>(Activation a, IEnumerable<T> all, string id) where T : class =>
            all?.FirstOrDefault(c => (c as BaseController)?.Identifier == id) ?? (Land(a.GameController, id) is BaseController l && all?.Any(c => c.Equals(l)) == true ? l as T : null);
        public static LandController Land(GameController gc, string id) => id == null ? null : gc.FindLandController(id);

        public static List<string> Choices(Activation a) =>
            ((IEnumerable)a.GetType().GetMethod("GetChoices").Invoke(a, null)).Cast<BaseController>().Select(b => b.Identifier).ToList();
    }
}
