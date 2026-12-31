using System;
using System.Linq;
using Handelabra;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandReplay.History
{
    /// <summary>
    /// The game's own result screen (scene 'EndGame') with a game from the list. The screen takes the game from EndGameDataContainer, so
    /// a container with the game that was read is all it needs. What the screen does because a game has just ended is left out.
    /// </summary>
    internal static class ResultScreen
    {
        private const string Scene = "EndGame";

        private static EndGameDataContainer container;                       // of the game from the list
        private static Record from;
        private static bool starting;

        /// <summary>The result screen has a game from the list. The next game that ends brings a container of its own.</summary>
        private static bool Showing => container != null && EndGameDataContainer.Instance == container;

        /// <summary>What the list knows of the game on the result screen. null: it has just ended.</summary>
        public static Record Of => Showing ? from : null;

        public static void Patch(Harmony harmony)
        {
            HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(ResultScreen), name);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameViewController), "Start"), prefix: Mine(nameof(BeforeStart)), postfix: Mine(nameof(AfterStart)), finalizer: Mine(nameof(StartDone)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameViewController), "MenuClicked"), prefix: Mine(nameof(BeforeMenuClicked)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(TimelineHelper), "AddEvent"), prefix: Mine(nameof(UnlessStarting)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(DiscordHelper), "UpdatePresence", new[] { typeof(string), typeof(GameController), typeof(DateTime?) }), prefix: Mine(nameof(UnlessStarting)));
        }

        /// <summary>false: this version of the game cannot read the file.</summary>
        public static bool Open(Record record)
        {
            try
            {
                if (!(GameSerializer.LoadDataFromFile(record.File, allowCloudSave: false) is Game game) || game.EndingResult == null) return false;
                var controller = Record.Controller(game);
                if (game.EndingResult == EndingResult.LoseAdversary && controller.EndingAdversary == null)
                    AccessTools.PropertySetter(typeof(GameController), "EndingAdversary").Invoke(controller, new object[] { Winner(controller) });
                var action = new GameOverAction(controller, controller.IslandController, game.EndingResult.Value);

                container = EndGameDataContainer.CreateInstance(dontDestroy: true);
                container.GameOverAction = action;
                from = record;
                container.SocialRecorded = true;                             // statistics and achievements have it already
                MenuController.PushViewController(Scene);
                // from here on the game goes its usual ways: an invitation can still lead away from the result screen
                ListScreen.Active = false;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Failed("Opening " + record.File, e);
                Forget();
                return false;
            }
        }

        /// <summary>Back in the list: the game is not needed any more.</summary>
        public static void Forget()
        {
            if (container != null) UnityEngine.Object.Destroy(container.gameObject);
            container = null;
        }

        /// <summary>The adversary whose own condition ended the game is not in the file. It is found the way the rules engine found it.</summary>
        private static AdversaryController Winner(GameController controller)
        {
            var all = controller.AdversaryControllers.ToList();
            var lose = EndingResult.LoseAdversary;
            return all.FirstOrDefault(a => a.GetPropertyString("ExtraLoseConditionFlag") == lose.ToString())
                ?? all.FirstOrDefault(a => a.AskForExtraLoseConditionMet() == lose)
                // Habsburg Mining Expedition ends the game itself
                ?? all.FirstOrDefault(a => a.Identifier == "HabsburgMiningExpedition")
                ?? all.FirstOrDefault();
        }

        // ---- the screen

        private static void BeforeStart() => starting = Showing;

        // Steam's timeline and Discord would tell of a game that has just ended
        private static bool UnlessStarting() => !starting;

        private static void AfterStart(EndGameViewController __instance)
        {
            if (!Showing) return;
            try
            {
                __instance.FadeImage.gameObject.SetActive(false);            // three seconds that belong to the end of a game
                __instance.LevelUpPanel.SetActive(false);

                // looking at a game: nothing here leads into another one
                var newGame = Ui.Find(__instance.ButtonPanel, nameof(EndGameViewController.NewGameClicked));
                Hide(newGame);
                Hide(Ui.Find(__instance.ButtonPanel, nameof(QuickPlayMenu.Show), typeof(QuickPlayMenu)));
                Hide(__instance.TryAgainButton);
                ShowWavesOnly(__instance.SecondWavePanel, newGame);
            }
            catch (Exception e) { Plugin.Failed("The buttons of the result screen", e); }
        }

        /// <summary>The results of the waves before are in the panel that starts the next wave. Its button stays for them, with the label the game gives it after a defeat.</summary>
        private static void ShowWavesOnly(EndGameSecondWavePanel waves, Button place)
        {
            var open = ListScreen.Field<Button>(waves, "MainButton");
            var previous = container.GameOverAction.GameController.Game.PreviousGameData;
            if (previous == null || !previous.Any()) { Hide(open); return; }
            ListScreen.Field<TextMeshProUGUI>(waves, "MainButtonLabel").text = "WAVE RESULTS";
            if (place != null) ((RectTransform)open.transform).anchoredPosition = ((RectTransform)place.transform).anchoredPosition;
            foreach (var label in new[] { "InfoLabel", "NoMoreSpiritsLabel", "PurchaseLabel" }) ListScreen.Field<TextMeshProUGUI>(waves, label).gameObject.SetActive(false);
            var play = ListScreen.Field<Button>(waves, "PlayButton");
            Hide(play);
            play.transform.parent.gameObject.SetActive(false);               // the row of buttons: start, and the card of the scenario it starts
        }

        private static void StartDone() => starting = false;

        private static void Hide(Button button)
        {
            if (button != null) button.gameObject.SetActive(false);
        }

        // back to the list instead of the main menu
        private static bool BeforeMenuClicked()
        {
            if (!Showing) return true;
            ListScreen.Active = true;
            MenuController.PopToViewController(ListScreen.Scene);
            return false;
        }
    }
}
