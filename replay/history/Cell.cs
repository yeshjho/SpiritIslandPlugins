using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace SpiritIslandReplay.History
{
    /// <summary>The game's own pictures and fonts that the list uses.</summary>
    internal class Pictures
    {
        private readonly SpriteAtlas atlas, flowers;                         // boards, spirits, flags of adversaries, scenarios; the flowers of the spirits
        private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Image> scene = new Dictionary<string, Image>();
        private readonly TextMeshProUGUI text;

        public Pictures(MultiplayerMenuViewController menu, Transform canvas)
        {
            var entry = Get<MonoBehaviour>(menu, "GameListEntryPrefab");
            atlas = Get<SpriteAtlas>(Get<MonoBehaviour>(entry, "BoardViewPrefab"), "MainImageAtlas");
            flowers = Get<SpriteAtlas>(menu, "SpiritSpriteAtlas");
            text = Get<TextMeshProUGUI>(menu, "StatusLabel");
            foreach (var image in canvas.GetComponentsInChildren<Image>(true))
                if (image.sprite != null && !scene.ContainsKey(image.sprite.name)) scene[image.sprite.name] = image;
        }

        private static T Get<T>(object of, string name) where T : class =>
            AccessTools.Field(of.GetType(), name)?.GetValue(of) as T ?? throw new MissingFieldException(of.GetType().Name, name);

        public Sprite Get(string name) => Get(atlas, name);
        public Sprite Flower(string spirit) => Get(flowers, "Flower_" + spirit);

        private Sprite Get(SpriteAtlas of, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!sprites.TryGetValue(name, out var sprite)) sprites[name] = sprite = of.GetSprite(name);
            return sprite;
        }

        /// <summary>The picture of an aspect, or that of the spirit in the color the game gives an aspect without a picture of its own.</summary>
        public Sprite Spirit(SpiritEntry spirit, out Color color)
        {
            color = Color.white;
            if (spirit.Aspect == null) return Get(spirit.Id);
            var name = spirit.Id + "_" + spirit.Aspect;
            if (GameConstants.AspectsWithTemporaryArt.TryGetValue(name, out var tint)) { color = tint; return Get(spirit.Id); }
            var sprite = Get(name);
            return sprite != null ? sprite : Get(spirit.Id);
        }

        public Sprite OfScene(string name) => scene.TryGetValue(name, out var image) ? image.sprite : null;

        /// <summary>Tiles of the sea. multiplier: how many times smaller than in the multiplayer menu.</summary>
        public void Sea(Image image, float multiplier)
        {
            image.sprite = OfScene("BackgroundBalanced");
            image.type = Image.Type.Tiled;
            image.pixelsPerUnitMultiplier = multiplier;
        }

        public TextMeshProUGUI Text(Transform parent, float size, Color color, TextAlignmentOptions alignment)
        {
            var label = UnityEngine.Object.Instantiate(text, parent);
            label.name = "Label";
            label.gameObject.SetActive(true);
            label.text = "";
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>An atlas makes a new sprite every time it is asked for one.</summary>
        public void Clear()
        {
            foreach (var sprite in sprites.Values) if (sprite != null) UnityEngine.Object.Destroy(sprite);
            sprites.Clear();
        }
    }

    /// <summary>
    /// One game: its island as it was laid out, each spirit on the board it started on, the flags of the adversaries with their levels and
    /// the scenario; below it the result.
    /// </summary>
    internal class Cell : MonoBehaviour
    {
        public const float Width = 310f, Height = 250f;
        private const float Border = 8f, SceneHeight = 176f, SceneWidth = Width - 2 * Border;
        private const float SpiritSize = 104f, FlagWidth = 52f, FlagHeight = 35f, FlagArea = 30f;

        private static readonly Color Dark = new Color32(45, 30, 15, 255), Soft = new Color32(96, 74, 48, 255), Outline = new Color32(80, 48, 24, 255),
            Win = new Color32(28, 92, 40, 255), Loss = new Color32(150, 24, 20, 255), LostSea = new Color(0.62f, 0.66f, 0.74f);

        private RectTransform scene;
        private Image sea;
        private TextMeshProUGUI result, facts, score, date, players, waiting;
        private RecordStore.Item item;
        private Warning warning;

        public RectTransform Place => (RectTransform)transform;
        public Record Shown => item?.Record;

        public static Cell Create(Transform parent, Pictures pictures, Action<RecordStore.Item> clicked)
        {
            var place = Child("Game", parent, typeof(Image), typeof(Button), typeof(PointerSFX));
            place.anchorMin = place.anchorMax = new Vector2(0.5f, 1f);
            place.pivot = new Vector2(0f, 1f);
            place.sizeDelta = new Vector2(Width, Height);
            var cell = place.gameObject.AddComponent<Cell>();

            var frame = place.GetComponent<Image>();
            frame.sprite = pictures.OfScene("ButtonRoundedCornersBrownOutline");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 7.5f;
            var button = place.GetComponent<Button>();
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.9f, 0.66f);
            colors.pressedColor = new Color(0.86f, 0.74f, 0.52f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { if (cell.item != null) clicked(cell.item); });
            place.GetComponent<PointerSFX>().PlayPointerEnterEffect = false;

            var outline = Child("Outline", place, typeof(Image));
            Box(outline, Border - 1.5f, Border - 1.5f, SceneWidth + 3f, SceneHeight + 3f);
            outline.GetComponent<Image>().color = Outline;
            outline.GetComponent<Image>().raycastTarget = false;
            cell.scene = Child("Scene", place, typeof(Image), typeof(RectMask2D));
            Box(cell.scene, Border, Border, SceneWidth, SceneHeight);
            cell.sea = cell.scene.GetComponent<Image>();
            cell.sea.raycastTarget = false;
            pictures.Sea(cell.sea, 3.4f);

            float first = Border + SceneHeight + 6f, second = first + 28f;
            bool korean = Words.Korean;                                      // the English words are longer
            cell.result = Line(pictures, place, 18f, first, korean ? 60f : 74f, 28f, korean ? 23f : 20f, TextAlignmentOptions.MidlineLeft, Dark);
            cell.facts = Line(pictures, place, korean ? 74f : 90f, first + 1f, 150f, 28f, korean ? 16f : 14f, TextAlignmentOptions.MidlineLeft, Soft);
            cell.score = Line(pictures, place, Width - 18f - 80f, first, 80f, 28f, korean ? 20f : 17f, TextAlignmentOptions.MidlineRight, Dark);
            cell.date = Line(pictures, place, 18f, second, 120f, 20f, 14f, TextAlignmentOptions.MidlineLeft, Soft);
            // cut off where it is too long; high enough that no font makes TextMesh Pro cut off the line itself
            cell.players = Line(pictures, place, 138f, second - 10f, Width - 18f - 138f, 40f, 14f, TextAlignmentOptions.MidlineRight, Soft);
            cell.players.overflowMode = TextOverflowModes.Ellipsis;
            cell.waiting = pictures.Text(cell.scene, 18f, Color.white, TextAlignmentOptions.Center);
            Stretch(cell.waiting.rectTransform);
            // the flags are at the right and the scenario is at the bottom
            cell.warning = Warning.Create(place, new Vector2(0f, 1f), new Vector2(Border + 21f, -Border - 21f), 34f);
            cell.warning.Show(Limit.None, null);
            return cell;
        }

        public void Show(RecordStore.Item shown, Pictures pictures)
        {
            item = shown;
            var record = shown.Record;
            date.text = shown.Date.ToString(Words.Of("yyyy.MM.dd HH:mm", "yyyy-MM-dd HH:mm"));
            waiting.gameObject.SetActive(record == null);
            string why = null;
            warning.Show(record == null ? Limit.None : Limits.Of(record, out why), why);
            if (record == null) { waiting.text = shown.Unreadable ? Words.Of("읽을 수 없는 기록입니다.", "This record cannot be read.") : Words.Of("읽는 중...", "Reading..."); return; }

            result.text = record.Won ? Words.Of("승리", "Victory") : Words.Of("패배", "Defeat");
            result.color = record.Won ? Win : Loss;
            facts.text = Words.Of($"난이도 {record.Difficulty} · {record.Turn}턴", $"Difficulty {record.Difficulty} · Turn {record.Turn}");
            score.text = record.Score + Words.Of("점", " pts");
            players.text = string.Join(", ", record.Spirits.Select(s => s.Player).Where(p => !string.IsNullOrEmpty(p)).Distinct());
            sea.color = record.Won ? Color.white : LostSea;
            try { Draw(record, pictures); }
            catch (Exception e) { Plugin.Failed("The picture of " + record.File, e); }
        }

        private void Draw(Record record, Pictures pictures)
        {
            Layout.Size(record.Boards, out float width, out float height);
            // the flags are on the right and the scenario is on the left, so the island makes room for them
            float right = record.Adversaries.Count > 0 ? FlagArea : 0f, left = record.Scenario != null ? FlagArea : 0f;
            float scale = Mathf.Min((SceneWidth - 20f - right - left) / width, (SceneHeight - 14f) / height, 1.15f);
            var middle = new Vector2((left - right) / 2f, 0f);
            var places = new Dictionary<string, Vector2>();
            foreach (var board in record.Boards)
            {
                var at = middle + new Vector2(board.X, board.Y) * scale;
                places[board.Id] = at;
                var image = Picture("Board " + board.Id, pictures.Get(board.Id), at, Layout.BoardWidth * scale, Layout.BoardHeight * scale);
                if (image == null) continue;
                image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, board.Angle);
                if (board.Gone) image.color = new Color(1f, 1f, 1f, 0.3f);
            }
            for (int i = 0; i < record.Spirits.Count; i++)
            {
                var spirit = record.Spirits[i];
                if (spirit.Board == null || !places.TryGetValue(spirit.Board, out var at))
                {
                    if (i >= record.Boards.Count) continue;
                    at = places[record.Boards[i].Id];
                }
                var sprite = pictures.Spirit(spirit, out var color);
                var image = Picture("Spirit " + spirit.Id, sprite, at, SpiritSize * scale, SpiritSize * scale);
                if (image != null) image.color = color;
            }
            for (int i = 0; i < record.Adversaries.Count; i++)
            {
                var nation = record.Adversaries[i];
                var at = new Vector2(SceneWidth / 2f - 6f - FlagWidth / 2f, SceneHeight / 2f - 6f - FlagHeight / 2f - i * (FlagHeight + 5f));
                Picture("Adversary " + nation.Id, pictures.Get(nation.Id), at, FlagWidth, FlagHeight);
                if (!nation.Level.HasValue) continue;
                var corner = at + new Vector2(-FlagWidth / 2f + 1f, -FlagHeight / 2f + 4f);
                Picture("Level", pictures.Get("ButtonAdversaryBlank"), corner, 23f, 23f);
                var level = pictures.Text(scene, 14f, Dark, TextAlignmentOptions.Center);
                Middle(level.rectTransform, corner, 23f, 23f);
                level.text = nation.Level.Value.ToString();
            }
            if (record.Scenario != null)
                Picture("Scenario " + record.Scenario, pictures.Get(record.Scenario), new Vector2(-SceneWidth / 2f + 31f, -SceneHeight / 2f + 37f), 52f, 66f);
        }

        private Image Picture(string name, Sprite sprite, Vector2 at, float width, float height)
        {
            if (sprite == null) return null;
            var image = Child(name, scene, typeof(Image)).GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            Middle(image.rectTransform, at, width, height);
            return image;
        }

        // ---- placing

        private static TextMeshProUGUI Line(Pictures pictures, Transform parent, float left, float top, float width, float height, float size, TextAlignmentOptions alignment, Color color)
        {
            var label = pictures.Text(parent, size, color, alignment);
            Box(label.rectTransform, left, top, width, height);
            return label;
        }

        public static RectTransform Child(string name, Transform parent, params Type[] components)
        {
            var child = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray()) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        public static void Stretch(RectTransform place)
        {
            place.anchorMin = Vector2.zero; place.anchorMax = Vector2.one; place.pivot = new Vector2(0.5f, 0.5f);
            place.offsetMin = place.offsetMax = Vector2.zero;
        }

        /// <summary>From the top left corner.</summary>
        private static void Box(RectTransform place, float left, float top, float width, float height)
        {
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0f, 1f);
            place.sizeDelta = new Vector2(width, height); place.anchoredPosition = new Vector2(left, -top);
        }

        private static void Middle(RectTransform place, Vector2 at, float width, float height)
        {
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
            place.sizeDelta = new Vector2(width, height); place.anchoredPosition = at;
        }
    }
}
