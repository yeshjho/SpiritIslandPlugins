// The window: a sheet of parchment over the wood of the lobby. On the left the four parts and what the lobby has (Aside), on the right the chances of one of them
// (Page), at the bottom the difficulty and the dice (Below). What has been rolled comes up in front of it (Result). It is only hidden when it is closed; it goes away
// with the lobby.
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Window : MonoBehaviour
    {
        /// <summary>As large as the screens that the game's own are made for. What is higher or wider is empty.</summary>
        public const float Wide = 1280, High = 768, Wood = 90;
        private static Window shown; private static bool escape;

        public Table Table { get; private set; } public Typing Typing { get; private set; } public Choices Choices { get; private set; }
        /// <summary>Where the sheet lies, and what is not to be changed by those who only look on.</summary>
        public RectTransform Sheet { get; private set; } public RectTransform Bar { get; private set; }
        private readonly Page[] pages = new Page[4]; private int chosen, version = -1; private Aside aside; private Below below; private Result result; private int rolled; private TextMeshProUGUI notice; private Chip saved; private Flower weights; private MultiplayerNoticePanel[] notices; private float look; private bool again, behind; private GameObject report;

        /// <summary>Esc is for the window as long as it is there, and until the key that closed it is up again.</summary>
        public static bool HasEscape => escape || shown != null;
        public static void LetGo() { if (escape && !Input.GetKey(KeyCode.Escape) && !Input.GetKeyUp(KeyCode.Escape)) escape = false; }
        public static void Gone() => shown = null;

        public static Window Make(Table table)
        {
            var root = new GameObject("Randomizer Window", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = LayerMask.NameToLayer("UI") }; root.SetActive(false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 400;                               // the report about a plugin is in front of it
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(Wide, High); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var made = root.AddComponent<Window>(); made.Table = table; made.Build(); return made;
        }

        private void Build()
        {
            var shade = Look.New("Shade", transform).Fill(); Look.Paint(shade, null, new Color(0, 0, 0, .6f), true);
            // the wood reaches from one side of the screen to the other, and the parchment is in the middle of what is above it
            var wood = Look.New("Wood", transform); wood.anchorMin = Vector2.zero; wood.anchorMax = new Vector2(1, 0); wood.pivot = new Vector2(.5f, 0); wood.sizeDelta = new Vector2(0, Wood); var above = Look.New("Above", transform).Fill(); above.offsetMin = new Vector2(0, Wood);
            Sheet = Look.New("Sheet", above); Sheet.sizeDelta = new Vector2(Wide, High - Wood); Look.Paint(Look.New("Parchment", Sheet, -25, -10, 1330, 743), "ParchmentLandscapeWide", null, true); wood.SetAsLastSibling();
            Look.Paint(Look.New("Planks", wood).Fill(), "SmallCardHeader", null, true); Look.Paint(Look.New("Dark", wood).Fill(), "GradientVertical", new Color(0, 0, 0, .55f));
            var vines = Look.New("Vines", wood); vines.anchorMin = new Vector2(0, 1); vines.anchorMax = Vector2.one; vines.sizeDelta = new Vector2(0, 30); vines.anchoredPosition = new Vector2(0, -2); var garland = Look.Paint(vines, "VinesMulticolor"); garland.type = Image.Type.Tiled; garland.pixelsPerUnitMultiplier = 35f / 30;
            Bar = Look.New("Bar", wood); Bar.anchorMin = Bar.anchorMax = Bar.pivot = new Vector2(.5f, 0); Bar.sizeDelta = new Vector2(Wide, Wood);

            Look.Say(Look.New("Title", Sheet, 440, 24, 400, 46), Words.Of("무작위 선택기", "Randomizer"), 32, Look.Ink, TextAlignmentOptions.Center, Look.OfTitles);
            notice = Look.Say(Look.New("Notice", Sheet, 74, 30, 420, 34), Words.Of("방장의 설정을 보는 중입니다. 바꿀 수는 없습니다.", "These are the settings of the leader. You cannot change them."), 15, Look.Soft).Fits(11);
            saved = Look.Chip(Sheet, "Saved", 1010, 33, 156, 30, Words.Of("저장한 설정", "Saved settings"), 16, Offer); ((RectTransform)saved.Label.transform).offsetMax = new Vector2(-24, -1); Look.Icon(Look.New("Arrow", saved.Box, 134, 9, 13, 13), Signs.Down, Look.Ink);
            weights = new Flower(Sheet, "Weights", 870, 33, 128, 30, Words.Of("가중치 보기", "Show weights"), 16, Look.Ink, () => { Typing.Close(true); Weight.Shown = !Weight.Shown; Again(); });
            var close = Look.New("Close", Sheet, 1182, 24, 44, 44); var gem = Look.Icon(close, "GemButton"); Look.Press(close, gem, Close, PointerSFX.PointerDownEffect.ClickBack); Look.Icon(Look.New("Cross", close, 11, 11, 22, 22), Signs.Cross, new Color(.22f, .03f, .02f, .9f));

            result = new Result(this, transform, wood); aside = new Aside(this, Choose); below = new Below(this); Typing = new Typing((RectTransform)transform); Choices = new Choices((RectTransform)transform); notices = FindObjectsOfType<MultiplayerNoticePanel>(true); Choose(0);
        }

        private void Choose(int which)
        {
            Typing?.Close(true); chosen = which; if (pages[which] == null) pages[which] = which == 0 ? new Spirits(this) : which == 1 ? (Page)new Maps(this) : which == 2 ? new Adversaries(this) : new Scenarios(this);
            for (int i = 0; i < 4; i++) pages[i]?.Box.Set(i == which); version = -1;
        }

        public void Open()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); gameObject.SetActive(true); shown = this; version = -1; rolled = Table.Rolled; looks = false; EffectsHelper.PlayEffect("Panel-Enter");
            // T would open the chat
            var keys = AccessTools.Field(typeof(TextChatButton), "HotkeyBlockingObjects"); foreach (var chat in FindObjectsOfType<TextChatButton>()) if (keys?.GetValue(chat) is GameObject[] had && !had.Contains(gameObject)) keys.SetValue(chat, had.Append(gameObject).ToArray());
        }
        public void Close()
        {
            if (shown != this) return; Typing.Close(true); Choices.Close(); result.Close(); Table.Save(); gameObject.SetActive(false); shown = null;
        }

        private void Update()
        {
            try
            {
                // a report about a plugin (F9) comes up in front of this window, and then Esc is meant for it. It hears of the key before or after this one
                bool was = behind; behind = report != null && report.activeSelf; if (Input.GetKeyDown(KeyCode.Escape) && !behind && !was) { escape = true; if (Typing.Open) Typing.Close(false); else if (Typing.Just) { } else if (Choices.Open) Choices.Close(); else if (result.Open) result.Close(); else { Close(); return; } }
                // what the game has to say at once is behind this window
                if (Time.unscaledTime > look) { look = Time.unscaledTime + .25f; if (report == null) report = GameObject.Find("/Report Window"); if (!Lobby.Open || notices.Any(n => n != null && ((GameObject)message.GetValue(n)).activeInHierarchy)) { Close(); return; } }
                Typing.Tick(); Table.Tick(); below.Tick(); pages[chosen].Tick(); bool other = version != Table.Version || again; if (other) { version = Table.Version; again = false; waits = true; if (Table.Situation != null) below.Show(); }
                // the lobby has it in any case: if it cannot be shown, everything else goes on without it
                try { if (looks || rolled != Table.Rolled) { string what = rolled == Table.Rolled ? "" : Table.Fresh; rolled = Table.Rolled; looks = false; result.Begin(what); } else if (other) result.Show(); result.Tick(); } catch (Exception e) { result.Close(); Plugin.Failed("What has been rolled cannot be shown", e); }
                if (waits && !result.Runs) { waits = false; Show(); }                       // what is behind it says nothing before it
            }
            catch (Exception e) { Plugin.Failed("The window", e); }
        }
        private static readonly System.Reflection.FieldInfo message = AccessTools.Field(typeof(MultiplayerNoticePanel), "Window");

        private bool waits, looks;

        /// <summary>Something has changed that the table knows nothing of.</summary>
        public void Again() => again = true;
        /// <summary>What the lobby has, as large as after a roll.</summary>
        public void Large() => looks = true;
        private void Show()
        {
            notice.Set(Table.Guest); saved.Box.Set(!Table.Guest); weights.Show(Weight.Shown); if (Table.Guest && Choices.Open) Choices.Close();
            if (Table.Situation == null) return; if (Table.Situation.Wave && chosen != 0) Choose(0); aside.Show(chosen); pages[chosen].Show();
        }

        // ---- settings with a name

        private void Offer()
        {
            if (Choices.Open) { Choices.Close(); return; } Typing.Close(true); var all = Presets.Read(Plugin.Saved.Value); string now = Table.Chances.Text; Choices.Show(saved.Box, 260);
            foreach (var one in all)
            {
                var line = Choices.Add("Saved Settings", one.Key, () => { Choices.Close(); Table.Chances.Text = one.Value; }, one.Value == now); var away = Look.New("Away", line, 260 - 12 - 26, 4, 22, 22);
                Look.Press(away, Look.Icon(away, Signs.Cross, Look.Soft), () => { Plugin.Saved.Value = Presets.Write(Presets.Read(Plugin.Saved.Value).Where(p => p.Key != one.Key)); Choices.Close(); Offer(); });
            }
            if (all.Count > 0) Choices.Rule(); RectTransform keep = null;
            keep = Choices.Add("Keep", Words.Of("지금 설정 저장...", "Save these settings..."), () => Typing.Ask(keep, "", 24, false, name =>
            {
                name = Presets.Clean(name); if (name == "") return; var kept = Presets.Read(Plugin.Saved.Value); int at = kept.FindIndex(p => p.Key == name); var one = new KeyValuePair<string, string>(name, Table.Chances.Text); if (at < 0) kept.Add(one); else kept[at] = one; Plugin.Saved.Value = Presets.Write(kept); Choices.Close(); Offer();
            }));
            Choices.Add("First", Words.Of("처음 설정으로", "As it was at first"), () => { Choices.Close(); Table.Chances.Text = ""; });
        }
    }
}
