using System;
using System.Collections.Generic;
using Handelabra.SpiritIsland.Engine.Controller;

namespace SpiritIslandReplay
{
    /// What a replay needs of the game on the screen.
    internal interface IScreen
    {
        float Now { get; }                         // seconds
        bool Loading { get; }                      // a game is being opened: nothing can be asked of the screen
        bool Covered { get; }                      // the menu or another screen lies on top: the game holds its breath
        bool Busy { get; }                         // something happens that ends without a player
        string Doing { get; }                      // and what: as long as this changes, it goes on
        bool Showing { get; }                      // an action is being shown. To open another game now would cut it off
        GameController Game { get; }
        List<Activation> Asked { get; }            // the questions the game waits for. Everything else waits for them too
        List<Activation> Free { get; }             // what the players may do now
        void Open(byte[] state, bool asked, bool players);     // asked: the user wants to go there. players: they had opened the game there, too (Driver.Players)
        /// Shows what an answer is going to do, before it is given: how it looks after so many seconds. true: that was all.
        bool Show(Rebuilder.Step answer, Activation question, float seconds);
        void Hide();                               // what Show has put there
        void Give(Rebuilder.Step answer, Activation question, bool free);
    }

    /// Plays a tape on the screen: when to give the next answer, when to wait, and the way to other phases and actions. An action is what a
    /// player begins, with all that is asked and done until it is over: a power, a card, a part of the growth. To go back or to skip one the
    /// game is opened at another place, and it can be opened where it saves itself: after nearly every action, but not in the first part of
    /// the growth. It has nothing of Unity, so that the tests can use it without the game.
    internal sealed class Player : IDisposable
    {
        public const float Pace = 1f;              // seconds a question is on the screen before its answer comes
        public const float Short = 0.4f;           // the same for a power: to show what it is used on takes its time too
        public const float Patience = 3f;          // and the seconds after that in which a question that is missing may still come,
        public const float Exact = 0.5f;           // at first only this very question
        public const float Cut = 2f;               // seconds in which an action that is being shown may end before the replay goes somewhere else
        public const float Stuck = 30f;            // seconds without anything new, after which the replay no longer waits for the end of what happens

        public readonly Tape Tape;
        public bool AtEnd { get; private set; }
        public bool Lost { get; private set; }     // the replay cannot go on from here

        private readonly Conductor conductor;
        private readonly IScreen screen;
        private Activation given;
        private float tick, restAt = -1, givenAt, goingAt, doingAt;
        private string doing;
        private bool paused, now;                  // now: the next answer does not wait for its time
        private int step = -1;                     // in the pause one action is played: the answer it begins with
        private bool onward;                       // the way to another place is one to the next action
        private bool settled = true;               // false: another place was opened, an action has ended, or the rules had gone on there, and the game goes on until it asks for the next one
        private bool held;                         // in the pause at the very beginning of a phase in which the game acts first (Acts)
        private int here = -1;                     // the phase on the screen
        private Conductor.Act show; private bool showFree; private float shown;       // the answer that is being shown, for so many seconds

        public Player(Tape tape, Func<string, object[], object> rules, IScreen screen, Action<string> log)
        {
            Tape = tape; this.screen = screen;
            conductor = new Conductor(tape, rules) { Log = log };
            Settings = tape.With(() => conductor.At);
        }

        /// Whether the game was played with other rules than the ones on the screen.
        public bool Other { set => conductor.Other = value; }

        public void Dispose() => conductor.Dispose();

        /// The number of the answer that comes next.
        public int At => conductor.At;
        public bool Paused { get => paused; set { paused = value; step = -1; held = false; } }
        /// On the way to another phase or action.
        public bool Going => conductor.Leaving;
        /// Nothing new may begin on the screen.
        public bool Holding => Going || Still && !AtEnd;
        private bool Still => paused && step < 0 && (settled || held);
        /// What the screen decides for the rules now.
        public Settings Settings { get; }

        // ---- turns and phases

        /// The phase on the screen, or the one the replay is on its way to: an index in Tape.Phases, -1 before the first.
        public int Phase => (Going ? conductor.Phase : null) ?? here;
        /// Its turn: an index in Tape.Turns.
        public int Turn => Phase < 0 ? -1 : Tape.Turns.FindIndex(t => t.Turn == Tape.Phases[Phase].Turn);

        /// From the first phase there is a way back to its beginning.
        public bool HasPreviousPhase => Phase > 0 || Phase == 0 && !Going && (AtEnd || conductor.At > Tape.Phases[0].Step);
        public bool HasNextPhase => Phase + 1 < Tape.Phases.Count;
        public void PreviousPhase() { if (HasPreviousPhase) To(Math.Max(0, Phase - 1)); }
        public void NextPhase() { if (HasNextPhase) To(Phase + 1); }

        public bool HasPreviousTurn => HasPreviousPhase;
        public bool HasNextTurn => Turn + 1 < Tape.Turns.Count;
        public void PreviousTurn() { if (HasPreviousTurn) ToTurn(Math.Max(0, Turn - 1)); }
        public void NextTurn() { if (HasNextTurn) ToTurn(Turn + 1); }
        /// To the beginning of a turn: an index in Tape.Turns.
        public void ToTurn(int turn) => To(Tape.Phases.IndexOf(Tape.Turns[turn]));

        private void To(int phase) { Leave(); conductor.Go(phase); }
        private void Leave() { onward = false; if (!Going) goingAt = screen.Now; }

        /// Whether the game does something in this phase before a player is asked, or nobody is asked at all. In the pause the replay rests at
        /// the very beginning of such a phase. In the others it goes on to the first question.
        private bool Acts(int phase)
        {
            var p = Tape.Phases[phase];
            int then = phase + 1 < Tape.Phases.Count ? Tape.Phases[phase + 1].Step : Tape.Steps.Count;
            return then == p.Step || p.Phase != "Spirit Phase" && !p.Phase.EndsWith("Power Phase");
        }

        private int Here()
        {
            var game = screen.Game;
            if (game.StateController == null) return -1;                 // the game has not begun yet
            int found = Tape.Phases.FindLastIndex(p => p.Turn == game.TurnIndex && p.Phase == game.StateController.Title);
            return found >= 0 ? found : Tape.Phases.FindLastIndex(p => p.Step <= conductor.At);
        }

        // ---- actions

        public bool HasPreviousAction => Tape.Phases.Count > 0 && conductor.Place(conductor.To) > Tape.Phases[0].Step;
        public bool HasNextAction => !AtEnd && !Lost && (conductor.To < Tape.Steps.Count || Still && !Going);

        /// To the beginning of the action that is being shown, or when it is at the beginning of one to the one before.
        public void PreviousAction() { if (HasPreviousAction) { Leave(); conductor.Seek(false, false); } }

        /// The next action is shown, in the pause only this one. What is left of the one that is being shown is skipped: then the replay is at
        /// the beginning of the next one. After the last one there is none: then what is left of it is shown.
        public void NextAction()
        {
            if (!HasNextAction) return;
            if (held && !Going) { held = false; return; }                // what the game does by itself, up to the first question
            if (conductor.To == Tape.Steps.Count) { step = conductor.At; return; }       // or up to its end
            if (!Going && Resting && conductor.Begins(screen.Asked.Count == 0) != false) { now = true; step = paused ? conductor.At : -1; return; }
            Leave(); onward = true; conductor.Seek(true, screen.Loading);
        }

        /// The screen waits for the next answer.
        private bool Resting => !screen.Loading && show == null && given == null && (screen.Asked.Count > 0 || !screen.Busy);

        /// Something went wrong. Another phase may still work.
        public void Stop() { Lost = true; show = null; now = false; conductor.Stay(); }

        // ---- every frame

        public void Tick()
        {
            float passed = screen.Now - tick; tick = screen.Now;
            if (screen.Loading || screen.Covered) { Wait(); doing = null; return; }
            if (Going)
            {
                if (screen.Showing && screen.Now - goingAt < Cut) return;
                int? phase = conductor.Phase; bool start = conductor.ToStart;
                var there = conductor.Arrive();
                if (there == null && onward && paused && step < 0) step = conductor.At;
                if (there == null || there.Do == Conductor.What.Wait) return;
                here = phase ?? here; held = paused && start && Acts(here);
                step = -1; now = AtEnd = Lost = false;
                Do(there, asked: true);
                return;
            }
            here = Here();
            // whether the game has taken the answer
            if (given != null && !(given.IsActivated && given.HasViewGivenInfo && !given.IsProceeding && !given.ViewWillCallProceed && screen.Now - givenAt < Patience)) given = null;
            if (Still && !held && conductor.Reopens && Resting) settled = false;                    // not yet at the next action
            if (AtEnd || Lost || Still || screen.Game.IsGameOver)                                   // when the game is over, Over() goes on
            {
                if (Still && !AtEnd && !Lost && !screen.Game.IsGameOver && (held || Resting)) conductor.Prepare();
                Wait(); doing = null;
                return;
            }
            if (show != null)
            {
                shown += passed;
                if (screen.Show(show.Answer, show.Question, shown)) Give();
                return;
            }
            if (given != null) return;
            var asked = screen.Asked;
            bool free = asked.Count == 0;
            if (free && screen.Busy && !NothingNew()) { Wait(); return; }
            if (restAt < 0) { restAt = screen.Now; conductor.Prepare(); }
            float rest = screen.Now - restAt;
            if (conductor.Reopens)
            {
                var again = conductor.Reopen(screen.Game, free ? screen.Free : asked, rest < Patience);
                if (again != null) { Do(again, free); return; }
            }
            if (step >= 0 && conductor.At != step)
            {
                var begins = conductor.Begins(free);
                if (begins == true) { step = -1; settled = false; }
                if (begins != false) return;
            }
            if (paused && step < 0)
            {
                settled = rest > Patience || conductor.Asks(free ? screen.Free : asked);
                return;
            }
            float pace = now ? 0f : conductor.At < Tape.Steps.Count && Tape.Steps[conductor.At].D?.Type == nameof(UsePowerActivation) ? Short : Pace;
            if (rest >= pace) Do(conductor.Next(screen.Game.Game, free ? screen.Free : asked, rest < pace + Exact, rest < pace + Patience, !free), free);
        }

        private void Wait() => restAt = -1;

        /// Whether the screen has been busy with the same thing for too long.
        private bool NothingNew()
        {
            string now = screen.Doing;
            if (now != doing) { doing = now; doingAt = screen.Now; }
            return screen.Now - doingAt > Stuck;
        }

        /// The game on the screen has shown its last action. To be called until it is true: then this is the end of the replay.
        public bool Over()
        {
            if (Going) return false;
            var act = conductor.Over(screen.Game.Game);
            if (act == null) AtEnd = true; else Do(act);
            return AtEnd || Lost;
        }

        private void Do(Conductor.Act act, bool free = false, bool asked = false)
        {
            switch (act.Do)
            {
                case Conductor.What.Give:
                    restAt = -1; now = false; settled = !act.Itself;
                    show = act; showFree = free; shown = 0f;
                    conductor.Prepare();                                             // while the screen shows this answer the shadow goes to the next one
                    if (screen.Show(act.Answer, act.Question, shown)) Give();
                    break;
                case Conductor.What.Open:
                    given = null; show = null; restAt = -1; settled = false;
                    screen.Hide();
                    screen.Open(act.State, asked, act.Players);
                    break;
                case Conductor.What.End: AtEnd = true; break;
                case Conductor.What.Lost: Lost = true; break;
            }
        }

        private void Give()
        {
            var act = show; show = null;
            screen.Hide();
            given = act.Question; givenAt = screen.Now;
            try { Settings.Count(screen.Game.Game); screen.Give(act.Answer, act.Question, showFree); }
            catch (Rebuilder.Unfit e) { given = null; restAt = -1; conductor.Refused($"{e.Message}, for {act.Question.ActivationString}"); }
        }
    }
}
