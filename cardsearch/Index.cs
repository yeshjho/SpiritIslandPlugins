// What is searched: the texts of cards, spirits and aspects, taken from the game's own definitions, in English and as the Korean patch
// shows them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model.Definitions;

namespace SpiritIslandCardSearch
{
    internal sealed class Index
    {
        private readonly Func<string, string> translate, spell;      // of the Korean patch; null without it
        public bool HasKorean => translate != null;

        public Index(Func<string, string> translate, Func<string, string> spell) { this.translate = translate; this.spell = spell; Condition.Spirit.Values = new Value[0]; }

        // ---- texts

        private static readonly Regex Icon = new Regex("\\{([^{}]+)\\}", RegexOptions.CultureInvariant), Tag = new Regex("<[^<>]*>", RegexOptions.CultureInvariant),
            Spaces = new Regex("\\s+", RegexOptions.CultureInvariant), Hump = new Regex("(?<=[a-z])(?=[A-Z])", RegexOptions.CultureInvariant), RangeIcon = new Regex("^(\\+?\\d)Range$", RegexOptions.CultureInvariant);

        private static readonly HashSet<string> Signs = new HashSet<string> { "Bullet", "EndBullet", "BR", "Arrow", "CurvedArrow", "PushFromLand", "ElementStar" };
        private static readonly Dictionary<string, string> Lands = new Dictionary<string, string> { { "Mountain", "산지" }, { "Jungle", "정글" }, { "Sands", "사막" }, { "Wetland", "습지" } };
        private static readonly Dictionary<string, string> KoreanWords = new Dictionary<string, string> { { "Or", "또는" }, { "OR", "또는" }, { "Impending", "임박" }, { "ImpendingEnergy", "임박 에너지" }, { "EnergyPlusOne", "에너지 +1" }, { "Minor", "보조 능력" }, { "Isolate", "고립" }, { "Coastal", "해안" },
            { "TerrorI", "공포 단계 1" }, { "TerrorII", "공포 단계 2" }, { "TerrorIII", "공포 단계 3" }, { "EmpowerIncarna", "화신 강화" } };
        private static readonly Dictionary<string, string> EnglishWords = new Dictionary<string, string> { { "PresenceNew", "Presence" }, { "DestroyedPresenceNew", "Destroyed Presence" }, { "Beast", "Beasts" }, { "EnergyPlusOne", "+1 Energy" }, { "EmberEyedBehemoth", "Incarna" },
            { "BreathOfDarknessDownYourSpine", "Incarna" }, { "WanderingVoiceKeensDelirium", "Incarna" }, { "ToweringRootsOfTheJungle", "Incarna" } };

        private static string[] LandsOf(string icon) => Lands.Keys.Where(l => icon.Contains(l)).Where(_ => Regex.IsMatch(icon, "^(Mountain|Jungle|Sands|Wetland|Left|Right)+$")).OrderBy(l => icon.IndexOf(l, StringComparison.Ordinal)).ToArray();

        internal static string English(string text) => Plain(Icon.Replace(text, m =>
        {
            var icon = m.Groups[1].Value;
            if (Signs.Contains(icon)) return " ";
            if (EnglishWords.TryGetValue(icon, out var word)) return word;
            var range = RangeIcon.Match(icon); if (range.Success) return "Range " + range.Groups[1].Value;
            var lands = LandsOf(icon); if (lands.Length > 0) return string.Join("/", lands);
            return Hump.Replace(icon, " ");
        }));

        internal string Korean(string text)
        {
            if (translate == null) return null;
            var ko = translate(text);
            // icons the patch has another word for, or none
            ko = Icon.Replace(ko, m =>
            {
                var icon = m.Groups[1].Value;
                if (Signs.Contains(icon)) return " ";
                if (KoreanWords.TryGetValue(icon, out var word)) return word;
                var range = RangeIcon.Match(icon); if (range.Success) return "사거리 " + range.Groups[1].Value;
                var lands = LandsOf(icon); return lands.Length > 0 ? string.Join("/", lands.Select(l => Lands[l]).ToArray()) : m.Value;
            });
            ko = Plain(Icon.Replace(spell(ko), " "));
            return ko.Any(Hangul.IsSyllable) ? ko : null;
        }

        private static string Plain(string text) => Spaces.Replace(Tag.Replace(text, ""), " ").Trim();

        private Field Title(Entry entry, string text, string label = null, bool own = false)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var field = new Field { Title = true, Own = own, Label = label, English = new Text(English(text)) };
            var ko = Korean(text); if (ko != null) field.Korean = new Text(ko);
            entry?.Fields.Add(field); return field;
        }

        /// <summary>A title as it is on the screen.</summary>
        public string Shown(string title) => Korean(title) ?? title;

        private void Body(List<Field> bodies, Field head, params IEnumerable<string>[] texts)
        {
            // each piece on its own, as the patch knows them; together one text
            var all = texts.Where(t => t != null).SelectMany(t => t).Where(t => !string.IsNullOrEmpty(t)).ToArray();
            if (all.Length == 0) return;
            var field = new Field { Head = head, English = new Text(string.Join(" ", all.Select(English).ToArray())) };
            if (translate != null) field.Korean = new Text(string.Join(" ", all.Select(t => Korean(t) ?? English(t)).ToArray()));
            bodies.Add(field);
        }

        private static IEnumerable<string> One(string text) => text == null ? null : new[] { text };
        private static void Value(Entry entry, string condition, params string[] values) => entry.Values[condition] = new HashSet<string>(values);

        // ---- entries

        /// <summary>A power card, which need not be in the game. spirit, aspect: whose unique card it is.</summary>
        public Entry Power(string id, string spirit = null, string aspect = null)
        {
            var d = DefinitionCache.FindDefinitionByIdentifier<PowerCardDefinition>(id); var entry = new Entry { Id = id }; var bodies = new List<Field>();
            Value(entry, "expansion", d.Expansion ?? "CoreGame"); Body(bodies, Title(entry, d.Title, own: true), Texts(d.PowerDefinition).ToArray());
            Power(entry, d.PowerDefinition, d.ElementTypes); entry.Numbers["cost"] = d.EnergyCost;
            if (spirit != null) Owner(entry, spirit, aspect);
            entry.Fields.AddRange(bodies); return entry;
        }

        public Entry Card(CardController card)
        {
            if (card is PowerCardController) return Power(card.Identifier);
            var entry = new Entry { Id = card.Identifier }; var bodies = new List<Field>();
            Value(entry, "expansion", card.Expansion ?? "CoreGame");
            if (card is FearCardController)
            {
                var d = DefinitionCache.FindDefinitionByIdentifier<FearCardDefinition>(card.Identifier);
                Value(entry, "type", "Fear"); Body(bodies, Title(entry, d.Title, own: true), d.Body);
            }
            else if (card is BlightCardController)
            {
                var d = DefinitionCache.FindDefinitionByIdentifier<BlightCardDefinition>(card.Identifier);
                Value(entry, "type", "Blight"); Body(bodies, Title(entry, d.Title, own: true), d.FlippedBody);
                Body(bodies, Title(entry, d.FlippedEffectTitle), One(d.FlippedEffectBody));
            }
            else if (card is EventCardController)
            {
                var d = DefinitionCache.FindDefinitionByIdentifier<EventCardDefinition>(card.Identifier);
                Value(entry, "type", "Event"); bool first = true;
                foreach (var s in d.EventSections)
                {
                    var head = Title(entry, s.Title, own: first || s.EventSectionTypes.Any(Primary)); first = false;
                    Body(bodies, head, s.EventSectionBody, s.MainBody, s.ChoiceBody);
                    foreach (var c in s.EventSectionChoices ?? new EventChoiceDefinition[0]) Body(bodies, Title(entry, c.Title), c.ChoiceBody);
                }
            }
            else
            {
                Value(entry, "type", card is TerrorLevelCardController ? "TerrorLevel" : "Invader");
                Title(entry, card.Title, own: true);
                if (card is InvaderCardController)
                {
                    var d = DefinitionCache.FindDefinitionByIdentifier<InvaderCardDefinition>(card.Identifier);
                    if (d?.LandTypes != null) Body(bodies, null, d.LandTypes.Select(l => "{" + l + "}"), d.Escalation ? One("{Escalation}") : null);
                }
            }
            entry.Fields.AddRange(bodies);
            return entry;
        }

        private static bool Primary(EventSectionType type) => type == EventSectionType.HealthyIsland || type == EventSectionType.BlightedIsland || type == EventSectionType.StageI || type == EventSectionType.StageII || type == EventSectionType.StageIII
            || type == EventSectionType.TerrorLevelI || type == EventSectionType.TerrorLevelII || type == EventSectionType.TerrorLevelIII;

        /// <summary>An innate power. Some are several for the game and one for the player: the levels of Close the Ways.</summary>
        public Entry Innate(PowerDefinition[] parts, string spirit, string aspect)
        {
            var entry = new Entry { Id = spirit + "_" + parts[0].Identifier }; var bodies = new List<Field>();
            Body(bodies, Title(entry, parts[0].Title, own: true), Texts(parts[0]).Concat(parts.Skip(1).SelectMany(p => Options(p).Select(o => o.Body))).ToArray());
            // the elements it needs
            Power(entry, parts[0], parts.SelectMany(Options).SelectMany(Needs).Distinct());
            var s = DefinitionCache.FindDefinitionByIdentifier<SpiritDefinition>(spirit);
            Value(entry, "expansion", (aspect == null ? s.Expansion : AspectOf(s, aspect)?.Expansion) ?? "CoreGame"); Owner(entry, spirit, aspect);
            entry.Fields.AddRange(bodies);
            return entry;
        }

        private static IEnumerable<PowerElementOptionDefinition> Options(PowerDefinition power) => power.PowerElementOptionDefinitions ?? new PowerElementOptionDefinition[0];
        private static IEnumerable<ElementType> Needs(PowerElementOptionDefinition o) =>
            new[] { o.CostSun, o.CostMoon, o.CostFire, o.CostAir, o.CostWater, o.CostEarth, o.CostPlant, o.CostAnimal }.Select((n, i) => n > 0 ? i : -1).Where(i => i >= 0).Select(i => All[i]);
        private static readonly ElementType[] All = { ElementType.Sun, ElementType.Moon, ElementType.Fire, ElementType.Air, ElementType.Water, ElementType.Earth, ElementType.Plant, ElementType.Animal };

        private void Power(Entry entry, PowerDefinition power, IEnumerable<ElementType> elements)
        {
            Value(entry, "element", (elements ?? new ElementType[0]).Select(e => e.ToString()).DefaultIfEmpty("None").ToArray());
            Value(entry, "speed", power.Speed ? "Fast" : "Slow");
            Value(entry, "type", power.PowerType.ToString());
            Value(entry, "range", (power.RangeLandTypes ?? new LandType[0]).Select(l => l.ToString()).Concat(new[] { power.RangeDistance.HasValue ? "" : "None", power.RangeSacredSite ? "SacredSite" : "" }).Where(v => v != "").ToArray());
            Value(entry, "target", Targets(power.TargetType).ToArray());
            if (power.RangeDistance.HasValue) entry.Numbers["range"] = power.RangeDistance.Value;
        }

        // Whose unique card or innate power it is: a condition, a line under what was found, and words that may be in the query besides others
        private readonly Dictionary<string, Value> spirits = new Dictionary<string, Value>();
        private void Owner(Entry entry, string spirit, string aspect)
        {
            var s = DefinitionCache.FindDefinitionByIdentifier<SpiritDefinition>(spirit); var a = aspect == null ? null : AspectOf(s, aspect);
            if (!spirits.TryGetValue(spirit, out var value))
            {
                string title = Shown(s.Title), brief = Shown(s.ShortTitle);
                if (HasKorean && !title.Contains(brief)) brief = title;              // Earth alone is the element
                spirits[spirit] = value = new Value(spirit, brief, s.ShortTitle, title, s.Title);
                Condition.Spirit.Values = spirits.Values.OrderBy(v => v.Korean, StringComparer.Ordinal).ToArray();
            }
            Value(entry, "spirit", spirit);
            entry.Owner = value.Korean + (a == null ? "" : " (" + Shown(a.Title) + ")");
            entry.Around = Title(null, s.Title); if (a == null) return;
            entry.Around = new Field { Title = true, English = new Text(s.Title + " " + a.Title), Korean = entry.Around.Korean == null ? null : new Text(entry.Around.Korean.Shown + " " + Shown(a.Title)) };
        }

        internal static AspectDefinition AspectOf(SpiritDefinition spirit, string aspect) => spirit.AspectDefinitions?.FirstOrDefault(a => a.Identifier == aspect || a.Identifier == spirit.Identifier + "_" + aspect);

        private static IEnumerable<IEnumerable<string>> Texts(PowerDefinition power)
        {
            yield return One(power.CostToUse);
            yield return power.Body;
            yield return One(power.ConditionalTitle);
            yield return power.ConditionalBody;
            foreach (var o in Options(power)) yield return o.Body;
            yield return power.SetAsideBody;
        }

        internal static IEnumerable<string> Targets(TargetType type)
        {
            switch (type)
            {
                case TargetType.None: yield return "None"; yield break;
                case TargetType.AnySpirit: yield return "Spirit"; yield return "AnySpirit"; yield break;
                case TargetType.AnotherSpirit: yield return "Spirit"; yield return "AnotherSpirit"; yield break;
                case TargetType.You: yield return "Spirit"; yield return "Self"; yield break;
                case TargetType.TheEndlessDark: yield return "EndlessDark"; yield break;
            }
            yield return "Land";
            var name = type.ToString();
            if (type == TargetType.AnyLand || type == TargetType.TwoLands) yield return "AnyLand";
            if (type == TargetType.TwoLands) yield return "TwoLands";
            if (type == TargetType.NonWetland)
            {
                foreach (var land in Lands.Keys) if (land != "Wetland") yield return land;
                yield return "NoWetland"; yield break;
            }
            foreach (var land in Lands.Keys) if (name.Contains(land)) yield return land;
            if (name.StartsWith("Coastal", StringComparison.Ordinal)) yield return "Coastal";
            if (type == TargetType.Inland) yield return "Inland";
            if (name.Contains("NoBlight")) yield return "NoBlight"; else if (name.Contains("Blight")) yield return "Blight";
            if (type == TargetType.LandWithNoInvaders) { yield return "NoInvaders"; yield break; }
            if (type == TargetType.LandWithTwoDahan) yield return "TwoDahan";
            if (type == TargetType.LandWithTwoBeast) yield return "TwoBeast";
            foreach (var what in new[] { "Dahan", "Invaders", "Town", "City", "Beast", "Disease", "Strife", "Incarna", "Quake", "Deeps" }) if (name.Contains(what) && !name.Contains("Without")) yield return what;
        }

        public Entry Spirit(string identifier)
        {
            var d = DefinitionCache.FindDefinitionByIdentifier<SpiritDefinition>(identifier);
            var entry = new Entry { Id = identifier }; var bodies = new List<Field>();
            Title(entry, d.Title, own: true);
            Rules(entry, bodies, d.SpecialRuleDefinitions); Innates(entry, bodies, d.InnatePowerDefinitions); Uniques(entry, bodies, d.UniquePowerCardIdentifiers);
            entry.Fields.AddRange(bodies);
            Value(entry, "type", "Spirit"); Value(entry, "complexity", d.Complexity.ToString()); Value(entry, "expansion", d.Expansion ?? "CoreGame");
            return entry;
        }

        public Entry Aspect(string identifier, string aspect, Entry spirit)
        {
            var s = DefinitionCache.FindDefinitionByIdentifier<SpiritDefinition>(identifier);
            var d = AspectOf(s, aspect);
            if (d == null) return null;
            var entry = new Entry { Id = identifier + "_" + aspect, Around = spirit.Fields[0], OnlyWithWords = true }; var bodies = new List<Field>();
            Title(entry, d.Title, own: true);
            Rules(entry, bodies, d.SpecialRuleDefinitions); Innates(entry, bodies, d.InnatePowerDefinitions);
            Uniques(entry, bodies, (d.AdditionalUniquePowerCardIdentifiers ?? new string[0]).Concat(d.AdditionalMinorPowerCardIdentifiers ?? new string[0]));
            entry.Fields.AddRange(bodies);
            Value(entry, "type", "Aspect"); entry.Values["complexity"] = spirit.Values["complexity"]; Value(entry, "expansion", d.Expansion ?? "CoreGame");
            return entry;
        }

        private void Rules(Entry entry, List<Field> bodies, IEnumerable<SpecialRuleDefinition> rules)
        {
            foreach (var r in rules ?? new SpecialRuleDefinition[0]) Body(bodies, Title(entry, r.Title, HasKorean ? "특수 규칙" : "Special Rule"), r.Body);
        }

        private void Innates(Entry entry, List<Field> bodies, IEnumerable<PowerDefinition> powers)
        {
            foreach (var p in powers ?? new PowerDefinition[0]) Body(bodies, Title(entry, p.Title, HasKorean ? "내재 능력" : "Innate Power"), Texts(p).ToArray());
        }

        private void Uniques(Entry entry, List<Field> bodies, IEnumerable<string> cards)
        {
            foreach (var id in cards)
            {
                var card = DefinitionCache.FindDefinitionByIdentifier<PowerCardDefinition>(id);
                if (card != null) Body(bodies, Title(entry, card.Title, HasKorean ? "고유 능력" : "Unique Power"), Texts(card.PowerDefinition).ToArray());
            }
        }

        // ---- the line under a result: where it was found

        /// <summary>It is the name on the tile, or there were only conditions.</summary>
        public static bool Obvious(Found found) => found.Field == null || found.Field == found.Entry.Fields[0] && !found.Korean == (found.Field.Korean == null);

        /// <summary>First whose it is, or the title of the part it is in, unless that is the name on the tile. Then the words around it. Mark: the color of what was found.</summary>
        public static string Caption(Found found, string mark, int room)
        {
            var first = found.Entry.Owner == null ? "" : "<color=#B9A98C>" + found.Entry.Owner + "</color>";
            if (Obvious(found)) return first;
            if (first != "") first += "\n";
            if (found.Field.Title) return first + (found.Field.Label == null ? "" : found.Field.Label + ": ") + Marked(found.Text.Shown, found.Hit, mark, 0, found.Text.Shown.Length);
            var head = found.Field.Head;
            if (head != null && !head.Own) first = (head.Korean ?? head.English).Shown + "\n";
            var text = found.Text.Shown;
            int from = Math.Max(0, found.Hit.From - Math.Max(3, (room - (found.Hit.To - found.Hit.From)) / 3));
            // from the start of a word
            if (from > 0) { int space = text.IndexOf(' ', from); if (space >= 0 && space < found.Hit.From) from = space + 1; }
            int to = Math.Min(text.Length, Math.Max(from + room, found.Hit.To));
            return first + (from > 0 ? "…" : "") + Marked(text, found.Hit, mark, from, to) + (to < text.Length ? "…" : "");
        }

        /// <summary>In one line, of a card: the words before it in its sentence, then those behind it, as many as there is room for.</summary>
        public static string Line(Found found, string mark, Func<string, bool> fits)
        {
            if (Obvious(found)) return "";
            var text = found.Text.Shown; int from = found.Hit.From, to = found.Hit.To;
            string Say(int a, int b) => (a > 0 ? "…" : "") + Marked(text, found.Hit, mark, a, b) + (b < text.Length ? "…" : "");
            var all = Say(0, text.Length); if (fits(all)) return all;
            for (int i = from - 1; i >= 0 && text[i] != '.'; i--) if (i == 0 || text[i - 1] == ' ') { if (!fits(Say(i, to))) break; from = i; }
            for (int i = to + 1; i <= text.Length; i++) if (i == text.Length || text[i] == ' ') { if (!fits(Say(from, i))) break; to = i; }
            return Say(from, to);
        }

        private static string Marked(string text, Hit hit, string mark, int from, int to) =>
            text.Substring(from, hit.From - from) + "<color=" + mark + ">" + text.Substring(hit.From, hit.To - hit.From) + "</color>" + text.Substring(hit.To, to - hit.To);
    }
}
