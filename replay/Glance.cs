using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// The rules keep which lands are next to each other until something about that changes, but not who had asked (IslandController._adjacencyCache, since 1.0.9280). For a preview on the
    /// screen an isolated land has no neighbours, and no lands are joined. So where the screen had asked first, the rules went by its answer: they left out a question, or a building. Nothing in
    /// the record tells that. This stands at the door to what they keep. It keeps out what the screen asks now, it tells where the screen may have asked before the rules did, and it
    /// puts there what the screen had been told where it did (Settings.Glanced).
    public sealed class Glance : IEqualityComparer<string>
    {
        /// The rules look up a land whose neighbours are not known since the last change, and it matters who asks.
        public sealed class Point
        {
            public string At;                  // the turn, the phase, how much was written down in it, the land, and how often that was so
            public int Period;                 // how often everything was forgotten before
            public bool Joined;                // lands are joined ('Open the Ways'), not only isolated
            public string Running;             // the screen has asked for all of them already, and was told this, or ""
            public string[] Own, ToPreview, ToOther;     // the lands that the rules have found out where they were the first, known after Settle, and those that a preview is told, and the others
            public string[] Told(string how) => how.StartsWith(Preview, StringComparison.Ordinal) ? ToPreview : ToOther;
            internal Glance Of;
            /// To be called before one looks at these two.
            public void Settle() { Of._inside = true; try { Of.Settle(); } finally { Of._inside = false; } }
        }
        /// What the screen had been told, when it was the first to ask: what a preview sees, or what those see who have no part in what is being done. Or the rules asked first. And the same for
        /// this land and all that follow until everything is forgotten.
        public const string Preview = "preview", Other = "other", Rules = "rules", All = " of all";

        static readonly FieldInfo Kept = typeof(IslandController).GetField("_adjacencyCache", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo Asks = typeof(IslandController).GetMethods().FirstOrDefault(m => m.Name.StartsWith("GetAdjacent", StringComparison.Ordinal) && m.GetParameters() is var p && p.Length > 3 && p[0].ParameterType == typeof(BaseController));
        const string Since = "";               // stands there from the first question on until everything is forgotten
        const int Room = 1000;                 // more than there can be: two for every land. The table must not grow while it is asked

        readonly GameController _gc; readonly Settings _settings;
        readonly Func<bool> _rules;            // whether it is the rules that ask, and not the screen or this library
        readonly Dictionary<string, List<LandController>> _kept;
        readonly Stack<string> _open = new Stack<string>();                          // what is being found out
        readonly HashSet<string> _aside = new HashSet<string>();                     // what was found out for the screen only
        readonly Dictionary<string, int> _times = new Dictionary<string, int>();     // the names of the points of this phase
        bool _inside;                          // it is this here that asks
        int _period; string _all = "";
        Point _last; string _lastKey;          // where the rules were the first to ask, until it is known what they have found out

        Glance(GameController gc, Settings settings, Func<bool> rules) { _gc = gc; _settings = settings; _rules = rules; _kept = new Dictionary<string, List<LandController>>(Room, this); }

        /// From now on for this game. To be called before it starts.
        public static void Watch(GameController gc, Settings settings, Func<bool> rules) { if (Kept != null && Asks != null) Kept.SetValue(gc.IslandController, new Glance(gc, settings, rules)._kept); }
        static Glance Of(GameController gc) => (Kept?.GetValue(gc.IslandController) as Dictionary<string, List<LandController>>)?.Comparer as Glance;

        public bool Equals(string one, string other) => string.Equals(one, other);
        /// The rules look a land up, and when it is not there they find it out and put it there. For both they need this number first.
        public int GetHashCode(string key)
        {
            if (!_inside && key != Since) { _inside = true; try { Asked(key); } finally { _inside = false; } }
            return key.GetHashCode();
        }

        void Asked(string key)
        {
            Settle();
            if (_open.Count > 0 && _open.Peek() == key) { _open.Pop(); return; }     // it is being put there
            if (_kept.ContainsKey(key)) { if (!_aside.Contains(key) || !_rules()) return; _aside.Remove(key); _kept.Remove(key); }
            if (!_kept.ContainsKey(Since)) { _open.Clear(); _aside.Clear(); _all = ""; _period++; _kept[Since] = null; }
            if (Matters(out bool joined))
            {
                List<LandController> preview = null, other = null;
                try { preview = Find(key, null, true); other = Find(key, _gc.SpiritControllers.First(), false); } catch (TargetInvocationException) { }      // that would be their own failure
                if (other != null && !preview.SequenceEqual(other))
                {
                    if (!_rules()) _aside.Add(key);
                    else
                    {
                        var point = new Point { At = Name(key), Period = _period, Joined = joined, Running = _all, ToPreview = Ids(preview), ToOther = Ids(other), Of = this }; string how = _settings.Glanced(point) ?? _all;
                        if (how.EndsWith(All, StringComparison.Ordinal)) _all = how;
                        if (how.StartsWith(Preview, StringComparison.Ordinal)) { _kept[key] = preview; return; }
                        if (how.StartsWith(Other, StringComparison.Ordinal)) { _kept[key] = other; return; }
                        _last = point; _lastKey = key;
                    }
                }
            }
            _open.Push(key);
        }

        /// They put it there after they have asked, and may have forgotten it since.
        void Settle()
        {
            if (_last == null || _open.Contains(_lastKey)) return;
            if (_kept.TryGetValue(_lastKey, out var own) && own != null) _last.Own = Ids(own);
            _last = null;
        }
        static string[] Ids(List<LandController> lands) => lands.Select(l => l.Identifier).ToArray();

        string Name(string key)
        {
            var all = _gc.Game.Journal.JournalEntries; int count = all.Count(), since = 0;
            // the player need not open a game again wherever it was opened when it was played, so that is not counted
            for (int i = count - 1; i >= 0 && all.ElementAt(i) is var e && !(e is ChangeStateJournalEntry); i--) if (!Record.IsOpening(e)) since++;
            string phase = $"{_gc.TurnIndex} {_gc.StateController?.GetType().Name} ", name = $"{phase}{since} {key}";
            if (_times.Count > 0 && !_times.Keys.First().StartsWith(phase, StringComparison.Ordinal)) _times.Clear();
            _times.TryGetValue(name, out int n); _times[name] = n + 1; return $"{name} {n}";
        }

        /// Whether it can matter who asks: a land is isolated, or some are joined.
        bool Matters(out bool joined)
        {
            joined = false; bool any = false;
            foreach (var c in _gc.FindControllersInList(AskType.AreLandsAdjacent) ?? new BaseController[0])
                if (c.Identifier != "FinderOfPathsUnseen") any = true; else if (c.GetPropertyString("TemporaryAdjacencyKey") != null) any = joined = true;
            return any;
        }

        /// What they find out for this one. Nothing is kept of it.
        List<LandController> Find(string key, BaseController source, bool preview)
        {
            int at = key.LastIndexOf('-'); Ask(_gc, source, _gc.FindLandController(key.Substring(0, at)), key.Substring(at + 1) == bool.TrueString, preview);
            var found = _kept[key]; _kept.Remove(key); return found;
        }
        /// Every version has asked for the neighbours of a land in its own way.
        internal static void Ask(GameController gc, BaseController source, LandController land, bool isolate, bool preview) =>
            Asks?.Invoke(gc.IslandController, Asks.GetParameters().Select((p, i) => i == 0 ? source : i == 1 ? land : p.Name == "includeOutOfPlayLands" ? true : p.Name == "shouldApplyIsolate" || p.Name == "isForInvaders" ? isolate :
                p.Name == "isForPreview" ? preview : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());

        // ---- a game that is opened again has forgotten it. The state to open it with has it, too (Driver.State)

        /// What they keep, and where this here is.
        public static string[] Memory(GameController gc)
        {
            var g = Of(gc); if (g == null || !g._kept.ContainsKey(Since)) return new string[0];
            return new[] { g._all, string.Join("\n", g._times.Select(t => t.Key + "\n" + t.Value)) }
                .Concat(g._kept.Where(k => k.Value != null && !g._aside.Contains(k.Key)).Select(k => string.Join(" ", new[] { k.Key }.Concat(k.Value.Select(l => l.Identifier))))).ToArray();
        }
        /// Puts it back into a game that was made from that state.
        public static void Remember(GameController gc, string[] memory)
        {
            var g = Of(gc); if (g == null) return;
            g._kept.Clear(); g._aside.Clear(); g._open.Clear(); g._times.Clear(); g._all = ""; g._last = null; if (memory.Length == 0) return;
            g._inside = true;
            try
            {
                g._kept[Since] = null; g._all = memory[0]; var times = memory[1].Split('\n'); for (int i = 0; i + 1 < times.Length; i += 2) g._times[times[i]] = int.Parse(times[i + 1]);
                foreach (string s in memory.Skip(2)) { var ids = s.Split(' '); var lands = ids.Skip(1).Select(id => gc.FindLandController(id)).ToList(); if (!lands.Contains(null)) g._kept[ids[0]] = lands; }
            }
            finally { g._inside = false; }
        }
    }
}
