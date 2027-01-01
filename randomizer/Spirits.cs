// The spirits: how many of them, and how likely each is. Those with aspects can be opened: which aspect comes is drawn when the spirit has come.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Spirits : Page
    {
        private sealed class Entry { public Spirit Spirit; public string Name; public Row Row; public Button Opens; public TextMeshProUGUI Says; public Image Arrow; public List<Row> Aspects; public bool Open; }
        private const float Top = 196, Line = 36, Less = 30, Gap = 22, Side = 12; private static float Column => (W - Side - Gap) / 2;
        private readonly Flower keep; private readonly TextMeshProUGUI hint; private readonly Tall[] numbers; private readonly RectTransform content, view; private readonly List<Entry> all; private readonly Chip[] kinds = new Chip[4]; private readonly Chip expansions; private string laid;
        
        public Spirits(Window window) : base(window, "Spirits")
        {
            Title(4, 0, 220, Words.Of("정령 수", "Number of Spirits")); keep = new Flower(Box, "Keep", 2, 36, 250, 34, "", 18, Look.Ink, () => { if (Table.Sets) C.Set("spirits.keep", !C.Is("spirits.keep")); });
            hint = Look.Say(Look.New("Hint", Box, 6, 74, 260, 44), "", 14.5f, Look.Soft, TextAlignmentOptions.TopLeft); hint.enableWordWrapping = true; Look.Glow(Box, 322, 6, 576, 130);
            numbers = Enumerable.Range(1, 6).Select(n => new Tall(this, "spirits." + n, 322 + (n - 1) * 96, 8, 96, 74, n.ToString(), 18, "FlowerToggleChecked", () => Enumerable.Range(1, Table.Situation.Most).Select(i => "spirits." + i))).ToArray();
            Look.Line(Box, 0, 152, W, 1); Title(4, 158, 140, Words.Of("정령", "Spirits"));

            // many at once
            float x = W; Chip Put(string name, float w, string text, Action click) { x -= w; var made = Look.Chip(Box, name, x, 160, w, 27, text, 14.5f, click); x -= 6; return made; } void Word(string text, float w) { x -= w; Look.Say(Look.New("Word", Box, x, 160, w - 6, 27), text, 14, Look.Soft, TextAlignmentOptions.Right).Fits(9); x -= 2; }
            expansions = Put("Expansions", 78, Words.Of("확장", "Expansion"), Expansions); ((RectTransform)expansions.Label.transform).offsetMax = new Vector2(-20, -1); Look.Icon(Look.New("Arrow", expansions.Box, 60, 8, 12, 12), Signs.Down, Look.Ink); string[] names = { Words.Of("낮음", "Low"), Words.Of("보통", "Moderate"), Words.Of("높음", "High"), Words.Of("매우 높음", "Very High") };
            for (int i = 3; i >= 0; i--) { int which = i; kinds[i] = Put("Complexity " + (i + 1), i == 3 ? 82 : Words.Korean ? 54 : 66, names[i], () => Turn(Of(s => Kind(s) == which))); }
            Word(Words.Of("복잡도", "Complexity"), Words.Korean ? 54 : 78); x -= 6; Put("None", 82, Words.Of("모두 끄기", "All off"), () => { foreach (var k in Of(s => true)) if (C[k] > 0) Turn(k); }); Put("Same", 82, Words.Of("모두 같게", "All the same"), () => Same(Of(s => true), 50)); Word(Words.Of("한꺼번에", "At once"), 70);

            view = Look.New("View", Box, 0, Top, W, H - Top); Look.Paint(view, null, Color.clear, true); view.gameObject.AddComponent<RectMask2D>(); content = Look.New("Content", view, 0, 0, W - Side, 10); Slide(view, content);
            all = Facts.Spirits.Select(s => new Entry { Spirit = s, Name = Words.Shown(s.Title) }).OrderBy(e => e.Name, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>What is longer than there is room for can be moved up and down.</summary>
        private void Slide(RectTransform view, RectTransform content)
        {
            var slides = view.gameObject.AddComponent<ScrollRect>(); slides.content = content; slides.viewport = view; slides.horizontal = false; slides.movementType = ScrollRect.MovementType.Clamped; slides.scrollSensitivity = 36; slides.decelerationRate = .05f;
            var way = Look.New("Scrollbar", Box, W - 9, Top + 2, 9, H - Top - 4); var back = Look.Paint(way, null, new Color(.294f, .251f, .208f, .3f), true); var hand = Look.New("Handle", Look.New("Area", way).Fill()).Fill(); var face = Look.Paint(hand, "Handle", new Color(.984f, .314f, .098f), true); face.pixelsPerUnitMultiplier = 3;
            var bar = way.gameObject.AddComponent<Scrollbar>(); bar.navigation = Look.None; bar.targetGraphic = face; bar.handleRect = hand; bar.direction = Scrollbar.Direction.BottomToTop; slides.verticalScrollbar = bar; slides.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide; Look.Free(way);
        }

        private static int Kind(Spirit s) => Mathf.Clamp(s.Complexity, 0, 3);
        private bool There(Spirit s) => s.Aspects.Any(a => Table.Situation.Can(s, a));
        private IEnumerable<string> Of(Func<Spirit, bool> which) => Facts.Spirits.Where(s => There(s) && which(s)).Select(s => "spirit." + s.Id).ToList();

        private void Expansions()
        {
            var choices = window.Choices; choices.Show(expansions.Box, 236); var there = Facts.Spirits.Where(There).ToList();
            foreach (var e in there.Select(s => s.Expansion).Distinct().OrderBy(x => Array.IndexOf(GameConstants.AvailableExpansions, x))) { var keys = Of(s => s.Expansion == e).ToList(); choices.Add("Expansion", Name(e), () => { Turn(keys); Expansions(); }, keys.Any(k => C[k] > 0)); }
        }
        private static string Name(string expansion)
        {
            switch (expansion)
            {
                case "CoreGame": return Words.Of("기본판", "Core Game");
                case "PromoPack1": return Words.Of("프로모 팩 1", "Promo Pack 1");
                case "PromoPack2": return Words.Of("프로모 팩 2", "Promo Pack 2");
                case "BranchAndClaw": return Words.Of("가지와 발톱", "Branch & Claw");
                case "Horizons": return Words.Of("정령섬: 지평선", "Horizons of Spirit Island");
                case "JaggedEarth": return Words.Of("찢긴 땅", "Jagged Earth");
                case "NatureIncarnate": return Words.Of("자연의 화신", "Nature Incarnate");
                default: return expansion;
            }
        }

        protected override void Renew()
        {
            var s = Table.Situation; int now = s.Stay; bool kept = s.Wave || now > 0 && C.Is("spirits.keep"); keep.Show(kept); keep.Label.Set(Words.Of($"지금 수 그대로 ({now})", $"As many as now ({now})")); keep.Button.interactable = Table.Sets && now > 0 && !s.Wave;
            hint.Set(s.Wave ? Words.Of("두 번째 웨이브에서는 정령만 뽑습니다.", "For the next wave only spirits are drawn.") : kept ? Words.Of("끄면 오른쪽의 확률로 정령 수도 뽑습니다.", "If this is off, the number of spirits is drawn as well.") : Words.Of("오른쪽의 확률로 정령 수도 뽑습니다.", "The number of spirits is drawn as well.")); double sum = Enumerable.Range(1, s.Most).Sum(i => C["spirits." + i]); for (int i = 0; i < 6; i++) numbers[i].Show(C, sum, !kept, i < s.Most);

            var there = all.Where(e => There(e.Spirit)).ToList(); Lay(there); sum = there.Sum(e => C["spirit." + e.Spirit.Id]);
            foreach (var e in there)
            {
                e.Row.Show(C, sum); if (e.Opens == null) continue; var can = e.Spirit.Aspects.Where(a => s.Can(e.Spirit, a)).ToList(); int more = can.Count(a => a.Id != ""); e.Opens.Set(more > 0); e.Says.Set(Words.Of("양상 ", "Aspects ") + more); e.Arrow.transform.localEulerAngles = new Vector3(0, 0, e.Open ? 0 : 90); if (!e.Open) continue;
                double within = can.Sum(a => C[Key(e.Spirit, a)]); foreach (var r in e.Aspects) if (r.Box.gameObject.activeSelf) r.Show(C, within, C["spirit." + e.Spirit.Id] > 0);
            }
            for (int i = 0; i < 4; i++) { var keys = Of(x => Kind(x) == i).ToList(); kinds[i].Label.Set(keys.Any(k => C[k] > 0) ? Look.Ink : Look.Pale); kinds[i].Button.interactable = keys.Count > 0; }
        }
        private static string Key(Spirit s, Aspect a) => $"aspect.{s.Id}_{a.Id}";

        /// <summary>In two columns, one after the other from the top. Opened ones push down what is below them.</summary>
        private void Lay(List<Entry> there)
        {
            string how = string.Join(" ", there.Select(e => e.Spirit.Id + (e.Open ? "+" + string.Join(",", e.Spirit.Aspects.Where(a => Table.Situation.Can(e.Spirit, a)).Select(a => a.Id)) : ""))); if (how == laid) return; laid = how; foreach (var e in all) if (e.Row != null && !there.Contains(e)) e.Row.Box.Set(false);
            int left = (there.Count + 1) / 2; float deep = 0;
            for (int i = 0; i < there.Count; i++)
            {
                var e = there[i]; if (i == 0 || i == left) { deep = Mathf.Max(deep, y); y = 0; } float x = i < left ? 0 : Column + Gap; if (e.Row == null) Make(e); e.Row.Box.Set(true); e.Row.Box.At(x, y, Column, Line); y += Line; if (e.Aspects == null) continue;
                foreach (var r in e.Aspects) { var a = e.Spirit.Aspects.Find(k => Key(e.Spirit, k) == r.Key); bool on = e.Open && Table.Situation.Can(e.Spirit, a); r.Box.Set(on); if (on) { r.Box.At(x + 40, y, Column - 40, Less); y += Less; } }
            }
            content.sizeDelta = new Vector2(W - Side, Mathf.Max(deep, y) + 4); y = 0;
        }
        private float y;

        private void Make(Entry e)
        {
            var s = e.Spirit; bool more = s.Aspects.Count > 1; float w = Column; e.Row = new Row(this, content, "spirit." + s.Id, s.Title, s.Id, "Flower_" + s.Id, w, Line, 34, 41, w - 168, more ? w - 244 : w - 182, 17, () => Of(x => true)); if (!more) return;
            var box = Look.New("Opens", e.Row.Box, w - 242, 5, 68, 26); var hit = Look.Paint(box, null, Color.clear, true); e.Arrow = Look.Icon(Look.New("Arrow", box).Around(8, 13, 11, 11), Signs.Down, new Color(.1f, .38f, .33f)); e.Says = Look.Say(Look.New("Text", box, 16, 0, 52, 26), "", 14, new Color(.1f, .38f, .33f)).Fits(9); e.Opens = Look.Press(box, e.Says, () => Open(e)); e.Says.raycastTarget = false; hit.raycastTarget = true; Look.Free(box);
        }
        private void Open(Entry e)
        {
            e.Open = !e.Open; if (e.Aspects == null) e.Aspects = e.Spirit.Aspects.Select(a => new Row(this, content, Key(e.Spirit, a), a.Id == "" ? Words.Of("기본", "No Aspect") : a.Title, null, "Flower_" + e.Spirit.Id, Column - 40, Less, 0, 6, Column - 40 - 168, Column - 40 - 182, 15.5f, () => e.Spirit.Aspects.Where(x => Table.Situation.Can(e.Spirit, x)).Select(x => Key(e.Spirit, x)))).ToList(); window.Again();
        }
    }
}
