// BepInEx 5 plugin: a die in the lobby that puts a game together, as likely as the player has set it: spirits, map, adversaries and scenario, and if it is wanted
// only of a certain difficulty. In a room it is the one who leads who rolls; the others can look on.
//  - What there is and how it is drawn, without the screen: Facts, Layouts (how boards can lie), Chances (what is set), Situation (what the lobby has), Draw.
//  - The game's side: Lobby reads its screen for new games and changes it. Room: what the players of a room tell each other. Table: all of it together.
//  - The screen: Dice, Window with Aside on the left, Below at the bottom and a Page for each of the four parts, and Result, which shows what has been rolled in front
//    of them. Look, Signs, Parts: what they are made of.
//  - A plugin's own Start, Update and coroutines never run in this game (the object is destroyed when the game starts); everything here starts from a Harmony
//    patch and runs on objects of the scene.
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;

namespace SpiritIslandRandomizer
{
    [BepInPlugin(Id, "Spirit Island Randomizer", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "yeshjho.spiritisland.randomizer", Version = "1.0.0";

        internal static ManualLogSource Log; private static int errors;
        /// <summary>What has been set last, and what has been given a name.</summary>
        internal static ConfigEntry<string> Settings, Saved;
        internal static ConfigEntry<bool> Weights;

        private void Awake()
        {
            Log = Logger; Settings = Config.Bind("Randomizer", "Settings", "", "What is set in the window of the randomizer. Only what is not as it was at first."); Saved = Config.Bind("Randomizer", "Saved", "", "Settings that have been given a name. One after the other: the name, a tab, the settings.");
            Weights = Config.Bind("Randomizer", "Weights", false, "Whether the window shows the weights as well: the numbers that the bars stand for.");
            var harmony = new Harmony(Id);
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(NewGameViewController), "Start"), new HarmonyMethod(typeof(Plugin), nameof(Opens)), new HarmonyMethod(typeof(Plugin), nameof(Begins)));
                harmony.Patch(AccessTools.Method(typeof(MenuController), "_ShouldGoBack"), prefix: new HarmonyMethod(typeof(Plugin), nameof(GoesBack)));
                harmony.Patch(AccessTools.Method(typeof(EffectsHelper), "PlaySpiritEffect", new[] { typeof(string), typeof(string), typeof(bool), typeof(bool) }), prefix: new HarmonyMethod(typeof(Plugin), nameof(Calls))); Log.LogInfo("There is a die in the lobby.");
            }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("There is no die in the lobby: " + e); }
        }

        private static void Opens(NewGameViewController __instance) { try { Lobby.Early(__instance); } catch (Exception e) { Failed("The switches of the expansions cannot be read", e); } }
        private static void Begins(NewGameViewController __instance) { try { Dice.Begin(__instance); } catch (Exception e) { Failed("There is no die in the lobby", e); } }
        /// <summary>The game goes back when Esc comes up, which is not meant for it while the window is there.</summary>
        private static bool GoesBack(ref bool __result) { Window.LetGo(); if (!Window.HasEscape) return true; __result = false; return false; }

        private static bool Calls() => !Lobby.Hushed;

        internal static void Failed(string what, Exception e) { if (errors++ < 20) Log.LogError(what + ": " + e); }
    }
}
