using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandReplay
{
    /// <summary>Panels, labels and buttons in the look of the game: its own pictures and letters, taken from what is loaded.</summary>
    internal static class Ui
    {
        /// <summary>
        /// A canvas above the game's screen, in the measures of the game's own (1024 x 768 fit into the window). The menu, a card in its full size
        /// and the like have canvases of their own there, with the orders 0 and 1.
        /// </summary>
        public static RectTransform Canvas(Transform parent, string name, int order)
        {
            var o = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            o.transform.SetParent(parent, false);
            var canvas = o.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = o.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 768f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return (RectTransform)o.transform;
        }

        /// <summary>A box at a point of its parent (anchor = pivot).</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = position; r.sizeDelta = size;
            return r;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var r = Box(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            return r;
        }

        public static Image Paint(RectTransform box, string sprite, Color color, bool sliced = false)
        {
            var image = box.gameObject.AddComponent<Image>();
            image.sprite = sprite == null ? null : Loaded<Sprite>(sprite);
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            return image;
        }

        private static readonly Dictionary<string, UnityEngine.Object> loaded = new Dictionary<string, UnityEngine.Object>();
        /// <summary>One of the things the game has loaded, by its name.</summary>
        private static T Loaded<T>(string name) where T : UnityEngine.Object
        {
            if (!loaded.TryGetValue(name, out var o) || o == null) loaded[name] = o = Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(x => x.name == name);
            return (T)o;
        }

        public static TextMeshProUGUI Label(RectTransform box, string text, float size, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = box.gameObject.AddComponent<TextMeshProUGUI>();
            var font = Loaded<TMP_FontAsset>("ReemKufi-Regular SDF");
            if (font != null) label.font = font;
            label.fontSize = size; label.color = Color.black; label.alignment = alignment; label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public static Button Button(RectTransform box, string text, float size, UnityAction click)
        {
            var image = Paint(box, "ButtonPlain", Color.white);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = Colors(false);
            // the arrow keys belong to the game
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            Label(Fill(box, "Label"), text, size);
            return button;
        }

        /// <summary>A button with a sign instead of words.</summary>
        public static Button Button(RectTransform box, float size, UnityAction click)
        {
            var button = Button(box, "", 1f, click);
            var sign = Box(box, "Sign", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
            sign.color = Color.black; sign.raycastTarget = false;
            return button;
        }

        public static void Sign(Button button, Sprite sign)
        {
            var image = (Image)button.transform.Find("Sign").GetComponent(typeof(Image));
            if (image.sprite != sign) image.sprite = sign;
        }

        /// <summary>Whether it can be pressed. What is written on it pales with it.</summary>
        public static void Enable(Button button, bool on)
        {
            if (button.interactable == on) return;
            button.interactable = on;
            foreach (var g in button.GetComponentsInChildren<Graphic>(true)) if (g != button.targetGraphic) g.color = new Color(g.color.r, g.color.g, g.color.b, on ? 1f : 0.4f);
        }

        /// <summary>Whether it is the one of its row that counts now: then it is dark.</summary>
        public static void Mark(Button button, bool on)
        {
            var c = Colors(on);
            if (button.colors.normalColor == c.normalColor) return;
            button.colors = c;
            float ink = on ? 1f : 0f;
            foreach (var g in button.GetComponentsInChildren<Graphic>(true)) if (g != button.targetGraphic) g.color = new Color(ink, ink, ink, g.color.a);
        }

        private static ColorBlock Colors(bool marked)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = c.selectedColor = marked ? new Color(0.47f, 0.31f, 0.16f) : new Color(0.93f, 0.9f, 0.82f);
            c.highlightedColor = marked ? new Color(0.55f, 0.38f, 0.2f) : new Color(0.96f, 0.96f, 0.96f);
            c.pressedColor = marked ? new Color(0.4f, 0.26f, 0.13f) : new Color(0.81f, 0.79f, 0.74f);
            c.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f);
            return c;
        }

        // the game has no pictures for these
        private static Sprite pause, play, plus, minus, talk, bug, triangle, warning;
        public static Sprite Pause => pause != null ? pause : pause = Draw("Replay Pause", (x, y) => Math.Abs(y - 0.5f) < 0.4f && Math.Abs(Math.Abs(x - 0.5f) - 0.21f) < 0.11f);
        public static Sprite Play => play != null ? play : play = Draw("Replay Play", (x, y) => x > 0.2f && Math.Abs(y - 0.5f) < 0.44f * (0.96f - x) / 0.76f);

        public static Sprite Minus => minus != null ? minus : minus = Draw("Replay Minus", (x, y) => Math.Abs(x - 0.5f) < 0.42f && Math.Abs(y - 0.5f) < 0.09f);
        public static Sprite Plus => plus != null ? plus : plus = Draw("Replay Plus", (x, y) => Math.Abs(x - 0.5f) < 0.42f && Math.Abs(y - 0.5f) < 0.09f || Math.Abs(y - 0.5f) < 0.42f && Math.Abs(x - 0.5f) < 0.09f);

        /// <summary>A bubble with two lines in it.</summary>
        public static Sprite Talk => talk != null ? talk : talk = Draw("Replay Talk", (x, y) =>
        {
            float dx = Math.Max(0f, Math.Abs(x - 0.5f) - 0.33f), dy = Math.Max(0f, Math.Abs(y - 0.6f) - 0.2f);
            bool line = Math.Abs(y - 0.71f) < 0.055f && Math.Abs(x - 0.5f) < 0.28f || Math.Abs(y - 0.5f) < 0.055f && x > 0.22f && x < 0.62f;
            return dx * dx + dy * dy < 0.0225f && !line || y > 0.02f && y < 0.3f && x > 0.2f && x < 0.2f + (y - 0.02f);
        });

        /// <summary>A beetle from above.</summary>
        public static Sprite Bug => bug != null ? bug : bug = Draw("Replay Bug", (x, y) =>
        {
            x = 0.5f - Math.Abs(x - 0.5f);                                                    // the same on both sides
            float bx = (x - 0.5f) / 0.21f, by = (y - 0.37f) / 0.31f, hx = x - 0.5f, hy = y - 0.655f;
            if (bx * bx + by * by < 1f && y < 0.6f && x < 0.475f || hx * hx + hy * hy < 0.0256f && hy > 0f) return true;
            const float leg = 0.042f;
            return Near(x, y, 0.32f, 0.5f, 0.15f, 0.6f, leg) || Near(x, y, 0.15f, 0.6f, 0.12f, 0.74f, leg) || Near(x, y, 0.3f, 0.36f, 0.06f, 0.36f, leg)
                || Near(x, y, 0.32f, 0.22f, 0.16f, 0.13f, leg) || Near(x, y, 0.16f, 0.13f, 0.13f, 0.03f, leg) || Near(x, y, 0.43f, 0.8f, 0.35f, 0.94f, 0.037f);
        });
        /// <summary>Whether a point is on the line from a to b, which is so thick to both sides and round at its ends.</summary>
        private static bool Near(float x, float y, float ax, float ay, float bx, float by, float thick)
        {
            float dx = bx - ax, dy = by - ay, along = Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
            float px = x - ax - along * dx, py = y - ay - along * dy;
            return px * px + py * py < thick * thick;
        }

        /// <summary>A triangle with round corners, and the same one with an exclamation mark cut out of it.</summary>
        public static Sprite Triangle => triangle != null ? triangle : triangle = Draw("Replay Triangle", InTriangle);
        public static Sprite Warning => warning != null ? warning : warning = Draw("Replay Warning", (x, y) =>
        {
            float dx = x - 0.5f, line = 0.055f + 0.03f * (y - 0.36f) / 0.3f, dot = y - 0.21f;
            bool mark = y > 0.33f && y < 0.7f && Math.Abs(dx) < line || dx * dx + dot * dot < 0.0052f;
            return InTriangle(x, y) && !mark;
        });
        private static bool InTriangle(float x, float y)
        {
            // three points, and everything that is not further from the triangle between them than this
            const float round = 0.09f, bottom = round + 0.02f, top = 0.98f - round * 1.1f, side = 0.98f - round;
            float h = top - bottom, w = side - 0.5f, dx = Math.Abs(x - 0.5f), dy = y - bottom;
            float beyond = (dx * h + dy * w - w * h) / (float)Math.Sqrt(h * h + w * w);            // of the slanted side
            if (dy >= 0f && beyond <= 0f) return true;
            if (dy < 0f && dx <= w) return -dy <= round;
            float along = Math.Max(0f, Math.Min(1f, ((w - dx) * w + dy * h) / (h * h + w * w))), px = dx - w * (1f - along), py = dy - h * along;
            return px * px + py * py <= round * round;
        }

        /// <summary>A white picture of what is inside, 0 to 1 from the lower left corner.</summary>
        private static Sprite Draw(string name, Func<float, float, bool> inside)
        {
            const int size = 64, fine = 4;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                int hit = 0;
                for (int k = 0; k < fine * fine; k++) if (inside((i % size + (k % fine + 0.5f) / fine) / size, (i / size + (k / fine + 0.5f) / fine) / size)) hit++;
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * hit / (fine * fine)));
            }
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            picture.SetPixels32(pixels); picture.Apply();
            var sprite = Sprite.Create(picture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            sprite.name = name; sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        /// <summary>The button of a part of the game's screen that does this. of: whose method it is, when others have one with that name.</summary>
        public static Button Find(GameObject within, string method, Type of = null) => within.GetComponentsInChildren<Button>(true).FirstOrDefault(b =>
            Enumerable.Range(0, b.onClick.GetPersistentEventCount()).Any(i => b.onClick.GetPersistentMethodName(i) == method && (of == null || of.IsInstanceOfType(b.onClick.GetPersistentTarget(i)))));
    }

    /// <summary>
    /// A box that is dragged as the game's growth panel is (SpiritSubPanel): by any point of it, its buttons too, while the map and the pieces
    /// below take no notice, and never out of the window. The game's own code for it needs a canvas with a camera.
    /// </summary>
    internal sealed class Draggable : BaseView, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Vector2 Place;
        public Action<Vector2> Moved;
        private Vector2 offset;

        public void OnBeginDrag(PointerEventData e)
        {
            if (_draggingView != null) return;
            _draggingView = this;
            offset = RectTransform.anchoredPosition - Point(e.pressPosition);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_draggingView != this) return;
            RectTransform.anchoredPosition = Place = Inside(Point(e.position) + offset);
            Moved?.Invoke(Place);
        }

        public void OnEndDrag(PointerEventData e) { if (_draggingView == this) _draggingView = null; }

        protected override void Update()
        {
            base.Update();
            // the window may have become smaller
            var to = Inside(Place);
            if (RectTransform.anchoredPosition != to) RectTransform.anchoredPosition = to;
        }

        private Vector2 Inside(Vector2 to)
        {
            var pivot = RectTransform.pivot;                                                 // where the anchor is, too
            var room = ((RectTransform)transform.parent).rect.size - RectTransform.rect.size;
            return new Vector2(Mathf.Clamp(to.x, -pivot.x * room.x, (1f - pivot.x) * room.x), Mathf.Clamp(to.y, -pivot.y * room.y, (1f - pivot.y) * room.y));
        }

        private Vector2 Point(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, screen, null, out var p);
            return p;
        }
    }
}
