// The lines under the tiles: where it was found, and whose it is. They are not parts of the tiles, because some tiles cut off what is
// outside of them, and there are only as many as can be seen at once.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal sealed class Lines
    {
        private sealed class Line { public RectTransform Place; public TextMeshProUGUI Label; public float High; }

        private readonly RectTransform grid; private readonly ScrollRect scroll; private readonly GridLayoutGroup layout; private readonly TMP_FontAsset font; private readonly bool single;
        private RectTransform place; private readonly List<Line> pool = new List<Line>(); private int used;
        private float laid = -1;

        /// <summary>How high they are at most; 0: there are none.</summary>
        public int High { get; private set; }

        /// <summary>single: each is one line of text and not more.</summary>
        public Lines(RectTransform grid, ScrollRect scroll, TMP_FontAsset font, bool single) { this.grid = grid; this.scroll = scroll; this.font = font; this.single = single; layout = grid.GetComponent<GridLayoutGroup>(); }

        /// <summary>Other tiles are seen, or in other places.</summary>
        public void Begin(int high)
        {
            High = high; laid = -1;
            // the game empties the window of a deck with everything that is in it
            if (place == null || place.parent != grid) { if (high == 0) return; pool.Clear(); place = Ui.New("Card Search Lines", grid); place.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; Ui.Fill(place); }
            place.SetAsLastSibling(); place.gameObject.SetActive(high > 0);
        }

        public void Again() => laid = -1;

        /// <summary>Asked in every frame. True: they have to be put under the tiles anew, one after the other, and then End.</summary>
        public bool Moved()
        {
            if (High == 0 || place == null) return false;
            float now = grid.anchoredPosition.y * 7919 + scroll.viewport.rect.height + grid.rect.width * 31;
            if (now == laid) return false;
            laid = now; used = 0; return true;
        }

        private static float Bottom(RectTransform tile) => tile.anchoredPosition.y - tile.pivot.y * tile.rect.height;       // from the top of the grid down

        public bool Sees(RectTransform tile)
        {
            float top = grid.anchoredPosition.y, bottom = -Bottom(tile);
            return bottom + High >= top && bottom <= top + scroll.viewport.rect.height;
        }

        /// <summary>low: how far something of the tile hangs out below.</summary>
        public void Put(RectTransform tile, string text, float low)
        {
            var l = Next(); used++; float wide = Wide(tile);
            // one line alone touches its tile, and leaves free what the next tile has over its edge: the cost
            if (l.Label.text != text) { l.Label.text = text; l.High = single ? High - 3 : l.Label.GetPreferredValues(text, wide - 8, 0).y + 5; }
            l.Place.anchoredPosition = new Vector2(tile.anchoredPosition.x + (.5f - tile.pivot.x) * tile.rect.width, Bottom(tile) - (single ? 0 : 1) - low);
            l.Place.sizeDelta = new Vector2(wide, Mathf.Min(l.High, High - low)); l.Place.gameObject.SetActive(true);
        }

        public void End() { for (; used < pool.Count; used++) pool[used].Place.gameObject.SetActive(false); }

        /// <summary>Whether a text has room in one line under this tile.</summary>
        public bool Fits(RectTransform tile, string text) => Next().Label.GetPreferredValues(text).x <= Wide(tile) - 8;

        private float Wide(RectTransform tile) => tile.rect.width + layout.spacing.x - 4;

        private Line Next()
        {
            if (used < pool.Count) return pool[used];
            var at = Ui.New("Line", place); at.anchorMin = at.anchorMax = new Vector2(0, 1); at.pivot = new Vector2(.5f, 1);
            Ui.Paint(at, new Color(.13f, .09f, .06f, .84f)).raycastTarget = false;
            var label = Ui.Text(Ui.New("Text", at), font, 10, new Color(.96f, .93f, .84f), TextAlignmentOptions.Center); Ui.Fill((RectTransform)label.transform, 4, single ? 0 : 2);
            label.enableWordWrapping = !single; label.overflowMode = TextOverflowModes.Ellipsis;
            var line = new Line { Place = at, Label = label }; pool.Add(line); return line;
        }
    }
}
