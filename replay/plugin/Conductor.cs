using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// Tells the game on the screen what to do at every question. A shadow of the game plays along without a screen, with the rules of the
    /// version the game was played with. When the screen shows something else than the shadow, it is put right with the shadow's state. This
    /// happens when the rules have changed since then. It has nothing of Unity, so that the tests can use it without the game.
    internal sealed class Conductor : IDisposable
    {
        public enum What { Wait, Give, Open, End, Lost }
        /// Itself: this answer is none of the players. The rules had given it themselves when the game was opened (Reopen).
        public sealed class Act { public What Do; public Activation Question; public Rebuilder.Step Answer; public byte[] State; public bool Players, Itself; }

        /// What the shadow knows about the game before an answer.
        private sealed class Sight { public string Look; public bool Saved; public Dictionary<string, string[]> Decks; }        // Saved: the game can be left there
        private const int Known = 200;                                             // answers of which this is kept, for the way back

        public readonly Tape Tape;
        /// The game was played with other rules than the ones on the screen.
        public bool Other;
        /// The number of the answer that comes next.
        public int At { get; private set; }
        public Action<string> Log = s => { };

        private readonly Worker worker = new Worker();
        private Worker.Job<Func<string, object[], object>> shadow;
        private Worker.Job<Sight> look; private int lookAt = -1;
        private Worker.Job<Dictionary<string, string[]>> order;                    // of all things after the players had opened the game again (Reopen)
        private Worker.Job<bool> stays; private int last;                          // whether it can go on there instead, and the answer at which it was opened last
        private readonly Dictionary<int, Sight> sights = new Dictionary<int, Sight>(); private readonly Queue<int> known = new Queue<int>();
        private List<Activation> itself = new List<Activation>(); private int itselfAt = -1;     // what the rules did themselves there when the players opened it
        private Worker.Job<byte[]> right; private int rightAt = -1;                // the state to put the screen right with
        private Worker.Job<object[]> further; private int furtherFrom = -1;
        private Worker.Job<Sight> ahead; private int aheadAt = -1;                 // what comes after an answer that is not asked for (Skips)
        private int decided = -1, times;                                           // the answer before which these rules asked for more, and how often (Decide)
        private readonly HashSet<int> sooner = new HashSet<int>();                 // answers these rules asked for before their turn (Sooner)
        private readonly List<int> left = new List<int>();                         // answers they did not ask for when it was their turn (Skips, Later)
        private Worker.Job<Sight> ending;                                          // the recorded end (Over)
        private Worker.Job<object[]> way;                                          // to another place: the state there, and the number of the answer that comes next
        private readonly HashSet<int> opened = new HashSet<int>();                 // the answers at which the screen was put right already
        private readonly HashSet<string> harmless = new HashSet<string>();         // differences that stay even then
        private bool alone;                                                        // the shadow does not work
        private bool refused;                                                      // the last answer did not fit the game on the screen

        public Conductor(Tape tape, Func<string, object[], object> rules)
        {
            Tape = tape;
            var bytes = tape.ToBytes();
            shadow = worker.Do(() => (Func<string, object[], object>)rules("shadow", new object[] { bytes }));
        }

        public void Dispose() => worker.Dispose();

        private static readonly Act Waiting = new Act { Do = What.Wait };

        // ---- the way to another place

        public bool Leaving => way != null;
        /// The number of the answer that comes next there. Until it is known, and when there is no such place, of the one that comes next here.
        public int To => way != null && Leads(way) ? (int)way.Result[1] : At;

        private static bool Leads(Worker.Job<object[]> way) => way.Done && way.Error == null && way.Result[0] != null;

        /// The phase the way leads to: an index in Tape.Phases. null: not known yet.
        public int? Phase => way == null || !Leads(way) ? (int?)null : ToStart ? (int)way.Result[2] : Tape.Phases.FindLastIndex(p => p.Step <= (int)way.Result[1]);
        /// The way leads to the very beginning of this phase.
        public bool ToStart => way != null && Leads(way) && way.Result.Length > 2;

        /// To the start of a phase: an index in Tape.Phases.
        public void Go(int phase) => way = new Worker.Job<object[]> { Result = new object[] { Tape.Phases[phase].Game, Tape.Phases[phase].Step, phase }, Done = true };

        /// Where the players had opened the game again before the answer number at, that is one place with it: the number of the first such step.
        public int Place(int at) { while (at > 0 && Tape.Steps[at - 1].Reload) at--; return at; }

        /// To the beginning of an action (Begins), counted from the place the way leads to already: the next one, or the one before. here: the
        /// next answer begins an action, so that the next one is the one after it.
        public void Seek(bool forward, bool here)
        {
            var before = way; int at = At;
            way = worker.Do(() =>
            {
                bool further = before != null && Leads(before);
                int from = further ? (int)before.Result[1] : at;
                if (!forward) from = Place(from);
                else if (further || here) do from++; while (from < Tape.Steps.Count && Tape.Steps[from - 1].Reload);
                var found = (object[])shadow.Result(forward ? "next" : "previous", new object[] { from });
                return found[0] == null && further ? before.Result : found;
            });
        }

        public void Stay() => way = null;

        /// The end of the way, to be opened. null: there is no such place.
        public Act Arrive()
        {
            if (!way.Done) return Waiting;
            var to = way; way = null;
            if (to.Error != null) Log($"No way there: {shadow.Error ?? to.Error}");
            if (!Leads(to)) return null;
            At = last = (int)to.Result[1]; opened.Clear(); opened.Add(At); sooner.Clear(); left.Clear(); lookAt = furtherFrom = rightAt = itselfAt = -1; itself.Clear(); refused = false;
            return new Act { Do = What.Open, State = (byte[])to.Result[0] };
        }

        /// Whether an action begins with the next answer: the players may do what they like (free), or the game can be left there, so that nothing
        /// is half done. null: not known yet.
        public bool? Begins(bool free)
        {
            if (At >= Tape.Steps.Count || Tape.Steps[At].Reload) return false;
            if (free || alone) return true;
            return lookAt != At || !look.Done ? (bool?)null : look.Error != null || look.Result.Saved;
        }

        /// Whether the next answer has its question among these. After the last one there is none.
        public bool Asks(IEnumerable<Activation> open) => At >= Tape.Steps.Count || !Reopens && Tape.Steps[At].Find(open, true) != null;
        /// Here the players had opened the game again: they had closed it before, or taken something back.
        public bool Reopens => !refused && At < Tape.Steps.Count && Tape.Steps[At].Reload;

        /// Lets the shadow go to the next answer already.
        public void Prepare()
        {
            int to = Reopens ? At + 1 : At;
            if (alone || lookAt == to || to >= Tape.Steps.Count) return;
            Expect(to);
            if (!Reopens) return;
            order = worker.Do(() => (Dictionary<string, string[]>)shadow.Result("order", new object[] { to }));
            int from = last; stays = worker.Do(() => (bool)shadow.Result("stays", new object[] { to - 1, from }));
        }

        /// The game rests where the players had opened it again. Mostly it was then as it had been before, and asks for all that they answered then:
        /// the screen just goes on, and that is null. What the rules did themselves when it was opened (Driver.Itself) is done on the screen first.
        /// Otherwise it opens the game again too. patient: the next phase may be about to begin, and what is asked may still come.
        public Act Reopen(GameController gc, IEnumerable<Activation> open, bool patient)
        {
            int then = At + 1;
            if (then == Tape.Steps.Count) { At = then; return null; }
            if (!alone)
            {
                Prepare();
                if (!look.Done || !order.Done || !stays.Done) return Waiting;
                if (look.Error == null && (stays.Error != null || stays.Result))
                {
                    if (itself.Count == 0 && itselfAt != At && (itself = Driver.Itself(open)).Count > 0) itselfAt = At;
                    if (itself.Count > 0)
                    {
                        var question = itself[0]; itself.RemoveAt(0);
                        return new Act { Do = What.Give, Answer = Rebuilder.Step.To(question), Question = question, Itself = true };
                    }
                    bool twice = Tape.Steps[then].Reload;
                    if (Seen(Look.Of(gc.Game)) == Seen(look.Result.Look) && (twice || Tape.Steps[then].Find(open, true) != null))
                    {
                        if (order.Error == null) Driver.Order(gc, order.Result);
                        At = then;
                        return twice ? Waiting : null;
                    }
                    if (patient) return Waiting;
                }
            }
            if (!alone && look.Error == null) Log($"The game is opened again before answer {then}: {string.Join("; ", Look.Differences(Seen(Look.Of(gc.Game)), Seen(look.Result.Look)).Take(6).DefaultIfEmpty(stays.Result ? "it is not asked" : "it would go on differently"))}");
            return Open(Tape.Steps[At].Game, then, players: true);
        }

        /// The game rests, and these questions are open. exact: only the very question of the next answer will do. In a game that was opened again
        /// some have another number. patient: it may still come. waits: the game does not go on without an answer to one of them.
        public Act Next(Game game, IEnumerable<Activation> open, bool exact, bool patient, bool waits)
        {
            if (refused) return alone ? new Act { Do = What.Lost } : Further(At);
            while (sooner.Contains(At) && Tape.Steps[At].Find(open) == null) { sooner.Remove(At++); furtherFrom = -1; }
            if (Reopens) return Waiting;
            if (At >= Tape.Steps.Count) return !Tape.Complete || !waits ? new Act { Do = What.End } : exact || patient && !Other ? Waiting : Decide(game, open) ?? new Act { Do = What.End };
            var step = Tape.Steps[At];
            var question = step.Find(open, !exact || opened.Contains(At));
            if (question == null)
            {
                if (patient && (exact || !Other)) return Waiting;
                if (!alone && Skips(game, open) != false) return Waiting;
                if (waits && Decide(game, open) is Act more) return more;
                if (patient) return Waiting;
                // the question does not come: go on where the shadow can open the game again
                if (alone) return new Act { Do = What.Lost };
                if (furtherFrom < 0) Log($"Answer {At} has no question: {step.D}\n  open: {string.Join("\n        ", open.Select(a => a.GetType().Name + " " + a.ActivationString).Take(6))}");
                return Further(opened.Contains(At) ? At + 1 : At);
            }
            if (!alone)
            {
                Prepare();
                if (!look.Done) return Waiting;
                if (look.Error != null) { alone = true; Log($"The game cannot be followed from answer {At} on: {(shadow.Error ?? look.Error)}"); }
                else if (sooner.Count == 0)
                {
                    string mine = Seen(Look.Of(game)), theirs = Seen(look.Result.Look);
                    if (rightAt != At && Ordered(mine, theirs))
                    {
                        Driver.Stack(game, look.Result.Decks); mine = Seen(Look.Of(game));
                        Log($"The decks are in another order before answer {At}{(mine == theirs ? "" : ", and stay so")}");
                    }
                    if (opened.Contains(At)) Same(mine, theirs, true);
                    else if (rightAt == At || !Same(mine, theirs, false) && look.Result.Saved)
                    {
                        if (rightAt != At) { int at = rightAt = At; right = worker.Do(() => (byte[])shadow.Result("open", new object[] { at })); }
                        if (!right.Done) return Waiting;
                        if (right.Result != null) return Open(right.Result, At);   // null: then at the next place
                    }
                }
            }
            At++; furtherFrom = -1;
            return new Act { Do = What.Give, Answer = step, Question = question };
        }

        /// Whether the next answer is not asked for because these rules decide it themselves: then the game is what it is after that answer, and asks for
        /// the one that comes then. null: not known yet. After true that one is next.
        private bool? Skips(Game game, IEnumerable<Activation> open)
        {
            int then = At + 1;
            if (then >= Tape.Steps.Count || Tape.Steps[then].Reload || Tape.Steps[then].Find(open, true) == null) return false;
            if (aheadAt != then) { aheadAt = then; ahead = See(then); }
            if (!ahead.Done) return null;
            if (ahead.Error != null || Look.Differences(Seen(Look.Of(game)), Seen(ahead.Result.Look)).Any(d => !harmless.Contains(d))) return false;
            Log($"Answer {At} is not asked for: {Tape.Steps[At].D}");
            left.Add(At); At = then; furtherFrom = -1;
            return true;
        }

        /// What only these rules ask: in the recorded game it was done without a question, as there is nothing to be chosen or it does not matter much, like
        /// the order in which the lands are ravaged. If it does, the screen is put right afterwards. null: there is no such thing.
        private Act Decide(Game game, IEnumerable<Activation> asked)
        {
            if (decided == At && times >= 20) return null;
            if ((Later(asked) ?? Sooner(asked)) is Act given) return given;
            var asks = asked.Take(2).ToList(); if (asks.Count != 1) return null;
            var question = asks[0]; var d = new Decision { Type = question.GetType().Name, Key = question.ActivationString };
            bool only;
            switch (question)
            {
                case DealDamageActivation damage: only = damage.DamageTargets.Count() == 1; break;
                case PushPiecesActivation push: only = push.PieceChoices.Count() == 1 && push.PushDestinationChoices.Count() == 1; break;
                case GatherPiecesActivation gather: only = gather.PieceChoices.Count() == 1; break;
                default: only = question.GetType().GetMethod("GetChoices") != null && Decision.Choices(question).Count == 1; break;
            }
            // a question of the kind that comes next may be the very one, only not recognised
            if (!only && At < Tape.Steps.Count && Tape.Steps[At].D?.Type == d.Type) return null;
            Decision told = null;
            if (!only && !alone && At < Tape.Steps.Count)
            {
                Prepare(); if (!look.Done) return Waiting;
                if (look.Error == null) told = new Told(Seen(Look.Of(game)), Seen(look.Result.Look), Enumerable.Range(At, PhaseEnd - At).Select(i => Tape.Steps[i]).Where(s => !s.Reload)).Answer(question);
            }
            if (told != null) d = told;
            else if (question.CanAutoResolve) d.Kind = "auto";
            else if (question.GetType().GetMethod("GetChoices") != null) { d.Kind = "index"; d.A = Decision.Choices(question).Take(1).ToArray(); d.B = new[] { "0" }; }
            else return null;
            Count();
            Log($"Only asked here, before answer {At}: {d}");
            return new Act { Do = What.Give, Answer = new Rebuilder.Step { D = d }, Question = question, Itself = true };
        }

        private int PhaseEnd => Tape.Phases.Where(p => p.Step > At).Select(p => p.Step).DefaultIfEmpty(Tape.Steps.Count).First();

        /// These rules may ask for something before the game's own did: then the players answered it a little later, in the same phase. When its turn
        /// comes it is not asked for any more, and until then the screen is ahead of the recorded game.
        private Act Sooner(IEnumerable<Activation> asked)
        {
            int end = PhaseEnd;
            for (int i = At + 1; i < end && !Tape.Steps[i].Reload; i++)
            {
                if (sooner.Contains(i) || !(Tape.Steps[i].Find(asked) is Activation question)) continue;
                sooner.Add(i); Count();
                Log($"Answer {i} is asked for before answer {At}: {Tape.Steps[i].D}");
                return new Act { Do = What.Give, Answer = Tape.Steps[i], Question = question, Itself = true };
            }
            return null;
        }
        /// Or they ask for it later: then that answer was left out when its turn came.
        private Act Later(IEnumerable<Activation> asked)
        {
            int begin = Tape.Phases.Where(p => p.Step <= At).Select(p => p.Step).DefaultIfEmpty(0).Last();
            foreach (int i in left.Where(i => i >= begin))
            {
                if (!(Tape.Steps[i].Find(asked) is Activation question)) continue;
                left.Remove(i); Count();
                Log($"Answer {i} is asked for only now, before answer {At}");
                return new Act { Do = What.Give, Answer = Tape.Steps[i], Question = question, Itself = true };
            }
            return null;
        }
        private void Count() { times = decided == At ? times + 1 : 1; decided = At; }

        /// The game on the screen did not take the last answer. It goes on where the shadow can open it after that.
        public void Refused(string why) { refused = true; furtherFrom = -1; Log($"Answer {At - 1} does not fit the game on the screen ({why}): {Tape.Steps[At - 1].D}"); }

        /// The game on the screen is over. null: that is right. It may end a few answers sooner than the recorded one, if only as that did.
        public Act Over(Game game)
        {
            if (alone || !Enumerable.Range(At, Tape.Steps.Count - At).Any(i => !Tape.Steps[i].Reload && !sooner.Contains(i))) return null;
            var on = Further(At + 1); if (on.Do != What.Lost) return on;
            ending = ending ?? See(Tape.Steps.Count); if (!ending.Done) return Waiting;
            return ending.Error == null && Ending.Match(ending.Result.Look).Value == Ending.Match(Look.Of(game)).Value ? null : on;
        }
        private static readonly Regex Ending = new Regex(@"EndingResult=\w*");

        private Act Further(int from)
        {
            if (furtherFrom != from) { furtherFrom = from; further = worker.Do(() => (object[])shadow.Result("next", new object[] { from })); }
            if (!further.Done) return Waiting;
            if (further.Error != null) Log($"No way on from answer {from}: {further.Error}");
            return further.Error == null && further.Result[0] != null ? Open((byte[])further.Result[0], (int)further.Result[1]) : new Act { Do = What.Lost };
        }

        private void Expect(int at)
        {
            lookAt = at;
            look = See(at);
        }

        private Worker.Job<Sight> See(int at)
        {
            lock (sights) if (sights.TryGetValue(at, out var had)) return new Worker.Job<Sight> { Result = had, Done = true };
            return worker.Do(() =>
            {
                var r = (object[])shadow.Result("before", new object[] { at });
                var there = Driver.Unpack((byte[])r[0]); var sight = new Sight { Look = Look.Of(there), Saved = (bool)r[1], Decks = Driver.Decks(there) };
                lock (sights)
                {
                    if (!sights.ContainsKey(at)) known.Enqueue(at);
                    sights[at] = sight;
                    if (known.Count > Known) sights.Remove(known.Dequeue());
                }
                return sight;
            });
        }

        /// Whether only the order is another one.
        private bool Ordered(string mine, string theirs) { if (mine == theirs || harmless.Contains("order")) return false; var d = Look.Differences(mine, theirs); return d.Count == 1 && d[0] == "order"; }

        /// Other rules put the invader cards on their discard pile in another order, turn over the one for exploring a little sooner or later, and note
        /// down at another moment that a spirit grows. The card of an event lies beside the island while it is dealt with, and older rules leave it on its
        /// deck, turned over. Which neighbours an isolated land keeps is noted down with the effect that isolates it, and in older rules with the spirit.
        /// Effects have lists of lands with nothing but the name of the class, which is another one in older rules, and some things they do not know at
        /// all (verify/replay/differs written). Nobody can see any of that.
        private string Seen(string look) => Seen(look, Other);
        public static string Seen(string look, bool other)
        {
            if (!other) return look;
            List<string> Cards(Match m) => m.Value.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).ToList(); var up = new List<string>();
            string Sorted(IEnumerable<string> cards) => string.Join(", ", cards.OrderBy(c => c, StringComparer.Ordinal));
            look = Events.Replace(Discarded.Replace(Unseen.Replace(look, ""), m => Sorted(Cards(m))), m => { var all = Cards(m); up = all.Where(c => c.EndsWith("-True")).ToList(); return string.Join(", ", all.Except(up)); });
            look = Turned.Replace(Beside.Replace(look, m => Sorted(Cards(m).Concat(up))), m => m.Value.Replace("-True", "").Replace("-False", ""));
            return Kept.Replace(look, m => { int i = look.LastIndexOf(Spirit, m.Index, StringComparison.Ordinal); return i >= 0 && string.CompareOrdinal(look, i + Spirit.Length, "FinderOfPathsUnseen", 0, 19) == 0 ? m.Value : ""; });
        }
        private const string Spirit = "[Spirit: Identifier=";
        private static readonly Regex Unseen = new Regex(@"SpiritPhaseStatus=\S*|Handelabra(\.\w+)+|PerPresenceOfSpiritInLand=.*?(?= AffectedLands=)|ForSpecificTargets=\[[^\]]*\]|(AllowedElements|AffectsNonPowerRanges|DoNotRemoveForGameOver)=[^\s\]]*"), Discarded = new Regex(@"(?<=DiscardSlot: )[^\r\n]*"),
            Turned = new Regex(@"(?<=\nInvader Slots=)[^\r\n]*"), Events = new Regex(@"(?<=\nEvent Deck=)[^\r\n]*"), Beside = new Regex(@"(?<=\nPlayArea=)[^\r\n\]]*"), Kept = new Regex(@"(?<=TemporaryAdjacency=)[^\]]*");

        private bool Same(string mine, string right, bool putRight)
        {
            var d = Look.Differences(mine, right);
            if (putRight) harmless.UnionWith(d); else d.RemoveAll(harmless.Contains);
            if (d.Count > 0) Log($"{(putRight ? "Still different" : "Different")} before answer {At} (turn {Tape.Turns.Count(t => t.Step <= At)}): {string.Join("; ", d.Take(12))}{(d.Count == 1 && d[0] == "order" ? Place(mine, right) : "")}");
            return d.Count == 0;
        }

        /// Where the order begins to be another one.
        private static string Place(string mine, string right)
        {
            int i = 0; while (i < mine.Length && i < right.Length && mine[i] == right[i]) i++;
            string Part(string s) => s.Substring(Math.Max(0, i - 50), Math.Min(s.Length, i + 50) - Math.Max(0, i - 50));
            return $" ({Part(mine)} | {Part(right)})";
        }

        private Act Open(byte[] state, int at, bool players = false) { At = last = at; opened.Add(at); sooner.Clear(); left.Clear(); furtherFrom = itselfAt = -1; itself.Clear(); refused = false; return new Act { Do = What.Open, State = state, Players = players }; }
    }
}
