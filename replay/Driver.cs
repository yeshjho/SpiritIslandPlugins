using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters;
using System.Runtime.Serialization.Formatters.Binary;
using System.Threading.Tasks;
using Handelabra;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// Runs the game's rules without a screen: a small coroutine scheduler plus the exclusive questions.
    public sealed class Driver
    {
        sealed class Co { public IEnumerator E; public object Wait; public bool Done; }
        sealed class Until { public Func<bool> Ready; }

        public GameController GC;
        public Action OnSave;
        readonly List<Co> _running = new List<Co>();
        public readonly List<List<Activation>> Exclusive = new List<List<Activation>>();
        Activation _chosen;
        public bool Busy;
        /// The players had opened a saved game here. In the spirit phase the rules then do the growth that needs no decision themselves, before anybody
        /// is asked. Otherwise the players' screen had done it, as one of their answers. So in a game that starts, or that is only opened to go on
        /// from there, it is left to the answers.
        public bool Players;
        IEnumerator _now;                      // what is running

        static BinaryFormatter Formatter() => new BinaryFormatter { AssemblyFormat = FormatterAssemblyStyle.Simple, Binder = new Names() };
        public static byte[] Pack(Game g) { using (var m = new MemoryStream()) { Formatter().Serialize(m, g); return m.ToArray(); } }
        public static Game Unpack(byte[] b) { using (var m = new MemoryStream(b)) return (Game)Formatter().Deserialize(m); }
        public static Game Load(string file) { using (var s = File.OpenRead(file)) return (Game)Formatter().Deserialize(s); }

        // ---- a state: a game to be opened again

        // The rules go through the pieces in the order in which they came into the game. When a game is opened again they come place by place, and
        // where the rules take the first of several pieces it is another one. So a state has their order behind the game, and the sign at the end
        // tells that it has. A game that the players themselves had closed and opened again has none: for them it was the order of the places. What the
        // rules keep about neighbours comes with it (Glance), for the same reason.
        const int Ordered = 0x5244524F;

        /// The game as it is, to be opened with Order.
        public static byte[] State(GameController gc) => State(gc.Game, Listed(gc));
        /// The same, but another thread writes it down while the game goes on: that takes ten times as long as the copy it is made from.
        public static Task<byte[]> Later(GameController gc) { var game = Cloner.Clone(gc.Game); var names = Listed(gc); return Task.Run(() => State(game, names)); }

        static List<string>[] Listed(GameController gc) => new[] { gc.PieceControllers.Select(p => p.Identifier).ToList(), gc.CardControllers.Select(c => c.Identifier).ToList(), Glance.Memory(gc).ToList() };
        static byte[] State(Game game, List<string>[] names)
        {
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                Formatter().Serialize(m, game);
                int from = (int)m.Length;
                foreach (var all in names) { w.Write(all.Count); foreach (var id in all) w.Write(id); }
                w.Write(from); w.Write(Ordered); w.Flush();
                return m.ToArray();
            }
        }

        /// Puts the pieces and the cards of a game that was made from this state into the order they had. To be called before the game starts.
        public static void Order(GameController gc, byte[] state)
        {
            using (var r = new BinaryReader(new MemoryStream(state)))
            {
                r.BaseStream.Position = state.Length - 8;
                int from = r.ReadInt32(); if (r.ReadInt32() != Ordered) return;
                r.BaseStream.Position = from;
                string[] Names() => Enumerable.Range(0, r.ReadInt32()).Select(i => r.ReadString()).ToArray();
                foreach (var all in new[] { "_pieceControllers", "_cardControllers" }) Sort(All(gc, all), Names(), null);
                gc.Flush(); if (r.BaseStream.Position < state.Length - 8) Glance.Remember(gc, Names());
            }
        }

        // Where the players had opened the game again and this one goes on instead, it needs the order that game had from there on. A piece may have
        // another number in it. Then it is known by what it looks like and where it is.

        /// The order in which the rules go through the pieces, the cards, the effects, and through all that are asked about a certain thing. And what they keep about neighbours.
        public static Dictionary<string, string[]> Orders(GameController gc) { var all = Rows(gc).ToDictionary(r => r.Key, r => Of(r.Value).Select(Known).ToArray()); all.Add(Neighbours, Glance.Memory(gc)); return all; }
        const string Neighbours = "neighbours";

        /// Puts everything into the order it has in another game with the same look. What is not there comes last. Those that are asked have been
        /// added on the way, some for good though it was for once: when a game is opened again they are gone, so here they go too.
        public static void Order(GameController gc, Dictionary<string, string[]> like)
        {
            foreach (var row in Rows(gc)) if (like.TryGetValue(row.Key, out var order)) Sort(row.Value, order, Of(row.Value).Select(Known));
            gc.Flush(); if (like.TryGetValue(Neighbours, out var kept)) Glance.Remember(gc, kept);
        }

        static string Known(BaseController c) => c.GetType().Name + " " + c.Descriptor + End + c.Identifier;

        /// The order in which the cards lie in the decks, and what is out of the game. Nobody can see it, but the rules go by it. When a card that was
        /// gained is taken back, newer rules put those that were not chosen back in another order than older ones.
        public static Dictionary<string, string[]> Decks(Game g) => Stacks(g).ToDictionary(s => s.Key, s => s.Value.Cast<BaseModel>().Select(Known).ToArray());
        /// Puts them in the order they have in another game with the same look.
        public static void Stack(Game g, Dictionary<string, string[]> like) { foreach (var s in Stacks(g)) if (like.TryGetValue(s.Key, out var order)) Sort(s.Value, order, s.Value.Cast<BaseModel>().Select(Known)); }

        static Dictionary<string, IList> Stacks(Game g)
        {
            IList In(Location l, string what) => (IList)typeof(Location).GetField(what, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);
            var d = new[] { g.MinorPowerDeck, g.MajorPowerDeck, g.EventDeck, g.FearDeck }.Where(l => l != null).ToDictionary(l => l.Identifier, l => In(l, "_cards"));
            d.Add("out", In(g.OutOfGame, "_pieces")); return d;
        }
        static string Known(BaseModel m) => (m is Piece p ? p.Descriptor : "") + End + m.Identifier;
        const char End = '\n';
        static ICollection All(GameController gc, string name) => (ICollection)typeof(GameController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(gc);

        static Dictionary<string, ICollection> Rows(GameController gc)
        {
            var rows = new[] { "_pieceControllers", "_cardControllers", "_statusEffectControllers" }.ToDictionary(n => n, n => All(gc, n));
            foreach (DictionaryEntry asked in (IDictionary)All(gc, "_askList")) rows.Add(asked.Key.ToString(), (ICollection)asked.Value);
            return rows;
        }

        static IEnumerable<BaseController> Of(ICollection row) => (row is IDictionary d ? d.Values : row).Cast<BaseController>();

        static void Sort(ICollection row, string[] order, IEnumerable<string> named)
        {
            var names = (named ?? Of(row).Select(c => c.Identifier)).ToList(); var places = names.Select(n => int.MaxValue).ToArray(); var taken = new bool[order.Length];
            string Same(string s) => s; string Alike(string s) => s.Split(End)[0];
            foreach (var by in new Func<string, string>[] { Same, Alike })
            {
                var free = new Dictionary<string, Queue<int>>();
                for (int i = 0; i < order.Length; i++) if (!taken[i]) { string s = by(order[i]); if (!free.TryGetValue(s, out var q)) free[s] = q = new Queue<int>(); q.Enqueue(i); }
                for (int i = 0; i < places.Length; i++) if (places[i] == int.MaxValue && free.TryGetValue(by(names[i]), out var q) && q.Count > 0) taken[places[i] = q.Dequeue()] = true;
            }
            var sorted = Enumerable.Range(0, places.Length).OrderBy(i => places[i]).ToList();
            if (row is IDictionary d)
            {
                var now = new List<DictionaryEntry>(); foreach (DictionaryEntry e in d) now.Add(e);
                d.Clear(); foreach (int i in sorted) d.Add(now[i].Key, now[i].Value);
            }
            else
            {
                var l = (IList)row; var now = l.Cast<object>().ToList(); bool all = taken.All(t => t);
                l.Clear(); foreach (int i in sorted) if (!all || places[i] != int.MaxValue) l.Add(now[i]);
            }
        }

        public Driver(byte[] state, bool continuing, Settings settings) : this(Unpack(state), continuing, settings) => Order(GC, state);

        public Driver(Game g, bool continuing, Settings settings)
        {
            GC = new GameController(g);
            GC.StartCoroutine = Start;
            GC.ExhaustCoroutine = e => { };
            GC.OnExclusiveActivationInvoker += Ask;
            GC.OnActivationInvoker += a => { };
            GC.OnDeactivationInvoker += a => { };
            GC.OnSuggestSaveInvoker += () => OnSave?.Invoke();
            GC.GetAvailableIslandBoardsInvoker += thematic => settings.Free(GC, thematic);
            // the game only asks whether to show an action when there is something to show it
            GC.OnShouldNotifyWillPerformActionInvoker += a => { settings.Tell(a); return false; };
            GC.OnWillPerformActionInvoker += a => null;
            _continuing = continuing; _settings = settings; Glance.Watch(GC, settings, () => _now != null); StandIns.Put(GC, settings);
        }

        readonly bool _continuing; readonly Settings _settings;
        public void Begin() { Settings.Shown(GC); _settings.Count(GC.Game); Start(GC.StartGame(_continuing)); Settle(); }

        object Start(IEnumerator e)
        {
            if (e == null || !Players && ByItself(e)) return null;
            var c = new Co { E = e };
            Step(c);
            if (!c.Done) _running.Add(c);
            return c;
        }

        /// Those of the open questions which the rules answer themselves where players open a game (Players).
        public static List<Activation> Itself(IEnumerable<Activation> open) => open.Where(a => a is SpiritPhaseActivation g && g.IsEnabled && g.ShouldUseActivationAutomatically).ToList();

        /// Growth that the rules do themselves at the end of the opening. What was half done when the game was saved goes on before that.
        bool ByItself(IEnumerator e) => Is(e, typeof(Activation), nameof(Activation.Proceed)) && Is(_now, typeof(GameController), nameof(GameController.RunStartOfGameCoroutines)) && !GC.IsContinuingMidCoroutine;

        /// Whether this is what the method gives back.
        static bool Is(IEnumerator e, Type of, string method) => e != null && e.GetType().DeclaringType == of && e.GetType().Name.StartsWith("<" + method + ">", StringComparison.Ordinal);

        void Step(Co c)
        {
            while (true)
            {
                var before = _now; _now = c.E;
                try { if (!c.E.MoveNext()) { c.Done = true; return; } }
                finally { _now = before; }
                object w = c.E.Current;
                if (w is IEnumerator ie) w = Start(ie);
                if (w is Co k && k.Done) continue;
                c.Wait = w;
                return;
            }
        }

        public void Settle()
        {
            for (int i = 0; i < 100000; i++)
            {
                bool any = false;
                foreach (var c in _running.ToList())
                {
                    if (c.Done || c.Wait is Co k && !k.Done || c.Wait is Until u && !u.Ready()) continue;
                    any = true;
                    Step(c);
                }
                _running.RemoveAll(c => c.Done);
                if (!any) return;
            }
            throw new InvalidOperationException("the game does not settle");
        }

        IEnumerator Ask(IEnumerable<Activation> questions, ActivationGroup group)
        {
            var list = questions.ToList();
            if (list.Count == 1 && _settings.Decided(list[0])) { list[0].AutoResolve(); yield return GC.StartCoroutine(list[0].Proceed()); }
            Exclusive.Add(list);
            while (!group.IsFinished)
            {
                yield return new Until { Ready = () => group.IsFinished || _chosen != null && list.Contains(_chosen) };
                if (group.IsFinished) break;
                var a = _chosen;
                _chosen = null;
                yield return GC.StartCoroutine(a.Proceed());
            }
            Exclusive.Remove(list);
        }

        /// The open questions. of: only these. To find out whether a question is open can take the rules long, so nobody should ask for all of them who needs a few.
        public List<Activation> Open(Func<Activation, bool> of = null) => Asked(out _).Where(a => (of == null || of(a)) && IsOpen(a)).ToList();
        /// Those among which the open ones are. exclusive: some have to be answered before all others, and only these come.
        public List<Activation> Asked(out bool exclusive) { var ex = Exclusive.SelectMany(l => l).ToList(); return (exclusive = ex.Any(IsOpen)) ? ex : GC.Activations.ToList(); }
        public static bool IsOpen(Activation a) => !a.IsProceeding && !a.ViewWillCallProceed && a.IsEnabled;
        public bool IsExclusive(Activation a) => Exclusive.Any(l => l.Contains(a));

        public void Proceed(Activation a)
        {
            _settings.Count(GC.Game);
            if (IsExclusive(a))
            {
                _chosen = a;
                Settle();
                if (_chosen != null) { _chosen = null; throw new InvalidOperationException("the question was not taken: " + a.ActivationString); }
            }
            else { Start(a.Proceed()); Settle(); }
        }

        /// Everything that goes on without a player: the start button and the next step of the turn.
        public bool Advance()
        {
            _settings.Count(GC.Game);
            var st = GC.Activations.OfType<StartOfGameActivation>().FirstOrDefault(a => a.CanBeUsedByView);
            if (st != null) { Start(st.Proceed()); Settle(); return true; }
            if (!GC.IsGameOver && GC.IsReadyToEnterNextState) { Start(GC.EnterNextState()); Settle(); return true; }
            return false;
        }
    }
}
