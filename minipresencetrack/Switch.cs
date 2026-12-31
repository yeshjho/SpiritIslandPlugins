// The button below the eye: all strips there or away. What it is set to is kept for the next games.
using System;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandMiniPresenceTrack
{
    internal sealed class Switch
    {
        private readonly InspectionModePanel panel; private readonly RectTransform box, eye; private readonly Look look; private readonly Strips places; private readonly Button press; private RectTransform face; private bool drawn, on;

        public Switch(InspectionModePanel panel, Look look, Strips places)
        {
            this.panel = panel; this.look = look; this.places = places; eye = (RectTransform)((Button)(AccessTools.Field(typeof(InspectionModePanel), "EnableButton") ?? throw new MissingFieldException("InspectionModePanel", "EnableButton")).GetValue(panel)).transform;
            box = Strip.New("Track Strips Button", eye.parent); box.SetSiblingIndex(eye.GetSiblingIndex() + 1); box.anchorMin = eye.anchorMin; box.anchorMax = eye.anchorMax; box.pivot = eye.pivot; box.sizeDelta = eye.sizeDelta; box.localScale = eye.localScale;
            press = box.gameObject.AddComponent<Button>(); press.navigation = new Navigation { mode = Navigation.Mode.None };        // the arrow keys belong to the game
            press.onClick.AddListener(() => Plugin.Shown.Value = !Plugin.Shown.Value); box.gameObject.AddComponent<PointerSFX>();
        }

        /// <summary>Its pictures are gone: it is drawn again.</summary>
        public void Forget() => drawn = false;

        /// <summary>dots: how many dots of the screen one unit is.</summary>
        public void Update(float dots)
        {
            // the eye goes away while one looks at a land with it, and so does this
            bool there = !panel.gameObject.activeSelf; if (box.gameObject.activeSelf != there) box.gameObject.SetActive(there); if (!there) return;
            var at = eye.anchoredPosition - new Vector2(0, eye.rect.height * eye.localScale.y + 5); if (box.anchoredPosition != at) box.anchoredPosition = at;
            if (!drawn || on != Plugin.Shown.Value) Draw(dots);
            var frame = box.rect; Strips.Put(face, box, places.Whole(box, new Vector2(frame.xMin, frame.yMax)));
        }

        private void Draw(float dots)
        {
            if (face != null) { face.gameObject.SetActive(false); UnityEngine.Object.Destroy(face.gameObject); }
            drawn = true; on = Plugin.Shown.Value; int side = Mathf.RoundToInt(box.rect.width * dots); float k = side / 56f; int P(float v) => Mathf.RoundToInt(v * k);
            face = Strip.New("Face", box); Strip.At(face, 0, 0, side, side); face.localScale = Vector3.one / dots;
            Image Put(Sprite sprite, float x, float y, float size, float alpha) { var i = Strip.At(Strip.New(sprite.name, face), x, y, size, size).gameObject.AddComponent<Image>(); i.sprite = sprite; i.raycastTarget = false; i.color = new Color(1, 1, 1, alpha); return i; }
            press.targetGraphic = Put(look.Button(side, k), 0, 0, side, 1); press.targetGraphic.raycastTarget = true;
            // two short tracks: what is uncovered, and what is not
            int dot = P(12); for (int row = 0; row < 2; row++) for (int column = 0; column < 3; column++) Put(look.Dot(column > 1 - row ? 2 : row, dot, k), P(8.5f + 13.5f * column), P(row == 0 ? 14 : 30), dot, on ? 1 : .4f);
            if (!on) Put(look.Slash(side, k), 0, 0, side, 1); look.Ready();
        }
    }
}
