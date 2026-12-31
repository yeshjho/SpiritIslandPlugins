// What engines of older versions call by another name, or do not know yet. The rest of the library only knows the names that are used here.
// Older.props says what the engine at hand lacks. A version whose record does not say when a phase begins (before 1.0.8963) cannot be replayed at all.
#if ONLY_LANDS
global using IslandLocationController = Handelabra.SpiritIsland.Engine.Controller.LandController;
#endif
#if NO_ELEMENT_SET
global using ElementSet = System.Collections.Generic.Dictionary<Handelabra.SpiritIsland.Engine.ElementType, int>;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    internal static class Older
    {
        // ---- places: at first only lands could be meant, then also the parts of the island that are no lands
#if ONLY_LANDS
        public static List<LandController> Allowed(this SetAdjacencyActivation a) => a.AllowedLands;
        public static LandController Place(this SetAdjacencyActivation a) => a.LandToSetAdjacency;
        public static LandController Place(this PushPiecesActivation a) => a.LandToPushFrom;
        public static LandController Place(this GatherPiecesActivation a) => a.LandToGatherInto;
        public static LandController Place(this PieceController p) => p.NativeOwnerLand;
        public static IEnumerable<LandController> Places(this PieceController p) => p.OwnerLands;
        public static IEnumerable<LandController> Places(this ChoosePieceTypesForPiecesActivation a) => a.AffectedLands;
        public static IEnumerable<LandController> Places(this GameController gc, BaseController source) => gc.FindLandControllers(source, l => true);
#else
        public static List<IslandLocationController> Allowed(this SetAdjacencyActivation a) => a.AllowedIslandLocations;
        public static IslandLocationController Place(this SetAdjacencyActivation a) => a.IslandLocationToSetAdjacency;
        public static IslandLocationController Place(this PushPiecesActivation a) => a.IslandLocationToPushFrom;
        public static IslandLocationController Place(this GatherPiecesActivation a) => a.IslandLocationToGatherInto;
        public static IslandLocationController Place(this PieceController p) => p.NativeOwnerIslandLocation;
        public static IEnumerable<IslandLocationController> Places(this PieceController p) => p.OwnerIslandLocations;
        public static IEnumerable<IslandLocationController> Places(this ChoosePieceTypesForPiecesActivation a) => a.AffectedIslandLocations;
        public static IEnumerable<IslandLocationController> Places(this GameController gc, BaseController source) => gc.FindIslandLocationControllers(source, l => true);
#endif

        /// The neighbours a land keeps when nobody is asked.
        public static IEnumerable<IslandLocationController> Default(this SetAdjacencyActivation a) =>
#if NO_MOST_NEIGHBOURS
            a.AllowedLands.Take(a.AutoResolveToNoAdjacencies ? 0 : a.AllowedLands.Count);
#elif NO_DEFAULT_NEIGHBOURS
            a.AllowedLands.Take(a.AutoResolveToNoAdjacencies ? 0 : a.MaxNumberOfAdjacencies ?? a.AllowedLands.Count);
#else
            a.DefaultAdjacencies;
#endif

        /// The lands 'Open the Ways' has joined for good.
        public static IEnumerable<IslandLocationController> Joined(this SetAdjacencyActivation a) =>
#if NO_WAYS
            null;
#else
            a.ControllerSettingAdjacency.GetLandsWithStoredTemporaryAdjacency();
#endif

        /// Whether the spirit is asked about 'Open the Ways' at what the rules do.
        public static void AskWays(this SpiritController finder, bool ask)
        {
#if !NO_WAYS
            finder.SetShouldAskForSpecialRuleOnRuleAction(ask);
#endif
        }

        public static void AskNextSpirit(this ScenarioController scenario)
        {
#if !NO_NEXT_SPIRIT
            scenario.AskForNextSpiritToPerformSpiritPhase();
#endif
        }

        /// So many boards an island can have.
        public const int Boards =
#if NO_MOST_BOARDS
            6;
#else
            Constants.MaxNumberOfBoardsPerIsland;
#endif

        public static void Flush(this GameController gc)
        {
#if !NO_PIECE_CACHE
            gc.FlushPieceCache();
#endif
        }

        // ---- powers

        /// Targets a power has beyond its own.
        public static IEnumerable<PowerTargetController> Extra(this UsePowerActivation p) =>
#if NO_EXTRA_TARGETS
            null;
#elif NO_EXTRA_TARGET
            p.ExtraPowerTargetChoices?.Select(e => e.Item1);
#else
            p.ExtraPowerTargetChoices?.Select(e => e.PowerTarget);
#endif

        /// The elements that stand in for each other (the aspect Dark Fire).
        public static IEnumerable<ElementType> Alike(this SpiritController s) =>
#if NO_ELEMENT_SET
            null;
#else
            s.InterchangeableElementTypes;
#endif

        public static ElementSet Set(IEnumerable<ElementType> alike, IEnumerable<ElementType> elements) =>
#if NO_ELEMENT_SET
            elements.GroupBy(e => e).ToDictionary(e => e.Key, e => e.Count());
#else
            new ElementSet(alike, elements);
#endif

        // ---- questions

        /// The kinds that are left out of what the screen proposes.
        public static PieceTypeGroup LeftOut(this ChoosePieceTypesForPiecesActivation a) =>
#if NO_KIND_TO_LEAVE_OUT
            null;
#else
            a.DefaultIsNoType;
#endif

        public static IEnumerable<PieceController> Pieces(this ChoosePieceTypesForPiecesActivation a) =>
#if NO_IGNORED_PIECES
            a.PiecesToSetTypes.Except(a.PiecesToIgnore).Where(p => a.GetPossibleTypesForPiece(p).HasAnyTypes);
#else
            a.NonIgnoredPieces;
#endif

        /// Whether it asks which invaders stay out of a ravage. one: of a single one, not of all ravages of a card.
        public static bool StayOut(this SelectPiecesActivation a, out bool one)
        {
#if ONE_WAY_OUT
            return one = a.SelectPiecesReason == SelectPieceReason.RemovePieceFromRavage;
#elif ONE_RAVAGE_ONLY
            return one = a.SelectPiecesReason == SelectPieceReason.RemovePieceFromRavageAction;
#else
            return (one = a.SelectPiecesReason == SelectPieceReason.RemovePieceFromRavageAction) || a.SelectPiecesReason == SelectPieceReason.RemovePieceFromMatchingInvaderCard;
#endif
        }

#if NO_ELEMENTS_TO_LOSE
        public static SpiritController For(this ChooseElementsActivation a) => a.SpiritToGain;
        public static bool Loses(this ChooseElementsActivation a) => false;
        public static int? Proposed(this ChooseNumberActivation a) => null;
        public static List<int> Numbers(this ChooseNumberActivation a) => null;
#else
        public static SpiritController For(this ChooseElementsActivation a) => a.Spirit;
        public static bool Loses(this ChooseElementsActivation a) => a.ChooseElementsReason == ChooseElementsReason.DiscardMarkers;
        public static int? Proposed(this ChooseNumberActivation a) => a.DefaultValue;
        public static List<int> Numbers(this ChooseNumberActivation a) => a.PossibleChoices?.ToList();
#endif

        // ---- the record

        /// Up to 1.0.9377 it is not written down where blight is moved to.
#if NO_BLIGHT_MOVES
        public const bool BlightMovesUnsaid = true;
        public static string From(RemoveBlightJournalEntry e) => e.LandRemovingBlight?.Identifier;
#else
        public const bool BlightMovesUnsaid = false;
        public static string From(RemoveBlightJournalEntry e) => null;      // nobody asks
#endif

        /// What was moved according to an entry of a kind that not every version has.
        public static IEnumerable<(string, string, string)> Moves(JournalEntry e)
        {
#if !NO_BLIGHT_MOVES
            if (e is MoveBlightJournalEntry b) return b.BlightMovements.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, m.Item3?.Identifier));
#endif
#if !NO_INCARNA
            if (e is MoveIncarnaJournalEntry i) return i.IncarnaMovements.Select(m => (m.Item1.Identifier, m.Item2?.Identifier, m.Item3?.Identifier));
#endif
            return Enumerable.Empty<(string, string, string)>();
        }

        /// The game as it was before anything happened.
        public static Game Begin(Game s, List<string> progression, Dictionary<string, string> aspects) => new Game(s.InitialBoardIdentifiers, s.InitialBoardLayout, s.Spirits.Select(x => x.Identifier).ToList(),
            spiritsUsingPowerProgression: progression.Any() ? progression : null,
#if ONE_ADVERSARY
            adversaryIdentifier: s.Adversary?.Identifier, adversaryLevel: s.Adversary?.Level,
#else
            adversaryData: s.Adversaries.Select(a => Tuple.Create(a.Identifier, a.Level)).ToList(),
#endif
            scenarioIdentifier: s.Scenario?.Identifier, randomSeed: s.RandomSeed, practiceModes: s.PracticeModeTypes.ToList(),
            allowedMinorPowerCardIdentifiers: s.AllowedMinorPowerCardIdentifiers, allowedMajorPowerCardIdentifiers: s.AllowedMajorPowerCardIdentifiers, allowedBlightCardIdentifiers: s.AllowedBlightCardIdentifiers, allowedFearCardIdentifiers: s.AllowedFearCardIdentifiers,
            useTokens: s.IsUsingTokens, useEvents: s.IsUsingEvents, allowedEventCardIdentifiers: s.AllowedEventCardIdentifiers, isGameMultiplayer: s.IsGameMultiplayer, aspectIdentifiers: aspects
#if !NO_ARCHIPELAGO
            , isArchipelagoAllowed: true
#endif
            );
    }
}
