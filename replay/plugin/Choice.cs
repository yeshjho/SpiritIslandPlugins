using System.Linq;
using System.Reflection;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;

namespace SpiritIslandReplay
{
    /// <summary>
    /// The cards a spirit chooses a power from. When several spirits choose at the same time their cards are in one window, one behind the other,
    /// each with a tab, as the game has it for a player with several spirits. The spirit that has opened its cards last is in front.
    /// </summary>
    internal sealed class Choice
    {
        private const float Limit = 5f;                                              // seconds after which a card is chosen wherever the cards are
        private static float Look => GameConstants.GetAnimationDuration(0.9f);       // seconds for the cards that have come to the front
        private static readonly MethodInfo turn = AccessTools.DeclaredMethod(typeof(RevealAreaView), "ShowTabForSpirit");

        private readonly GameViewController view;
        private SelectCardActivation front;                                          // the one that has been brought to the front,
        private float since;                                                         // and after so many seconds

        public Choice(GameViewController view) { this.view = view; }

        /// <summary>Where the cards lie, and the window for it. null: these are not laid open for a choice.</summary>
        private LocationController Place(SelectCardActivation choice, out RevealAreaView window, out SpiritController spirit)
        {
            var cards = choice.CardChoices.ToList();
            var place = cards.FirstOrDefault()?.OwnerLocationController;
            window = null; spirit = null;
            if (place == null || place.LocationType != LocationType.Reveal || cards.Any(c => c.OwnerLocationController != place)) return null;
            spirit = place.Owner as SpiritController;
            window = spirit != null ? view.RevealedCardsArea : view.SharedRevealedCardsArea;
            spirit = spirit ?? choice.DecisionMakers.FirstOrDefault();
            return place;
        }

        /// <summary>
        /// The cards are on the screen since they were laid open. When the game is opened in between, it shows them again, but only to the player
        /// who chooses.
        /// </summary>
        public void Open(SelectCardActivation choice)
        {
            var place = Place(choice, out var window, out var spirit);
            if (place == null || choice.CardChoices.All(c => window.FindCardView(c) != null)) return;
            Restore(window, spirit);
            window.RevealCardsImmediate(choice.CardChoices, spirit, place, choice.SelectCardReason == SelectCardReason.TakePower);
        }

        /// <summary>
        /// Before a card is chosen the cards come to the front: how it looks after so many seconds. true: that was all. The game takes the window
        /// away when another spirit has got a major power, and that may happen at any moment here.
        /// </summary>
        public bool Show(SelectCardActivation choice, CardController chosen, float seconds)
        {
            var place = Place(choice, out var window, out var spirit);
            var cards = place == null ? null : window.FindLocationView(place);
            if (cards == null || seconds > Limit) return true;
            if (window.IsMinimized && window.gameObject.activeSelf) return false;    // it is on its way
            if (cards.gameObject.activeInHierarchy)
            {
                if (!Scroll(cards, chosen)) return choice != front || seconds - since > Look;
                front = choice; since = seconds;
                return false;
            }
            front = choice; since = seconds;
            var other = window == view.RevealedCardsArea ? view.SharedRevealedCardsArea : view.RevealedCardsArea;
            if (other.gameObject.activeSelf && !other.IsMinimized) other.Minimize();
            Restore(window, spirit);
            turn.Invoke(window, new object[] { spirit });
            return false;
        }

        /// <summary>The window has room for two rows of cards. When the chosen one is in another, they move a little way towards it. false: it is in view.</summary>
        private static bool Scroll(LocationView cards, CardController chosen)
        {
            var scroll = cards.ScrollRect;
            var card = chosen == null ? null : cards.FindCardView(chosen);
            if (card == null || scroll == null || !scroll.enabled || scroll.content == null) return false;
            var room = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            var corners = new Vector3[4];
            ((RectTransform)card.transform).GetWorldCorners(corners);
            float under = room.rect.yMin - room.InverseTransformPoint(corners[0]).y, over = room.InverseTransformPoint(corners[1]).y - room.rect.yMax;
            float way = under > 1f ? under : over > 1f ? -over : 0f;
            if (way == 0f) return false;
            float most = room.rect.height * Time.deltaTime / Mathf.Max(Look, 0.01f);
            scroll.content.anchoredPosition += new Vector2(0f, Mathf.Clamp(way, -most, most));
            return true;
        }

        /// <summary>The window may be away, at the button of a spirit.</summary>
        private void Restore(RevealAreaView window, SpiritController spirit)
        {
            var at = window.IsMinimized ? view.FindSpiritView(spirit) : null;
            if (at != null) window.ShowForSpiritView(at); else window.gameObject.SetActive(true);
        }
    }
}
