using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Handelabra.SpiritIsland.Engine.Controller;

namespace SpiritIslandReplay
{
    /// Plays a tape without a screen, next to the game on the screen. It knows what the game should look like before every answer, also
    /// when the game on the screen has the rules of another version. It always comes from the start of a phase, as the tape has it, and never
    /// goes on from a game that was opened at another place: such a game is not always quite the same (Opens).
    public sealed class Shadow
    {
        const int Keep = 30;                   // states, for the way back
        const int Far = 12;                    // answers for which a game that was opened is tried

        /// An answer before which the game has rested.
        sealed class Place
        {
            public bool Saved;                 // the game itself saves here: nothing is half done, and a player can stop here
            public byte[] State;               // to open the game here. null: not kept
            public string Look;                // of the game that rests here (Seen)
            public bool? Opens;                // null: nobody has tried
        }

        /// A game that plays the tape, and the answer that comes next in it.
        sealed class Run { public Driver D; public int At; }

        readonly Tape _t;
        Run _here;
        Driver _d => _here.D;
        int _at { get => _here.At; set => _here.At = value; }
        int _want;                             // states before this answer are of no use to anyone
        byte[] _save; int _saved = -1;         // the last state the game has saved (null: nobody wanted it), and the answer that comes next there
        readonly Dictionary<int, Place> _been = new Dictionary<int, Place>();
        readonly Queue<int> _kept = new Queue<int>();
        Run _left;                             // the game before it was opened again where the players had done so
        Run _on; int _from;                    // the one that has gone on without that (Stays), and the first answer it did so at

        public Shadow(Tape t) { _t = t; Begin(); }

        int _phase = -1;                       // the phase the game was opened at last by nobody but this here, or -1
        readonly HashSet<int> _wrong = new HashSet<int>();   // the phases from which it did not get on

        void Begin() { _save = null; _saved = -1; _phase = -1; Play(_t.Start, false, 0, false); }
        /// players: they had opened it there, too (Driver.Players).
        void Open(byte[] game, int at, bool players) { _save = game; _saved = at; Play(game, true, at, players); }

        void Play(byte[] game, bool continuing, int at, bool players)
        {
            _here = Of(game, continuing, at, players);
            _d.OnSave = () => { _save = _at >= _want ? Driver.State(_d.GC) : null; _saved = _at; };
            _d.Begin();
            Rest();
        }

        Run Of(byte[] game, bool continuing, int at, bool players)
        {
            var r = new Run { At = at };
            r.D = new Driver(game, continuing, _t.With(() => r.At)) { Players = players };
            return r;
        }

        /// Everything that goes on without a player.
        void Rest()
        {
            while (_d.Advance()) { }
            if (!_been.TryGetValue(_at, out var here)) _been[_at] = here = new Place();
            // where the game was closed and opened again it does not stay
            here.Saved = _saved == _at && !(_at < _t.Steps.Count && _t.Steps[_at].Reload);
            here.Look = here.Look ?? Seen(_d);
            if (!here.Saved || _save == null || here.State != null) return;
            here.State = _save;
            _kept.Enqueue(_at);
            if (_kept.Count > Keep) _been[_kept.Dequeue()].State = null;
        }

        /// What the game looks like and what it asks, as a short key.
        static string Seen(Driver d)
        {
            var asked = d.Open().Select(a => a.GetType().Name).OrderBy(n => n, StringComparer.Ordinal);
            using (var h = MD5.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(Look.Of(d.GC.Game) + string.Join(" ", asked))));
        }

        void Next()
        {
            var s = _t.Steps[_at];
            if (s.Reload) { _left = _here; _left.D.OnSave = null; _phase = -1; Open(s.Game, _at + 1, true); return; }
            if (!Give(_here)) throw new InvalidOperationException($"answer {_at} has no question: {s.D}\n  open: {string.Join("\n        ", _d.Open().Select(x => x.GetType().Name + " " + x.ActivationString).Take(6))}");
            Rest();
        }

        /// Gives a game the next answer. false: it does not ask for it.
        bool Give(Run r)
        {
            var s = _t.Steps[r.At]; var a = s.Find(r.D);
            if (a == null) return false;
            s.Give(a);
            r.At++;
            r.D.Proceed(a);
            return true;
        }

        /// To the answer number step. The states from the answer number want on are wanted. The rules of some versions do not get on from every phase
        /// they are opened at, because not all they need then is kept with the game. Then it is opened at the one before.
        void Go(int step, int want)
        {
            _want = want; int last = _t.Phases.FindLastIndex(m => m.Step <= step); bool open = _at > step || last >= 0 && _t.Phases[last].Step > _at + 5;
            while (true)
            {
                try
                {
                    while (last >= 0 && _wrong.Contains(last)) last--;
                    if (open && last < 0) Begin(); else if (open) { _phase = last; Open(_t.Phases[last].Game, _t.Phases[last].Step, false); }
                    while (_at < step) Next();
                    return;
                }
                catch (Exception) when (_phase >= 0) { _wrong.Add(_phase); _phase = -1; open = true; }
            }
        }

        /// The state before the answer number step is given. saved: the game can be left there (Place.Saved).
        public byte[] Before(int step, out bool saved) { Go(step, step); saved = _been[step].Saved; return Driver.Pack(_d.GC.Game); }

        /// The order of all things there (Driver.Orders).
        public Dictionary<string, string[]> Order(int step) { Go(step, step); return Driver.Orders(_d.GC); }

        /// The state to open the game at the answer number step, or null: then there is none, or the game would not be the one that was played.
        public byte[] Open(int step)
        {
            _been.TryGetValue(step, out var place);
            if (place != null && (!place.Saved || place.Opens == false)) return null;
            if (place?.State == null)
            {
                if (_at == step) Begin();                                      // it was here, but nobody wanted the state then
                Go(step, step); place = _been[step];
                if (place.State == null) return null;
            }
            if (place.Opens == null) place.Opens = Try(step, place.State);
            return place.Opens == true ? place.State : null;
        }

        /// Whether the game goes on from there as it did. What was half done when it was saved is done first, one thing after the other. So it is
        /// played on until it is past that.
        bool Try(int step, byte[] state)
        {
            try
            {
                var r = Of(state, true, step, false);
                r.D.Begin();
                while (true)
                {
                    while (r.D.Advance()) { }
                    if (!_been.ContainsKey(r.At)) Go(r.At, _want);
                    if (Seen(r.D) != _been[r.At].Look) return false;
                    if (r.At >= _t.Steps.Count || _t.Steps[r.At].Reload) return true;
                    string type = _t.Steps[r.At].D.Type; if (_t.Steps[r.At].Find(r.D.Open(q => q.GetType().Name == type), true) == null) return false;
                    if (!r.D.GC.IsContinuingMidCoroutine || r.At - step >= Far) return true;
                    Give(r);
                }
            }
            catch (Exception) { return false; }
        }

        /// The players had opened the game again before they gave the answer after step: they had closed it, or taken something back. Whether a game
        /// that goes on there instead asks for all the answers up to the next such place or the end of the phase, and looks the same after each of
        /// them. Not everything is kept when a game is closed: a growth that was chosen, but of which nothing had been done yet, is forgotten and has
        /// to be chosen again. And what is taken back later need not be the same. opened: the answer at which the game on the screen was opened last.
        /// It may have gone on at the place before this one too. What the rules did themselves when the players opened it is done in it first.
        public bool Stays(int step, int opened)
        {
            var r = _on != null && _on.At == step && opened <= _from ? _on : null; int from = r != null ? _from : step;
            if (r == null) { if (_left == null || _left.At != step) Go(step, step); }
            Go(step + 1, step + 1);
            r = r ?? _left; _on = _left = null;
            int end = _t.Phases.Where(m => m.Step > step).Select(m => m.Step).DefaultIfEmpty(_t.Steps.Count).First();
            try
            {
                foreach (var a in Driver.Itself(r.D.Open(q => q is SpiritPhaseActivation g && !g.IsUndoActivation))) { r.D.Proceed(a); while (r.D.Advance()) { } }
                Driver.Order(r.D.GC, Driver.Orders(_d.GC));
                r.At++;
                Run opens = null;
                while (r.At < end && !_t.Steps[r.At].Reload)
                {
                    if (opens == null) { opens = Of(_t.Steps[step].Game, true, step + 1, true); opens.D.Begin(); while (opens.D.Advance()) { } }
                    foreach (var x in new[] { r, opens }) { if (!Give(x)) return false; while (x.D.Advance()) { } }
                    if (Look.Of(r.D.GC.Game) != Look.Of(opens.D.GC.Game)) return false;
                }
            }
            catch (Exception) { return false; }
            _on = r; _from = from;
            return true;
        }

        /// The first state from the answer number step on in which the game can be opened, and the answer that comes next there.
        /// null: there is none before the end.
        public byte[] Next(int step, out int next)
        {
            for (next = step; next <= _t.Steps.Count; next++) { var state = Open(next); if (state != null) return state; }
            return null;
        }

        /// The last state before the answer number step in which the game can be opened, and the answer that comes next there: at the latest the
        /// start of a phase. The way back ends at the start of the first one: then it is null.
        public byte[] Previous(int step, out int previous)
        {
            var phase = _t.Phases.LastOrDefault(m => m.Step < step);
            if (phase == null) { previous = -1; return null; }
            if (Enumerable.Range(phase.Step, step - phase.Step).Any(i => !_been.ContainsKey(i))) Go(step - 1, step - 8);     // it will be one of the last ones
            for (previous = step - 1; previous >= phase.Step; previous--) { var state = Open(previous); if (state != null) return state; }
            previous = phase.Step;
            return phase.Game;
        }
    }
}
