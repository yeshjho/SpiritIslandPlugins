using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    public sealed class Divergence : Exception { public Divergence(string m) : base(m) { } }

    /// Finds the decisions of a finished game again: at every question it gives the possible answers to the game's own rules
    /// and keeps the one that makes them write exactly what the journal says. When that fails later, it goes back to an
    /// earlier question that had another possible answer.
    public sealed partial class Rebuilder
    {
        /// An answer, or (Reload) the point where the game was closed and opened again, with the state it was opened with.
        public sealed partial class Step
        {
            public Decision D; public string[] Seen; public int Nth, Alike; public bool Reload; public byte[] Game; public int Phase; public Step Before; public int Count;
            /// The actions since the answer before this one at which Finder of Paths Unseen may be asked about 'Open the Ways' (Settings.Key), and before each
            /// of them whether that was on ("+") or not ("-"). The name of the question does not always tell to which action it belongs.
            public string[] Ways;
            /// The furthest entry that no line with this answer could explain so far, and by what the last of them failed there (Fall, Lists).
            internal int Stuck, Fell; internal Other Other;
        }
        sealed class Way { public string At; public Way Before; }
        /// The state of the game where a phase begins and the game itself saves it, before the answer number Step. Phase: the game's name for it.
        public sealed class Mark
        {
            public int Turn, Step; public string Phase; public Mark Before; byte[] _game; Task<byte[]> _later;
            public byte[] Game { get { if (_later != null) { _game = _later.Result; _later = null; } return _game; } set { _game = value; _later = null; } }
            /// It is still being written down.
            public Task<byte[]> Later { set { _later = value; } }
        }

        sealed class Save { public byte[] Game; public int Mine; }
        /// Where a line went another way than the one that failed: before which entry, with which answer, and whether it got further than any before it.
        sealed class Turn { public Turn From; public Step At; public int Next; public string Answer; public bool Good; }
        /// Where the screen had asked before the rules did, up to here, and what it had been told (Settings.Glanced).
        sealed class Glimpse
        {
            public string At, How; public Glimpse Before;
            /// A guess: all guesses of its kind for the same stretch between two times when everything is forgotten have this name. Whole: it is all of them at once.
            public string Group; public bool Whole;
            /// And for each land it is about, the neighbours without it and with it: so many of these, from there on.
            public List<(string[] Without, string[] With)> Lands; public int First, Count;
        }
        /// What became of a line. Dead: none of the answers fits there. Unasked: and what is asked there is what an isolated land keeps, which nobody was asked in the recorded game.
        sealed class Fate { public bool Dead, Unasked; }
        /// One way the game may have gone, up to a certain point.
        sealed class Line
        {
            public bool[] Done; public int From, Mine, Phase, Explained, Skips, Odd; public Step Last; public Mark Phases; public Save Saved; public int Idle, Far, SavedAt = -1; public Turn Turn; public Dictionary<string, string> Names, Back; public Way Ways;
            public Glimpse Glimpses; public int Opens; public readonly Fate Fate = new Fate();
            // for a record that keeps silent about openings: the line before the last answer and that answer, or the saves since then
            public Line Prior; public Decision By; public List<(byte[] Game, Line Was)> Saves;
            /// Nobody comes back to it.
            public void Forget() { Prior = null; Saves = null; }

            // A copy of the game costs as much as half an answer, and hardly any is ever needed. So most lines give their game to the next one, and
            // when somebody comes back to one of them, the answers since the last game that was kept are given once more.
            readonly Rebuilder _by; Driver _d;
            public Line(Rebuilder by) { _by = by; }
            public Driver D { get => _d ?? (_d = _by.Restore(this)); set => _d = value; }
            public bool Has => _d != null;
            public Driver Take() { var d = D; if (_by._r.Silent) _ = Half; _d = null; return d; }
            /// How it came here: from this line, by this answer, or because the game was opened with this state (null: the beginning).
            public Line Before; public Decision Answer; public byte[] Opened;
            /// The growths that were begun here and are not through.
            public List<string> Half => _half ?? (_half = D.GC.Activations.OfType<SpiritPhaseActivation>().Where(a => !a.IsUndoActivation && a.GrowthOptionController.HasGrowthOptionBeenUsed() && !a.GrowthOptionController.HasGrowthOptionFinished()).Select(a => Decision.Growth(a.ActivationString)).ToList());
            List<string> _half;
            /// How many answers it is away from the last game that was kept on the way, and how often somebody left from here.
            public int Since, Left;

            /// Without the game. opened: it goes on where the game is opened with this state.
            public Line Copy(byte[] opened = null) => new Line(_by) { Before = opened == null ? null : this, Opened = opened, Done = (bool[])Done.Clone(), From = From, Mine = Mine, Phase = Phase, Explained = Explained, Skips = Skips, Odd = Odd, Last = Last, Phases = Phases, Saved = Saved, Turn = Turn, Idle = Idle, Far = Far, SavedAt = SavedAt, Names = Names, Back = Back, Ways = Ways, Glimpses = Glimpses, Opens = Opens };
        }
        sealed class Fork
        {
            public Line At; public List<Decision> Options; public int Now, Explained, Next, Ahead, Id;
            /// Which lands were joined is not written down, and it can take long until it shows.
            public bool Silent => Options[0].Type == nameof(SetAdjacencyActivation) && !Options[0].OfLand;
            /// Nothing tells where the blight went.
            public bool Unsaid => Options.Any(o => o.Unsaid);
            /// Which neighbours a land keeps only matters for one action.
            public bool Short => Options[0].OfLand;
            string _land;
            /// That land.
            public string Land => _land ?? (_land = Short ? Options[0].Key.Split('-').FirstOrDefault(Lands.IsMatch) ?? "" : "");
        }
        /// The same answer again, but the screen had asked for neighbours before the rules did. At: the line before it. To: what became of the line it led to, or null when it did not fit.
        /// Fell: what the line with this answer (By) could not explain in the end (Fall), or 0 as long as that is not known. Way: the next guess that is worth a try then. Sure: with that guess
        /// the question it failed by would be about the lands that are recorded (Other, At).
        sealed class Hidden
        {
            public Line At; public Decision D; public List<Glimpse> Ways; public int Next, Id, Less; public Fate To; public bool Joined; public Step By; public int Fell, Stuck; public Glimpse Way; public bool Sure; public Other Other;
            public readonly Dictionary<int, HashSet<Glimpse>> Tried = new Dictionary<int, HashSet<Glimpse>>();
            public int Now => Tried.TryGetValue(Fell, out var t) ? t.Count : 0;
        }
        const int Reach = 40;     // so many entries may be explained before the one that comes next. Several players act at the same time, but in the games that were found again it was 6 at most

        public readonly Game Source;
        readonly Record _r;
        readonly int _n;
        readonly List<Fork> _forks = new List<Fork>(); readonly List<Hidden> _hidden = new List<Hidden>();
        Line _l; Exception _late;
        /// Where the game has saved itself since the last answer, and what was explained until then. Only when the record keeps silent about openings.
        List<(byte[] Game, Line Was)> _saves;

        public List<Step> Steps = new List<Step>();
        public List<Mark> Phases = new List<Mark>();
        public Dictionary<string, string> Glimpses = new Dictionary<string, string>();
        /// How much of the record is explained, from 0 to 1.
        public float Progress => _n == 0 ? 1f : _reach / (float)_n;
        /// Gives up when so many answers in a row have led no further: ten times as many as in any game that was found (Worked). A clock would make it depend on the computer.
        public int Patience = 10000;
        /// How many did in vain at most before one of them led further.
        public int Worked;
        int _reach, _since;
        /// How many answers in a row have led no further.
        public int Vain => Tried - _since;
        /// How often it was tried that the screen had asked first.
        public int Glimpsed;
        public string Failure; public int Best, Tries, Copies, Far; public double Seconds; public Game Final;
        public List<string> BestLog = new List<string>();
        public Action<string> Trace, TraceAll;
        public Func<bool> Cancel;

        public Rebuilder(Game source)
        {
            Source = source; _r = new Record(source); _n = _r.Entries.Length;
            _settings = new Settings { Ways = AskWays, Glanced = Glanced, Boards = Settings.Added(_r.Entries), Unseen = new HashSet<string>(StandIns.Of(source)) };
        }
        readonly Settings _settings;

        public static Game Initial(Game s)
        {
            var aspects = s.Spirits.Where(x => x.Aspect != null).ToDictionary(x => x.Identifier, x => x.Aspect.Identifier);
            var progression = s.Spirits.Where(x => x.SpiritUsesPowerProgression).Select(x => x.Identifier).ToList();
            var g = Older.Begin(s, progression, aspects);
            // how far apart the parts of an archipelago lie, and which way they are turned, is up to the players and kept in the game
            void Take(BaseModel to, BaseModel from, string name) { if (from?.GetPropertyInt(name) is int value) to.SetPropertyInt(name, value); }
            Take(g.Island, s.Island, "ViewArchipelagoSpacingPower");
            foreach (var b in g.Island.IslandBoards) Take(b, s.Island.IslandBoards.FirstOrDefault(x => x.Identifier == b.Identifier), "ViewArchipelagoAngleAdjustment");
            return g;
        }

        // ---- comparing with the record

        /// The end of the part of the record in which the order may differ (several players act at the same time).
        int End() { for (int i = _l.From; i < _n; i++) if ((_r.IsPhase[i] || _r.IsStart[i]) && !_l.Done[i]) return i; return _n; }
        /// Where the phase ends. The game may have been closed and opened again before that, even in the middle of an action: cards that were laid open are
        /// saved at once. What was chosen before is then written down only after the game was opened again.
        int Phase() { for (int i = _l.From; i < _n; i++) if (_r.IsPhase[i] && !_l.Done[i]) return i; return _n; }
        /// The next entry that has to be explained.
        int First() { while (_l.From < _n && _l.Done[_l.From]) _l.From++; return _l.From; }
        string Show(int i) => i >= _n ? "(end)" : $"#{i} T{_r.Entries[i].TurnIndex} {_r.Sig[i]}";

        /// Something came in another order than in the record, or a little different.
        void Skip() { _l.Skips++; if (_even < 0) _even = _l.Explained; }
        int _even;   // how much was explained when that happened for the first time after the last answer, or -1

        void Compare() { InCompare.Start(); try { CompareNew(); } finally { InCompare.Stop(); } }
        void CompareNew()
        {
            var all = _l.D.GC.Game.Journal.JournalEntries;
            int n = all.Count();
            if (n == _l.Mine) return;
            foreach (var e in all.Skip(_l.Mine).ToList())
            {
                _l.Mine++;
                _r.Anew = false; string s = _r.Signature(e, _l.Names);
                int from = First(), end = End(), hit = -1; bool near = false;
                bool wall = e is ChangeStateJournalEntry || e is UseActivationJournalEntry u && u.ActivationType == nameof(StartOfGameActivation);
                if (wall)
                {
                    if (end < _n && _r.Sig[end] == s && from == end) hit = end;
                }
                else
                {
                    // equal pieces may have changed places, see Near. What comes next is looked at first: the piece that is named there may turn up later, too
                    HashSet<string> named = null; Func<HashSet<string>> pieces = () => named ?? (named = Pieces());
                    if (_r.Silent && from < end && _r.Sig[from] != s && _r.Near(from, e, _l.Names, pieces, Alike, out var equal) && equal != null) { hit = from; Swap(equal); TraceAll?.Invoke($"    {string.Join(", ", equal.Select(x => x.Mine + " is " + x.Theirs))}"); }
                    if (hit < 0 && from < end && _r.Sig[from] == s) hit = from; else if (hit < 0) end = Till(e, from, end);
                    for (int i = from; i < end && hit < 0; i++) if (!_l.Done[i] && _r.Sig[i] == s) hit = i;
                    if (hit < 0) for (int i = from, k = 0; i < end && k < 12; i++) if (!_l.Done[i]) { k++; if (_r.Near(i, e, _l.Names, pieces, Alike, out var swap)) { hit = i; near = !_r.Fewer; if (_r.Fewer) _l.Odd++; if (swap != null) Swap(swap); break; } }
                }
                if (hit < 0)
                {
                    if (from == _n) continue;
                    throw new Divergence($"extra {s}\n   recorded {Show(First())}");
                }
                if (hit > from || near) Skip();
                _hits.Add((hit, e as UseActivationJournalEntry));
                _l.Done[hit] = true; _l.Explained++;
                if (_r.WasAnew[hit] && !_r.Anew) _l.Odd++;
                if (_r.IsPhase[hit]) _l.Phase++;
            }
        }

        /// What an action does is written down before its end. So what it does while it is on is not found behind the recorded end of it, even if another use of
        /// the same card or growth has written down the same there.
        int Till(JournalEntry e, int from, int end)
        {
            string of = null;
            for (int i = from; i < end; i++)
            {
                int b = _r.Begin[i]; if (b < 0 || _l.Done[i] || !_l.Done[b]) continue;
                if (of == null && (of = _r.From(e, _l.Names)) == "") return end;
                if (_r.From(_r.Entries[i]) == of) return e is FinishRuleActionJournalEntry ? i + 1 : i;
            }
            return end;
        }

        void Swap(List<(string Mine, string Theirs)> l)
        {
            var n = _l.Names == null ? new Dictionary<string, string>() : new Dictionary<string, string>(_l.Names);
            string Back(string named) { foreach (var k in n) if (k.Value == named) return k.Key; return named; }
            foreach (var (mine, theirs) in l)
            {
                string a = Back(mine), b = Back(theirs);
                if ((n.TryGetValue(a, out var now) ? now : a) == theirs) continue;
                n[a] = theirs; n[b] = mine;
            }
            _l.Names = n; _l.Back = n.GroupBy(k => k.Value).ToDictionary(k => k.Key, k => k.First().Key);
            TraceAll?.Invoke($"  {_l.Explained} other names: {string.Join(" ", l.Select(x => x.Mine + "=" + x.Theirs))}");
        }
        /// The name a recorded piece has in the game that is played now.
        string Mine(string recorded) => Record.Rename(recorded, _l.Back);

        void OnSave()
        {
            if (_late != null) return;
            try
            {
                Compare();
                int f = First();
                _l.SavedAt = _l.Mine;
                var gc = _l.D.GC; int turn = gc.TurnIndex; string phase = gc.StateController?.Title; var last = _l.Phases;
                // HasSavedThisState: this save is not the one with which a part of a phase begins
                if (phase != null && !gc.HasSavedThisState && (last == null || last.Turn != turn || last.Phase != phase)) _l.Phases = new Mark { Turn = turn, Phase = phase, Step = _l.Last?.Count ?? 0, Later = _restoring ? null : Driver.Later(gc), Before = last };
                if (f < _n && _r.IsStart[f]) _l.Saved = new Save { Game = Driver.Pack(_l.D.GC.Game), Mine = _l.Mine };
                _saves?.Add((Driver.Pack(gc.Game), _l.Copy()));
            }
            catch (Divergence e) { _late = e; }
        }
        /// The question about 'Open the Ways' is on when the next that somebody answered is this one, and it belongs to this action or to one that is not over: until it
        /// is answered nothing else can be, except what an isolated land keeps for the same action.
        bool AskWays(GameAction a) { bool on = Asked(a); _l.Ways = new Way { At = (on ? "+" : "-") + Settings.Key(a), Before = _l.Ways }; return on; }
        bool Asked(GameAction a)
        {
            // the answer before this one may have been written down just now
            if (_late == null) try { Compare(); } catch (Divergence e) { _late = e; }
            Func<string, bool> asked = Settings.Asked(a), same = Settings.Asked(a, true); int wall = End();
            for (int i = _l.From, p = Phase(); i < p; i++)
            {
                var u = _r.Use[i]; if (_l.Done[i] || u == null || _r.IsStart[i]) continue;
                if (Record.IsWays(u)) return (i >= wall ? same : asked)(Mine(u.ActivationInstanceIdentifier));
                if (u.ActivationType != nameof(SetAdjacencyActivation)) return false;
            }
            return false;
        }
        /// What the screen had been told here, as far as it is known, or else a point to come back to (Hide).
        string Glanced(Glance.Point p)
        {
            p.At = _l.Opens + " " + p.At;
            for (var g = _l.Glimpses; g != null; g = g.Before) if (g.At == p.At) return g.How;
            _points.Add(p); return null;
        }
        readonly List<Glance.Point> _points = new List<Glance.Point>();   // those since the last answer
        readonly Dictionary<string, string[]> _own = new Dictionary<string, string[]>();   // what the rules have found out at all points where they were the first
        void Check() { if (_late != null) { var e = _late; _late = null; throw e; } Compare(); }

        // ---- playing

        void Launch(Game g, bool continuing) { _late = null; _l.D = new Driver(g, continuing, _settings) { OnSave = OnSave, Players = continuing }; _l.D.Begin(); Check(); }

        void Add(Step s)
        {
            s.Before = _l.Last; s.Count = (_l.Last?.Count ?? 0) + 1; s.Phase = _l.Phase; _l.Last = s; if (s.Reload) _l.Opens++;
            if (_l.Ways == null) return;
            var ways = new List<string>(); for (var w = _l.Ways; w != null; w = w.Before) ways.Add(w.At);
            ways.Reverse(); s.Ways = ways.ToArray(); _l.Ways = null;
        }

        /// The game was closed and opened again here (or the player took something back).
        bool Reload()
        {
            int f = First();
            if (_l.Saved == null || f >= _n || !_r.IsStart[f]) return false;
            var s = _l.Saved; _l.Saved = null; _l.Mine = s.Mine;
            Add(new Step { Reload = true, Game = s.Game });
            Launch(Driver.Unpack(s.Game), true);
            return true;
        }

        void Give(Decision d)
        {
            if (d.Kind == "reload")
            {
                var now = Driver.Pack(_l.D.GC.Game);
                Add(new Step { Reload = true, Game = now });
                Launch(Driver.Unpack(now), true);
                return;
            }
            var alike = d.Alike(_l.D); var a = d.Find(alike) ?? throw new Divergence("the question is gone: " + d);
            d.Give(a);
            if (!a.IsReadyToProceed()) throw new Divergence("not accepted: " + d);
            Add(new Step { D = d, Seen = Step.See(d, _l.D.GC), Nth = alike.IndexOf(a), Alike = alike.Count });
            _l.D.Proceed(a);
            Check();
        }

        /// Goes on until a player has to answer. False when the game is over.
        bool ToQuestion()
        {
            while (true)
            {
                try
                {
                    while (true)
                    {
                        if (_l.D.GC.IsGameOver) { int f = First(); if (f < _n) throw new Divergence("the game is over before " + Show(f)); return false; }
                        int b = First();
                        if (b >= _n) return false;          // everything is explained: a game that was left in the middle
                        if (b < _n && _r.IsStart[b] && _l.Saved != null) { if (Reload()) continue; }
                        if (!_l.D.Advance()) return true;
                        Check();
                    }
                }
                catch (Divergence) { _late = null; if (!Reload()) throw; }
            }
        }

        static bool Expected(Exception e) => e is Divergence || e is InvalidOperationException || e is System.Reflection.TargetInvocationException || e is NullReferenceException || e is ArgumentException || e is KeyNotFoundException;
        static string Why(Exception e) => e is Divergence ? e.Message : e.GetType().Name + " " + (e.InnerException ?? e).Message + " " + (e.InnerException ?? e).StackTrace?.Split('\n').FirstOrDefault();

        public int Tried; public readonly Stopwatch InCopy = new Stopwatch(), InOptions = new Stopwatch(), InCompare = new Stopwatch(), InGive = new Stopwatch(), InNext = new Stopwatch();
        /// A line that goes on from this one, with a copy of its game.
        Line Branch(Line l) => Next(l, true);
        Line Next(Line l, bool keep)
        {
            var t = l.Copy(); t.Before = l; l.Left++;
            if (!keep) { t.D = l.Take(); t.Since = l.Since + 1; return t; }
            var d = l.D; Copies++; InCopy.Start(); try { t.D = Cloner.Clone(d, this); } finally { InCopy.Stop(); }
            t.Since = 1; Keep(l); return t;
        }

        const int Games = 16, Apart = 48;      // so many are kept at the same time, and no more answers lie between two of them
        const double Cost = 2;                 // a copy takes as long as two answers
        readonly List<Line> _kept = new List<Line>();
        /// Its game stays for those who come back. Of too many the one goes that others are nearest to, seen from the newest.
        void Keep(Line l)
        {
            if (_kept.Contains(l)) return;
            _kept.RemoveAll(k => !k.Has); _kept.Add(l); if (_kept.Count <= Games) return;
            int At(Line k) => k.Last?.Count ?? 0;
            var all = _kept.OrderBy(At).ToList(); int now = At(l), worst = -1; double least = double.MaxValue;
            for (int i = 1; i < all.Count; i++) if (all[i] != l) { double w = (At(i + 1 < all.Count ? all[i + 1] : all[i]) - At(all[i - 1]) + 1) / (double)(Math.Abs(now - At(all[i])) + 8); if (w < least) { least = w; worst = i; } }
            all[worst].D = null; _kept.Remove(all[worst]);
        }

        // whether somebody comes back to a question after its first answer, for every kind of answer: how often it was given first, and how often another one had to be
        readonly Dictionary<string, (int Given, int Other)> _turns = new Dictionary<string, (int, int)>();
        static string Kind(Decision d) => d.Type + d.Kind;
        /// Whether it is cheaper to keep the game here than to play up to here again with this chance.
        bool Pays(Line l, Decision d) { _turns.TryGetValue(Kind(d), out var t); return l.Since >= Apart || (t.Other + 0.3) / (t.Given + 1) * (l.Since + Cost) > Cost; }

        public int Restores; public readonly Stopwatch InRestore = new Stopwatch(); bool _restoring;
        /// The game of a line that has none any more: as it was, because the rules do the same with the same answers.
        Driver Restore(Line l)
        {
            Restores++; InRestore.Start();
            var way = new List<Line>(); var from = l; while (!from.Has && from.Answer != null) { way.Add(from); from = from.Before; }
            var was = (_l, _late, _even, _saves, Hits: _hits.ToList(), _r.Anew); _restoring = true; _saves = null;
            try
            {
                Driver d;
                if (from.Has) { Copies++; InCopy.Start(); d = Cloner.Clone(from.D, this); InCopy.Stop(); }
                else { var t = from.Before?.Copy() ?? new Line(this) { Done = new bool[_n] }; t.Glimpses = from.Glimpses; Open(t, from.Opened); d = t.D; }
                for (int i = way.Count - 1; i >= 0; i--)
                {
                    var t = way[i].Before.Copy(); t.Glimpses = way[i].Glimpses; t.D = d; bool ok = Try(t, way[i].Answer, out string why);
                    if (!ok || t.Mine != way[i].Mine || t.Explained != way[i].Explained) throw new InvalidOperationException($"played again it went another way: {why ?? $"{t.Mine} entries, {t.Explained} explained, not {way[i].Mine} and {way[i].Explained}"} <- {way[i].Answer}");
                    d = t.D;
                }
                Keep(l); return d;
            }
            finally { (_l, _late, _even, _saves) = (was._l, was._late, was._even, was._saves); _hits.Clear(); _hits.AddRange(was.Hits); _r.Anew = was.Anew; _restoring = false; InRestore.Stop(); }
        }
        /// Opens the game with this state (null: from the beginning) and goes on to the first question.
        void Open(Line l, byte[] state)
        {
            _l = l; _late = null; _even = -1;
            if (state == null) Launch(Initial(Source), false); else { Add(new Step { Reload = true, Game = state }); Launch(Driver.Unpack(state), true); }
            ToQuestion();
        }

        bool Try(Line l, Decision d, out string why)
        {
            _l = l; l.Answer = d; _late = null; why = null; _even = -1; _hits.Clear(); _points.Clear(); int e0 = l.Explained;
            if (_r.Silent) _was = Lying();
            Tried++; InGive.Start();
            try { try { Give(d); } catch (Divergence) { _late = null; if (!Reload()) throw; } finally { InGive.Stop(); } InNext.Start(); try { ToQuestion(); } finally { InNext.Stop(); } if (l.Explained > e0) l.Idle = 0; else if (++l.Idle > 40) throw new Divergence("nothing happens any more"); return true; }
            catch (Exception e) when (Expected(e)) { why = Why(e); return false; }
        }

        readonly List<(int At, UseActivationJournalEntry Use)> _hits = new List<(int, UseActivationJournalEntry)>();   // what the last answer explained, in the order in which it came here
        /// Whether what came before the entry of this answer itself is what was recorded before it, in whatever order, and what came after it, after it.
        /// Never for an opening, which has no entry of its own here.
        bool Around(Decision d)
        {
            int own = _hits.FindIndex(h => h.Use != null && h.Use.ActivationType == d.Type && _r.Name(h.Use.ActivationInstanceIdentifier) == _r.Name(d.Key));
            return own >= 0 && _hits.Take(own).All(h => h.At < _hits[own].At) && _hits.Skip(own + 1).All(h => h.At > _hits[own].At);
        }

        /// Where the game saves itself on the way from there to the next question.
        List<(byte[] Game, Line Was)> Saves(Line cur, Decision d, Glimpse with = null) { var l = Branch(cur); l.Glimpses = with ?? l.Glimpses; _saves = new List<(byte[], Line)>(); Try(l, d, out _); var r = _saves; _saves = null; return r; }

        /// The last answer led somewhere else than in the recorded game, or in another order. Its players may have closed the game before it was
        /// through, or taken something back, and it went on from where it had saved itself. Gives the line that does so and goes on as recorded for
        /// longer than explained, or null. No version before 3.4.1 has written that down.
        Line Opened(List<(byte[] Game, Line Was)> saves, int explained, int skips, int deep = 1)
        {
            for (int i = saves.Count - 1; i >= 0; i--)
            {
                var (game, l) = saves[i]; if (l.Skips > skips) continue;
                bool ok; l = l.Copy(game); _saves = new List<(byte[], Line)>();
                try { Open(l, game); ok = true; }
                catch (Exception e) when (Expected(e)) { ok = false; }
                var more = _saves; _saves = null; int even = _even < 0 ? l.Explained : _even;
                TraceAll?.Invoke($"    opened at save {i + 1} of {saves.Count} ({l.Last.Count} steps): {(ok ? "ok" : "went wrong")}, explained {l.Explained}, even {even}, wanted {explained}, {more.Count} saves");
                if (ok && l.Skips <= skips && l.Explained > explained) { l.Saves = more; return l; }
                if (ok && GoesOn(l, explained, skips) is Line on) return on;
                if (deep < 4 && even > explained && Opened(more, even, skips, deep + 1) is Line further) return further;
            }
            return null;
        }

        /// The line in which a game that was just opened again goes on like the recorded one, or null. That may show only in what the next answer does.
        Line GoesOn(Line l, int explained, int skips)
        {
            if (l.Skips > skips) return null;
            if (l.Explained > explained) return l;
            _l = l; int first = First();
            foreach (var d in Options().Where(o => o.Kind != "reload" && o.Kind != "earlier").OrderBy(o => o.At != first).Take(20).ToList())
            {
                var t = Branch(l);
                if (Try(t, d, out _) && t.Skips <= skips && t.Explained > explained) return t;
            }
            return null;
        }

        int _stuck, _deep;   // the first entry that the last failed line could not explain, and the furthest of them all: that one is still to be explained when another try failed earlier
        // It can be the same question there, but about other lands: some are joined here that were not then, or the other way round. Then, what differs, where that can be told. And for every entry where
        // that was so, what differs in the line in which it was the least
        Other _other; readonly Dictionary<int, Other> _others = new Dictionary<int, Other>();
        static readonly System.Text.RegularExpressions.Regex Lands = new System.Text.RegularExpressions.Regex(@"^(Jungle|Mountain|Sands|Wetland)[A-H]?\d+$");
        static readonly System.Text.RegularExpressions.Regex About = new System.Text.RegularExpressions.Regex(@"(?<==)SetAdjacency-(FinderOfPathsUnseen--|IsolateStatusEffect-[^|]*-\|-[^-]*-)|-[^- ]*(?= Source=)| Source=\S*");
        /// What a question that a line failed by is about, and the recorded one: what stands in the lists that differ, how many lands that are, and which, and what else the question is about.
        internal sealed class Other { public readonly List<(string[] Here, string[] There)> Lists = new List<(string[], string[])>(); public readonly HashSet<string> Lands = new HashSet<string>(); public int Count; }
        /// Whether it is that. other: null when they cannot be compared one by one.
        bool Lists(string why, int at, out Other other)
        {
            other = null; if (at >= _n || why == null || !Joins(why, _r.Sig[at])) return false;
            string here = why.Split('\n')[0]; int no = here.IndexOf(Decision.No, StringComparison.Ordinal); var all = new Other();
            void Add(string[] x, string[] y) { all.Lists.Add((x, y)); var z = x.Except(y).Concat(y.Except(x)).ToList(); all.Count += z.Count; all.Lands.UnionWith(z); }
            if (no >= 0) { Add(new string[0], new[] { here.Substring(no + Decision.No.Length).Split(' ')[0] }); other = all; return true; }
            var apart = new[] { ' ', '=', '[', ']', '-' }; var mine = here.Substring(6).Split(apart); var its = _r.Sig[at].Split(apart); if (mine.Length != its.Length) return true;
            for (int i = 0; i < mine.Length; i++)
            {
                if (mine[i] == its[i]) { if (Lands.IsMatch(its[i])) all.Lands.Add(its[i]); continue; }
                if (i > 0 && mine[i - 1] == nameof(UseActivationJournalEntry.SelectionIndex)) continue;
                string[] Of(string list) => list.Split(new[] { '/', ',' }, StringSplitOptions.RemoveEmptyEntries); string[] x = Of(mine[i]), y = Of(its[i]); if (!x.Concat(y).All(Lands.IsMatch)) return true; Add(x, y);
            }
            other = all; return true;
        }
        static bool Joins(string why, string recorded)
        {
            string extra = why.Split('\n')[0]; int no = extra.IndexOf(Decision.No, StringComparison.Ordinal); if (no >= 0) return Lands.IsMatch(extra.Substring(no + Decision.No.Length).Split(' ')[0]);
            if (!extra.StartsWith("extra " + nameof(UseActivationJournalEntry)) || !recorded.StartsWith(nameof(UseActivationJournalEntry))) return false;
            var at = new[] { ' ', ',', '[', ']', '-', '/', '=' };
            bool Only(string one, string other)
            {
                var x = one.Split(at).ToList(); var y = other.Split(at).ToList(); foreach (var w in x.ToList()) if (y.Remove(w)) x.Remove(w);
                return x.Count + y.Count > 0 && x.Concat(y).All(Lands.IsMatch);
            }
            // one can be about an isolated land and the other about 'Open the Ways', at the same action
            extra = extra.Substring(6); return Only(extra, recorded) || Only(About.Replace(extra, ""), About.Replace(recorded, ""));
        }
        /// The lands were joined last by the answer to this question, seen from that entry.
        bool Newest(int question, int stuck) { for (int i = question + 1; i < stuck; i++) if (Record.IsWays(_r.Use[i])) return false; return true; }
        void Note(Line l, string why)
        {
            var was = _l; _l = l; _stuck = First(); _deep = Math.Max(_deep, _stuck); _l = was; _fell = Fall(_stuck, why); _fellAt = l.Last; bool lands = Lists(why, _stuck, out _other);
            if (lands && (!_others.TryGetValue(_stuck, out var best) || _other != null && (best == null || _other.Count < best.Count))) _others[_stuck] = _other;
            // what fitted shortly before this did not lead on, so it does not come first in the next line that gets here
            for (int i = _stuck; i > _stuck - 12 && i >= 0; i--) _exact.Remove(i);
            if (l.Explained < Best || l.Explained == Best && Failure != null) return;
            Best = l.Explained; Failure = why; _best = l.Last; _bestPhases = l.Phases; _bestGlimpses = l.Glimpses;
            BestLog.Clear(); var s = l.Last; for (int i = 0; i < 8 && s != null; i++, s = s.Before) BestLog.Insert(0, s.Reload ? "(reload)" : s.D.ToString());
        }
        int _fell; Step _fellAt;   // what the last line that failed could not explain, and the last answer in it
        readonly Dictionary<string, int> _falls = new Dictionary<string, int>();
        /// A number for everything a line can fail by.
        int Fall(int at, string why) { string s = at + " " + why; if (!_falls.TryGetValue(s, out int n)) _falls[s] = n = _falls.Count + 1; return n; }
        Step _best; Mark _bestPhases; Glimpse _bestGlimpses;

        public bool Run()
        {
            var sw = Stopwatch.StartNew();
            var cur = new Line(this) { Done = new bool[_n] };
            try { Open(cur, null); }
            catch (Exception e) when (Expected(e)) { Note(cur, Why(e)); Seconds = sw.Elapsed.TotalSeconds; return false; }
            while (true)
            {
                cur = Follow(cur);
                Seconds = sw.Elapsed.TotalSeconds;
                if (cur != null) { Final = cur.D.GC.Game; Failure = null; Best = cur.Explained; Far = cur.Far; Keep(cur.Last, cur.Phases, cur.Glimpses); return true; }
                if (Over()) break;
                cur = Back();
                if (cur == null) break;
            }
            if (_ended != null) { Final = _ended.D.GC.Game; Failure = null; Best = _ended.Explained; Far = _ended.Far; Keep(_ended.Last, _ended.Phases, _ended.Glimpses); return true; }
            Keep(_best, _bestPhases, _bestGlimpses);
            return false;
        }

        /// Which neighbours an isolated land keeps is always asked here, because nothing tells whether the players had turned that question on. When
        /// the answer is what the game decides by itself, nobody need see it: it is left out (Tape.With), unless the same is asked again at once.
        void Keep(Step last, Mark phases, Glimpse glimpses)
        {
            for (var g = glimpses; g != null; g = g.Before) Glimpses[g.At] = g.How;
            var all = List(last); Phases = List(phases); var at = new int[all.Count + 1]; Step next = null; Steps = new List<Step>();
            for (int i = all.Count - 1; i >= 0; i--) if (all[i].D?.OfLand != true || all[i].D.Kind != "auto" || next?.D?.Key == all[i].D.Key) Steps.Add(next = all[i]);
                else { at[i] = -1; if (next != null && all[i].Ways != null) next.Ways = all[i].Ways.Concat(next.Ways ?? new string[0]).ToArray(); }
            Steps.Reverse();
            for (int i = 0, n = 0; i <= all.Count; i++) { int left = at[i]; at[i] = n; if (left == 0) n++; }
            foreach (var p in Phases) p.Step = at[p.Step];
        }
        bool Over() => Tried - _since > (_ended == null ? Patience : 300) || Cancel?.Invoke() == true;

        /// The first line that explains everything, but blight lies elsewhere when it is over. It is taken when no other one is better.
        Line _ended;
        bool Astray(Line l) { _l = l; return Older.BlightMovesUnsaid && Strayed(_r.Blight.Keys, _n).Values.Any(m => m.More != 0); }
        static List<Mark> List(Mark s) { var l = new List<Mark>(); for (; s != null; s = s.Before) l.Add(s); l.Reverse(); return l; }
        static List<Step> List(Step s) { var l = new List<Step>(); for (; s != null; s = s.Before) l.Add(s); l.Reverse(); return l; }

        /// The answer did what was recorded, but in the recorded game the card had been offered anew since it was played: the game was opened again at one
        /// of the last questions. Gives the line in which it was, with the same answers since then, or null. It may matter later what is offered first.
        Line Inserted(Line cur, Decision d, Line than)
        {
            var by = new List<Decision> { d }; var from = cur;
            for (int k = 0; k < 8 && from != null; k++)
            {
                if (from.SavedAt == from.Mine)
                {
                    var t = from;
                    foreach (var b in by.Prepend(new Decision { Type = "", Key = "", Kind = "reload", At = -1 }))
                    {
                        var next = Branch(t); if (!Try(next, b, out _)) { t = null; break; }
                        next.Prior = t; next.By = b; t = next;
                    }
                    if (t != null && t.Odd < than.Odd && t.Skips <= than.Skips && t.Explained == than.Explained) return t;
                }
                if (from.By == null || from.Prior == null) break;
                by.Insert(0, from.By); from = from.Prior;
            }
            return null;
        }

        /// The line after this answer, or null when it goes wrong. rank: 0 when it explains exactly what comes next. with: where the screen had asked before the rules, when that is another way
        /// than before.
        Line After(Line cur, Decision d, out int rank, out string why, Glimpse with = null)
        {
            _l = cur; int e0 = cur.Explained, s0 = cur.Skips, first = First(); Line t;
            if (d.Kind == "earlier")
            {   // it was opened again before this question, and that shows only now
                t = Opened((cur.Saves ?? Saves(cur.Prior, cur.By)).Where(s => s.Was.Mine < cur.Mine).ToList(), e0, s0); why = "opening it earlier does not help"; rank = 0;
                if (t != null) TraceAll?.Invoke($"  {cur.Explained} ok +{t.Explained - e0} opened again before the question");
                return t;
            }
            int Ahead() { int n = 0; for (int i = First(), e = End(); i < e; i++) if (_l.Done[i]) n++; return n; }
            int before = Ahead();
            t = Next(cur, cur.Left > 0 || Pays(cur, d)); t.Glimpses = with ?? t.Glimpses; bool ok = Try(t, d, out why); Hide(cur, d, t, why); int even = _even < 0 ? t.Explained : _even; rank = 9;
            // all of it was written down, only in another order: taking something back begins with what was offered last, and after an opening all is offered anew
            if (ok && _r.Silent && t.Skips > s0 && First() > first && Ahead() <= before && Around(d)) t.Skips = s0;
            TraceAll?.Invoke($"  {cur.Explained} {(ok ? "ok +" + (t.Explained - e0) + " skip " + (t.Skips - s0) : why)} <- {d}");
            if (!ok) Note(t, why);
            if (ok && t.Odd > cur.Odd && t.Skips == s0 && Inserted(cur, d, t) is Line before2)
            {
                TraceAll?.Invoke($"  {cur.Explained} opened again since the card was played"); rank = 0; return before2;
            }
            if (_r.Silent && (!ok || t.Skips > s0) && even > e0 && Opened(Saves(cur, d, with).Where(s => s.Was.Explained > e0).ToList(), even, s0) is Line again)
            {
                TraceAll?.Invoke($"  {cur.Explained} ok +{again.Explained - e0} opened again on the way"); rank = 0; return again;
            }
            if (!ok) return null;
            _l = t;
            // after a game was opened again some things come in another order. So where that is not written down, an answer that explains the next
            // entry is better than one that explains nothing, even if it explains others before it
            rank = t.Skips == s0 ? t.Explained > e0 ? 0 : 2 : _r.Silent && First() > first ? 1 : 3;
            if (d.Kind == "reload" && rank != 0)
            {
                // what the opening does may be there, but another player had answered before it was through, and its end was written down after that. When
                // something that came later has been explained already, it is rather too late for this opening
                bool amid = rank == 1 && before == 0;
                why = "opening it does not help"; var on = amid ? GoesOn(t, t.Explained, t.Skips) : GoesOn(t, e0, s0); rank = amid ? 1 : 0;
                if (on != null) TraceAll?.Invoke($"  {cur.Explained} ok +{on.Explained - e0} opened again: {on.Last.D}");
                return on;
            }
            if (_r.Silent) { t.Prior = cur; t.By = d; }
            return t;
        }

        /// The question that was answered next has a higher number in its name: a growth was begun once more than here, so the game was opened again
        /// while it was not through. Gives the line in which that happened, at this question or at one since the growth began, or null.
        Line Again(Line cur)
        {
            bool Behind(Line l, out UseActivationJournalEntry u)
            {
                _l = l; int i = First(); u = i < _n ? _r.Use[i] : null; if (u == null) return false;
                string type = u.ActivationType, of = u.ActivationInstanceIdentifier, name = _r.Name(of);
                var same = l.D.Open(a => a.GetType().Name == type && _r.Name(a.ActivationString, l.Names) == name);
                return same.Count > 0 && same.All(a => Decision.Behind(a.ActivationString, of));
            }
            if (!Behind(cur, out var next)) return null;
            int first = First(); _again.TryGetValue(first, out int times); if (times >= 8) return null;
            _again[first] = times + 1;
            // only what was begun and is not through is begun once more (SpiritPhaseStateController.RunState)
            string growth = Decision.Growth(next.ActivationInstanceIdentifier);
            bool Half(Line l) => l.Half.Any(g => growth == null || g == growth);
            if (cur.SavedAt == cur.Mine && Half(cur))
            {
                var t = Branch(cur); var d = new Decision { Type = "", Key = "", Kind = "reload", At = -1 };
                if (Try(t, d, out _) && t.Skips == cur.Skips && First() == first && !Behind(t, out _)) { TraceAll?.Invoke($"  {cur.Explained} opened again: the growth was begun once more"); t.Prior = cur; t.By = d; return t; }
            }
            int since = first - 1;
            while (since > 0 && !(_r.Use[since]?.ActivationType == nameof(SpiritPhaseActivation) && (growth == null || Decision.Growth(_r.Use[since].ActivationInstanceIdentifier) == growth))) since--;
            var on = new HashSet<Step>(); for (var s = cur.Last; s != null; s = s.Before) on.Add(s);
            foreach (var f in _forks.Where(f => f.Next > since && f.At.Last != null && on.Contains(f.At.Last) && Half(f.At)).OrderBy(f => f.Next).ToList())
                foreach (var d in f.Options.Skip(f.Now).Where(o => o.Kind == "reload" || o.Kind == "earlier").ToList())
                {
                    f.Options.Remove(d); if (f.Now >= f.Options.Count) _forks.Remove(f);
                    var t = After(f.At, d, out _, out _); if (t == null) continue;
                    TraceAll?.Invoke($"  {cur.Explained} back to {f.Explained}: the growth was begun once more, {d.Kind}");
                    _l = cur; _forks.Add(new Fork { Id = ++_ids, At = cur, Options = Options(), Explained = cur.Explained, Next = first });
                    return t;
                }
            return null;
        }
        readonly Dictionary<int, int> _again = new Dictionary<int, int>();

        /// The growth that was used next cannot be used here. It can when the players took it back themselves, and not when that came with taking back
        /// the whole group. The same is written down for both, so it shows only now. Gives the line in which they did, or null.
        Line Gone(Line cur)
        {
            _l = cur; int first = First(); var next = first < _n ? _r.Use[first] : null;
            if (next?.ActivationType != nameof(SpiritPhaseActivation)) return null;
            string growth = Decision.Growth(next.ActivationInstanceIdentifier);
            if (growth == null || cur.D.Open(a => a is SpiritPhaseActivation && Decision.Growth(a.ActivationString) == growth).Count > 0 || !_gone.Add(first)) return null;
            return Instead(cur, first, growth, (was, d) => d.Type == nameof(UndoSpiritPhaseActivation) && Decision.Growth(d.Key) == growth, "the growth was taken back by itself");
        }
        /// The growth that was taken back next, or used once more, did something else here, or is not through. Two growths of one spirit can ask the same
        /// at the same time, and nothing tells which of them an answer belonged to. Gives the line in which it belonged to the other one, or null.
        Line Twin(Line cur)
        {
            _l = cur; int first = First(); string growth = first < _n ? Decision.Growth(_r.Use[first]?.ActivationInstanceIdentifier) : null;
            _twins.TryGetValue(first, out int times); if (growth == null || times >= 8) return null;
            bool Same(Decision a, Decision b) => a.Type == b.Type && a.Kind == b.Kind && a.Extra == b.Extra && a.A.SequenceEqual(b.A) && a.B.SequenceEqual(b.B);
            var t = Instead(cur, first, growth, (was, d) => was != null && Same(was, d) && (was.Key != d.Key ? Decision.Growth(was.Key) == growth || Decision.Growth(d.Key) == growth : was.Twin != d.Twin), "the answer belonged to another question that was equal");
            if (t != null) _twins[first] = times + 1;
            return t;
        }
        /// Goes back to a question since this growth was used and gives another answer that explains what came next just as well: one of those that fit
        /// (they get the answer given there, too). This line can still be come back to.
        Line Instead(Line cur, int first, string growth, Func<Decision, Decision, bool> fits, string why)
        {
            int since = first - 1; while (since > 0 && !(_r.Use[since]?.ActivationType == nameof(SpiritPhaseActivation) && Decision.Growth(_r.Use[since].ActivationInstanceIdentifier) == growth)) since--;
            var given = new Dictionary<Step, Decision>(); Decision after = null; for (var s = cur.Last; s != null; after = s.D, s = s.Before) given[s] = after;
            foreach (var f in _forks.Where(f => f.Next > since && f.At.Last != null && given.ContainsKey(f.At.Last)).OrderByDescending(f => f.Next).ToList())
                foreach (var d in f.Options.Skip(f.Now).Where(o => fits(given[f.At.Last], o)).ToList())
                {
                    var t = After(f.At, d, out int rank, out _); if (t == null || rank != 0) continue;
                    f.Options.Remove(d); if (f.Now >= f.Options.Count) _forks.Remove(f);
                    TraceAll?.Invoke($"  {cur.Explained} back to {f.Explained}: {why}");
                    _l = cur; _forks.Add(new Fork { Id = ++_ids, At = cur, Options = Options(), Explained = cur.Explained, Next = first });
                    return t;
                }
            return null;
        }
        readonly Dictionary<int, int> _twins = new Dictionary<int, int>();
        readonly HashSet<int> _gone = new HashSet<int>();

        // Which answers never explain an entry of this kind: how often each was tried for it in vain since it last did.
        readonly Dictionary<(string Next, string Answer), int> _vain = new Dictionary<(string, string), int>();
        (string, string) Pair(int next, Decision d) => (next < _n ? _r.Use[next]?.ActivationType ?? _r.Entries[next].GetType().Name : "", d.Type + d.Kind);
        void Learn(int next, Decision d, bool exact) { var p = Pair(next, d); _vain[p] = exact ? 0 : _vain.TryGetValue(p, out int n) ? n + 1 : 1; }
        /// Those come after the others, and opening the game comes before them where it has explained such an entry before. Two orders are kept, because they
        /// come from what the record says further on: which lands are neighbours, and whether somebody chose or let the game decide the rest.
        List<Decision> Likely(List<Decision> options, int next)
        {
            int Late(Decision d) { bool had = _vain.TryGetValue(Pair(next, d), out int n); return d.Type == "" ? had && n == 0 ? 1 : 3 : n >= 3 ? 2 : 0; }
            var told = options.Where(d => d.At >= 0 && (d.Kind == "index" || d.Kind == "auto")).GroupBy(d => d.Key).Where(g => g.Any(d => d.Kind == "index")).ToDictionary(g => g.Key, g => g.Min(Late));
            return options.OrderBy(d => d.Type == nameof(SetAdjacencyActivation) ? 0 : d.At >= 0 && told.TryGetValue(d.Key, out int late) ? late : Late(d)).ToList();
        }

        /// Whether an answer failed because that this question was asked is not in the record: that is the first thing the game writes down, before anything it does, and
        /// for some it does not write down what was answered.
        static bool Unasked(Decision d, string why)
        {
            if (d.Key == "" || why == null) return false;
            string asked = $"extra {nameof(UseActivationJournalEntry)} ActivationType={d.Type} ActivationInstanceIdentifier={d.Key} "; if (!why.StartsWith(asked, StringComparison.Ordinal)) return false;
            string rest = why.Substring(asked.Length); return rest.StartsWith("Source=", StringComparison.Ordinal) || rest.StartsWith("TurnIndex=", StringComparison.Ordinal);
        }

        string Of(Decision d) => $"{d.Type} {_r.Name(d.Key)} {d.Kind} [{string.Join(",", d.A)}] [{string.Join(",", d.B)}] {d.Extra}";
        readonly Dictionary<int, string> _exact = new Dictionary<int, string>();   // the answer that explained exactly what comes from this entry on

        /// Plays on from here, always with the most fitting answer. Returns the finished line, or null when it does not go on.
        Line Follow(Line cur)
        {
            Tries++;
            while (true)
            {
                if (cur.Explained > _reach) { Worked = Math.Max(Worked, Tried - _since); _reach = cur.Explained; _since = Tried; Furthest(cur); }
                if (Over()) { Note(cur, "too long"); return null; }
                _l = cur;
                if (First() >= _n)
                {
                    if (!Astray(cur)) return cur;
                    _ended = _ended ?? cur; Note(cur, "blight lies elsewhere when the game is over"); Trace?.Invoke($"end {cur.Explained}: blight lies elsewhere"); return null;
                }
                int next = First(), ahead = 0; for (int i = next, e = End(); i < e; i++) if (cur.Done[i]) ahead++;
                cur.Far = Math.Max(cur.Far, ahead); if (ahead > Reach) { Note(cur, "nothing explains " + Show(next)); return null; }
                if (_r.Silent && Again(cur) is Line again) { cur = again; continue; }
                _l = cur;
                InOptions.Start(); var options = Options(); InOptions.Stop();
                if (options.Count == 0) { Note(cur, $"no answer; recorded {Show(next)}\n   open {string.Join("\n        ", cur.D.Open().Select(a => a.GetType().Name + " " + a.ActivationString).Take(8))}"); return null; }
                if (options.Count == 1 && !_r.Silent)
                {
                    var on = Next(cur, cur.Since >= Apart); bool ok = Try(on, options[0], out var w); Hide(cur, options[0], on, w);
                    if (!ok) { Dead(cur, Unasked(options[0], w) && options[0].OfLand); Note(on, w); Trace?.Invoke($"dead {on.Explained} {w}"); return null; }
                    cur = on; continue;
                }
                // Try them in turn. An answer that explains exactly what comes next is taken at once. The one that did so when another line was here comes first.
                Line good = null; int at = -1; string why = null; int rank = 99; bool unasked = false; var left = new List<Decision>(); var tried = new List<(Decision D, bool Exact)>();
                options = Likely(options, next);
                if (_exact.TryGetValue(next, out var exact)) { int had = options.FindIndex(o => Of(o) == exact); if (had > 0) { var o = options[had]; options.RemoveAt(had); options.Insert(0, o); } }
                for (int i = 0; i < options.Count; i++)
                {
                    if (i < 2) { string k = Kind(options[0]); _turns.TryGetValue(k, out var n); _turns[k] = i == 0 ? (n.Given + 1, n.Other) : (n.Given, n.Other + 1); }
                    var t = After(cur, options[i], out int r, out var w); tried.Add((options[i], t != null && r == 0));
                    if (t == null)
                    {
                        why = why ?? w;
                        // the question itself is not in the record at this point, so it is none of its answers
                        if (Unasked(options[i], w)) { var d = options[i]; unasked |= d.OfLand; for (int k = options.Count - 1; k > i; k--) if (options[k].Type == d.Type && options[k].Key == d.Key) options.RemoveAt(k); }
                        continue;
                    }
                    if (r < rank) { if (good != null) left.Add(options[at]); rank = r; good = t; at = i; } else left.Add(options[i]);
                    if (r == 0) { _exact[next] = Of(options[i]); left.AddRange(options.Skip(i + 1)); break; }
                }
                // where nothing fits something went wrong before, and that tells nothing about the answers
                if (good != null) foreach (var x in tried) Learn(next, x.D, x.Exact);
                if (rank > 1 && (Gone(cur) ?? Twin(cur)) is Line other) { cur = other; continue; }
                _l = cur;
                if ((good == null || rank > 1) && TraceAll != null) { _l = cur; TraceAll("ALL " + Show(next) + "\n    " + string.Join(" | ", Step.All(cur.D.GC).GroupBy(p => p.Place()?.Identifier ?? "-").Where(g => g.Key != "-").OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ": " + string.Join(" ", g.Select(p => p.Identifier)))) + "\n" + string.Join("\n", cur.D.GC.Activations.Select(a => $"    en={a.IsEnabled} view={a.CanBeUsedByView} {a.GetType().Name} {a.ActivationString}"))); }
                if (good == null) { Dead(cur, unasked); Note(cur, why); Trace?.Invoke($"dead {cur.Explained} all {options.Count}: {why}"); return null; }
                if (left.Count > 0)
                {
                    _forks.Add(new Fork { Id = ++_ids, At = cur, Options = left, Explained = cur.Explained, Next = next, Ahead = ahead });
                    // seen from where the lines fail, not from here: those that come later are still wanted
                    if (_forks.Count > 70) { Along(); var worst = _forks.OrderBy(f => Math.Max(Worth(f, Math.Max(next, _stuck)), Worth(f, Math.Max(next, _deep)))).First(); _forks.Remove(worst); worst.At.Forget(); }
                }
                else cur.Forget();
                cur = good;
            }
        }

        // The line that got furthest, up to there. All that is answered differently is answered differently from this one.
        Step _top, _topAt; readonly HashSet<Step> _onTop = new HashSet<Step>();
        void Furthest(Line l)
        {
            _top = l.Last;
            // where it left the others comes first from now on
            for (var t = l.Turn; t != null && !t.Good; t = t.From) { t.Good = true; _exact[t.Next] = t.Answer; }
        }
        void Along()
        {
            if (_top == _topAt) return;
            var more = new List<Step>(); var s = _top; for (; s != null && s != _topAt; s = s.Before) more.Add(s);
            if (s == null) _onTop.Clear(); foreach (var x in more) _onTop.Add(x); _topAt = _top;
        }
        /// How often a line went another way since it left the one that got furthest. That one has all that was put right, and it is wrong in one more place.
        int Off(Line l)
        {
            if (l.Last == null || _onTop.Contains(l.Last)) return 0;
            int n = 1; for (var t = l.Turn; t != null && t.At != null && !_onTop.Contains(t.At); t = t.From) n++; return n;
        }

        const int Nearby = 12;      // what an isolated land keeps, and what is kept about neighbours, matters for so many entries
        /// What is done about a question that is about other lands than recorded comes before everything else in the lines that got furthest. In others it is one thing among many.
        double Level(int stuck, double first, int back, Line at) => (stuck >= _deep ? 900 + first - 450 * Off(at) : 0.1 * first - 25 * Off(at)) - 0.1 * back;
        /// How likely another answer to this question helps when that entry is not explained: near it more than further back, and in the line that got furthest more than
        /// in others. What is joined is only what was said last, so every answer to that comes before what was said earlier.
        double Worth(Fork f, int stuck)
        {
            int back = stuck - f.Next; if (stuck >= _n) return f.Unsaid ? 1000 - 0.1 * back - 0.05 * f.Now : double.MinValue;
            bool opens = f.Options[f.Now].Kind == "reload" || f.Options[f.Now].Kind == "earlier"; bool newest = f.Silent && back >= 0 && Newest(f.Next, stuck);
            // other lands than recorded: first every other answer about the lands that are joined, then about those that an isolated land keeps, on the way there
            // where that land is one of those that differ come first. Only when none of these helps, two of them at once
            if (back >= 0 && stuck == (f.At.Last?.Stuck ?? _deep) && (newest || f.Short && back <= Nearby) && _others.TryGetValue(stuck, out var other)) return Level(stuck, newest ? 100 : other?.Lands.Contains(f.Land) == true ? 10 : 0, back, f.At);
            double far = back < 0 ? -40 : f.Unsaid ? -0.1 * back : f.Silent ? (newest ? 0 : -20) - 0.1 * back : !f.Short ? -back : back <= 8 ? -0.2 * back : -3 * back - 5;
            double again = back < 0 ? 25 : f.Silent || f.Unsaid ? 0.05 : f.Short && back <= 8 ? 1 : back <= 4 ? 3 : 25;
            return (opens ? -15 : 0) + far - 2.0 * f.Ahead - 25.0 * Off(f.At) - again * f.Now;
        }

        void Dead(Line l, bool unasked) { l.Fate.Dead = true; l.Fate.Unasked = unasked; }

        /// The screen may have asked for neighbours before the rules did, since this answer was given to this line. Where it did is kept as something to come back to: the rest until everything
        /// was forgotten again, or only that one land. why: what was wrong, or null.
        void Hide(Line cur, Decision d, Line t, string why)
        {
            if (_points.Count == 0) return;
            _points[_points.Count - 1].Settle(); foreach (var p in _points) if (p.Own != null) _own[p.At] = p.Own;
            // where the rules find out the same as the screen is told it makes no difference who was first
            string[] Own(Glance.Point p) => _own.TryGetValue(p.At, out var own) ? own : null; bool Same(Glance.Point p, string how) => Own(p)?.SequenceEqual(p.Told(how)) == true;
            var ways = new List<Glimpse>(); var late = _points.AsEnumerable().Reverse().ToList();
            // about that many of these points, the last of them first, and the guess has the name of the one that was asked first
            void Guess(List<Glance.Point> of, List<(string[], string[])> lands, int first, int count, string how, string group, bool whole = false) =>
                ways.Add(new Glimpse { At = of[first + count - 1].At, How = how, Before = t.Glimpses, Group = group, Whole = whole, Lands = lands, First = first, Count = count });
            foreach (var p in late.Where(p => p.Running != "" && !Same(p, p.Running))) Guess(new List<Glance.Point> { p }, new List<(string[], string[])> { (p.Told(p.Running), Own(p)) }, 0, 1, Glance.Rules, Glance.Rules + " " + p.At);
            var rows = new[] { Glance.Preview, Glance.Other }.Select(how => late.Where(p => p.Running == "" && !Same(p, how)).GroupBy(p => p.Period).Select(g => (Of: g.ToList(), Lands: g.Select(p => (Own(p), p.Told(how))).ToList(), How: how, Group: how + " " + g.Last().At)).ToList()).ToList();
            foreach (var some in rows) foreach (var r in some) Guess(r.Of, r.Lands, 0, r.Of.Count, r.How + Glance.All, r.Group, true);
            foreach (var some in rows)
            {
                foreach (var r in some) for (int i = 1; i < r.Of.Count; i++) Guess(r.Of, r.Lands, 0, i, r.How + Glance.All, r.Group);
                foreach (var r in some) for (int i = 0; i < r.Of.Count; i++) Guess(r.Of, r.Lands, i, 1, r.How, r.Group);
            }
            if (ways.Count == 0) return;
            _l = t; int stuck = First(), fell = why == null ? 0 : Fall(stuck, why); Lists(why, stuck, out var other); _l = cur;
            var h = new Hidden { Id = ++_ids, At = cur, D = d, Ways = ways, Next = First(), To = why == null ? t.Fate : null, Joined = _points.Any(p => p.Joined), By = t.Last, Fell = fell, Stuck = why == null ? 0 : stuck, Other = other }; Pick(h); _hidden.Add(h); _l = t;
            if (_hidden.Count > 300) { Along(); int at = Math.Max(First(), _deep); _hidden.Remove(_hidden.OrderBy(x => x.Fell != 0 && x.Way == null ? double.MinValue : Helps(x, at)).First()); }
        }

        // Most lines fail for other reasons, and then hundreds of guesses about the screen would be in vain. But a guess that is of use always changes something: what was done differently first is
        // what the line could not explain. So where nothing changes when all of a kind are tried at once, none of them is of use there, and where nothing changes by one of them, that one.
        int _ids;
        readonly HashSet<(int Fell, string Guess)> _useless = new HashSet<(int, string)>();   // which guess changes nothing about which failure
        readonly HashSet<(int Fell, string Guess)> _early = new HashSet<(int, string)>();     // which was tried before everything else
        readonly HashSet<int> _fallen = new HashSet<int>();                                   // the failures of all lines until now
        (Hidden Of, Glimpse With, int Fell, int Id)? _guess;
        static string Alone(Glimpse g) => g.How + " " + g.At;

        void Pick(Hidden h)
        {
            h.Way = null; h.Sure = false; if (h.Fell == 0) return; h.Tried.TryGetValue(h.Fell, out var tried);
            var left = h.Ways.Where(g => tried?.Contains(g) != true && !_useless.Contains((h.Fell, g.Group)) && !_useless.Contains((h.Fell, Alone(g))));
            if (h.Other != null && h.Stuck - h.Next <= Nearby)
            {
                List<(string[], string[])> of = null; int[] fit = null;
                h.Way = left.FirstOrDefault(g => { if (g.Lands != of) { of = g.Lands; fit = Enumerable.Range(0, of.Count).Where(i => Explains(of[i].Item1, of[i].Item2, h.Other)).ToArray(); } return fit.Any(i => i >= g.First && i < g.First + g.Count); });
            }
            h.Sure = h.Way != null; h.Way = h.Way ?? left.FirstOrDefault();
        }
        /// Whether a land with those neighbours instead of its own explains what differs: it has those the recorded question is about, and no other.
        static bool Explains(string[] own, string[] told, Other other) => own != null && told != null && other.Lists.All(l =>
            l.Here.Except(l.There).All(x => own.Contains(x) && !told.Contains(x)) && l.There.All(x => l.Here.Contains(x) ? !own.Contains(x) || told.Contains(x) : told.Contains(x) && !own.Contains(x)));
        /// A line has failed: what its guess was worth, and which guesses are worth a try now.
        void Judge()
        {
            if (_guess is var (_, with, fell, id))
            {
                _guess = null;
                if (_fell == fell)
                {
                    _useless.Add((fell, with.Whole ? with.Group : Alone(with)));
                    _hidden.RemoveAll(h => h.Id > id); foreach (var f in _forks.Where(f => f.Id > id).ToList()) { _forks.Remove(f); f.At.Forget(); }
                }
                else if (_fallen.Contains(_fell)) foreach (var h in _hidden) if (h.Id > id) h.Less += 20;
            }
            _fallen.Add(_fell); for (var s = _fellAt; s != null && s.Stuck <= _stuck; s = s.Before) (s.Stuck, s.Fell, s.Other) = (_stuck, _fell, _other);
            foreach (var h in _hidden) { if (h.To != null) (h.Stuck, h.Fell, h.Other) = (h.By.Stuck, h.By.Fell, h.By.Other); Pick(h); }
        }

        /// How likely it helps that the screen had asked first, when that entry is not explained.
        double Worth(Hidden h, int stuck) => h.Way == null || stuck >= _n ? double.MinValue : Helps(h, stuck);
        double Helps(Hidden h, int stuck)
        {
            // it failed by this very answer, and for that the rules had asked for neighbours: that comes before everything else, once for all a line can fail by
            if (h.To == null && h.Fell == _fell && h.Way?.Whole == true && !_early.Contains((h.Fell, h.Way.Group))) return 2000;
            int back = stuck - h.Next; double far = back < 0 ? -40 : -back;
            // the question is about other lands than recorded, and with this guess it is not. That comes after the answers of the player that could be the reason, and before those that have nothing to do with these lands
            if (h.Sure && stuck == h.Stuck && back >= 0 && back <= Nearby) return Level(stuck, 5, back, h.At);
            if (h.To?.Unasked == true && stuck == h.Stuck) return 400 + far - 0.1 * h.Now;
            return (h.Joined && Tried - _since < 300 ? -1000 : h.To == null && h.At.Fate.Dead ? -3 : -12) + far - 0.5 * h.Now - h.Less - 25.0 * Off(h.At);
        }

        /// Goes back to a question and answers it differently.
        Line Back()
        {
            Along();
            while (true)
            {
                Judge();
                Fork f = _forks.OrderBy(g => Math.Max(Worth(g, _stuck), Worth(g, _deep))).LastOrDefault(); if (_stuck >= _n && f?.Unsaid != true) return null;
                Hidden h = _hidden.Where(g => g.Way != null).OrderBy(g => Math.Max(Worth(g, _stuck), Worth(g, _deep))).LastOrDefault(); if (f == null && h == null) return null;
                if (h != null && (f == null || Math.Max(Worth(h, _stuck), Worth(h, _deep)) > Math.Max(Worth(f, _stuck), Worth(f, _deep))))
                {
                    var with = h.Way; _early.Add((h.Fell, with.Group)); if (!h.Tried.TryGetValue(h.Fell, out var tried)) h.Tried[h.Fell] = tried = new HashSet<Glimpse>(); tried.Add(with); _guess = (h, with, h.Fell, _ids);
                    Trace?.Invoke($"back from #{_stuck} to #{h.Next}, off {Off(h.At)}, {tried.Count} of {h.Ways.Count}: the screen had asked first at {with.At}, {with.How}, after {h.D}"); Glimpsed++;
                    var on = After(h.At, h.D, out _, out _, with);
                    if (on != null) { on.Turn = new Turn { From = h.At.Turn, At = h.At.Last, Next = h.Next, Answer = Of(h.D) }; return on; }
                    continue;
                }
                var d = f.Options[f.Now++];
                if (f.Now >= f.Options.Count) _forks.Remove(f);
                Trace?.Invoke($"back from #{_stuck} to #{f.Next}+{f.Ahead}, off {Off(f.At)}{(!f.Silent ? "" : Newest(f.Next, _stuck) ? " newest" : " earlier")}, answer {f.Now} of {f.Options.Count}: {d}");
                var t = After(f.At, d, out _, out _); if (f.Now >= f.Options.Count) f.At.Forget();
                if (t != null) { t.Turn = new Turn { From = f.At.Turn, At = f.At.Last, Next = f.Next, Answer = Of(d) }; return t; }
            }
        }
    }
}
