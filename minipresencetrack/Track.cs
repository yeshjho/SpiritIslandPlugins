// How the presence tracks of a spirit look at the moment: every space in its place, what is in it, and the lines between them. Nothing here knows
// of the screen. The measures are the dots of a screen that is 1080 high.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;

namespace SpiritIslandMiniPresenceTrack
{
    /// <summary>Coin: energy and elements. Card: card plays. Growth: a growth that this space has opened. Once: what was given only when it was uncovered.</summary>
    internal enum Form { Coin, Card, Growth, Once }

    internal sealed class Space
    {
        /// <summary>The upper left corner. A space is Track.Size wide and high.</summary>
        public float X, Y;
        public Form Form;
        public bool Covered;
        /// <summary>What is in the middle, and what is small at the edge: names of the game's icons, and texts.</summary>
        public string Picture, Text, SmallPicture, SmallText;

        public bool Same(Space o) => X == o.X && Y == o.Y && Form == o.Form && Covered == o.Covered && Picture == o.Picture && Text == o.Text && SmallPicture == o.SmallPicture && SmallText == o.SmallText;
    }

    internal sealed class Track
    {
        public const int Size = 21, Step = 22, Margin = 5, Top = 4, Middle = 16, Bottom = 28;
        private const string Any = "AnyElement", Finder = "FinderOfPathsUnseen", Starlight = "StarlightSeeksItsForm";

        public readonly List<Space> Spaces = new List<Space>();
        /// <summary>From the middle of one space to the middle of another.</summary>
        public readonly List<(Space From, Space To)> Lines = new List<(Space, Space)>();
        /// <summary>Where a dashed line parts the tracks, 0 for none.</summary>
        public float Parting;
        public float Width, Height = Bottom + Size + Top;
        /// <summary>Whose presence lies on the spaces.</summary>
        public string Spirit;

        public bool Same(Track o) => o != null && Spirit == o.Spirit && Width == o.Width && Height == o.Height && Lines.Count == o.Lines.Count && Spaces.Count == o.Spaces.Count && !Spaces.Where((s, i) => !s.Same(o.Spaces[i])).Any();

        // ---- which space is where

        /// <summary>The paths of Finder of Paths Unseen: the column of each space, and the paths between them.</summary>
        private static readonly Dictionary<string, (int Column, int Row)> Paths = new Dictionary<string, (int, int)>
        {
            ["TopStart"] = (0, Top), ["Top1"] = (1, Top), ["Top2"] = (3, Top), ["Top3"] = (5, Top), ["Top4"] = (7, Top),
            ["Middle1"] = (2, Middle), ["Middle2"] = (4, Middle), ["Middle3"] = (6, Middle),
            ["BottomStart"] = (0, Bottom), ["Bottom1"] = (1, Bottom), ["Bottom2"] = (3, Bottom), ["Bottom3"] = (5, Bottom), ["Bottom4"] = (7, Bottom)
        };
        /// <summary>Starlight Seeks Its Form: its two tracks, and beside them those that open growths.</summary>
        private static readonly Dictionary<string, (int X, int Row)> Stars = new Dictionary<string, (int, int)>
        {
            ["Energy1"] = (5, Top), ["Energy2"] = (27, Top), ["Energy3"] = (49, Top), ["Energy4"] = (71, Top),
            ["CardPlays1"] = (5, Bottom), ["CardPlays2"] = (27, Bottom), ["CardPlays3"] = (49, Bottom), ["CardPlays4"] = (71, Bottom),
            ["ExtraTrackA1"] = (105, Top), ["ExtraTrackB1"] = (105, Bottom),
            ["ExtraTrackC1"] = (137, Top), ["ExtraTrackC2"] = (159, Top), ["ExtraTrackD1"] = (137, Bottom), ["ExtraTrackD2"] = (159, Bottom)
        };

        public static Track Of(SpiritController spirit)
        {
            var t = new Track { Spirit = spirit.Identifier }; var nodes = spirit.PresenceTrackNodeControllers.ToList(); var at = new Dictionary<PresenceTrackNodeController, Space>();
            string Name(PresenceTrackNodeController n) => n.Identifier.StartsWith(spirit.Identifier) ? n.Identifier.Substring(spirit.Identifier.Length) : n.Identifier;
            Space Put(PresenceTrackNodeController n, float x, float y) { var s = new Space { X = x, Y = y }; Fill(s, n); t.Spaces.Add(s); at[n] = s; return s; }

            if (spirit.Identifier == Finder && nodes.All(n => Paths.ContainsKey(Name(n))))
            {
                foreach (var n in nodes) { var (column, row) = Paths[Name(n)]; Put(n, Margin + column * Step, row); }
                foreach (var n in nodes) foreach (var next in n.NextNodes ?? Enumerable.Empty<PresenceTrackNodeController>()) if (!t.Lines.Contains((at[next], at[n]))) t.Lines.Add((at[n], at[next]));
            }
            else if (spirit.Identifier == Starlight && nodes.All(n => Stars.ContainsKey(Name(n))))
            {
                foreach (var n in nodes) { var (x, row) = Stars[Name(n)]; Put(n, x, row); }
                t.Parting = 98;
            }
            else
            {
                int Row(PresenceTrackNodeController n) => Name(n).Contains("Junction") ? Middle : Name(n).Contains("CardPlays") ? Bottom : Top;
                // how many spaces there are before it
                var before = new Dictionary<PresenceTrackNodeController, int>();
                int Column(PresenceTrackNodeController n) { if (before.TryGetValue(n, out var known)) return known; before[n] = 0; var needs = n.RequiredNodes?.ToList(); return before[n] = needs == null || needs.Count == 0 ? 0 : 1 + needs.Max(Column); }
                var bonus = spirit.BonusGrowthOptionControllers.FirstOrDefault(); int shift = bonus == null ? 0 : 1;
                var places = nodes.Select(n => (Node: n, Column: Column(n) + shift, Row: Row(n))).ToList();
                // a spirit that this does not know: all spaces one after another
                if (places.Select(p => (p.Column, p.Row)).Distinct().Count() < places.Count) places = nodes.Select((n, i) => (n, i % 8 + shift, Top + i / 8 * (Bottom - Top))).ToList();
                foreach (var (n, column, row) in places) Put(n, Margin + column * Step, row);
                foreach (var (n, _, row) in places.Where(p => p.Row == Middle)) foreach (var other in (n.RequiredNodes ?? Enumerable.Empty<PresenceTrackNodeController>()).Concat(n.NextNodes ?? Enumerable.Empty<PresenceTrackNodeController>())) t.Lines.Add((at[n], at[other]));
                if (bonus != null)
                {
                    // the space that an aspect brings along: it is never covered, and both tracks begin at it
                    var first = new Space { X = Margin, Y = Middle, Form = bonus.GrowthType == GrowthType.GainElements ? Form.Coin : Form.Growth }; (first.Picture, first.Text) = Growth(bonus); t.Spaces.Add(first);
                    foreach (var (n, _, _) in places.Where(p => p.Column == shift)) t.Lines.Add((first, at[n]));
                }
            }
            t.Width = t.Spaces.Max(s => s.X) + Size + Margin; t.Height = t.Spaces.Max(s => s.Y) + Size + Top; return t;
        }

        // ---- what is in it

        private static void Fill(Space s, PresenceTrackNodeController n)
        {
            var elements = (n.ElementTypes ?? Enumerable.Empty<ElementType>()).Select(e => e.ToString()).ToList(); if (n.IncludeAnyElement) elements.Add(Any);
            string Number(int? number) => number?.ToString() ?? "";
            string element = elements.FirstOrDefault() ?? Any, energy = Number(n.AmountOfEnergyPerTurn ?? n.Number), cards = Number(n.AmountOfCardPlaysPerTurn ?? n.Number);
            s.Covered = n.IsCovered; if (n.IsCardPlaysPerTurn || n.TrackNodeType == TrackNodeType.PlusImpendingCardPlaysPerTurn || n.TrackNodeType == TrackNodeType.ReclaimCards) s.Form = Form.Card;
            switch (n.TrackNodeType)
            {
                case TrackNodeType.EnergyPerTurn: s.Text = energy; break;
                case TrackNodeType.EnergyPerTurnAndElement: s.Picture = element; s.SmallText = energy; break;
                case TrackNodeType.EnergyPerTurnAndReclaimOne: s.Text = energy; s.SmallPicture = "ReclaimOne"; break;
                case TrackNodeType.EnergyPerTurnAndGrowthOption: s.Text = energy; s.SmallPicture = Growth(n.GrowthOptionController).Picture; break;
                case TrackNodeType.EnergyPerTurnAndImpendingEnergyPerTurn: s.Text = energy; s.SmallPicture = "ImpendingEnergy"; break;
                case TrackNodeType.PlusEnergyPerTurn: s.Text = "+" + n.Number; break;
                case TrackNodeType.PlusEnergyPerTurnAndElement: s.Picture = element; s.SmallText = "+" + n.Number; break;
                case TrackNodeType.PlusEnergyPerTurnAndGrowthOption: s.Text = "+" + n.Number; s.SmallPicture = Growth(n.GrowthOptionController).Picture; break;
                case TrackNodeType.ImpendingEnergyPerTurn: s.Picture = "ImpendingEnergy"; s.SmallText = Number(n.Number); break;
                case TrackNodeType.CardPlaysPerTurn: s.Text = cards; break;
                case TrackNodeType.CardPlaysPerTurnAndElement: s.Picture = element; s.SmallText = cards; break;
                case TrackNodeType.CardPlaysPerTurnAndReclaimOne: s.Text = cards; s.SmallPicture = "ReclaimOne"; break;
                case TrackNodeType.PlusCardPlaysPerTurn: s.Text = "+" + n.Number; break;
                case TrackNodeType.PlusImpendingCardPlaysPerTurn: s.Text = "+" + n.Number; s.SmallPicture = "ImpendingCard"; break;
                case TrackNodeType.ReclaimCards: s.Picture = "ReclaimOne"; break;
                case TrackNodeType.Element:
                    if (elements.Count == 2 && n.ElementChoiceRequired) s.Picture = elements[0] + "Or" + elements[1];
                    else { s.Picture = element; s.SmallPicture = elements.Skip(1).FirstOrDefault(); }
                    break;
                case TrackNodeType.ElementAndReclaimOne: s.Picture = element; s.SmallPicture = "ReclaimOne"; break;
                case TrackNodeType.GrowthOptionAndElement: s.Picture = element; s.SmallPicture = Growth(n.GrowthOptionController).Picture; break;
                case TrackNodeType.GrowthOption: (s.Picture, s.Text) = Growth(n.GrowthOptionController); if (n.GrowthOptionController.GrowthType == GrowthType.DiscardElementMarkersForCardPlay) s.SmallPicture = "CardPlayThisTurn"; break;
                case TrackNodeType.PayEnergyToGainPowerCard: s.Text = "-" + n.Number; s.SmallPicture = "GainPowerCard"; break;
                case TrackNodeType.PermanentElement: s.Picture = elements.FirstOrDefault() ?? "ElementStar"; break;
                case TrackNodeType.NoEffect: if (n.GainEnergyOnce is int once) { s.Form = Form.Once; s.Text = "+" + once; } break;
            }
            if (!n.LocksAnyGrowthGroups) return;
            // one of two growths, for the rest of the game: the one that was taken, and what else this space gives
            var taken = n.UnlockedGrowthGroupNumber is int number ? n.GrowthGroupsLockableByNode?.FirstOrDefault(g => g.GroupNumber == number) : null; string also = n.TrackNodeType == TrackNodeType.PermanentElement ? s.Picture : null;
            s.Form = Form.Growth; (s.Picture, s.Text) = taken == null ? (null, null) : Growth(taken.GrowthOptionControllers.First());
            s.SmallPicture = also ?? (taken != null && taken.GrowthOptionControllers.Count > 1 ? Growth(taken.GrowthOptionControllers[1]).Picture : null);
        }

        /// <summary>The icon of a growth, as in the game's own panels.</summary>
        private static (string Picture, string Text) Growth(GrowthOptionController g)
        {
            var spirit = g.OwnerSpiritController;
            switch (g.GrowthType)
            {
                case GrowthType.ReclaimCards: return (g.Number == 1 ? "ReclaimOne" : "ReclaimCards", null);
                case GrowthType.GainEnergy: return ("GainEnergy", g.Number?.ToString());
                case GrowthType.GainElements: var e = g.ElementType; return (e == null ? Any : spirit.InterchangeableElementTypes?.Contains(e.Value) == true ? spirit.InterchangeableElementName : e.ToString(), null);
                case GrowthType.PushIncarna: return ("Push" + spirit.IncarnaController?.IconName, null);
                case GrowthType.AddMoveIncarnaLandWithPresence: return (spirit.IncarnaController?.IconName, null);
                case GrowthType.PrepareElementMarkers: return ("PrepareElementMarker", null);
                case GrowthType.DiscardElementMarkersForCardPlay: return ("DiscardElementMarker", null);
                default: return (g.GrowthType.ToString(), null);
            }
        }

        /// <summary>A number that is another one when a drawing of the same spirit would be another one. It costs next to nothing.</summary>
        public static int State(SpiritController spirit)
        {
            int state = 17;
            foreach (var n in spirit.PresenceTrackNodeControllers)
            {
                state = state * 31 + n.PresenceTrackNode.NumberOfPieces;
                if (n.TrackNodeType == TrackNodeType.PermanentElement) state = state * 31 + (int)(n.AnyElementSelected ?? 0) + (n.AnyElementSelected == null ? 0 : 1);
                if (n.LocksAnyGrowthGroups) state = state * 31 + (n.UnlockedGrowthGroupNumber ?? 0);
            }
            return state;
        }
    }
}
