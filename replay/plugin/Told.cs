using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine.Controller;

namespace SpiritIslandReplay
{
    /// What was done in the recorded game where only the rules on the screen ask the players. It can be seen in that game before its next answer: in what
    /// is there and not here, and the other way round.
    public sealed class Told
    {
        private readonly Dictionary<string, int> _more;                                 // "place key word": how many more of it there are here than there
        private readonly IEnumerable<Rebuilder.Step> _next;                             // the answers that come next in this phase

        public Told(string here, string there, IEnumerable<Rebuilder.Step> next) { _more = Look.Counts(here, there); _next = next; }

        /// null: nothing tells.
        public Decision Answer(Activation question)
        {
            string key = question.ActivationString; var d = new Decision { Type = question.GetType().Name, Key = key }; if (Unseen.IsMatch(key)) return null;
            bool stays = Stays.IsMatch(key);
            switch (question)
            {
                case GatherPiecesActivation g: return Some(d, g.PieceChoices, g.MinNumberOfPiecesToGather, g.MaxNumberOfPiecesToGather);
                case SelectPiecesActivation s: return stays ? null : Some(d, s.PieceChoices, s.MinNumberOfPieces, s.MaxNumberOfPieces);
                case PushPiecesActivation p: return Pushed(d, p);
            }
            if (question.GetType().GetMethod("GetChoices") == null) return null;
            var all = Decision.Choices(question); int which;
            if (question is SelectPieceActivation one) { var gone = Gone(one.PieceChoices); which = gone.Count == 0 ? -1 : all.FindIndex(c => gone.Any(p => p.Identifier == c) != stays); }
            else which = question is SelectEffectActivation ? Meant(all) : Named(all, question.GameController);
            if (which < 0) return null;
            d.Kind = "index"; d.A = new[] { all[which] }; d.B = new[] { which.ToString() }; return d;
        }

        // pieces are selected for something that shows nowhere on the island, or not at once
        private static readonly Regex Unseen = new Regex("-(GainTime|PieceThatDealsDamage|EnforceIsolate|SeparateCombinedLands|RemovePieceFromRavageAction|RemovePieceFromMatchingInvaderCard)-");
        // the selected piece is the one to which nothing happens
        private static readonly Regex Stays = new Regex("-(KeepPiece|PreventDestroy)-");

        /// The pieces of these that do not lie there as they lie here: moved, changed or gone.
        private List<PieceController> Gone(IEnumerable<PieceController> from)
        {
            var left = new Dictionary<string, int>(); var gone = new List<PieceController>();
            foreach (var p in from)
            {
                string fact = Fact(p, p.Place()?.Identifier); if (!left.TryGetValue(fact, out int n)) _more.TryGetValue(fact, out n);
                if (n > 0) gone.Add(p); left[fact] = n - 1;
            }
            return gone;
        }

        /// How the state of a game with this piece in that land names it.
        private static string Fact(PieceController p, string land)
        {
            string at = p.Place()?.Identifier, what = p.Piece.Descriptor.Split(' ').Last();
            return land + " Pieces " + (string.IsNullOrEmpty(at) ? what : what.Replace(at, land));
        }

        private Decision Some(Decision d, IEnumerable<PieceController> from, int? min, int? max)
        {
            var gone = Gone(from).Take(max ?? int.MaxValue).Select(p => p.Identifier).ToArray(); if (gone.Length == 0 || gone.Length < (min ?? 0)) return null;
            d.Kind = "pieces"; d.A = gone; return d;
        }

        private Decision Pushed(Decision d, PushPiecesActivation push)
        {
            var ids = new List<string>(); var lands = new List<string>(); var put = new Dictionary<string, int>();
            foreach (var p in Gone(push.PieceChoices).Take(push.MaxNumberOfPiecesToPush ?? int.MaxValue))
                foreach (string land in push.PushDestinationChoices.Select(l => l.Identifier))
                {
                    string fact = Fact(p, land); _more.TryGetValue(fact, out int n); put.TryGetValue(fact, out int k); if (n + k >= 0) continue;
                    put[fact] = k + 1; ids.Add(p.Identifier); lands.Add(land); break;
                }
            if (ids.Count == 0 || ids.Count < (push.MinNumberOfPiecesToPush ?? 0)) return null;
            d.Kind = "push"; d.A = ids.ToArray(); d.B = lands.ToArray(); return d;
        }

        /// The choice that is named there more often than here, else the one where most is different (lands are ravaged one after the other), else the one
        /// that comes first in what the players were asked next: a land, or a piece in it.
        private int Named(List<string> all, GameController gc)
        {
            // a board is meant when something is in one of its lands
            bool Has(string text, string choice) => Word.Matches(text).Cast<Match>().Any(m => m.Value == choice || m.Groups[1].Value == choice);
            int Count(string choice, int side) => _more.Count(f => Math.Sign(f.Value) == side && Has(f.Key, choice));
            var here = all.Select(c => Count(c, 1)).ToList(); var there = all.Select(c => Count(c, -1)).ToList();
            int which = Most(all.Select((c, i) => there[i] - here[i])); if (which < 0) which = Most(all.Select((c, i) => there[i] + here[i])); if (which >= 0) return which;
            var lies = Rebuilder.Step.All(gc).Where(p => p.Place() != null).GroupBy(p => p.Identifier).ToDictionary(g => g.Key, g => g.First().Place().Identifier);
            foreach (var step in _next)
            {
                string text = step.D + " " + string.Join(" ", (step.Seen ?? new string[0]).Concat(step.D.A.Where(lies.ContainsKey).Select(id => lies[id])));
                var named = all.Where(c => Has(text, c)).ToList(); if (named.Count == 1) return all.IndexOf(named[0]);
            }
            return -1;
        }
        private static readonly Regex Word = new Regex(@"(?<!\w)(?:(?:Jungle|Mountain|Sands|Wetland|Ocean)([A-H])\d*(?!\w)|\w+(?![\w:]))");

        /// An effect is called what it does: the one with the most words of what is only there.
        private int Meant(List<string> all)
        {
            var said = all.Select(c => string.Concat(c.Where(char.IsLetter)).ToLowerInvariant()).ToList();
            var words = _more.Where(f => f.Value < 0).SelectMany(f => Regex.Matches(f.Key, "[A-Za-z]{3,}").Cast<Match>()).Select(m => m.Value.ToLowerInvariant()).Distinct().Where(w => !said.All(s => s.Contains(w))).ToList();
            return Most(said.Select(s => words.Count(s.Contains)));
        }

        private static int Most(IEnumerable<int> counts) { var l = counts.ToList(); int most = l.DefaultIfEmpty(0).Max(); return most > 0 ? l.IndexOf(most) : -1; }
    }
}
