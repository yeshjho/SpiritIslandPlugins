using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace SpiritIslandReplay
{
    /// The rules of a version of the game for the replay plugin: its two DLLs, under names of their own and quicker (tools/replay/rules/Lean.cs), and the
    /// copy of this library that was built for them. The files hold none of that. They only say what is different: the newest one from the two
    /// DLLs of the game itself, as Steam installs them, and every older one from the version after it. So all of it can only be made where the
    /// game is, and a new version of the game adds one difference, from it back to the version before (tools/replay/rules.sh makes the files).
    ///   "RUL3", the length and the MD5 of the rules, how many ways lead to them, and for every way
    ///     what it begins with: a version, or nothing for the DLLs of the game when it is this version itself; the MD5 of that; the length of the rest
    ///     moves    for every DLL and everything the numbers in it can point to (Tokens): how many places, and for each how far it is from the one before,
    ///              and how much further than before everything from there on moves. That is done first
    ///     steps    how many bytes to copy from there, how many new ones follow, how far to move on there
    ///     gaps     how many of the copied bytes stay the same before each one that does not
    ///     changes  what is added to that one
    ///     news     the new bytes
    /// The DLLs are one block, each with its length before it.
    internal static class RulesFile
    {
        public const int Mark = 0x334C5552;

        /// The two DLLs of the game that the rules are in, in the order in which they have to be loaded.
        public static readonly string[] Game = { "EngineCommon.dll", "SpiritIslandEngine.dll" };

        public sealed class Way { public string From; public byte[] Sum, Rest; }
        public sealed class Head
        {
            public int Length; public byte[] Sum; public readonly List<Way> Ways = new List<Way>();
            /// The version the rules are made from when the game is another one. Null: they are only made from the game itself.
            public string Next => Ways.Select(w => w.From).FirstOrDefault(f => f != "");
            public bool FromGame => Ways.Any(w => w.From == "");
        }

        /// whole: with the ways themselves, not only from where to where they lead.
        public static Head Open(Stream file, bool whole)
        {
            var r = new BinaryReader(file); var h = new Head();
            if (r.ReadInt32() != Mark) throw new InvalidDataException("not a file with rules");
            h.Length = r.ReadInt32(); h.Sum = r.ReadBytes(16);
            for (int n = r.ReadByte(); n > 0; n--)
            {
                var w = new Way { From = r.ReadString(), Sum = r.ReadBytes(16) }; h.Ways.Add(w); int length = r.ReadInt32();
                if (whole) w.Rest = r.ReadBytes(length); else file.Seek(length, SeekOrigin.Current);
            }
            return h;
        }
        public static Head Open(byte[] file) => Open(new MemoryStream(file), true);

        /// Whether these are the DLLs of the game that a version is made from.
        public static bool Fits(byte[] game, Head file) => file.Ways.Any(w => w.From == "" && Same(game, game.Length, w.Sum));

        /// The DLLs of a version in the order in which they have to be loaded, the library last. running: the version of the game that is there, and
        /// game: its two DLLs (Pack). open: the file of a version.
        public static List<byte[]> Read(string version, string running, Func<byte[]> game, Func<string, Head> open)
        {
            var steps = new Stack<(string Version, Head File, Way Way)>();
            for (string v = version; ; v = steps.Peek().Way.From)
            {
                var file = open(v); var way = file.Ways.FirstOrDefault(w => v == running ? w.From == "" : w.From != "") ?? throw new InvalidDataException($"nothing leads from {running} to {version}");
                if (steps.Count > 2000) throw new InvalidDataException("the versions go in a circle");
                steps.Push((v, file, way)); if (way.From == "") break;
            }
            byte[] now = game(); Check(now, now.Length, steps.Peek().Way.Sum, "the game's own files");
            now = Go(now, steps.Select(s => (s.File, s.Way)).ToList(), out int length);
            // when the last one is right, all before it were
            Check(now, length, steps.Last().File.Sum, "the rules of " + version);
            return Unpack(now, length);
        }

        /// One way after the other. What comes out is as long as it says and may have more behind it: there can be many ways, so all of them share the
        /// same room.
        public static byte[] Go(byte[] from, List<(Head To, Way By)> ways, out int length)
        {
            int most = Math.Max(from.Length, ways.Max(w => w.To.Length)); length = from.Length; byte[] now = new byte[most], next = new byte[most]; Buffer.BlockCopy(from, 0, now, 0, length); var part = new byte[5][];
            foreach (var (to, by) in ways)
            {
                var r = new BinaryReader(new MemoryStream(by.Rest)); for (int i = 0; i < 5; i++) Part(r, ref part[i]);
                Move(now, length, part[0]); Apply(now, next, part[1], part[2], part[3], part[4], length = to.Length);
                var t = now; now = next; next = t;
            }
            return now;
        }

        public static byte[] Pack(IEnumerable<byte[]> dlls)
        {
            var all = new MemoryStream(); using (var w = new BinaryWriter(all)) foreach (var dll in dlls) { w.Write(dll.Length); w.Write(dll); }
            return all.ToArray();
        }
        public static byte[] PackGame(string folder) => Pack(Game.Select(f => File.ReadAllBytes(Path.Combine(folder, f))));
        public static List<byte[]> Unpack(byte[] pack, int length)
        {
            var all = new List<byte[]>(); using (var r = new BinaryReader(new MemoryStream(pack, 0, length))) while (r.BaseStream.Position < length) all.Add(r.ReadBytes(r.ReadInt32()));
            return all;
        }

        private static bool Same(byte[] b, int length, byte[] sum) { using (var md5 = MD5.Create()) return md5.ComputeHash(b, 0, length).SequenceEqual(sum); }
        private static void Check(byte[] b, int length, byte[] sum, string what) { if (!Same(b, length, sum)) throw new InvalidDataException(what + " are not as they should be"); }

        public static void Move(byte[] pack, int length, byte[] moves)
        {
            for (int at = 0, m = 0; at < length; at += 4 + BitConverter.ToInt32(pack, at))
            {
                var maps = new Tokens.Map[Tokens.Spaces];
                for (int k = 0; k < maps.Length; k++)
                {
                    int n = Number(moves, ref m), begin = 0, by = 0; if (n == 0) continue;
                    var map = maps[k] = new Tokens.Map { Begin = new int[n], By = new int[n] };
                    for (int i = 0; i < n; i++) { map.Begin[i] = begin += Number(moves, ref m); int d = Number(moves, ref m); map.By[i] = by += (d >> 1) ^ -(d & 1); }
                }
                if (maps.Any(x => x != null)) new Tokens(pack, at + 4).Move(maps);
            }
        }

        private static void Apply(byte[] before, byte[] made, byte[] steps, byte[] gaps, byte[] changes, byte[] news, int length)
        {
            int s = 0, g = 0, c = 0, n = 0, from = 0, to = 0, same = Number(gaps, ref g);          // the last gap is endless
            while (to < length)
            {
                int copy = Number(steps, ref s), more = Number(steps, ref s), move = Number(steps, ref s);
                Buffer.BlockCopy(before, from, made, to, copy);
                from += copy;
                for (; same < copy; same = Number(gaps, ref g)) { to += same; copy -= same + 1; made[to++] += changes[c++]; }
                same -= copy; to += copy;
                Buffer.BlockCopy(news, n, made, to, more);
                n += more; to += more; from += (move >> 1) ^ -(move & 1);
            }
        }

        /// How a part is unpacked. Mono's own way needs a file beside the game's Mono, so in the game it is the library that the game has (Plugin.cs).
        public static Func<Stream, Stream> Inflate = packed => new DeflateStream(packed, CompressionMode.Decompress);

        /// into: grows when it has to, and may be longer than the part.
        private static void Part(BinaryReader r, ref byte[] into)
        {
            int length = r.ReadInt32();
            if (into == null || into.Length < length) into = new byte[length];
            using (var z = Inflate(new MemoryStream(r.ReadBytes(r.ReadInt32()))))
                for (int done = 0, k; done < length; done += k) if ((k = z.Read(into, done, length - done)) == 0) throw new EndOfStreamException();
        }

        /// Seven bits in every byte, the lowest first.
        private static int Number(byte[] b, ref int at)
        {
            int v = 0;
            for (int bits = 0; ; bits += 7) { v |= (b[at] & 127) << bits; if (b[at++] < 128) return v; }
        }
    }
}
