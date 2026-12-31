using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// What a game looks like: where every piece and card is, damage, energy, elements, fear, the order of the decks, how the boards lie...
    public static class Look
    {
        // which growth options were used this turn: nothing to see, and not every version writes it down in the same way
        static readonly Regex Hidden = new Regex(@" Growth=.*? (?=SpecialRuleLocation=)", RegexOptions.Compiled);
        static readonly Regex Words = new Regex(@"[^\s,\[\]]+", RegexOptions.Compiled);

        public static string Of(Game g) => Boards(g) + Hidden.Replace(g.ToStateString(), " ");

        /// Which sides of the boards touch. A board that a power adds can be put in several places, and the state does not tell where it is.
        static string Boards(Game g) => g.BoardLayout == null ? "" : string.Concat(g.BoardLayout.Select(p => string.CompareOrdinal(p.Key, p.Value) < 0 ? p.Key + "-" + p.Value : p.Value + "-" + p.Key).OrderBy(x => x, StringComparer.Ordinal).Select(x => "Board=" + x + " "));

        /// What only one of the two has, each with the place it is in.
        public static List<string> Differences(string a, string b)
        {
            if (a == b) return new List<string>();
            var l = Counts(a, b).Select(c => (c.Value > 0 ? "+" : "-") + c.Key).ToList();
            if (l.Count == 0) l.Add("order");
            return l;
        }

        /// "place key word": how many more of it the first one has than the second.
        public static Dictionary<string, int> Counts(string a, string b)
        {
            var count = new Dictionary<string, int>(); if (a == b) return count;
            void Add(string look, int by)
            {
                string place = "", key = "";
                foreach (Match m in Words.Matches(look))
                {
                    string w = m.Value; int i = w.IndexOf('=');
                    if (i > 0)
                    {
                        key = w.Substring(0, i); w = w.Substring(i + 1);
                        if (key == "Identifier") { place = w; continue; }
                        if (key == "Effects") place = "";       // here the island ends
                        if (w == "") continue;
                    }
                    string fact = place + " " + key + " " + w;
                    count.TryGetValue(fact, out int n); count[fact] = n + by;
                }
            }
            Add(a, 1); Add(b, -1);
            return count.Where(c => c.Value != 0).ToDictionary(c => c.Key, c => c.Value);
        }
    }
}
