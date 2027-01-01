// Pictures, letters and colours as the game has them, taken from what it has loaded, and how they get on the screen. All places are counted from the upper
// left corner, in the dots of a screen of 1280 x 768 (Window).
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal static class Look
    {
        /// <summary>The letters of the game's titles and buttons, and those of its longer texts.</summary>
        public const string OfTitles = "ReemKufi-Regular SDF", OfTexts = "FLINLMRG SDF";
        /// <summary>On parchment: what is said, what is said besides, and what does not count. On wood: Cream.</summary>
        public static readonly Color Ink = new Color(.2f, .12f, .06f), Soft = new Color(.42f, .29f, .17f), Pale = new Color(.62f, .53f, .4f), Red = new Color(.74f, .17f, .07f), Cream = new Color(.957f, .902f, .784f), Brown = new Color(.72f, .5f, .3f);
        /// <summary>What the bars of the game's options are filled with.</summary>
        public static readonly Color Bright = new Color(.949f, .188f, .094f);

        // ---- pictures

        private static readonly string[] books = { "NewGame Atlas", "General Atlas", "Buttons Atlas", "SmallCardSupport Atlas" };
        private static readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>(), small = new Dictionary<string, Sprite>(); private static readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>(); private static List<SpriteAtlas> open;

        /// <summary>One of the game's pictures, by its name. Null if there is none.</summary>
        public static Sprite Picture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null; if (pictures.TryGetValue(name, out var known) && known != null) return known;
            if (open == null || open.Any(a => a == null)) open = Resources.FindObjectsOfTypeAll<SpriteAtlas>().Where(a => books.Contains(a.name)).OrderBy(a => Array.IndexOf(books, a.name)).ToList();
            foreach (var book in open) { var found = book.GetSprite(name); if (found == null) continue; made.Add(found); return pictures[name] = found; }        // a new one each time it is asked for
            return pictures[name] = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == name);
        }

        /// <summary>A spirit in its colours, as it is on its cards: in the lobby all of them are grey. With the art of its aspect, if there is any. Painted: what Picture and Small have it as.</summary>
        public static Sprite Portrait(string spirit, string aspect) => Picture(Painted(spirit, aspect));
        public static string Painted(string spirit, string aspect) => !string.IsNullOrEmpty(aspect) && Coloured(spirit + "_" + aspect) ? Colour + spirit + "_" + aspect : Coloured(spirit) ? Colour + spirit : spirit;
        private const string Colour = "In colour ";
        private static bool Coloured(string name)
        {
            if (pictures.TryGetValue(Colour + name, out var known)) return known != null; Picture(name); var found = open.FirstOrDefault(a => a.name == "SmallCardSupport Atlas")?.GetSprite(name); if (found != null) made.Add(found); return (pictures[Colour + name] = found) != null;
        }

        // The game keeps its pictures large and without smaller copies of them. Shown at a fifth of their size they would be noise, so those that are shown small are drawn smaller
        // once, on the graphics card. It takes a moment to get them back from there: there are only some of them in each frame, and until then the large one is there.
        private sealed class Wait { public Image Image; public string Name, Key; public int Side; }
        private static readonly Queue<Wait> waiting = new Queue<Wait>();
        /// <summary>Shows a picture that is large in the game in a small place. side: how many dots are enough for it.</summary>
        public static void Small(Image image, string name, int side = 128)
        {
            string key = name + " " + side; if (small.TryGetValue(key, out var known) && known != null) { image.sprite = known; return; }
            image.sprite = Picture(name); if (image.sprite != null) waiting.Enqueue(new Wait { Image = image, Name = name, Key = key, Side = side });
        }
        public static void Tick()
        {
            float end = Time.realtimeSinceStartup + .006f;
            while (waiting.Count > 0 && Time.realtimeSinceStartup < end)
            {
                var next = waiting.Dequeue(); if (next.Image == null) continue; if (!small.TryGetValue(next.Key, out var copy)) { copy = null; try { copy = Smaller(Picture(next.Name), next.Side); } catch (Exception e) { Plugin.Failed("The picture " + next.Name + " stays as it is", e); } small[next.Key] = copy; }
                if (copy != null && next.Image.sprite == Picture(next.Name)) next.Image.sprite = copy;
            }
        }
        private static Sprite Smaller(Sprite of, int side)
        {
            if (of == null) return null; int w = Mathf.RoundToInt(of.rect.width), h = Mathf.RoundToInt(of.rect.height); if (Mathf.Max(w, h) <= side) return Kept(of, w, h);
            float scale = side / (float)Mathf.Max(w, h); return Kept(of, Mathf.Max(1, Mathf.RoundToInt(w * scale)), Mathf.Max(1, Mathf.RoundToInt(h * scale)));
        }
        /// <summary>A copy of this size, with all smaller ones in it.</summary>
        private static Sprite Kept(Sprite of, int w, int h)
        {
            var page = of.texture; Vector4 uv = DataUtility.GetOuterUV(of), empty = DataUtility.GetPadding(of); float kx = w / of.rect.width, ky = h / of.rect.height; int fw = Mathf.RoundToInt((uv.z - uv.x) * page.width), fh = Mathf.RoundToInt((uv.w - uv.y) * page.height);
            int left = Mathf.RoundToInt(empty.x * kx), below = Mathf.RoundToInt(empty.y * ky), pw = Mathf.Clamp(Mathf.RoundToInt(fw * kx), 1, w - left), ph = Mathf.Clamp(Mathf.RoundToInt(fh * ky), 1, h - below); if (fw < 1 || fh < 1) return null;
            var was = RenderTexture.active; RenderTexture from = null; var part = new Texture2D(pw, ph, TextureFormat.RGBA32, false); Color32[] dots;
            try
            {
                // by half each time: then every dot is the mean of four
                while (true)
                {
                    bool last = fw <= 2 * pw && fh <= 2 * ph; int nw = last ? pw : Mathf.Max(pw, fw / 2), nh = last ? ph : Mathf.Max(ph, fh / 2); var to = RenderTexture.GetTemporary(nw, nh, 0, RenderTextureFormat.ARGB32); to.filterMode = FilterMode.Bilinear;
                    if (from == null) Graphics.Blit(page, to, new Vector2(uv.z - uv.x, uv.w - uv.y), new Vector2(uv.x, uv.y)); else { Graphics.Blit(from, to); RenderTexture.ReleaseTemporary(from); } from = to; fw = nw; fh = nh; if (last) break;
                }
                RenderTexture.active = from; part.ReadPixels(new Rect(0, 0, pw, ph), 0, 0, false); dots = part.GetPixels32();
            }
            finally { RenderTexture.active = was; if (from != null) RenderTexture.ReleaseTemporary(from); UnityEngine.Object.Destroy(part); }
            if (!dots.Any(c => c.a > 40)) return null;                                                 // whatever has happened, that is not the picture
            var all = new Color32[w * h]; for (int y = 0; y < ph; y++) Array.Copy(dots, y * pw, all, (y + below) * w + left, pw); return Made(of.name.Replace("(Clone)", ""), w, h, all);
        }
        /// <summary>A picture of our own, with all smaller copies of it.</summary>
        public static Sprite Made(string name, int w, int h, Color32[] dots)
        {
            var picture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.5f, hideFlags = HideFlags.HideAndDontSave }; picture.SetPixels32(dots); picture.Apply(true, false);
            var sprite = Sprite.Create(picture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect); sprite.name = name; sprite.hideFlags = HideFlags.HideAndDontSave; made.Add(picture); made.Add(sprite); return sprite;
        }
        /// <summary>All of it goes away with the lobby.</summary>
        public static void Close() { foreach (var o in made) if (o != null) UnityEngine.Object.Destroy(o); made.Clear(); pictures.Clear(); small.Clear(); waiting.Clear(); fonts.Clear(); open = null; }

        // ---- letters

        private static readonly Dictionary<string, TMP_FontAsset> fonts = new Dictionary<string, TMP_FontAsset>();
        /// <summary>A font of the game with Korean letters. There can be a second one of the same name, from another file, that has not been given any.</summary>
        private static TMP_FontAsset Letters(string name)
        {
            if (fonts.TryGetValue(name, out var known) && known != null) return known; var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f => f.name == name || f.name == OfTitles).OrderBy(f => f.name == name ? 0 : 1).ToList();
            return fonts[name] = (Words.Korean ? all.FirstOrDefault(HasKorean) : null) ?? all.FirstOrDefault();
        }
        private static bool HasKorean(TMP_FontAsset font) { try { return font.HasCharacter('한', true); } catch (Exception) { return false; } }

        private static Font typed;
        /// <summary>For what the player types. The fonts of the game hold a fixed number of syllables, and what is missing would not be seen; those of the computer have all.</summary>
        public static Font Typed => typed != null ? typed : typed = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 18);

        // ---- places

        public static RectTransform New(string name, Transform parent)
        {
            var o = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer }; o.transform.SetParent(parent, false); return (RectTransform)o.transform;
        }
        public static RectTransform New(string name, Transform parent, float x, float y, float w, float h) => New(name, parent).At(x, y, w, h);
        /// <summary>From the upper left corner of its parent.</summary>
        public static RectTransform At(this RectTransform box, float x, float y, float w, float h) { box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1); box.anchoredPosition = new Vector2(x, -y); box.sizeDelta = new Vector2(w, h); return box; }
        /// <summary>The same, but it turns and grows around its middle.</summary>
        public static RectTransform Around(this RectTransform box, float x, float y, float w, float h) { box.anchorMin = box.anchorMax = new Vector2(0, 1); box.pivot = new Vector2(.5f, .5f); box.anchoredPosition = new Vector2(x, -y); box.sizeDelta = new Vector2(w, h); return box; }
        /// <summary>As large as its parent, less a margin.</summary>
        public static RectTransform Fill(this RectTransform box, float x = 0, float y = 0) { box.anchorMin = Vector2.zero; box.anchorMax = Vector2.one; box.offsetMin = new Vector2(x, y); box.offsetMax = new Vector2(-x, -y); return box; }

        // ---- what is in them

        public static Image Paint(RectTransform box, string picture, Color? color = null, bool pressed = false)
        {
            var image = box.gameObject.AddComponent<Image>(); image.sprite = Picture(picture); image.type = image.sprite != null && image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color ?? Color.white; image.raycastTarget = pressed; if (picture != null && image.sprite == null) image.color = Color.clear; return image;
        }
        /// <summary>A picture in its own proportions, as large as it fits.</summary>
        public static Image Icon(RectTransform box, string picture, Color? color = null)
        {
            var image = box.gameObject.AddComponent<Image>(); image.preserveAspect = true; image.raycastTarget = false; image.color = color ?? Color.white; Small(image, picture); if (image.sprite == null) image.color = Color.clear; return image;
        }
        public static Image Icon(RectTransform box, Sprite picture, Color color) { var image = box.gameObject.AddComponent<Image>(); image.sprite = picture; image.preserveAspect = true; image.raycastTarget = false; image.color = color; return image; }

        public static TextMeshProUGUI Say(RectTransform box, string text, float size, Color? color = null, TextAlignmentOptions how = TextAlignmentOptions.Left, string font = OfTexts)
        {
            var label = box.gameObject.AddComponent<TextMeshProUGUI>(); if (Letters(font) is TMP_FontAsset letters) label.font = letters; label.fontSize = size; label.color = color ?? Ink; label.alignment = how; label.raycastTarget = false; label.enableWordWrapping = false; label.text = text; return label;
        }
        /// <summary>Smaller letters when the words are too long for it.</summary>
        public static TextMeshProUGUI Fits(this TextMeshProUGUI label, float least) { label.enableAutoSizing = true; label.fontSizeMax = label.fontSize; label.fontSizeMin = least; label.overflowMode = TextOverflowModes.Ellipsis; return label; }
        /// <summary>Only if it is another one: with each change the letters are put in their places anew.</summary>
        public static void Set(this TMP_Text label, string text) { if (label.text != text) label.text = text; }
        public static void Set(this Graphic what, Color color) { if (what.color != color) what.color = color; }
        public static void Set(this Component what, bool shown) { if (what.gameObject.activeSelf != shown) what.gameObject.SetActive(shown); }

        /// <summary>The arrow keys belong to the game.</summary>
        public static readonly Navigation None = new Navigation { mode = Navigation.Mode.None };
        /// <summary>Something that can be pressed. face: what gets darker under the mouse.</summary>
        public static Button Press(RectTransform box, Graphic face, Action click, PointerSFX.PointerDownEffect sound = PointerSFX.PointerDownEffect.ClickLight)
        {
            var button = box.gameObject.AddComponent<Button>(); button.targetGraphic = face; button.navigation = None; button.onClick.AddListener(() => click());
            button.colors = new ColorBlock { normalColor = Color.white, selectedColor = Color.white, highlightedColor = new Color(1, .93f, .8f), pressedColor = new Color(.84f, .76f, .64f), disabledColor = new Color(1, 1, 1, .45f), colorMultiplier = 1, fadeDuration = .06f };
            face.raycastTarget = true; box.gameObject.AddComponent<PointerSFX>().PlayPointerDownEffect = sound; return button;
        }
        /// <summary>It does not get paler for those who cannot press it: it tells something.</summary>
        public static Button Tells(this Button button) { var c = button.colors; c.disabledColor = Color.white; button.colors = c; return button; }
        /// <summary>It can be pressed, also by those who only look on.</summary>
        public static void Free(Component what) { var group = what.gameObject.AddComponent<CanvasGroup>(); group.ignoreParentGroups = true; }

        /// <summary>A small button of parchment with words on it.</summary>
        public static Chip Chip(Transform parent, string name, float x, float y, float w, float h, string text, float size, Action click)
        {
            var box = New(name, parent, x, y, w, h); var face = Paint(box, "ParchmentBoxBrownOutline"); var button = Press(box, face, click); var label = Say(New("Text", box).Fill(4, 1), text, size, Ink, TextAlignmentOptions.Center).Fits(size * .6f); return new Chip { Box = box, Button = button, Face = face, Label = label };
        }
        /// <summary>A line across the parchment.</summary>
        public static void Line(Transform parent, float x, float y, float w, float h) => Paint(New("Line", parent, x, y, w, h), null, new Color(.35f, .22f, .1f, .35f));
        /// <summary>The light spot behind what belongs together.</summary>
        public static void Glow(Transform parent, float x, float y, float w, float h, float strong = .55f) => Paint(New("Glow", parent, x - 14, y - 14, w + 28, h + 28), "SquareGlowSliced", new Color(1, .8f, .4f, strong));
    }

    /// <summary>A square picture shown as a round one. The rim is soft, as it would not be with one of Unity's masks.</summary>
    internal sealed class Disc : Image
    {
        public static Disc Make(RectTransform box, string picture) { var disc = box.gameObject.AddComponent<Disc>(); disc.raycastTarget = false; Look.Small(disc, picture); if (disc.sprite == null) disc.color = Color.clear; return disc; }
        protected override void OnPopulateMesh(VertexHelper corners)
        {
            corners.Clear(); if (sprite == null) return; const int n = 48; var box = rectTransform.rect; var uv = DataUtility.GetOuterUV(sprite); float half = Mathf.Min(box.width, box.height) / 2, soft = 1 - 1.2f / half; Color strong = color, none = color; none.a = 0;
            void Put(float x, float y, Color c) => corners.AddVert(new Vector3(box.center.x + x * half, box.center.y + y * half), c, new Vector2(Mathf.Lerp(uv.x, uv.z, (x + 1) / 2), Mathf.Lerp(uv.y, uv.w, (y + 1) / 2)));
            Put(0, 0, strong); for (int i = 0; i < n; i++) { float a = 2 * Mathf.PI * i / n, x = Mathf.Cos(a), y = Mathf.Sin(a); Put(x * soft, y * soft, strong); Put(x, y, none); }
            for (int i = 0; i < n; i++) { int a = 1 + 2 * i, b = 1 + 2 * ((i + 1) % n); corners.AddTriangle(0, b, a); corners.AddTriangle(a, b, b + 1); corners.AddTriangle(a, b + 1, a + 1); }
        }
    }

    internal sealed class Chip { public RectTransform Box; public Button Button; public Image Face; public TextMeshProUGUI Label; }
}
