// The strips of one game: which spirits have one, and where it is. It lives on the object of the game's screen and goes with it.
//  - A strip knows from the start where it will end up. It looks where the portraits, the cards and the choices of growth are going to be, not where they are on
//    their way there. So it goes there once and straight, and in the time that the game takes to move its own things.
//  - It makes way at once. Back it goes only after a while, and not at all for what comes and goes all the time.
using System;
using System.Collections.Generic;
using System.Reflection;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;

namespace SpiritIslandMiniPresenceTrack
{
    internal sealed class Strips : MonoBehaviour
    {
        /// <summary>
        /// What belongs to one portrait. The game keeps its portraits for the whole game; but which spirit is in one can change, and after going back it is another
        /// controller of the same spirit.
        /// </summary>
        private sealed class Corner
        {
            public SpiritView View; public Strip Strip; public SpiritController Spirit; public int State; public float Again;
            /// <summary>The large portrait in the middle; and of the others, whether it is on the right side of the screen, at the top, and one of the two between the corners (the fifth and the sixth spirit).</summary>
            public bool Big, Right, Top, Inner;
            /// <summary>Whether the portrait was there a moment ago, and how much of the strip can be seen: 0 to 1.</summary>
            public bool There; public float Seen;
            /// <summary>
            /// Where it is, from where and to where it goes, and how much of that is done: 0 to 1. For the large portrait from the middle of its upper edge, for the
            /// others inwards from the edge of the screen on their side; and down.
            /// </summary>
            public Vector2? Place; public Vector2 From, To; public float Done;
            /// <summary>Where the large portrait was a moment ago, and how far its strip is from its place to lie on whole dots of the screen.</summary>
            public Vector3? Here; public Vector2 Off;
            /// <summary>Whether it is out of the way of something that the game has beside the portrait at times; whether that was a button; and in which turn it was there last.</summary>
            public bool Aside, Buttons; public int Turn = -1;
            /// <summary>Where it has found room then. Where there would be room now, and since when.</summary>
            public Rect Room, Found; public float Since;
            /// <summary>Whether its choices of growth are open, and where their panel is when it does not move.</summary>
            public bool Grown; public Vector2 Rest; public float Scale = 1;
            /// <summary>How often it could not be drawn, and when to try it again.</summary>
            public int Failures; public float Wait;
        }

        /// <summary>The game measures in units, of which there are 768 from top to bottom. Everything here has been drawn for a screen of 1080 lines.</summary>
        internal const float Unit = 1080f / 768;
        /// <summary>The widest that fits beside a portrait: eight spaces in a row.</summary>
        private const float Widest = 2 * Track.Margin + 8 * Track.Step - 1;

        private GameViewController screen; private Func<Dictionary<SpiritController, SpiritView>> portraits; private readonly List<Corner> corners = new List<Corner>(); private Canvas canvas; private Look look; private Switch button;
        /// <summary>What all portraits but the large one are in, as wide as the screen.</summary>
        private RectTransform table;
        /// <summary>When to look again what there is; and until when to look for room all the time, because something is changing.</summary>
        private float next, stir;
        /// <summary>Whether one spirit is in the middle and all portraits are small, or on their way to it.</summary>
        private bool focused;
        /// <summary>In how many seconds the game moves a portrait now: 0 when it does everything at once.</summary>
        private float pace;
        /// <summary>For how many dots of the screen to one unit everything has been drawn. While the window is being made larger or smaller that stays, and is only stretched.</summary>
        private float dots, seen, since;
        private readonly List<Rect> taken = new List<Rect>(); private readonly List<float> rows = new List<float>();
        /// <summary>Of a panel of a portrait: null unless it is opening or closing.</summary>
        private static readonly FieldInfo turning = AccessTools.Field(typeof(SpiritSubPanel), "_animatingShowOrHide");

        private void Start()
        {
            screen = GetComponent<GameViewController>(); var field = AccessTools.Field(typeof(GameViewController), "_regularSpiritViews");
            portraits = () => (Dictionary<SpiritController, SpiritView>)(field ?? throw new MissingFieldException("GameViewController", "_regularSpiritViews")).GetValue(screen);
        }
        private void OnDestroy() => look?.Forget();

        private void LateUpdate()
        {
            if (enabled && !(GameConstants.UsePhoneInterface || GameConstants.InvertInterface)) try { Go(); } catch (Exception e) { enabled = false; foreach (var c in corners) if (c.View != null) c.Strip.Shown = false; Plugin.Failed("The presence tracks are away for the rest of this game", e); }
        }

        private void Go()
        {
            float now = Time.unscaledTime; bool tick = now >= next; if (tick) { next = now + .1f; Gather(); }
            if (look == null) return; pace = GameConstants.SpiritFocusDuration; Measure(); bool small = false; foreach (var c in corners) if (c.View != null && !c.Inner && !c.Big) small |= c.View.IsMinimized; if (small != focused) { focused = small; stir = now + .25f; Gather(); }
            button.Update(dots); foreach (var c in corners) if (c.View != null && now >= c.Wait)
            {
                try
                {
                    if (c.View.SpiritController == null || !c.View.gameObject.activeInHierarchy) { c.Strip.Shown = c.There = false; c.Place = null; c.Here = null; continue; }
                    // what comes with its portrait is there with it at once
                    float aim = Plugin.Shown.Value && Wanted(c) ? 1 : 0, fade = pace / 2; c.Seen = c.There && fade > 0 ? Mathf.MoveTowards(c.Seen, aim, Time.unscaledDeltaTime / fade) : aim; c.There = true;
                    if (c.Seen == 0 && !Plugin.Shown.Value) { c.Strip.Shown = false; c.Place = null; continue; }
                    // one that cannot be seen now, because its spirit is in the middle, goes along with its portrait all the same
                    if (c.Seen > 0 || c.Strip.Track == null) Fill(c, tick || !c.Strip.Shown); Put(c, tick || now < stir);
                    // while a portrait is dragged to another corner, what is around it fades, and so does the button at its edge
                    c.Strip.Alpha = c.Seen * (!c.Big && c.View.FocusToggleButton != null ? c.View.FocusToggleButton.image.color.a : 1); c.Strip.Shown = c.Seen > 0;
                }
                catch (Exception e)
                {
                    // a spirit that is just being set up, or one that is unknown here: again after a while, less and less often
                    c.Strip.Shown = c.There = false; c.Place = null; c.Wait = now + (1 << Mathf.Min(6, ++c.Failures)); Plugin.Failed("The presence tracks of " + c.View.SpiritController?.Identifier + " are away for a moment", e);
                }
            }
        }

        /// <summary>The portraits that there are now.</summary>
        private void Gather()
        {
            corners.RemoveAll(c => c.View == null); var all = portraits(); if (all != null) foreach (var pair in all) Add(pair.Value); Add(screen.FocusSpiritView);
        }
        private void Add(SpiritView view)
        {
            if (view == null || view.SpiritController == null) return; foreach (var c in corners) if (c.View == view) return;
            if (look == null) { canvas = view.GetComponentInParent<Canvas>(true).rootCanvas; look = new Look(view.PresencePanel, canvas); button = new Switch(screen.InspectionModePanel, look, this); }
            var things = view.MainObjectCanvas != null && view.MainObjectCanvas.transform.parent == view.transform ? view.MainObjectCanvas.transform : null; var frame = view.RectTransform; bool big = view == screen.FocusSpiritView; if (!big) table = (RectTransform)frame.parent;
            corners.Add(new Corner { View = view, Strip = new Strip(view.transform, things), Big = big, Right = frame.pivot.x > .5f, Top = frame.pivot.y > .5f, Inner = Mathf.Abs(view.MinimizedAnchoredPosition.x) > 100 });
        }

        private void Measure()
        {
            float now = canvas.scaleFactor; if (now != seen) { seen = now; since = Time.unscaledTime; } if (now == dots || dots != 0 && Time.unscaledTime < since + .3f) return;
            dots = now; look.Forget(); button.Forget(); foreach (var c in corners) { c.Strip.Forget(); c.Place = null; }
        }

        /// <summary>The spirit in the middle has its strip there, and not at its small portrait as well.</summary>
        private bool Wanted(Corner c) => c.Big || !focused || !screen.FocusSpiritView.gameObject.activeSelf || screen.FocusSpiritView.SpiritController != c.View.SpiritController;

        /// <summary>What is in it. (Not named Update: Unity takes that name for its own in a component, and complains in the game's log about what is in the brackets.)</summary>
        private void Fill(Corner c, bool tick)
        {
            var spirit = c.View.SpiritController; bool other = c.Strip.Track == null || c.Spirit != spirit; if (!tick && !other) return;
            int state = Track.State(spirit); if (!other && c.State == state && Time.unscaledTime < c.Again) return;
            var track = Track.Of(spirit); if (c.Strip.Track != null && c.Strip.Track.Spirit != track.Spirit) { c.Place = null; c.Buttons = false; c.Turn = -1; }
            if (!track.Same(c.Strip.Track)) c.Strip.Draw(track, dots / Unit * Mathf.Min(1, Widest / track.Width), look); c.Spirit = spirit; c.State = state; c.Again = Time.unscaledTime + 3;
        }

        // ---- where

        private void Put(Corner c, bool look)
        {
            var root = c.Strip.Root; var scale = Vector3.one / dots; if (root.localScale != scale) root.localScale = scale; var size = root.sizeDelta / dots * Unit;
            // beside the elements, or below them where the window is too narrow for that
            var goal = c.Big ? new Vector2(-122 - size.x, ((RectTransform)canvas.transform).rect.width * Unit / 2 - 122 - size.x < Reach(c.View) + 6 ? 233 : 194) : Goal(c, size, look);
            if (c.Place == null || pace <= 0) { c.From = c.To = goal; c.Done = 1; }
            else if ((goal - c.To).sqrMagnitude > .01f) { c.From = c.Place.Value; c.To = goal; c.Done = 0; }
            else if (c.Done < 1) c.Done = Mathf.Min(1, c.Done + Time.deltaTime / pace);
            float way = c.Done * (2 - c.Done); var place = Vector2.Lerp(c.From, c.To, way); c.Place = place; var space = c.Big ? (RectTransform)c.View.transform : table; var r = space.rect;
            Vector2 In(Vector2 p) { p /= Unit; return new Vector2(c.Big ? r.center.x + p.x : c.Right ? r.xMax - p.x - size.x / Unit : r.xMin + p.x, r.yMax - p.y); }
            // it starts and ends at whole dots of the screen. The large portrait slides in and out, and takes its strip along as it is
            if (c.Big) { var here = space.position; var at = In(place); if (here == c.Here) c.Off = Whole(space, at) - at; c.Here = here; Put(root, space, at + c.Off); }
            else Put(root, space, c.Done < 1 ? Vector2.Lerp(Whole(space, In(c.From)), Whole(space, In(c.To)), way) : Whole(space, In(c.To)));
        }

        /// <summary>Puts something there whose upper left corner is its pivot: at this point in that space.</summary>
        internal static void Put(RectTransform t, Transform space, Vector2 at) { var point = space.TransformPoint(at); if (t.position != point) t.position = point; }
        /// <summary>The nearest point where a dot of the screen begins.</summary>
        internal Vector2 Whole(Transform space, Vector2 at)
        {
            Vector2 dot = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, space.TransformPoint(at)); return at + new Vector2(Mathf.Round(dot.x) - dot.x, Mathf.Round(dot.y) - dot.y) / canvas.scaleFactor;
        }

        /// <summary>
        /// Where a strip belongs: its corner at the top on the side of the edge of the screen, inwards from that edge and down. In the dots of a screen of 1080 lines.
        /// </summary>
        private Vector2 Goal(Corner c, Vector2 size, bool look)
        {
            var frame = Side(Final(c.View.RectTransform, c).At, c.Right); Vector2 In(float x, float y) => new Vector2(frame.xMin + x, frame.yMin + y);
            // at the top the left one stays clear of the elements of the spirit in the middle above it, and the right one of the lines of a replay (another plugin) below it
            if (focused) return c.Inner ? In((c.Right ? 0 : 1) - size.x, -3) : c.Top ? c.Right ? In(86, 0) : In(104, 19) : In(c.Right ? -22 : 6, -79);
            if (!c.Inner) { Watch(c); if (!c.Aside) return In(c.Right ? 133 : 128, 86); }
            // the fifth and the sixth are small even then. They are where the others have their cards, and there is where a strip goes that makes way
            if (look || c.Room.width == 0) Look(c, new Vector2(frame.xMin + (c.Inner ? c.Right ? 14 : 17 : 395), c.Top ? frame.yMin + 172 : Low(c, size.y)), size); return c.Room.position;
        }

        /// <summary>What the game has at this portrait now that a strip makes way for.</summary>
        private void Watch(Corner c)
        {
            var v = c.View; var growth = v.GrowthPanel; bool grown = false;
            if (growth != null)
            {
                if (turning?.GetValue(growth) == null) { c.Rest = growth.RectTransform.anchoredPosition; c.Scale = growth.transform.localScale.x; }
                // while a presence is chosen the large tracks are there instead, and then the choices of growth again
                grown = growth.IsShowing || c.Grown && v.PresencePanel != null && v.PresencePanel.IsShowing;
            }
            // the name of the player, a deck, the signs of effects: until the next turn. A button is away whenever the game is busy, so its place stays free from then on
            int turn = v.SpiritController.GameController.TurnIndex; bool button = On(v.SpecialRuleButton) || On(v.SpiritScenarioButton); if (button) c.Buttons = true;
            if (button || On(v.PlayerMarker) || On(v.ProgressionDeckView) || Any(v.EffectIndicators) || Any(v.SpecialRuleLocationViews)) c.Turn = turn; bool aside = c.Buttons || c.Turn == turn;
            if (aside && !c.Aside) c.Room = default; if (grown != c.Grown || aside != c.Aside) stir = Time.unscaledTime + .25f; c.Grown = grown; c.Aside = aside;
        }

        /// <summary>
        /// How far down the strips are at the bottom that make way, in one row on each side. If it only takes a little to be clear of the choices of growth of the
        /// spirit in that corner, they are so from the start and need not move for them.
        /// </summary>
        private float Low(Corner c, float height)
        {
            const float best = 72, least = 44; foreach (var o in corners) if (o.View != null && !o.Big && !o.Inner && !o.Top && o.Right == c.Right) c = o; float top = Side(Final(c.View.RectTransform, c).At, c.Right).yMin;
            if (c.View.GrowthPanel == null) return top + best; float clear = Side(Final(c.View.GrowthPanel.RectTransform, c).At, c.Right).yMin - 3 - height - top; return top + (clear >= least && clear < best ? clear : best);
        }

        /// <summary>Looks where there is room now. What is found has to be found twice: the game may be about to lay out its cards anew.</summary>
        private void Look(Corner c, Vector2 best, Vector2 size)
        {
            float now = Time.unscaledTime; var found = Room(c, new Rect(best, size)); bool Same(Rect a, Rect b) => (a.position - b.position).sqrMagnitude < .25f && a.size == b.size;
            if (c.Room.width == 0 || c.Place == null) c.Room = c.Found = found;
            else if (!Same(found, c.Found)) { c.Found = found; c.Since = now; stir = Mathf.Max(stir, now + .05f); }
            else if (!Same(found, c.Room) && (c.Done < 1 || now > c.Since + .6f || Hit(c.Room, out _))) c.Room = found;
        }

        /// <summary>
        /// The nearest place where nothing of the game is, from the one that would be the best: farther inwards, up to the middle of the screen, or past the rows of cards.
        /// </summary>
        private Rect Room(Corner c, Rect best)
        {
            taken.Clear(); void Add(Rect r, float x, float y) => taken.Add(Rect.MinMaxRect(r.xMin - x, r.yMin - y, r.xMax + x, r.yMax + 3));
            foreach (var o in corners) if (o.View != null && !o.Big && !o.Inner && o.Right == c.Right)
            {
                // the cost of a card and its elements stand out from it. What has nothing in it only keeps a place in the row
                if (On(o.View.PlayAreaView)) { var row = o.View.PlayAreaView.CardParent; for (int i = 0; i < row.childCount; i++) { var t = row.GetChild(i); if (t.childCount > 0 && t.gameObject.activeSelf) Add(Side(Final((RectTransform)t, o).At, c.Right), 20, 22); } }
                if (o.Grown) Add(Side(Final(o.View.GrowthPanel.RectTransform, o).At, c.Right), 3, 3); if (c.Inner && o.Aside) Add(o.Room, 14, 3);
            }
            rows.Clear(); rows.Add(best.yMin); foreach (var t in taken) { float y = c.Top ? t.yMax : t.yMin - best.height; if (c.Top ? y > best.yMin : y < best.yMin) rows.Add(y); } rows.Sort(); if (!c.Top) rows.Reverse();
            float end = Mathf.Max(best.xMax, table.rect.width / 2 * Unit); foreach (float y in rows) { var r = new Rect(best.x, y, best.width, best.height); while (Hit(r, out var t)) r.x = t.xMax; if (r.xMax <= end) return r; }
            return best;
        }
        private bool Hit(Rect r, out Rect by) { foreach (var t in taken) if (r.xMax > t.xMin + .1f && r.xMin < t.xMax - .1f && r.yMax > t.yMin + .1f && r.yMin < t.yMax - .1f) { by = t; return true; } by = default; return false; }

        /// <summary>
        /// Where a part of a portrait is when everything has come to rest: the portrait as large as it is going to be, its choices of growth where they open. In the
        /// space of the table; and how large one unit in it is then.
        /// </summary>
        private (Rect At, float Scale) Final(RectTransform t, Corner o)
        {
            var v = o.View; bool whole = t == v.RectTransform; Rect up = table.rect; float unit = 1; if (!whole) (up, unit) = Final((RectTransform)t.parent, o); Vector2 at = t.anchoredPosition, size = t.sizeDelta, from = t.anchorMin, wide = t.anchorMax - from, pivot = t.pivot; float scale = t.localScale.x;
            if (whole) { at = v.IsMinimized ? v.MinimizedAnchoredPosition : v.NormalAnchoredPosition; size = v.IsMinimized ? v.MinimizedSizeDelta : v.NormalSizeDelta; } else if (v.GrowthPanel != null && t == v.GrowthPanel.transform) { at = o.Rest; scale = o.Scale; }
            size = (size + Vector2.Scale(wide, up.size) / unit) * (scale *= unit); return (new Rect(up.min + Vector2.Scale(up.size, from + Vector2.Scale(wide, pivot)) + at * unit - Vector2.Scale(pivot, size), size), scale);
        }
        /// <summary>The same in the dots of a screen of 1080 lines: inwards from the edge of the screen on that side, and down from the top.</summary>
        private Rect Side(Rect r, bool right) { var all = table.rect; return new Rect((right ? all.xMax - r.xMax : r.xMin - all.xMin) * Unit, (all.yMax - r.yMax) * Unit, r.width * Unit, r.height * Unit); }

        /// <summary>How far the row of elements of the spirit in the middle goes to the right.</summary>
        private float Reach(SpiritView v) { float x = 0; var all = (RectTransform)canvas.transform; if (v.ElementIndicators != null) foreach (var e in v.ElementIndicators) if (On(e)) x = Mathf.Max(x, (all.InverseTransformPoint(e.RectTransform.TransformPoint(e.RectTransform.rect.max)).x - all.rect.xMin) * Unit); return x; }

        private static bool On(Component o) => o != null && o.gameObject.activeInHierarchy;
        private static bool Any(Component[] all) { if (all != null) foreach (var o in all) if (On(o)) return true; return false; }
    }
}
