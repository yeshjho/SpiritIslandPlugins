// What one types in: the field, the number of results, the list of conditions and their values under it, and beside it the question mark
// and, among the power cards, the two boxes. In the library it is at the top of a tab, in a game over the window of a deck.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandCardSearch
{
    internal sealed class Bar
    {
        /// <summary>What the bar takes from the top of a tab: with that one line of the list covers no tile. The vines of the title hang into it.</summary>
        public const float Height = 84;
        private const float Width = 600, Top = 23, Over = 10, Size = 36, Beside = 7, Under = 2, Line = 26, Chip = 22, Gap = 4, Edge = 4;

        private readonly RectTransform place, list, under; private readonly bool korean; private readonly Condition[] conditions; private readonly Action search;
        private readonly TMP_FontAsset font, small; private readonly TMP_InputField field; private readonly TextMeshProUGUI count, note; private readonly Image sheet; private readonly GameObject clear; private readonly Help help;
        private readonly bool deck; private float width = Width;
        private float boxes, room;                                   // how wide the boxes are, and the tab or the window

        private readonly List<Spot> choices = new List<Spot>();
        private List<Query.Proposal> proposals = new List<Query.Proposal>(); private Query.Proposal tab; private string listed; private int listedAt = -1; private List<Entry> known;

        private string typed = "", asked = ""; private int caret, put; private float changed, taken; private int focused = -9, back; private bool escape, left;

        /// <summary>What is searched for.</summary>
        public string Text => asked;
        /// <summary>How many there are; -1: nothing is searched for.</summary>
        public int Count = -1;
        /// <summary>Why nothing is found, if there is more to say than that.</summary>
        public string Says;
        /// <summary>Of a deck: what is somewhere else, and how to get there.</summary>
        public string Elsewhere; public Action Goes;
        /// <summary>What is in the tab, once that is known: another list whenever that changes.</summary>
        public List<Entry> Things;
        /// <summary>Somebody has been in the field.</summary>
        public bool Used { get; private set; }
        public bool KeepsEscape => field != null && field.isActiveAndEnabled && (escape || field.isFocused || help.Open);
        /// <summary>The field has the keyboard.</summary>
        public bool Typing => field.isFocused;

        /// <summary>place: a new one in the tab or the window. screen: where the fonts are.</summary>
        public Bar(RectTransform place, Component screen, bool korean, Condition[] conditions, Action search)
        {
            this.place = place; this.korean = korean; this.conditions = conditions; this.search = search; deck = conditions == Condition.OfDecks; font = Ui.Font(screen, "ReemKufi-Regular SDF"); small = Ui.Font(screen, "FLINLMRG SDF");
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(.5f, 1); place.sizeDelta = new Vector2(width, Size); Stay();

            var edge = Ui.New("Edge", place); Ui.Fill(edge, -1.5f, -1.5f); Ui.Paint(edge, Ui.Gold);
            var box = Ui.New("Field", place); Ui.Fill(box); var paper = Ui.Paint(box, Ui.Dark);
            var glass = Ui.New("Glass", box); Ui.Side(glass, 0, 9, 20, 20); var lens = Ui.Paint(glass, Ui.Gold); lens.sprite = Ui.Lens(); lens.raycastTarget = false;

            // the field comes first: what it shows is what the player types, which the Korean patch leaves alone
            box.gameObject.SetActive(false); field = box.gameObject.AddComponent<TMP_InputField>();
            var area = Ui.New("Text Area", box); Ui.Fill(area); area.offsetMin = new Vector2(38, 2); area.offsetMax = new Vector2(-104, -2); area.gameObject.AddComponent<RectMask2D>();
            var hint = Ui.Text(Ui.New("Placeholder", area), font, 16, Ui.Dim, TextAlignmentOptions.Left); Ui.Fill((RectTransform)hint.transform);
            var text = Ui.Text(Ui.New("Text", area), font, 18, Ui.Light, TextAlignmentOptions.Left); Ui.Fill((RectTransform)text.transform); text.richText = false;
            field.textViewport = area; field.textComponent = text; field.placeholder = hint; field.fontAsset = font; field.pointSize = 18; field.targetGraphic = paper;
            field.lineType = TMP_InputField.LineType.SingleLine; field.richText = false; field.characterLimit = 100;
            field.onFocusSelectAll = false; field.restoreOriginalTextOnEscape = false; field.resetOnDeActivation = false;
            field.customCaretColor = true; field.caretColor = Ui.Light; field.caretWidth = 2; field.selectionColor = new Color(.72f, .56f, .32f, .55f);
            field.navigation = new Navigation { mode = Navigation.Mode.None }; field.transition = Selectable.Transition.None;
            hint.text = Hint(); box.gameObject.SetActive(true);

            count = Ui.Text(Ui.New("Count", box), small, 13, Ui.Dim, TextAlignmentOptions.Right); Ui.Side((RectTransform)count.transform, 1, -38, 64, 24);
            var cross = Ui.New("Clear", box); Ui.Side(cross, 1, -6, 28, 28); Ui.Press(cross, Ui.Paint(cross, new Color(1, 1, 1, 0)), () => Put("", 0)); clear = cross.gameObject;
            var times = Ui.Text(Ui.New("Cross", cross), font, 24, Ui.Light, TextAlignmentOptions.Center); Ui.Fill((RectTransform)times.transform); times.text = "×"; clear.SetActive(false);

            under = Ui.New("Note", place); under.anchorMin = under.anchorMax = new Vector2(.5f, 0); under.pivot = new Vector2(.5f, 1); under.sizeDelta = new Vector2(420, 40);
            sheet = Ui.Paint(under, new Color(.13f, .09f, .06f, .84f)); var light = Ui.New("Shine", under); Ui.Fill(light); var lit = Ui.Paint(light, new Color(1, 1, 1, 0)); lit.raycastTarget = false; Ui.Press(under, lit, () => Goes?.Invoke()); note = Ui.Text(Ui.New("Text", under), small, 17, Ui.Light, TextAlignmentOptions.Center); Ui.Fill((RectTransform)note.transform, 8, 2); under.gameObject.SetActive(false);

            // between the choices nothing is chosen, but the list stays
            list = Ui.New("List", place); list.anchorMin = new Vector2(0, 0); list.anchorMax = new Vector2(1, 0); list.pivot = new Vector2(.5f, 1); list.anchoredPosition = new Vector2(0, -Under); Ui.Paint(list, new Color(.13f, .09f, .06f, .97f)); Ui.Press(list, null, () => Put(typed, caret)); list.gameObject.SetActive(false);

            var mark = Ui.New("Question Mark", place); mark.anchorMin = mark.anchorMax = new Vector2(1, .5f); mark.pivot = new Vector2(0, .5f); mark.anchoredPosition = new Vector2(Beside, 0); mark.sizeDelta = new Vector2(Size, Size);
            var rim = Ui.New("Edge", mark); Ui.Fill(rim, -1.5f, -1.5f); Ui.Paint(rim, Ui.Gold); var plate = Ui.New("Plate", mark); Ui.Fill(plate); Ui.Paint(plate, Ui.Dark);
            var over = Ui.New("Shine", mark); Ui.Fill(over); help = new Help(place, Middle, font, small, korean, conditions); Ui.Press(mark, Ui.Paint(over, new Color(1, 1, 1, 0)), help.Toggle);
            var sign = Ui.Text(Ui.New("Sign", mark), font, 23, Ui.Bright, TextAlignmentOptions.Center); Ui.Fill((RectTransform)sign.transform); sign.text = "?";
        }

        private string Hint()
        {
            // those for a deck are in every game, also without expansions
            if (deck) return korean ? "검색 (예: 미지유혹, ㅁㅈㅇㅇㅎ, 원소:불 다한)" : "Search (try: splendor, element:fire dahan)";
            if (conditions == Condition.OfPowers) return korean ? "검색 (예: 황금유혹, ㅎㄱㅇㅇㅎ, 원소:불 다한)" : "Search (try: razor sharp, element:fire dahan)";
            if (conditions == Condition.OfOthers) return korean ? "검색 (예: 다한습격, ㄷㅎㅇㅅㄱ, 종류:공포 도시)" : "Search (try: dahan raid, type:fear city)";
            return korean ? "검색 (예: 번개, ㅂㄱㅇ, 복잡도:낮음 방어)" : "Search (try: lightning, complexity:low defend)";
        }

        /// <summary>One more box beside the question mark. Its setting stays when the game ends.</summary>
        public void Add(string text, ConfigEntry<bool> setting, float up, Action changed)
        {
            var row = Ui.New("Box", place); row.anchorMin = row.anchorMax = new Vector2(1, .5f); row.pivot = new Vector2(0, .5f); row.anchoredPosition = new Vector2(Beside + Size + 11, up);
            var face = Ui.Paint(row, new Color(1, 1, 1, 0));
            var edge = Ui.New("Edge", row); Ui.Side(edge, 0, 3, 16, 16); Ui.Paint(edge, Ui.Gold).raycastTarget = false; var inside = Ui.New("Inside", edge); Ui.Fill(inside, 1.5f, 1.5f); Ui.Paint(inside, new Color(.13f, .09f, .06f)).raycastTarget = false;
            var tick = Ui.New("Tick", edge); Ui.Fill(tick, 1, 1); var sign = Ui.Paint(tick, Ui.Bright); sign.sprite = Ui.Tick(); sign.raycastTarget = false; tick.gameObject.SetActive(setting.Value);
            var label = Ui.Text(Ui.New("Text", row), small, 15, new Color(.2f, .12f, .06f), TextAlignmentOptions.Left); Ui.Fill((RectTransform)label.transform); ((RectTransform)label.transform).offsetMin = new Vector2(24, 0); label.text = text;
            float wide = Mathf.Ceil(label.GetPreferredValues(text).x) + 30; row.sizeDelta = new Vector2(wide, 19); boxes = Mathf.Max(boxes, wide + 11); room = 0;
            Ui.Press(row, face, () => { help.Close(); setting.Value = !setting.Value; tick.gameObject.SetActive(setting.Value); changed(); });
        }

        // ---- every frame

        public void Update()
        {
            if (left) { left = escape = false; back = 0; help.Close(); }
            int frame = Time.frameCount; bool on = field.isFocused; if (on) { focused = frame; Used = true; if (help.Open) help.Close(); }
            Stay();

            // Esc closes the help or leaves the field; the game would leave the library when the key comes up
            if (Input.GetKeyDown(KeyCode.Escape) && (help.Open || frame - focused <= 1)) { escape = true; help.Close(); }
            else if (escape && !Input.GetKey(KeyCode.Escape) && !Input.GetKeyUp(KeyCode.Escape)) escape = false;

            if (back > 0 && --back == 0) { field.ActivateInputField(); field.stringPosition = put; }

            // a syllable that is not finished yet is not in the text, but shown at the caret
            string text = field.text ?? "", half = on ? Input.compositionString : null; caret = back > 0 ? put : Mathf.Clamp(field.stringPosition, 0, text.Length);
            if (!string.IsNullOrEmpty(half)) { text = text.Insert(caret, half); caret += half.Length; }
            if (text != typed) { typed = text; changed = Time.unscaledTime; }
            if (typed != asked && Time.unscaledTime - changed >= .07f) { asked = typed; search(); }

            // the list is there as long as the field has the keyboard. It waits for the search: what it offers depends on what was found
            bool open = (on || frame - focused <= 1 || back > 0) && Things != null, key = on && open && Input.GetKeyDown(KeyCode.Tab);
            if (open && (listed != typed || listedAt != caret || known != Things) && (typed == asked || key)) Fill();
            open &= proposals.Count > 0;
            if (list.gameObject.activeSelf != open) list.gameObject.SetActive(open);

            if (clear.activeSelf != (typed != "")) clear.SetActive(typed != "");
            // of a deck also how many there are in all: that tells how likely it is to draw one
            Ui.Say(count, Count < 0 || Says != null ? "" : deck ? Count + "/" + (Things?.Count ?? 0) + (korean ? "장" : "") : korean ? Count + "개" : Count.ToString());
            string says = Says ?? Elsewhere ?? (Count == 0 ? korean ? "검색 결과가 없습니다." : "Nothing found." : "");
            Ui.Say(note, says); if (under.gameObject.activeSelf != (says != "")) { under.gameObject.SetActive(says != ""); }
            if (says == "") sheet.raycastTarget = false;
            else
            {
                // where the first tiles were, or under the list
                note.fontSize = Elsewhere == null ? 17 : 15; sheet.raycastTarget = Elsewhere != null; var size = note.GetPreferredValues(says);
                under.anchoredPosition = new Vector2(Middle, -Mathf.Max(deck ? 110 : 24, open ? Under + list.sizeDelta.y + 8 : 0)); under.sizeDelta = new Vector2(Mathf.Clamp(size.x + 40, 300, Width), Elsewhere == null ? 40 : size.y + 14);
            }

            if (key && open && tab != null) Take(tab);
        }

        /// <summary>From the middle of the bar to the middle of the tab or the window.</summary>
        private float Middle => deck ? (Beside + Size) / 2 : 0;

        /// <summary>The bar is in the middle, or as far to the left as what is beside it needs. Over a window it is as wide as that, together with the question mark.</summary>
        private void Stay()
        {
            float wide = ((RectTransform)place.parent).rect.width; if (wide == room) return; room = wide;
            if (deck) { width = wide - Beside - Size; place.sizeDelta = new Vector2(width, Size); place.anchoredPosition = new Vector2(-Middle, Over + Size); return; }
            place.anchoredPosition = new Vector2(-Mathf.Max(0, Width / 2 + Beside + Size + boxes + 32 - wide / 2), -Top);
        }

        /// <summary>Another tab was opened.</summary>
        public void Left() => left = true;

        /// <summary>As new, for another deck.</summary>
        public void Reset()
        {
            field.DeactivateInputField(); field.text = typed = asked = ""; caret = put = back = 0; focused = -9; escape = left = false; Count = -1; Says = Elsewhere = null; Goes = null; Things = known = null; listed = null;
            help.Close(); list.gameObject.SetActive(false); under.gameObject.SetActive(false); clear.SetActive(false); Ui.Say(count, "");
        }

        /// <summary>Searches for this at once, as if it had been typed. The keyboard stays where it is.</summary>
        public void Ask(string text) { field.text = typed = asked = text; field.stringPosition = text.Length; search(); }

        // ---- the list

        private void Fill()
        {
            listed = typed; listedAt = caret; known = Things; proposals = Query.Proposals(typed, caret, conditions, korean, Things, out tab);
            while (choices.Count < proposals.Count) choices.Add(NewChoice());
            // with examples each stands in one of two columns; otherwise one after the other, each row in a new line
            bool wide = proposals.Any(p => !string.IsNullOrEmpty(p.Hint)); float x = Edge, y = Edge, column = (width - 2 * Edge) / 2;
            for (int i = 0; i < choices.Count; i++)
            {
                bool there = i < proposals.Count; var choice = choices[i]; choice.gameObject.SetActive(there); if (!there) continue;
                var p = proposals[i]; var name = "<noparse>" + p.Shown + "</noparse>";
                choice.Pressed = () => { if (Time.unscaledTime - taken > .2f) Take(p); };         // the second press of a double click is not meant for what comes next
                choice.Label.color = p == tab ? Ui.Bright : p.Shown.EndsWith(":", StringComparison.Ordinal) ? new Color(.89f, .77f, .56f) : Ui.Light; choice.Rest = wide ? 0 : p == tab ? .13f : .07f; choice.Shine(false);
                if (wide)
                {
                    // as many examples as there is room for
                    string Shown(string hint) => string.IsNullOrEmpty(hint) ? name : name + " <color=" + Ui.Aside + "><noparse>" + hint + "</noparse></color>"; var examples = p.Hint ?? "";
                    while (examples.Contains(", ") && choice.Label.GetPreferredValues(Shown(examples)).x > column - Gap - 18) examples = examples.Substring(0, examples.LastIndexOf(", ", StringComparison.Ordinal));
                    Ui.Say(choice.Label, Shown(examples)); y = Edge + i / 2 * Line; Ui.At((RectTransform)choice.transform, Edge + i % 2 * column, y, column - Gap, Chip); continue;
                }
                Ui.Say(choice.Label, name);
                float w = Mathf.Ceil(choice.Label.GetPreferredValues(name).x) + 18;
                if (i > 0 && (p.Row != proposals[i - 1].Row || x + w > width - Edge)) { x = Edge; y += Line; }
                Ui.At((RectTransform)choice.transform, x, y, w, Chip); x += w + Gap;
            }
            list.sizeDelta = new Vector2(0, y + Chip + Edge);
        }

        private Spot NewChoice()
        {
            var t = Ui.New("Choice", list); var choice = Ui.Press(t, Ui.Paint(t, new Color(1, 1, 1, 0)), null);
            choice.Label = Ui.Text(Ui.New("Text", t), small, 14, Ui.Light, TextAlignmentOptions.Left); Ui.Fill((RectTransform)choice.Label.transform, 9, 1); choice.Label.overflowMode = TextOverflowModes.Ellipsis; return choice;
        }

        private void Take(Query.Proposal p)
        {
            int from = Mathf.Min(p.From, listed.Length), to = Mathf.Clamp(p.To, from, listed.Length); taken = Time.unscaledTime;
            Put(listed.Substring(0, from) + p.Text + listed.Substring(to), p.Caret);
        }

        /// <summary>The field gets the keyboard back two frames after what was pressed has taken it.</summary>
        private void Put(string text, int at) { if (field.text != text) field.text = text; put = Mathf.Clamp(at, 0, text.Length); field.stringPosition = put; back = 2; }
    }
}
