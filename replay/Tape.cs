using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// Everything it takes to play a finished game again: its beginning, the answers, and the state at the start of every phase.
    public sealed class Tape
    {
        public string Version;                 // of the rules that found the answers
        public byte[] Start;                   // the game before anything happened
        public List<Rebuilder.Step> Steps = new List<Rebuilder.Step>();
        public List<Rebuilder.Mark> Phases = new List<Rebuilder.Mark>();
        public readonly List<Rebuilder.Mark> Turns = new List<Rebuilder.Mark>();    // the first phases of the turns
        public bool Complete;                  // the answers lead to the end of the record
        public int LastTurn;                   // of the recorded game
        public string Failure;
        public string[] Boards;                // those that were added on the way (Settings.Boards)
        /// Where the screen had asked before the rules did, and what it had been told (Settings.Glanced): how often the players had opened the game until then, and the name of the point.
        public Dictionary<string, string> Glimpses = new Dictionary<string, string>();
        public string[] Unseen = new string[0];     // the pieces that were only made for a preview (Settings.Unseen)

        public int ReachedTurn => Turns.Count == 0 ? 0 : Turns[Turns.Count - 1].Turn;

        /// The version of the rules this copy of the library belongs to.
        public static string Current => typeof(Game).Assembly.GetName().Version.ToString();

        /// Takes a while: a second or two, ten for a long game of several players. The game must have been played with these rules.
        public static Tape Make(byte[] finished, Action<float> progress, Func<bool> cancel, Action<int> vain = null)
        {
            var source = Driver.Unpack(finished);
            var t = new Tape { Version = Current, LastTurn = source.TurnIndex, Start = Driver.Pack(Rebuilder.Initial(source)) };
            var r = new Rebuilder(source);
            r.Cancel = () => { progress?.Invoke(r.Progress); vain?.Invoke(r.Vain); return cancel != null && cancel(); };
            t.Complete = r.Run(); t.Boards = Settings.Added(source.Journal.JournalEntries);
            t.Steps = r.Steps; t.Phases = r.Phases; t.Glimpses = r.Glimpses; t.Unseen = StandIns.Of(source); t.Failure = r.Failure;
            t.Number();
            return t;
        }

        void Number() { Turns.Clear(); foreach (var p in Phases) if (Turns.Count == 0 || Turns[Turns.Count - 1].Turn != p.Turn) Turns.Add(p); }

        /// What the screen decides for the rules, before the answer number at() is given. Here the answers tell.
        public Settings With(Func<int> at)
        {
            var all = new List<string>(); var begin = new List<int>();   // Step.Ways of all answers, and where those of each begin
            int of = -1, from = 0, next = 0, end = 0;                    // the next answer, its actions and those after them up to the next phase, and how far they are gone through
            bool Ways(GameAction a)
            {
                if (begin.Count == 0) { foreach (var s in Steps) { begin.Add(all.Count); if (s.Ways != null) all.AddRange(s.Ways); } begin.Add(all.Count); }
                int n = Math.Min(at(), Steps.Count);
                if (n != of)
                {
                    of = n; int last = n; while (last < Steps.Count && Steps[last].Phase == Steps[n].Phase) last++;
                    from = next = begin[n]; end = begin[Math.Min(last + 1, Steps.Count)];
                }
                string key = Settings.Key(a); int kind = key.IndexOf(' ', key.IndexOf(' ') + 1) + 1;
                // the same action, or with other rules, which may call it something else, the next one of its kind
                for (int length = int.MaxValue; ; length = kind)
                {
                    for (int k = 0; k < end - from; k++) { int i = from + (next - from + k) % (end - from); if (string.CompareOrdinal(all[i], 1, key, 0, length) == 0) { next = i + 1; return all[i][0] == '+'; } }
                    if (length == kind) return false;
                }
            }
            string Glanced(Glance.Point p) => Glimpses.Count > 0 && Glimpses.TryGetValue(Steps.Take(at()).Count(s => s.Reload) + " " + p.At, out var how) ? how : null;
            return new Settings { Ways = Ways, Glanced = Glanced, Near = a => Steps.Skip(at()).FirstOrDefault(s => !s.Reload)?.Find(new[] { a }) != null, Boards = Boards, Unseen = new HashSet<string>(Unseen) };
        }

        // ---- as bytes: the only form that every copy of the library understands

        public byte[] ToBytes()
        {
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                void Text(string s) { w.Write(s != null); if (s != null) w.Write(s); }
                void Texts(string[] l) { w.Write(l.Length); foreach (var s in l) w.Write(s); }
                void Bytes(byte[] b) { w.Write(b == null ? -1 : b.Length); if (b != null) w.Write(b); }
                Text(Version); w.Write(Complete); w.Write(LastTurn); Text(Failure); Bytes(Start); Texts(Boards);
                w.Write(Steps.Count);
                foreach (var s in Steps)
                {
                    w.Write(s.Reload); w.Write(s.Phase); Texts(s.Ways ?? new string[0]);
                    if (s.Reload) Bytes(s.Game); else { Text(s.D.Type); Text(s.D.Key); Text(s.D.Kind); Texts(s.D.A); Texts(s.D.B); Text(s.D.Extra); Texts(s.Seen ?? new string[0]); w.Write(s.Nth); w.Write(s.Alike); }
                }
                w.Write(Phases.Count);
                foreach (var p in Phases) { w.Write(p.Turn); Text(p.Phase); w.Write(p.Step); Bytes(p.Game); }
                w.Write(Glimpses.Count); foreach (var g in Glimpses) { Text(g.Key); Text(g.Value); }
                Texts(Unseen);
                w.Flush();
                return m.ToArray();
            }
        }

        public static Tape From(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                string Text() => r.ReadBoolean() ? r.ReadString() : null;
                string[] Texts() { var l = new string[r.ReadInt32()]; for (int i = 0; i < l.Length; i++) l[i] = r.ReadString(); return l; }
                byte[] Bytes() { int n = r.ReadInt32(); return n < 0 ? null : r.ReadBytes(n); }
                var t = new Tape { Version = Text(), Complete = r.ReadBoolean(), LastTurn = r.ReadInt32(), Failure = Text(), Start = Bytes(), Boards = Texts() };
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var s = new Rebuilder.Step { Reload = r.ReadBoolean(), Phase = r.ReadInt32(), Ways = Texts() }; if (s.Ways.Length == 0) s.Ways = null;
                    if (s.Reload) s.Game = Bytes();
                    else { s.D = new Decision { Type = Text(), Key = Text(), Kind = Text(), A = Texts(), B = Texts(), Extra = Text() }; s.Seen = Texts(); if (s.Seen.Length == 0) s.Seen = null; s.Nth = r.ReadInt32(); s.Alike = r.ReadInt32(); }
                    t.Steps.Add(s);
                }
                for (int n = r.ReadInt32(); n > 0; n--) t.Phases.Add(new Rebuilder.Mark { Turn = r.ReadInt32(), Phase = Text(), Step = r.ReadInt32(), Game = Bytes() });
                for (int n = r.BaseStream.Position < bytes.Length ? r.ReadInt32() : 0; n > 0; n--) t.Glimpses.Add(Text(), Text());      // up to 1.0.0 there were none
                if (r.BaseStream.Position < bytes.Length) t.Unseen = Texts();
                t.Number();
                return t;
            }
        }
    }
}
