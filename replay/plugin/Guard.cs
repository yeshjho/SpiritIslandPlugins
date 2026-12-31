using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;

namespace SpiritIslandReplay
{
    /// <summary>
    /// While a replay is on the screen the game must not know it as a game that is being played: the saved game that can be continued, the
    /// files to undo with, the finished games, statistics, achievements, Steam's timeline and Discord stay as they are. If one of these
    /// methods is not in the game any more, Patch throws and there are no replays.
    /// </summary>
    internal static class Guard
    {
        /// <summary>From the button on the result screen until the game screen is gone.</summary>
        public static bool Active;
        /// <summary>Back on the result screen after a replay: this game has not just ended.</summary>
        public static bool Returning;

        public static void Patch(Harmony harmony)
        {
            var files = Of(typeof(GameSerializer));

            // everything that writes, by name and by what it does
            Need(files, "SaveForContinue", "RemoveContinue", "RemoveUndoFiles", "CopyNextUndoFile", "WriteBytes", "DeleteSaveFilename", "SaveForFutureStatistics", "SaveObjectToPath", "CleanupUndoFilesIfNecessary", "RecordUndoFile", "RecordJournalUndoFile");
            string[] words = { "Save", "Write", "Record", "Copy", "Remove", "Delete", "Clear", "Cleanup" };
            foreach (var m in files.Where(m => words.Any(w => m.Name.StartsWith(w)) || Writes(m))) Block(harmony, m);

            // what it reads: there is no saved game
            foreach (var m in Named(files, "HasContinue")) harmony.Patch(m, new HarmonyMethod(typeof(Guard), nameof(No)));
            foreach (var m in Named(files, "GetContinueGameFileName", "GetJournalUndoFile", "GetRecordedUndoFile", "GetLastUndoFileName", "LoadContinueGame")) Block(harmony, m);
            foreach (var m in Named(files, "GetUndoFiles")) harmony.Patch(m, new HarmonyMethod(typeof(Guard), nameof(NoFiles)));
            foreach (var m in Named(Of(typeof(LogRecorder)), "InitializeFriendlyLog")) Block(harmony, m);

            // statistics and achievements
            foreach (var type in new[] { typeof(AnalyticsHelper), typeof(SIAnalyticsHelper) }) foreach (var m in Need(Of(type).Where(m => m.Name.StartsWith("Log")), "Log")) Block(harmony, m);
            var social = Of(typeof(GameSerializer).Assembly.GetType("Handelabra.SpiritIsland.View.SISocialHelper", true));
            foreach (var m in Named(social, "ShouldSkipAchievementsAndStats")) harmony.Patch(m, new HarmonyMethod(typeof(Guard), nameof(Yes)));
            foreach (var m in Need(social.Where(m => m.ReturnType == typeof(void) && new[] { "Check", "Record", "TryIncrement", "Increment" }.Any(w => m.Name.StartsWith(w))), "Record")) Block(harmony, m);
            foreach (var m in Named(Of(typeof(SocialHelper)), "AwardAchievement", "IncrementAchievement", "ReportProgress", "IncrementLeaderboard", "RecordLeaderboardScore", "SaveProgressHashset", "ReportHashsetProgress", "IncrementStat", "SaveStats")) Block(harmony, m);
            foreach (var m in Named(Of(typeof(SteamSocial)), "ReportProgress", "IndicateProgress", "ReportAchievements", "ReportStats", "SaveStats", "IncrementStat", "ReportScore")) Block(harmony, m);
            foreach (var m in Named(Of(typeof(GameResult)), "RecordFromGame")) Block(harmony, m);

            // what others are told
            foreach (var m in Named(Of(typeof(TimelineHelper)), "SetGameMode", "SetDescription")) Block(harmony, m);
            foreach (var m in Named(Of(typeof(TimelineHelper)), "AddEvent")) harmony.Patch(m, new HarmonyMethod(typeof(Guard), nameof(NothingNew)));
            foreach (var m in Named(Of(typeof(DiscordHelper)), "UpdatePresence")) Block(harmony, m);
        }

        // ---- the methods

        private static List<MethodInfo> Of(Type type) => type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(m => !m.IsAbstract && !m.IsGenericMethodDefinition && !m.IsSpecialName).ToList();

        /// <summary>All overloads of these names.</summary>
        private static List<MethodInfo> Named(List<MethodInfo> methods, params string[] names)
        {
            Need(methods, names);
            return methods.Where(m => names.Contains(m.Name)).ToList();
        }

        private static IEnumerable<MethodInfo> Need(IEnumerable<MethodInfo> methods, params string[] starts)
        {
            var list = methods.ToList();
            foreach (var s in starts) if (!list.Any(m => m.Name.StartsWith(s))) throw new MissingMethodException("the game has no " + s);
            return list;
        }

        /// <summary>Whether a method itself writes or deletes files or settings.</summary>
        private static bool Writes(MethodInfo m) => m.GetMethodBody() != null && PatchProcessor.ReadMethodBody(m).Any(i => i.Value is MethodBase to && Changes(to));

        private static bool Changes(MethodBase to)
        {
            bool Is(params string[] starts) => starts.Any(s => to.Name.StartsWith(s));
            switch (to.DeclaringType?.Name)
            {
                case "File": case "FileInfo": case "Directory": case "DirectoryInfo": return Is("Write", "Append", "Create", "Copy", "Move", "Delete", "Replace", "OpenWrite", "Set", "Encrypt");
                case "StreamWriter": case "FileStream": return to.IsConstructor;
                case "SteamRemoteStorage": return Is("FileWrite", "FileDelete", "FileForget", "BeginFileWriteBatch", "SetSync");
                case "PlayerPrefs": case "PlayerPrefsX": return Is("Set", "Delete", "Save");
            }
            return false;
        }

        private static void Block(Harmony harmony, MethodInfo m) => harmony.Patch(m, new HarmonyMethod(typeof(Guard), nameof(Nothing)));

        // ---- what they do instead. The result is nothing: null, false or 0

        private static bool Nothing() => !Active;
        private static bool NothingNew() => !Active && !Returning;

        private static bool No(ref bool __result)
        {
            if (Active) __result = false;
            return !Active;
        }

        private static bool Yes(ref bool __result)
        {
            if (Active) __result = true;
            return !Active;
        }

        private static bool NoFiles(ref IEnumerable<string> __result)
        {
            if (Active) __result = new string[0];
            return !Active;
        }
    }
}
