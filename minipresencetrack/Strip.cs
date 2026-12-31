// One strip on the screen: a drawing of a Track. One unit in it is one dot of the screen, so that everything lies on whole dots.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandMiniPresenceTrack
{
    internal sealed class Strip
    {
        public readonly RectTransform Root;
        /// <summary>What it shows. Null: nothing yet, or not any more.</summary>
        public Track Track { get; private set; }
        private readonly CanvasGroup veil; private RectTransform drawing;

        /// <summary>below: what comes after it in the same parent, and so in front of it.</summary>
        public Strip(Transform parent, Transform below)
        {
            Root = New("Track Strip", parent); if (below != null) Root.SetSiblingIndex(below.GetSiblingIndex());
            veil = Root.gameObject.AddComponent<CanvasGroup>(); veil.interactable = veil.blocksRaycasts = false; Root.pivot = new Vector2(0, 1); Shown = false;
        }

        public bool Shown { get => Root.gameObject.activeSelf; set { if (Shown != value) Root.gameObject.SetActive(value); } }
        public float Alpha { set { if (veil.alpha != value) veil.alpha = value; } }

        /// <summary>Its pictures are gone: it is drawn again when it is shown.</summary>
        public void Forget() => Track = null;

        /// <summary>k: how many dots of the screen one dot of a screen of 1080 lines is.</summary>
        public void Draw(Track track, float k, Look look)
        {
            if (drawing != null) { drawing.gameObject.SetActive(false); Object.Destroy(drawing.gameObject); }
            Track = track; drawing = New("Tracks", Root); int P(float v) => Mathf.RoundToInt(v * k);
            int size = P(Track.Size), width = P(track.Width), height = P(track.Height); Root.sizeDelta = new Vector2(width, height); At(drawing, 0, 0, width, height);

            Put("Board", look.Board(k, out int shadow), -shadow, -shadow, width + 2 * shadow, height + 2 * shadow).type = Image.Type.Sliced;
            foreach (var (from, to) in track.Lines)
            {
                Vector2 a = Middle(from), b = Middle(to); var sprite = look.Line(k); var line = Put("Path", sprite, 0, 0, (b - a).magnitude, sprite.rect.height); var t = line.rectTransform;
                t.pivot = new Vector2(.5f, .5f); t.anchoredPosition = (a + b) / 2 * new Vector2(1, -1); t.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            if (track.Parting > 0) for (float y = 6; y < track.Height - 8; y += 8) { var dash = look.Dash(k); Put("Parting", dash, P(track.Parting), P(y), dash.rect.width, P(5)); }
            foreach (var s in track.Spaces) Lay(s);
            foreach (var s in track.Spaces) if (!s.Covered) Edge(s);
            look.Ready();

            Vector2 Middle(Space s) => new Vector2(P(s.X) + size / 2f, P(s.Y) + size / 2f);
            // in the middle of a space of this size there is only room for an even or an odd number of dots
            int Fit(float dots) { int n = P(dots); return (size - n) % 2 == 0 ? n : n - 1; }
            Image Put(string name, Sprite sprite, float x, float y, float w, float h) { var i = At(New(name, drawing), x, y, w, h).gameObject.AddComponent<Image>(); i.sprite = sprite; i.raycastTarget = false; return i; }
            // tall: how many dots high a digit is, so that it begins and ends at whole ones
            TextMeshProUGUI Say(string text, float x, float y, float w, float h, int tall, Color color)
            {
                var label = At(New("Text", drawing), x - w, y, 3 * w, h).gameObject.AddComponent<TextMeshProUGUI>(); if (look.Numbers != null) label.font = look.Numbers; if (look.Heavy != null) label.fontSharedMaterial = look.Heavy;
                label.fontSize = tall / look.Digit; label.fontStyle = FontStyles.Bold; label.color = color; label.alignment = TextAlignmentOptions.MidlineGeoAligned; label.enableWordWrapping = false; label.raycastTarget = false; label.text = text; return label;
            }

            void Lay(Space s)
            {
                int x = P(s.X), y = P(s.Y);
                if (s.Covered)
                {
                    int disc = Fit(20), edge = (size - disc) / 2; Put("Presence", look.Presence(track.Spirit, disc), x + edge, y + edge, disc, disc); Put("Ring", look.Ring(disc, k), x + edge, y + edge, disc, disc); return;
                }
                Put(s.Form.ToString(), look.Of(s.Form, size, k), x, y, size, size);
                int n = Fit(s.Form == Form.Coin ? 19 : s.Form == Form.Growth ? 17 : 15); var picture = look.Icon(s.Picture, n);
                if (picture != null) Put(s.Picture, picture, x + (size - n) / 2, y + (size - n) / 2, n, n);
                if (string.IsNullOrEmpty(s.Text)) return;
                // two characters and something small at the edge: it is written smaller, and as far from that edge as it can be
                bool narrow = s.Text.Length > 1 && s.SmallPicture != null; int aside = narrow ? P(s.Y < Track.Middle ? 3 : -3) : 0;
                Say(s.Text, x - (narrow ? P(1) : 0), y + aside, size, size, Fit(narrow || s.Picture != null || s.Form == Form.Once ? 9 : 11), s.Form == Form.Once ? new Color32(0x6d, 0x4d, 0x2c, 255) : Look.Ink);
            }

            // what is small is above the spaces of the upper row, below those of the lower one, and on top of those in between, where there is nothing else
            void Edge(Space s)
            {
                bool number = !string.IsNullOrEmpty(s.SmallText); int tall = P(12); var picture = number ? null : look.Icon(s.SmallPicture, tall); if (!number && picture == null) return;
                int w = number && s.SmallText.Length > 1 ? P(16) : tall; float right = P(s.X) + size + P(s.Y == Track.Middle ? -4 : 4), y = s.Y == Track.Middle ? P(s.Y) - P(8) : s.Y < Track.Middle ? P(s.Y) - P(2) : P(s.Y) + size + P(2) - tall;
                Put("Badge", look.Badge(number, tall, k), right - w, y, w, tall).type = Image.Type.Sliced;
                if (number) Say(s.SmallText, right - w, y, w, tall, P(8) - (P(8) - tall & 1), Color.white); else Put(s.SmallPicture, picture, right - w, y, tall, tall);
            }
        }

        public static RectTransform New(string name, Transform parent)
        {
            var o = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer }; o.transform.SetParent(parent, false); return (RectTransform)o.transform;
        }
        /// <summary>From the upper left corner of its parent.</summary>
        public static RectTransform At(RectTransform t, float x, float y, float w, float h)
        {
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1); t.anchoredPosition = new Vector2(x, -y); t.sizeDelta = new Vector2(w, h); return t;
        }
    }
}
