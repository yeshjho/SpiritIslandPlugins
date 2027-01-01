// What the game has to choose from: spirits with their aspects, boards, adversaries, scenarios. It is all asked of the game, so what comes with an update of
// it is there too. Who owns what is not known here (Situation).
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Model.Definitions;
using Handelabra.SpiritIsland.View;

namespace SpiritIslandRandomizer
{
    /// <summary>A way to play a spirit: with one of its aspects, or without (Id is "").</summary>
    internal sealed class Aspect { public string Id, Title, Expansion; public bool Tokens; }
    /// <summary>Tokens: with it a game always has the tokens of the expansions.</summary>
    internal sealed class Spirit { public string Id, Title, Expansion; public int Complexity; public bool Tokens; public List<Aspect> Aspects; }
    /// <summary>Beside: the boards at its sides on the thematic map. Against: those that the game advises not to put with it on a small island.</summary>
    internal sealed class Board
    {
        public string Id, Title; public bool Thematic; public HashSet<string> Beside = new HashSet<string>(), Against = new HashSet<string>();
        /// <summary>Its name on the screen. The Korean patch leaves the E of the east alone: one of the balanced boards has the same.</summary>
        public string Shown => Thematic && Title == "E" ? Words.Of("동", "E") : Words.Shown(Title);
    }
    /// <summary>Difficulty: without a level, and with each of them.</summary>
    internal sealed class Adversary { public string Id, Title, Expansion; public int[] Difficulty; public bool Tokens; }
    /// <summary>Thematic, Archipelago: whether it can be played so.</summary>
    internal sealed class Scenario { public string Id, Title, Expansion; public int Difficulty; public bool Thematic, Archipelago; }

    internal static class Facts
    {
        public const string Core = "CoreGame", River = "TheGreatRiver", Diversity = "ADiversityOfSpirits", France = "TheKingdomOfFrance";
        public static readonly List<Spirit> Spirits = new List<Spirit>(); public static readonly List<Board> Boards = new List<Board>(); public static readonly List<Adversary> Adversaries = new List<Adversary>(); public static readonly List<Scenario> Scenarios = new List<Scenario>();

        static Facts()
        {
            foreach (var id in GameConstants.AvailableSpirits)
            {
                var d = Of<SpiritDefinition>(id); if (d == null) continue; bool tokens = GameConstants.SpiritsRequiringTokens.Contains(id);
                var s = new Spirit { Id = id, Title = d.Title, Expansion = d.Expansion ?? Core, Complexity = (int)d.Complexity, Tokens = tokens, Aspects = new List<Aspect> { new Aspect { Id = "", Title = "No Aspect", Expansion = d.Expansion ?? Core, Tokens = tokens } } }; Spirits.Add(s);
                foreach (var a in d.AspectDefinitions ?? Enumerable.Empty<AspectDefinition>()) if (GameConstants.AvailableAspects.Contains(id + "_" + a.Identifier)) s.Aspects.Add(new Aspect { Id = a.Identifier, Title = a.Title, Expansion = a.Expansion ?? Core, Tokens = tokens || GameConstants.AspectsRequiringTokens.Contains(id + "_" + a.Identifier) });
            }
            foreach (var id in GameConstants.AvailableBalancedBoards.Concat(GameConstants.AvailableThematicBoards.OrderBy(Lies)))
            {
                var d = Of<IslandBoardDefinition>(id); if (d == null) continue; var b = new Board { Id = id, Title = d.ShortTitle, Thematic = GameConstants.AvailableThematicBoards.Contains(id) }; Boards.Add(b);
                if (b.Thematic) b.Beside.UnionWith((d.AllowedAdjacentBoardSides ?? Enumerable.Empty<string>()).Select(x => x.Substring(0, x.Length - 1))); b.Against.UnionWith(d.WarningBoards ?? Enumerable.Empty<string>());
            }
            foreach (var b in Boards) foreach (var o in Boards) if (b.Against.Contains(o.Id)) o.Against.Add(b.Id);
            foreach (var id in GameConstants.AvailableAdversaries) if (Of<AdversaryDefinition>(id) is AdversaryDefinition d) Adversaries.Add(new Adversary { Id = id, Title = d.Title, Expansion = d.Expansion ?? Core, Tokens = GameConstants.AdversariesRequiringTokens.Contains(id), Difficulty = new[] { d.BaseDifficulty }.Concat(d.AdversaryLevelDefinitions.Select(l => l.Difficulty)).ToArray() });
            foreach (var id in GameConstants.StartableScenarios) if (Of<ScenarioDefinition>(id) is ScenarioDefinition d) Scenarios.Add(new Scenario { Id = id, Title = d.Title, Expansion = d.Expansion ?? Core, Difficulty = d.Difficulty, Thematic = d.ThematicBoardsAllowed ?? true, Archipelago = d.ArchipelagoAllowed ?? true });
        }
        /// <summary>The boards of the thematic map as they lie on it: from the north to the south, and from the west to the east.</summary>
        private static int Lies(string id) => (id.StartsWith("North") ? 0 : id.StartsWith("South") ? 4 : 2) + (id.EndsWith("West") ? 0 : 1);
        private static T Of<T>(string id) where T : BaseDefinition, new() => DefinitionCache.FindDefinitionByIdentifier<T>(id);

        public static Spirit Spirit(string id) => Spirits.Find(x => x.Id == id);
        public static Aspect Aspect(string spirit, string id) => Spirit(spirit)?.Aspects.Find(x => x.Id == (id ?? ""));
        public static Board Board(string id) => Boards.Find(x => x.Id == id);
        public static Adversary Adversary(string id) => Adversaries.Find(x => x.Id == id);
        public static Scenario Scenario(string id) => Scenarios.Find(x => x.Id == id);

        /// <summary>Whether these boards of the thematic map are in one piece.</summary>
        public static bool Together(ICollection<Board> boards)
        {
            var left = new HashSet<Board>(boards); var next = new Stack<Board>(); next.Push(left.First()); left.Remove(next.Peek());
            while (next.Count > 0) { var b = next.Pop(); foreach (var o in left.Where(o => b.Beside.Contains(o.Id) || o.Beside.Contains(b.Id)).ToList()) { left.Remove(o); next.Push(o); } }
            return left.Count == 0;
        }
    }
}
