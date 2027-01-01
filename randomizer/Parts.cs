// What is set in the window: a bar with a flower to take hold of, a flower for yes and no, a number that can be typed, and a list that comes up to choose from.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    /// <summary>A bar like those in the game's options, lying or upright. Its value goes from 0 to 100; at 0 the flower is pale.</summary>
    internal sealed class Bar
    {
        public readonly Slider Slider; private readonly RectTransform box; private readonly Image fill, flower; private static readonly Color pale = new Color(.72f, .66f, .58f, .85f);

        /// <summary>thick: of the bar. flower: its name. changed: only when the player has done it. step: the mouse goes in steps of so many, so that two bars can be made the same by hand.</summary>
        public Bar(Transform parent, string name, float x, float y, float w, float h, float thick, float size, string flower, Action<double> changed, float step = 5)
        {
            bool up = h > w; box = Look.New(name, parent, x, y, w, h); Look.Paint(box, null, Color.clear, true); var band = Look.New("Bar", box); Across(band, up, thick); Look.Paint(band, "ParchmentBoxBrownOutline").pixelsPerUnitMultiplier = 2;
            var area = Look.New("Fill Area", band).Fill(1.5f, 1.5f); var full = Look.New("Fill", area).Fill(); fill = Look.Paint(full, "ParchmentBox", Look.Bright); fill.pixelsPerUnitMultiplier = 8;             // the rims are as wide as for the larger boxes of the game otherwise
            var way = Look.New("Way", box); Across(way, up, 0); var hand = Look.New("Flower", way); hand.sizeDelta = new Vector2(size, size); this.flower = Look.Icon(hand, flower); this.flower.raycastTarget = true;
            Slider = box.gameObject.AddComponent<Slider>(); Slider.transition = Selectable.Transition.None; Slider.navigation = Look.None; Slider.targetGraphic = this.flower; Slider.direction = up ? Slider.Direction.BottomToTop : Slider.Direction.LeftToRight; Slider.minValue = 0; Slider.maxValue = 100;
            Slider.fillRect = full; Slider.handleRect = hand; Slider.onValueChanged.AddListener(v => { v = step * Mathf.Round(v / step); Slider.SetValueWithoutNotify(v); Paint(v, true); changed(v); });
        }
        /// <summary>In the middle of its parent, from one end to the other.</summary>
        private static void Across(RectTransform box, bool up, float thick) { box.anchorMin = up ? new Vector2(.5f, 0) : new Vector2(0, .5f); box.anchorMax = up ? new Vector2(.5f, 1) : new Vector2(1, .5f); box.sizeDelta = up ? new Vector2(thick, 0) : new Vector2(0, thick); box.anchoredPosition = Vector2.zero; }

        public void Wide(float w) { if (box.sizeDelta.x != w) box.sizeDelta = new Vector2(w, box.sizeDelta.y); }
        /// <summary>counts: whether it matters at the moment.</summary>
        public void Show(double value, bool counts = true) { if (Slider.value != (float)value) Slider.SetValueWithoutNotify((float)value); Paint(value, counts); }
        private void Paint(double value, bool counts) { flower.Set(value > 0 && counts ? Color.white : pale); fill.Set(counts ? Look.Bright : new Color(.78f, .5f, .4f)); fill.enabled = value > 0; }
    }

    /// <summary>One of the flowers that the game has for yes and no, with words beside it.</summary>
    internal sealed class Flower
    {
        public readonly Button Button; public readonly TextMeshProUGUI Label; private readonly Image face; private bool? shown;
        public Flower(Transform parent, string name, float x, float y, float w, float h, string text, float size, Color color, Action click)
        {
            var box = Look.New(name, parent, x, y, w, h); var back = Look.Paint(box, null, Color.clear, true); face = Look.Icon(Look.New("Flower", box, 0, 0, h, h), "FlowerToggleUnchecked"); Button = Look.Press(box, face, click).Tells(); face.raycastTarget = false; back.raycastTarget = true;
            Label = Look.Say(Look.New("Text", box, h + 5, 0, w - h - 5, h), text, size, color).Fits(size * .7f);
        }
        public void Show(bool on) { if (shown == on) return; shown = on; Look.Small(face, on ? "FlowerToggleChecked" : "FlowerToggleUnchecked"); }
    }

    /// <summary>A number from 0 to 100. When it is pressed, another one can be typed.</summary>
    internal abstract class Number
    {
        public readonly RectTransform Box; public readonly TextMeshProUGUI Label; private double now = -1; private bool? counts; private readonly Color color;
        protected Number(string name, Window window, Transform parent, float x, float y, float w, float h, float size, TextAlignmentOptions how, Color color, Action<double> typed)
        {
            this.color = color; Box = Look.New(name, parent, x, y, w, h); var back = Look.Paint(Box, null, Color.clear, true); Label = Look.Say(Look.New("Text", Box).Fill(), "", size, color, how);
            var button = Look.Press(Box, Label, () => { string was = now < 0 ? "" : now.ToString("0.#", CultureInfo.InvariantCulture); window.Typing.Ask(Box, was, 5, true, text => { if (text != was && Read(text, out double n)) typed(Math.Max(0, Math.Min(100, n))); }); }); button.Tells(); Label.raycastTarget = false; back.raycastTarget = true;             // who only looks at it changes nothing, though there may be more behind the point than is shown
        }
        protected void Show(double now, string text, bool counts) { if (this.now == now && this.counts == counts) return; this.now = now; this.counts = counts; Label.Set(text); Label.Set(now > 0 && counts ? color : Look.Pale); }
        /// <summary>With one decimal, if there is something to be seen of it.</summary>
        protected static string Short(double number) => number > 0 && number < .05 ? "<0.1" : number.ToString(Math.Abs(number - Math.Round(number)) < .05 ? "0" : "0.0", CultureInfo.InvariantCulture);
        public static bool Read(string text, out double number) => double.TryParse((text ?? "").Trim().TrimEnd('%').Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);
    }

    /// <summary>How likely something is, in percent.</summary>
    internal sealed class Percent : Number
    {
        public Percent(Window window, Transform parent, float x, float y, float w, float h, float size, TextAlignmentOptions how, Action<double> typed) : base("Percent", window, parent, x, y, w, h, size, how, Look.Red, p => typed(p / 100)) { }
        /// <summary>part: of 1.</summary>
        public void Show(double part, bool counts = true) => Show(100 * part, Text(part), counts);
        public static string Text(double part) => Short(100 * part) + "%";
    }

    /// <summary>What a bar stands for: how much the thing weighs against the others. That of the others stays as it is when this one changes.</summary>
    internal sealed class Weight : Number
    {
        /// <summary>Whether they are shown beside the bars. Everybody has that as they like it, also in a room.</summary>
        public static bool Shown { get => Plugin.Weights.Value; set => Plugin.Weights.Value = value; }
        public Weight(Window window, Transform parent, float x, float y, float w, float h, float size, TextAlignmentOptions how, Action<double> typed) : base("Weight", window, parent, x, y, w, h, size, how, Look.Ink, typed) { }
        public void Show(double value, bool counts, bool there = true) { Box.Set(Shown && there); Show(value, Short(value), counts); }
    }

    /// <summary>Unity's field, for Korean as well. A syllable is put together outside of the text, and when the next one has begun it comes into it. Unity counts the new one as if it were in the text already: in the middle of a text the letters get into another order, and where something is chosen the first one is lost.</summary>
    internal sealed class Typed : InputField
    {
        /// <summary>What is chosen, or twice where the next letter goes.</summary>
        public int From => Mathf.Min(m_CaretPosition, m_CaretSelectPosition); public int To => Mathf.Max(m_CaretPosition, m_CaretSelectPosition);
        protected override void Append(char letter)
        {
            if (string.IsNullOrEmpty(Input.compositionString)) { base.Append(letter); return; } string was = m_Text; int a = m_CaretPosition, b = m_CaretSelectPosition, at = From; m_Text = was.Remove(at, To - at); m_CaretPosition = m_CaretSelectPosition = at; int had = m_Text.Length; base.Append(letter);
            if (m_Text.Length > had) m_CaretPosition = m_CaretSelectPosition = at + m_Text.Length - had; else { m_Text = was; m_CaretPosition = a; m_CaretSelectPosition = b; }          // there was no room for it, or it was no number
        }
    }

    /// <summary>The one field that there is to type in. It comes where it is asked for and goes away when it loses the keyboard.</summary>
    internal sealed class Typing
    {
        private readonly RectTransform box; private readonly Typed field; private Action<string> then; private int opened, from, to; private string half = "", had = "";
        public bool Open => then != null;
        /// <summary>It has gone away just now: the key that did it was meant for it. The field hears of Esc before or after everybody else.</summary>
        public bool Just => Time.frameCount <= left + 1; private int left = -9;

        public Typing(RectTransform window)
        {
            box = Look.New("Typing", window); box.gameObject.SetActive(false); var face = Look.Paint(box, "ParchmentBoxBrownOutline", null, true); field = box.gameObject.AddComponent<Typed>(); var words = Look.New("Text", box).Fill(5, 2); var text = words.gameObject.AddComponent<Text>();
            text.font = Look.Typed; text.fontSize = 15; text.color = Color.black; text.alignment = TextAnchor.MiddleLeft; text.supportRichText = false; text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Overflow; field.textComponent = text; field.targetGraphic = face; field.transition = Selectable.Transition.None; field.navigation = Look.None;
            field.lineType = InputField.LineType.SingleLine; field.customCaretColor = true; field.caretColor = Color.black; field.caretWidth = 2; field.selectionColor = new Color(.85f, .55f, .3f, .55f); field.onEndEdit.AddListener(Ended);
        }

        /// <summary>over: where. then: what is done with it, unless it is broken off.</summary>
        public void Ask(RectTransform over, string now, int most, bool number, Action<string> then)
        {
            if (Open) Close(true); this.then = then; var place = over.rect; float h = Mathf.Max(26, place.height), w = Mathf.Max(52, place.width + 6); box.sizeDelta = new Vector2(w, h); box.pivot = new Vector2(.5f, .5f); box.position = over.TransformPoint(place.center); box.SetAsLastSibling();
            field.contentType = number ? InputField.ContentType.DecimalNumber : InputField.ContentType.Standard; field.lineType = InputField.LineType.SingleLine; field.characterLimit = most; field.textComponent.alignment = number ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft; field.text = had = now; half = ""; box.gameObject.SetActive(true); field.ActivateInputField(); opened = Time.frameCount;
        }
        /// <summary>Every frame. A syllable that is still being put together is not in the text yet, and is gone when something else is pressed. Enter brings it into the text and leaves the field at once: then it must not be added once more, so it only belongs to the text that it was seen with.</summary>
        public void Tick()
        {
            if (!Open) return; if (!field.isFocused) { if (Time.frameCount > opened + 2) Close(true); return; }
            string text = field.text; half = text == had ? Input.compositionString ?? "" : ""; had = text; from = field.From; to = field.To;          // in the frame in which the text changes it may still be the one that has just come into it
        }
        /// <summary>The text with that syllable, as the field itself would have taken it: in place of what is chosen, and only if there is room.</summary>
        private string Whole()
        {
            string text = field.text; if (half == "" || text != had || field.contentType != InputField.ContentType.Standard) return text; text = text.Remove(from, to - from);
            return text.Insert(from, half.Substring(0, Mathf.Clamp(field.characterLimit - text.Length, 0, half.Length)));
        }
        private void Ended(string text) => Close(!field.wasCanceled);
        public void Close(bool take)
        {
            if (!Open) return; var done = then; then = null; left = Time.frameCount; string text = Whole(); half = ""; box.gameObject.SetActive(false); if (take) done(text);
        }
    }

    /// <summary>A sheet with lines to choose from. A click beside it puts it away.</summary>
    internal sealed class Choices
    {
        private readonly RectTransform back, paper; private readonly List<GameObject> lines = new List<GameObject>(); private const float High = 30, Rim = 6; private float wide, tall;
        public bool Open => back.gameObject.activeSelf;

        public Choices(RectTransform window)
        {
            back = Look.New("Choices", window).Fill(-400, -400); back.gameObject.SetActive(false); Look.Paint(back, null, Color.clear, true); var away = back.gameObject.AddComponent<Button>(); away.transition = Selectable.Transition.None; away.navigation = Look.None; away.onClick.AddListener(Close);
            paper = Look.New("Paper", back); Look.Paint(paper, "ParchmentBoxBrownOutline", null, true);
        }
        /// <summary>Below this, with the right sides in one line.</summary>
        public void Show(RectTransform below, float width)
        {
            foreach (var l in lines) UnityEngine.Object.Destroy(l); lines.Clear(); wide = width; tall = Rim; back.gameObject.SetActive(true); back.SetAsLastSibling(); paper.anchorMin = paper.anchorMax = new Vector2(.5f, .5f); paper.pivot = new Vector2(1, 1); paper.position = below.TransformPoint(new Vector3(below.rect.xMax, below.rect.yMin - 1)); paper.sizeDelta = new Vector2(wide, tall + Rim);
        }
        public void Close() => back.gameObject.SetActive(false);

        /// <summary>One more line. mark: whether it is on, if that means something. click: null for words only.</summary>
        public RectTransform Add(string name, string text, Action click, bool? mark = null, Color? color = null)
        {
            var line = Look.New(name, paper, Rim, tall, wide - 2 * Rim, High); lines.Add(line.gameObject); var face = Look.Paint(line, null, click == null ? Color.clear : new Color(.72f, .56f, .32f, .001f)); float from = 8;
            if (mark is bool on) { Look.Icon(Look.New("Flower", line, 4, 3, 24, 24), on ? "FlowerToggleChecked" : "FlowerToggleUnchecked"); from = 34; }
            Look.Say(Look.New("Text", line, from, 0, wide - 2 * Rim - from - 6, High), text, 16, color ?? Look.Ink).Fits(11);
            if (click != null) { var button = Look.Press(line, face, click); face.color = Color.white; button.colors = new ColorBlock { normalColor = Color.clear, selectedColor = Color.clear, highlightedColor = new Color(.72f, .56f, .32f, .4f), pressedColor = new Color(.62f, .46f, .24f, .5f), disabledColor = Color.clear, colorMultiplier = 1, fadeDuration = .05f }; }
            tall += High; paper.sizeDelta = new Vector2(wide, tall + Rim); return line;
        }
        public void Rule() { Look.Line(paper, Rim + 4, tall + 3, wide - 2 * Rim - 8, 1); lines.Add(paper.GetChild(paper.childCount - 1).gameObject); tall += 7; paper.sizeDelta = new Vector2(wide, tall + Rim); }
    }
}
