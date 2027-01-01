using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace SpiritIslandReplay
{
    /// <summary>A message in the middle of the window. Nothing behind it can be clicked while it is there.</summary>
    internal sealed class Dialog
    {
        /// <summary>One is on the screen.</summary>
        public static bool There => there != null;
        private static GameObject there;

        private const float Wide = 460f, High = 130f, Rest = 100f;                   // of the text, and what the box has above and below it

        private readonly GameObject root;
        private readonly RectTransform box;
        private readonly TextMeshProUGUI label;
        private readonly List<RectTransform> buttons = new List<RectTransform>();
        private string shown;

        /// <summary>One or two buttons: text and what it does.</summary>
        public Dialog(string text, string first, UnityAction onFirst, string second = null, UnityAction onSecond = null)
        {
            var canvas = Ui.Canvas(null, "Replay Dialog", 50);
            root = there = canvas.gameObject;
            var middle = new Vector2(0.5f, 0.5f);
            Ui.Paint(Ui.Fill(canvas, "Shade"), null, new Color(0f, 0f, 0f, 0.6f));
            box = Ui.Box(canvas, "Box", middle, Vector2.zero, Vector2.zero);
            Ui.Paint(box, "ParchmentBoxSquare", Color.white, sliced: true);
            label = Ui.Label(Ui.Box(box, "Text", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(Wide, High)), "", 21f);
            label.enableWordWrapping = true;
            Text(text);
            Add(first, onFirst);
            if (second != null) Add(second, onSecond);
        }

        /// <summary>One more button, to the right of the others, or to their left. It closes the message first, or the message stays.</summary>
        public void Add(string name, UnityAction click, bool left = false, bool stays = false)
        {
            var button = Ui.Box(box, name, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(170f, 50f)); buttons.Insert(left ? 0 : buttons.Count, button);
            Ui.Button(button, name, 20f, () => { if (!stays) Close(); click?.Invoke(); });
            for (int i = 0; i < buttons.Count; i++) buttons[i].anchoredPosition = new Vector2(190f * i - 95f * (buttons.Count - 1), 16f);
        }

        public void Text(string text)
        {
            if (shown == text) return;
            label.text = shown = text;
            float high = Mathf.Max(High, Mathf.Ceil(label.GetPreferredValues(Wide, Mathf.Infinity).y) + 4f);
            label.rectTransform.sizeDelta = new Vector2(Wide, high);
            box.sizeDelta = new Vector2(Wide + 60f, high + Rest);
        }

        public void Close() => Object.Destroy(root);
    }
}
