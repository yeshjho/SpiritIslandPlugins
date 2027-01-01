using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// For a preview of several ravages in one land the newest versions need pieces that are not there yet, and make some that nobody ever sees (GameController.GetDummyIslandPieces, since
    /// 1.0.9766.42849). They mean to use them again, but do not find them where they look, so every preview makes new ones, and they are counted like all others: the next real city is no longer
    /// number 6, but number 33. How often the players' screen had shown such a preview nobody knows, but the game never throws a piece away, and so they are all in the record.
    public static class StandIns
    {
        static readonly IslandPieceType[] Kinds = { IslandPieceType.Explorer, IslandPieceType.Town, IslandPieceType.City };
        static PropertyInfo Counter(IslandPieceType kind) => typeof(Game).GetProperty(kind + "InstanceIdentifierCount");

        /// Those of a game, by their names.
        public static string[] Of(Game g) => g.Pieces.OfType<IslandPiece>().Where(p => p.OwnerLocation?.Identifier == "DummyLocation").Select(p => p.Identifier).ToArray();

        /// The next real piece gets a number that none of these had.
        public static void Pass(Game g, ICollection<string> these)
        {
            if (these.Count > 0) foreach (var kind in Kinds) { var count = Counter(kind); int now = (int)count.GetValue(g), next = now; while (these.Contains(kind.ToString() + (next + 1))) next++; if (next > now) count.SetValue(g, next); }
        }

#if NO_STAND_INS
        public static void Put(GameController gc, Settings settings) { }
#else
        /// From now on the rules of this game find some where they look, and need not make any. To be called before it starts.
        public static void Put(GameController gc, Settings settings) => typeof(GameController).GetProperty(nameof(GameController.DummyLocation)).SetValue(gc, new Place(gc, settings));

        sealed class Place : LocationController
        {
            const int Far = 1000000, Most = 50;         // the numbers they get here, and how many of a kind can be new at once
            readonly Settings _settings;
            public Place(GameController gc, Settings settings) : base(gc, gc.Game.DummyLocation) => _settings = settings;

            /// The game goes through them until it has enough.
            public override IEnumerable<IslandPieceController> AllIslandPieceControllers
            {
                get
                {
                    _settings.Count(GameController.Game); var all = GameController.PieceControllers.OfType<IslandPieceController>().Where(p => p.IslandPiece.OwnerLocation == Location).ToList();
                    foreach (var p in all) yield return p;
                    for (int i = 1; i <= Most; i++) foreach (var kind in Kinds) yield return Make(kind, Far + all.Count + i);
                }
            }

            IslandPieceController Make(IslandPieceType kind, int number)
            {
                var g = GameController.Game; var count = Counter(kind); object now = count.GetValue(g); count.SetValue(g, number - 1);
                try { return GameController.CreateIslandPiece(kind, null, this); } finally { count.SetValue(g, now); }
            }
        }
#endif
    }
}
