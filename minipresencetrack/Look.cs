// The shapes, the pictures and the numbers of the strips. Everything is made for the size it is shown in, dot by dot: the game keeps its icons large and
// without smaller copies of them, and at a sixth of their size they would only be noise.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.U2D;

namespace SpiritIslandMiniPresenceTrack
{
    internal sealed class Look
    {
        public static readonly Color32 Ink = new Color32(0x2b, 0x1d, 0x10, 255), Paper = new Color32(0xef, 0xe3, 0xc2, 255), White = new Color32(0xff, 0xfa, 0xf0, 255), Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Frame = new Color32(0x4a, 0x2c, 0x17, 255), Gold = new Color32(0xd9, 0xb8, 0x83, 255), Edge = new Color32(0x6d, 0x4d, 0x2c, 255), Path = new Color32(0x5a, 0x3d, 0x22, 255), Dashes = new Color32(0x8a, 0x6a, 0x3e, 255);

        /// <summary>The numbers of the game's own tracks.</summary>
        public readonly TMP_FontAsset Numbers; private float digit; private Material heavy; private const float Bold = .75f;
        /// <summary>How high a digit is in them: this part of the size of the font.</summary>
        public float Digit => digit > 0 ? digit : digit = High(Numbers);
        /// <summary>With what they are drawn, if not with what belongs to the font: the bold letters of another font can be lighter than the game's, and as small as this they would be pale.</summary>
        public Material Heavy
        {
            get
            {
                const string weight = "_WeightBold"; var own = Numbers == null ? null : Numbers.material; if (heavy == null && own != null && own.HasProperty(weight) && own.GetFloat(weight) < Bold) { heavy = new Material(own) { hideFlags = HideFlags.HideAndDontSave }; heavy.SetFloat(weight, Bold); }
                return heavy;
            }
        }
        private readonly SpriteAtlas icons, presences;
        private readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>(); private readonly Sheet sheet;

        /// <summary>What the game's own large panel of the tracks is made of.</summary>
        public Look(PresencePanel panel, Canvas canvas)
        {
            sheet = new Sheet(canvas.referencePixelsPerUnit);
            var space = Field(panel, "PresenceTrackNodeViewPrefab"); icons = (SpriteAtlas)Field(space, "SupportAtlas"); Numbers = ((TMP_Text)Field(space, "MainLabel")).font;
            presences = (SpriteAtlas)Field(Field(space, "PresenceViewPrefab"), "ImageSpriteAtlas");
        }
        private static object Field(object of, string name) => (AccessTools.Field(of.GetType(), name) ?? throw new MissingFieldException(of.GetType().Name, name)).GetValue(of);

        /// <summary>All pictures that were made go away, and with them whatever shows them has to be drawn again.</summary>
        public void Forget() { sheet.Forget(); made.Clear(); digit = 0; if (heavy != null) UnityEngine.Object.Destroy(heavy); heavy = null; }
        /// <summary>To be called when everything that a drawing needs has been asked for.</summary>
        public void Ready() => sheet.Ready();

        /// <summary>
        /// The game's own font makes its letters when they are needed, so there may be none yet; it is known how high they are. Another one that has been put in its
        /// place, for another language, has all of them from the start.
        /// </summary>
        private static float High(TMP_FontAsset font)
        {
            try
            {
                var all = font == null ? null : font.characterLookupTable;
                if (all != null && all.TryGetValue('0', out var zero) && zero.glyph != null) { var face = font.faceInfo; float high = zero.glyph.metrics.height * zero.glyph.scale * zero.scale * face.scale / face.pointSize; if (high > .4f && high < 1) return high; }
            }
            catch (Exception) { }                                                                  // the numbers are there all the same, only a little larger or smaller
            return .689f;
        }

        // ---- the game's pictures

        /// <summary>An icon of the game, as wide and high as this many dots of the screen. Null if the game has none of this name.</summary>
        public Sprite Icon(string name, int size) => string.IsNullOrEmpty(name) ? null : Copy(icons, name, size, false);
        /// <summary>The disc of a spirit's presence.</summary>
        public Sprite Presence(string spirit, int size) => Copy(presences, "Presence-" + spirit, size, true);

        private Sprite Copy(SpriteAtlas atlas, string name, int size, bool round)
        {
            string key = name + " " + size; if (made.TryGetValue(key, out var known)) return known;
            var sprite = atlas.GetSprite(name); Sprite copy = null;
            if (sprite != null)
            {
                try { var dots = Read(sprite, out int w, out int h); if (dots != null) copy = sheet.Add("MiniTrack " + key, size, Small(dots, w, h, size, round)); }
                catch (Exception e) { Plugin.Failed("The picture " + name + " is shown as it is", e); }
                if (copy != null) UnityEngine.Object.Destroy(sprite); else copy = sprite;          // an atlas gives a new one each time
            }
            return made[key] = copy;
        }

        /// <summary>The dots of a picture of the game, from the lower left corner. They are only on the graphics card, so they are drawn once and read from there.</summary>
        private static Color32[] Read(Sprite sprite, out int width, out int height)
        {
            var page = sprite.texture; Vector4 uv = DataUtility.GetOuterUV(sprite), empty = DataUtility.GetPadding(sprite); width = Mathf.RoundToInt(sprite.rect.width); height = Mathf.RoundToInt(sprite.rect.height);
            int w = Mathf.RoundToInt((uv.z - uv.x) * page.width), h = Mathf.RoundToInt((uv.w - uv.y) * page.height), left = Mathf.RoundToInt(empty.x), below = Mathf.RoundToInt(empty.y);
            var was = RenderTexture.active; var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); var copy = new Texture2D(w, h, TextureFormat.RGBA32, false); Color32[] part;
            try { Graphics.Blit(page, target, new Vector2(uv.z - uv.x, uv.w - uv.y), new Vector2(uv.x, uv.y)); RenderTexture.active = target; copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); part = copy.GetPixels32(); }
            finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.Destroy(copy); }
            if (!part.Any(c => c.a > 40)) return null;                                             // whatever has happened, that is not the picture
            var all = new Color32[width * height];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (x + left < width && y + below < height) all[(y + below) * width + x + left] = part[y * w + x];
            return all;
        }

        /// <summary>The same picture with this many dots: each is the mean of all that it takes the place of.</summary>
        private static Color32[] Small(Color32[] dots, int width, int height, int size, bool round)
        {
            var small = new Color32[size * size]; float step = Mathf.Max(width, height) / (float)size, left = (size * step - width) / 2, below = (size * step - height) / 2;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float x0 = x * step - left, x1 = x0 + step, y0 = y * step - below, y1 = y0 + step, r = 0, g = 0, b = 0, a = 0;
                for (int v = Mathf.Max(0, Mathf.FloorToInt(y0)); v < height && v < y1; v++) for (int u = Mathf.Max(0, Mathf.FloorToInt(x0)); u < width && u < x1; u++)
                {
                    float part = (Mathf.Min(x1, u + 1) - Mathf.Max(x0, u)) * (Mathf.Min(y1, v + 1) - Mathf.Max(y0, v)); var c = dots[v * width + u]; float k = part * c.a;
                    r += c.r * k; g += c.g * k; b += c.b * k; a += k;
                }
                float all = a / (step * step); if (round) all *= Within(size / 2f - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size / 2f, size / 2f)));
                if (a > 0) small[y * size + x] = new Color32((byte)Mathf.RoundToInt(r / a), (byte)Mathf.RoundToInt(g / a), (byte)Mathf.RoundToInt(b / a), (byte)Mathf.RoundToInt(Mathf.Clamp(all, 0, 255)));
            }
            return small;
        }

        // ---- shapes

        /// <summary>How much of a dot is inside, that many dots away from the edge.</summary>
        private static float Within(float inside) => Mathf.Clamp01(inside + .5f);

        /// <summary>
        /// A shape with a border. inside: how far a point is inside of it, both in dots of the screen, from the middle. k: how many of them one dot of a screen of
        /// 1080 lines is; the width of the border is given in those.
        /// </summary>
        private Sprite Shape(string name, int size, float k, Func<Vector2, float> inside, Color32 fill, Color32 edge, float border = 0, int slices = 0, Func<Vector2, float> also = null)
        {
            string key = $"{name} {size} {k:0.###}"; if (made.TryGetValue(key, out var known) && known != null) return known;
            var dots = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f); float d = inside(p); var c = Color.Lerp(edge, fill, Within(d - border * k)); c.a *= Within(d) * (also == null ? 1 : also(p)); dots[y * size + x] = c;
            }
            return made[key] = sheet.Add("MiniTrack " + key, size, dots, slices);
        }
        private static Func<Vector2, float> Disc(float radius) => p => radius - p.magnitude;
        private static Func<Vector2, float> Rounded(float w, float h, float radius) => p =>
        {
            var q = new Vector2(Mathf.Abs(p.x) - w / 2 + radius, Mathf.Abs(p.y) - h / 2 + radius); return radius - new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude - Mathf.Min(Mathf.Max(q.x, q.y), 0);
        };

        public Sprite Of(Form form, int size, float k)
        {
            switch (form)
            {
                case Form.Card: return Shape("Card", size, k, Rounded(size - 2 * Mathf.RoundToInt(2 * k), size, 4 * k), White, Ink, 1.5f);
                case Form.Growth: return Shape("Growth", size, k, Rounded(size, size, 6 * k), White, Ink, 1.5f);
                case Form.Once: return Shape("Once", size, k, Disc(size / 2f), Paper, Edge, 1.5f);
                default: return Shape("Coin", size, k, Disc(size / 2f), Gold, Edge, 1.5f);
            }
        }
        /// <summary>Around a disc of presence.</summary>
        public Sprite Ring(int size, float k) => Shape("Ring", size, k, Disc(size / 2f), Clear, Ink, 1.5f, also: p => Within(p.magnitude - size / 2f + 1.5f * k));
        /// <summary>Behind what is small at the edge of a space: dark for a number, light for a picture. It gets as wide as it has to.</summary>
        public Sprite Badge(bool dark, int size, float k) => Shape(dark ? "Dark" : "Light", size, k, Disc(size / 2f), dark ? Ink : Paper, dark ? Ink : Edge, dark ? 0 : 1, size / 2 - 1);
        public Sprite Line(float k) => Shape("Line", Mathf.CeilToInt(2 * k) + 2, k, p => k - Mathf.Abs(p.y), Path, Path);
        public Sprite Dash(float k) => Shape("Dash", Mathf.Max(1, Mathf.RoundToInt(2 * k)), k, p => 9, Dashes, Dashes);

        /// <summary>What everything lies on, with its shadow, which reaches this many dots beyond it.</summary>
        public Sprite Board(float k, out int shadow)
        {
            int reach = shadow = Mathf.CeilToInt(5 * k), corner = Mathf.CeilToInt(10 * k), n = 2 * (reach + corner) + 2; string key = $"Board {n} {k:0.###}"; if (made.TryGetValue(key, out var known) && known != null) return known;
            float side = 2 * corner + 2; var body = Rounded(side, side, 8 * k); var dots = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + .5f - n / 2f, y + .5f - n / 2f); float d = body(p), on = Within(d), dark = .45f * Mathf.Pow(Mathf.Clamp01(1 + body(p + new Vector2(0, k)) / reach), 2);
                var c = Color.Lerp(Frame, Paper, Within(d - 2 * k)); c.a = on * (d > 2 * k ? .95f : 1); float a = c.a + dark * (1 - c.a); if (a > 0) c = new Color(c.r * c.a / a, c.g * c.a / a, c.b * c.a / a, a); dots[y * n + x] = c;
            }
            return made[key] = sheet.Add("MiniTrack " + key, n, dots, reach + corner);
        }
        private static readonly Color32 Black = new Color32(0x0c, 0x08, 0x05, 255), Pale = new Color32(0xf4, 0xe6, 0xd3, 255), Coin = new Color32(0xe2, 0xb8, 0x66, 255), Lid = new Color32(0x2f, 0x7f, 0x78, 255);
        /// <summary>The face of the button, like that of the eye above it.</summary>
        public Sprite Button(int size, float k) => Shape("Button", size, k, Rounded(size, size, 9 * k), Pale, Black, 4);
        /// <summary>What is on it: 0 a coin, 1 a card, 2 what is covered.</summary>
        public Sprite Dot(int which, int size, float k) => Shape("Dot" + which, size, k, which == 1 ? Rounded(size, size, 3 * k) : Disc(size / 2f), which == 0 ? Coin : which == 1 ? White : Lid, Black, 1.5f);
        /// <summary>Across it when the strips are away.</summary>
        public Sprite Slash(int size, float k) => Shape("Slash", size, k, p => { float along = Mathf.Abs(p.x + p.y) / 1.414f, off = (p.x - p.y) / 1.414f; return 3.5f * k - new Vector2(Mathf.Max(0, along - size * .4f), off).magnitude; }, Black, Pale, 1.5f);
    }

    /// <summary>One picture that holds all these small ones, so that a strip is drawn at one go.</summary>
    internal sealed class Sheet
    {
        private const int Side = 512; private Texture2D page; private Color32[] dots; private int x, y, tall; private bool changed; private readonly List<UnityEngine.Object> all = new List<UnityEngine.Object>();
        /// <summary>perUnit: as many dots as the canvas takes for one unit of a sprite. So one dot of a picture is one unit of what it is shown in, also at its corners.</summary>
        private readonly float perUnit; public Sheet(float perUnit) => this.perUnit = perUnit;

        /// <summary>slices: how much on each side stays as it is when the picture is made wider.</summary>
        public Sprite Add(string name, int size, Color32[] picture, int slices = 0)
        {
            if (page != null && x + size + 2 > Side) { x = 0; y += tall + 2; tall = 0; }
            if (page == null || y + size + 2 > Side) { Ready(); page = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "MiniTrack", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave }; all.Add(page); dots = new Color32[Side * Side]; x = y = tall = 0; }
            for (int v = 0; v < size; v++) Array.Copy(picture, v * size, dots, (y + 1 + v) * Side + x + 1, size);
            var sprite = Sprite.Create(page, new Rect(x + 1, y + 1, size, size), new Vector2(.5f, .5f), perUnit, 0, SpriteMeshType.FullRect, new Vector4(slices, slices, slices, slices)); sprite.name = name; sprite.hideFlags = HideFlags.HideAndDontSave; all.Add(sprite);
            x += size + 2; tall = Mathf.Max(tall, size); changed = true; return sprite;
        }
        public void Ready() { if (!changed) return; page.SetPixels32(dots); page.Apply(false, false); changed = false; }
        public void Forget() { foreach (var o in all) if (o != null) UnityEngine.Object.Destroy(o); all.Clear(); page = null; changed = false; }
    }
}
