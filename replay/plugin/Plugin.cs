// BepInEx 5 plugin: the games one has finished, in the game's own screens. There is a list of them in the main menu (../history), and each
// can be watched again (this folder). The game itself writes every finished game to EndGame-*.dat (GameSerializer.SaveForFutureStatistics)
// and never reads it again. This plugin only reads those files.
//
// The list
//  - MenuEntry: an explorer with a flag on the mountain to the right of Statistics.
//  - ListScreen: the list. It borrows the scene of the multiplayer menu, because the pictures (boards, spirits, flags, scenarios) are
//    in memory only there and in the scene of a new game. While the list is open nothing of the multiplayer menu itself starts. What it
//    shows of the games is kept in cache/ (RecordStore).
//  - ResultScreen: a click on a game opens the game's own result screen with it.
//
// The replay
//  - A file has a journal of what happened. The answers the players gave are not all in it, so
//    they are found again: at every question the possible answers are tried with the game's rules, and the one after which the journal is
//    the same as the recorded one is right (../Rebuild.cs). The result is a tape: the beginning, the answers, and every phase's start.
//    It is kept in cache/, so that this is done once for every game (Cache).
//  - Playback: the scene of a game with a game that nobody plays. The tape gives the answers. Panel: its buttons. Story: what happens, in
//    words. Aim: what a power is used on.
//  - Guard: keeps the saved game, statistics, achievements and so on out of it.
//  - EndScreen: the button on the result screen.
//  - rules/<version>.rules: the rules of every version of the game from a certain one on, so that an update of the game does not end the
//    games played before (Versions). There is no DLL of the game in them: every file only says what was different in that version from the one
//    after it, and the newest one what is different from the game that is installed (RulesFile). With the rules of the recorded version a shadow
//    of the game plays along, and where the game on the screen does something else, it is put right (Conductor).
//  - Hooks: sees to it that nothing of all this is lost where another plugin has changed the game before.
//  - Limits, Warning: which games cannot be watched again, or not quite as they were, and the sign that says why.
//
// Reports: what is wrong with a replay can be written down in the game and sent, with the record of the game (../../report).
//
// A plugin's own Start, Update and coroutines never run in this game (the object is destroyed when the game starts); everything here
// starts from Harmony patches and runs on objects of the scenes.
using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using ICSharpCode.SharpZipLib.Zip.Compression;
using ICSharpCode.SharpZipLib.Zip.Compression.Streams;
using SpiritIslandReplay.History;

namespace SpiritIslandReplay
{
    [BepInPlugin(Id, "Spirit Island Replay", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "yeshjho.spiritisland.replay", Version = "1.0.0";

        internal static ManualLogSource Log;
        private static int errors;

        private void Awake()
        {
            Log = Logger;
            string here = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            Versions.Folder = Path.Combine(here, "rules");
            RulesFile.Inflate = packed => new InflaterInputStream(packed, new Inflater(true));
            // Unity loads them from there. The second is for the case that somebody else has changed the first one in memory
            Versions.Game = new[] { typeof(Handelabra.SpiritIsland.Engine.Model.Game), typeof(Handelabra.SpiritIsland.View.GameViewController) }.Select(t => t.Assembly.Location).Where(l => !string.IsNullOrEmpty(l)).Select(Path.GetDirectoryName).FirstOrDefault();
            Cache.Folder = RecordStore.Folder = Path.Combine(here, "cache");
            // The list comes first: it changes the buttons of the result screen, and the replay's takes a place that is free then. In both the
            // way in comes last: the entry in the menu would open the real multiplayer menu without the rest of the list, and there is no
            // replay without everything that keeps it apart from the games one plays.
            Part("list", harmony =>
            {
                ListScreen.Patch(harmony);
                ResultScreen.Patch(harmony);
                MenuEntry.Patch(harmony);
                return "The list of finished games is in the main menu.";
            });
            Part("replay", harmony =>
            {
                Guard.Patch(harmony);
                Playback.Patch(harmony);
                EndScreen.Patch(harmony);
                return $"Replays are on the result screen. The running game is version {Versions.Current}.";
            });
            if (SpiritIslandReport.Sender.Known) Part("report", harmony => Reports.Patch(harmony, Version, Config));
            // after everything: nothing of it may get lost in what was changed before
            try { Log.LogInfo("Compiled again: " + string.Join(", ", Hooks.Renew(new Harmony(Id), Id))); }
            catch (Exception e) { Failed("Some changes may be lost", e); }
        }

        /// <summary>When the running game has no place for one of the parts, the other is still there.</summary>
        private static void Part(string name, Func<Harmony, string> patch)
        {
            var harmony = new Harmony(Id + "." + name);
            try { Log.LogInfo(patch(harmony)); }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError($"There is no {name}: {e}");
            }
        }

        internal static void Failed(string what, Exception e)
        {
            if (errors++ < 20) Log.LogError(what + ": " + e);
        }
    }
}
