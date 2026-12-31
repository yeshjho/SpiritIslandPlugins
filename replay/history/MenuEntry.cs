using System;
using System.IO;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandReplay.History
{
    /// <summary>
    /// In the main menu every entry is a land with an explorer who holds a flag. Ships bring the explorers to some of the lands and each
    /// explorer goes on to the next one (MainMenuButton.NextButton): New Game, Quick Play, Statistics. This entry comes after Statistics,
    /// so the game itself brings the explorer, plants the flag, and shows it at once when there are no animations.
    /// </summary>
    internal static class MenuEntry
    {
        private const string Land = "7";                 // the mountain of board B

        // from the middle of the board
        private static readonly Vector2 ExplorerPosition = new Vector2(180f, -61f), SymbolPosition = new Vector2(128f, -199f);
        private const float SymbolSize = 100f;

        private static Sprite symbol;

        public static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MainMenuViewController), "Start"), prefix: new HarmonyMethod(typeof(MenuEntry), nameof(BeforeStart)));
        }

        // before the ships are made
        private static void BeforeStart(MainMenuViewController __instance)
        {
            ListScreen.Active = false;
            try { Add(__instance.StatisticsButton); }
            catch (Exception e) { Plugin.Failed("The entry in the main menu could not be added", e); }
        }

        private static void Add(MainMenuButton statistics)
        {
            var land = statistics.transform.parent.Find(Land);
            if (land == null || land.GetComponent<MainMenuButton>() != null) { Plugin.Log.LogWarning("The land for the entry was not found, or it is taken."); return; }
            var button = land.GetComponent<Button>();

            var target = new GameObject("Button Target", typeof(RectTransform)).GetComponent<RectTransform>();
            Put(target, land, ExplorerPosition, 100f);

            var picture = new GameObject("Symbol", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Put(picture.rectTransform, land, SymbolPosition, SymbolSize);
            picture.sprite = Symbol;
            picture.preserveAspect = true;
            picture.raycastTarget = false;

            var entry = land.gameObject.AddComponent<MainMenuButton>();
            entry.Title = ListScreen.Title;
            entry.ButtonTarget = target;
            entry.SymbolImage = picture;

            // the lands without an entry pass their clicks on to the rules engine, which is not there
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Open);
            button.interactable = true;
            var sound = land.gameObject.AddComponent<PointerSFX>();
            var statisticsSound = statistics.GetComponent<PointerSFX>();
            if (statisticsSound != null) { sound.PlayPointerDownEffect = statisticsSound.PlayPointerDownEffect; sound.PlayPointerEnterEffect = statisticsSound.PlayPointerEnterEffect; }

            var last = statistics;
            while (last.NextButton != null) last = last.NextButton;
            last.NextButton = entry;
        }

        private static void Put(RectTransform what, Transform land, Vector2 position, float size)
        {
            what.SetParent(land, false);
            what.anchorMin = what.anchorMax = what.pivot = new Vector2(0.5f, 0.5f);
            what.sizeDelta = new Vector2(size, size);
            what.anchoredPosition = position;
        }

        private static void Open()
        {
            ListScreen.Active = true;
            ListScreen.Fresh();
            MenuController.PushViewController(ListScreen.Scene);
        }

        internal static Sprite Symbol
        {
            get
            {
                if (symbol != null) return symbol;
                using (var stream = typeof(MenuEntry).Assembly.GetManifestResourceStream("symbol.png"))
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    texture.LoadImage(bytes.ToArray(), true);
                    symbol = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                    symbol.hideFlags = HideFlags.HideAndDontSave;
                }
                return symbol;
            }
        }
    }
}
