// The right side of the window: the chances of one of the four parts. What all of them are made of is here: a line of a list and an upright bar, each with its chance.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal abstract class Page
    {
        protected const float X = 308, Y = 76, W = 930, H = 576;                                      // on the sheet
        protected readonly Window window; public readonly RectTransform Box; protected Table Table => window.Table; protected Chances C => window.Table.Chances; private readonly CanvasGroup changes;
        private readonly Dictionary<string, double> had = new Dictionary<string, double>();

        protected Page(Window window, string name) { this.window = window; Box = Look.New(name, window.Sheet, X, Y, W, H); changes = Box.gameObject.AddComponent<CanvasGroup>(); }
        /// <summary>Everything as it is now. Who only looks on can still turn over the leaves.</summary>
        public void Show() { if (changes.interactable != Table.Sets) changes.interactable = Table.Sets; Renew(); }
        protected abstract void Renew();
        public virtual void Tick() { }

        protected void Set(string key, double value) { if (Table.Sets) C[key] = value; }
        /// <summary>Off, or as likely as it was before that.</summary>
        protected void Turn(string key) { if (!Table.Sets) return; double now = C[key]; if (now > 0) { had[key] = now; C[key] = 0; } else C[key] = had.TryGetValue(key, out double v) ? v : Usual(key); }
        /// <summary>How likely something is that was off from the beginning.</summary>
        protected virtual double Usual(string key) => Math.Max(50, Chances.First(key));
        /// <summary>How likely they were before they went off means nothing any more.</summary>
        protected void Forget(IEnumerable<string> keys) { foreach (var k in keys) had.Remove(k); }
        /// <summary>All of them: if any is on, off.</summary>
        protected void Turn(IEnumerable<string> keys) { if (!Table.Sets) return; var all = keys.ToList(); bool on = all.Any(k => C[k] > 0); foreach (var k in all) if (C[k] > 0 == on) Turn(k); }
        protected void Same(IEnumerable<string> keys, double value) { if (Table.Sets) foreach (var k in keys) C[k] = value; }

        /// <summary>So that this one comes as likely as that. What the others are to each other stays; if the bar would not be long enough, all of them get shorter.</summary>
        protected void Weigh(string key, IEnumerable<string> all, double part)
        {
            if (!Table.Sets) return; if (part <= 0) { if (C[key] > 0) Turn(key); return; } var others = all.Where(k => k != key && C[k] > 0).ToList(); double sum = others.Sum(k => C[k]);
            if (part >= 1 || others.Count == 0) { foreach (var k in others) Turn(k); if (C[key] <= 0) Turn(key); return; }
            double wants = part * sum / (1 - part); if (wants > 100) { foreach (var k in others) C[k] = Math.Max(.0001, C[k] * 100 / wants); wants = part * others.Sum(k => C[k]) / (1 - part); } C[key] = Math.Max(.0001, wants);
        }
        protected static double Share(Chances c, string key, double sum) => sum > 0 ? c[key] / sum : 0;

        protected TextMeshProUGUI Title(float x, float y, float w, string text, float size = 21) => Look.Say(Look.New("Title", Box, x, y, w, 30), text, size, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles);

        /// <summary>An upright bar with a name and its chance below it. The weight goes up and down beside the flower.</summary>
        protected sealed class Tall
        {
            public readonly string Key; private readonly Bar bar; public readonly TextMeshProUGUI Name; private readonly Percent percent; private readonly Weight weight; private readonly Rect way;
            public Tall(Page page, string key, float x, float y, float w, float h, string name, float size, string flower, Func<IEnumerable<string>> all)
            {
                Key = key; way = new Rect(x + w / 2 + 14, y - 9, 27, h); bar = new Bar(page.Box, "Bar " + key, x + w / 2 - 13, y, 26, h, 11, 24, flower, v => page.Set(key, v)); var box = Look.New("Name " + key, page.Box, x, y + h + 11, w, 20); Name = Look.Say(box, name, size, Look.Ink, TextAlignmentOptions.Center).Fits(size * .6f);
                var hit = Look.Press(box, Name, () => page.Turn(key)); hit.targetGraphic = null; percent = new Percent(page.window, page.Box, x, y + h + 29, w, 20, 14, TextAlignmentOptions.Center, p => page.Weigh(key, all(), p)); weight = new Weight(page.window, page.Box, way.x, way.y, way.width, 18, 14, TextAlignmentOptions.Left, v => page.Set(key, v));
            }
            public void Show(Chances c, double sum, bool counts = true, bool there = true) { double v = there ? c[Key] : 0; bar.Show(v, counts); bar.Slider.interactable = there; percent.Show(there ? Share(c, Key, sum) : 0, counts); weight.Show(v, counts, there); weight.Box.anchoredPosition = new Vector2(way.x, way.height * (float)v / 100 - way.yMax); Name.Set(v > 0 && counts ? Look.Ink : Look.Pale); }
        }

        /// <summary>A line with a picture, a name, a bar and the chance.</summary>
        protected sealed class Row
        {
            public readonly string Key; public readonly RectTransform Box; public readonly Image Picture; public readonly TextMeshProUGUI Name; private readonly Bar bar; private readonly Percent percent; private readonly Weight weight; private readonly float wide;
            /// <summary>picture: how large; 0 for none. before: where the name begins. after: where the bar does.</summary>
            public Row(Page page, Transform parent, string key, string name, string picture, string flower, float w, float h, float side, float before, float after, float names, float size, Func<IEnumerable<string>> all)
            {
                Key = key; Box = Look.New("Row " + key, parent); Box.sizeDelta = new Vector2(w, h); var hit = Look.New("Turn", Box, 0, 0, names, h); Look.Paint(hit, null, Color.clear, true); if (side > 0) Picture = Look.Icon(Look.New("Picture", hit, 0, (h - side) / 2, side, side), picture);
                Name = Look.Say(Look.New("Name", hit, before, 0, names - before, h), name, size).Fits(size * .6f); var button = Look.Press(hit, Name, () => page.Turn(key)); button.targetGraphic = null; Name.raycastTarget = false;
                wide = w - 52 - after; bar = new Bar(Box, "Bar", after, (h - 26) / 2, wide, 26, 11, 24, flower, v => page.Set(key, v)); weight = new Weight(page.window, Box, w - 74, (h - 24) / 2, 28, 24, 15, TextAlignmentOptions.Right, v => page.Set(key, v)); percent = new Percent(page.window, Box, w - 46, (h - 24) / 2, 46, 24, 15, TextAlignmentOptions.Right, p => page.Weigh(key, all(), p)); Look.Line(Box, 0, h - 1, w, 1);
            }
            public void Show(Chances c, double sum, bool counts = true) { double v = c[Key]; bool on = v > 0 && counts; bar.Show(v, counts); percent.Show(Share(c, Key, sum), counts); weight.Show(v, counts); bar.Wide(wide - (Weight.Shown ? 36 : 0)); Name.Set(on ? Look.Ink : Look.Pale); if (Picture != null) Picture.Set(on ? Color.white : new Color(1, 1, 1, .4f)); }
        }

        /// <summary>A bar between two things.</summary>
        protected sealed class Between
        {
            private readonly string key; private readonly Bar bar; private readonly Percent percent, rest; private readonly TextMeshProUGUI left, right;
            /// <summary>signs: the pictures that the game has for the two, behind their names.</summary>
            public Between(Page page, string key, float x, float y, float w, string left, string right, params string[] signs)
            {
                this.key = key; Look.Glow(page.Box, x, y, w, 62); bool two = right != null, seen = signs.Length == 2; if (seen) { Look.Paint(Look.New("Sign", page.Box, x + 8, y + 2, 142, 29), signs[0]); Look.Paint(Look.New("Sign", page.Box, x + w - 150, y + 2, 142, 29), signs[1]); } this.left = Look.Say(Look.New("Left", page.Box, x + 12, y + 4, two ? w / 2 - 70 : w - 70, 26), left, 17, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles).Fits(11);
                if (two) { this.right = Look.Say(Look.New("Right", page.Box, x + w / 2 + 58, y + 4, w / 2 - 70, 26), right, 17, Look.Ink, TextAlignmentOptions.Right, Look.OfTitles).Fits(11); rest = new Percent(page.window, page.Box, x + w / 2 - 58, y + 5, 56, 24, 15, TextAlignmentOptions.Left, p => page.Set(key, 100 - 100 * p)); }
                if (seen) { ((RectTransform)this.left.transform).At(x + 16, y + 3, 126, 26); ((RectTransform)this.right.transform).At(x + w - 142, y + 3, 126, 26); this.left.alignment = this.right.alignment = TextAlignmentOptions.Center; }
                percent = new Percent(page.window, page.Box, two ? x + w / 2 + 2 : x + w - 64, y + 5, two ? 56 : 52, 24, 15, TextAlignmentOptions.Right, p => page.Set(key, 100 * p)); bar = new Bar(page.Box, "Bar " + key, x + 20, y + 31, w - 40, 26, 12, 26, "FlowerToggleChecked", v => page.Set(key, v), 1);
            }
            public void Show(Chances c, bool there) { double v = there ? c[key] : 0; bar.Show(v, there); bar.Slider.interactable = there; percent.Show(v / 100, there); rest?.Show(1 - v / 100, there); left.Set(there && (right != null ? v < 100 : v > 0) ? Look.Ink : Look.Pale); right?.Set(there && v > 0 ? Look.Ink : Look.Pale); }
        }
    }
}
