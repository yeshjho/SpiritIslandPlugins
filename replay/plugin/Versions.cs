using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace SpiritIslandReplay
{
    /// The rules of the versions of the game. Every version has a file that comes with the plugin (RulesFile, made by tools/replay/rules.sh), but in none
    /// of them is a DLL: with all of them together the rules are made from the DLLs of the game that is installed, in memory, and nothing is written
    /// anywhere. Out of it come the rules as that version of the game had them and the copy of this library that was built for them. All of them have
    /// names of their own, so that several versions can be loaded next to the rules of the game that is running.
    internal static class Versions
    {
        public static string Folder;                                                         // of the files: <version>.rules
        public static string Game;                                                           // where the DLLs of the game are

        private static Dictionary<string, RulesFile.Head> files;                             // only from where to where they lead
        private static bool? original;                                                       // whether the DLLs of the game are what the files begin with
        private static readonly object looking = new object();
        private static readonly Dictionary<string, Func<string, object[], object>> open = new Dictionary<string, Func<string, object[], object>>();
        private static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();

        /// The version of the game that is running.
        public static string Current => Tape.Current;

        private static string FileOf(string version) => Path.Combine(Folder, version + ".rules");

        /// Why a game cannot be watched again: the version it was played with is not known; it is older than all that are supported; it is newer than the
        /// installed game; it is not among the files; the plugin does not know the installed game yet; the installed game is an old one, and nothing leads
        /// from there; the DLLs of the installed game are not the ones Steam installs.
        public enum Lack { None, Unknown, TooOld, TooNew, NoFile, OldPlugin, OldGame, OtherDlls }

        /// What was played with the version that is running can always be watched: its rules are there anyway.
        public static Lack Lacks(string version)
        {
            if (version == Current) return Lack.None;
            Look();
            lock (files)
            {
                if (!Version.TryParse(version, out var v) || files.Count == 0) return Lack.Unknown;
                Version now = new Version(Current), newest = files.Keys.Select(f => new Version(f)).Max();
                if (v < Oldest()) return Lack.TooOld;
                if (v > now) return Lack.TooNew;
                if (v < newest && !files.ContainsKey(version)) return Lack.NoFile;
                if (!Leads(version)) return now < newest ? Lack.OldGame : Lack.OldPlugin;
                return Original() ? Lack.None : Lack.OtherDlls;
            }
        }

        /// When the first version came out that is supported. The game counts its versions by the day on which they were built.
        public static DateTime Since { get { Look(); return new DateTime(2000, 1, 1).AddDays(Oldest().Build); } }
        private static Version Oldest() => files.Keys.Select(f => new Version(f)).Min();

        /// The way into the rules for a game that was played with this version (see Gate). When it is the version that is running, and its file is
        /// not there or does not fit, the rules of the running game do it, too; they are only slower.
        public static Func<string, object[], object> Of(string version)
        {
            Look();
            lock (open)                                                      // not the lock of Lacks: this can take a moment, and the screen does not wait for it
            {
                if (open.TryGetValue(version, out var gate)) return gate;
                if (version == Current && !Leads(version)) return Gate.Call;
                try { return open[version] = Load(version); }
                catch (Exception e) when (version == Current) { Plugin.Failed("The rules of " + version, e); return open[version] = Gate.Call; }
            }
        }

        /// Whether there is a way from the running game to this version.
        private static bool Leads(string version)
        {
            for (string v = version; v != null && files.TryGetValue(v, out var file); v = file.Next) if (v == Current) return file.FromGame;
            return false;
        }

        private static bool Original()
        {
            if (original == null)
                try { original = RulesFile.Fits(RulesFile.PackGame(Game), files[Current]); }
                catch (Exception e) { Plugin.Failed("The DLLs of the game", e); original = false; }
            return original.Value;
        }

        private static void Look()
        {
            lock (looking)
            {
                if (files != null) return;
                var all = new Dictionary<string, RulesFile.Head>();
                if (Directory.Exists(Folder)) foreach (var f in Directory.GetFiles(Folder, "*.rules"))
                    try { using (var s = File.OpenRead(f)) if (Version.TryParse(Path.GetFileNameWithoutExtension(f), out var v)) all[v.ToString()] = RulesFile.Open(s, false); }
                    catch (Exception e) { Plugin.Failed("The file " + Path.GetFileName(f), e); }
                files = all;
            }
        }

        private static Func<string, object[], object> Load(string version)
        {
            var dlls = RulesFile.Read(version, Current, () => RulesFile.PackGame(Game), v => { using (var s = File.OpenRead(FileOf(v))) return RulesFile.Open(s, true); }); Assembly library = null;
            if (loaded.Count == 0) AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            foreach (var dll in dlls)
            {
                library = Assembly.Load(dll);                            // it comes last
                loaded[library.GetName().Name] = library;
            }
            var call = library.GetType(typeof(Gate).FullName, true).GetMethod(nameof(Gate.Call));
            return (Func<string, object[], object>)Delegate.CreateDelegate(typeof(Func<string, object[], object>), call);
        }

        private static readonly FieldInfo cards = typeof(Handelabra.SpiritIsland.Engine.Model.Game).GetField("_allCards", BindingFlags.Instance | BindingFlags.NonPublic);

        /// A game that the rules of another version have written, for the game that is running. What that version did not know yet is empty in it. The game's own
        /// code fills it or asks for it when it reads an old save, with one exception: the list of all cards (since 1.0.9006), without which no other blight card
        /// can come into the game.
        public static Handelabra.SpiritIsland.Engine.Model.Game Read(byte[] state)
        {
            var game = Driver.Unpack(state);
            if (cards != null && cards.GetValue(game) == null) cards.SetValue(game, new List<Handelabra.SpiritIsland.Engine.Model.Card>());
            return game;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name;
            return loaded.TryGetValue(name, out var a) ? a : null;
        }
    }
}
