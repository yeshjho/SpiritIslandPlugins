// The conditions of a query: 원소:불, -속도:느림, 비용:2이하, type:major. What is left of the query are its words.
// And the list under the search bar. It offers what the things in the tab have, one by one, and nothing that would leave no result.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpiritIslandCardSearch
{
    internal sealed class Value
    {
        public readonly string Id, Korean, English; public readonly string[] Others;
        public int Row;                        // of the list: values of one kind stand together
        public string Name(bool korean) => korean ? Korean : English;
        public IEnumerable<string> Names => new[] { Korean, English }.Concat(Others);
        public Value(string id, string korean, string english, params string[] others) { Id = id; Korean = korean; English = english; Others = others; }
    }

    /// <summary>What can be asked for. Number: an amount; it may have values besides (사거리:없음).</summary>
    internal sealed class Condition
    {
        public string Id, Korean, English; public string[] Others = new string[0];
        public bool Number; public Value[] Values = new Value[0];
        public string Name(bool korean) => korean ? Korean : English;
        public IEnumerable<string> Names => new[] { Korean, English }.Concat(Others);

        // ---- names

        public const int Misses = 9;
        public static string Plain(string text) => new string(text.Where(c => c != ' ' && c != '&' && c != '\'' && c != '-').ToArray()).ToLowerInvariant();
        private static string Letters(string text) => string.Concat(text.Select(Hangul.Letters).ToArray());
        private static string Initials(string text) => new string(text.Select(c => Hangul.IsSyllable(c) ? Hangul.Initial(c) : c).ToArray());

        /// <summary>How a name fits what was typed: 0 it is the same, 1 it begins so (부 is on its way to 불), 2 one of its words does, 3 its initials do (ㅉㄱㄸ).
        /// The keys may have been meant for the other layout.</summary>
        public static int Fit(IEnumerable<string> names, string typed, out string fits)
        {
            int best = Misses; fits = null;
            foreach (var reading in new[] { typed, Hangul.Other(typed) })
            {
                if (reading == null) continue;
                string plain = Plain(reading), letters = Letters(plain); bool initials = letters != "" && letters.All(Hangul.IsConsonant);
                foreach (var name in names)
                {
                    var own = Plain(name);
                    int fit = own == plain ? 0 : Letters(own).StartsWith(letters, StringComparison.Ordinal) ? 1 :
                        Enumerable.Range(1, name.Length - 1).Any(i => name[i - 1] == ' ' && Letters(Plain(name.Substring(i))).StartsWith(letters, StringComparison.Ordinal)) ? 2 :
                        initials && Initials(own).StartsWith(letters, StringComparison.Ordinal) ? 3 : Misses;
                    if (fit < best) { best = fit; fits = name; }
                }
            }
            return best;
        }

        public bool Called(string name) => Fit(Names, name, out var fits) == 0 || fits != null && Initials(Plain(fits)) == Letters(Plain(name));

        /// <summary>The values that fit best.</summary>
        public Value[] Fitting(string typed)
        {
            if (Plain(typed) == "" || Values.Length == 0) return new Value[0];
            var fits = Values.Select(v => Fit(v.Names, typed, out _)).ToArray(); int best = fits.Min();
            return best == Misses ? new Value[0] : Values.Where((v, i) => fits[i] == best).ToArray();
        }

        // ---- the conditions of the three tabs, and of a deck in a game

        private static Value[] Rows(params Value[][] rows) { for (int i = 0; i < rows.Length; i++) foreach (var v in rows[i]) v.Row = i; return rows.SelectMany(r => r).ToArray(); }

        private static readonly Condition Element = new Condition { Id = "element", Korean = "원소", English = "element", Values = new[] {
            new Value("Sun", "태양", "sun", "해"), new Value("Moon", "달", "moon"), new Value("Fire", "불", "fire"), new Value("Air", "공기", "air", "바람"),
            new Value("Water", "물", "water"), new Value("Earth", "땅", "earth", "대지"), new Value("Plant", "식물", "plant", "풀"), new Value("Animal", "동물", "animal"), new Value("None", "없음", "none") } };
        private static readonly Condition Speed = new Condition { Id = "speed", Korean = "속도", English = "speed", Values = new[] { new Value("Fast", "빠름", "fast", "빠른"), new Value("Slow", "느림", "slow", "느린") } };
        private static readonly Condition Cost = new Condition { Id = "cost", Korean = "비용", English = "cost", Others = new[] { "에너지", "energy" }, Number = true };
        private static readonly Condition Deck = new Condition { Id = "type", Korean = "종류", English = "type", Values = new[] { new Value("Minor", "보조", "minor", "보조 능력"), new Value("Major", "주요", "major", "주요 능력"),
            new Value("Unique", "고유", "unique", "고유 능력"), new Value("Innate", "내재", "innate", "내재 능력") } };
        private static readonly Condition Range = new Condition { Id = "range", Korean = "사거리", English = "range", Number = true, Values = Rows(new[] { new Value("None", "없음", "none") },
            // where it is measured from
            new[] { new Value("SacredSite", "성소", "sacred site"), new Value("Mountain", "산지", "mountain"), new Value("Jungle", "정글", "jungle"), new Value("Sands", "사막", "sands"), new Value("Wetland", "습지", "wetland") }) };
        private static readonly Condition Target = new Condition { Id = "target", Korean = "대상", English = "target", Values = Rows(
            new[] { new Value("Spirit", "정령", "spirit"), new Value("AnySpirit", "아무 정령", "any spirit"), new Value("AnotherSpirit", "다른 정령", "another spirit"), new Value("Self", "자신", "yourself", "self") },
            new[] { new Value("Land", "대지", "land"), new Value("AnyLand", "아무 대지", "any land"), new Value("TwoLands", "대지 두 곳", "two lands", "두 대지"), new Value("Coastal", "해안", "coastal"), new Value("Inland", "내륙", "inland") },
            new[] { new Value("Mountain", "산지", "mountain"), new Value("Jungle", "정글", "jungle"), new Value("Sands", "사막", "sands"), new Value("Wetland", "습지", "wetland"), new Value("NoWetland", "습지 아님", "not wetland", "습지 없음", "no wetland") },
            new[] { new Value("Invaders", "침략자", "invaders"), new Value("NoInvaders", "침략자 없음", "no invaders"), new Value("Town", "마을", "town"), new Value("City", "도시", "city"), new Value("Dahan", "다한", "dahan"), new Value("TwoDahan", "다한 둘", "two dahan", "다한 2"),
                new Value("Blight", "오염", "blight"), new Value("NoBlight", "오염 없음", "no blight") },
            new[] { new Value("Beast", "맹수", "beasts"), new Value("TwoBeast", "맹수 둘", "two beasts", "맹수 2"), new Value("Disease", "역병", "disease"), new Value("Strife", "내분", "strife"), new Value("Incarna", "화신", "incarna"), new Value("Quake", "지진", "quake"),
                new Value("Deeps", "심해", "deeps"), new Value("EndlessDark", "끝없는 어둠", "endless dark"), new Value("None", "없음", "none") }) };
        private static readonly Condition Expansion = new Condition { Id = "expansion", Korean = "확장", English = "expansion", Others = new[] { "확장팩", "set" }, Values = new[] {
            new Value("CoreGame", "기본 게임", "core game", "core", "본판"), new Value("BranchAndClaw", "가지와 발톱", "branch claw", "branch and claw", "bnc"), new Value("JaggedEarth", "찢긴 땅", "jagged earth", "je"),
            new Value("Horizons", "지평선", "horizons"), new Value("NatureIncarnate", "자연의 화신", "nature incarnate", "ni"), new Value("PromoPack1", "프로모 팩 1", "promo pack 1", "프로모1", "promo1"), new Value("PromoPack2", "프로모 팩 2", "promo pack 2", "프로모2", "promo2") } };
        /// <summary>Whose unique card or innate power it is. The names are filled in by the Index.</summary>
        public static readonly Condition Spirit = new Condition { Id = "spirit", Korean = "정령", English = "spirit" };
        private static readonly Condition Kind = new Condition { Id = "type", Korean = "종류", English = "type", Values = new[] {
            new Value("Fear", "공포", "fear", "공포 카드"), new Value("Event", "이벤트", "event", "이벤트 카드"), new Value("Blight", "오염", "blight", "오염 카드"), new Value("Invader", "침략자", "invader", "침략자 카드"), new Value("TerrorLevel", "공포 단계", "terror level") } };
        private static readonly Condition Complexity = new Condition { Id = "complexity", Korean = "복잡도", English = "complexity", Values = new[] {
            new Value("Low", "낮음", "low"), new Value("Moderate", "보통", "moderate"), new Value("High", "높음", "high"), new Value("VeryHigh", "매우 높음", "very high") } };
        private static readonly Condition Who = new Condition { Id = "type", Korean = "종류", English = "type", Values = new[] { new Value("Spirit", "정령", "spirit"), new Value("Aspect", "양상", "aspect") } };

        public static readonly Condition[] OfPowers = { Element, Speed, Cost, Deck, Range, Target, Expansion, Spirit }, OfDecks = (Condition[])OfPowers.Clone(), OfOthers = { Kind, Expansion }, OfSpirits = { Complexity, Who, Expansion };
    }

    /// <summary>What is in a tab or a pile. Known: and what is not there just now, because its expansion is hidden or it is in another pile.
    /// What one of those has was typed right, and nothing that is only like it is found instead.</summary>
    internal sealed class Stock : List<Entry>
    {
        public readonly List<Entry> Known;
        public Stock(IEnumerable<Entry> here, IEnumerable<Entry> known) : base(here) { var own = new HashSet<Entry>(this); Known = this.Concat(known.Where(e => !own.Contains(e))).ToList(); }
    }

    internal sealed class Query
    {
        private sealed class Asked { public Condition Condition; public bool Not; public List<Func<Entry, bool>> Any = new List<Func<Entry, bool>>(); public List<string> Values = new List<string>(); }

        public readonly string Words;
        public readonly List<string> Unknown = new List<string>();     // conditions with a value that does not exist
        private readonly List<Asked> asked = new List<Asked>(); private readonly string text;
        /// <summary>For unique cards or innate powers, which are not always in the tab.</summary>
        public bool AsksForPowersOfSpirits { get; private set; }
        public bool Empty => Words.Length == 0 && asked.Count == 0 && Unknown.Count == 0;
        /// <summary>Why it finds nothing, if it was not understood.</summary>
        public string Wrong(bool korean) => Unknown.Count == 0 ? null : (korean ? "모르는 조건입니다: " : "Unknown condition: ") + Unknown[0];

        private struct Piece { public int From, To; public string Text; }
        private const int MostWords = 7;                                 // of a name (Breath of Darkness Down Your Spine)

        private static List<Piece> Split(string text)
        {
            var pieces = new List<Piece>();
            for (int i = 0; i < text.Length;)
            {
                if (char.IsWhiteSpace(text[i])) { i++; continue; }
                int from = i; while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
                pieces.Add(new Piece { From = from, To = i, Text = text.Substring(from, i - from) });
            }
            return pieces;
        }

        // korean: which of its names it was called by
        private static bool Head(string piece, Condition[] conditions, out Condition condition, out bool not, out int colon, out bool korean)
        {
            condition = null; korean = false; not = piece.StartsWith("-", StringComparison.Ordinal); colon = piece.IndexOfAny(new[] { ':', '：' });
            int from = not ? 1 : 0; if (colon <= from) return false;
            var name = piece.Substring(from, colon - from);
            condition = conditions.FirstOrDefault(c => c.Called(name)); if (condition == null) return false;
            Condition.Fit(condition.Names, name, out var called); korean = Hangul.In(called); return true;
        }
        private static bool Says(string piece) => piece.Any(char.IsLetterOrDigit);   // a "-" that is still alone says nothing
        private static bool Head(string piece, Condition[] conditions) => Head(piece, conditions, out _, out _, out _, out _);

        public Query(string text, Condition[] conditions)
        {
            var pieces = Split(text ?? ""); var words = new List<string>(); this.text = string.Join(" ", pieces.Select(p => p.Text).ToArray());
            for (int i = 0; i < pieces.Count; i++)
            {
                if (!Head(pieces[i].Text, conditions, out var condition, out bool not, out int colon, out bool korean)) { if (Says(pieces[i].Text)) words.Add(pieces[i].Text); continue; }
                string value = pieces[i].Text.Substring(colon + 1);
                if (value == "" && i + 1 < pieces.Count && Says(pieces[i + 1].Text) && !Head(pieces[i + 1].Text, conditions)) value = pieces[++i].Text;                              // 원소: 불
                while (value.EndsWith(",", StringComparison.Ordinal) && i + 1 < pieces.Count && !Head(pieces[i + 1].Text, conditions)) value += pieces[++i].Text;   // 원소:불, 물
                // a name of several words (찢긴 땅), as many as belong to it
                for (int more = Math.Min(MostWords - 1, pieces.Count - i - 1); more > 0; more--)
                {
                    int comma = value.LastIndexOf(',') + 1; var longer = value.Substring(comma) + string.Concat(pieces.Skip(i + 1).Take(more).Select(p => p.Text));
                    bool amount = condition.Number && more == 1 && new[] { "이하", "이상", "미만", "초과" }.Contains(pieces[i + 1].Text) && Amount(longer, out _, out _);
                    if (!amount && !condition.Values.Any(v => Condition.Fit(v.Names, longer, out _) == 0)) continue;
                    value = value.Substring(0, comma) + longer; i += more; break;
                }
                if (value.Trim(',') == "") continue;                    // nothing asked for yet
                var ask = new Asked { Condition = condition, Not = not };
                foreach (var part in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!Ask(ask, part)) Unknown.Add(condition.Name(korean || Hangul.In(part)) + ":" + part);
                if (ask.Any.Count > 0) asked.Add(ask);
                AsksForPowersOfSpirits |= condition == Condition.Spirit || ask.Values.Contains("Unique") || ask.Values.Contains("Innate");
            }
            Words = string.Join(" ", words.ToArray());
        }

        private static bool Ask(Asked ask, string part)
        {
            var id = ask.Condition.Id;
            if (ask.Condition.Number && Amount(part, out int least, out int most)) { ask.Any.Add(e => e.Numbers.TryGetValue(id, out int n) && n >= least && n <= most); if (least == most) ask.Values.Add(least.ToString()); return true; }
            var values = ask.Condition.Fitting(part);
            if (values.Length == 0) return false;
            ask.Any.Add(e => values.Any(v => Has(e, id, v.Id))); if (values.Length == 1) ask.Values.Add(values[0].Id);
            return true;
        }

        private static bool Has(Entry entry, string condition, string value) => entry.Values.TryGetValue(condition, out var has) && has.Contains(value);

        // 3, 2이하, 2이상, 2미만, 2초과, <=2, 2+, 1~3, and 2dlgk
        private static bool Amount(string typed, out int least, out int most)
        {
            least = int.MinValue; most = int.MaxValue;
            foreach (var reading in new[] { typed, Hangul.Other(typed) })
            {
                if (reading == null) continue;
                var part = reading.Replace("≤", "<=").Replace("≥", ">=");
                foreach (var form in new[] { new[] { "<=", "이하", "-" }, new[] { ">=", "이상", "+" }, new[] { "<", "미만", null }, new[] { ">", "초과", null } })
                {
                    string number = part.StartsWith(form[0], StringComparison.Ordinal) ? part.Substring(form[0].Length) : part.EndsWith(form[1], StringComparison.Ordinal) ? part.Substring(0, part.Length - 2) : form[2] != null && part.EndsWith(form[2], StringComparison.Ordinal) ? part.Substring(0, part.Length - 1) : null;
                    if (number == null) continue;
                    if (!int.TryParse(number, out int n)) break;
                    if (form[0] == "<=") most = n; else if (form[0] == ">=") least = n; else if (form[0] == "<") most = n - 1; else least = n + 1;
                    return true;
                }
                var ends = part.Split('~', '-');
                if (ends.Length == 2 && int.TryParse(ends[0], out int a) && int.TryParse(ends[1], out int b)) { least = Math.Min(a, b); most = Math.Max(a, b); return true; }
                if (int.TryParse(part, out int exact)) { least = most = exact; return true; }
            }
            return false;
        }

        public bool Fits(Entry entry) => asked.All(a => a.Any.Any(test => test(entry)) != a.Not);
        // things that are not in the list of the tab (aspects) are found by words, or when kinds were asked for
        private bool Everything => Words != "" || asked.Any(a => a.Condition.Id == "type");

        public List<Found> Run(List<Entry> entries)
        {
            missed = new List<Found>(); if (Unknown.Count > 0) return new List<Found>();
            if (Words.Length == 0) return entries.Where(e => Fits(e) && (!e.OnlyWithWords || Everything)).Select(e => new Found { Entry = e }).ToList();
            // 황그 is right, also when the card with the gold is not here: then nothing else is meant
            var own = new HashSet<Entry>(entries); var all = Search.Run((entries as Stock)?.Known ?? entries, Words).Where(f => Fits(f.Entry)).ToList();
            missed = all.Where(f => !own.Contains(f.Entry)).ToList(); var found = all.Where(f => own.Contains(f.Entry)).ToList();
            Remember(text, entries, found.Select(f => f.Entry).ToList()); return found;
        }

        // ---- what is somewhere else

        private List<Found> missed;                                      // what Run has found among the known, but not there

        /// <summary>Of a deck, when nothing was found in it: in which of these other piles there is a card with such a title, the first ones rather than the others, or -1; and what was found there.</summary>
        public int Elsewhere(IEnumerable<IEnumerable<Entry>> piles, out List<Found> there)
        {
            int where = -1, i = -1; there = null;
            foreach (var pile in piles)
            {
                i++; var its = new HashSet<Entry>(pile); var titles = missed.Where(f => f.Field.Title && its.Contains(f.Entry)).ToList(); if (titles.Count == 0) continue;
                int best = titles[0].Order; titles.RemoveAll(f => f.Order > Math.Max(best, 1));
                if (there == null || best < there[0].Order) { there = titles; where = i; }
            }
            return where;
        }

        /// <summary>In words. pile: its title.</summary>
        public static string Elsewhere(bool korean, string title, int cards, string pile, string mark)
        {
            string name = "'<color=" + mark + ">" + title + "</color>'"; char last = title.LastOrDefault(char.IsLetterOrDigit);
            if (korean) return name + (cards > 1 ? " 외 " + (cards - 1) + "장을" : Hangul.HasFinal(last) ? "을" : Hangul.IsSyllable(last) ? "를" : "을(를)") + " 찾고 계신가요?\n" + pile + "에 있습니다. 누르면 열립니다.";
            return "Looking for " + name + (cards > 2 ? " or " + (cards - 1) + " others" : cards > 1 ? " or another one" : "") + "?\n" + (cards > 1 ? "They are" : "It is") + " in the " + pile + ". Press to open it.";
        }

        // ---- the list under the bar

        /// <summary>Text to be put at From..To of the query, and where the caret goes. Begun: what is being typed becomes this.</summary>
        public sealed class Proposal { public string Shown, Hint, Text; public int From, To, Caret, Row; public bool Begun; }

        /// <summary>What can be put in where the caret is: values of the condition it is in, or another condition. tab: what the Tab key takes, or null.</summary>
        public static List<Proposal> Proposals(string text, int caret, Condition[] conditions, bool korean, List<Entry> entries, out Proposal tab)
        {
            text = text ?? ""; caret = Math.Max(0, Math.Min(caret, text.Length)); var list = new List<Proposal>(); var pieces = Split(text); tab = null;
            int at = pieces.FindIndex(p => p.From < caret && caret <= p.To);
            // a condition that waits for its value: "원소: "
            if (at < 0) { int before = pieces.FindLastIndex(p => p.To < caret); if (before >= 0 && ":：,".IndexOf(text[pieces[before].To - 1]) >= 0 && Head(pieces[before].Text, conditions)) at = before; }
            // a name of several words that is not complete yet: "대상:침략자 없"
            int first = at;
            for (int i = at - 1; first == at && i >= Math.Max(0, at - MostWords); i--)
            {
                if (Head(pieces[at].Text, conditions)) break;
                if (!Head(pieces[i].Text, conditions, out var of, out _, out int c, out _)) continue;
                var name = text.Substring(pieces[i].From + c + 1, pieces[at].To - pieces[i].From - c - 1); name = name.Substring(name.LastIndexOf(',') + 1);
                if (of.Values.Any(v => Condition.Fit(v.Names, name, out _) <= 1)) first = i; else break;
            }
            var piece = at < 0 ? new Piece { From = caret, To = caret, Text = "" } : new Piece { From = pieces[first].From, To = pieces[at].To, Text = text.Substring(pieces[first].From, pieces[at].To - pieces[first].From) };
            var others = string.Join(" ", pieces.Where((p, i) => i < first || i > at).Select(p => p.Text).ToArray());
            if (!Head(piece.Text, conditions, out var condition, out bool not, out int colon, out bool named))
            {
                Conditions(list, text, caret, piece, others, conditions, korean, entries, true);
                tab = list.FirstOrDefault(p => p.Begun) ?? (piece.Text == "" ? list.FirstOrDefault() : null);
                return list;
            }

            // one of several values with commas: the one the caret is in, or behind
            int from = piece.From + colon + 1, to = Math.Max(piece.To, caret), here = Math.Max(caret, from); var values = text.Substring(from, to - from);
            int start = here == from ? 0 : values.LastIndexOf(',', here - from - 1) + 1, stop = values.IndexOf(',', here - from); if (stop < 0) stop = values.Length;
            string part = values.Substring(start, stop - start).Trim(), begun = here == from + stop ? part : "";
            var rest = new Query(others, conditions); var had = rest.Had(condition);
            foreach (var other in new Query(piece.Text.Substring(0, colon + 1) + values.Remove(start, stop - start), conditions).asked) had.UnionWith(other.Values);
            // what fits the rest of the query, so that nothing can be chosen that leaves nothing. If there is no such thing the words do not count.
            var left = rest.Left(entries, true, condition); if (Offers(condition, "", not, left, had).Count == 0) left = rest.Left(entries, false, condition);
            var offers = Offers(condition, begun, not, left, had);
            bool complete = begun != "" && (condition.Number && Amount(begun, out _, out _) || condition.Values.Any(v => Condition.Fit(v.Names, begun, out _) == 0)), any = offers.Count > 0;
            if (!any && !complete) offers = Offers(condition, "", not, left, had);             // there is nothing like that: what there is
            string after = from + stop < text.Length && (char.IsWhiteSpace(text[from + stop]) || text[from + stop] == ',') ? "" : " ";
            // a name with the wrong layout, or by its initials, becomes the name
            int head = piece.From + (not ? 1 : 0); bool proper = condition.Names.Any(n => Condition.Plain(n) == Condition.Plain(text.Substring(head, from - 1 - head)));
            int put = proper ? from + start : head; var lead = proper ? "" : condition.Name(named) + ":" + values.Substring(0, start);
            foreach (var o in offers)
            {
                var p = new Proposal { Shown = o.Value.Name(named), Text = lead + Condition.Plain(o.Value.Name(named)) + after, From = put, To = from + stop, Row = o.Row }; p.Caret = p.From + p.Text.Length;
                list.Add(p);
            }
            if (any) tab = list[0];
            if (complete) { if (list.Count == 1) list.Clear(); Conditions(list, text, caret, piece, others, conditions, korean, entries, false); }
            return list;
        }

        // The conditions. What was typed may be the beginning of one; otherwise it comes after that. A condition that is in the query and
        // cannot be put in once more (a card has only one speed) leads to its value there, to change it.
        private static void Conditions(List<Proposal> list, string text, int caret, Piece piece, string others, Condition[] conditions, bool korean, List<Entry> entries, bool begins)
        {
            bool not = begins && piece.Text.StartsWith("-", StringComparison.Ordinal), behind = piece.Text != ""; var typed = begins && caret == piece.To ? piece.Text.Substring(not ? 1 : 0) : ""; int row = list.Count > 0 ? 1 + list.Max(p => p.Row) : 0;
            var with = new Query(others, conditions); var all = behind ? new Query(text, conditions) : with;
            foreach (var c in conditions)
            {
                // all cards of a deck are of one type, and no spirit's; those of a small pile may be all alike in more than that
                if (conditions == Condition.OfDecks && Offers(c, "", true, entries, new HashSet<string>()).Count == 0) continue;
                string called = null; bool begun = typed != "" ? Condition.Fit(c.Names, typed, out called) < Condition.Misses : not; bool inKorean = called == null ? korean : Hangul.In(called);
                var rest = begun ? with : all; var left = rest.Left(entries, false, c);
                var name = c.Name(inKorean) + ":"; var p = new Proposal { Shown = name, Row = row, Begun = begun };
                if (Offers(c, "", begun && not, left, rest.Had(c)).Count == 0)
                {
                    int there = Split(text).FindLastIndex(x => Head(x.Text, conditions, out var other, out _, out _, out _) && other == c); if (there < 0 || begun) continue;
                    var had = Split(text)[there]; Head(had.Text, conditions, out _, out _, out int colon, out _);
                    p.From = p.To = p.Caret = had.From + colon + 1; p.Text = "";
                }
                else if (begun) { p.From = piece.From; p.To = piece.To; p.Text = (not ? "-" : "") + name; p.Caret = p.From + p.Text.Length; }
                else
                {
                    p.From = p.To = behind ? piece.To : caret; bool apart = p.From > 0 && !char.IsWhiteSpace(text[p.From - 1]);
                    p.Text = (apart ? " " : "") + name; p.Caret = p.From + p.Text.Length;
                    if (p.From < text.Length && !char.IsWhiteSpace(text[p.From])) p.Text += " ";
                }
                if (text.Trim() == "") p.Hint = string.Join(", ", Examples(c, inKorean, left).ToArray());
                list.Add(p);
            }
        }

        private static IEnumerable<string> Examples(Condition condition, bool korean, List<Entry> entries)
        {
            if (condition.Number)
            {
                var n = Numbers(condition, entries); if (n.Count == 0) return new string[0];
                var other = condition.Values.FirstOrDefault(v => v.Row > 0 && entries.Any(e => Has(e, condition.Id, v.Id)));      // a range also has where it is counted from
                return new[] { new Value("", n[n.Count / 3].ToString(), n[n.Count / 3].ToString()), other == null ? Most(n[Math.Max(1, n.Count / 4) % n.Count]) : null, Least(n[n.Count / 2]), other }.Where(v => v != null).Select(v => v.Name(korean)).Distinct();
            }
            // one of each row, then the rest
            var values = condition.Values.Where(v => entries.Any(e => Has(e, condition.Id, v.Id))).ToList();
            return values.GroupBy(v => v.Row).SelectMany(r => r.Select((v, i) => new { v, i })).OrderBy(x => x.i).Take(4).Select(x => x.v.Name(korean));
        }

        // ---- values

        // the last searches for words: what is in the list depends on what they found
        private struct Heard { public string Text; public List<Entry> Of, Found; }
        private static readonly List<Heard> heard = new List<Heard>();
        private static void Remember(string text, List<Entry> of, List<Entry> found) { heard.RemoveAll(h => h.Of != of || h.Text == text); if (heard.Count > 3) heard.RemoveAt(0); heard.Add(new Heard { Text = text, Of = of, Found = found }); }

        /// <summary>What fits the query, for one more condition. If that is nothing its words do not count, and then the conditions neither.
        /// search: also when it takes a search that has not been made yet.</summary>
        private List<Entry> Left(List<Entry> entries, bool search, Condition next)
        {
            var left = entries;
            if (Words != "")
            {
                int i = heard.FindIndex(h => h.Of == entries && h.Text == text);
                if (i >= 0) left = heard[i].Found; else if (search) left = Run(entries).Select(f => f.Entry).ToList();
                if (left.Count == 0) left = entries;
            }
            if (left == entries && asked.Count > 0) left = entries.Where(Fits).ToList();
            if (!Everything && next.Id != "type") left = left.Where(e => !e.OnlyWithWords).ToList();
            return left.Count > 0 ? left : entries;
        }

        /// <summary>The values that were asked for already.</summary>
        private HashSet<string> Had(Condition condition) => new HashSet<string>(asked.Where(a => a.Condition == condition && a.Any.Count == 1).SelectMany(a => a.Values));

        private static List<int> Numbers(Condition condition, List<Entry> entries) => entries.Where(e => e.Numbers.ContainsKey(condition.Id)).Select(e => e.Numbers[condition.Id]).Distinct().OrderBy(n => n).ToList();
        private static Value Most(int n) => new Value("<" + n, n + "이하", "<=" + n, n + "-", "≤" + n);
        private static Value Least(int n) => new Value(">" + n, n + "이상", ">=" + n, n + "+", "≥" + n);

        /// <summary>A value, how it fits what was typed, and its row in the list.</summary>
        private struct Offer { public Value Value; public int Fit, Row; }

        // The values that these things have, except those that were asked for already. Those that fit best come first.
        private static List<Offer> Offers(Condition condition, string typed, bool not, List<Entry> entries, HashSet<string> had)
        {
            var offers = new List<Offer>(); void Add(Value v, int row) { if (!had.Contains(v.Id)) offers.Add(new Offer { Value = v, Fit = 1, Row = row }); }
            if (condition.Number)
            {
                var n = Numbers(condition, entries); int rows = n.Count > 5 ? 2 : 1;
                if (!(not && n.Count == 1 && entries.All(e => e.Numbers.ContainsKey(condition.Id)))) foreach (int i in n) Add(new Value(i.ToString(), i.ToString(), i.ToString()), 0);
                // not those that say the same as another one, or nothing
                foreach (int i in n.Skip(1).Take(n.Count - 2)) Add(Most(i), 1);
                foreach (int i in n.Skip(1).Take(n.Count - 2)) Add(Least(i), rows);
            }
            foreach (var v in condition.Values) { int n = entries.Count(e => Has(e, condition.Id, v.Id)); if (n > 0 && !(not && n == entries.Count)) Add(v, condition.Number && v.Row > 0 ? 2 + v.Row : v.Row); }
            if (typed == "") return offers.OrderBy(o => o.Row).ToList();
            return offers.Select(o => new Offer { Value = o.Value, Fit = Condition.Fit(o.Value.Names, typed, out _) }).Where(o => o.Fit < Condition.Misses).OrderBy(o => o.Fit).ToList();
        }
    }
}
