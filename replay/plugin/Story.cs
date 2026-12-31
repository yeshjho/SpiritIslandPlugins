using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandReplay
{
    /// <summary>
    /// What happens, in the words of the game's own log ('The story so far') and in its look, but like a chat: a new line comes in below and
    /// pushes the others up, and the higher a line is the more it fades. It lies at the right side between the spirits, where the game shows
    /// the least, and is dragged away like the panel.
    /// </summary>
    internal sealed class Story
    {
        private const int Most = 8;                                      // lines
        private const float Letters = 13f, Gap = 2f, Side = 9f, Edge = 5f, Step = 12f;
        private static readonly Vector2 Size = new Vector2(304f, 200f);
        private static Vector2 place = new Vector2(-62f, 360f);
        /// <summary>Whether it is on the screen, for the next replay too.</summary>
        public static bool On = true;

        /// <summary>What a line says. Two games that were opened at different places have the same lines as far as the same happened.</summary>
        private struct Text { public JournalEntry Of; public int Number; public string Words; public int Depth; }
        private sealed class Line { public int Number; public string Words; public RectTransform Box; public CanvasGroup Fade; public float Height, At; }

        private const int Note = -1;

        private RectTransform box;
        private readonly List<Line> lines = new List<Line>();            // the oldest first
        private GameController game; private int read;                   // so many entries of its log are on the screen

        /// <summary>note: comes before everything that happens, and goes up with it.</summary>
        public static Story Create(RectTransform canvas, string note)
        {
            var s = new Story { box = Ui.Box(canvas, "Replay Story", Vector2.right, place, Size) };
            var drag = s.box.gameObject.AddComponent<Draggable>();
            drag.Place = place; drag.Moved = to => place = to;
            if (note != null) s.lines.Add(s.Write(new Text { Number = Note, Words = note }));
            return s;
        }

        /// <summary>Every frame. While another place is being opened, what was there stays.</summary>
        public void Show(GameController gc, bool loading)
        {
            if (box.gameObject.activeSelf != On) box.gameObject.SetActive(On);
            if (!On) { game = null; return; }
            if (gc != null && !loading && (gc != game || gc.Journal.JournalEntries.Count() != read)) Read(gc);
            float y = 0f, soon = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var l = lines[i];
                l.At = Mathf.Abs(y - l.At) < 0.3f ? y : Mathf.Lerp(l.At, y, soon);
                l.Box.anchoredPosition = new Vector2(l.Box.anchoredPosition.x, l.At);
                l.Fade.alpha = l.At < 0f ? Mathf.Clamp01(1f + l.At / l.Height) : Mathf.Clamp01(1f - l.At / Size.y);
                l.Fade.blocksRaycasts = l.Fade.alpha > 0.3f;
                y += l.Height + Gap;
            }
        }

        public void Clear() => Object.Destroy(box.gameObject);

        private void Read(GameController gc)
        {
            bool elsewhere = gc != game;
            game = gc; read = gc.Journal.JournalEntries.Count();
            var now = Last(gc);
            int first = now.Count == 0 ? int.MaxValue : now[0].Number;
            foreach (var l in lines.Where(l => l.Number == Note ? l.At > Size.y : l.Number < first || !now.Any(t => t.Number == l.Number && t.Words == l.Words)).ToList())
            {
                Object.Destroy(l.Box.gameObject);
                lines.Remove(l);
            }
            int last = lines.Count == 0 ? -1 : lines[lines.Count - 1].Number; float below = 0f;
            for (int i = now.Count - 1; i >= 0; i--)
            {
                var t = now[i]; int number = t.Number;
                if (lines.Any(l => l.Number == number)) continue;
                var line = Write(t);
                lines.Insert(lines.TakeWhile(l => l.Number < number).Count(), line);
                below += line.Height + Gap;
                line.At = -below;
                if (elsewhere || number < last) line.At = lines.SkipWhile(l => l != line).Skip(1).Sum(l => l.Height + Gap);      // it was there before
            }
            if (elsewhere) for (int i = lines.Count - 1; i >= 0; i--) lines[i].At = i == lines.Count - 1 ? 0f : lines[i + 1].At + lines[i + 1].Height + Gap;
        }

        /// <summary>The last lines of the log, of this turn and the one before. Depth: a line that belongs to the power above it.</summary>
        private static List<Text> Last(GameController gc)
        {
            var all = new List<Text>();
            for (int turn = gc.TurnIndex; turn >= 0 && turn > gc.TurnIndex - 2 && all.Count < Most; turn--)
            {
                var some = new List<Text>(); int depth = 0;
                foreach (var t in gc.Journal.GetDisplayText(false, turn))
                {
                    if (!string.IsNullOrEmpty(t.Item2))
                    {
                        some.Add(new Text { Of = t.Item1, Number = gc.Journal.GetJournalIndexOfEntry(t.Item1) ?? 0, Words = t.Item2, Depth = depth });
                        if (t.Item1.IsStartContext) depth++;
                    }
                    if (t.Item1.IsFinishContext && depth > 0) depth--;
                }
                all.InsertRange(0, some.Skip(some.Count - (Most - all.Count)));
            }
            return all;
        }

        /// <summary>As the game's log shows it (JournalEntryView): a phase in its colour, a power in that of its speed.</summary>
        private Line Write(Text text)
        {
            bool phase = text.Of is ChangeStateJournalEntry;
            float left = Mathf.Min(text.Depth, 2) * Step;
            var strip = Ui.Box(box, "Line", Vector2.zero, new Vector2(left, 0f), new Vector2(Size.x - left, 10f));
            Ui.Paint(strip, "ParchmentBoxJournal", text.Number == Note ? new Color(1f, 0.86f, 0.5f) : ColorOf(text.Of), sliced: true);
            var inner = Ui.Fill(strip, "Text"); inner.offsetMin = new Vector2(Side, Edge); inner.offsetMax = new Vector2(-Side, -Edge);
            var label = Ui.Label(inner, "", Letters, phase ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
            if (phase) label.color = Color.white;
            label.lineSpacing = -20f; label.enableWordWrapping = true;
            label.text = TextHelper.ReplaceTemplates(text.Words);                    // with the game's pictures. The Korean patch translates it here
            float height = Mathf.Ceil(label.GetPreferredValues(Size.x - left - 2f * Side, Mathf.Infinity).y) + 2f * Edge;
            strip.sizeDelta = new Vector2(strip.sizeDelta.x, height);
            return new Line { Number = text.Number, Words = text.Words, Box = strip, Fade = strip.gameObject.AddComponent<CanvasGroup>(), Height = height };
        }

        private static Color ColorOf(JournalEntry entry)
        {
            if (entry is ChangeStateJournalEntry state && GameConstants.PhaseJournalColors.TryGetValue(state.ToState.PhaseType, out var c)) return c;
            bool? fast = entry is StartPowerJournalEntry power ? power.PowerUsed.Speed : entry is StartSpecialRuleJournalEntry rule ? rule.SpeedUsed : null;
            return fast == null ? Color.white : Color.Lerp(Color.white, fast == true ? GameConstants.FastColor : GameConstants.SlowColor, 0.5f);
        }
    }
}
