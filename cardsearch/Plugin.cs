// BepInEx 5 plugin: a search bar in the card library, on the tabs with the spirits, the power cards and the other cards, and in a game over
// the window of a deck of power cards.
//  - Search, Query, Index: what is found and in which order. They know nothing of the screen.
//  - Library: where the game's card library is hooked. Shelf: one tab, its tiles and what is seen of them. Deck: the same for the window of a
//    deck in a game.
//  - Bar: what one types in, the list under it and what is beside it. Help: how to search, in the words of Usage. Lines: the small lines under
//    the tiles. Ui: the small parts of all these.
//  - Korean comes from the Korean patch, if it is installed; without it only English is searched. The two do not need each other.
//  - A plugin's own Start, Update and coroutines never run in this game (the object is destroyed when the game starts); everything
//    here starts from Harmony patches and runs on objects of the scene.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SpiritIslandCardSearch
{
    [BepInPlugin(Id, "Spirit Island Card Search", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "yeshjho.spiritisland.cardsearch", Version = "1.1.0";

        internal static ManualLogSource Log;
        /// <summary>The boxes beside the search bar: what else is among the power cards, and whether the aspects are among the spirits.</summary>
        internal static ConfigEntry<bool> Uniques, Innates, Aspects;
        private static int errors;

        private void Awake()
        {
            Log = Logger;
            Uniques = Config.Bind("Power cards", "UniqueCards", false, "Show the unique power cards of the spirits as well (the box beside the search bar)");
            Innates = Config.Bind("Power cards", "InnatePowers", false, "Show the innate powers of the spirits as well (the box beside the search bar)");
            Aspects = Config.Bind("Spirits", "Aspects", false, "Show every aspect behind its spirit, as a tile of its own (the box beside the search bar)");
            // each on its own: when an update of the game breaks one of them the other stays
            Patch("The card library", Id, Library.Patch); Patch("The window of a deck", Id + ".deck", Deck.Patch);
        }

        private static void Patch(string what, string id, Action<Harmony> patch)
        {
            var harmony = new Harmony(id);
            try { patch(harmony); Log.LogInfo(what + " has a search bar."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError(what + " has no search bar: " + e); }
        }

        internal static void Failed(string what, Exception e)
        {
            if (errors++ < 20) Log.LogError(what + ": " + e);
        }

        /// <summary>The texts, with the translation of the Korean patch if that is there.</summary>
        internal static Index NewIndex()
        {
            try
            {
                var patch = AccessTools.TypeByName("SpiritIslandKo.KoPlugin");
                var translator = patch == null ? null : AccessTools.Field(patch, "T")?.GetValue(null);
                if (translator == null) return new Index(null, null);
                var translate = Method(translator, "TranslateShown"); var spell = Method(translator, "SpellIcons");
                // a text without a translation goes into a list of the patch, which is for texts on the screen only
                var miss = AccessTools.Field(translator.GetType(), "OnMiss");
                return new Index(text =>
                {
                    var had = miss?.GetValue(translator); miss?.SetValue(translator, null);
                    try { return translate(text); } finally { miss?.SetValue(translator, had); }
                }, spell);
            }
            catch (Exception e) { Failed("The Korean patch is there, but its translation is not where it was", e); return new Index(null, null); }
        }

        private static Func<string, string> Method(object of, string name) =>
            (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), of, of.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null) ?? throw new MissingMethodException(name));
    }
}
