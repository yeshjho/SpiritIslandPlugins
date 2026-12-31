using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;

namespace SpiritIslandReplay
{
    /// The numbers in a DLL by which its parts refer to each other: names, signatures and texts by their place, types and methods by their row, code by its
    /// address (ECMA-335, II.22 and II.24.2.6). When something is added in front of them all of these move on, and two versions of the same code are different
    /// everywhere. With the numbers moved to where the parts are in the other version, only what really was changed is left: a tenth of it.
    internal sealed class Tokens
    {
        // the columns of every table: a number is so many bytes, s g b a place among the names, GUIDs and blobs, r an address, tXX a row of that
        // table, cN one that says in its lowest bits which table it means (Coded)
        private static readonly Dictionary<int, string> Columns = new Dictionary<int, string>
        {
            [0x00] = "2 s g g g", [0x01] = "c0 s s", [0x02] = "4 s s c1 t04 t06", [0x03] = "t04", [0x04] = "2 s b", [0x05] = "t06", [0x06] = "r 2 2 s b t08", [0x07] = "t08", [0x08] = "2 2 s",
            [0x09] = "t02 c1", [0x0A] = "c2 s b", [0x0B] = "1 1 c3 b", [0x0C] = "c4 c5 b", [0x0D] = "c6 b", [0x0E] = "2 c7 b", [0x0F] = "2 4 t02", [0x10] = "4 t04", [0x11] = "b", [0x12] = "t02 t14",
            [0x13] = "t14", [0x14] = "2 s c1", [0x15] = "t02 t17", [0x16] = "t17", [0x17] = "2 s b", [0x18] = "2 t06 c8", [0x19] = "t02 c9 c9", [0x1A] = "s", [0x1B] = "b", [0x1C] = "2 c10 s t1A",
            [0x1D] = "r t04", [0x1E] = "4 4", [0x1F] = "4", [0x20] = "4 2 2 2 2 4 b s s", [0x21] = "4", [0x22] = "4 4 4", [0x23] = "2 2 2 2 4 b s s b", [0x24] = "4 t23", [0x25] = "4 4 4 t23",
            [0x26] = "4 s b", [0x27] = "4 4 s s c11", [0x28] = "4 4 s c11", [0x29] = "t02 t02", [0x2A] = "2 2 c12 s", [0x2B] = "c9 b", [0x2C] = "t2A c1",
        };
        private static readonly int[][] Coded =
        {
            new[] { 2, 0x00, 0x1A, 0x23, 0x01 }, new[] { 2, 0x02, 0x01, 0x1B }, new[] { 3, 0x02, 0x01, 0x1A, 0x06, 0x1B }, new[] { 2, 0x04, 0x08, 0x17 },
            new[] { 5, 0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11, 0x1A, 0x1B, 0x20, 0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B }, new[] { 3, -1, -1, 0x06, 0x0A },
            new[] { 1, 0x04, 0x08 }, new[] { 2, 0x02, 0x06, 0x20 }, new[] { 1, 0x14, 0x17 }, new[] { 1, 0x06, 0x0A }, new[] { 1, 0x04, 0x06 }, new[] { 2, 0x26, 0x23, 0x27 }, new[] { 1, 0x02, 0x06 },
        };
        /// What a number can point to: the tables, and behind them these.
        public const int Names = 64, Blobs = 65, Texts = 66, Code = 67, Guids = 68, Spaces = 69;

        public struct Column { public int Width, Space, Coded; }     // Space: -1 a plain number, -2 see Coded
        public sealed class Table { public int At, Rows, Row; public Column[] Columns; }

        public readonly byte[] Dll; public readonly int Start;     // the DLL is a part of the block and begins there
        public readonly Table[] Tables = new Table[64]; public readonly (int At, int Length)[] Heaps = new (int, int)[Spaces];
        private readonly int _sections, _first;

        public Tokens(byte[] block, int start)
        {
            Dll = block; Start = start;
            int pe = start + I(start + 60), dirs = pe + 24 + (H(pe + 24) == 0x10B ? 96 : 112); _sections = H(pe + 6); _first = pe + 24 + H(pe + 20);
            int meta = Place(I(Place(I(dirs + 14 * 8)) + 8)), at = meta + 16 + I(meta + 12), streams = H(at + 2), tables = -1; at += 4;
            Heaps[Code] = (Place(I(_first + 12)), meta - Place(I(_first + 12)));
            for (int i = 0; i < streams; i++)
            {
                var here = (meta + I(at), I(at + 4)); at += 8; int e = at; while (Dll[e] != 0) e++;
                string name = System.Text.Encoding.ASCII.GetString(Dll, at, e - at); at += (e - at) / 4 * 4 + 4;
                if (name == "#~") tables = here.Item1; else if (name == "#Strings") Heaps[Names] = here; else if (name == "#Blob") Heaps[Blobs] = here; else if (name == "#US") Heaps[Texts] = here;
            }
            int large = Dll[tables + 6]; long valid = BitConverter.ToInt64(Dll, tables + 8); var rows = new int[64]; at = tables + 24;
            for (int t = 0; t < 64; t++) if ((valid >> t & 1) != 0) { rows[t] = I(at); at += 4; }
            for (int t = 0; t < 64; t++)
            {
                if ((valid >> t & 1) == 0) continue;
                var l = new List<Column>();
                foreach (var c in Columns[t].Split(' '))
                {
                    var k = new Column { Space = -1 };
                    if (c == "s") { k.Space = Names; k.Width = (large & 1) != 0 ? 4 : 2; }
                    else if (c == "g") k.Width = (large & 2) != 0 ? 4 : 2;
                    else if (c == "b") { k.Space = Blobs; k.Width = (large & 4) != 0 ? 4 : 2; }
                    else if (c == "r") { k.Space = Code; k.Width = 4; }
                    else if (c[0] == 't') { k.Space = Convert.ToInt32(c.Substring(1), 16); k.Width = rows[k.Space] < 65536 ? 2 : 4; }
                    else if (c[0] == 'c') { k.Space = -2; k.Coded = int.Parse(c.Substring(1)); var of = Coded[k.Coded]; k.Width = of.Skip(1).Max(x => x < 0 ? 0 : rows[x]) < 1 << 16 - of[0] ? 2 : 4; }
                    else k.Width = int.Parse(c);
                    l.Add(k);
                }
                Tables[t] = new Table { At = at, Rows = rows[t], Columns = l.ToArray(), Row = l.Sum(k => k.Width) }; at += rows[t] * Tables[t].Row;
            }
        }
        private int I(int at) => BitConverter.ToInt32(Dll, at);
        private int H(int at) => BitConverter.ToUInt16(Dll, at);
        /// Where an address is in the block, or -1.
        private int Place(int address)
        {
            for (int i = 0; i < _sections; i++) { int s = _first + 40 * i, a = I(s + 12); if (a <= address && address < a + Math.Max(I(s + 8), I(s + 16))) return address - a + I(s + 20) + Start; }
            return -1;
        }
        /// How far addresses and places in the block are apart in the code.
        public int Apart => I(_first + 12) - I(_first + 20) - Start;

        public uint Get(int at, int width) { uint v = 0; for (int k = 0; k < width; k++) v |= (uint)Dll[at + k] << 8 * k; return v; }
        private void Set(int at, int width, uint v) { for (int k = 0; k < width; k++) Dll[at + k] = (byte)(v >> 8 * k); }

        /// Where everything goes: from each of the places in Begin on, in order, so much further.
        public sealed class Map
        {
            public int[] Begin, By;
            public int To(int v) { int i = Array.BinarySearch(Begin, v); if (i < 0) i = ~i - 1; return i < 0 ? v : v + By[i]; }
        }

        private static readonly byte[] sizes = Sizes(false), more = Sizes(true);
        private static byte[] Sizes(bool two)
        {
            var l = new byte[256];
            foreach (var f in typeof(OpCodes).GetFields())
            {
                if (!(f.GetValue(null) is OpCode o) || (o.Size == 2) != two) continue; int size;
                switch (o.OperandType)
                {
                    case OperandType.InlineNone: size = 0; break;
                    case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: size = 1; break;
                    case OperandType.InlineVar: size = 2; break;
                    case OperandType.InlineI8: case OperandType.InlineR: size = 8; break;
                    case OperandType.InlineBrTarget: case OperandType.InlineI: case OperandType.ShortInlineR: size = 4; break;
                    case OperandType.InlineSwitch: size = 101; break;
                    default: size = 100; break;                       // a token
                }
                l[o.Value & 255] = (byte)size;
            }
            return l;
        }

        /// Moves every number in the tables and in the code. to: a map for every space, or null where nothing moves.
        public void Move(Map[] to)
        {
            Map code = to[Code]; int apart = Apart;
            uint Row(uint v, int table) => table >= 0 && to[table] is Map m ? (uint)m.To((int)v) : v;
            // the code first, as long as the methods still say where it is
            var methods = Tables[6];
            for (int i = 0, at = methods.At; i < methods.Rows; i++, at += methods.Row)
            {
                int address = I(at); if (address == 0 || (H(at + 4) & 3) != 0) continue;
                int p = Place(address); if (p < 0) continue; int length;
                if ((Dll[p] & 3) == 2) { length = Dll[p] >> 2; p++; } else { length = I(p + 4); p += 12; }
                for (int end = p + length; p < end;)
                {
                    int size = Dll[p] == 0xFE ? more[Dll[p + 1]] : sizes[Dll[p]]; p += Dll[p] == 0xFE ? 2 : 1;
                    if (size == 101) p += 4 + 4 * I(p);
                    else if (size == 100) { uint v = Get(p, 4); int kind = (int)(v >> 24); uint n = v & 0xFFFFFF; n = kind == 0x70 ? to[Texts] is Map x ? (uint)x.To((int)n) : n : kind < 64 ? Row(n, kind) : n; Set(p, 4, (uint)kind << 24 | n & 0xFFFFFF); p += 4; }
                    else p += size;
                }
            }
            foreach (var t in Tables)
            {
                if (t == null) continue; int col = 0;
                foreach (var k in t.Columns)
                {
                    if (k.Space != -1)
                    {
                        int[] of = k.Space == -2 ? Coded[k.Coded] : null; int bits = of?[0] ?? 0; uint mask = (1u << bits) - 1;
                        for (int i = 0, at = t.At + col; i < t.Rows; i++, at += t.Row)
                        {
                            uint v = Get(at, k.Width); if (v == 0) continue;
                            Set(at, k.Width, of == null ? k.Space == Code ? code == null ? v : (uint)(code.To((int)v - apart) + apart) : Row(v, k.Space) : (v & mask) + 1 < of.Length ? Row(v >> bits, of[(v & mask) + 1]) << bits | v & mask : v);
                        }
                    }
                    col += k.Width;
                }
            }
        }
    }
}
