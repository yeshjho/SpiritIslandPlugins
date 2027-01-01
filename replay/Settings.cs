using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Controller.Scenarios;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// What the screen decides for the rules: players can turn two questions on and off, what they own tells which boards may still be added, and
    /// only by showing the game it can draw lots. None of this is written into the record.
    public sealed class Settings
    {
        /// Whether Finder of Paths Unseen is asked about 'Open the Ways' at an action of the invader phase. A player can turn that off for the rest
        /// of a phase.
        public Func<GameAction, bool> Ways = a => true;
        /// Whether the players are asked which of its neighbours an isolated land keeps. There is a switch for that in the menu, and without it the
        /// game decides, except for the actions of the players.
        public Func<SetAdjacencyActivation, bool> Near = a => true;
        /// What the screen had been told here before the rules asked, one of the words of Glance. null: nothing, the rules asked first.
        public Func<Glance.Point, string> Glanced = p => null;
        /// The pieces of the recorded game that were only made for a preview (StandIns).
        public HashSet<string> Unseen = new HashSet<string>();
        /// To be told before an answer and before every action: then the next piece gets the number it had.
        public void Count(Game g) => StandIns.Pass(g, Unseen);
        /// The boards that are added during the game, in their order. null: nobody knows.
        public string[] Boards;

        /// To be told before the game begins, and when it is opened again. The screen then shows the spirit whose turn it is. With A Diversity of
        /// Spirits and one player that is when their order is drawn (GameViewController.UpdateADiversityOfSpiritsFocus), before the first of them
        /// needs it: so everything that comes by chance later comes from other numbers.
        public static void Shown(GameController gc) { if (!gc.IsGameMultiplayer) gc.ScenarioController?.AskNextSpirit(); }

        /// To be told before every action (GameViewController.CheckActionForFinderSpecialRule).
        public void Tell(GameAction action)
        {
            var gc = action.GameController; var state = gc.StateController; Count(gc.Game);
            var finder = gc.SpiritControllers.FirstOrDefault(s => s.Identifier == "FinderOfPathsUnseen");
            if (finder != null) finder.AskWays(state != null && (state.IsInvaderPhase || state.IsSlowPower && action.SourceScenarioController is TheGreatRiverScenarioController) && Ways(action));
            gc.SetAskAdjacenciesForRuleActions(true);
        }

        /// What tells an action from the others between two answers: the phase, what kind of action it is, and its name.
        public static string Key(GameAction a) => $"{a.GameController.StateController?.GetType().Name} {a.GetType().Name} {Decision.Norm(a.Descriptor ?? "")}";

        /// Whether a question about 'Open the Ways' (its key) belongs to this action, or to one that is not over. It begins with the name of the action.
        /// exact: with the same numbers in it, too.
        public static Func<string, bool> Asked(GameAction action, bool exact = false)
        {
            List<string> names = null; string Of(string s) => exact ? s : Decision.Norm(s);
            return key =>
            {
                names = names ?? action.GameController.UnresolvedGameActions.Concat(new[] { action }).SelectMany(Names).Select(Of).ToList();
                string about = Before.Replace(Of(key), ""); return names.Any(n => about.StartsWith(n, StringComparison.Ordinal));
            };
        }
        /// Up to 1.0.9516 a question that comes up once a card has been flipped says nothing about the card (BaseController.SetUpCardForAdjacencyCheck).
        static IEnumerable<string> Names(GameAction a)
        {
            if (!string.IsNullOrEmpty(a.Descriptor)) yield return a.Descriptor;
            // which lands the card is about can be changed before the question comes, and then it is in its name, too, after what is done there ('Fortune Seekers'). No other name of an action
            // changes in between
            if (a is ResolveInvaderCardAction card && $"{a.GetType().Name}-{card.InvaderCardBeingResolved.Descriptor}-" is var its && a.Descriptor?.StartsWith(its, StringComparison.Ordinal) == true)
                yield return a.Descriptor.Substring(0, a.Descriptor.IndexOf('-', its.Length) + 1);
            if (string.IsNullOrEmpty(a.Descriptor) || a is ResolveEventCardAction || a is ResolveFearCardAction || a is ResolveInvaderCardAction) yield return "-";
        }
        static readonly Regex Before = new Regex("^SetAdjacency-FinderOfPathsUnseen--(SpiritUniqueAction-FinderOfPathsUnseen-+True-+)?", RegexOptions.Compiled);

        /// Whether the game decides this question by itself.
        public bool Decided(Activation a) => a is SetAdjacencyActivation s && s.Place() != null && !Near(s);

        /// The boards that may still be added (GameViewController.HandleGetAvailableIslandBoards). The game takes one of them by chance. Which ones
        /// there were nobody knows, but which one it took, and then no other is offered: so chance is asked once here too.
        public IEnumerable<string> Free(GameController gc, bool thematic)
        {
            int added = gc.Journal.JournalEntries.Count(e => IsBoard(e as UseActivationJournalEntry));
            if (Boards != null && added < Boards.Length) return new[] { Boards[added] };
            // none was added here: there was no place for it, or all were on the island already
            if (Boards != null && gc.IslandBoardControllersInPlay.Count() >= Older.Boards) return new string[0];
            return (thematic ? Constants.AllThematicBoardsInOrder : Constants.AllNonThematicBoardsInOrder).Where(b => gc.FindIslandBoardController(b) == null).ToList();
        }

        static bool IsBoard(UseActivationJournalEntry u) => u?.ActivationType == nameof(AddNewBoardActivation);
        /// The boards that were added, from the record: "AddNewBoardActivation-[G]-B]".
        public static string[] Added(IEnumerable<JournalEntry> record) =>
            record.OfType<UseActivationJournalEntry>().Where(IsBoard).Select(u => u.ActivationInstanceIdentifier.Split('[', ']')[1]).ToArray();
    }
}
