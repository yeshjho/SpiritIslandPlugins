// The left side of the window: the four parts, each with a button to draw only it again and a lock, and below them what the lobby has at the moment.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Aside
    {
        private sealed class Tab { public Button Button; public Image Face, Lock; public TextMeshProUGUI Name, Says; public Button Again, Hold; public char What; }
        private sealed class Line { public RectTransform Box; public TextMeshProUGUI Text, Who; public Button Hold; public Image Lock; public string Spirit; }
        private readonly Window window; private readonly Tab[] tabs = new Tab[4]; private readonly List<Line> lines = new List<Line>(); private readonly RectTransform panel; private readonly TextMeshProUGUI difficulty;
        private const float X = 34, Y = 78, W = 256, H = 74, Step = 84;

        public Aside(Window window, Action<int> choose)
        {
            this.window = window; string[] names = { Words.Of("정령", "Spirits"), Words.Of("지도와 배치", "Map and Layout"), Words.Of("적대국", "Adversaries"), Words.Of("시나리오", "Scenario") }, pictures = { "RiverSurgesInSunlight", "A", "TheKingdomOfSweden", "Blitz" };
            for (int i = 0; i < 4; i++)
            {
                int which = i; var tab = tabs[i] = new Tab { What = Locks.All[i] }; var box = Look.New("Tab " + tab.What, window.Sheet, X, Y + i * Step, W, H);
                // the picture of the button is larger than what one sees of it: its flower and its shadow are around it
                float w = W * 512 / 448, h = H * 173 / 110; tab.Face = Look.Paint(Look.New("Face", box, -w * 32 / 512, -h * 33 / 173, w, h), "MenuButtonRegular"); var hit = Look.Paint(box, null, Color.clear, true); tab.Button = Look.Press(box, tab.Face, () => choose(which)); tab.Face.raycastTarget = false; hit.raycastTarget = true;
                Look.Icon(Look.New("Round", box, 12, 13, 48, 48), "ButtonAdversaryBlank"); if (i < 2) Look.Icon(i == 0 ? Look.New("Picture", box, 14, 15, 44, 44) : Look.New("Picture", box, 16, 18, 40, 38), pictures[i]); else Disc.Make(Look.New("Picture", box, 17, 18, 38, 38), pictures[i]);
                tab.Name = Look.Say(Look.New("Name", box, 68, 9, 122, 30), names[i], 21, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles).Fits(14); tab.Says = Look.Say(Look.New("Says", box, 68, 40, 178, 30), "", 14, Look.Soft, TextAlignmentOptions.TopLeft).Fits(9); tab.Says.enableWordWrapping = true;
                var again = Look.New("Again", box, 190, 11, 28, 28); tab.Again = Look.Press(again, Look.Icon(Look.New("Flip", again).Fill(3, 3), "Flip", Look.Brown), () => window.Table.Roll(tab.What)); Hit(again);
                var hold = Look.New("Hold", box, 219, 11, 28, 28); tab.Lock = Look.Icon(Look.New("Lock", hold).Fill(4, 4), Signs.Unlocked, Look.Soft); tab.Hold = Look.Press(hold, tab.Lock, () => window.Table.Lock(tab.What)); Hit(hold);
            }
            panel = Look.New("Lobby", window.Sheet, X, Y + 4 * Step + 8, W, 222); Look.Paint(Look.New("Note", panel, -12, -12, W + 26, 248), "ParchmentTextBox");        // a leaf of its own, over the crack that the parchment has there
            Look.Say(Look.New("Title", panel, 8, 2, 150, 26), Words.Of("지금 로비", "The lobby now"), 17, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles); difficulty = Look.Say(Look.New("Difficulty", panel, 130, 2, W - 138, 26), "", 16, Look.Red, TextAlignmentOptions.Right, Look.OfTitles); Look.Line(panel, 8, 29, W - 16, 1);
            Look.Chip(panel, "Large", Words.Korean ? 86 : 112, 5, Words.Korean ? 64 : 46, 21, Words.Of("크게 보기", "Enlarge"), 12.5f, window.Large);
        }
        /// <summary>A little of what is around a small sign can be pressed as well.</summary>
        private static void Hit(RectTransform box) => Look.Paint(box, null, Color.clear, true);

        public void Show(int chosen)
        {
            var table = window.Table; var c = table.Chances; var s = table.Situation; var locks = table.Locks;
            for (int i = 0; i < 4; i++)
            {
                var tab = tabs[i]; bool locked = locks[tab.What], can = i == 0 || !s.Wave; tab.Face.sprite = Look.Picture(i == chosen ? "MenuButtonHighlighted" : "MenuButtonRegular"); tab.Button.interactable = can; tab.Name.Set(can ? Look.Ink : Look.Pale);
                tab.Lock.sprite = locked ? Signs.Locked : Signs.Unlocked; tab.Lock.Set(locked ? Look.Red : Look.Soft); tab.Hold.interactable = table.Sets && can; tab.Again.interactable = table.Rolls1(tab.What);
                tab.Says.Set(!can || locked ? Words.Of("지금 것 그대로", "As it is now") : i == 0 ? Spirits(c, s) : i == 1 ? Map(c, s) : i == 2 ? Foes(c, s) : Stories(c, s)); tab.Says.Set(locked ? Look.Red : Look.Soft);
            }
            Lobby(table);
        }

        private static string P(double of100) => Percent.Text(of100 / 100);
        /// <summary>No new line begins within it.</summary>
        private static string Whole(string text) => "<nobr>" + text + "</nobr>";
        private static string Spirits(Chances c, Situation s)
        {
            int kinds = Facts.Spirits.Count(x => c["spirit." + x.Id] > 0 && x.Aspects.Any(a => s.Can(x, a))); var some = Enumerable.Range(1, s.Most).Where(n => c["spirits." + n] > 0).ToList(); int now = s.Stay;
            string how = s.Wave || c.Is("spirits.keep") && now > 0 ? Words.Of($"지금 수 그대로 ({now})", $"As many as now ({now})") : some.Count == 0 ? "-" : some.Count == 1 ? Words.Of(some[0] + "명", some[0].ToString()) : Words.Of($"{some[0]}~{some[some.Count - 1]}명", $"{some[0]}-{some[some.Count - 1]}");
            return Words.Of($"{how} · {kinds}종", $"{how} · {kinds} spirits");
        }
        private static string Map(Chances c, Situation s)
        {
            double other = c["map"]; string text = other <= 0 ? Words.Of("균형 지도", "Balanced Map") : other >= 100 ? Words.Of("테마 지도", "Thematic Map") : Words.Of($"{Whole("균형 " + P(100 - other))} · {Whole("테마 " + P(other))}", $"{Whole("Balanced " + P(100 - other))} · {Whole("Thematic " + P(other))}");
            var more = new List<string>(); if (s.Extra && c["extra"] > 0) more.Add(Whole(Words.Of("추가 보드 ", "Extra board ") + P(c["extra"]))); if (s.Islands && c["islands"] > 0 && other < 100) more.Add(Whole(Words.Of("군도 ", "Archipelago ") + P(c["islands"])));
            return more.Count == 0 ? text : text + "\n" + string.Join(" · ", more);
        }
        private static string Foes(Chances c, Situation s)
        {
            double[] n = { c["adversaries.0"], c["adversaries.1"], s.Two ? c["adversaries.2"] : 0 }; double all = n.Sum(); if (all <= 0) return "-"; return string.Join(" · ", Enumerable.Range(0, 3).Where(i => n[i] > 0).Select(i => Words.Of($"{i}개 {Percent.Text(n[i] / all)}", $"{i}: {Percent.Text(n[i] / all)}")));
        }
        private static string Stories(Chances c, Situation s) { double one = c["scenarios"]; return one <= 0 ? Words.Of("없음", "None") : one >= 100 ? Words.Of("있음", "Always") : Words.Of($"없음 {P(100 - one)} · 있음 {P(one)}", $"None {P(100 - one)} · One {P(one)}"); }

        private void Lobby(Table table)
        {
            var s = table.Situation; var now = s.Now; int at = 0; difficulty.Set(Words.Of("난이도 ", "Difficulty ") + now.Difficulty); float step = Mathf.Min(22, 186f / Mathf.Max(1, now.Seats.Count + 1 + (now.Adversary != null ? 1 : 0) + (now.Second != null ? 1 : 0) + (now.Scenario != null ? 1 : 0)));
            void Say(string text, Color color, string spirit = null, string who = null)
            {
                if (at == lines.Count)
                {
                    var made = new Line { Box = Look.New("Line", panel) }; made.Text = Look.Say(Look.New("Text", made.Box), "", 15, Look.Ink).Fits(9); made.Who = Look.Say(Look.New("Who", made.Box), "", 12, Look.Soft, TextAlignmentOptions.Right).Fits(8);
                    var hold = Look.New("Hold", made.Box); hold.At(W - 30, 0, 22, 22); made.Lock = Look.Icon(Look.New("Lock", hold).Fill(3, 3), Signs.Unlocked, Look.Soft); made.Hold = Look.Press(hold, made.Lock, () => table.Lock(made.Spirit)); Hit(hold); lines.Add(made);
                }
                var line = lines[at]; line.Box.Set(true); line.Box.At(0, 32 + at * step, W, step); bool one = spirit != null; line.Spirit = spirit; line.Hold.Set(one); bool named = !string.IsNullOrEmpty(who); line.Who.Set(named); float width = W - 16 - (one ? 24 : 0), name = named ? 64 : 0;
                ((RectTransform)line.Text.transform).At(8, 0, width - name - (named ? 4 : 0), step); ((RectTransform)line.Who.transform).At(8 + width - name, 0, name, step); line.Text.Set(text); line.Text.Set(color); line.Who.Set(who ?? "");
                if (one) { bool locked = table.Locks.Spirits || table.Locks.One.Contains(spirit); line.Lock.sprite = locked ? Signs.Locked : Signs.Unlocked; line.Lock.Set(locked ? Look.Red : Look.Soft); line.Hold.interactable = table.Sets && !table.Locks.Spirits; } at++;
            }
            string Level(int level) => level == 0 ? Words.Of("기본 레벨", "Base Level") : Words.Of("레벨 ", "Level ") + level;
            foreach (var x in now.Seats) { var a = Facts.Aspect(x.Spirit, x.Aspect); Say(Words.Shown(Facts.Spirit(x.Spirit)?.Title ?? x.Spirit) + (x.Aspect == "" || a == null ? "" : " (" + Words.Shown(a.Title) + ")"), Look.Ink, x.Spirit, s.Room ? s.People.Find(p => p.Actor == x.Player)?.Name ?? "" : null); }
            if (now.Boards.Count > 0) Say((now.Islands ? Words.Of("군도 ", "Archipelago ") : now.Thematic ? Words.Of("테마 지도 ", "Thematic Map ") : Words.Of("균형 지도 ", "Balanced Map ")) + string.Join(", ", now.Boards.Select(b => Facts.Board(b)?.Shown ?? b)), Look.Soft);
            if (now.Adversary != null) Say(Words.Shown(Facts.Adversary(now.Adversary)?.Title ?? now.Adversary) + " " + Level(now.Level), Look.Soft); if (now.Second != null) Say(Words.Shown(Facts.Adversary(now.Second)?.Title ?? now.Second) + " " + Level(now.SecondLevel), Look.Soft);
            if (now.Scenario != null) Say(Facts.Scenario(now.Scenario) is Scenario story ? Words.Shown(story.Title) : Words.Of("두 번째 웨이브", "Second Wave"), Look.Soft);
            for (int i = at; i < lines.Count; i++) lines[i].Box.Set(false);
        }
    }
}
