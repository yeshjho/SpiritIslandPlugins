// The bar at the bottom: which difficulties are wanted, how likely each of them is, and the dice.
using System;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Below
    {
        private const float X = 262, W = 584, Top = 20, Floor = 58;                                   // of the bars
        private static readonly Color idle = new Color(.957f, .902f, .784f, .5f), wanted = new Color(.984f, .42f, .16f);
        private readonly Window window; private readonly Flower fit; private readonly Chip from, to; private readonly TextMeshProUGUI first, last, says; private readonly RectTransform chart, paper, line, low, high; private readonly Image lowFace, highFace, lineFace; private Image[] bars = new Image[0]; private TextMeshProUGUI[] numbers = new TextMeshProUGUI[0];
        private readonly Button undo, roll; private readonly CanvasGroup undoes, rolls; private readonly Die die; private int count; private Table Table => window.Table;
        private float Unit => W / count;

        public Below(Window window)
        {
            this.window = window; var bar = window.Bar; fit = new Flower(bar, "Fit", 22, 16, 212, 32, Words.Of("난이도 맞추기", "Only these difficulties"), 19, Look.Cream, () => { if (Table.Sets) Table.Chances.Set("fit", !Table.Chances.Is("fit")); });
            from = Look.Chip(bar, "From", 28, 52, 44, 28, "", 17, () => Ask(from, "from")); first = Look.Say(Look.New("First", bar, 78, 52, 44, 28), Words.Of("부터", "to"), 16, Look.Cream); to = Look.Chip(bar, "To", 122, 52, 44, 28, "", 17, () => Ask(to, "to")); last = Look.Say(Look.New("Last", bar, 172, 52, 50, 28), Words.Of("까지", ""), 16, Look.Cream); from.Button.Tells(); to.Button.Tells();
            if (!Words.Korean) { ((RectTransform)first.transform).At(72, 52, 30, 28); first.alignment = TextAlignmentOptions.Center; to.Box.At(102, 52, 44, 28); }

            Look.Paint(Look.New("Box", bar, X - 12, 13, W + 24, 74), "BrownBox", new Color(1, 1, 1, .9f)); chart = Look.New("Chart", bar, X - 12, 13, W + 24, 74); var range = chart.gameObject.AddComponent<Range>(); Look.Paint(chart, null, Color.clear, true); range.Moved = Move; range.Put = Put; range.Ended = () => holds = 0;
            Look.Say(Look.New("Title", bar, X + W - 200, 18, 194, 18), Words.Of("난이도별 확률", "Chance of each difficulty"), 12.5f, new Color(.957f, .902f, .784f, .7f), TextAlignmentOptions.Right).Fits(9);
            line = Look.New("Line", bar); lineFace = Look.Paint(line, null, wanted); low = Look.New("Low", bar); lowFace = Look.Icon(low, "FlowerToggleChecked"); high = Look.New("High", bar); highFace = Look.Icon(high, "FlowerToggleChecked");
            paper = Look.New("Says", bar, X - 12, -34, W + 24, 30); Look.Paint(paper, "ParchmentBoxBrownOutline"); says = Look.Say(Look.New("Text", paper).Fill(10, 2), "", 16, Look.Red, TextAlignmentOptions.Center).Fits(10);

            var back = Look.New("Undo", bar, 872, 14, 118, 72); var arrow = Look.Icon(Look.New("Arrow", back, 38, 2, 42, 42), "UndoButton"); undo = Look.Press(back, arrow, () => Table.Undo(), PointerSFX.PointerDownEffect.ClickBack); Look.Paint(back, null, Color.clear, true); undoes = back.gameObject.AddComponent<CanvasGroup>(); Look.Say(Look.New("Text", back, 0, 46, 118, 24), Words.Of("되돌리기", "Undo"), 16, Look.Cream, TextAlignmentOptions.Center, Look.OfTitles);
            var go = Look.New("Roll", bar, 1004, 11, 254, 74); float w = 254 * 512f / 448, h = 74 * 173f / 110; var face = Look.Paint(Look.New("Face", go, -w * 32 / 512, -h * 33 / 173, w, h), "MenuButtonRegular"); Look.Paint(go, null, Color.clear, true); roll = Look.Press(go, face, () => { if (!Table.Roll()) return; die.Roll(); EffectsHelper.PlayEffect("Shuffle"); }); face.raycastTarget = false; rolls = go.gameObject.AddComponent<CanvasGroup>();
            die = new Die(Look.New("Die", go).Around(56, 37, 52, 52), 5); Look.Say(Look.New("Text", go, 92, 6, 146, 62), Words.Of("굴리기", "Roll"), 32, Look.Ink, TextAlignmentOptions.Center, Look.OfTitles);
        }

        private void Ask(Chip box, string key) => window.Typing.Ask(box.Box, ((int)Table.Chances[key]).ToString(), 2, true, text => { if (Percent.Read(text, out double v)) Set(key, (int)v); });
        /// <summary>The other end goes along when it would be passed.</summary>
        private void Set(string key, int value)
        {
            if (!Table.Sets) return; var c = Table.Chances; value = Mathf.Clamp(value, 0, Draw.Top); c[key] = value; if (c["from"] > c["to"]) c[key == "from" ? "to" : "from"] = value; c.Set("fit", true);
        }

        // ---- the two ends are taken hold of, or a bar is pressed: then the end that is nearer comes there

        private int holds; private float off;
        private void Put(float x)
        {
            if (!Table.Sets) return; window.Typing.Close(true); x -= 12; var c = Table.Chances; float a = (float)c["from"] * Unit, b = ((float)c["to"] + 1) * Unit; bool right = Mathf.Abs(x - b) < Mathf.Abs(x - a) || x > b; holds = right ? 2 : 1; float end = right ? b : a;
            if (Mathf.Abs(x - end) <= 13) { off = x - end; c.Set("fit", true); return; } int at = Mathf.FloorToInt(x / Unit); off = x - (right ? at + 1 : at) * Unit; Set(right ? "to" : "from", Mathf.Clamp(at, 0, count - 1));
        }
        private void Move(float x)
        {
            if (holds == 0 || !Table.Sets) return; var c = Table.Chances; int at = Mathf.RoundToInt((x - 12 - off) / Unit); if (holds == 1) Set("from", Mathf.Clamp(at, 0, (int)c["to"])); else Set("to", Mathf.Clamp(at - 1, (int)c["from"], count - 1));
        }

        public void Tick() => die.Tick();

        public void Show()
        {
            var c = Table.Chances; var draw = Table.Draw; bool on = c.Is("fit") && !Table.Situation.Wave; int a = (int)c["from"], b = (int)c["to"]; fit.Show(on); from.Label.Set(a.ToString()); to.Label.Set(b.ToString()); var words = on ? Look.Cream : new Color(.957f, .902f, .784f, .55f); first.Set(words); last.Set(words);
            fit.Button.interactable = from.Button.interactable = to.Button.interactable = Table.Sets && !Table.Situation.Wave; from.Label.Set(on ? Look.Ink : Look.Pale); to.Label.Set(on ? Look.Ink : Look.Pale);
            int most = 26; for (int i = most + 1; i <= Draw.Top; i++) if (draw.Each[i] > 0 || i <= b && on) most = i; Count(most + 1); double top = draw.Each.Max();
            for (int i = 0; i < count; i++)
            {
                float tall = top > 0 ? (float)(draw.Each[i] / top) * (Floor - Top) : 0; if (draw.Each[i] > 0) tall = Mathf.Max(1.5f, tall); bool wants = on && i >= a && i <= b; ((RectTransform)bars[i].transform).At(X + i * Unit + 1.5f, Floor - tall, Unit - 3, tall); bars[i].Set(wants ? wanted : idle); numbers[i].Set(wants ? Look.Cream : new Color(.957f, .902f, .784f, .6f));
            }
            line.At(X + a * Unit, Floor + 3, (b + 1 - a) * Unit, 4); lineFace.Set(on ? wanted : new Color(.957f, .902f, .784f, .25f)); low.Around(X + a * Unit, Floor + 5, 22, 22); high.Around(X + (b + 1) * Unit, Floor + 5, 22, 22); var faded = on ? Color.white : new Color(.8f, .74f, .66f, .6f); lowFace.Set(faded); highFace.Set(faded);
            paper.gameObject.SetActive(!draw.Works); says.Set(draw.Missing ?? ""); undo.interactable = Table.Undoes; undoes.alpha = Table.Undoes ? 1 : .45f; roll.interactable = Table.Rolls; rolls.alpha = Table.Rolls ? 1 : .55f;
        }
        private void Count(int now)
        {
            if (count == now) return; count = now; foreach (var b in bars) UnityEngine.Object.Destroy(b.gameObject); foreach (var n in numbers) UnityEngine.Object.Destroy(n.gameObject); bars = new Image[count]; numbers = new TextMeshProUGUI[count]; int at = line.GetSiblingIndex();
            for (int i = 0; i < count; i++) { var box = Look.New("Bar " + i, window.Bar); box.SetSiblingIndex(at++); bars[i] = Look.Paint(box, null, idle); var text = Look.New("Number " + i, window.Bar, X + i * Unit, Floor + 13, Unit, 14); text.SetSiblingIndex(at++); numbers[i] = Look.Say(text, i.ToString(), 11.5f, Look.Cream, TextAlignmentOptions.Center); }
        }
    }

    /// <summary>Tells where the mouse is pressed on it and where it is dragged to, from the left.</summary>
    internal sealed class Range : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        public Action<float> Put, Moved; public Action Ended;
        private bool At(PointerEventData e, out float x) { var box = (RectTransform)transform; bool there = RectTransformUtility.ScreenPointToLocalPointInRectangle(box, e.position, e.pressEventCamera, out var at); x = at.x - box.rect.xMin; return there; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && At(e, out float x)) Put(x); }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && At(e, out float x)) Moved(x); }
        public void OnPointerUp(PointerEventData e) => Ended();
    }
}
