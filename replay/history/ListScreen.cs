using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandReplay.History
{
    /// <summary>The list of finished games, in the scene of the multiplayer menu.</summary>
    internal class ListScreen : MonoBehaviour
    {
        public const string Scene = "MultiplayerMenu";

        private const float Gap = 18f, Side = 34f, ScrollbarWidth = 16f;
        private const float Flowers = 27f, Top = 12f;                        // what hangs from the bar above; between the filters and the first games

        public static string Title => Words.Of("게임 기록", "Game History");

        /// <summary>The list is open or about to open: the scene shows it instead of the multiplayer menu.</summary>
        public static bool Active;

        // where the list was when it was left, for coming back from a result screen
        private static float scrolled;

        /// <summary>From the main menu it opens with all games and the newest first.</summary>
        public static void Fresh() { scrolled = 0f; Filters.Forget(); }

        private readonly RecordStore store = new RecordStore();
        private readonly List<RecordStore.Item> shown = new List<RecordStore.Item>();                        // what the filters leave
        private readonly Dictionary<RecordStore.Item, int> places = new Dictionary<RecordStore.Item, int>(); // where in it
        private readonly Dictionary<RecordStore.Item, Cell> cells = new Dictionary<RecordStore.Item, Cell>();
        private Pictures pictures;
        private Filters filters;                                             // null when the game has no dropdown for them any more
        private ScrollRect scroll;
        private RectTransform head, band;                                    // behind the filters; a line of text across the list
        private TextMeshProUGUI note, count;
        private int columns = 1;
        private bool opening, reading, empty;
        private float shownWidth = -1f, noteUntil;

        // ---- instead of the multiplayer menu

        public static void Patch(Harmony harmony)
        {
            HarmonyMethod Prefix(string name) => new HarmonyMethod(typeof(ListScreen), name);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MultiplayerMenuViewController), "Awake"), prefix: Prefix(nameof(BeforeMenuAwake)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MultiplayerManager), "Awake"), prefix: Prefix(nameof(BeforeManagerAwake)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CustomURLHelper), "ActOnURL"), prefix: Prefix(nameof(BeforeActOnURL)), postfix: Prefix(nameof(AfterActOnURL)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(AnalyticsHelper), "LogScreenVisit"), prefix: Prefix(nameof(BeforeLogScreenVisit)));
        }

        // no client for the multiplayer server
        private static bool BeforeManagerAwake(MultiplayerManager __instance)
        {
            if (!Active) return true;
            __instance.gameObject.SetActive(false);
            Destroy(__instance.gameObject);
            return false;
        }

        // the view controller does not start, connect or update
        private static bool BeforeMenuAwake(MultiplayerMenuViewController __instance)
        {
            if (!Active) return true;
            __instance.enabled = false;
            try { Build(__instance); }
            catch (Exception e) { Plugin.Failed("The list could not be built", e); }
            return false;
        }

        // the visit is not one to the multiplayer menu
        private static bool BeforeLogScreenVisit() => !Active;

        // an invitation to a multiplayer game was accepted (Discord, link) while the list is open: the real multiplayer menu takes over
        private static void BeforeActOnURL(string url, out bool __state)
        {
            bool join = Active && url != null && url.Contains("join");
            __state = join && MenuController.TopViewController == Scene;
            if (join) Active = false;
        }

        private static void AfterActOnURL(bool __state)
        {
            if (__state && MenuController.TopViewController == Scene) MenuController.PopToViewController(Scene);
        }

        // ---- the screen

        internal static T Field<T>(object of, string name) where T : class
        {
            var field = AccessTools.Field(of.GetType(), name) ?? throw new MissingFieldException(of.GetType().Name, name);
            return field.GetValue(of) as T;
        }

        private static void Build(MultiplayerMenuViewController menu)
        {
            var panel = Field<GameObject>(menu, "ConnectedPanel").transform.parent;
            foreach (Transform child in panel) child.gameObject.SetActive(false);
            var bar = panel.parent.GetComponentInChildren<NavigationBar>(true);
            if (bar != null)
            {
                bar.Title = Title;                                           // shown by its Start
                var symbol = bar.transform.Find("Symbol")?.GetComponent<Image>();
                if (symbol != null) symbol.gameObject.SetActive(false);      // that of the multiplayer menu
            }
            Field<PlayerMarker>(menu, "PlayerMarker").gameObject.SetActive(false);

            // without this the way back would be missing if anything below fails
            var root = Cell.Child("Game History", panel, typeof(Image));
            Cell.Stretch(root);
            var screen = root.gameObject.AddComponent<ListScreen>();
            screen.pictures = new Pictures(menu, panel.root);
            var sea = root.GetComponent<Image>();
            screen.pictures.Sea(sea, 1.7f);
            sea.color = new Color(0.6f, 0.68f, 0.8f);

            var viewport = Cell.Child("Viewport", root, typeof(RectMask2D), typeof(Image));
            Cell.Stretch(viewport);
            viewport.GetComponent<Image>().color = Color.clear;              // catches the pointer between the cells
            var content = Cell.Child("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var scroll = screen.scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;

            screen.head = Cell.Child("Head", root, typeof(Image));
            screen.head.anchorMin = new Vector2(0f, 1f); screen.head.anchorMax = Vector2.one; screen.head.pivot = new Vector2(0.5f, 1f);
            screen.head.GetComponent<Image>().color = new Color(0.05f, 0.12f, 0.24f, 0.55f);
            var dropdown = Field<TMP_Dropdown>(menu, "QuickPlaySpiritDropdown");
            try
            {
                var row = Cell.Child("Filters", screen.head);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1f); row.anchoredPosition = new Vector2(0f, -Flowers);
                screen.filters = Filters.Create(row, dropdown, screen.pictures, () => screen.store.Items.Where(i => i.Record != null).Select(i => i.Record));
                screen.filters.Changed = () => { scroll.StopMovement(); content.anchoredPosition = Vector2.zero; screen.Select(); };
            }
            catch (Exception e) { Plugin.Failed("There are no filters above the list", e); screen.filters = null; Filters.Forget(); foreach (Transform part in screen.head) part.gameObject.SetActive(false); }
            if (bar != null)
            {
                screen.count = screen.pictures.Text(bar.transform, 19f, Color.white, TextAlignmentOptions.MidlineRight);
                var place = screen.count.rectTransform;
                place.anchorMin = place.anchorMax = place.pivot = new Vector2(1f, 0.5f);
                place.sizeDelta = new Vector2(320f, 40f); place.anchoredPosition = new Vector2(-Side, 0f);
            }

            var original = dropdown?.template?.GetComponent<ScrollRect>()?.verticalScrollbar;
            if (original != null)
            {
                var slider = Instantiate(original, root);
                slider.name = "Scrollbar";
                slider.onValueChanged = new Scrollbar.ScrollEvent();
                var place = (RectTransform)slider.transform;
                place.anchorMin = new Vector2(1f, 0f); place.anchorMax = Vector2.one; place.pivot = new Vector2(1f, 0.5f);
                place.sizeDelta = new Vector2(ScrollbarWidth, -20f); place.anchoredPosition = new Vector2(-4f, -8f);
                scroll.verticalScrollbar = slider;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }

            screen.band = Cell.Child("Note", root, typeof(Image));
            screen.band.anchorMin = new Vector2(0f, 0.5f); screen.band.anchorMax = new Vector2(1f, 0.5f);
            screen.band.sizeDelta = new Vector2(0f, 72f); screen.band.anchoredPosition = Vector2.zero;
            screen.band.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
            screen.band.GetComponent<Image>().raycastTarget = false;
            screen.note = screen.pictures.Text(screen.band, 24f, Color.white, TextAlignmentOptions.Center);
            Cell.Stretch(screen.note.rectTransform);
            screen.band.gameObject.SetActive(false);
        }

        private IEnumerator Start()
        {
            ResultScreen.Forget();
            try { store.Load(); }
            catch (Exception e) { Plugin.Failed("The list of files", e); }
            reading = store.Items.Any(i => i.Record == null);
            filters?.Fill();
            Canvas.ForceUpdateCanvases();
            Select();
            scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(scrolled, 0f, Mathf.Max(0f, scroll.content.sizeDelta.y - scroll.viewport.rect.height)));
            yield return null;
            // what is on the screen comes first, because the newest games do
            int read = 0;
            for (int i = 0; i < store.Items.Count; i++)
            {
                var item = store.Items[i];
                if (item.Record != null) continue;
                while (opening) yield return null;
                bool stays = store.Read(item), there = cells.TryGetValue(item, out var cell);
                if (stays && there) cell.Show(item, pictures);
                if (!stays) i--;
                if (!stays && there) { Destroy(cell.gameObject); cells.Remove(item); }
                filters?.Stale();
                if (!stays || Filters.On) Select(); else Tell();
                if (++read % 25 == 0) store.Save();
                yield return null;
            }
            reading = false;
            Tell();
            store.Save();
        }

        /// <summary>Which games are there, and in what places.</summary>
        private void Select()
        {
            shown.Clear(); places.Clear();
            foreach (var item in store.Items)
            {
                if (filters != null && !filters.Leave(item)) continue;
                places[item] = shown.Count;
                shown.Add(item);
            }
            Arrange();
            ShowCells();
            Tell();
        }

        /// <summary>How many games there are, and why there is none.</summary>
        private void Tell()
        {
            if (count != null)
            {
                int won = shown.Count(i => i.Record != null && i.Record.Won), lost = shown.Count(i => i.Record != null && !i.Record.Won);
                count.text = shown.Count == 0 ? "" : Words.Of($"{shown.Count}판 · {won}승 {lost}패", $"{shown.Count} {(shown.Count == 1 ? "game" : "games")} · {won} won, {lost} lost");
            }
            if (opening || !empty && shown.Count > 0) return;
            empty = shown.Count == 0;
            if (!empty) band.gameObject.SetActive(false);
            else Note(store.Items.Count == 0 ? Words.Of("끝까지 한 게임이 아직 없습니다.", "No finished games yet.") : reading ? Words.Of("읽는 중...", "Reading...") : Words.Of("고른 것에 맞는 게임이 없습니다.", "No games match these filters."), float.MaxValue);
        }

        private void Update()
        {
            if (scroll.viewport.rect.width != shownWidth) Arrange();
            ShowCells();
            scrolled = scroll.content.anchoredPosition.y;                    // for the next time. When this screen goes away, the list may be gone before it is told
            if (band.gameObject.activeSelf && Time.unscaledTime > noteUntil) band.gameObject.SetActive(false);
        }

        /// <summary>As many columns as fit; a new row only when the window becomes narrower than usual.</summary>
        private void Arrange()
        {
            shownWidth = scroll.viewport.rect.width;
            columns = Mathf.Max(1, Mathf.FloorToInt((shownWidth - 2 * Side + Gap) / (Cell.Width + Gap)));
            float above = Flowers;
            if (filters != null) above += filters.Arrange(Mathf.Min(shownWidth - 2 * Side, 4 * Cell.Width + 3 * Gap)) + 8f;
            head.sizeDelta = new Vector2(0f, above);
            scroll.viewport.offsetMax = new Vector2(0f, -above);
            if (scroll.verticalScrollbar != null)
            {
                var slider = (RectTransform)scroll.verticalScrollbar.transform;
                slider.offsetMax = new Vector2(slider.offsetMax.x, -above - 4f);
            }
            int rows = (shown.Count + columns - 1) / columns;
            scroll.content.sizeDelta = new Vector2(0f, Top + rows * (Cell.Height + Gap));
            foreach (var cell in cells) if (places.TryGetValue(cell.Key, out int at)) Place(cell.Value, at);
        }

        private void Place(Cell cell, int index)
        {
            float width = columns * Cell.Width + (columns - 1) * Gap;
            cell.Place.anchoredPosition = new Vector2(-width / 2f + (index % columns) * (Cell.Width + Gap), -Top - (index / columns) * (Cell.Height + Gap));
        }

        /// <summary>Cells are made when they come into view, and only those in view are drawn.</summary>
        private void ShowCells()
        {
            float top = scroll.content.anchoredPosition.y, bottom = top + scroll.viewport.rect.height, row = Cell.Height + Gap;
            int first = Mathf.Max(0, Mathf.FloorToInt((top - Top) / row)) * columns;
            int last = Mathf.Min(shown.Count, (Mathf.FloorToInt((bottom - Top) / row) + 1) * columns);
            foreach (var cell in cells)
            {
                bool visible = places.TryGetValue(cell.Key, out int at) && at >= first && at < last;
                if (cell.Value.gameObject.activeSelf != visible) cell.Value.gameObject.SetActive(visible);
            }
            for (int i = first; i < last; i++)
            {
                if (cells.ContainsKey(shown[i])) continue;
                var cell = cells[shown[i]] = Cell.Create(scroll.content, pictures, Clicked);
                Place(cell, i);
                cell.Show(shown[i], pictures);
            }
        }

        private void Clicked(RecordStore.Item item)
        {
            if (item.Record != null && !opening) StartCoroutine(Open(item));
        }

        private IEnumerator Open(RecordStore.Item item)
        {
            opening = true;
            Note(Words.Of("불러오는 중...", "Loading..."), float.MaxValue);
            yield return null;                                               // reading holds up the game, so the note has to be drawn first
            yield return null;
            if (ResultScreen.Open(item.Record)) yield break;
            opening = false;
            Note(Words.Of("이 기록은 지금 버전의 게임에서 열 수 없습니다.", "This version of the game cannot open this record."), Time.unscaledTime + 3f);
        }

        private void Note(string text, float until)
        {
            note.text = text;
            band.SetAsLastSibling();
            band.gameObject.SetActive(true);
            noteUntil = until;
        }

        private void OnDestroy()
        {
            store.Save();
            pictures?.Clear();
        }
    }
}
