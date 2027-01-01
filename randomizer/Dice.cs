// The die in the lobby. It opens the window; who only looks on can see there what the one who leads the room has set.
using System;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal sealed class Dice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Table table; private Window window; private Button button; private Die die; private GameObject tip; private TextMeshProUGUI words; private bool under, narrow; private RectTransform at; private Vector2 beside, above;

        /// <summary>The game has just set up its screen for new games.</summary>
        public static void Begin(NewGameViewController screen)
        {
            Lobby.Begin(screen); var plate = (RectTransform)Lobby.Get<GameObject>("DifficultyContainer").transform; float side = plate.rect.height, wide = plate.rect.width; var by = plate.pivot;
            var box = Look.New("Randomizer", plate.parent); box.SetSiblingIndex(plate.GetSiblingIndex() + 1); box.anchorMin = plate.anchorMin; box.anchorMax = plate.anchorMax; box.pivot = by; box.sizeDelta = new Vector2(side, side);
            var dice = box.gameObject.AddComponent<Dice>(); dice.at = box; dice.beside = plate.anchoredPosition - new Vector2(by.x * wide + 10 + (1 - by.x) * side, 0); dice.above = plate.anchoredPosition + new Vector2(by.x * (side - wide), side + 9); dice.Place(); dice.Build(box, side);
        }

        private void Build(RectTransform box, float side)
        {
            table = new Table(); var hit = Look.Paint(box, null, Color.clear, true); die = new Die(Look.New("Die", box).Around(side / 2, side / 2, side, side), 5); button = Look.Press(box, die.Face, Open, PointerSFX.PointerDownEffect.ClickHeavy); hit.raycastTarget = true;
            var paper = Look.New("Tip", box); paper.anchorMin = paper.anchorMax = new Vector2(1, 1); paper.pivot = new Vector2(1, 0); paper.anchoredPosition = new Vector2(0, 6); paper.sizeDelta = new Vector2(120, 34); Look.Paint(paper, "ParchmentBoxBrownOutline"); words = Look.Say(Look.New("Text", paper).Fill(8, 2), "", 18, null, TextAlignmentOptions.Center); tip = paper.gameObject; tip.SetActive(false);
            table.Room.Begin();
        }

        /// <summary>Left of the difficulty. On a screen that is less wide the card of the scenario comes up there, and the die goes above the difficulty, where also a room has nothing.</summary>
        private void Place() { narrow = Screen.width < 1.5f * Screen.height; at.anchoredPosition = narrow ? above : beside; }

        private void Open() { if (window == null) window = Window.Make(table); window.Open(); }
        public void OnPointerEnter(PointerEventData e) => under = true;
        public void OnPointerExit(PointerEventData e) => under = false;
        private void OnDisable() => under = false;

        private void Update()
        {
            try
            {
                if (narrow != Screen.width < 1.5f * Screen.height) Place(); Window.LetGo(); table.Room.Tick(); Look.Tick(); var told = table.Room.Told; bool there = Lobby.Open, works = !Table.Guest || told.Known && !told.Other;
                if (button.interactable != works) button.interactable = works; die.Shade(works ? 1 : .5f); if (die.Box.gameObject.activeSelf != there) { die.Box.gameObject.SetActive(there); button.enabled = there; }
                bool says = under && there; if (tip.activeSelf != says) tip.SetActive(says); if (!says) return;
                string text = works ? Words.Of("무작위 선택기", "Randomizer") : told.Other ? Words.Of("방장의 무작위 선택기와 버전이 다릅니다.", "The leader has another version of the randomizer.") : told.Silent ? Words.Of("방장에게 무작위 선택기가 없습니다.", "The leader does not have the randomizer.") : Words.Of("방장의 무작위 선택기를 찾는 중입니다.", "Looking for the leader's randomizer.");
                if (words.text == text) return; words.text = text; ((RectTransform)tip.transform).sizeDelta = new Vector2(words.GetPreferredValues(text).x + 28, 34);
            }
            catch (Exception e) { Plugin.Failed("The die", e); }
        }

        private void OnDestroy()
        {
            try { table.Save(); table.Room.End(); if (window != null) Destroy(window.gameObject); Window.Gone(); Look.Close(); Lobby.End(); } catch (Exception e) { Plugin.Failed("The end of the lobby", e); }
        }
    }

    /// <summary>A die of wood with flowers for its eyes.</summary>
    internal sealed class Die
    {
        public readonly RectTransform Box; public readonly Image Face; private readonly GameObject[] eyes = new GameObject[7]; private readonly CanvasGroup group; private float begun = -9; private int shows; private static readonly System.Random random = new System.Random();
        private static readonly string[] faces = { "", "6", "05", "065", "0235", "02356", "012345" };                                       // which of the seven places

        public Die(RectTransform box, int shows)
        {
            Box = box; group = box.gameObject.AddComponent<CanvasGroup>(); Face = Look.Paint(Look.New("Face", box).Fill(), Look.Picture("ButtonSquareBrown") != null ? "ButtonSquareBrown" : "ParchmentBoxBrownOutline"); float side = box.sizeDelta.x, eye = side * .25f, off = side * .24f;
            for (int i = 0; i < 7; i++) { float x = i == 6 ? 0 : i < 3 ? -off : off, y = i == 6 ? 0 : (i % 3 - 1) * off; var at = Look.New("Eye", box).Around(side / 2 + x, side / 2 + y, eye, eye); Look.Icon(at, "FlowerToggleChecked"); eyes[i] = at.gameObject; }
            Show(shows);
        }
        private void Show(int number) { shows = number; for (int i = 0; i < 7; i++) eyes[i].SetActive(faces[number].IndexOf((char)('0' + i)) >= 0); }
        public void Shade(float strong) { if (group.alpha != strong) group.alpha = strong; }
        public void Roll() { begun = Time.unscaledTime; next = 0; }
        private int next;
        /// <summary>Every frame: it turns once, and another side comes up.</summary>
        public void Tick()
        {
            const float takes = .5f; float t = (Time.unscaledTime - begun) / takes; if (t > 1.2f) return; t = Mathf.Clamp01(t); float done = 1 - (1 - t) * (1 - t) * (1 - t); Box.localEulerAngles = new Vector3(0, 0, t >= 1 ? 0 : -360 * done); float big = 1 + .22f * Mathf.Sin(t * Mathf.PI); Box.localScale = new Vector3(big, big, 1);
            if (next < 4 && t > next * .2f) { next++; int now; do now = random.Next(1, 7); while (now == shows); Show(now); }
        }
    }
}
