// Small parts of the screen: places, colors, labels, what can be pressed, and the two drawn signs.
using System;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal static class Ui
    {
        public static readonly Color Dark = new Color(.13f, .09f, .06f, .93f), Gold = new Color(.72f, .56f, .32f), Bright = new Color(1, .81f, .42f), Light = new Color(.98f, .96f, .83f), Dim = new Color(.98f, .96f, .83f, .5f);
        /// <summary>What is said besides, in a text.</summary>
        public const string Aside = "#B9A98C";

        public static RectTransform New(string name, Transform parent)
        {
            var o = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            o.transform.SetParent(parent, false); return (RectTransform)o.transform;
        }

        public static void Fill(RectTransform t, float x = 0, float y = 0) { t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = new Vector2(x, y); t.offsetMax = new Vector2(-x, -y); }
        /// <summary>In the middle of the left (0) or the right (1) side.</summary>
        public static void Side(RectTransform t, float side, float x, float w, float h) { t.anchorMin = t.anchorMax = t.pivot = new Vector2(side, .5f); t.anchoredPosition = new Vector2(x, 0); t.sizeDelta = new Vector2(w, h); }
        /// <summary>From the upper left corner.</summary>
        public static void At(RectTransform t, float x, float y, float w, float h) { t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1); t.anchoredPosition = new Vector2(x, -y); t.sizeDelta = new Vector2(w, h); }

        public static Image Paint(RectTransform t, Color color) { var i = t.gameObject.AddComponent<Image>(); i.color = color; return i; }

        public static TextMeshProUGUI Text(RectTransform t, TMP_FontAsset font, float size, Color color, TextAlignmentOptions how)
        {
            var label = t.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size; label.color = color; label.alignment = how; label.enableWordWrapping = false; label.raycastTarget = false;
            return label;
        }

        /// <summary>Changes a label only when it has to: with each change the text is laid out anew.</summary>
        public static void Say(TextMeshProUGUI label, string text) { if (label.text != text) label.text = text; }

        public static Spot Press(RectTransform t, Image face, Action pressed) { var s = t.gameObject.AddComponent<Spot>(); s.Face = face; s.Pressed = pressed; return s; }

        /// <summary>A font of the game's own labels, which are Korean with the Korean patch: of those in here, or else in the scene around it.</summary>
        public static TMP_FontAsset Font(Component near, string name)
        {
            TMP_FontAsset any = null;
            foreach (var root in new[] { near.gameObject }.Concat(near.gameObject.scene.GetRootGameObjects())) foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (label.font == null) continue; if (label.font.name == name) return label.font;
                if (any == null) any = label.font;
            }
            return any;
        }

        /// <summary>Shows or hides a tile. True: that has changed something.</summary>
        public static bool On(RectTransform tile, bool on)
        {
            if (tile == null || tile.gameObject.activeSelf == on) return false;
            // a tooltip that is there, or about to come, would still be there when the tile is back
            if (!on && tile.TryGetComponent<TooltipHelper>(out var tip) && tip.Tooltip != null && (tip.Tooltip.activeSelf || tip.IsInvoking(nameof(TooltipHelper.ShowTooltip)))) tip.HideTooltip();
            tile.gameObject.SetActive(on); return true;
        }

        // ---- signs that none of the fonts has

        private static Sprite lens, tick;

        public static Sprite Lens() => lens != null ? lens : lens = Draw("Card Search Lens", p => Mathf.Min(Mathf.Abs(Vector2.Distance(p, new Vector2(26, 38)) - 19) - 3.5f, Line(p, new Vector2(41, 23), new Vector2(58, 6)) - 4.5f));
        public static Sprite Tick() => tick != null ? tick : tick = Draw("Card Search Tick", p => Mathf.Min(Line(p, new Vector2(12, 33), new Vector2(26, 17)), Line(p, new Vector2(26, 17), new Vector2(53, 49))) - 5);

        private static float Line(Vector2 p, Vector2 a, Vector2 b) => Vector2.Distance(p, Vector2.Lerp(a, b, Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude)));

        /// <summary>far: how far a point is outside of the sign.</summary>
        private static Sprite Draw(string name, Func<Vector2, float> far)
        {
            const int n = 64; var picture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.HideAndDontSave }; var dots = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) dots[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(.5f - far(new Vector2(x, y))));
            picture.SetPixels32(dots); picture.Apply(false, false);
            var sprite = Sprite.Create(picture, new Rect(0, 0, n, n), new Vector2(.5f, .5f)); sprite.name = name; sprite.hideFlags = HideFlags.HideAndDontSave; return sprite;
        }
    }

    /// <summary>What can be pressed. It answers when the mouse button goes down: with that the search field loses the keyboard, and the list goes away.</summary>
    internal sealed class Spot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>What gets lighter under the pointer, from Rest.</summary>
        public Image Face; public float Rest; public TextMeshProUGUI Label; public Action Pressed;

        public void Shine(bool on) { if (Face == null) return; var c = Face.color; c.a = on ? Rest + .15f : Rest; Face.color = c; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Pressed?.Invoke(); }
        public void OnPointerEnter(PointerEventData e) => Shine(true);
        public void OnPointerExit(PointerEventData e) => Shine(false);
        private void OnDisable() => Shine(false);
    }
}
