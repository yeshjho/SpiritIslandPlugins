// The window of a deck in a game, and the search bar over it: for the decks of the minor and the major powers and for their discard piles.
// The game has one window for all piles of cards (LocationInspectorView). Its tiles are made when it opens and are gone when it closes.
// The other piles are small, and from some of them a card has to be chosen: they are left alone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal sealed class Deck : MonoBehaviour
    {
        private static AccessTools.FieldRef<LocationInspectorView, RectTransform> window; private static AccessTools.FieldRef<LocationInspectorView, GameViewController> game; private static AccessTools.FieldRef<TextChatButton, GameObject[]> quiet;
        private static Deck deck;                                    // of the game that is being played

        public static void Patch(Harmony harmony)
        {
            window = AccessTools.FieldRefAccess<LocationInspectorView, RectTransform>("Window"); game = AccessTools.FieldRefAccess<LocationInspectorView, GameViewController>("GameViewController"); quiet = AccessTools.FieldRefAccess<TextChatButton, GameObject[]>("HotkeyBlockingObjects");
            void After(string name, string what) => harmony.Patch(AccessTools.DeclaredMethod(typeof(LocationInspectorView), name) ?? throw new MissingMethodException(nameof(LocationInspectorView), name), postfix: new HarmonyMethod(typeof(Deck), what));
            After("ConfigureWithLocation", nameof(Shows)); After("ConfigureWithCards", nameof(Asks));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MenuController), "_ShouldGoBack") ?? throw new MissingMethodException(nameof(MenuController), "_ShouldGoBack"), prefix: new HarmonyMethod(typeof(Deck), nameof(GoesBack)));
        }

        private static void Shows(LocationInspectorView __instance, LocationController location)
        {
            try
            {
                var g = location?.GameController; var piles = g == null ? new LocationController[0] : new[] { g.MinorPowerDeck, g.MinorPowerDiscard, g.MajorPowerDeck, g.MajorPowerDiscard };
                int at = Array.IndexOf(piles, location), others = at < 2 ? 2 : 0; bool ours = at >= 0 && location.NumberOfCards > 0;
                if (ours && (deck == null || deck.panel != __instance)) deck = Create(__instance);
                // the other piles: first the one of the same powers
                if (deck != null) deck.gameObject.SetActive(ours); if (ours) deck.Fill(new[] { piles[at ^ 1], piles[others], piles[others + 1] }.Where(p => p != null).ToArray());
            }
            catch (Exception e) { Plugin.Failed("The window of the deck stays without a search bar", e); if (deck != null) deck.gameObject.SetActive(false); }
        }

        /// <summary>The same window with cards to choose from.</summary>
        private static void Asks() { if (deck != null) deck.gameObject.SetActive(false); }

        /// <summary>Esc closes the help or leaves the search bar first, and only then the window.</summary>
        private static bool GoesBack(ref bool __result)
        {
            if (deck == null || !deck.bar.KeepsEscape) return true;
            __result = false; return false;
        }

        // ---- the window

        private sealed class Tile { public RectTransform Place; public CardController Card; public Entry Entry; public string Line; }

        private LocationInspectorView panel; private Index index; private Bar bar; private GameObject typing;
        private RectTransform grid; private ScrollRect scroll; private GridLayoutGroup layout; private Lines lines; private float gap; private int foot;
        private readonly Dictionary<string, Entry> texts = new Dictionary<string, Entry>();        // of all cards that were in the window so far

        private readonly List<Tile> tiles = new List<Tile>(); private readonly Dictionary<Entry, Tile> of = new Dictionary<Entry, Tile>();
        private int read, children;                                  // the tiles up to here have been read; how many things there are in the grid
        private LocationController[] others; private Queue<string> rest;      // where else a card may be; the other cards, which have not been read either
        private List<Found> found;                                   // null: nothing is searched for
        private List<CardController> cards; private float scrolled;  // what was found; where the window was before

        private static Deck Create(LocationInspectorView panel)
        {
            var place = Ui.New("Card Search", window(panel));
            try
            {
                var deck = place.gameObject.AddComponent<Deck>(); deck.panel = panel; deck.index = Plugin.NewIndex(); deck.layout = panel.Grid; deck.grid = (RectTransform)panel.Grid.transform; deck.scroll = panel.Grid.GetComponentInParent<ScrollRect>(true);
                deck.gap = deck.layout.spacing.y; deck.foot = deck.layout.padding.bottom; deck.lines = new Lines(deck.grid, deck.scroll, Ui.Font(panel, "FLINLMRG SDF"), true);
                deck.bar = new Bar(place, panel, deck.index.HasKorean, Condition.OfDecks, deck.Search);
                // outside of the window a press closes it: not one that just misses the bar
                var around = Ui.New("Around", place); around.SetAsFirstSibling(); Ui.Fill(around, -10, -10); around.offsetMax = new Vector2(60, 10); Ui.Paint(around, new Color(0, 0, 0, 0));
                // the chat opens with a letter, unless one of these things is there
                deck.typing = Ui.New("Typing", place).gameObject; deck.typing.SetActive(false); foreach (var chat in FindObjectsOfType<TextChatButton>(true)) quiet(chat) = (quiet(chat) ?? new GameObject[0]).Concat(new[] { deck.typing }).ToArray();
                return deck;
            }
            catch { Destroy(place.gameObject); throw; }
        }

        /// <summary>The window has opened, or shows another pile.</summary>
        private void Fill(LocationController[] others)
        {
            Empty(); bar.Reset(); this.others = others;
            // all there are, also those that somebody has in the hand: what was typed may be right although it is not here
            rest = new Queue<string>(GameConstants.AvailableMinorPowerCards.Concat(GameConstants.AvailableMajorPowerCards).Concat(others.SelectMany(p => p.CardControllers).Select(c => c.Identifier)).Where(id => !texts.ContainsKey(id)));
            foreach (Transform t in grid) { var view = t.GetComponent<CardView>(); if (view != null && view.Card != null) tiles.Add(OfCard(view)); }
            Arrange();
        }

        private Tile OfCard(CardView view)
        {
            // the buttons of a card that is looked at go through what was found
            if (view.ShowFullCard != null) { var all = view.ShowFullCard.Context; view.ShowFullCard.Context = c => cards != null && cards.Contains(c) ? cards : all?.Invoke(c); }
            return new Tile { Place = view.RectTransform, Card = view.Card };
        }

        /// <summary>The next pile finds the grid as the game has made it.</summary>
        private void Empty() { tiles.Clear(); of.Clear(); read = 0; found = null; cards = null; scrolled = 0; if (layout != null) Space(0); }
        private void OnDisable() => Empty();

        // ---- what is in it

        /// <summary>Reads a bit more. False: there is nothing left to read, and the bar knows what can be found.</summary>
        private bool Read()
        {
            if (bar.Things != null) return false;
            if (read < tiles.Count) { var tile = tiles[read++]; tile.Entry = Text(tile.Card.Identifier); if (tile.Entry != null) of[tile.Entry] = tile; }
            else if (rest.Count > 0) Text(rest.Dequeue());
            else { List(); return false; }
            return true;
        }

        private Entry Text(string card)
        {
            if (!texts.TryGetValue(card, out var text)) { try { text = index.Power(card); } catch (Exception e) { Plugin.Failed("Not searched: " + card, e); } texts[card] = text; }
            return text;
        }

        private void List() => bar.Things = new Stock(tiles.Where(t => t.Entry != null).Select(t => t.Entry), texts.Values.Where(e => e != null));

        private void Update()
        {
            bar.Update();
            // a letter counts until its key is up
            bool on = bar.Typing || typing.activeSelf && (Input.GetKey(KeyCode.T) || Input.GetKeyUp(KeyCode.T)); if (typing.activeSelf != on) typing.SetActive(on);
            // the texts are read a few in every frame, so that nothing stops for them
            var clock = Stopwatch.StartNew(); while (clock.ElapsedMilliseconds < 4 && Read()) { }
            // somebody else has drawn cards: they fly out of the window
            if (bar.Things == null || grid.childCount == children) return;
            float y = grid.anchoredPosition.y; children = grid.childCount; tiles.RemoveAll(t => t.Place == null || t.Place.parent != grid); List(); Search(); To(y);
        }

        // ---- searching

        private void Search()
        {
            try
            {
                var query = new Query(bar.Text, Condition.OfDecks); bool searched = found != null;
                if (query.Empty) found = null;
                else
                {
                    while (Read()) { }
                    if (!searched) scrolled = grid.anchoredPosition.y;
                    found = query.Run(bar.Things);
                }
                bar.Says = query.Wrong(index.HasKorean); Elsewhere(query); Arrange();
                if (found != null) To(0); else if (searched) To(scrolled);
            }
            catch (Exception e) { Plugin.Failed("The search for \"" + bar.Text + "\"", e); }
        }

        /// <summary>Who looks for a card by its title, and finds nothing, is told when it is in another pile.</summary>
        private void Elsewhere(Query query)
        {
            bar.Elsewhere = null; bar.Goes = null; if (found == null || found.Count > 0) return;
            int at = query.Elsewhere(others.Select(p => p.CardControllers.Select(c => Text(c.Identifier))), out var there); if (at < 0) return;
            var pile = others[at]; var title = there[0].Entry.Fields[0]; var text = bar.Text;
            bar.Elsewhere = Query.Elsewhere(index.HasKorean, (title.Korean ?? title.English).Shown, there.Count, index.Shown(pile.Title), Mark); bar.Goes = () => Go(pile, text);
        }

        /// <summary>Shows the other pile in the window, with the same search.</summary>
        private void Go(LocationController pile, string text)
        {
            try { game(panel).FindLocationView(pile).ShowInspectorPanel(false); bar.Ask(text); }
            catch (Exception e) { Plugin.Failed("The window of the other pile", e); }
        }

        private void To(float y) { scroll.StopMovement(); grid.anchoredPosition = new Vector2(grid.anchoredPosition.x, y); lines.Again(); }

        private const string Mark = "#FFC24A"; private const int High = 16;

        /// <summary>Puts what was found in order, or all tiles as the game has them.</summary>
        private void Arrange()
        {
            var shown = found == null ? tiles : found.Select(f => of[f.Entry]).ToList(); var seen = new HashSet<Tile>(shown); int at = 0;
            foreach (var t in shown) { if (t.Place != null && t.Place.GetSiblingIndex() != at) t.Place.SetSiblingIndex(at); at++; }
            foreach (var t in tiles) { t.Line = null; Ui.On(t.Place, seen.Contains(t)); }
            cards = found == null ? null : shown.Select(t => t.Card).ToList(); bar.Count = found == null ? -1 : shown.Count;
            int high = found != null && found.Any(f => !Index.Obvious(f)) ? High : 0;
            lines.Begin(high); children = grid.childCount; Space(high); LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
        }

        private void Space(int high) { layout.spacing = new Vector2(layout.spacing.x, gap + high); layout.padding = new RectOffset(layout.padding.left, layout.padding.right, layout.padding.top, foot + high); }

        private void LateUpdate()
        {
            if (found == null || !lines.Moved()) return;
            foreach (var f in found)
            {
                var tile = of[f.Entry]; if (tile.Place == null || Index.Obvious(f) || !lines.Sees(tile.Place)) continue;
                lines.Put(tile.Place, tile.Line ?? (tile.Line = Index.Line(f, Mark, s => lines.Fits(tile.Place, s))), 0);
            }
            lines.End();
        }
    }
}
