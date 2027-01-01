// What there is at the moment: what the lobby shows, who plays, what they own, and what is to stay as it is.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpiritIslandRandomizer
{
    /// <summary>A spirit of the game. Aspect: "" for none. Player: the number of the player in the room, 0 without one.</summary>
    internal sealed class Seat { public string Spirit, Aspect = ""; public int Player; public Seat Copy() => (Seat)MemberwiseClone(); }

    /// <summary>A game as the lobby has it, or as it is to become.</summary>
    internal sealed class Setup
    {
        public List<Seat> Seats = new List<Seat>();
        /// <summary>The board of each seat, and behind them the one without a spirit.</summary>
        public List<string> Boards = new List<string>();
        /// <summary>Sides that touch. Null: one board, or the thematic map, which has only one way to lie.</summary>
        public List<KeyValuePair<string, string>> Layout;
        public bool Thematic, Tokens; public string Adversary, Second, Scenario; public int Level, SecondLevel, Difficulty;
        public bool Extra => Boards.Count > Seats.Count;
        public bool Islands => Layout != null && Layout.Any(p => p.Key.EndsWith("3", StringComparison.Ordinal) && p.Value.EndsWith("3", StringComparison.Ordinal));
        public Setup Copy() { var s = (Setup)MemberwiseClone(); s.Seats = Seats.Select(x => x.Copy()).ToList(); s.Boards = Boards.ToList(); s.Layout = Layout?.ToList(); return s; }
    }

    /// <summary>Somebody who plays. Spirits: how many they have now.</summary>
    internal sealed class Person { public int Actor, Spirits; public string Name; public Func<Spirit, Aspect, bool> Can; }

    /// <summary>What stays as it is. One: single spirits.</summary>
    internal sealed class Locks
    {
        public const string All = "SMAC";                                                       // spirits, map, adversaries, scenario
        public bool Spirits, Map, Adversary, Scenario; public readonly HashSet<string> One = new HashSet<string>();
        public bool this[char what] { get => what == 'S' ? Spirits : what == 'M' ? Map : what == 'A' ? Adversary : Scenario; set { if (what == 'S') Spirits = value; else if (what == 'M') Map = value; else if (what == 'A') Adversary = value; else Scenario = value; } }
        /// <summary>The same, and everything but this: to draw only it again.</summary>
        public Locks But(char what) { var l = new Locks(); l.One.UnionWith(One); foreach (char c in All) l[c] = c != what; return l; }
        /// <summary>For an island that is being played on, where only the spirits change.</summary>
        public Locks Wave() { var l = But('S'); l.Spirits = Spirits; return l; }
        public string Text
        {
            get => string.Join(";", new[] { string.Concat(All.Where(c => this[c])) }.Concat(One.OrderBy(x => x, StringComparer.Ordinal)));
            set { var part = (value ?? "").Split(';'); foreach (char c in All) this[c] = part[0].IndexOf(c) >= 0; One.Clear(); One.UnionWith(part.Skip(1).Where(x => x != "")); }
        }
    }

    internal sealed class Situation
    {
        public Setup Now = new Setup(); public List<Person> People = new List<Person>(); public bool Room;
        /// <summary>Whether a board, an adversary or a scenario can be played.</summary>
        public Func<string, bool> Owned = id => true;
        /// <summary>Tokens: the game has those of the expansions in any case. Most: so many spirits.</summary>
        public bool Tokens, Extra, Islands, Two; public int Most = 6;
        /// <summary>Only the spirits can be drawn: the next ones for an island that is being played on. Next: how many the game wants then.</summary>
        public bool Wave; public int Next;
        /// <summary>So many spirits if their number stays. Nobody goes without one.</summary>
        public int Stay => Now.Seats.Count > 0 ? Math.Max(Now.Seats.Count, People.Count) : Next;
        public bool Can(Spirit spirit, Aspect aspect) => People.Any(p => p.Can(spirit, aspect));
    }
}
