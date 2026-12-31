using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// The recorded journal of a finished game as text that can be compared. Every field of every kind of entry is
    /// compared the same way, so nothing here depends on which cards or spirits were in the game.
    public sealed class Record
    {
        public readonly JournalEntry[] Entries;
        public readonly string[] Sig;
        public readonly bool[] IsPhase, IsStart;
        public readonly UseActivationJournalEntry[] Use;
        /// The lands that are joined by 'Open the Ways' when the game is over, as the game keeps them: {number/number|True}, also each with itself.
        public readonly string Joined;
        /// The version that recorded the game did not write down when a game was opened again (3.4.1 is the first that does). After that the same cards
        /// and pieces may stand in another order, so nothing here may depend on their order then.
        public readonly bool Silent;

        public Record(Game g)
        {
            Entries = g.Journal.JournalEntries.ToArray();
            Silent = !Entries.Any(IsOpening);
            WasAnew = new bool[Entries.Length]; Sig = new string[Entries.Length];
            for (int i = 0; i < Sig.Length; i++) { Anew = false; Sig[i] = Signature(Entries[i]); WasAnew[i] = Anew; }
            IsPhase = Entries.Select(e => e is ChangeStateJournalEntry).ToArray();
            Use = Entries.Select(e => e as UseActivationJournalEntry).ToArray();
            Joined = g.Spirits.FirstOrDefault(s => s.Identifier == "FinderOfPathsUnseen")?.GetPropertyString("TemporaryAdjacencyKey") ?? "";
            IsStart = Entries.Select(IsOpening).ToArray();
            foreach (var l in g.Island.IslandBoards.SelectMany(b => b.Lands)) Blight[l.Identifier] = l.Pieces.Count(p => p is BlightPiece);
            Begin = Entries.Select((e, i) => e is FinishRuleActionJournalEntry f && f.StartRuleActionIndex is int b && b >= 0 && b < i && Entries[b] is RuleActionJournalEntry ? b : -1).ToArray();
        }
        /// How many pieces of blight lie in a land when the game is over.
        public readonly Dictionary<string, int> Blight = new Dictionary<string, int>();
        /// For the entry that ends an action: where the action began, or -1.
        public readonly int[] Begin;
        /// What did it, as it is compared.
        public string From(JournalEntry e, Dictionary<string, string> names = null) => Text(e.Source, Silent, names);

        public static bool IsOpening(JournalEntry e) => e is UseActivationJournalEntry u && u.ActivationType == nameof(StartOfGameActivation);

        /// One thing an entry tells. The game keeps its getters working for entries of older versions (a new getter falls back to
        /// the old field), so the public getters are read instead of the fields, without the ones marked as obsolete.
        sealed class Item { public string Name; public Func<object, object> Get; }
        static readonly Dictionary<Type, Item[]> _of = new Dictionary<Type, Item[]>();
        static readonly HashSet<string> Skip = new HashSet<string> { "JournalIndex", "RuleActionJournalIndex", "HasCompleted", "StateIndex", "TriggeringRuleActionIndex", "StartRuleActionIndex", "RuleActionIndex",   // positions in the journal
            "SacredSitesAffectedBefore", "SacredSitesAffectedAfter", "AffectedSacredSiteLocationsBefore", "AffectedSacredSiteLocationsAfter" };                                      // follow from the board anyway
        static Item[] ItemsOf(Type t)
        {
            if (_of.TryGetValue(t, out var r)) return r;
            var l = new List<Item>();
            const BindingFlags own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
            var shown = new HashSet<string>(typeof(JournalEntry).GetProperties().Select(p => p.Name).Except(new[] { "Source", "TurnIndex", "State", "IsUndoRelated" }));
            bool Ok(MemberInfo m) => !Skip.Contains(m.Name) && !shown.Contains(m.Name) && !Attribute.IsDefined(m, typeof(ObsoleteAttribute)) && l.All(x => x.Name != m.Name);
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                foreach (var p in x.GetProperties(own)) if (p.CanRead && p.GetIndexParameters().Length == 0 && Ok(p)) l.Add(new Item { Name = p.Name, Get = o => p.GetValue(o) });
                foreach (var f in x.GetFields(own)) if (Ok(f)) l.Add(new Item { Name = f.Name, Get = f.GetValue });
                foreach (var m in x.GetMethods(own)) if (m.Name.StartsWith("Get") && m.Name.Length > 3 && !m.IsSpecialName && !m.ContainsGenericParameters && m.GetParameters().Length == 0 && m.ReturnType != typeof(void) && m.GetBaseDefinition().DeclaringType != typeof(object) && Ok(m)) l.Add(new Item { Name = m.Name, Get = o => m.Invoke(o, null) });
            }
            return _of[t] = l.ToArray();
        }
        static object Read(Item i, object o) { try { return i.Get(o); } catch (TargetInvocationException) { return null; } }

        /// names: the pieces that have changed places, see Near.
        List<(string Name, string Value)> Tell(JournalEntry e, Dictionary<string, string> names = null)
        {
            var l = new List<(string, string)>();
            var t = e.GetType();
            if (Silent && e is UseActivationJournalEntry u)
            {   // the choices may have come in another order, what was chosen is the same
                l.Add(("ActivationType", u.ActivationType));
                if (u.SelectionIndex is int n && u.ChoiceIdentifiers != null && n >= 0 && n < u.ChoiceIdentifiers.Length) l.Add(("Choice", Rename(u.ChoiceIdentifiers[n], names)));
            }
            foreach (var i in ItemsOf(t))
            {
                if (Silent && e is UseActivationJournalEntry && (i.Name == "ActivationType" || i.Name == "SelectionIndex")) continue;
                object o = Read(i, e); string v = Silent && o is string of && i.Name == nameof(UseActivationJournalEntry.ActivationInstanceIdentifier) ? Name(of, names) : Text(o, Silent, names);
                if (Silent && e is UseActivationJournalEntry) v = Decision.Uncounted(v);
                // who offered to play a card or to take it back: when the game is opened again another part of the rules offers it anew
                if (Silent && v == "PlayPayPower" && i.Name.EndsWith("Source")) { v = "SpiritPhase"; Anew = true; }
                if (v != "") l.Add((i.Name, v));
            }
            return l;
        }

        /// Set by Signature for a record that keeps silent about openings: the card was offered anew after the last play of it, as an opening does.
        public bool Anew;
        public readonly bool[] WasAnew;

        /// What is compared of the name of a question: of one that lists cards or pieces only which, and not in which order, when they may stand in another one.
        public string Name(string of, Dictionary<string, string> names = null) => Silent ? Decision.Words(Decision.Uncounted(Decision.Norm(of)), names) : Decision.Norm(of);

        public string Signature(JournalEntry e, Dictionary<string, string> names = null) => e.GetType().Name + string.Concat(Tell(e, names).Select(x => " " + x.Name + "=" + x.Value));

        static readonly System.Text.RegularExpressions.Regex Numbered = new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z0-9_/])(?!(?:Jungle|Mountain|Sands|Wetland|Ocean|Coastal)[A-H]?\d)([A-Za-z][A-Za-z']*?)(\d+)(?=TokenLocation|[^A-Za-z0-9_]|$)", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// Which of several equal pieces was taken may differ (the fourth or the ninth beast of the same land). From then on
        /// the names of the two are swapped: names[mine] = recorded.
        public static string Rename(string s, Dictionary<string, string> names) => names == null || names.Count == 0 || s == null ? s : Numbered.Replace(s, m => names.TryGetValue(m.Value, out var n) ? n : m.Value);

        /// When a game was opened again and the record keeps silent about that, it takes another one of equal pieces: they lie in another order then.
        /// Whether it is the same event but for that. Gives the pieces to swap; all the rest has to be the same.
        public bool Near(int i, JournalEntry e, Dictionary<string, string> names, Func<HashSet<string>> pieces, Func<string, string, bool> alike, out List<(string Mine, string Theirs)> swap)
        {
            swap = null; Fewer = false;
            if (!Silent || Entries[i].GetType() != e.GetType() || e is ChangeStateJournalEntry) return false;
            var a = Tell(Entries[i]); var b = Tell(e, names);
            if (a.Count != b.Count) return false;
            for (int k = 0; k < a.Count; k++)
            {
                if (a[k].Name != b[k].Name) return false;
                if (b[k].Value == a[k].Value) continue;
                Rest(b[k].Value, a[k].Value, out var y, out var x);
                // an opening leaves out the effects that are of no use any more: there are fewer to choose from after it
                if (x.Count == 0 && y.Count > 0 && e is UseActivationJournalEntry on && on.ActivationType == nameof(SelectEffectActivation) && (a[k].Name == nameof(on.ActivationInstanceIdentifier) || a[k].Name == nameof(on.ChoiceIdentifiers))) { Fewer = true; continue; }
                if (!Paired(y, x, pieces, alike, ref swap)) return false;
            }
            return true;
        }

        /// What two lists do not have in common.
        static void Rest(string mine, string recorded, out List<string> y, out List<string> x)
        {
            x = recorded.Trim('[', ']', '{', '}').Split(',').ToList(); y = mine.Trim('[', ']', '{', '}').Split(',').ToList();
            foreach (var same in x.ToList()) if (y.Remove(same)) x.Remove(same);
        }

        /// Whether these are the same but for equal pieces, and which of them stand for each other. Equal are pieces of one kind that lie in one
        /// place in one condition (alike): another land's piece is another piece, whatever its kind.
        static bool Paired(List<string> mine, List<string> recorded, Func<HashSet<string>> pieces, Func<string, string, bool> alike, ref List<(string Mine, string Theirs)> swap)
        {
            if (recorded.Count != mine.Count) return false;
            foreach (var t in mine)
            {
                string mask = Numbered.Replace(t, "$1#"); int at = recorded.FindIndex(q => Numbered.Replace(q, "$1#") == mask);
                if (at < 0) return false;
                var m1 = Numbered.Matches(t); var m2 = Numbered.Matches(recorded[at]); recorded.RemoveAt(at);
                for (int j = 0; j < m1.Count; j++)
                    if (m1[j].Value != m2[j].Value)
                    {
                        if (!(pieces().Contains(m1[j].Value) && Was(m2[j], pieces()) && alike(m1[j].Value, m2[j].Value))) return false;
                        if (swap == null) swap = new List<(string, string)>(); if (!swap.Contains((m1[j].Value, m2[j].Value))) swap.Add((m1[j].Value, m2[j].Value));
                    }
            }
            return true;
        }
        /// The piece is there, or it was: they are counted. Which of two equal ones was taken away need not have been written down.
        static bool Was(System.Text.RegularExpressions.Match m, HashSet<string> pieces)
        {
            if (pieces.Contains(m.Value)) return true;
            string kind = m.Groups[1].Value; int n = int.Parse(m.Groups[2].Value);
            return pieces.Any(p => p.Length > kind.Length && p.StartsWith(kind, StringComparison.Ordinal) && int.TryParse(p.Substring(kind.Length), out int other) && other > n);
        }

        /// The pieces to swap so that the name of a question is the recorded one, or null when it is another question.
        public static List<(string Mine, string Theirs)> Swaps(string mine, string recorded, Func<HashSet<string>> pieces, Func<string, string, bool> alike)
        {
            Rest(mine, recorded, out var y, out var x); List<(string, string)> swap = null;
            return Paired(y, x, pieces, alike, ref swap) ? swap : null;
        }

        /// Set by Near: there were fewer effects to choose from in the recorded game, so it had been opened again since they began.
        public bool Fewer;

        /// An answer to the question about 'Open the Ways'. The other ones of its type are about isolated lands.
        public static bool IsWays(UseActivationJournalEntry u) => u?.ActivationType == nameof(SetAdjacencyActivation) && u.ActivationInstanceIdentifier.StartsWith("SetAdjacency-FinderOfPathsUnseen-");

        static readonly Dictionary<Type, PropertyInfo[]> _items = new Dictionary<Type, PropertyInfo[]>();
        static string Text(object v, bool sort = false, Dictionary<string, string> names = null)
        {
            switch (v)
            {
                case null: return "";
                case string s: return Rename(Decision.Norm(s), names);
                case State st: return st.StateType.ToString();
                case BaseModel m: return Rename(m.Identifier, names);
                case bool b: return b ? "1" : "";
                case IDictionary d: { var l = new List<string>(); foreach (DictionaryEntry k in d) { string x = Text(k.Value, false, names); if (x != "0" && x != "") l.Add(Text(k.Key, false, names) + ":" + x); } l.Sort(StringComparer.Ordinal); return l.Count == 0 ? "" : "{" + string.Join(",", l) + "}"; }
                case IEnumerable q: { var l = new List<string>(); foreach (var x in q) l.Add(Text(x, false, names)); if (sort) l.Sort(StringComparer.Ordinal); return l.Count == 0 ? "" : "[" + string.Join(",", l) + "]"; }
            }
            var t = v.GetType();
            if (t.IsPrimitive || t.IsEnum) return v.ToString();
            if (t.FullName.StartsWith("System.Tuple`"))
            {
                if (!_items.TryGetValue(t, out var p)) _items[t] = p = t.GetProperties().Where(x => x.Name.StartsWith("Item") && x.GetIndexParameters().Length == 0).ToArray();
                return "(" + string.Join(">", p.Select(x => Text(x.GetValue(v), false, names))) + ")";
            }
            return t.Name;
        }
    }
}
