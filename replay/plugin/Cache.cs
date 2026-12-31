using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ICSharpCode.SharpZipLib.GZip;

namespace SpiritIslandReplay
{
    /// <summary>
    /// The tapes of the games that were watched, so that the next time the answers need not be found again. Nothing depends on these files:
    /// without one, or when it cannot be read, the tape is made again. The ones that were used last stay.
    /// </summary>
    internal static class Cache
    {
        private const int Most = 30;                                     // files
        private const long Room = 150L << 20;                            // bytes
        private const string End = ".tape", New = ".new";

        public static string Folder;

        /// <summary>
        /// The name for the tape of a finished game. It comes from what the tape is made of: the record of the game and the rules. So a game that
        /// has just ended has the same one as later, from its file, and a tape that was made by other rules is never taken.
        /// </summary>
        public static string Name(byte[] finished, string version, Func<string, object[], object> rules)
        {
            var game = Driver.Unpack(finished);
            var all = new StringBuilder(version).Append('\n').Append(rules.Method.Module.ModuleVersionId).Append('\n').Append(game.RandomSeed).Append('\n').Append(game.ToStateString());
            foreach (var line in new Record(game).Sig) all.Append('\n').Append(line);
            using (var h = MD5.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(all.ToString())).Select(b => b.ToString("x2")));
        }

        /// <summary>null: it has to be made.</summary>
        public static byte[] Read(string name)
        {
            string file = Path.Combine(Folder, name + End);
            if (!File.Exists(file)) return null;
            try
            {
                using (var m = new MemoryStream())
                {
                    using (var z = new GZipInputStream(File.OpenRead(file))) z.CopyTo(m);
                    var tape = m.ToArray();
                    Tape.From(tape);
                    File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
                    return tape;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("A kept replay cannot be read and is made again: " + e.Message); return null; }
        }

        public static void Write(string name, byte[] tape)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (var left in Directory.GetFiles(Folder, "*" + End + New)) File.Delete(left);      // the game was closed while it was written
                string file = Path.Combine(Folder, name + End), half = file + New;
                using (var z = new GZipOutputStream(File.Create(half))) z.Write(tape, 0, tape.Length);
                File.Delete(file);
                File.Move(half, file);

                long all = 0; int n = 0;
                foreach (var f in new DirectoryInfo(Folder).GetFiles("*" + End).OrderByDescending(f => f.LastWriteTimeUtc))
                    if (++n > Most || (all += f.Length) > Room && n > 1) f.Delete();
            }
            catch (Exception e) { Plugin.Log.LogWarning("The replay is not kept and will be made again the next time: " + e.Message); }
        }
    }
}
