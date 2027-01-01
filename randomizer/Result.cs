// What has been rolled, in front of the window. It is a small show: the parchment opens, the spirits come into their frames one after the other, the boards are laid on
// the sea, the flag of the adversary is planted, and the difficulty counts up. A click brings all of it at once. Only what has been drawn anew moves, and nothing plays
// about before it comes: a die that flew in and spirits that turned like reels were too flippant for this game.
// The wood with the dice stays in front of it, so the next roll is a click at the same place.
//   Everything that moves is a Step: when it begins, how long it takes, and what it looks like in between. So the sheet can be written anew in the middle of it, as soon
//   as a room brings a change, and goes on where it was.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Result
    {
        private sealed class Step { public float From, Takes, Was = -1; public Action<float> Looks; public Action Begins; public bool Frame; }
        /// <summary>A board on the sea. Large, Strong: how it is at the moment; Home: the same for who lives there.</summary>
        private sealed class Piece { public string Board; public RectTransform Box, Name, Spirit; public Image Picture; public CanvasGroup Group; public float Large = 1, Home = 1; public bool Long, Small; }
        private sealed class Head { public char What; public Button Again, Hold; public Image Lock; }

        private const float W = Window.Wide, H = Window.High - Window.Wood, Left = 118, Right = 1162;     // the parchment without its rim
        private static readonly Color Gold = new Color(1, .8f, .36f), Dim = new Color(.957f, .902f, .784f, .75f);
        private readonly Window window; private readonly Canvas canvas; private readonly RectTransform box, sheet; private readonly CanvasGroup paper; private readonly Image shaded; private RectTransform content; private Table Table => window.Table;
        private readonly List<Step> steps = new List<Step>(); private readonly List<Piece> pieces = new List<Piece>(); private readonly List<Head> heads = new List<Head>(); private readonly Dictionary<string, Head> own = new Dictionary<string, Head>(); private Rect sea;
        private float clock, before, lead, end, laid, lies; private int frame; private bool over = true, blinks, rushed; private string fresh = "", shows;

        public bool Open => box.gameObject.activeSelf;
        /// <summary>Not everything is there yet.</summary>
        public bool Runs => Open && !over;

        /// <summary>wood: what stays in front of it.</summary>
        public Result(Window window, Transform parent, Transform wood)
        {
            this.window = window; box = Look.New("Result", parent).Fill(); box.offsetMin = new Vector2(0, Window.Wood); box.SetSiblingIndex(wood.GetSiblingIndex()); canvas = parent.GetComponent<Canvas>();
            var shade = Look.New("Dark", box).Fill(); var beside = shade.gameObject.AddComponent<Button>(); beside.transition = Selectable.Transition.None; beside.navigation = Look.None; beside.onClick.AddListener(() => { if (Runs) Rush(); else Close(); }); shaded = Look.Paint(shade, null, Color.clear, true);
            sheet = Look.New("Parchment", box); sheet.sizeDelta = new Vector2(W, H); paper = sheet.gameObject.AddComponent<CanvasGroup>(); var leaf = Look.New("Leaf", sheet, -3, -23, 1304, 778); Look.Paint(leaf, "PhaseSpirit");
            var hit = Look.New("Rush", sheet, 70, 30, 1140, H - 30); Look.Paint(hit, null, Color.clear, true); var rush = hit.gameObject.AddComponent<Button>(); rush.transition = Selectable.Transition.None; rush.navigation = Look.None; rush.onClick.AddListener(Rush);
            Look.Say(Look.New("Title", sheet, 440, 44, 400, 44), Words.Of("이번 게임", "This Game"), 30, Look.Ink, TextAlignmentOptions.Center, Look.OfTitles);
            var close = Look.New("Back", sheet, 1182, 24, 44, 44); var gem = Look.Icon(close, "GemButton"); Look.Press(close, gem, Close, PointerSFX.PointerDownEffect.ClickBack); Look.Icon(Look.New("Cross", close, 11, 11, 22, 22), Signs.Cross, new Color(.22f, .03f, .02f, .9f));
            box.gameObject.SetActive(false);
        }

        // ---- it comes, and it goes

        /// <summary>what: the parts that have been drawn anew (Locks.All). None: a roll has been taken back, or somebody only wants to see it.</summary>
        public void Begin(string what)
        {
            bool there = blinks = Open; fresh = what; shows = null; clock = 0; before = -1; frame = Time.frameCount; over = rushed = false; window.Typing.Close(true); window.Choices.Close(); box.gameObject.SetActive(true); steps.Clear(); paper.alpha = 1; sheet.localScale = Vector3.one; shaded.color = new Color(0, 0, 0, .74f); lead = .15f;
            if (!there)
            {
                bool all = what.Length > 1 || what == "S" && Table.Situation.Wave; lead = all ? .4f : .12f; Frame(0, .15f, u => shaded.color = new Color(0, 0, 0, .74f * u));
                if (all) Frame(0, .28f, u => { paper.alpha = Mathf.Clamp01(u * 2.5f); float k = .55f + .45f * Back(u); sheet.localScale = new Vector3(k, k, 1); }, () => Sound("Panel-Enter"));
                else Frame(0, .16f, u => { paper.alpha = u; float k = .94f + .06f * Out(u); sheet.localScale = new Vector3(k, k, 1); });
            }
            Show(); Tick();
        }
        /// <summary>All of it at once.</summary>
        public void Rush() { if (Runs) rushed = true; }
        public void Close() { if (!Open) return; box.gameObject.SetActive(false); over = true; }

        private static float Out(float u) => 1 - (1 - u) * (1 - u) * (1 - u);
        /// <summary>A little too far, and back.</summary>
        private static float Back(float u) { u--; return 1 + 2.3f * u * u * u + 1.3f * u * u; }
        private static void Sound(string name, float loud = 1) => EffectsHelper.PlayEffect(name, true, loud);

        private void Frame(float from, float takes, Action<float> looks, Action begins = null) => steps.Add(new Step { From = from, Takes = takes, Looks = looks, Begins = begins, Frame = true });
        private void At(float from, float takes, Action<float> looks, Action begins = null) => steps.Add(new Step { From = from, Takes = takes, Looks = looks, Begins = begins });

        public void Tick()
        {
            if (!Open) return;
            // the lobby needs a moment to become another one, and that is not to be taken from the show: no picture counts for more than it may
            if (frame != Time.frameCount) { frame = Time.frameCount; clock += Mathf.Min(Time.unscaledDeltaTime, .06f); } if (rushed) clock = 99;
            if (!over) foreach (var s in steps) { if (!rushed && s.Begins != null && before < s.From && clock >= s.From) s.Begins(); float u = Mathf.Clamp01((clock - s.From) / s.Takes); if (u != s.Was) { s.Was = u; s.Looks(u); } }
            if (!over || Time.unscaledTime < laid || Time.frameCount % 20 == 0) Lay(); before = clock; if (clock >= end) over = true;
        }

        // ---- what is on it

        /// <summary>Something may have changed.</summary>
        public void Show()
        {
            if (!Open || Table.Situation == null) return; var s = Table.Situation; var now = s.Now;
            string text = string.Join("|", string.Join(",", now.Seats.Select(x => x.Spirit + "_" + x.Aspect + "@" + Who(x))), string.Join(",", now.Boards), now.Thematic, now.Islands, now.Adversary, now.Level, now.Second, now.SecondLevel, now.Scenario, now.Difficulty); if (text != shows) { shows = text; Write(s); } Marks();
        }
        private string Who(Seat seat) => Table.Situation.Room ? Table.Situation.People.Find(p => p.Actor == seat.Player)?.Name ?? "" : "";

        private void Write(Situation all)
        {
            if (content != null) UnityEngine.Object.Destroy(content.gameObject); content = Look.New("Content", sheet, 0, 0, W, H); steps.RemoveAll(s => !s.Frame); pieces.Clear(); heads.Clear(); own.Clear(); over = false; laid = Time.unscaledTime + 1;
            var s = all.Now; int n = s.Seats.Count; bool Drawn(char what) => fresh.IndexOf(what) >= 0; float at = lead;

            // the spirits
            float side = n <= 4 ? 182 : n == 5 ? 170 : 150, gap = n <= 4 ? 26 : 14, wide = side + 16, tall = side + 80, x = (W - n * wide - (n - 1) * gap) / 2; const float top = 98; var coming = s.Seats.Where(z => Drawn('S') && !Table.Locks.One.Contains(z.Spirit)).ToList();
            Headed('S', Words.Of("정령", "Spirits"), 236, 60);
            bool aspects = s.Seats.Any(z => z.Aspect != ""); for (int i = 0; i < n; i++) { bool comes = coming.Contains(s.Seats[i]); Card(i, s.Seats[i], x + i * (wide + gap), top, wide, tall, side, comes ? at : -1, coming.Count == 1 && Table.Sets, aspects); if (comes) at += .28f; }
            if (Drawn('M')) at = Mathf.Max(at, .55f); float below = top + tall + 12;          // for so long the lobby moves the boards itself
            if (n == 0) Look.Say(Look.New("Nobody", content, 340, top + 80, 600, 60), Words.Of("아직 정령이 없습니다.", "There are no spirits yet."), 22, Look.Pale, TextAlignmentOptions.Center, Look.OfTitles);

            // the island
            Headed('M', Words.Of("지도와 배치", "Map and Layout"), Left, below); string map = s.Islands ? Words.Of("군도", "Archipelago") : s.Thematic ? Words.Of("테마 지도", "Thematic Map") : Words.Of("균형 지도", "Balanced Map"); var kind = Look.Say(Look.New("Kind", content, Left + 260, below, 262, 28), map, 17, Look.Soft, TextAlignmentOptions.Right, Look.OfTitles); Sea(s, below + 32, 632 - below - 32);
            for (int i = 0; i < s.Boards.Count; i++) { var piece = Board(s, i); if (Drawn('M')) { float from = at + i * .08f; At(from, .22f, u => { piece.Large = 1.6f - .6f * Out(u); piece.Group.alpha = Mathf.Clamp01(u * 2); }, () => Sound("Piece-EndDrag", .7f)); } }
            if (Drawn('M')) { float from = at; At(from, .2f, u => kind.alpha = u); at += s.Boards.Count * .08f + .14f; }
            if (Drawn('M') || coming.Count > 0) { for (int i = 0; i < pieces.Count; i++) { var piece = pieces[i]; At(at + i * .04f, .24f, u => piece.Home = u <= 0 ? 0 : Back(u)); } at += .18f; }

            // who has landed on it, and how
            const float here = 664; Headed('A', Words.Of("적대국", "Adversary"), here, below); Headed('C', Words.Of("시나리오", "Scenario"), here, below + 110); var foes = new[] { new KeyValuePair<string, int>(s.Adversary, s.Level), new KeyValuePair<string, int>(s.Second, s.SecondLevel) }.Where(f => f.Key != null).ToList();
            if (foes.Count == 0) Nothing(Words.Of("적대국 없음", "No adversary"), here, below + 31, Drawn('A') ? at : -1); else for (int i = 0; i < foes.Count; i++) { float w = (Right - here - (foes.Count - 1) * 12) / foes.Count; Foe(foes[i].Key, foes[i].Value, here + i * (w + 12), below + 31, w, Drawn('A') ? at + i * .16f : -1, foes.Count > 1); }
            if (Drawn('A')) at += .3f + .05f * foes.Select(f => f.Value).DefaultIfEmpty(0).Max();
            if (s.Scenario == null) Nothing(Words.Of("시나리오 없음", "No scenario"), here, below + 141, Drawn('C') ? at : -1); else Story(s.Scenario, here, below + 141, Right - here, Drawn('C') ? at : -1); if (Drawn('C')) at += .3f;

            // how hard it is
            float middle = s.Difficulty > 9 ? 165 : 153; var hard = Look.New("Difficulty", content, Words.Korean ? 940 : 964, 36, 220, 60); Look.Say(Look.New("Text", hard, 0, 9, 128, 44), Words.Of("난이도", "Difficulty"), 22, Look.Ink, TextAlignmentOptions.Right, Look.OfTitles); var light = Look.Icon(Look.New("Light", hard).Around(middle, 30, 130, 130), Look.Picture("SunGlow"), Color.clear); var number = Look.Say(Look.New("Number", hard).Around(middle, 30, 76, 56), s.Difficulty.ToString(), 46, Look.Red, TextAlignmentOptions.Center, Look.OfTitles);
            if (fresh.Any(c => c != 'S'))
            {
                float from = at; At(from, .4f, u => { number.Set(Mathf.RoundToInt(s.Difficulty * Out(u)).ToString()); number.alpha = u <= 0 ? 0 : 1; }); At(from + .4f, .5f, u => { float k = 1 + .5f * Mathf.Sin(Mathf.Sqrt(u) * Mathf.PI); number.rectTransform.localScale = new Vector3(k, k, 1); light.color = new Color(1, .75f, .3f, u <= 0 ? 0 : .9f * (1 - u)); }, () => Sound("StartOfPhase-Arrive", .8f)); at += .55f;
            }

            // and then
            if (fresh == "" && blinks) { var whole = content.gameObject.AddComponent<CanvasGroup>(); At(0, .2f, u => whole.alpha = .25f + .75f * u); }
            var go = Look.Chip(content, "Leave", Right - 196, 590, 168, 42, Words.Of("로비로", "To the lobby"), 21, window.Close); go.Label.font = number.font; var ready = go.Box.gameObject.AddComponent<CanvasGroup>();
            At(at, .18f, u => { ready.alpha = u; ready.blocksRaycasts = u >= 1; }); end = steps.Max(z => z.From + z.Takes);
        }

        /// <summary>The name of a part, with what draws it again and what holds it.</summary>
        private void Headed(char what, string text, float x, float y)
        {
            var name = Look.Say(Look.New("Head " + what, content, x, y, 220, 28), text, 20, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles); float after = x + name.GetPreferredValues(text).x + 10; var head = new Head { What = what }; heads.Add(head);
            var again = Look.New("Again", name.transform, after - x, 1, 26, 26); head.Again = Look.Press(again, Look.Icon(Look.New("Flip", again).Fill(3, 3), "Flip", Look.Brown), () => Table.Roll(what)); Look.Paint(again, null, Color.clear, true);
            var hold = Look.New("Hold", name.transform, after - x + 28, 1, 26, 26); head.Lock = Look.Icon(Look.New("Lock", hold).Fill(4, 4), Signs.Unlocked, Look.Soft); head.Hold = Look.Press(hold, head.Lock, () => Table.Lock(what)); Look.Paint(hold, null, Color.clear, true);
        }
        /// <summary>What can be drawn again and what is locked. Who only looks on sees the locks that are closed.</summary>
        private void Marks()
        {
            var t = Table; foreach (var h in heads) { bool locked = t.Locks[h.What]; h.Again.Set(t.Sets && (h.What == 'S' || !t.Situation.Wave)); h.Again.interactable = t.Rolls1(h.What); h.Hold.Set(h.What == 'S' || !t.Situation.Wave ? t.Sets || locked : false); h.Hold.interactable = t.Sets; h.Lock.sprite = locked ? Signs.Locked : Signs.Unlocked; h.Lock.Set(locked ? Look.Red : Look.Soft); }
            foreach (var one in own) { bool all = t.Locks.Spirits, locked = all || t.Locks.One.Contains(one.Key); one.Value.Hold.Set(t.Sets || locked); one.Value.Hold.interactable = t.Sets && !all; one.Value.Lock.sprite = locked ? Signs.Locked : Signs.Unlocked; one.Value.Lock.Set(locked ? new Color(1, .42f, .3f) : Dim); }
        }

        // ---- a spirit

        private const float Edge = 11;
        /// <summary>from: when it comes; less than 0 if it is there already. calls: the spirit is heard, which for those who look on the game itself sees to. low: there is a line for aspects, if not on this card then on another.</summary>
        private void Card(int i, Seat seat, float x, float y, float wide, float tall, float side, float from, bool calls, bool low)
        {
            var spirit = Facts.Spirit(seat.Spirit); var aspect = seat.Aspect == "" ? null : Facts.Aspect(seat.Spirit, seat.Aspect); var card = Look.New("Spirit " + (i + 1), content).Around(x + wide / 2, y + tall / 2, wide, tall); var light = Look.Paint(Look.New("Light", card, -24, -24, wide + 48, tall + 48), "SquareGlowSliced", Color.clear); Look.Paint(Look.New("Wood", card).Fill(), "BrownBox");
            var hole = Look.New("Hole", card, 8, 8, side, side); hole.gameObject.AddComponent<RectMask2D>(); Look.Paint(Look.New("Dark", hole).Fill(), null, new Color(0, 0, 0, .3f)); Look.Icon(Look.New("Sun", hole).Fill(-20, -20), Look.Picture("SunGlow"), new Color(.95f, .78f, .5f, .3f)); var portrait = Look.Icon(Look.New("Portrait", hole, 0, 0, side, side), Look.Portrait(seat.Spirit, seat.Aspect), Color.white);
            var words = Look.New("Words", card, Edge, side + 10, wide - 2 * Edge, tall - side - 14); var shown = words.gameObject.AddComponent<CanvasGroup>(); string who = Who(seat), title = Words.Shown(spirit?.Title ?? seat.Spirit); var name = Look.Say(Look.New("Name", words), title, 19, Look.Cream, TextAlignmentOptions.Center, Look.OfTitles); float room = wide - 2 * Edge, first = who == "" ? -2 : 1;
            if (low && (aspect != null || name.GetPreferredValues(title).x <= room)) name.rectTransform.At(0, first, room, 41 - first); else name.rectTransform.At(0, 1, room, 60); name.enableWordWrapping = true; name.Fits(12);          // names of one line are beside each other
            if (aspect != null) Look.Say(Look.New("Aspect", words, 0, 41, room, 19), Words.Of("양상: ", "Aspect: ") + Words.Shown(aspect.Title), 15, Gold, TextAlignmentOptions.Center).Fits(10);
            CanvasGroup named = null; if (who != "") { var band = Look.New("Who", card, 8, side - 18, side, 26); Look.Paint(band, null, new Color(0, 0, 0, .62f)); Look.Say(Look.New("Text", band).Fill(6, 1), who, 15, Look.Cream, TextAlignmentOptions.Center).Fits(9); named = band.gameObject.AddComponent<CanvasGroup>(); }
            var hold = Look.New("Hold", card, wide - 38, 10, 28, 28); var back = Look.Icon(Look.New("Back", hold).Fill(), Signs.Dot, new Color(0, 0, 0, .55f)); var sign = Look.Icon(Look.New("Lock", hold).Fill(6, 6), Signs.Unlocked, Dim); var button = Look.Press(hold, sign, () => Table.Lock(seat.Spirit)); Look.Paint(hold, null, Color.clear, true); own[seat.Spirit] = new Head { Hold = button, Lock = sign };
            if (from < 0) return; var locks = hold.gameObject.AddComponent<CanvasGroup>();

            // until then its frame is empty
            At(from, .15f, u => portrait.color = new Color(1, 1, 1, u)); At(from, .3f, u => { float k = 1 + .1f * Mathf.Sin(u * Mathf.PI); card.localScale = new Vector3(k, k, 1); }, () => { Sound("Card-Flip"); if (calls) Lobby.Call(seat.Spirit, seat.Aspect); }); At(from, .6f, u => light.color = new Color(1, .8f, .35f, u <= 0 ? 0 : 1 - u));
            At(from, .2f, u => { shown.alpha = locks.alpha = u; locks.blocksRaycasts = u >= 1; words.anchoredPosition = new Vector2(Edge, -(side + 10) - 10 * (1 - Out(u))); if (named != null) named.alpha = u; });
        }

        // ---- the island, as it lies in the lobby

        private void Sea(Setup s, float y, float tall)
        {
            var frame = Look.New("Sea", content, Left, y, 522, tall); Look.Paint(frame, "BrownBox"); var water = Look.New("Water", frame).Fill(6, 6); water.gameObject.AddComponent<RectMask2D>(); var waves = Look.New("Waves", water).Fill(); var like = Lobby.Sea(s.Thematic); var image = waves.gameObject.AddComponent<Image>(); image.raycastTarget = false; image.sprite = like?.sprite; image.type = like == null ? Image.Type.Simple : like.type; image.pixelsPerUnitMultiplier = 2; image.color = image.sprite == null ? new Color(.2f, .42f, .58f) : new Color(.72f, .78f, .84f); island = Look.New("Island", water).Fill(); sea = new Rect(0, 0, 510, tall - 12);
        }
        private RectTransform island;
        private Piece Board(Setup s, int i)
        {
            var b = Facts.Board(s.Boards[i]); var piece = new Piece { Board = s.Boards[i], Box = Look.New("Board " + s.Boards[i], island) }; piece.Group = piece.Box.gameObject.AddComponent<CanvasGroup>(); piece.Picture = Look.Icon(piece.Box, Look.Picture(s.Boards[i]), Color.white); string text = b?.Shown ?? s.Boards[i];
            piece.Long = text.Length > 1; piece.Name = Look.New("Name", island); Look.Icon(Look.New("Back", piece.Name).Fill(), piece.Long ? Signs.Pill : Signs.Dot, new Color(0, 0, 0, .66f)); Look.Say(Look.New("Text", piece.Name).Fill(1, 1), text, 15, Look.Cream, TextAlignmentOptions.Center, Look.OfTitles).Fits(8);
            if (i < s.Seats.Count) { piece.Spirit = Look.New("Spirit", island); Look.Icon(Look.New("Rim", piece.Spirit).Fill(-2, -2), Signs.Dot, Look.Cream); Look.Icon(Look.New("Back", piece.Spirit).Fill(), Signs.Dot, new Color(.16f, .1f, .06f)); Look.Icon(Look.New("Portrait", piece.Spirit).Fill(-1, -1), Look.Painted(s.Seats[i].Spirit, s.Seats[i].Aspect)); }
            pieces.Add(piece); return piece;
        }
        /// <summary>Puts the boards where the lobby has them. It moves them for a moment when they are new, and islands push each other about.</summary>
        private void Lay()
        {
            if (pieces.Count == 0) return; var all = Lobby.Island().Where(l => pieces.Any(p => p.Board == l.Board)).ToList(); foreach (var p in pieces) { bool there = all.Count == pieces.Count; p.Box.Set(there); p.Name.Set(there); p.Spirit?.Set(there); } if (all.Count != pieces.Count) return; float lie = all.Sum(l => l.At.x + 3 * l.At.y); if (Mathf.Abs(lie - lies) > .05f) { lies = lie; laid = Mathf.Max(laid, Time.unscaledTime + .5f); }
            Vector2 low = all.Select(l => l.Low).Aggregate(Vector2.Min), high = all.Select(l => l.High).Aggregate(Vector2.Max), size = high - low; float scale = Mathf.Min((sea.width - 24) / size.x, (sea.height - 20) / size.y, 210 / all[0].Size.x);
            foreach (var l in all)
            {
                var p = pieces.First(z => z.Board == l.Board); Vector2 Put(Vector2 v) => new Vector2(sea.width / 2 + (v.x - (low.x + high.x) / 2) * scale, sea.height / 2 - (v.y - (low.y + high.y) / 2) * scale); var at = Put(l.At); p.Box.Around(at.x, at.y, l.Size.x * scale, l.Size.y * scale); p.Box.localEulerAngles = new Vector3(0, 0, l.Turn); p.Box.localScale = new Vector3(p.Large, p.Large, 1); bool small = l.Size.x * scale * canvas.scaleFactor < 200; if (small != p.Small) { p.Small = small; if (small) Look.Small(p.Picture, p.Board, 256); else p.Picture.sprite = Look.Picture(p.Board); }
                float round = Mathf.Clamp(l.Size.y * scale * .2f, 15, 24), home = Mathf.Clamp(l.Size.y * scale * .46f, 26, 64); if (p.Long) round *= 1.9f; at = Put(l.Name); p.Name.Around(at.x, at.y, round, round); p.Name.localScale = Vector3.one * (p.Large > 1.01f ? 0 : 1); if (p.Spirit == null) continue; at = Put(l.Home); p.Spirit.Around(at.x, at.y, home, home); p.Spirit.localScale = new Vector3(p.Home, p.Home, 1);
            }
        }

        // ---- the adversaries and the scenario

        private const float Slips = 70;
        private RectTransform Slip(string name, float x, float y, float w, float from, out CanvasGroup group)
        {
            var slip = Look.New(name, content, x, y, w, Slips); Look.Paint(slip, "ParchmentBoxBrownOutline"); group = slip.gameObject.AddComponent<CanvasGroup>(); if (from < 0) return slip; var g = group; At(from, .2f, u => { g.alpha = u; slip.anchoredPosition = new Vector2(x + 50 * (1 - Out(u)), -y); }); return slip;
        }
        private void Nothing(string text, float x, float y, float from) { var label = Look.Say(Look.New("Nothing", content, x + 4, y, 400, 40), text, 20, Look.Pale, TextAlignmentOptions.Left, Look.OfTitles); if (from >= 0) At(from, .25f, u => label.alpha = u); }
        /// <summary>A picture that comes down on the paper.</summary>
        private void Stamp(RectTransform picture, float from, string sound)
        {
            if (from < 0) return; var group = picture.gameObject.AddComponent<CanvasGroup>(); At(from + .06f, .2f, u => { float k = 1 + 1.1f * (1 - u) * (1 - u); picture.localScale = new Vector3(k, k, 1); group.alpha = Mathf.Clamp01(u * 2.5f); }, () => Sound(sound));
        }
        private void Foe(string id, int level, float x, float y, float w, float from, bool half)
        {
            var slip = Slip("Adversary " + id, x, y, w, from, out _); float wide = half ? 64 : 88; var flag = Look.New("Flag", slip).Around(10 + wide / 2, Slips / 2, wide, 56); var cloth = Look.Picture(id); if (cloth != null) { float k = Mathf.Min((wide - 2) / cloth.rect.width, 54 / cloth.rect.height); Look.Paint(Look.New("Seam", flag).Around(wide / 2, 28, cloth.rect.width * k + 2, cloth.rect.height * k + 2), null, new Color(.15f, .09f, .05f)); } Look.Icon(Look.New("Cloth", flag).Fill(1, 1), cloth, Color.white); Stamp(flag, from, "Intro-Flag"); float after = wide + 20;
            string Level(int l) => l == 0 ? Words.Of("기본 레벨", "Base level") : Words.Of("레벨 ", "Level ") + l; var name = Look.Say(Look.New("Name", slip, after, half ? 4 : 7, half ? w - after - 8 : w - after - 128, half ? 36 : 56), Words.Shown(Facts.Adversary(id)?.Title ?? id), half ? 17 : 23, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles); name.enableWordWrapping = true; name.Fits(half ? 11 : 14);
            var says = Look.Say(half ? Look.New("Level", slip, after, 40, w - after - 8, 25) : Look.New("Level", slip, w - 126, 7, 114, 56), Level(level), half ? 19 : 26, Look.Red, half ? TextAlignmentOptions.Left : TextAlignmentOptions.Right, Look.OfTitles).Fits(12); if (from < 0) return;
            At(from + .24f, .08f + .05f * level, u => { says.Set(Level(Mathf.FloorToInt(u * level + .001f))); says.alpha = u <= 0 ? 0 : 1; });
        }
        private void Story(string id, float x, float y, float w, float from)
        {
            var slip = Slip("Scenario " + id, x, y, w, from, out _); var picture = Look.New("Picture", slip).Around(10 + 44, Slips / 2, 88, 60); Look.Icon(picture, Look.Picture(id), Color.white); Stamp(picture, from, "Card-Reveal"); string text = Facts.Scenario(id) is Scenario story ? Words.Shown(story.Title) : Words.Of("두 번째 웨이브", "Second Wave");
            var name = Look.Say(Look.New("Name", slip, 108, 7, w - 120, 56), text, 23, Look.Ink, TextAlignmentOptions.Left, Look.OfTitles); name.enableWordWrapping = true; name.Fits(14);
        }
    }
}
