// One tab of the card library: its tiles, which of them are seen and in which order, and the lines under them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal sealed class Shelf : MonoBehaviour
    {
        private enum Kind { Card, Spirit, Aspect, Unique, Innate }

        /// <summary>The game has tiles for its cards and spirits. Those of the other kinds are made when they are to be seen.</summary>
        private sealed class Tile
        {
            public Kind Kind; public string Name, Title, Expansion;
            public Func<Entry> Read; public Entry Entry;             // its texts
            public Func<RectTransform> Make; public RectTransform Place;
            public CardController Card; public bool Broken;
            public float Low;                                        // how far something of it hangs out below
        }

        private CardBrowserViewController screen; private Index index; private Condition[] conditions;
        private ScrollRect scroll; private GridLayoutGroup layout; private TMP_FontAsset font;
        public RectTransform Grid { get; private set; }
        public Bar Bar { get; private set; }

        private enum State { Empty, Filling, Full }
        private State state;
        private readonly List<Tile> tiles = new List<Tile>(); private readonly Dictionary<Entry, Tile> of = new Dictionary<Entry, Tile>();
        private List<Transform> own;                                 // the game's tiles in its order
        private readonly Dictionary<Transform, List<Tile>> aspects = new Dictionary<Transform, List<Tile>>();       // of the spirits among them

        private List<Found> found;                                   // null: nothing is searched for
        private float scrolled;                                      // where the tab was before
        private readonly List<KeyValuePair<Tile, string>> shown = new List<KeyValuePair<Tile, string>>();     // with the line under it
        private readonly List<Tile> missing = new List<Tile>();      // those of them that have no tile yet
        private List<CardController> cards = new List<CardController>();

        public static Shelf Create(CardBrowserViewController screen, Index index, RectTransform grid, Condition[] conditions)
        {
            var scroll = grid.GetComponentInParent<ScrollRect>(true); var panel = (RectTransform)scroll.transform.parent;
            var place = Ui.New("Card Search", panel);
            var shelf = place.gameObject.AddComponent<Shelf>();
            shelf.screen = screen; shelf.index = index; shelf.conditions = conditions; shelf.Grid = grid; shelf.scroll = scroll; shelf.layout = grid.GetComponent<GridLayoutGroup>(); shelf.font = Ui.Font(screen, "FLINLMRG SDF");
            shelf.gap = shelf.layout.spacing.y; shelf.foot = shelf.layout.padding.bottom;
            shelf.Bar = new Bar(place, screen, index.HasKorean, conditions, shelf.Search);
            if (conditions == Condition.OfPowers)
            {
                shelf.Bar.Add(index.HasKorean ? "고유 능력 카드 포함" : "Include unique cards", Plugin.Uniques, 9.5f, shelf.Include); shelf.Bar.Add(index.HasKorean ? "내재 능력 포함" : "Include innate powers", Plugin.Innates, -9.5f, shelf.Include);
            }
            if (conditions == Condition.OfSpirits) shelf.Bar.Add(index.HasKorean ? "양상 따로 보기" : "Show aspects separately", Plugin.Aspects, 0, shelf.Include);
            // the tiles begin under the bar
            var view = (RectTransform)scroll.transform; view.offsetMax = new Vector2(view.offsetMax.x, view.offsetMax.y - Bar.Height);
            return shelf;
        }

        private void OnDisable() => Bar?.Left();
        private void OnDestroy() => Library.Forget(this);

        // ---- the tiles of the game

        /// <summary>False: the game asks again for a tab it has already filled.</summary>
        public bool Fills() { if (state != State.Empty) return false; state = State.Filling; return true; }

        public void Filled()
        {
            try
            {
                own = Grid.Cast<Transform>().ToList();
                foreach (var t in own)
                {
                    var card = t.GetComponent<CardView>(); var spirit = t.GetComponent<NewGameSpiritItemView>();
                    if (card != null) OfCard(card); else if (spirit != null) OfSpirit(spirit);
                }
                if (conditions == Condition.OfPowers) owners = Library.Owners(screen).ToList();
                state = State.Full; Search();
            }
            catch (Exception e) { Plugin.Failed("The search bar does not know what is in the tab", e); }
        }

        private void OfCard(CardView view)
        {
            var card = view.Card; tiles.Add(new Tile { Kind = Kind.Card, Name = card.Identifier, Place = view.RectTransform, Card = card, Expansion = card.Expansion, Read = () => index.Card(card) });
            // the buttons of a card that is looked at go through what is seen
            if (view.ShowFullCard != null) { var all = view.ShowFullCard.Context; view.ShowFullCard.Context = c => cards.Contains(c) ? cards : all?.Invoke(c); }
        }

        private void OfSpirit(NewGameSpiritItemView view)
        {
            var id = view.SpiritIdentifier; var spirit = new Tile { Kind = Kind.Spirit, Name = id, Place = view.RectTransform, Expansion = view.ExpansionIdentifier, Read = () => index.Spirit(id) };
            tiles.Add(spirit); Click(view, id, null); var its = aspects[view.transform] = new List<Tile>();
            foreach (var aspect in DLCHelper.GetAllPlayableAspectsForSpirit(id).ToList())
            {
                var tile = new Tile { Kind = Kind.Aspect, Name = id + "_" + aspect, Make = () => MakeAspect(id, aspect) };
                tile.Read = () => { var e = index.Aspect(id, aspect, spirit.Entry); tile.Expansion = e?.Values["expansion"].First(); return e; };
                tiles.Add(tile); its.Add(tile);
            }
        }

        private void Click(NewGameSpiritItemView view, string spirit, string aspect)
        {
            var button = Library.TileButton(view); button.interactable = true;
            button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(() => Library.Open(screen, spirit, aspect));
        }

        // ---- the tiles that are made here

        private static readonly string[] None = new string[0];
        /// <summary>A game with this spirit alone and no decks: that is the fastest way to its powers.</summary>
        private static SpiritController Spirit(string id, string aspect) =>
            new GameController(new Game(GameConstants.AvailableBalancedBoards.Take(1), null, new[] { id }, allowedMinorPowerCardIdentifiers: None, allowedMajorPowerCardIdentifiers: None,
                aspectIdentifiers: aspect == null ? new Dictionary<string, string>() : new Dictionary<string, string> { { id, aspect } })).SpiritControllers.First();

        private RectTransform MakeAspect(string id, string aspect)
        {
            var view = Instantiate(Library.SpiritTile(screen), Grid);
            view.Configure(Spirit(id, aspect), Library.FullCards(screen), null, suppressProgressionIndicator: true, hidePurchaseInfo: true);
            view.AllowDraggingThis = false; view.name = id + "_" + aspect; view.FixGarbageZValue(); Click(view, id, aspect);
            return view.RectTransform;
        }

        private List<KeyValuePair<string, string>> owners = new List<KeyValuePair<string, string>>();       // the spirits and aspects whose powers are not among the tiles yet
        private readonly List<Tile> powers = new List<Tile>();       // their unique cards and innate powers

        private void Gather(string id, string aspect)
        {
            var spirit = Spirit(id, aspect); var d = aspect == null ? null : Index.AspectOf(spirit.Spirit.SpiritDefinition, aspect);
            // of an aspect only what the spirit does not have
            foreach (var card in spirit.Hand.CardControllers.Where(c => aspect == null || d?.AdditionalUniquePowerCardIdentifiers?.Contains(c.Identifier) == true))
                powers.Add(new Tile { Kind = Kind.Unique, Name = card.Identifier, Title = index.Shown(card.Title), Card = card, Expansion = card.Expansion, Read = () => index.Card(card, id, aspect), Make = () => MakeUnique(card) });
            foreach (var parts in spirit.InnatePowerControllers.Where(p => aspect == null || d?.InnatePowerDefinitions?.Any(x => x.Identifier == p.Identifier) == true).GroupBy(p => p.SharedIdentifier ?? p.Identifier).Select(g => g.ToList()))
                powers.Add(new Tile { Kind = Kind.Innate, Name = id + "_" + parts[0].Identifier, Title = index.Shown(parts[0].Title), Expansion = aspect == null ? spirit.Spirit.SpiritDefinition.Expansion : d.Expansion,
                    Read = () => index.Innate(parts.Select(p => p.Power.PowerDefinition).ToArray(), id, aspect), Make = () => MakeInnate(spirit, parts) });
        }

        private RectTransform MakeUnique(CardController card)
        {
            // as the game makes those of the other cards
            var place = Library.Powers(screen); var view = place.CreateCardView(card, place.CardViewType, c => cards.Contains(c) ? cards : new List<CardController> { c }, inSortedOrder: false);
            view.ShowFullCard.OverrideShowFrontSide = true; view.ShowFullCard.AllowLeftClick = true; view.SetZoomAllowed(false); view.FixGarbageZValue();
            return view.RectTransform;
        }

        /// <summary>As on the board of a spirit. It opens that board.</summary>
        private RectTransform MakeInnate(SpiritController spirit, List<PowerController> parts)
        {
            var view = CardViewFactory.CreatePowerView(parts[0], CardViewFactory.CardViewType.SmallCardFront, Grid); foreach (var more in parts.Skip(1)) view.Configure(more);
            view.SetupShowFull(null, Library.FullCards(screen)); view.ShowFullSpirit.Thing = spirit; view.ShowFullSpirit.AllowLeftClick = true; view.ShowFullSpirit.OverrideShowFrontSide = true;
            view.AllowDraggingThis = false; view.FixGarbageZValue();
            return view.RectTransform;
        }

        // ---- what belongs in the tab

        private bool Powers => conditions == Condition.OfPowers && (Plugin.Uniques.Value || Plugin.Innates.Value);
        private static bool Belongs(Tile t) => !t.Broken && (t.Kind == Kind.Unique ? Plugin.Uniques.Value : t.Kind != Kind.Innate || Plugin.Innates.Value);

        private int read; private bool ready;                        // the tiles up to here have been read; all of them, and Bar.Things says so

        /// <summary>Reads a bit more. False: there is nothing left to read.</summary>
        private bool Read()
        {
            if (ready) return false;
            if (Powers && owners.Count > 0)
            {
                var o = owners[owners.Count - 1]; owners.RemoveAt(owners.Count - 1);
                try { Gather(o.Key, o.Value); } catch (Exception e) { Plugin.Failed("No powers of " + o.Key + " " + o.Value, e); }
                if (owners.Count > 0) return true;
                // the unique cards behind the game's cards, then the innate powers, in the order of their titles as in the game's list
                tiles.AddRange(powers.OrderBy(t => t.Kind).ThenBy(t => t.Title, index.HasKorean ? StringComparer.Ordinal : StringComparer.CurrentCulture)); return true;
            }
            while (read < tiles.Count && (tiles[read].Entry != null || !Belongs(tiles[read]))) read++;
            if (read == tiles.Count) { ready = true; List(); if (found == null) Arrange(); return false; }
            var tile = tiles[read++];
            try { tile.Entry = tile.Read(); } catch (Exception e) { Plugin.Failed("Not searched: " + tile.Name, e); }
            if (tile.Entry != null) of[tile.Entry] = tile; else if (tile.Make != null) tile.Broken = true;
            return true;
        }

        /// <summary>The bar knows what can be found.</summary>
        private void List()
        {
            foreach (var a in aspects.Values.SelectMany(a => a)) if (a.Entry != null) a.Entry.OnlyWithWords = !Plugin.Aspects.Value;
            Bar.Things = tiles.Where(t => t.Entry != null && Belongs(t) && !Library.Hides(screen, t.Expansion)).Select(t => t.Entry).ToList();
        }

        /// <summary>A box was ticked, or not any more.</summary>
        private void Include() { Library.CheckExpansion(screen); ready = false; read = 0; Search(); }

        /// <summary>The game has shown and hidden tiles by their expansion.</summary>
        public void Refresh() { if (state != State.Full) return; if (ready) List(); Search(); }

        // ---- searching

        private void Update()
        {
            Bar.Update();
            if (state != State.Full) return;
            // the texts are read and the tiles are made a few in every frame, so that nothing stops for them. Those that were found come first
            var clock = Stopwatch.StartNew(); while (clock.ElapsedMilliseconds < 4 && Read()) { }
            if (missing.Count > 0)
            {
                do { Make(missing[0]); missing.RemoveAt(0); } while (missing.Count > 0 && clock.ElapsedMilliseconds < (found == null ? 7 : 14));
                Arrange(true);
            }
            // and those of the aspects once somebody is about to search
            else if (ready && Bar.Used && found == null) { var tile = tiles.FirstOrDefault(t => t.Kind == Kind.Aspect && t.Place == null && !t.Broken); if (tile != null) { Make(tile); On(tile.Place, false); } }
        }

        private static void Make(Tile tile)
        {
            try { tile.Place = tile.Make(); } catch (Exception e) { Plugin.Failed("No tile for " + tile.Name, e); }
            if (tile.Place == null) tile.Broken = true;
        }

        public void Search()
        {
            if (state != State.Full) return;
            try
            {
                var query = new Query(Bar.Text, conditions); bool searched = found != null; string says = null;
                if (query.Empty) found = null;
                else
                {
                    while (Read()) { }
                    if (!searched) scrolled = Grid.anchoredPosition.y;
                    found = query.Run(Bar.Things);
                    if (found.Count == 0 && conditions == Condition.OfPowers && !(Plugin.Uniques.Value && Plugin.Innates.Value) && query.AsksForPowersOfSpirits) says = index.HasKorean ? "고유 능력 카드나 내재 능력은 오른쪽 체크박스를 켜야 나옵니다." : "Tick the boxes on the right for unique cards and innate powers.";
                    else if (query.Unknown.Count > 0) says = (index.HasKorean ? "모르는 조건입니다: " : "Unknown condition: ") + query.Unknown[0];
                }
                Bar.Says = says; Arrange();
                if (found != null) To(0); else if (searched) To(scrolled);
            }
            catch (Exception e) { Plugin.Failed("The search for \"" + Bar.Text + "\"", e); }
        }

        private const string Mark = "#FFC24A";

        /// <summary>Puts what is seen in order: what was found, or all that belongs in the tab. moved: there are new tiles.</summary>
        private void Arrange(bool moved = false)
        {
            shown.Clear(); missing.Clear(); bool searching = found != null;
            if (searching) foreach (var f in found) { var t = of[f.Entry]; if (!t.Broken) shown.Add(new KeyValuePair<Tile, string>(t, Index.Caption(f, Mark, t.Card == null && t.Kind != Kind.Innate ? 34 : 26))); }
            else foreach (var t in tiles) if ((t.Kind != Kind.Aspect || Plugin.Aspects.Value && t.Entry != null) && Belongs(t) && !Library.Hides(screen, t.Expansion)) shown.Add(new KeyValuePair<Tile, string>(t, t.Entry?.Owner == null ? "" : Index.Caption(new Found { Entry = t.Entry }, Mark, 0)));

            // without a search the game's tiles have their old places, those that are hidden too. Behind a spirit are its aspects, and behind all of them the other tiles
            var seen = new HashSet<Transform>(shown.Where(s => s.Key.Place != null).Select(s => (Transform)s.Key.Place)); int at = 0;
            IEnumerable<Transform> With(Transform t) => aspects.TryGetValue(t, out var a) ? new[] { t }.Concat(a.Select(x => (Transform)x.Place).Where(x => x != null && seen.Contains(x))) : new[] { t };
            foreach (var t in searching ? shown.Select(s => (Transform)s.Key.Place) : own.SelectMany(With).Concat(shown.Where(s => s.Key.Make != null && s.Key.Kind != Kind.Aspect).Select(s => (Transform)s.Key.Place))) if (t != null) { if (t.GetSiblingIndex() != at) { t.SetSiblingIndex(at); moved = true; } at++; }
            foreach (var t in tiles) if (t.Place != null) moved |= On(t.Place, seen.Contains(t.Place));
            missing.AddRange(shown.Where(s => s.Key.Place == null).Select(s => s.Key));

            cards = searching || Powers ? shown.Select(s => s.Key.Card).Where(c => c != null).ToList() : new List<CardController>();
            Bar.Count = searching ? shown.Count : -1;
            // whose it is takes one line, where it was found up to three more
            bool lined = shown.Any(s => s.Value != ""), body = searching && shown.Any(s => s.Value != "" && (s.Key.Entry.Owner == null || s.Value.Contains("\n"))), owned = shown.Any(s => s.Key.Entry?.Owner != null);
            Lay(!lined ? 0 : (body ? 44 : 6) + (owned ? 12 : 0) + (shown.Any(s => s.Key.Kind == Kind.Innate) ? Lowest : 0), moved);
        }

        private static bool On(RectTransform tile, bool on) { if (tile == null || tile.gameObject.activeSelf == on) return false; tile.gameObject.SetActive(on); return true; }

        private void To(float y) { scroll.StopMovement(); Grid.anchoredPosition = new Vector2(Grid.anchoredPosition.x, y); laid = -1; }

        // ---- the lines under the tiles: where it was found, and whose it is. They are not parts of the tiles, because some tiles cut off what
        // ---- is outside of them, and there are only as many as can be seen at once

        private const int Lowest = 11;                               // the title of an innate power hangs out of its tile, most of all one of three lines
        private float gap; private int foot, line = 0;               // line: how high they are at most; 0: there are none
        private RectTransform lines; private readonly List<Line> pool = new List<Line>(); private float laid = -1;
        private sealed class Line { public RectTransform Place; public TextMeshProUGUI Label; public float High; }

        private void Lay(int high, bool moved)
        {
            laid = -1; if (high > 0 && lines == null) { lines = Ui.New("Card Search Lines", Grid); lines.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; Ui.Fill(lines); }
            if (lines != null) { lines.SetAsLastSibling(); lines.gameObject.SetActive(high > 0); }
            if (high == line && !moved) return;
            // between the rows of the power cards the game has left just enough room for the cost, which stands out above a card
            line = high; layout.spacing = new Vector2(layout.spacing.x, high == 0 ? gap : conditions == Condition.OfPowers ? gap + high : Mathf.Max(gap, high + 4)); layout.padding = new RectOffset(layout.padding.left, layout.padding.right, layout.padding.top, foot + high);
            LayoutRebuilder.ForceRebuildLayoutImmediate(Grid);
        }

        private void LateUpdate()
        {
            if (line == 0 || lines == null) return;
            float top = Grid.anchoredPosition.y, height = scroll.viewport.rect.height, now = top * 7919 + height + Grid.rect.width * 31;
            if (now == laid) return; laid = now;
            int used = 0;
            foreach (var s in shown)
            {
                var tile = s.Key.Place; if (tile == null || s.Value == "") continue;
                var size = tile.rect.size; float bottom = tile.anchoredPosition.y - tile.pivot.y * size.y;       // from the top of the grid down
                if (-bottom + line < top || -bottom > top + height) continue;
                if (used == pool.Count) pool.Add(NewLine());
                if (s.Key.Kind == Kind.Innate && s.Key.Low == 0) s.Key.Low = Hangs(tile);
                var l = pool[used++]; float low = s.Key.Low, wide = size.x + layout.spacing.x - 4;
                if (l.Label.text != s.Value) { l.Label.text = s.Value; l.High = l.Label.GetPreferredValues(s.Value, wide - 8, 0).y + 5; }
                l.Place.anchoredPosition = new Vector2(tile.anchoredPosition.x + (.5f - tile.pivot.x) * size.x, bottom - 1 - low);
                l.Place.sizeDelta = new Vector2(wide, Mathf.Min(l.High, line - low)); l.Place.gameObject.SetActive(true);
            }
            for (; used < pool.Count; used++) pool[used].Place.gameObject.SetActive(false);
        }

        private static float Hangs(RectTransform tile)
        {
            var title = tile.GetComponent<PowerView>().TitleLabel; var r = title.rectTransform; float high = title.GetPreferredValues(title.text, r.rect.width, 0).y;
            if (title.enableAutoSizing && high > r.rect.height) high *= title.fontSizeMin / title.fontSizeMax;       // it gets as small as it can, and then hangs out
            return Mathf.Clamp(high / 2 + 1.5f - (tile.InverseTransformPoint(r.TransformPoint(r.rect.center)).y - tile.rect.yMin), 6, Lowest);
        }

        private Line NewLine()
        {
            var place = Ui.New("Line", lines); place.anchorMin = place.anchorMax = new Vector2(0, 1); place.pivot = new Vector2(.5f, 1);
            Ui.Paint(place, new Color(.13f, .09f, .06f, .84f)).raycastTarget = false;
            var label = Ui.Text(Ui.New("Text", place), font, 10, new Color(.96f, .93f, .84f), TextAlignmentOptions.Center); Ui.Fill((RectTransform)label.transform, 4, 2);
            label.enableWordWrapping = true; label.overflowMode = TextOverflowModes.Ellipsis;
            return new Line { Place = place, Label = label };
        }
    }
}
