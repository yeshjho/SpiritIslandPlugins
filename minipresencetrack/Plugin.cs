// BepInEx 5 plugin: beside the portrait of every spirit in a game a small strip with its presence tracks, as they lie on a real table.
//  - Track: how the tracks of a spirit look at the moment. It knows nothing of the screen.
//  - Strip: one of these drawings on the screen. Look: the shapes, the pictures and the numbers in it.
//  - Strips: which spirits have a strip, and where. Switch: the button that shows and hides them all.
//  - A plugin's own Start, Update and coroutines never run in this game (the object is destroyed when the game starts); everything
//    here starts from a Harmony patch and runs on objects of the scene.
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Handelabra.SpiritIsland.View;
using HarmonyLib;

namespace SpiritIslandMiniPresenceTrack
{
    [BepInPlugin(Id, "Spirit Island Mini Presence Track", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "yeshjho.spiritisland.minipresencetrack", Version = "1.0.0";

        internal static ManualLogSource Log;
        /// <summary>Whether the strips are there: the button below the eye.</summary>
        internal static ConfigEntry<bool> Shown;
        private static int errors;

        private void Awake()
        {
            Log = Logger;
            Shown = Config.Bind("Tracks", "Shown", true, "Show the presence tracks of every spirit beside its portrait (the button below the eye)");
            var harmony = new Harmony(Id);
            try { harmony.Patch(AccessTools.DeclaredMethod(typeof(GameViewController), "Start"), postfix: new HarmonyMethod(typeof(Plugin), nameof(Begins))); Log.LogInfo("The spirits show their presence tracks."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("The spirits do not show their presence tracks: " + e); }
        }

        private static void Begins(GameViewController __instance)
        {
            try { __instance.gameObject.AddComponent<Strips>(); } catch (Exception e) { Failed("The presence tracks are not there", e); }
        }

        internal static void Failed(string what, Exception e)
        {
            if (errors++ < 20) Log.LogError(what + ": " + e);
        }
    }
}
