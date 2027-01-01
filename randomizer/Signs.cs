// Signs that the game does not have, and the pictures of how the boards lie. They are drawn dot by dot, once.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SpiritIslandRandomizer
{
    internal static class Signs
    {
        private static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();
        private static Sprite Once(string name, Func<string, Sprite> draw) => made.TryGetValue(name, out var known) && known != null ? known : made[name] = draw("Randomizer " + name);

        private static float Line(Vector2 p, Vector2 a, Vector2 b) => Vector2.Distance(p, Vector2.Lerp(a, b, Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude)));
        private static float Line(Vector2 p, float ax, float ay, float bx, float by) => Line(p, new Vector2(ax, ay), new Vector2(bx, by));
        private static float Box(Vector2 p, float x, float y, float w, float h, float round) { var q = new Vector2(Mathf.Abs(p.x - x) - w / 2 + round, Mathf.Abs(p.y - y) - h / 2 + round); return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - round; }

        /// <summary>White, to be given a colour. far: how far a point is outside of it, in a square of 64, from the lower left corner.</summary>
        private static Sprite Draw(string name, Func<Vector2, float> far)
        {
            const int n = 64; var dots = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) dots[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(.5f - far(new Vector2(x + .5f, y + .5f)))); return Look.Made(name, n, n, dots);
        }

        // the bow of a lock: half a ring with two legs, and when it is open it stands higher and one leg is in the air
        private static float Bow(Vector2 p, float foot, float other, float turn) { float d = p.y > turn ? Mathf.Abs(Vector2.Distance(p, new Vector2(32, turn)) - 11) : 99; return Mathf.Min(d, Line(p, 21, foot, 21, turn), Line(p, 43, other, 43, turn)) - 3.6f; }
        private static float Hole(Vector2 p) => Mathf.Min(Vector2.Distance(p, new Vector2(32, 24)) - 4, Line(p, 32, 22, 32, 15) - 2);
        public static Sprite Locked => Once("Lock", n => Draw(n, p => Mathf.Min(Mathf.Max(Box(p, 32, 20, 42, 30, 5), -Hole(p)), Bow(p, 34, 34, 43))));
        public static Sprite Unlocked => Once("Open Lock", n => Draw(n, p => Mathf.Min(Mathf.Max(Box(p, 32, 18, 42, 28, 5), -(Box(p, 32, 18, 34, 20, 2))), Bow(p, 30, 43, 48))));
        public static Sprite Cross => Once("Cross", n => Draw(n, p => Mathf.Min(Line(p, 15, 15, 49, 49), Line(p, 15, 49, 49, 15)) - 4.5f));
        /// <summary>A triangle that points down.</summary>
        public static Sprite Down => Once("Down", n => Draw(n, p => Mathf.Max(p.y - 46, (Mathf.Abs(p.x - 32) * 28 + (p.y - 18) * -24) / 36.9f)));
        public static Sprite Dot => Once("Dot", n => Draw(n, p => Vector2.Distance(p, new Vector2(32, 32)) - 30));
        /// <summary>Round at both ends, and half as high as the square that it is in.</summary>
        public static Sprite Pill => Once("Pill", n => Draw(n, p => Box(p, 32, 32, 62, 31, 15.5f)));

        private static readonly Color Ground = new Color(.66f, .74f, .46f), Edge = new Color(.24f, .17f, .09f), Sea = new Color(.16f, .47f, .74f);
        /// <summary>How the boards lie, with the ocean in blue.</summary>
        public static Sprite Island(Shape shape) => Once("Island " + shape.Boards + " " + shape.Code, name =>
        {
            const int n = 160; const float rim = 9; var boards = shape.Places.Select(b => Enumerable.Range(0, 5).Select(i => { b.Corner(i, out float x, out float y); return new Vector2(x, -y); }).ToArray()).ToList();
            Vector2 low = boards.SelectMany(b => b).Aggregate(Vector2.Min), high = boards.SelectMany(b => b).Aggregate(Vector2.Max), size = high - low; float scale = Mathf.Min((n - 2 * rim) / Mathf.Max(size.x, size.y), 52);
            foreach (var b in boards) for (int i = 0; i < 5; i++) b[i] = (b[i] - (low + high) / 2) * scale + new Vector2(n / 2f, n / 2f);
            var dots = new Color32[n * n]; float thin = Mathf.Clamp(scale * .035f, 1.1f, 1.8f), wide = Mathf.Clamp(scale * .08f, 2.6f, 4);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + .5f, y + .5f); var c = new Color(Edge.r, Edge.g, Edge.b, 0); float line = 99, sea = 99;
                foreach (var b in boards)
                {
                    float inside = -99; for (int i = 0; i < 4; i++) { var along = (b[i + 1] - b[i]).normalized; inside = Mathf.Max(inside, along.x * (b[i].y - p.y) * -1 + along.y * (b[i].x - p.x)); float d = Line(p, b[i], b[i + 1]); if (i == 3) sea = Mathf.Min(sea, d); else line = Mathf.Min(line, d); }
                    Over(ref c, Ground, Mathf.Clamp01(.5f - inside));
                }
                Over(ref c, Edge, Mathf.Clamp01(thin + .5f - line)); Over(ref c, Sea, Mathf.Clamp01(wide + .5f - sea)); dots[y * n + x] = c;
            }
            return Look.Made(name, n, n, dots);
        });
        private static void Over(ref Color under, Color over, float strong) { if (strong <= 0) return; float a = strong + under.a * (1 - strong); under = new Color((over.r * strong + under.r * under.a * (1 - strong)) / a, (over.g * strong + under.g * under.a * (1 - strong)) / a, (over.b * strong + under.b * under.a * (1 - strong)) / a, a); }
    }
}
