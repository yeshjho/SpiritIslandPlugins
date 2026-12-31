using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// The possible answers to every kind of question the rules can ask (there are fewer than thirty kinds), the likely ones first.
    /// What the journal mentions next only decides the order; whether an answer is right is decided by playing it.
    public sealed partial class Rebuilder
    {
        IEnumerable<(string Id, string From, string To)> Moves(JournalEntry e) => _l.Back == null ? Recorded(e) : Recorded(e).Select(m => (Mine(m.Id), Mine(m.From), Mine(m.To)));
        static IEnumerable<(string Id, string From, string To)> Recorded(JournalEntry e)
        {
            switch (e)
            {
                case MoveIslandPiecesJournalEntry a: return a.IslandPieceMovements.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, m.Item3?.Identifier));
                case MovePresenceJournalEntry b: return b.PresenceMovements.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, m.Item3?.Identifier));
                case MoveTokensJournalEntry c: return c.TokenMovements.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, m.Item3?.Identifier));
                case DestroyPiecesJournalEntry g: return g.Destroys.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, (string)null));
            }
            return Older.Moves(e);
        }

        static Decision New(Activation a, string kind = "", IEnumerable<string> x = null, IEnumerable<string> y = null, string extra = null) =>
            new Decision { Type = a.GetType().Name, Key = a.ActivationString, Kind = kind, A = x?.ToArray() ?? new string[0], B = y?.ToArray() ?? new string[0], Extra = extra };

        IEnumerable<JournalEntry> Pending(int from, int end) { for (int i = from; i < end; i++) if (!_l.Done[i] && _r.Use[i] == null) yield return _r.Entries[i]; }

        /// The damage an entry tells of, as the answer to this question. Invaders with strife deal theirs one after the other: each time it is asked,
        /// and only the sum is written down. Then what has been dealt already comes off, and of the rest any part can be the answer. First those that
        /// hit who comes after this one, because nobody hurts himself.
        IEnumerable<Decision> Dealt(DealDamageActivation d, DealDamageJournalEntry j)
        {
            var before = new Dictionary<string, int>(); if (d.DamageDistribution != null) foreach (var k in d.DamageDistribution) before[k.Key.Identifier] = k.Value;
            var ids = new HashSet<string>(d.DamageTargets.Select(t => t.Identifier)); int Left(string id, int all) => all - (before.TryGetValue(id, out int n) ? n : 0);
            var hit = (j.DamageDistribution ?? new Dictionary<string, int>()).Select(k => (Id: Mine(k.Key), N: k.Value)).Select(k => (k.Id, N: Left(k.Id, k.N))).Where(k => ids.Contains(k.Id) && k.N > 0).ToList();
            Decision Of(IEnumerable<(string Id, int N)> l) => New(d, "damage", l.Select(k => k.Id), l.Select(k => k.N.ToString()));
            int sum = hit.Sum(k => k.N); if (sum == 0) yield break;
            if (sum <= d.DamageAmount || d.DamageDistribution == null) yield return Of(hit);
            if (d.DamageDistribution == null) yield break;
            var now = new HashSet<string>(d.DamageAmountsBySource?.Keys.Select(k => k.Identifier) ?? Enumerable.Empty<string>()); var later = new HashSet<string>(((IEnumerable<DamageSource>)j.DamageSources ?? new DamageSource[0]).Select(k => Mine(k.Identifier)).Where(k => !now.Contains(k)));
            IEnumerable<List<(string Id, int N)>> Parts(int i, int left)
            {
                if (left == 0 || i == hit.Count) { yield return new List<(string, int)>(); yield break; }
                for (int n = Math.Min(left, hit[i].N); n >= 0; n--) foreach (var rest in Parts(i + 1, left - n)) { if (n > 0) rest.Insert(0, (hit[i].Id, n)); yield return rest; }
            }
            foreach (var l in Parts(0, Math.Min(sum, d.DamageAmount)).Take(2000).OrderByDescending(l => l.Sum(k => k.N)).ThenByDescending(l => l.Where(k => later.Contains(k.Id)).Sum(k => k.N)).Take(40)) yield return Of(l);
        }

        List<Decision> Options()
        {
            // whether a question is open, and its name, is only looked up for those it matters for: the rules take long for that
            var open = _l.D.Asked(out bool exclusive); var isOpen = new bool?[open.Count]; var names = new string[open.Count];
            bool Is(int x) => isOpen[x] ?? (isOpen[x] = Driver.IsOpen(open[x])).Value;
            string K(int x) => names[x] ?? (names[x] = _r.Name(open[x].ActivationString, _l.Names));
            int first = First(), end = End(), far = Phase(); var until = far > end ? new[] { end, far } : new[] { end };
            var r = new List<Decision>(); var seen = new HashSet<string>();
            var raw = new string[open.Count]; string Raw(int x) => raw[x] ?? (raw[x] = open[x].ActivationString);
            int Twins(int x) => Enumerable.Range(0, x).Count(y => open[y].GetType() == open[x].GetType() && Raw(y) == Raw(x) && Is(y));
            void Add(int x, IEnumerable<Decision> l, int at = -1) { int twin = -1; foreach (var d in l) if (d != null) { d.Twin = twin < 0 ? twin = Twins(x) : twin; if (seen.Add(d.ToString())) { d.At = at; r.Add(d); } } }

            // questions whose answer is written down: the next one in the record, then others in the same step
            var types = open.Select(a => a.GetType().Name).ToList(); var all = Enumerable.Range(0, open.Count); int named = 0;
            for (int i = first; i < end && named < (exclusive ? 1 : 6); i++)
            {
                var u = _r.Use[i]; if (u == null || _l.Done[i]) continue;
                string k = _r.Name(u.ActivationInstanceIdentifier);
                // two of the same may be open: a spirit that draws two cards is asked for both at once. The numbers in their names count the entries
                // that were there before, so they tell which one it was
                var alike = all.Where(x => types[x] == u.ActivationType && K(x) == k && Is(x)).ToList();
                if (alike.Count > 1) alike = alike.OrderBy(x => Math.Min(Decision.Apart(open[x].ActivationString, u.ActivationInstanceIdentifier, 0), Decision.Apart(open[x].ActivationString, u.ActivationInstanceIdentifier, _l.Mine - i))).ToList();
                int j = alike.Count > 0 ? alike[0] : -1;
                if (j < 0 && exclusive && u.ChoiceIdentifiers != null) j = all.Where(x => types[x] == u.ActivationType && Is(x) && open[x].GetType().GetMethod("GetChoices") != null && Decision.Choices(open[x]).SequenceEqual(u.ChoiceIdentifiers)).DefaultIfEmpty(-1).First();
                // another one of equal pieces is among those it is about, see Near. The answer has to name it already
                if (j < 0 && i == first && _r.Silent && all.Where(x => types[x] == u.ActivationType && Is(x)).Select(x => (At: x, Swap: Record.Swaps(K(x), k, Pieces, Alike))).Where(x => x.Swap != null).Take(2).ToList() is var like && like.Count == 1)
                {
                    j = like[0].At; Swap(like[0].Swap); Array.Clear(names, 0, names.Length);
                }
                if (j < 0) continue;
                named++; foreach (int to in until) { Add(j, Recorded(open[j], u, i, to), i); foreach (int other in alike.Skip(1)) Add(other, Recorded(open[other], u, i, to), i); }
                // or nobody pressed it, and the game used it by itself on the way to the next phase. Then it leaves out what players can do with it
                if (all.Where(x => open[x] is ContinueActivation && Is(x)).DefaultIfEmpty(-1).First() is int go && go >= 0 && open[j].ShouldPreventGameFromEnteringNextState() && open[j].CanAutoResolve && open[j].ShouldAutoResolve()) Add(go, new[] { New(open[go]) });
                // taking something back can take back more, which is written down before it. So the first one named need not be the one that was used
                if (i == first && !(open[j] is UndoSpiritPhaseActivation)) { r.AddRange(Closed()); return r; }
            }
            // questions that leave no entry of their own, only what the answer did
            foreach (int to in until) foreach (int x in all) if (!Writes(open[x]) && Is(x)) Add(x, Unrecorded(open[x], to).Take(exclusive ? 60 : 8));
            // none of them: then it is one whose answer tells nothing
            if (r.Count == 0 && exclusive) foreach (int x in all.Where(Is)) Add(x, Unrecorded(open[x], end).Take(60));
            // what takes a growth back begins with an entry of its own, and nothing else that players do begins with that one
            bool back = first < end && _r.Use[first]?.ActivationType == nameof(UndoSpiritPhaseActivation);
            bool Begins(Decision d) => d.Type == nameof(UndoSpiritPhaseActivation) || d.Type == nameof(SelectGrowthGroupActivation);
            return r.Select((d, i) => (d, i, w: Mentioned(d, first, far))).OrderBy(x => back && !Begins(x.d)).ThenBy(x => x.w).ThenBy(x => x.i).Select(x => x.d).Concat(Closed()).ToList();
        }

        /// The game may have been closed and opened again here, or where it had saved itself before it came here. Older versions did not write that down.
        IEnumerable<Decision> Closed()
        {
            if (_r.Silent && _l.SavedAt == _l.Mine) yield return new Decision { Type = "", Key = "", Kind = "reload", At = -1 };
            if (_l.Prior != null || _l.Saves != null) yield return new Decision { Type = "", Key = "", Kind = "earlier", At = -1 };
        }

        /// Whether using this one writes an entry with its own name. If it does and the record has no such entry, it was not used.
        static bool Writes(Activation a) => a.ShouldRecordUseActivationJournalEntry && !(a is ContinueActivation || a is ChooseElementsActivation || a is ChooseNumberActivation || a is MovePresenceActivation || a is PlayPowerCardActivation || a is UnplayPowerCardActivation || a is SelectPiecesActivation);

        /// All pieces that are there.
        HashSet<string> Pieces() => new HashSet<string>(Step.All(_l.D.GC).Select(p => p.Identifier));

        /// Where a piece is and in what condition. Two pieces of one kind are the same for the game when this is the same.
        static string Lies(PieceController p) => (p.OwnerLocationController?.Identifier ?? "-") + (p is IslandPieceController i ? "/" + i.DamageTaken + "/" + i.NumberOfPhysicalStrifes : "");
        Dictionary<string, string> Lying() { var d = new Dictionary<string, string>(); foreach (var p in Step.All(_l.D.GC)) d[p.Identifier] = Lies(p); return d; }
        Dictionary<string, string> _was;   // that for every piece before the last answer

        /// Whether two pieces, by their recorded names, are the same for the game now, or were before the last answer: what it did to one of them
        /// is what made them differ. Two that are new since then may have come in another order. One that is not there any more cannot be asked.
        bool Alike(string one, string other)
        {
            string a = Mine(one), b = Mine(other); var now = Lying();
            if (!now.TryGetValue(a, out var x) || !now.TryGetValue(b, out var y) || x == y) return true;
            if (_was == null) return false;
            bool one0 = _was.TryGetValue(a, out x), other0 = _was.TryGetValue(b, out y); return one0 == other0 && x == y;
        }

        /// How far ahead the record first mentions everything this answer is about.
        int Mentioned(Decision d, int first, int end)
        {
            if (d.Told || d.Kind == "elements" || d.Kind == "number" || d.Kind == "damage" || d.Kind == "types") return 0;
            // these have an order of their own
            if (d.At >= 0 && (d.Type == nameof(SetAdjacencyActivation) || d.Type == nameof(ScenarioActivation))) return d.At - first;
            var ids = d.A.Concat(d.Kind == "index" || d.Kind == "power" ? new string[0] : d.B).ToList();
            if (d.About != null) ids.Add(d.About);
            if (ids.Count == 0) return d.Type == nameof(ContinueActivation) ? 100001 : 100000;
            int at = 0;
            foreach (var id in ids)
            {
                int i = first; string name = Record.Rename(id, _l.Names); while (i < end && (_l.Done[i] || _r.Sig[i].IndexOf(name, StringComparison.Ordinal) < 0)) i++;
                at = Math.Max(at, i < end ? i - first : 99999);
            }
            return at;
        }


        IEnumerable<Decision> Recorded(Activation a, UseActivationJournalEntry u, int at, int end)
        {
            switch (a)
            {
                case UsePowerActivation p:
                    var on = u.PowerTarget != null ? new[] { (u.PowerTarget as BaseModel).Identifier } : null; string energy = u.ShouldSpendEnergy ? "energy" : null;
                    // the elements that count, if the player said so: with a threshold switched off, or with markers spent or not. None is an answer, too
                    var with = u.ElementTypes == null ? null : u.ElementTypes.Length == 0 ? new[] { "none" } : u.ElementTypes.Select(e => e.ToString()).ToArray();
                    yield return New(a, "power", on, with, energy);
                    // those of a threshold do not stand in for each other, those of the spirit may. The record does not say which they were
                    if (with != null && p.SpiritUsingPower?.Alike()?.Intersect(u.ElementTypes).Any() == true) yield return New(a, "power", on, with, (energy + " apart").Trim());
                    yield break;
                case GatherPiecesActivation g:
                    var have = new HashSet<string>(g.PieceChoices.Select(c => c.Identifier));
                    yield return New(a, "pieces", (u.Pieces ?? new Piece[0]).Select(q => Mine(q.Identifier)).Where(have.Contains));
                    yield break;
                case ScenarioActivation _: case DealDamageActivation _: case PushPiecesActivation _: case ChoosePieceTypesForPiecesActivation _: case SetAdjacencyActivation _: case AddNewBoardActivation _:
                    foreach (var d in Unrecorded(a, end, at)) yield return d;
                    yield break;
                case SpiritPhaseActivation _: case SpecialRuleActivation _: case ReminderCardActivation _: yield return New(a); yield break;
            }
            if (a.GetType().GetMethod("GetChoices") == null) { yield return New(a); yield break; }
            int ix = u.SelectionIndex ?? -1; var ids = u.ChoiceIdentifiers?.Select(Mine).ToArray();
            if (ix < 0 || ids == null || ix >= ids.Length) { yield return New(a, "index"); yield break; }
            var now = Decision.Choices(a);
            // of lands that are joined the rules offer the first one, and the one that was clicked is written down besides
            string land = Mine((u.Location as BaseModel)?.Identifier); bool joined = land != null && land != ids[ix] && !now.Contains(land) && now.Any(n => One(n, land));
            if (!joined && !now.Contains(ids[ix])) yield break;
            var pick = New(a, "index", new[] { joined ? land : ids[ix] }, new[] { ix.ToString() });
            if (ix == 0 && a.SkipToAutoResolve && a.CanAutoResolve)
            {
                // the first choice is also what "decide the rest for me" records. When the game was closed at the next one, it asks after it was opened again
                if (AskedAgain(u, at + 1, Math.Max(end, Phase()))) { yield return pick; yield return New(a, "auto"); } else { yield return New(a, "auto"); yield return pick; }
            }
            else yield return pick;
        }

        /// The same land, or two that a card has joined. The rules themselves call these two the same only from 1.0.9651 on.
        bool One(string land, string other) => land == other || Decision.Land(_l.D.GC, land) is LandController l && Decision.Land(_l.D.GC, other) is LandController m && (l.Equals(m) || l.IsCombinedWithLand(m, true));

        static Decision Unsaid(Decision d, bool told) { d.Unsaid = true; d.Told = told; return d; }

        /// How many more pieces of blight lie in each of these lands later than lie there now and were put there since: seen from the next entry that says how many
        /// there were, or from the end of the game. Sure: no other blight can have been pushed there without a word before that.
        Dictionary<string, (int More, bool Sure)> Strayed(IEnumerable<string> lands, int from)
        {
            var now = new Dictionary<string, int>(); var at = new Dictionary<string, string>(); var r = new Dictionary<string, (int, bool)>();
            foreach (var p in Step.All(_l.D.GC)) if (p.IsBlight && p.Place()?.Identifier is string l) { now.TryGetValue(l, out int n); now[l] = n + 1; at[p.Identifier] = l; }
            foreach (string land in lands)
            {
                now.TryGetValue(land, out int have); int i = from; bool sure = true;
                for (; i < _n; i++)
                {
                    if (_l.Done[i]) continue;
                    if (_r.Entries[i] is AddBlightJournalEntry a && a.Destination?.Identifier == land) { r[land] = (a.OriginalNumberOfBlight - have, sure); break; }
                    if (_r.Entries[i] is RemoveBlightJournalEntry b && Older.From(b) == land) have -= b.AmountOfBlight;
                    var u = _r.Use[i]; if (u == null) continue;
                    if (u.ActivationType == nameof(GatherPiecesActivation) && u.Pieces != null)
                        foreach (var p in u.Pieces.Where(p => p is BlightPiece)) { if ((u.Location as BaseModel)?.Identifier == land) have++; else if (at.TryGetValue(Mine(p.Identifier), out var was) && was == land) have--; }
                    else if (u.ActivationType == nameof(PushPiecesActivation) && Regex.IsMatch(u.ActivationInstanceIdentifier, @"\bBlight\d") && Regex.IsMatch(u.ActivationInstanceIdentifier, @"\b" + land + @"\b")) sure = false;
                }
                if (i == _n) { _r.Blight.TryGetValue(land, out int last); r[land] = (last - have, sure); }
            }
            return r;
        }

        /// Did the game ask the same again for the rest of the choices? Then it was not told to decide the rest.
        bool AskedAgain(UseActivationJournalEntry u, int from, int end)
        {
            var (kind, numbers) = Kind(u); string first = u.ChoiceIdentifiers.First();
            for (int i = from; i < end; i++)
            {
                var v = _r.Use[i];
                if (v?.ChoiceIdentifiers == null || _l.Done[i] || v.ActivationType != u.ActivationType) continue;
                var (k, n) = Kind(v); if (k != kind || n.Count != numbers.Count) continue;
                var other = n.Zip(numbers, (x, y) => x - y).Where(d => d != 0).ToList(); bool has = v.ChoiceIdentifiers.Contains(first);
                if (other.Count == 0 && has) return false;     // that is the next time
                if (other.Count == 1 && other[0] == 1 || other.All(d => d == -1) && other.Count < 2 && !has && !v.ChoiceIdentifiers.Except(u.ChoiceIdentifiers).Any()) return true;
            }
            return false;
        }

        /// What a question is about, without who is asked and what there is to choose from, and the numbers in it: the how manieth of its kind it
        /// is, or how many are left.
        (string, List<int>) Kind(UseActivationJournalEntry u)
        {
            var known = new HashSet<string>(u.ChoiceIdentifiers.Concat(_l.D.GC.SpiritControllers.Select(s => s.Identifier))); var words = new List<string>(); var numbers = new List<int>();
            foreach (var p in u.ActivationInstanceIdentifier.Split('-'))
                if (int.TryParse(p, out int n)) numbers.Add(n);
                else if (p != "" && !p.Split(new[] { "/", ", " }, StringSplitOptions.None).All(known.Contains)) words.Add(p);
            return (string.Join("-", words), numbers);
        }

        static bool Fits(ChooseElementsActivation c, IEnumerable<ElementType> l) => l.All(q => c.AllowedElements.Contains(q)) && (c.NumberOfElementsToChoose == null || c.Loses() && l.Count() <= c.NumberOfElementsToChoose || l.Count() == c.NumberOfElementsToChoose);

        Decision Move(MovePresenceActivation mp, (string Id, string From, string To) m)
        {
            if (m.To == null || !mp.PresenceChoices.Any(c => c.Identifier == m.Id) || !mp.DestinationChoices.Any(c => One(c.Identifier, m.To))) return null;
            return New(mp, "move", new[] { m.Id }, new[] { m.To });
        }

        /// Those of the pieces that an entry names, for each of the next entries that name any (the damage they got, what they were replaced with),
        /// in the order in which it names them: often that is the order in which they were chosen.
        IEnumerable<List<string>> Named(List<string> pieces, int from, int end)
        {
            for (int i = from, seen = 0; i < end && seen < 40; i++)
            {
                if (_l.Done[i] || _r.Use[i] != null) continue;
                seen++; var words = new Dictionary<string, int>(); foreach (var w in _r.Sig[i].Split(' ', '=', ',', ':', '>', '(', ')', '[', ']', '{', '}')) if (!words.ContainsKey(w)) words[w] = words.Count;
                var named = pieces.Select(p => (Id: p, At: words.TryGetValue(Record.Rename(p, _l.Names), out int at) ? at : -1)).Where(p => p.At >= 0).OrderBy(p => p.At).Select(p => p.Id).ToList();
                if (named.Count > 0) yield return named;
            }
        }

        /// The lists of only these pieces in the names of the next questions, as they stand there: what is done to several pieces is named after them, in the order in which they were chosen.
        IEnumerable<List<string>> Listed(List<string> pieces, int from, int end)
        {
            for (int i = from, seen = 0; i < end && seen < 10; i++)
            {
                if (_l.Done[i] || _r.Use[i]?.ActivationInstanceIdentifier == null) continue; seen++;
                foreach (var part in _r.Use[i].ActivationInstanceIdentifier.Split('-', '|')) if (part.IndexOf('/') > 0) { var l = part.Split('/').Select(Mine).ToList(); if (l.Distinct().Count() == l.Count && l.All(pieces.Contains)) yield return l; }
            }
        }

        /// Those of the pieces that could be chosen, for each of the next questions in the record with any of them among its choices.
        IEnumerable<List<string>> Offered(List<string> pieces, int from, int end)
        {
            for (int i = from, seen = 0; i < end && seen < 20; i++)
            {
                if (_l.Done[i] || _r.Use[i]?.ChoiceIdentifiers == null) continue;
                seen++; var these = new HashSet<string>(_r.Use[i].ChoiceIdentifiers.Select(Mine)); these.IntersectWith(pieces); if (these.Count > 0) yield return these.ToList();
            }
        }

        /// For two lands the next entry in which something goes from one to the other, or could be pushed there, or that names one as a neighbour of the
        /// other, until lands are joined again. The question about that still says which were neighbours before. A list is one of neighbours when all others in it are.
        Dictionary<(string, string), int> Between(IEnumerable<string> lands, int from)
        {
            var all = new HashSet<string>(lands); var r = new Dictionary<(string, string), int>(); int i = from;
            void Add(string p, string q)
            {
                if (p != q && all.Contains(p) && all.Contains(q)) foreach (var k in new[] { (p, q), (q, p) }) if (!r.ContainsKey(k)) r[k] = i;
            }
            var near = new Dictionary<(string, string), bool>(); var gc = _l.D.GC;
            bool Near(string p, string q)
            {
                if (!near.TryGetValue((p, q), out bool yes)) near[(p, q)] = yes = Decision.Land(gc, p) is LandController x && Decision.Land(gc, q) is LandController y && gc.IslandController.AreAdjacent(x, y); return yes;
            }
            // the land itself can come first in it, and no other place
            void List(string p, string[] list)
            {
                int own = Array.IndexOf(list, p); if (own > 0) return; string other = null;
                foreach (string q in list) if (q != p && !Near(p, q)) { if (other != null) return; other = q; }
                if (other != null) Add(p, other);
            }
            for (int seen = 0; i < _n && seen < 400; i++)
            {
                if (_l.Done[i]) continue;
                seen++; var u = _r.Use[i];
                if (u == null) { foreach (var m in Recorded(_r.Entries[i])) if (m.From != null && m.To != null) Add(m.From, m.To); continue; }
                bool ways = Record.IsWays(u); IEnumerable<string> words = (u.ActivationInstanceIdentifier ?? "").Split('-');
                if (Kept(u, out string land, out var keeps)) { foreach (string n in keeps) Add(land, n); words = words.SkipWhile(w => w != land).Skip(1); }
                // the last word of a question about lands are those one can choose
                if (u.ActivationType == nameof(SetAdjacencyActivation)) words = words.Take(words.Count() - 1);
                var one = words.Where(all.Contains).Distinct().ToList();
                if (one.Count > 0) foreach (var list in words.Select(w => w.Split('/')).Where(l => l.Length > 1 || Lands.IsMatch(l[0]))) foreach (string p in one) List(p, list);
                if (ways) break;
            }
            return r;
        }

        /// An isolated land and its neighbours, from the question which of them it keeps.
        static bool Kept(UseActivationJournalEntry u, out string land, out string[] lands)
        {
            land = null; lands = null; if (u.ActivationType != nameof(SetAdjacencyActivation) || Record.IsWays(u)) return false;
            var words = (u.ActivationInstanceIdentifier ?? "").Split('-'); land = words.FirstOrDefault(Lands.IsMatch); if (land == null) return false;
            // up to 1.0.9516 these are not their names but their titles
            lands = words[words.Length - 1].Replace(" ", "").Split('/'); return true;
        }

        /// Which two lands are joined, or none. It is not written down anywhere, but often it shows soon, and of the last time the game that is over still knows it.
        IEnumerable<Decision> Join(SetAdjacencyActivation sa, int from)
        {
            var l = sa.Allowed().ToList(); var now = sa.Joined()?.ToList();
            // they stay joined in the next phases too. Of neighbours it says nothing, unless they are neighbours because they are joined now
            var pairs = new List<(Decision D, bool Now, int Seen)>(); var seen = Between(l.Select(x => x.Identifier), from);
            int Seen(int i, int k, bool same) => l[i] is LandController x && l[k] is LandController y && seen.TryGetValue((x.Identifier, y.Identifier), out int at) && (same || !_l.D.GC.IslandController.AreAdjacent(x, y)) ? at : -1;
            for (int i = 0; i < l.Count; i++) for (int k = i + 1; k < l.Count; k++)
            {
                bool same = now != null && now.Count == 2 && now.Contains(l[i]) && now.Contains(l[k]);
                pairs.Add((New(sa, "adjacency", new[] { l[i].Identifier, l[k].Identifier }), same, Seen(i, k, same)));
            }
            if (Enumerable.Range(from, _n - from).All(i => _l.Done[i] || !Record.IsWays(_r.Use[i])))
            {
                var last = Regex.Matches(_r.Joined, @"\{(\d+)/").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).Distinct()
                    .Select(n => l.OfType<LandController>().FirstOrDefault(x => _l.D.GC.IslandController.Island.GetLandMatrixIndex(x.Land) == n)?.Identifier).ToArray();
                if (last.Length == 0) yield return New(sa, "auto"); else if (!last.Contains(null)) { yield return New(sa, "adjacency", last); pairs.RemoveAll(p => p.D.A.All(last.Contains)); }
            }
            foreach (var p in pairs.Where(p => p.Seen >= 0).OrderBy(p => p.Seen)) yield return p.D;
            // who is asked at an action of the invaders and wants to go on without a choice leaves them as they are
            var state = _l.D.GC.StateController; var rest = pairs.Where(p => p.Seen < 0).OrderBy(p => !p.Now).Select(p => p.D).ToList();
            if (pairs.Any(p => p.Now && p.Seen < 0) && (state.IsInvaderPhase || state.IsSlowPower)) { yield return rest[0]; rest.RemoveAt(0); }
            yield return New(sa, "auto");
            foreach (var d in rest) yield return d;
        }

        /// Which of its neighbours an isolated land keeps for an action: any number of them. First what the game decides by itself, unless something
        /// goes, or could be pushed, where it could not go then.
        IEnumerable<Decision> Near(SetAdjacencyActivation sa, int from, int end)
        {
            string land = sa.Place().Identifier; var all = sa.Allowed().Select(l => l.Identifier).ToList(); var used = new HashSet<string>();
            for (int i = from, seen = 0; i < end && seen < 60; i++)
            {
                if (_l.Done[i]) continue;
                seen++; var u = _r.Use[i];
                if (u != null && Kept(u, out string other, out _) && other == land) break;
                if (u?.ActivationType == nameof(PushPiecesActivation))
                {
                    // from where, how many, what, and then where to
                    var w = u.ActivationInstanceIdentifier.Split('-'); if (w.Length < 6) continue; var to = w[5].Split('/');
                    if (w[1] == land) used.UnionWith(to.Where(all.Contains)); else if (all.Contains(w[1]) && to.Contains(land)) used.Add(w[1]);
                }
                if (u == null) foreach (var m in Recorded(_r.Entries[i])) if (m.From == land && all.Contains(m.To)) used.Add(m.To); else if (m.To == land && all.Contains(m.From)) used.Add(m.From);
            }
            var own = new HashSet<string>(sa.Default().Select(l => l.Identifier)); bool fits = used.IsSubsetOf(own); var auto = New(sa, "auto", extra: "land");
            if (fits) yield return auto;
            // how many are missing that are used, and then how far it is from what one would choose: only those, all, or what the game decides
            int Far(HashSet<string> s) => 100 * used.Count(l => !s.Contains(l)) + new[] { used, own, new HashSet<string>(all) }.Min(o => all.Count(l => o.Contains(l) != s.Contains(l)));
            foreach (var s in Subsets(all).Where(s => !own.SetEquals(s)).OrderBy(s => Far(new HashSet<string>(s)))) yield return New(sa, "adjacency", s, extra: "land");
            if (!fits) yield return auto;
        }

        /// Who pressed a button of the scenario. When there are several players the screen tells whose spirits it was, and it is written down with
        /// what they get for it.
        IEnumerable<Decision> Pressed(ScenarioActivation s, int from, int end)
        {
            if (!Source.IsGameMultiplayer || !s.RequiresInvolvedSpirits && s.SpiritForAction == null) { yield return New(s, "scenario"); yield break; }
            var got = Pending(from, end).OfType<ReceiveBenefitJournalEntry>().FirstOrDefault(e => e.SpiritsReceiveBenefit)?.InvolvedSpirits;
            if (got != null) yield return New(s, "scenario", got.Select(x => x.Identifier));
            string one = s.SpiritForAction?.Identifier;
            foreach (var l in Subsets(_l.D.GC.SpiritControllers.Select(x => x.Identifier).ToList()).OrderBy(l => one != null && !l.Contains(one)).ThenBy(l => l.Count)) yield return New(s, "scenario", l);
        }

        /// Every number of them that can be chosen, from every kind: pieces of the same kind in the same state need not be told apart. Of those
        /// the ones are taken that the record names last, because the others take part in what follows.
        IEnumerable<List<string>> Picks(SelectPiecesActivation s, int min, int max, int from, int end)
        {
            var named = new Dictionary<string, int>(); int at = 0;
            foreach (var l in Named(s.PieceChoices.Select(p => p.Identifier).ToList(), from, end)) { at++; foreach (var p in l) if (!named.ContainsKey(p)) named[p] = at; }
            var kinds = s.PieceChoices.GroupBy(p => p.Descriptor).Select(k => k.Select(p => p.Identifier).OrderByDescending(p => named.TryGetValue(p, out int i) ? i : int.MaxValue).ToList()).ToList();
            IEnumerable<List<string>> Of(int kind, int count)
            {
                if (count == 0) { yield return new List<string>(); yield break; }
                if (kind == kinds.Count) yield break;
                for (int n = Math.Min(count, kinds[kind].Count); n >= 0; n--) foreach (var rest in Of(kind + 1, count - n)) yield return kinds[kind].Take(n).Concat(rest).ToList();
            }
            for (int n = Math.Min(max, s.PieceChoices.Count()); n >= min; n--) foreach (var l in Of(0, n)) yield return l;
        }

        /// What players can say about the kinds that pieces count as: what the screen proposes, only the pieces that can be chosen next in the record, what
        /// the game does by itself, everything or one kind the other way, because the screen has switches for all pieces at once, only the pieces that are
        /// named next, and then every way to set the switches on the screen, those with few changes first.
        IEnumerable<Decision> Kinds(ChoosePieceTypesForPiecesActivation t, int from, int end)
        {
            var pieces = t.Pieces().ToList(); var ids = pieces.Select(p => p.Identifier).ToList(); var no = t.LeftOut() == null ? new List<string>() : Decision.Kinds(t.LeftOut()).ToList();
            var switches = new List<(int Piece, string Kind)>(); var on = new HashSet<int>(); var lands = new List<IslandLocationController>();
            for (int i = 0; i < pieces.Count; i++)
            {
                // presence that counts as a sacred site has one row for each land
                var land = pieces[i].Place(); if (land == null) continue;
                bool another = lands.Contains(land); lands.Add(land); if (another && t.AllowPresenceAsSacredSite) continue;
                foreach (var k in Decision.Kinds(t.PotentialPieceTypes)) { if (!no.Contains(k)) on.Add(switches.Count); switches.Add((i, k)); }
            }
            // Of each land the screen also says whether presence there counts as a sacred site and as nothing more. It has a switch for that when some of
            // what gives the kinds is about sacred sites and some is not. It never forgets what it said of a land, and with other kinds it says it again.
            int rows = switches.Count; bool asks = !t.AllowPresenceAsSacredSite && t.PossiblePieceTypeModifiers != null && t.PossiblePieceTypeModifiers.Any(m => m.Item3);
            if (asks || !t.AllowPresenceAsSacredSite && t.GameController.FindControllersInList(AskType.DoesPieceHaveAdditionalTypes).Any(c => c.DoesTypingPresenceApplyToSacredSites()))
                foreach (var l in lands.GroupBy(l => l)) if (l.Count() > 1 || !asks) switches.Add((-1, l.Key.Identifier));
            Decision Set(IEnumerable<int> set)
            {
                var l = set.ToLookup(i => switches[i].Piece, i => switches[i].Kind); var d = New(t, "types", ids, ids.Select((p, i) => string.Join("/", l[i])));
                if (asks || l[-1].Any()) d.Extra = string.Join("/", l[-1]); return d;
            }
            IEnumerable<IEnumerable<int>> Ways()
            {
                var kinds = switches.Take(rows).Select(s => s.Kind).Distinct().ToList(); var all = Enumerable.Range(0, rows).ToList(); var bases = new List<IEnumerable<int>> { on };
                List<List<int>> Only(List<string> l) => new string[] { null }.Concat(kinds).Select(k => all.Where(i => (k == null || switches[i].Kind == k) && l.Contains(ids[switches[i].Piece])).ToList()).ToList();
                foreach (var l in Offered(ids, from, end).Take(3).ToList()) foreach (var w in Only(l)) { bases.Add(w); yield return w; }
                yield return on.Concat(Enumerable.Range(rows, switches.Count - rows)); yield return new int[0];
                foreach (var k in kinds) { yield return on.Where(i => switches[i].Kind != k); yield return all.Where(i => switches[i].Kind == k); }
                foreach (var l in Named(ids, from, end).Take(3).ToList()) foreach (var w in Only(l)) yield return w;
                for (int more = 1; more <= switches.Count; more++) foreach (var b in bases) foreach (var c in Subsets(switches.Count, more)) { var s = new HashSet<int>(b); s.SymmetricExceptWith(c); yield return s; }
            }
            yield return Set(on); var had = new HashSet<string> { Set(on).ToString() }; int n = 0;
            foreach (var w in Ways()) { var d = Set(w.OrderBy(i => i)); if (!had.Add(d.ToString())) continue; yield return d; if (++n == 3) yield return New(t, "auto"); if (n == 400) yield break; }
            if (n < 3) yield return New(t, "auto");
        }
        /// Any number of these, the fewest first. Of a long list not everything between.
        static IEnumerable<List<string>> Subsets(List<string> all)
        {
            for (int k = 0; k <= all.Count; k++) if (all.Count < 10 || k < 3 || k > all.Count - 3) foreach (var c in Subsets(all.Count, k)) yield return c.Select(i => all[i]).ToList();
        }
        static IEnumerable<int[]> Subsets(int n, int k, int from = 0)
        {
            if (k == 0) { yield return new int[0]; yield break; }
            for (int i = from; i <= n - k; i++) foreach (var rest in Subsets(n, k - 1, i + 1)) yield return new[] { i }.Concat(rest).ToArray();
        }

        /// Every sensible answer to a question whose answer is not written down, the likely ones first.
        IEnumerable<Decision> Unrecorded(Activation a, int end, int from = -1)
        {
            int f0 = from < 0 ? _l.From : from; end = Math.Min(end, f0 + 600);
            switch (a)
            {
                case ContinueActivation _: yield return New(a); yield break;
                case DealDamageActivation d:
                    {
                        int n = 0; bool sum = d.DamageDistribution != null;
                        foreach (var e in Pending(f0, end).OfType<DealDamageJournalEntry>()) { bool any = false; foreach (var r in Dealt(d, e)) { any = true; yield return r; } if (any && (++n == 3 || sum)) break; }
                        if (a.SkipToAutoResolve || n == 0) yield return New(a, "auto");
                        if (n == 0 || sum) yield return New(a, "damage");
                        yield break;
                    }
                case PushPiecesActivation p:
                    {
                        var can = new HashSet<string>(p.PieceChoices.Select(c => c.Identifier)); var to = new HashSet<string>(p.PushDestinationChoices.Select(c => c.Identifier));
                        string here = p.Place()?.Identifier; bool To(string land) => to.Contains(land) || to.Any(t => One(t, land));
                        var ids = new List<string>(); var tos = new List<string>(); int max = p.MaxNumberOfPiecesToPush ?? 99; bool any = false;
                        var blight = Older.BlightMovesUnsaid ? p.PieceChoices.Where(c => c.IsBlight).Select(c => c.Identifier).ToList() : new List<string>(); var gone = new List<string>();
                        if (blight.Count > 0)
                        {   // nothing tells where it was pushed but how much of it lies where later
                            var more = Strayed(to, f0 + 1); gone = to.OrderBy(t => !more[t].Sure).SelectMany(t => Enumerable.Repeat(t, Math.Max(0, more[t].More))).Take(Math.Min(max, blight.Count)).ToList();
                            if (max == 1 && gone.Count > 0 && more[gone[0]].Sure) { yield return Unsaid(New(a, "push", blight.Take(1), gone), true); }
                        }
                        foreach (var e in Pending(f0, end))
                        {
                            bool hit = false;
                            foreach (var m in Moves(e)) if (m.To != null && can.Contains(m.Id) && To(m.To) && !ids.Contains(m.Id) && ids.Count < max && (here == null || m.From == null || One(m.From, here))) { ids.Add(m.Id); tos.Add(m.To); hit = true; }
                            if (hit) { any = true; yield return New(a, "push", ids, tos); }
                            if (ids.Count >= max) break;
                        }
                        // what went from here to where it cannot be pushed was on its way somewhere else, and a rule let the players put it there instead
                        var odd = new List<string>(); bool same = true, now = false;
                        foreach (var e in Pending(f0, end))
                        {
                            foreach (var m in Moves(e)) if (m.To != null && can.Contains(m.Id) && !To(m.To) && !ids.Contains(m.Id) && !odd.Contains(m.Id) && ids.Count + odd.Count < max && (here == null || One(m.From, here))) { odd.Add(m.Id); now |= same; }
                            if (odd.Count > 0) break;
                            same &= !(e is UsePowerJournalEntry || e is StartPowerJournalEntry || e is FinishRuleActionJournalEntry);
                        }
                        var aside = odd.Count == 0 ? new List<Decision>() : to.Select(t => New(a, "push", ids.Concat(odd), tos.Concat(odd.Select(o => t)))).ToList();
                        if (now) foreach (var d in aside) yield return d;
                        if (blight.Count > 0 && ids.Count < max)
                        {
                            Decision Put(IEnumerable<string> lands) { var l = lands.Take(max - ids.Count).ToList(); return Unsaid(New(a, "push", ids.Concat(blight.Take(l.Count)), tos.Concat(l)), false); }
                            if (gone.Count > 0) yield return Put(gone); else if ((p.MinNumberOfPiecesToPush ?? 0) == 0) yield return Unsaid(New(a, "push"), false);
                            foreach (var t in to) yield return Put(new[] { t });
                            if (blight.Count > 1) foreach (var t in to) yield return Put(Enumerable.Repeat(t, blight.Count));
                        }
                        yield return New(a, "push");
                        if (!now) foreach (var d in aside) yield return d;
                        if (!any) yield return New(a, "auto");
                        yield break;
                    }
                case GatherPiecesActivation g:
                    {
                        var can = new HashSet<string>(g.PieceChoices.Select(c => c.Identifier)); string here = g.Place()?.Identifier; int max = g.MaxNumberOfPiecesToGather ?? 99; var ids = new List<string>();
                        foreach (var e in Pending(f0, end)) { foreach (var m in Moves(e)) if (can.Contains(m.Id) && One(m.To, here) && !ids.Contains(m.Id) && ids.Count < max) ids.Add(m.Id); if (ids.Count > 0) break; }
                        yield return New(a, "pieces", ids); if (ids.Count > 0) yield return New(a, "pieces");
                        yield break;
                    }
                case SelectPiecesActivation s:
                    {
                        var all = s.PieceChoices.Select(c => c.Identifier).ToList(); var can = new HashSet<string>(all); int max = s.MaxNumberOfPieces ?? 99, min = s.MinNumberOfPieces ?? 0;
                        // which invaders stay out of a ravage: those that deal no damage in it, or, when this is about whether there is one at all, in none of this card
                        if (s.StayOut(out bool one))
                        {
                            var here = new HashSet<string>(s.PieceChoices.SelectMany(c => c.Places()).Select(l => l.Identifier)); var busy = new HashSet<string>();
                            foreach (var e in Pending(f0, end))
                            {
                                if (e is DealDamageJournalEntry dealt) busy.UnionWith(((IEnumerable<DamageSource>)dealt.DamageSources ?? new DamageSource[0]).Select(x => Mine(x.Identifier)));
                                if (one && e is RavageCompleteJournalEntry over && over.LandRavaged != null && here.Contains(Mine(over.LandRavaged.Identifier))) break;
                            }
                            var idle = all.Where(x => !busy.Contains(x)).Take(max).ToList(); if (idle.Count >= min) { var d = New(a, "pieces", idle); d.Told = true; yield return d; }
                        }
                        var sum = new List<string>(); var sets = new List<List<string>>();
                        for (int i = f0; i < end && sets.Count < 3; i++)
                        {
                            if (_l.Done[i]) continue;
                            if (sum.Count > 0 && (_r.Entries[i] is UsePowerJournalEntry || _r.Entries[i] is StartPowerJournalEntry)) break;
                            if (_r.Use[i] != null) continue;
                            var ids = Moves(_r.Entries[i]).Select(m => m.Id).Where(can.Contains).Distinct().ToList();
                            if (ids.Count == 0) continue;
                            foreach (var x in ids) if (!sum.Contains(x) && sum.Count < max) sum.Add(x);
                            sets.Add(ids.Take(max).ToList());
                        }
                        // the same pieces in the order in which a question names them come first
                        var told = Listed(all, f0, end).Where(x => x.Count >= min && x.Count <= max).Take(5).ToList(); var ways = new HashSet<string>();
                        IEnumerable<Decision> Both(List<string> x)
                        {
                            foreach (var l in told.Where(t => t.Count == x.Count && t.All(x.Contains)).Concat(new[] { x })) if (ways.Add(string.Join("/", l))) yield return New(a, "pieces", l);
                        }
                        if (sum.Count > 0) foreach (var d in Both(sum)) yield return d;
                        foreach (var x in sets) foreach (var d in Both(x)) yield return d;
                        var named = Named(all, f0, end).Take(3).ToList();
                        foreach (var x in named) foreach (var d in Both(x.Take(max).ToList())) yield return d;
                        foreach (var x in told) foreach (var d in Both(x)) yield return d;
                        if (min == 0) yield return New(a, "pieces");
                        if (all.Count <= max) yield return New(a, "pieces", all);
                        // or those that take no part in what follows, because they were chosen to be left out of it
                        foreach (var x in named) { var rest = all.Except(x).ToList(); if (rest.Count >= Math.Max(min, 1)) yield return New(a, "pieces", rest.Take(max)); }
                        yield return New(a, "auto");
                        foreach (var x in Picks(s, min, max, f0, end).Take(40)) foreach (var d in Both(x)) yield return d;
                        yield break;
                    }
                case MovePresenceActivation mp:
                    {
                        int n = 0;
                        foreach (var e in Pending(f0, end)) foreach (var m in Moves(e)) { var d = Move(mp, m); if (d != null && n++ < 4) yield return d; }
                        if (mp.IsOptional || !mp.PresenceChoices.Any() || !mp.DestinationChoices.Any()) yield return New(a, "move");     // another player may have taken back what could be moved
                        yield break;
                    }
                case ChooseElementsActivation c:
                    {
                        int n = 0;
                        foreach (var e in Pending(f0, end))
                        {
                            var l = e is GainElementsJournalEntry ge && ge.Spirit.Identifier == c.For().Spirit.Identifier && !c.Loses() ? ge.Elements
                                : e is LoseElementsJournalEntry le && c.Loses() ? le.Elements : null;
                            if (l != null && Fits(c, l)) { yield return New(a, "elements", l.Select(x => x.ToString())); if (++n == 2) break; }
                        }
                        // it need not be to gain them: a scenario has them laid on the island
                        if (c.NumberOfElementsToChoose == 1) foreach (var x in c.AllowedElements) yield return New(a, "elements", new[] { x.ToString() });
                        yield return New(a, "elements");
                        yield break;
                    }
                case ChooseNumberActivation cn:
                    var values = cn.Numbers() ?? Enumerable.Range(cn.Minimum ?? 0, (cn.Maximum ?? 3) - (cn.Minimum ?? 0) + 1).ToList();
                    foreach (int v in values.OrderByDescending(v => v == cn.Proposed()).ThenByDescending(v => v)) yield return New(a, "number", new[] { v.ToString() });
                    yield break;
                case ChoosePieceTypesForPiecesActivation t: foreach (var d in Kinds(t, f0, end)) yield return d; yield break;
                case SetAdjacencyActivation sa:
                    foreach (var d in sa.Place() == null ? Join(sa, f0 + 1) : Near(sa, f0 + 1, end)) yield return d;
                    yield break;
                case AddNewBoardActivation b:
                    {
                        // the entry does not tell where it was put, but the island at the end does
                        var there = new HashSet<string>((Source.BoardLayout ?? new KeyValuePair<string, string>[0]).SelectMany(p => new[] { p.Key + " " + p.Value, p.Value + " " + p.Key }));
                        foreach (var p in b.GetAllLegalPairs().OrderByDescending(p => there.Contains(p.Key + " " + p.Value))) yield return New(a, "board", new[] { p.Key }, new[] { p.Value });
                        yield break;
                    }
                case ScenarioActivation s: foreach (var d in Pressed(s, f0, end)) yield return d; yield break;
            }
            if (a.GetType().GetMethod("GetChoices") == null)
            {
                var one = New(a);
                one.About = (a as PlayPowerCardActivation)?.PowerCardToPlay.PowerCard.Identifier ?? (a as UnplayPowerCardActivation)?.PowerCardToUnplay.PowerCard.Identifier;
                yield return one; yield break;
            }
            var ch = ((System.Collections.IEnumerable)a.GetType().GetMethod("GetChoices").Invoke(a, null)).Cast<BaseController>().ToList();
            string text = ""; int cnt = 0;
            for (int i = f0; i < end && cnt < 25; i++) if (!_l.Done[i]) { cnt++; text += " " + _r.Entries[i].DisplayText + " " + _r.Sig[i] + " " + _r.Entries[i].Source?.Identifier + " " + _r.Use[i]?.ActivationInstanceIdentifier; }
            int Where(BaseController c) { int p = text.IndexOf(c.Identifier, StringComparison.Ordinal), q = text.IndexOf("<b>" + c.Title + "</b>", StringComparison.Ordinal); return Math.Min(p < 0 ? 99999 : p, q < 0 ? 99999 : q); }
            if (a.SkipToAutoResolve) yield return New(a, "index");
            foreach (var x in ch.Select((c, i) => (c, i, w: Where(c))).OrderBy(x => x.w).Take(6)) yield return New(a, "index", new[] { x.c.Identifier }, new[] { x.i.ToString() });
            if (!a.SkipToAutoResolve && a.IsOptional) yield return New(a, "index");
        }
    }
}
