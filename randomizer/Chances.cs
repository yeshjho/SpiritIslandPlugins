// What the player has set: a number from 0 to 100 for everything that can be drawn, with some decimals, so that a chance that is typed comes out as it is typed.
// Only what is not as it was at first is kept and written down, so what is new in the game has its chance as well.
//   spirits.keep  spirits.N      as many as there are / how likely N are        spirit.ID  aspect.SPIRIT_ASPECT (no ASPECT: without one)
//   map  board.ID                the thematic map in % / each board              extra  islands        one board more, an archipelago, in %
//   shape.N.CODE                 how N boards lie (Layouts), * for all others    advised               what the game advises against is left out
//   adversaries.N  adversary.ID  level.N                                         scenarios  scenario.ID   whether there is one, in % / which
//   fit  from  to                only these difficulties
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SpiritIslandRandomizer
{
    internal sealed class Chances
    {
        private readonly Dictionary<string, double> own = new Dictionary<string, double>();
        /// <summary>Counts up with every change.</summary>
        public int Version { get; private set; }

        public double this[string key]
        {
            get => own.TryGetValue(key, out double v) ? v : First(key);
            set { value = double.IsNaN(value) ? 0 : Math.Round(Math.Max(0, Math.Min(100, value)), 4); if (this[key] == value) return; if (value == First(key)) own.Remove(key); else own[key] = value; Version++; }
        }
        public bool Is(string key) => this[key] != 0;
        public void Set(string key, bool on) => this[key] = on ? 1 : 0;

        /// <summary>What everything is set to at first.</summary>
        public static int First(string key)
        {
            switch (key)
            {
                case "spirits.keep": case "advised": return 1;
                case "spirits.3": return 30;
                case "spirits.4": return 15;
                case "spirits.5": case "spirits.6": return 5;
                case "extra": case "islands": case "fit": return 0;
                case "from": return 4;
                case "to": return 7;
            }
            if (!key.StartsWith("shape.", StringComparison.Ordinal)) return 50;
            int n = key[6] - '0'; return Layouts.Shown(n).FirstOrDefault()?.Code == key.Substring(8) ? 50 : 0;        // the one that the game itself takes
        }

        public string Text
        {
            get => Write(own);
            set { own.Clear(); Version++; Change(value); }
        }
        private static string Write(IEnumerable<KeyValuePair<string, double>> some) => string.Join(";", some.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.ToString("0.####", CultureInfo.InvariantCulture)));
        /// <summary>What is not as it was: to send only that.</summary>
        public string Since(Chances before) => Write(own.Keys.Union(before.own.Keys).Where(k => this[k] != before[k]).Select(k => new KeyValuePair<string, double>(k, this[k])));
        public void Change(string some)
        {
            foreach (var part in (some ?? "").Split(';')) { int at = part.IndexOf('='); if (at > 0 && double.TryParse(part.Substring(at + 1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)) this[part.Substring(0, at)] = v; }
        }
    }

    /// <summary>Settings that have been given a name. One a line: the name, a tab, the settings.</summary>
    internal static class Presets
    {
        public static List<KeyValuePair<string, string>> Read(string text) => (text ?? "").Split('\n').Select(l => l.Split('\t')).Where(l => l.Length == 2 && l[0] != "").Select(l => new KeyValuePair<string, string>(l[0], l[1])).ToList();
        public static string Write(IEnumerable<KeyValuePair<string, string>> all) => string.Join("\n", all.Select(p => p.Key + "\t" + p.Value));
        /// <summary>A name as it can be kept.</summary>
        public static string Clean(string name) => string.Join(" ", (name ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
    }
}
