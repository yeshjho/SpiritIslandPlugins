// The island: which map, which boards, and how balanced boards lie.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Maps : Page
    {
        private sealed class Card { public GameObject Box; public string Key; public Image Picture; public TextMeshProUGUI Name, Mark; public Bar Bar; public Percent Percent; public Weight Weight; public float Wide; }
        private readonly Between map, extra, islands; private readonly List<Tall> balanced, thematic; private readonly Flower advised; private readonly Chip[] counts = new Chip[Layouts.Most + 1]; private readonly List<Card> cards = new List<Card>(); private readonly RectTransform area; private readonly TextMeshProUGUI note; private readonly Split split; private readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>(); private int boards, shown;
        private const float Middle = 76, Lower = 276;

        public Maps(Window window) : base(window, "Maps")
        {
            map = new Between(this, "map", 2, 0, 430, Words.Of("균형 지도", "Balanced Map"), Words.Of("테마 지도", "Thematic Map"), "BalancedButton", "ThematicButton"); extra = new Between(this, "extra", 454, 0, 226, Words.Of("추가 보드", "Extra Board"), null); islands = new Between(this, "islands", 702, 0, 226, Words.Of("군도", "Archipelago"), null);
            var even = Facts.Boards.Where(b => !b.Thematic).ToList(); var odd = Facts.Boards.Where(b => b.Thematic).ToList(); float half = 448, wide = half / Mathf.Max(1, even.Count), from = half + 26, other = (W - from) / Mathf.Max(1, odd.Count);
            Title(4, Middle, 200, Words.Of("균형 보드", "Balanced Boards")); Title(from + 4, Middle, 200, Words.Of("테마 보드", "Thematic Boards")); Look.Paint(Look.New("Line", Box, half + 12, Middle + 8, 1, 180), null, new Color(.35f, .22f, .1f, .35f));
            List<Tall> Row(List<Board> all, float x, float w) => all.Select((b, i) =>
            {
                float at = x + i * w; var box = Look.New("Picture " + b.Id, Box, at, Middle + 30, w, 38); pictures[b.Id] = Look.Icon(Look.New("Board", box).Fill(1, 0), b.Id); var tall = new Tall(this, "board." + b.Id, at, Middle + 74, w, 64, b.Shown, 15, "FlowerToggleChecked", () => all.Where(o => Table.Situation.Owned(o.Id)).Select(o => "board." + o.Id)); return tall;
            }).ToList();
            balanced = Row(even, 0, wide); thematic = Row(odd, from, other); advised = new Flower(Box, "Advised", W - 292, Middle + 1, 292, 28, Words.Of("게임이 권하지 않는 조합 피하기", "Avoid what the game advises against"), 15, Look.Ink, () => { if (Table.Sets) C.Set("advised", !C.Is("advised")); });

            // how boards lie; many at once, as on the other sides, but only for the number of boards that is seen
            Look.Line(Box, 0, Lower, W, 1); var title = Title(4, Lower + 6, 300, Words.Of("섬 배치", "Layout")); float chip = 44, only = Words.Korean ? 82 : 98, x = W - only, left = 4 + title.GetPreferredValues(title.text).x + 14; int kinds = Layouts.Most - 1;
            Look.Chip(Box, "Standard", x, Lower + 7, only, 28, Words.Of("기본만", "Standard only"), 14.5f, () => { Same(Others(true), 0); Forget(Others(false)); Set(cards[0].Key, 50); }); x -= 88; Look.Chip(Box, "Same", x, Lower + 7, 82, 28, Words.Of("모두 같게", "All the same"), 14.5f, () => Same(cards.Select(c => c.Key), 50)); x -= 14 + kinds * chip;
            for (int n = 2; n <= Layouts.Most; n++) { int which = n; var c = counts[n] = Look.Chip(Box, "Boards " + n, x + (n - 2) * chip, Lower + 7, chip, 28, n.ToString(), 17, () => { boards = which; window.Typing.Close(true); window.Again(); }); Look.Free(c.Box); }
            Look.Say(Look.New("Boards", Box, x - 70, Lower + 7, 60, 28), Words.Of("보드 수", "Boards"), 15, Look.Soft, TextAlignmentOptions.Right).Fits(10); note = Look.Say(Look.New("Note", Box, left, Lower + 8, x - 74 - left, 28), Words.Of("균형 지도에서만 씁니다.", "Only with the balanced map."), 14.5f, Look.Soft).Fits(9);
            split = new Split(window, Box, left, Lower + 7, x - 72 - left, Divide); area = Look.New("Layouts", Box, 0, Lower + 42, W, H - Lower - 42);
        }

        protected override void Renew()
        {
            var s = Table.Situation; bool even = s.Extra || s.Islands; double other = C["map"]; map.Show(C, true); extra.Show(C, s.Extra); islands.Show(C, s.Islands && other < 100); advised.Show(C.Is("advised"));
            foreach (var all in new[] { balanced, thematic }) { bool counts = all == balanced ? other < 100 : other > 0; double sum = all.Where(b => s.Owned(Id(b))).Sum(b => C[b.Key]); foreach (var b in all) { bool there = s.Owned(Id(b)); b.Show(C, sum, counts, there); pictures[Id(b)].Set(there && C[b.Key] > 0 && counts ? Color.white : new Color(1, 1, 1, .35f)); } }
            // at first the one that is most likely to come
            if (boards == 0) { int n = Mathf.Max(1, s.Now.Seats.Count) + (C["extra"] >= 50 && s.Extra ? 1 : 0); boards = Mathf.Clamp(n, 2, Layouts.Most); } for (int n = 2; n <= Layouts.Most; n++) { bool on = n == boards; counts[n].Face.Set(on ? new Color(1, .74f, .4f) : Color.white); counts[n].Label.Set(on ? Look.Ink : Look.Soft); counts[n].Label.fontStyle = on ? FontStyles.Bold : FontStyles.Normal; }
            if (shown != boards) Deal(); double weights = cards.Sum(c => C[c.Key]); bool used = other < 100;
            foreach (var c in cards) { double v = C[c.Key]; c.Bar.Show(v, used); c.Percent.Show(Share(C, c.Key, weights), used); c.Weight.Show(v, used); if (c.Wide > 0) Beside(c); bool on = v > 0 && used; c.Picture.Set(on ? Color.white : new Color(1, 1, 1, .4f)); c.Name.Set(on ? Look.Ink : Look.Pale); if (c.Mark != null) c.Mark.Set(on ? Look.Red : Look.Pale); }
            split.Show(weights > 0 ? C[cards[0].Key] / weights : 0, weights > 0 ? 1 - C[cards[0].Key] / weights : 0, used); note.Set(!used);
        }
        private static string Id(Tall board) => board.Key.Substring("board.".Length);

        // ---- the standard layout and the others

        private List<string> gone = new List<string>(); private int since = -1, of;
        private List<string> Others(bool on) => cards.Skip(1).Select(c => c.Key).Where(k => !on || C[k] > 0).ToList();
        /// <summary>So much in % for all other layouts, the same for each: for those that are on, or for all of them if none is. The bar may come to its end and back without one that was off coming with it.</summary>
        private void Divide(double rest)
        {
            if (!Table.Sets) return; var on = Others(true); if (on.Count == 0) on = C.Version == since && of == boards ? gone : Others(false); Forget(Others(false).Except(on)); Set(cards[0].Key, 100 - rest); foreach (var k in on) Set(k, rest / on.Count); if (rest <= 0) { gone = on; since = C.Version; of = boards; }
        }
        /// <summary>The standard layout is to come as often as that. If nothing else is there to come in its place, all others are.</summary>
        private void Weigh(string key, double part) { if (key == cards[0].Key && part > 0 && part < 1 && Others(true).Count == 0) Divide(100 - 100 * part); else Weigh(key, cards.Select(c => c.Key), part); }
        /// <summary>One more layout comes as often as the others that are there: all of them may be small.</summary>
        protected override double Usual(string key) { var on = cards.Count > 0 && cards.Skip(1).Any(c => c.Key == key) ? Others(true) : null; return on != null && on.Count > 0 ? on.Average(k => C[k]) : base.Usual(key); }

        /// <summary>A bar between the two, in one line.</summary>
        private sealed class Split
        {
            private readonly RectTransform box; private readonly Bar bar; private readonly Percent standard, others; private readonly TextMeshProUGUI left, right;
            /// <summary>divide: so much in % for the others.</summary>
            public Split(Window window, Transform parent, float x, float y, float w, Action<double> divide)
            {
                box = Look.New("Split", parent, x, y, w, 28); left = Look.Say(Look.New("Left", box, 0, 0, 60, 28), Words.Of("기본", "Standard"), 15, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles); right = Look.Say(Look.New("Right", box, w - 60, 0, 60, 28), Words.Of("그 외", "Others"), 15, Look.Ink, TextAlignmentOptions.Right, Look.OfTitles);
                float from = left.GetPreferredValues(left.text).x + 5, to = w - right.GetPreferredValues(right.text).x - 5; standard = new Percent(window, box, from, 2, 42, 24, 15, TextAlignmentOptions.Left, p => divide(100 - 100 * p)); others = new Percent(window, box, to - 42, 2, 42, 24, 15, TextAlignmentOptions.Right, p => divide(100 * p));
                bar = new Bar(box, "Bar layouts", from + 54, 1, to - from - 108, 26, 11, 24, "FlowerToggleChecked", divide, 1);
            }
            public void Show(double standard, double others, bool counts) { box.Set(counts); bar.Show(100 * others); this.standard.Show(standard); this.others.Show(others); left.Set(standard > 0 ? Look.Ink : Look.Pale); right.Set(others > 0 ? Look.Ink : Look.Pale); }
        }

        /// <summary>The weight is in the lower right corner of a card, where the name of a large one is as well.</summary>
        private static void Beside(Card c) { bool weight = Weight.Shown; var box = (RectTransform)c.Name.transform; c.Name.alignment = weight ? TextAlignmentOptions.Left : TextAlignmentOptions.Center; box.anchoredPosition = new Vector2(weight ? 8 : 2, box.anchoredPosition.y); box.sizeDelta = new Vector2(c.Wide - (weight ? 44 : 8), box.sizeDelta.y); }

        /// <summary>A card for each way the boards can lie, in as many lines as it takes.</summary>
        private void Deal()
        {
            shown = boards; foreach (var c in cards) UnityEngine.Object.Destroy(c.Box); cards.Clear(); var shapes = Layouts.Shown(boards).ToList(); bool more = Layouts.More(boards); int n = shapes.Count + (more ? 1 : 0), across = Mathf.Max(n > 9 ? 9 : 7, Mathf.Min(9, n)), lines = (n + across - 1) / across; float w = W / across, h = area.sizeDelta.y / lines, side = lines == 1 ? Mathf.Min(w - 8, 124) : Mathf.Min(w - 30, h - 30);
            if (lines == 1) h = side + 66;
            for (int i = 0; i < n; i++)
            {
                bool rest = i == shapes.Count; var shape = rest ? shapes[shapes.Count - 1] : shapes[i]; var card = new Card { Key = rest ? SpiritIslandRandomizer.Draw.Key(boards) : SpiritIslandRandomizer.Draw.Key(shape) }; var box = Look.New("Card " + (i + 1), area, i % across * w, i / across * h, w, h); card.Box = box.gameObject; cards.Add(card);
                var hit = Look.New("Turn", box, 2, 0, w - 4, lines == 1 ? side + 24 : side + 2); var back = Look.Paint(hit, "ParchmentBoxBrownOutline", new Color(1, 1, 1, .75f), true); card.Picture = Look.Icon(Look.New("Picture", hit, (w - 4 - side) / 2, 1, side, side), Signs.Island(shape), Color.white); string key = card.Key; Look.Press(hit, back, () => Turn(key));
                if (rest) { card.Picture.transform.localScale = new Vector3(.9f, .9f, 1); card.Mark = Look.Say(Look.New("Mark", hit, 0, 0, w - 4, side), "?", side * .62f, Look.Red, TextAlignmentOptions.Center, Look.OfTitles); }
                string name = rest ? Words.Of(lines > 1 ? "그 밖" : w < 110 ? "그 밖의 모양" : "그 밖의 모양 전부", lines == 1 ? "All others" : "Others") : i == 0 ? Words.Of(lines == 1 ? "기본 배치" : "기본", lines == 1 ? "Standard" : "1") : lines == 1 ? Words.Of("모양 ", "Shape ") + (i + 1) : (i + 1).ToString();
                card.Name = lines == 1 ? Look.Say(Look.New("Name", hit, 2, side, w - 8, 22), name, 14, Look.Ink, TextAlignmentOptions.Center).Fits(9) : Look.Say(Look.New("Name", hit, 5, 2, 40, 16), name, 12, Look.Ink);
                float y = lines == 1 ? side + 28 : side + 3; card.Bar = new Bar(box, "Bar", 14, y, w - 58, 24, 9, 20, "FlowerToggleChecked", v => Set(key, v)); card.Percent = new Percent(window, box, w - 42, y, 36, 24, 12.5f, TextAlignmentOptions.Right, p => Weigh(key, p)); card.Wide = lines == 1 ? w : 0; card.Weight = new Weight(window, box, w - 39, lines == 1 ? y - 26 : y - 21, 30, 18, 12.5f, TextAlignmentOptions.Right, v => Set(key, v));
            }
        }
    }
}
