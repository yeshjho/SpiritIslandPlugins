// The search itself, without anything of Unity or the game: texts, how a query is compared with them, and the order of what is found.
//  - Hangul is taken apart into its letters (황 -> ㅎㅗㅏㅇ), spaces and signs are dropped, and the query may start at any syllable. How many
//    letters differ is counted (edit distance); letters that are easily mixed up (ㅐ/ㅔ, ㄱ/ㅋ/ㄲ) count half. English: the same with its letters.
//  - Single consonants in the query (ㅎㄱㅇ, 황ㄱ) stand for syllables that begin with them. Only titles are searched for those.
//  - Left out letters (황금유혹 for 황금의 유혹) and words in another order (유혹 황금) are found too.
//  - The same keys may have been meant for the other keyboard layout (ekgks for 다한, tsd for ㅅㄴㅇ). Nearly every row of keys is found
//    somewhere in English, so English letters are always read both ways; Hangul is read as English only when it finds nothing.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SpiritIslandCardSearch
{
    internal static class Hangul
    {
        public const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        private static readonly string[] Vowels = { "ㅏ", "ㅐ", "ㅑ", "ㅒ", "ㅓ", "ㅔ", "ㅕ", "ㅖ", "ㅗ", "ㅗㅏ", "ㅗㅐ", "ㅗㅣ", "ㅛ", "ㅜ", "ㅜㅓ", "ㅜㅔ", "ㅜㅣ", "ㅠ", "ㅡ", "ㅡㅣ", "ㅣ" };
        private static readonly string[] Finals = { "", "ㄱ", "ㄲ", "ㄱㅅ", "ㄴ", "ㄴㅈ", "ㄴㅎ", "ㄷ", "ㄹ", "ㄹㄱ", "ㄹㅁ", "ㄹㅂ", "ㄹㅅ", "ㄹㅌ", "ㄹㅍ", "ㄹㅎ", "ㅁ", "ㅂ", "ㅂㅅ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
        // what the keyboard makes of two consonants typed one after the other
        private static readonly Dictionary<char, string> Clusters = new Dictionary<char, string> { { 'ㄳ', "ㄱㅅ" }, { 'ㄵ', "ㄴㅈ" }, { 'ㄶ', "ㄴㅎ" }, { 'ㄺ', "ㄹㄱ" }, { 'ㄻ', "ㄹㅁ" },
            { 'ㄼ', "ㄹㅂ" }, { 'ㄽ', "ㄹㅅ" }, { 'ㄾ', "ㄹㅌ" }, { 'ㄿ', "ㄹㅍ" }, { 'ㅀ', "ㄹㅎ" }, { 'ㅄ', "ㅂㅅ" }, { 'ㅘ', "ㅗㅏ" }, { 'ㅙ', "ㅗㅐ" }, { 'ㅚ', "ㅗㅣ" }, { 'ㅝ', "ㅜㅓ" }, { 'ㅞ', "ㅜㅔ" }, { 'ㅟ', "ㅜㅣ" }, { 'ㅢ', "ㅡㅣ" } };

        public static bool IsSyllable(char c) => c >= '가' && c <= '힣';
        public static bool IsLetter(char c) => c >= 'ㄱ' && c <= 'ㅣ';
        public static bool IsConsonant(char c) => c >= 'ㄱ' && c <= 'ㅎ';
        public static bool HasFinal(char c) => IsSyllable(c) && (c - '가') % 28 != 0;
        public static char Initial(char syllable) => Initials[(syllable - '가') / 588];
        /// <summary>ㄲ is ㄱ with the shift key.</summary>
        public static bool IsDouble(char two, char one) { int i = "ㄲㄸㅃㅆㅉ".IndexOf(two); return i >= 0 && "ㄱㄷㅂㅅㅈ"[i] == one; }

        public static string Letters(char c)
        {
            if (IsSyllable(c)) { int i = c - '가'; return Initials[i / 588] + Vowels[i / 28 % 21] + Finals[i % 28]; }
            return Clusters.TryGetValue(c, out var two) ? two : c.ToString();
        }

        // ---- the two keyboard layouts

        private const string KeysOfInitials = "rRseEfaqQtTdwWczxvg", LatinVowels = "kKijJlLuUoOpPhynbm";
        private static readonly string[] KeysOfVowels = { "k", "o", "i", "O", "j", "p", "u", "P", "h", "hk", "ho", "hl", "y", "n", "nj", "np", "nl", "b", "m", "ml", "l" };
        private static readonly string[] KeysOfFinals = { "", "r", "R", "rt", "s", "sw", "sg", "e", "f", "fr", "fa", "fq", "ft", "fx", "fv", "fg", "a", "q", "qt", "t", "T", "d", "w", "c", "z", "x", "v", "g" };

        /// <summary>What the same keys give with the Korean layout. Null if that is no Korean: a vowel without a consonant.</summary>
        public static string FromKeys(string typed)
        {
            var text = new StringBuilder(); int at = 0; bool any = false;
            // a capital that is no letter of its own on the Korean layout is the same as the small one
            typed = new string(typed.Select(c => c >= 'A' && c <= 'Z' && "RQTEWOP".IndexOf(c) < 0 ? char.ToLowerInvariant(c) : c).ToArray());
            int Longest(string[] table, int from) { int best = -1; for (int i = 0; i < table.Length; i++) if (table[i].Length > 0 && string.CompareOrdinal(typed, from, table[i], 0, table[i].Length) == 0 && (best < 0 || table[i].Length > table[best].Length)) best = i; return best; }
            while (at < typed.Length)
            {
                char c = typed[at];
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z')) { text.Append(c); at++; continue; }
                int initial = KeysOfInitials.IndexOf(c);
                if (initial < 0) return null;
                any = true;
                int vowel = Longest(KeysOfVowels, at + 1);
                if (vowel < 0) { text.Append(Initials[initial]); at++; continue; }
                at += 1 + KeysOfVowels[vowel].Length;
                int final = Longest(KeysOfFinals, at);
                if (final < 0) final = 0;
                // a consonant before a vowel belongs to the next syllable
                while (final > 0 && at + KeysOfFinals[final].Length < typed.Length && LatinVowels.IndexOf(typed[at + KeysOfFinals[final].Length]) >= 0)
                    final = KeysOfFinals[final].Length == 1 ? 0 : Array.IndexOf(KeysOfFinals, KeysOfFinals[final].Substring(0, 1));
                at += KeysOfFinals[final].Length;
                text.Append((char)('가' + initial * 588 + vowel * 28 + final));
            }
            return any ? text.ToString() : null;
        }

        private static readonly Dictionary<char, string> keyOfLetter = MakeKeys();
        private static Dictionary<char, string> MakeKeys()
        {
            var keys = new Dictionary<char, string>();
            for (int i = 0; i < Initials.Length; i++) keys[Initials[i]] = KeysOfInitials[i].ToString();
            for (int i = 0; i < Vowels.Length; i++) if (Vowels[i].Length == 1) keys[Vowels[i][0]] = KeysOfVowels[i];
            return keys;
        }

        /// <summary>The keys that were pressed for a Korean text.</summary>
        public static string ToKeys(string text)
        {
            var keys = new StringBuilder();
            foreach (char c in text)
                if (IsSyllable(c) || IsLetter(c)) { foreach (char l in Letters(c)) keys.Append(keyOfLetter.TryGetValue(l, out var k) ? k : ""); }
                else keys.Append(c);
            return keys.ToString().ToLowerInvariant();
        }

        public static bool In(string text) => text.Any(c => IsSyllable(c) || IsLetter(c));

        /// <summary>The same keys with the other layout. Null if that gives nothing.</summary>
        public static string Other(string typed) { var other = In(typed) ? ToKeys(typed) : FromKeys(typed); return other == typed ? null : other; }
    }

    /// <summary>A text to be searched. Shown is what can be shown of it: no tags, words for the icons.</summary>
    internal sealed class Text
    {
        public readonly string Shown;
        public readonly string Key;            // letters only
        public readonly int[] At;              // for each letter of Key its character in Shown
        public readonly bool[] Starts;         // a letter that begins a syllable, a word or a number
        public readonly bool[] WordStarts;
        public readonly string Syllables;      // characters of Shown without spaces and signs
        public readonly int[] SyllableAt;
        public readonly bool[] SyllableStartsWord;
        public readonly bool Hangul, Latin;    // which letters there are

        public Text(string shown)
        {
            Shown = shown ?? "";
            var key = new StringBuilder(); var at = new List<int>(); var starts = new List<bool>(); var words = new List<bool>();
            var syllables = new StringBuilder(); var syllableAt = new List<int>(); var syllableWord = new List<bool>();
            bool word = true, latin = false;
            for (int i = 0; i < Shown.Length; i++)
            {
                char c = char.ToLowerInvariant(Shown[i]);
                if (c == '\'' || c == '’') continue;                         // Gold's = golds
                if (!char.IsLetterOrDigit(c)) { word = true; continue; }
                bool hangul = SpiritIslandCardSearch.Hangul.IsSyllable(c) || SpiritIslandCardSearch.Hangul.IsLetter(c);
                bool start = word || hangul || !latin;
                bool first = true;
                if (hangul) Hangul = true; else if (c >= 'a' && c <= 'z') Latin = true;
                foreach (char l in SpiritIslandCardSearch.Hangul.Letters(c)) { key.Append(l); at.Add(i); starts.Add(first && start); words.Add(first && word); first = false; }
                syllables.Append(c); syllableAt.Add(i); syllableWord.Add(word);
                word = false; latin = !hangul;
            }
            Key = key.ToString(); At = at.ToArray(); Starts = starts.ToArray(); WordStarts = words.ToArray();
            Syllables = syllables.ToString(); SyllableAt = syllableAt.ToArray(); SyllableStartsWord = syllableWord.ToArray();
        }
    }

    /// <summary>Where a query was found. Cost: 0 as typed, 2 for each letter that differs.</summary>
    internal struct Hit
    {
        public int Cost, From, To;             // From, To: characters of Text.Shown, To behind the last
        public int Place;                      // 0 at the start of the text, 1 at the start of a word, 2 inside a word
        public static readonly Hit None = new Hit { Cost = int.MaxValue };
        public bool Found => Cost != int.MaxValue;
        public bool Better(Hit than) => Cost != than.Cost ? Cost < than.Cost : Place < than.Place;
    }

    /// <summary>A query, or one word of it.</summary>
    internal sealed class Needle
    {
        private readonly Text letters;
        private readonly string key, syllables;
        private readonly bool consonants, initials, latin, single, finalOpen, strict;
        private readonly int syllableCount;
        public bool Empty => key.Length == 0;

        /// <summary>strict: a short word is not found with a wrong letter, only with one that is easily mistaken (ㅐ, ㅔ).</summary>
        public Needle(string typed, bool strict)
        {
            this.strict = strict;
            var text = letters = new Text(typed);
            key = text.Key;
            // ㄳ is what the keyboard makes of ㄱㅅ
            syllables = string.Concat(text.Syllables.Select(c => Hangul.IsLetter(c) ? Hangul.Letters(c) : c.ToString()));
            consonants = text.Syllables.Any(Hangul.IsConsonant); initials = consonants && text.Syllables.All(Hangul.IsConsonant);
            latin = key.Length > 0 && key.All(c => c < 128);
            syllableCount = syllables.Length;
            single = syllableCount == 1;
            finalOpen = key.Length > 0 && !Hangul.HasFinal(text.Syllables[text.Syllables.Length - 1]);
        }

        private int Allowed(bool title)
        {
            int n = key.Length;
            if (key.All(char.IsDigit)) return 0;
            if (strict && n < 7) return !title || latin || n < 4 ? 0 : 1;
            if (!title) return n < 6 ? 0 : 2;
            if (latin) return n < 5 ? 0 : n < 9 ? 2 : n < 14 ? 4 : 6;
            return n < 4 ? 0 : n < 8 ? 2 : n < 14 ? 4 : 6;
        }

        public Hit In(Text text, bool title)
        {
            if (Empty || text.Key.Length == 0) return Hit.None;
            // English in a Korean text and the other way round: not one letter fits
            if (letters.Hangul ? !letters.Latin && !text.Hangul : letters.Latin && !text.Latin) return Hit.None;
            // ㅎㄱ are the initials of a title, and nothing else
            if (initials) return title ? Consonants(text) : Hit.None;
            var best = Exact(text);
            if (best.Cost == 0) return best;
            if (consonants) { if (title) { var c = Consonants(text); if (c.Better(best)) best = c; } return best; }
            int allowed = Allowed(title);
            if (allowed > 0) { var f = Fuzzy(text, allowed); if (f.Better(best)) best = f; }
            if (title && !best.Found) best = LeftOut(text);
            return best;
        }

        private static int PlaceOf(Text text, int start) => start == 0 ? 0 : text.WordStarts[start] ? 1 : 2;

        private Hit Exact(Text text)
        {
            var best = Hit.None;
            for (int at = text.Key.IndexOf(key, StringComparison.Ordinal); at >= 0; at = at + 1 < text.Key.Length ? text.Key.IndexOf(key, at + 1, StringComparison.Ordinal) : -1)
            {
                int end = at + key.Length;
                // inside an English word from three letters on, but not from there into the next word: tsd is not in "beasts, destroy"
                if (!text.Starts[at] && (!latin || key.Length < 3 || Array.IndexOf(text.WordStarts, true, at, key.Length) >= 0)) continue;
                bool whole = end == text.Key.Length || text.At[end] != text.At[end - 1];
                // 불 is not 부름, but 황그 may become 황금 and 부 may become 불
                if (!whole && single && !finalOpen) continue;
                var hit = new Hit { Cost = whole ? 0 : 1, From = text.At[at], To = text.At[end - 1] + 1, Place = PlaceOf(text, at) };
                if (hit.Better(best)) best = hit;
                if (best.Cost == 0 && best.Place <= 1) break;
            }
            return best;
        }

        private Hit Consonants(Text text)
        {
            var best = Hit.None;
            for (int at = 0; at + syllables.Length <= text.Syllables.Length; at++)
            {
                if (syllables.Length == 1 && !text.SyllableStartsWord[at]) continue;
                int i = 0, cost = 0;
                for (; i < syllables.Length; i++)
                {
                    char q = syllables[i], t = text.Syllables[at + i];
                    if (q == t) continue;
                    if (!Hangul.IsConsonant(q) || !Hangul.IsSyllable(t)) break;
                    char initial = Hangul.Initial(t); if (initial == q) continue;
                    // ㅂㄱ for 불꽃, without the shift key, if nothing has those initials
                    if (strict || !Hangul.IsDouble(initial, q)) break;
                    cost++;
                }
                if (i < syllables.Length) continue;
                var hit = new Hit { Cost = cost, From = text.SyllableAt[at], To = text.SyllableAt[at + i - 1] + 1, Place = at == 0 ? 0 : text.SyllableStartsWord[at] ? 1 : 2 };
                if (hit.Better(best)) best = hit;
            }
            return best;
        }

        private static readonly string[] Alike = { "ㅐㅔ", "ㅒㅖ", "ㅓㅗ", "ㅡㅜ", "ㄱㅋㄲ", "ㄷㅌㄸ", "ㅂㅍㅃ", "ㅅㅆ", "ㅈㅊㅉ" };
        private static readonly HashSet<int> alike = new HashSet<int>(Alike.SelectMany(g => g.SelectMany(a => g.Where(b => b != a).Select(b => a << 16 | b))));
        private static int Swap(char a, char b) => a == b ? 0 : alike.Contains(a << 16 | b) ? 1 : 2;

        // Edit distance of the query to the best part of the text. A part starts where a syllable starts; in English where a word starts.
        private Hit Fuzzy(Text text, int allowed)
        {
            const int Far = 1000;
            int n = text.Key.Length;
            int[] before = null, last = new int[n + 1], now = new int[n + 1], fromBefore = null, fromLast = new int[n + 1], from = new int[n + 1];
            var starts = latin ? text.WordStarts : text.Starts;
            for (int j = 0; j <= n; j++) { last[j] = j < n && starts[j] ? 0 : Far; fromLast[j] = j; }
            for (int i = 1; i <= key.Length; i++)
            {
                now[0] = last[0] + 2; from[0] = 0; int least = now[0];
                for (int j = 1; j <= n; j++)
                {
                    int cost = last[j - 1] + Swap(key[i - 1], text.Key[j - 1]), start = fromLast[j - 1];
                    if (last[j] + 2 < cost) { cost = last[j] + 2; start = fromLast[j]; }
                    if (now[j - 1] + 2 < cost) { cost = now[j - 1] + 2; start = from[j - 1]; }
                    if (i > 1 && j > 1 && key[i - 1] == text.Key[j - 2] && key[i - 2] == text.Key[j - 1] && before[j - 2] + 2 < cost) { cost = before[j - 2] + 2; start = fromBefore[j - 2]; }
                    now[j] = cost; from[j] = start; if (cost < least) least = cost;
                }
                if (least > allowed) return Hit.None;
                var free = before ?? new int[n + 1]; before = last; last = now; now = free;
                var freeFrom = fromBefore ?? new int[n + 1]; fromBefore = fromLast; fromLast = from; from = freeFrom;
            }
            var best = Hit.None;
            for (int j = 1; j <= n; j++)
            {
                if (last[j] > allowed || last[j] > best.Cost || fromLast[j] >= j) continue;
                var hit = new Hit { Cost = Math.Max(1, last[j]), From = text.At[fromLast[j]], To = text.At[j - 1] + 1, Place = PlaceOf(text, fromLast[j]) };
                if (hit.Better(best)) best = hit;
            }
            return best;
        }

        // 황금유혹 for 황금의 유혹: pieces of two syllables or more, in this order and not far apart
        private Hit LeftOut(Text text)
        {
            if (latin || syllableCount < 3) return Hit.None;
            var t = text.Syllables; var best = Hit.None;
            for (int at = 0; at < t.Length; at++)
            {
                if (t[at] != syllables[0]) continue;
                int i = 0, j = at, gaps = 0; bool fits = true;
                while (i < syllables.Length)
                {
                    int run = 0;
                    while (i + run < syllables.Length && j + run < t.Length && syllables[i + run] == t[j + run]) run++;
                    if (run == 0 || run == 1 && !text.SyllableStartsWord[j]) { fits = false; break; }
                    i += run; j += run;
                    if (i == syllables.Length) break;
                    // the next piece: with two syllables if the query has as many left
                    var piece = syllables.Substring(i, Math.Min(2, syllables.Length - i));
                    int next = t.IndexOf(piece, j, StringComparison.Ordinal);
                    if (next < 0 || next - j > 6) { fits = false; break; }
                    gaps += next - j; j = next;
                }
                if (!fits) continue;
                var hit = new Hit { Cost = 3 + gaps, From = text.SyllableAt[at], To = text.SyllableAt[j - 1] + 1, Place = at == 0 ? 0 : text.SyllableStartsWord[at] ? 1 : 2 };
                if (hit.Better(best)) best = hit;
            }
            return best;
        }
    }

    /// <summary>A title or a body in both languages. Label: what it is, Head: the title that a body belongs to.</summary>
    internal sealed class Field
    {
        public bool Title, Own;                // Own: the name of the card, the spirit or the aspect itself
        public string Label;
        public Field Head;
        public Text Korean, English;           // Korean is null without the Korean patch
    }

    /// <summary>What is searched for: a card, a spirit, an aspect.</summary>
    internal sealed class Entry
    {
        public string Id;
        public object Thing;
        public readonly List<Field> Fields = new List<Field>();
        /// <summary>The spirit of an aspect, a unique card or an innate power: its name may be part of the query, but does not find them alone.</summary>
        public Field Around;
        public string Owner;                   // that spirit and aspect in short
        public readonly Dictionary<string, HashSet<string>> Values = new Dictionary<string, HashSet<string>>();   // for the conditions
        public readonly Dictionary<string, int> Numbers = new Dictionary<string, int>();
        public bool OnlyWithWords;             // aspects: not listed when a query has nothing but conditions, unless one asks for them
    }

    internal sealed class Found
    {
        public Entry Entry;
        public Field Field;                    // null: only conditions
        public bool Korean;
        public Hit Hit;
        public int Order;                      // body after titles, then what differs least
        public int Place, Length, At;          // At: among the entries
        public Text Text => Field == null ? null : Korean ? Field.Korean : Field.English;
    }

    internal static class Search
    {
        /// <summary>words: what is left of the query without its conditions. The order of entries decides between equals.</summary>
        public static List<Found> Run(IEnumerable<Entry> entries, string words)
        {
            var all = entries as ICollection<Entry> ?? entries.ToList();
            string other = Hangul.Other(words); bool both = !Hangul.In(words);
            // 바다 also finds 가다, but only when there is no 바다
            foreach (bool strict in new[] { true, false })
            {
                var found = Once(all, words, strict);
                if (other != null && (both || found.Count == 0))
                {
                    // what was not typed as such comes after what was, like a letter that differs
                    var best = found.ToDictionary(f => f.Entry);
                    foreach (var f in Once(all, other, strict)) { f.Order += 2; if (!best.TryGetValue(f.Entry, out var had) || f.Order < had.Order) best[f.Entry] = f; }
                    found = best.Values.ToList();
                }
                if (found.Count > 0) return found.OrderBy(f => f.Order).ThenBy(f => f.Field.Own ? 0 : 1).ThenBy(f => f.Place).ThenBy(f => f.Length).ThenBy(f => f.At).ToList();
            }
            return new List<Found>();
        }

        private static List<Found> Once(IEnumerable<Entry> entries, string words, bool strict)
        {
            var found = new List<Found>(); var whole = new Needle(words, strict); int at = 0;
            if (whole.Empty) return found;
            var single = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => new Needle(w, strict)).Where(n => !n.Empty).ToArray();
            foreach (var entry in entries)
            {
                var one = Match(entry, whole); at++;
                if (single.Length > 1 && (one == null || one.Order > 0)) { var other = Words(entry, single); if (other != null && (one == null || other.Order < one.Order)) one = other; }
                if (one != null) { one.At = at; found.Add(one); }
            }
            return found;
        }

        private const int Body = 1000;

        private static Found Match(Entry entry, Needle needle)
        {
            Found best = null;
            foreach (var field in entry.Fields)
            {
                if (!field.Title && best != null && best.Order < Body) break;      // titles come first in Fields
                Try(entry, field, needle, ref best);
            }
            return best;
        }

        private static void Try(Entry entry, Field field, Needle needle, ref Found best)
        {
            for (int k = 0; k < 2; k++)
            {
                var text = k == 0 ? field.Korean : field.English;
                if (text == null) continue;
                var hit = needle.In(text, field.Title);
                if (!hit.Found) continue;
                var f = new Found { Entry = entry, Field = field, Korean = k == 0, Hit = hit, Order = hit.Cost + (field.Title ? 0 : Body), Place = field.Title ? hit.Place : 0, Length = field.Title ? text.Syllables.Length : 0 };
                if (best == null || f.Order < best.Order || f.Order == best.Order && (f.Field.Own && !best.Field.Own || f.Field.Own == best.Field.Own && f.Place < best.Place)) best = f;
            }
        }

        // every word somewhere in the entry
        private static Found Words(Entry entry, Needle[] words)
        {
            Found shown = null; int cost = 2; bool body = false, own = false;
            foreach (var word in words)
            {
                var one = Match(entry, word);
                if (one == null || one.Order >= Body)
                {
                    Found around = null;
                    if (entry.Around != null) Try(entry, entry.Around, word, ref around);
                    if (around != null) { cost += around.Hit.Cost; continue; }
                }
                if (one == null) return null;
                own = true; cost += one.Hit.Cost;
                if (one.Order >= Body) body = true;
                if (shown == null || one.Order > shown.Order) shown = one;
            }
            if (!own) return null;
            shown.Order = cost + (body ? Body : 0);
            return shown;
        }
    }
}
