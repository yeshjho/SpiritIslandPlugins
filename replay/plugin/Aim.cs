using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Controller.ShadowsFlickerLikeFlame;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpiritIslandReplay
{
    /// <summary>
    /// Shows which power is going to be used on what, as the game shows it to a player who drags the power there: the spirit's own line and arrow
    /// from the power to the land or the spirit, which lights up. The power itself is lit as long as it does something.
    /// </summary>
    internal sealed class Aim
    {
        // seconds, as the player has set the speed of the animations: to the target, and there; and a power without an arrow
        private static float Flight => GameConstants.GetAnimationDuration(0.7f);
        private static float Stay => GameConstants.GetAnimationDuration(0.8f);
        private static float Alone => GameConstants.GetAnimationDuration(0.8f);
        private const int Over = 2;                                                  // the light of a target under the pointer

        private static readonly AccessTools.FieldRef<PowerView, PowerTargetingLine> longer = AccessTools.FieldRefAccess<PowerView, PowerTargetingLine>("_altTargetingLine");
        private static readonly MethodInfo configure = AccessTools.DeclaredMethod(typeof(PowerView), "ConfigureTargetingLineIfNecessary");

        private readonly GameViewController view;
        private readonly PointerEventData pointer;                                   // of a mouse nobody holds
        private UsePowerActivation use;
        private PowerTargetController on;
        private float begun = -1f;                                                   // since when the power is there
        private bool turned, there;
        private PowerView power;
        private PowerTargetingLine line;
        private BaseView target;
        private Vector2 from;                                                        // in the window
        private Vector3 spot;                                                        // on the island

        private PowerView lit; private PowerController doing; private bool does; private float since;

        public Aim(GameViewController view, GameObject owner)
        {
            this.view = view;
            var eye = new GameObject("Eye"); eye.SetActive(false);
            eye.transform.SetParent(owner.transform, false);
            var caster = eye.AddComponent<Eye>(); caster.Camera = view.UICamera;
            pointer = new PointerEventData(EventSystem.current) { pointerPressRaycast = new RaycastResult { module = caster } };
        }

        /// <summary>What the arrow asks for the camera it is seen by. It never looks for anything itself.</summary>
        private sealed class Eye : BaseRaycaster
        {
            public Camera Camera;
            public override Camera eventCamera => Camera;
            public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList) { }
        }

        /// <summary>How it looks so many seconds after the beginning. true: it is over.</summary>
        public bool Show(UsePowerActivation question, PowerTargetController target, float seconds)
        {
            if (question != use)
            {
                Clear();
                use = question; on = target; begun = -1f; there = false;
                turned = Turn(question.PowerToUse?.OwnerSpiritController);
            }
            if (begun < 0f)
            {
                if (turned && seconds < GameConstants.SpiritFocusDuration + 0.1f) return false;
                begun = seconds;
                Begin();
            }
            seconds -= begun;
            if (line == null || this.target == null) return seconds >= Alone;
            float way = Mathf.SmoothStep(0f, 1f, Flight > 0f ? seconds / Flight : 1f);
            pointer.position = Vector2.Lerp(from, Place(this.target), way);
            line.Drag(pointer);
            if (way >= 1f && !there) { there = true; line.ShowEnergyCostIndicator(use.GetEnergyCostForPowerTarget(on)); }
            return seconds > Flight + Stay;
        }

        /// <summary>With more spirits than fit, only one has its cards on the screen. The game turns to the one that is asked something, too.</summary>
        private bool Turn(SpiritController spirit)
        {
            if (spirit == null || !spirit.GameController.IsSpiritInGame(spirit)) return false;
            var shown = view.FindSpiritView(spirit);
            if (shown == null || !shown.IsMinimized) return false;
            view.StartCoroutine(view.ToggleSpiritFocus(spirit, animated: true));
            return true;
        }

        private void Begin()
        {
            if (use.PowerToUse == null) return;
            bool still = Stay <= 0f;                                                 // the player has turned the animations off
            if (!still && use.PowerToUse.GetTargetType() != TargetType.None && !use.IsSetAsidePowerTargetingYourself)
                target = on is SpiritController spirit ? (BaseView)view.FindSpiritView(spirit) : on is LocationController land ? view.FindLocationView(land) as LandView : null;
            if (target != null) target.SetHighlighted(true, Over);
            if (target is LandView at) spot = Middle(at);

            power = Find(use.PowerToUse);
            if (power == null) return;
            Dim();
            lit = power; doing = use.PowerToUse; does = false; since = Time.time;
            power.SetHighlighted(true);
            if (target == null || power.TargetingLine == null) return;

            configure?.Invoke(power, null);
            line = power.TargetingLine;
            if (use.SpiritUsingPower?.AspectController is ReachAspectController reach && longer(power) != null && reach.WillPowerTargetUseRangeIncrease(use, on)) line = longer(power);
            from = view.UICamera.WorldToScreenPoint(line.transform.position);
            if (!new Rect(1f, 1f, Screen.width - 2f, Screen.height - 2f).Contains(from)) { line = null; return; } // a power that has no place on the screen (yet)
            power.SetInFront(true);
            line.gameObject.SetActive(true);
            pointer.position = from;
            bool mouse = Cursor.visible;                                             // the arrow takes its place when a player drags
            line.BeginDrag(pointer);
            Cursor.visible = mouse;
            line.Fade(1f, 0f);
        }

        private PowerView Find(PowerController of)
        {
            var found = view.FindPowerView(of, allowInspectorView: true, warnIfMissing: false);
            var card = of.OwnerPowerCardController;
            var at = card?.OwnerLocationController;
            if (found == null && at != null && (at.IsOutOfGame || at.IsDiscard))     // as the game does it for the player (UsePowerActivationView)
            {
                var shown = view.HUDView.ShowSmallTemporaryCard(card, frontSide: true, animated: true);
                if (shown != null && shown.Card == card) found = shown.GetComponent<PowerView>();
            }
            return found != null && found.gameObject.activeInHierarchy ? found : null;
        }

        /// <summary>Where a target is in the window.</summary>
        private Vector2 Place(BaseView of)
        {
            if (of is SpiritView spirit) return view.UICamera.WorldToScreenPoint((spirit.MainImage != null ? spirit.MainImage.transform : spirit.transform).position);
            var land = (LandView)of;
            // a land that belongs to a spirit is in its panel and not on the island
            var camera = land.GetComponentInParent<IslandView>() != null ? view.IslandView.Camera : view.UICamera;
            return camera.WorldToScreenPoint(spot);
        }

        /// <summary>The place of a piece in the middle of the land. The middle itself can be in the next land, when this one is bent.</summary>
        private static Vector3 Middle(LandView land)
        {
            var middle = land.transform.TransformPoint(land.GetCenterLocalPosition());
            return land.PiecePlacements.Where(p => p != null).Select(p => p.transform.position).OrderBy(p => (p - middle).sqrMagnitude).DefaultIfEmpty(middle).First();
        }

        /// <summary>The arrow goes: the power is used now.</summary>
        public void Hide()
        {
            var (arrow, by, at) = (line, power, target);
            use = null; on = null; power = null; line = null; target = null;
            since = Time.time;
            if (arrow != null)
            {
                bool mouse = Cursor.visible;
                arrow.EndDrag();
                Cursor.visible = mouse;
                arrow.gameObject.SetActive(false);
                if (by != null) by.SetInFront(false);
            }
            if (at != null) at.SetHighlighted(false, Over);
        }

        /// <summary>Everything goes: another state of the game comes.</summary>
        public void Clear() { Hide(); Dim(); }

        /// <summary>Every frame.</summary>
        public void Update()
        {
            if (doing == null || use != null) return;
            if (doing.IsResolving) does = true;
            else if (does || Time.time - since > 1f) Dim();
        }

        private void Dim()
        {
            var shown = lit;
            lit = null; doing = null;
            if (shown != null) shown.SetHighlighted(false);
        }
    }
}
