// Adversaries: how many, which, and at which level. Scenarios: whether there is one, and which.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace SpiritIslandRandomizer
{
    internal sealed class Adversaries : Page
    {
        private readonly Tall[] numbers, levels; private readonly List<Row> rows; private const float Top = 196;

        public Adversaries(Window window) : base(window, "Adversaries")
        {
            Title(4, 0, 200, Words.Of("적대국 수", "Number of Adversaries")); Look.Glow(Box, 4, 34, 240, 116); numbers = Enumerable.Range(0, 3).Select(n => new Tall(this, "adversaries." + n, 12 + n * 74, 36, 74, 64, n.ToString(), 18, "FlowerToggleChecked", () => Enumerable.Range(0, Table.Situation.Two ? 3 : 2).Select(i => "adversaries." + i))).ToArray();
            Title(300, 0, 200, Words.Of("레벨", "Level")); Look.Glow(Box, 300, 34, 620, 116); levels = Enumerable.Range(0, 7).Select(n => new Tall(this, "level." + n, 308 + n * 86, 36, 86, 64, n == 0 ? Words.Of("기본", "Base") : n.ToString(), 18, "FlowerToggleChecked", () => Enumerable.Range(0, 7).Select(i => "level." + i))).ToArray();
            Look.Line(Box, 0, 160, W, 1); var title = Title(4, 165, 160, Words.Of("적대국", "Adversaries")); Look.Say(Look.New("Hint", Box, 4 + title.GetPreferredValues(title.text).x + 14, 166, 560, 30), Words.Of("둘일 때는 주 적대국을 먼저 뽑고, 레벨은 따로 뽑습니다.", "If there are two, the leading one is drawn first, and each has a level of its own."), 14.5f, Look.Soft).Fits(10);
            Look.Chip(Box, "None", W - 82, 168, 82, 27, Words.Of("모두 끄기", "All off"), 14.5f, () => { foreach (var k in Keys()) if (C[k] > 0) Turn(k); }); Look.Chip(Box, "Same", W - 170, 168, 82, 27, Words.Of("모두 같게", "All the same"), 14.5f, () => Same(Keys(), 50));
            int left = (Facts.Adversaries.Count + 1) / 2; float w = (W - 30) / 2, h = Mathf.Min(88, (H - Top - 12) / Mathf.Max(1, left));
            rows = Facts.Adversaries.Select((a, i) =>
            {
                var row = new Row(this, Box, "adversary." + a.Id, a.Title, a.Id, "FlowerToggleChecked", w, h, 62, 76, w - 200, w - 210, 19, Keys); row.Box.At(i < left ? 0 : w + 30, Top + 8 + (i < left ? i : i - left) * h, w, h);
                ((RectTransform)row.Name.transform).At(76, h / 2 - 24, w - 210 - 76, 28); Look.Say(Look.New("Difficulty", row.Box, 76, h / 2 + 4, w - 210 - 76, 18), Words.Of("난이도 ", "Difficulty ") + string.Join(" · ", a.Difficulty), 13, Look.Soft).Fits(8); return row;
            }).ToList();
        }
        private IEnumerable<string> Keys() => Facts.Adversaries.Where(a => Table.Situation.Owned(a.Id)).Select(a => "adversary." + a.Id).ToList();

        protected override void Renew()
        {
            var s = Table.Situation; double number = C["adversaries.0"] + C["adversaries.1"] + (s.Two ? C["adversaries.2"] : 0), level = Enumerable.Range(0, 7).Sum(i => C["level." + i]), sum = Keys().Sum(k => C[k]); bool some = number > C["adversaries.0"];
            for (int i = 0; i < 3; i++) numbers[i].Show(C, number, true, i < 2 || s.Two); foreach (var l in levels) l.Show(C, level, some); foreach (var r in rows) { bool there = s.Owned(r.Key.Substring("adversary.".Length)); r.Box.Set(there); if (there) r.Show(C, sum, some); }
        }
    }

    internal sealed class Scenarios : Page
    {
        private readonly Between one; private readonly List<Row> rows; private const float Top = 112;

        public Scenarios(Window window) : base(window, "Scenarios")
        {
            one = new Between(this, "scenarios", 2, 0, 560, Words.Of("시나리오 없음", "No Scenario"), Words.Of("시나리오 있음", "A Scenario")); Look.Line(Box, 0, 76, W, 1); Title(4, 80, 200, Words.Of("시나리오", "Scenarios"));
            Look.Chip(Box, "None", W - 82, 83, 82, 27, Words.Of("모두 끄기", "All off"), 14.5f, () => { foreach (var k in Keys()) if (C[k] > 0) Turn(k); }); Look.Chip(Box, "Same", W - 170, 83, 82, 27, Words.Of("모두 같게", "All the same"), 14.5f, () => Same(Keys(), 50));
            int left = (Facts.Scenarios.Count + 1) / 2; float w = (W - 30) / 2, h = Mathf.Min(76, (H - Top - 6) / Mathf.Max(1, left));
            rows = Facts.Scenarios.Select((x, i) =>
            {
                var row = new Row(this, Box, "scenario." + x.Id, x.Title, x.Id, "FlowerToggleChecked", w, h, 62, 74, w - 186, w - 196, 18, Keys); row.Box.At(i < left ? 0 : w + 30, Top + 4 + (i < left ? i : i - left) * h, w, h); ((RectTransform)row.Name.transform).At(74, h / 2 - 24, w - 196 - 74, 28);
                string more = Words.Of("난이도 ", "Difficulty ") + (x.Difficulty > 0 ? "+" : "") + x.Difficulty; if (!x.Thematic) more += Words.Of(" · 균형 지도만", " · Balanced map only"); if (!x.Archipelago) more += Words.Of(" · 군도 없음", " · No archipelago"); Look.Say(Look.New("Difficulty", row.Box, 74, h / 2 + 4, w - 196 - 74, 18), more, 13, Look.Soft).Fits(8); return row;
            }).ToList();
        }
        private IEnumerable<string> Keys() => Facts.Scenarios.Where(x => Table.Situation.Owned(x.Id)).Select(x => "scenario." + x.Id).ToList();

        protected override void Renew()
        {
            var s = Table.Situation; double sum = Keys().Sum(k => C[k]); bool some = C["scenarios"] > 0; one.Show(C, true); foreach (var r in rows) { bool there = s.Owned(r.Key.Substring("scenario.".Length)); r.Box.Set(there); if (there) r.Show(C, sum, some); }
        }
    }
}
