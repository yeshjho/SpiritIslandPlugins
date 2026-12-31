using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Controller;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpiritIslandReplay
{
    /// <summary>
    /// The buttons of a replay, at the middle of the lower edge above the game's bar. The game fills the whole window, so there is no place
    /// that is free in every game: the panel is dragged away as the game's growth panel is, or folded, and stays so for the next replay.
    /// </summary>
    internal sealed class Panel
    {
        private const float Bar = 82f;                     // height of the game's bar
        private const float Rim = 11f, Gap = 5f;
        private static readonly Vector2 Open = new Vector2(520f, 90f), Folded = new Vector2(96f, 54f);
        private static Vector2 place = new Vector2(0f, Bar + 8f);
        private static bool folded;

        private readonly Player player;
        private readonly Dictionary<TextMeshProUGUI, string> shown = new Dictionary<TextMeshProUGUI, string>();
        private readonly List<Button> turns = new List<Button>();
        private RectTransform box; private Draggable drag; private Vector2 playAt;
        private TextMeshProUGUI state;
        private Button speed, tell, fold, previousTurn, previousPhase, previous, play, next, nextPhase, nextTurn;

        private Panel(Player player) { this.player = player; }

        public static Panel Create(RectTransform canvas, Player player)
        {
            var p = new Panel(player);
            p.Build(canvas);
            return p;
        }

        private void Build(RectTransform canvas)
        {
            box = Ui.Box(canvas, "Replay Panel", new Vector2(0.5f, 0f), place, Open);
            Ui.Paint(box, "ParchmentBoxSquare", Color.white, sliced: true);
            drag = box.gameObject.AddComponent<Draggable>();
            drag.Place = place; drag.Moved = to => place = to;

            // above: the turns, what is going on, the speed, whether the log is there, a report
            Vector2 upperLeft = new Vector2(0f, 1f), upperRight = Vector2.one;
            const float high = 22f;
            int count = Mathf.Max(1, player.Tape.LastTurn + 1);
            float x = Rim + 3f, wide = Mathf.Min(high, 190f / count);
            float word = Words.Korean ? 16f : 32f;
            Ui.Label(Ui.Box(box, "Turn", upperLeft, new Vector2(x, -Rim), new Vector2(word, high)), Words.Of("턴", "Turn"), 14f);
            x += word + 4f;
            for (int i = 0; i < count; i++)
            {
                int turn = i;
                var b = Ui.Button(Ui.Box(box, "Turn " + (i + 1), upperLeft, new Vector2(x, -Rim), new Vector2(wide - 2f, high)), (i + 1).ToString(), wide < 18f ? 10f : 13f, () => player.ToTurn(player.Tape.Turns.FindIndex(t => t.Turn == turn)));
                turns.Add(b);
                x += wide;
            }
            fold = Ui.Button(Ui.Box(box, "Fold", upperRight, new Vector2(-Rim, -Rim), new Vector2(high, high)), 12f, () => Fold(!folded, true));
            float right = Rim + high + Gap;
            if (Reports.On)
            {
                var report = Ui.Button(Ui.Box(box, "Report", upperRight, new Vector2(-right, -Rim), new Vector2(high, high)), 17f, Reports.Open);
                Ui.Sign(report, Ui.Bug);
                right += high + Gap;
            }
            tell = Ui.Button(Ui.Box(box, "Tell", upperRight, new Vector2(-right, -Rim), new Vector2(high, high)), 15f, () => Story.On = !Story.On);
            Ui.Sign(tell, Ui.Talk);
            right += high + Gap;
            speed = Ui.Button(Ui.Box(box, "Speed", upperRight, new Vector2(-right, -Rim), new Vector2(84f, high)), "", 12f, () => Playback.Speed++);
            right += 84f + 8f;
            // the names of the phases are the game's own texts: the Korean patch translates them as everywhere else
            state = Ui.Label(Ui.Box(box, "Phase", upperRight, new Vector2(-right, -Rim), new Vector2(Open.x - right - x - 8f, high)), "", 14f, TextAlignmentOptions.Right);
            state.enableWordWrapping = false; state.enableAutoSizing = true; state.fontSizeMax = state.fontSize; state.fontSizeMin = 8f;

            // below: the way to other places, the farther the longer
            x = Rim;
            RectTransform Next(string name, float width)
            {
                var b = Ui.Box(box, name, Vector2.zero, new Vector2(x, Rim), new Vector2(width, 36f));
                x += width + Gap;
                return b;
            }
            Button Add(string name, string korean, float width, UnityAction click) => Ui.Button(Next(name, width), Words.Of(korean, name.Replace(' ', '\n')), 15f, click);
            previousTurn = Add("Previous Turn", "이전 턴", 60f, player.PreviousTurn);
            previousPhase = Add("Previous Phase", "이전 페이즈", 80f, player.PreviousPhase);
            previous = Add("Previous Action", "이전 액션", 72f, player.PreviousAction);
            play = Ui.Button(Next("Play", 44f), 21f, () => player.Paused = !player.Paused);
            next = Add("Next Action", "다음 액션", 72f, player.NextAction);
            nextPhase = Add("Next Phase", "다음 페이즈", 80f, player.NextPhase);
            nextTurn = Add("Next Turn", "다음 턴", 60f, player.NextTurn);
            // two lines: the names of the phases, and all of them in English
            foreach (var b in Words.Korean ? new[] { previousPhase, nextPhase } : new[] { previousTurn, previousPhase, previous, next, nextPhase, nextTurn })
            {
                var l = b.GetComponentInChildren<TextMeshProUGUI>();
                l.enableAutoSizing = true; l.fontSizeMax = 13f; l.fontSizeMin = 8f; l.lineSpacing = -25f; l.enableWordWrapping = false;
            }
            playAt = ((RectTransform)play.transform).anchoredPosition;
            Fold(folded, false);
        }

        /// <summary>Folded, only the button to play and to pause is left. The lower right corner stays where it is.</summary>
        private void Fold(bool to, bool move)
        {
            folded = to;
            float was = box.sizeDelta.x;
            box.sizeDelta = to ? Folded : Open;
            if (move) drag.Place = place = box.anchoredPosition = box.anchoredPosition + new Vector2((was - box.sizeDelta.x) / 2f, 0f);
            foreach (Transform part in box) if (part != play.transform && part != fold.transform) part.gameObject.SetActive(!to);
            ((RectTransform)play.transform).anchoredPosition = to ? new Vector2(Rim, 9f) : playAt;
            ((RectTransform)fold.transform).anchoredPosition = new Vector2(-Rim, to ? -16f : -Rim);
            Ui.Sign(fold, to ? Ui.Plus : Ui.Minus);
        }

        /// <summary>Every frame.</summary>
        public void Show(GameController gc, bool loading)
        {
            var tape = player.Tape;
            Ui.Sign(play, player.Paused ? Ui.Play : Ui.Pause);
            Ui.Enable(play, !player.AtEnd && !player.Lost);
            if (folded) return;

            for (int i = 0; i < turns.Count; i++)
            {
                Ui.Enable(turns[i], tape.Turns.Any(t => t.Turn == i));
                Ui.Mark(turns[i], player.Turn >= 0 && tape.Turns[player.Turn].Turn == i);
            }
            if (player.Lost) Set(state, Words.Of("여기부터는 재생할 수 없습니다", "Cannot continue from here"));
            else if (player.AtEnd) Set(state, tape.Complete ? Words.Of("게임이 끝났습니다", "The game is over") : Words.Of("여기까지만 재생할 수 있습니다", "The replay ends here"));
            else if (player.Going || loading) Set(state, Words.Of("불러오는 중...", "Loading..."));
            else Set(state, gc?.StateController?.Title ?? "");
            var pace = Playback.Speeds[Playback.Speed]; Set(speed, Words.Of("속도: " + pace.Korean, "Speed: " + pace.English));
            Ui.Mark(tell, Story.On);

            int phase = player.Phase;
            Name(previousPhase, phase < 0 ? Words.Of("이전 페이즈", "Previous Phase") : tape.Phases[Mathf.Max(0, phase - 1)].Phase);
            Name(nextPhase, phase + 1 < tape.Phases.Count ? tape.Phases[phase + 1].Phase : Words.Of("다음 페이즈", "Next Phase"));
            Ui.Enable(previousTurn, player.HasPreviousTurn); Ui.Enable(nextTurn, player.HasNextTurn);
            Ui.Enable(previousPhase, player.HasPreviousPhase); Ui.Enable(nextPhase, player.HasNextPhase);
            Ui.Enable(previous, player.HasPreviousAction); Ui.Enable(next, player.HasNextAction);
        }

        private bool Set(TextMeshProUGUI label, string text)
        {
            // the patch may have put a translation into the label: compare with what was set, not with what is there
            if (shown.TryGetValue(label, out var was) && was == text) return false;
            shown[label] = text; label.text = text;
            return true;
        }
        private void Set(Button button, string text) => Set(button.GetComponentInChildren<TextMeshProUGUI>(true), text);

        /// <summary>The name of a phase in two lines.</summary>
        private void Name(Button button, string text)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (!Set(label, text)) return;
            string named = label.text; int space = named.LastIndexOf(' ');
            if (space > 0) label.text = named.Substring(0, space) + "\n" + named.Substring(space + 1);
        }
    }
}
