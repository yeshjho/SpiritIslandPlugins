// The game's card library (CardBrowserViewController) and what is hooked in it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal static class Library
    {
        private static readonly Type Screen = typeof(CardBrowserViewController);
        private static readonly List<Shelf> shelves = new List<Shelf>();

        // the game's own parts
        private static AccessTools.FieldRef<CardBrowserViewController, List<KeyValuePair<string, string>>> pages;
        private static AccessTools.FieldRef<CardBrowserViewController, bool> filtered;
        private static AccessTools.FieldRef<CardBrowserViewController, string> expansion, product;
        private static AccessTools.FieldRef<CardBrowserViewController, SpiritView> spiritView;
        private static AccessTools.FieldRef<CardBrowserViewController, RectTransform> spiritGrid;
        private static AccessTools.FieldRef<CardBrowserViewController, LocationView> others;
        internal static AccessTools.FieldRef<CardBrowserViewController, LocationView> Powers;
        internal static AccessTools.FieldRef<CardBrowserViewController, NewGameSpiritItemView> SpiritTile;
        internal static AccessTools.FieldRef<CardBrowserViewController, FullCardPanel> FullCards;
        internal static AccessTools.FieldRef<NewGameItemView, Button> TileButton;
        private static Action<CardBrowserViewController, int> showPage; private static Action<CardBrowserViewController> resetExpansion;
        private static Func<CardBrowserViewController, bool> hasExpansions; private static Func<CardBrowserViewController, string> expansionTitle;

        private static AccessTools.FieldRef<T, F> Ref<T, F>(string name) => AccessTools.FieldRefAccess<T, F>(AccessTools.Field(typeof(T), name) ?? throw new MissingFieldException(typeof(T).Name, name));
        private static System.Reflection.MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);

        public static void Patch(Harmony harmony)
        {
            pages = Ref<CardBrowserViewController, List<KeyValuePair<string, string>>>("_pages");
            filtered = Ref<CardBrowserViewController, bool>("_filterByExpansion"); expansion = Ref<CardBrowserViewController, string>("_expansion"); product = Ref<CardBrowserViewController, string>("_productID");
            spiritView = Ref<CardBrowserViewController, SpiritView>("SpiritView"); spiritGrid = Ref<CardBrowserViewController, RectTransform>("SpiritIndexItemParent");
            Powers = Ref<CardBrowserViewController, LocationView>("PowerCardsView"); others = Ref<CardBrowserViewController, LocationView>("OtherCardsView");
            SpiritTile = Ref<CardBrowserViewController, NewGameSpiritItemView>("SpiritIndexPrefab"); FullCards = Ref<CardBrowserViewController, FullCardPanel>("FullCardPanel");
            TileButton = Ref<NewGameItemView, Button>("DoNothingButton");
            showPage = AccessTools.MethodDelegate<Action<CardBrowserViewController, int>>(Method(Screen, "ShowPage")); resetExpansion = AccessTools.MethodDelegate<Action<CardBrowserViewController>>(Method(Screen, "ResetExpansionFilterIfNeeded"));
            hasExpansions = AccessTools.MethodDelegate<Func<CardBrowserViewController, bool>>(Method(Screen, "ShouldShowExpansionFilter")); expansionTitle = AccessTools.MethodDelegate<Func<CardBrowserViewController, string>>(Method(Screen, "GetExpansionFilterTitle"));

            harmony.Patch(Method(Screen, "Start"), prefix: new HarmonyMethod(typeof(Library), nameof(Opens)));
            harmony.Patch(Method(Screen, "ShowSpiritsForIndex"), postfix: new HarmonyMethod(typeof(Library), nameof(Spirits)));
            harmony.Patch(Method(Screen, "ShowCards"), postfix: new HarmonyMethod(typeof(Library), nameof(Cards)));
            harmony.Patch(Method(Screen, "ApplyExpansionFilter"), postfix: new HarmonyMethod(typeof(Library), nameof(Filtered)));
            harmony.Patch(Method(Screen, "GetAllowedExpansionsForTab"), postfix: new HarmonyMethod(typeof(Library), nameof(Expansions)));
            harmony.Patch(Method(Screen, "ShowSpirit"), prefix: new HarmonyMethod(typeof(Library), nameof(ShowsSpirit)));
            harmony.Patch(Method(Screen, "AspectToggled"), prefix: new HarmonyMethod(typeof(Library), nameof(TogglesAspect)));
            harmony.Patch(Method(typeof(MenuController), "_ShouldGoBack"), prefix: new HarmonyMethod(typeof(Library), nameof(GoesBack)));
        }

        // Before anything is shown: the first tab fills itself from Start on
        private static void Opens(CardBrowserViewController __instance)
        {
            try
            {
                shelves.Clear(); wanted = null;
                var index = Plugin.NewIndex();
                // of a single product there is no page with all spirits
                if (product(__instance) == null) shelves.Add(Shelf.Create(__instance, index, spiritGrid(__instance), Condition.OfSpirits));
                shelves.Add(Shelf.Create(__instance, index, (RectTransform)Powers(__instance).CardParent, Condition.OfPowers));
                shelves.Add(Shelf.Create(__instance, index, (RectTransform)others(__instance).CardParent, Condition.OfOthers));
            }
            catch (Exception e) { Plugin.Failed("The card library stays without a search bar", e); foreach (var s in shelves.Where(s => s != null)) UnityEngine.Object.Destroy(s.gameObject); shelves.Clear(); }
        }

        private static Shelf Of(Transform grid) => shelves.FirstOrDefault(s => s != null && s.Grid == grid);

        private static void Spirits(CardBrowserViewController __instance, ref IEnumerator __result) => __result = Filling(__result, Of(spiritGrid(__instance)));
        private static void Cards(LocationView locationView, ref IEnumerator __result) => __result = Filling(__result, Of(locationView.CardParent));

        /// <summary>The game fills a tab over many frames, and only once.</summary>
        private static IEnumerator Filling(IEnumerator game, Shelf shelf)
        {
            bool first = shelf != null && shelf.Fills();
            while (game.MoveNext()) yield return game.Current;
            if (first && shelf != null) shelf.Filled();
        }

        /// <summary>A library goes with all its tabs, but Unity says so only to those that were opened.</summary>
        public static void Forget(Shelf shelf) { if (shelves.Contains(shelf)) shelves.Clear(); }

        private static void Filtered() { foreach (var s in shelves) if (s != null) s.Refresh(); }

        /// <summary>The game's button for the expansions, which goes on working in a search.</summary>
        public static bool Hides(CardBrowserViewController screen, string of) => filtered(screen) && (expansion(screen) ?? "CoreGame") != (of ?? "CoreGame");

        /// <summary>The unique cards and innate powers are of more expansions than the cards of the decks.</summary>
        private static void Expansions(CardBrowserViewController __instance, ref string[] __result)
        {
            if (__result != null && Powers(__instance).gameObject.activeSelf && (Plugin.Uniques.Value || Plugin.Innates.Value)) __result = DLCManager.ProductsWithSpirits;
        }

        /// <summary>Without them the button may stand on an expansion that has nothing in the tab.</summary>
        public static void CheckExpansion(CardBrowserViewController screen) { resetExpansion(screen); screen.NavigationBar.SetRightButtonVisible(hasExpansions(screen), expansionTitle(screen)); }

        /// <summary>The spirits of this library, without and with their aspects. One for a single product has pages for the aspects that come with it.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Owners(CardBrowserViewController screen)
        {
            foreach (var spirit in pages(screen).Where(p => p.Key == "Spirit" && p.Value != null).Select(p => p.Value))
            {
                int cut = spirit.IndexOf('_');
                if (cut >= 0) { yield return new KeyValuePair<string, string>(spirit.Substring(0, cut), spirit.Substring(cut + 1)); continue; }
                yield return new KeyValuePair<string, string>(spirit, null);
                if (product(screen) == null) foreach (var aspect in DLCHelper.GetAllPlayableAspectsForSpirit(spirit)) yield return new KeyValuePair<string, string>(spirit, aspect);
            }
        }

        // ---- opening a spirit

        private static string wanted;                                // the aspect of the tile that was clicked

        /// <summary>The game goes by the place of a tile, which a search changes.</summary>
        public static void Open(CardBrowserViewController screen, string spirit, string aspect)
        {
            int page = pages(screen).FindIndex(p => p.Key == "Spirit" && p.Value == spirit);
            if (page < 0) return;
            spiritView(screen).MainImageBack.sprite = null;
            wanted = aspect;
            try { showPage(screen, page); } finally { wanted = null; }
        }

        private static void ShowsSpirit(string identifier, ref string aspect) { if (wanted != null && identifier != null && aspect == null) aspect = wanted; }

        /// <summary>An innate power opens the board of its spirit over the power cards. When its aspect is changed there, the game would go to the page of the spirit.</summary>
        private static bool TogglesAspect(CardBrowserViewController __instance) => !Powers(__instance).gameObject.activeSelf;

        // ---- Esc closes the help or leaves the search bar first, and only then the library

        private static bool GoesBack(ref bool __result)
        {
            if (!shelves.Any(s => s != null && s.Bar.KeepsEscape)) return true;
            __result = false; return false;
        }
    }
}
