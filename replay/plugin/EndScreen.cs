using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using Handelabra;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using SpiritIslandReplay.History;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Entry = SpiritIslandReplay.History.Record;

namespace SpiritIslandReplay
{
    /// <summary>
    /// The button on the result screen, of a game that has just ended and of one from the list of finished games. It finds the answers of
    /// the game (this takes some seconds, but only the first time: Cache), and then the replay starts. When the replay ends, the same result
    /// screen is back.
    /// </summary>
    internal static class EndScreen
    {
        private static EndGameDataContainer shown;                                   // of the result screen the replay was started from
        private static Game last; private static Tape tape; private static Entry about;       // the answers that were found last, and what they are of
        private static string message;                                               // to be shown on the way back

        /// <summary>What became of the game that was tried last, for a report.</summary>
        public static string Told { get; private set; }

        public static void Patch(Harmony harmony)
        {
            HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(EndScreen), name);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameViewController), "Start"), prefix: Mine(nameof(BeforeStart)), postfix: Mine(nameof(AfterStart)), finalizer: Mine(nameof(StartDone)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MainMenuViewController), "Start"), prefix: Mine(nameof(BeforeMenu)), postfix: Mine(nameof(AfterMenu)));
        }

        /// <summary>The replay could not start: back to the result screen, which tells it.</summary>
        public static void Return(string why) { message = why; Playback.Leave(); }

        /// <summary>The replay did not get the screen of the game. The game then has nothing to show and goes to its main menu: that is not to happen without a word.</summary>
        public static void Lost()
        {
            Plugin.Log.LogError("The replay did not get the screen of the game");
            Told = "리플레이가 게임 화면에 나오지 못하고 메인 메뉴로 돌아감"; message = Broken;
        }

        private static void BeforeMenu()
        {
            if (Playback.Asked) Lost();
            Playback.End();
        }

        private static void AfterMenu()
        {
            if (message == null) return;
            try { Sorry(message); } catch (Exception e) { Plugin.Failed("The message in the main menu", e); }
            message = null;
        }

        private static void BeforeStart()
        {
            Playback.End();
            Guard.Returning = shown != null && EndGameDataContainer.Instance == shown;
            if (!Guard.Returning) shown = null;
        }

        private static void AfterStart(EndGameViewController __instance)
        {
            if (Guard.Returning) __instance.FadeImage.gameObject.SetActive(false);   // three seconds that belong to the end of a game
            try
            {
                if (message != null) Sorry(message);
                message = null;
                Add(__instance);
            }
            catch (Exception e) { Plugin.Failed("The button on the result screen", e); }
        }

        private static void StartDone() => Guard.Returning = false;

        // ---- what it says in more than one place

        public static string Broken => Words.Of("오류가 나서 재생할 수 없습니다.\n자세한 내용은 BepInEx 로그에 있습니다.", "Something went wrong and the game cannot be replayed.\nSee the BepInEx log for details.");
        private static string Close => Words.Of("닫기", "Close");
        private static string Report => Words.Of("제보하기", "Report");
        private static string Cancel => Words.Of("취소", "Cancel");

        /// <summary>A game that should be replayed and is not. This is worth a report.</summary>
        private static void Sorry(string why) { if (Reports.On) new Dialog(why, Report, Reports.Open, Close); else new Dialog(why, Close, null); }

        // ---- the button

        private static void Add(EndGameViewController view)
        {
            var game = EndGameDataContainer.Instance?.GameOverAction?.GameController?.Game;
            if (game == null || MultiplayerManager.IsInRoom || game.WaveNumber > 1 || game.PreviousGameData != null && game.PreviousGameData.Any()) return;
            var menu = Ui.Find(view.ButtonPanel, nameof(EndGameViewController.MenuClicked));
            var newGame = Ui.Find(view.ButtonPanel, nameof(EndGameViewController.NewGameClicked));
            var button = UnityEngine.Object.Instantiate(menu.gameObject, menu.transform.parent).GetComponent<Button>();
            button.name = "Replay Button";
            foreach (var log in button.GetComponentsInChildren<LogAnalyticsOnClick>(true)) UnityEngine.Object.Destroy(log);
            button.onClick = new Button.ButtonClickedEvent();
            var words = button.GetComponentInChildren<TextMeshProUGUI>(true);
            words.text = Words.Of("리플레이", "Replay");
            var of = ResultScreen.Of ?? new Entry { Version = Versions.Current, Tutorial = EndGameDataContainer.Instance.IsTutorialEnabled, Spirits = game.Spirits.Select(s => new SpiritEntry { Id = s.Identifier }).ToList() };
            var file = of.File; byte[] Bytes() => file == null ? Driver.Pack(game) : File.ReadAllBytes(GameSerializer.GetSaveFolder() + file);
            if (last != game) Told = null;
            Reports.About(of, Bytes);
            var sign = Warning.Create(button.transform, new Vector2(1f, 1f), new Vector2(-2f, -2f), 34f);
            void Show()
            {
                var limit = Limits.Of(of, out string why);
                sign.Show(limit, why);
                words.alpha = limit == Limit.All ? 0.45f : 1f;
            }
            Show();
            button.onClick.AddListener(() =>
            {
                if (Limits.Of(of, out string why) != Limit.All) Open(view, game, Bytes, of, Show);
                else if (Limits.Failed(of)) Sorry(why);
                else new Dialog(why, Close, null);
            });
            // The place of New Game is free with a game from the list, and that of Statistics after an easier game: its notice reaches up to the place beside Quick Play in a window that is not wide.
            var free = !newGame.gameObject.activeSelf ? newGame : view.ReducedDifficultyIndicator.activeSelf && !view.StatisticsButton.gameObject.activeSelf ? view.StatisticsButton : null;
            ((RectTransform)button.transform).anchoredPosition = free == null ? new Vector2(-510f, 80f) : ((RectTransform)free.transform).anchoredPosition;
        }

        // ---- to the replay

        private static void Open(EndGameViewController view, Game game, Func<byte[]> bytes, Entry of, Action changed)
        {
            try
            {
                if (last == game) Play();
                else view.StartCoroutine(Make(game, bytes(), of, changed));
            }
            catch (Exception e) { Failed(e); }
        }

        /// <summary>So many answers in a row that lead no further were never needed in a game that was found: then it says so, and what there is can be watched.</summary>
        private const int Long = 500;

        private static IEnumerator Make(Game game, byte[] bytes, Entry of, Action changed)
        {
            byte[] made = null; Exception error = null; float done = 0f; int vain = 0; bool cancel = false, enough = false, over = false, offered = false;
            var dialog = new Dialog("", Cancel, () => cancel = true);
            new Thread(() =>
            {
                string name = null;
                try
                {
                    var rules = Versions.Of(of.Version);
                    try { name = Cache.Name(bytes, of.Version, rules); made = Cache.Read(name); }
                    catch (Exception e) { Plugin.Log.LogWarning("The kept replays are of no use: " + e); }
                    if (made != null) name = null;
                    else made = (byte[])rules("make", new object[] { bytes, (Action<float>)(p => done = p), (Func<bool>)(() => cancel || enough), (Action<int>)(n => vain = n) });
                }
                catch (Exception e) { error = e; }
                over = true;
                if (name != null && error == null && !cancel && !enough) Cache.Write(name, made);
            }, 64 << 20) { IsBackground = true, Name = "Replay answers" }.Start();
            while (!over && !cancel)
            {
                if (vain > Long && !offered) { offered = true; dialog.Add(Words.Of("여기까지 재생", "Play up to here"), () => enough = true, left: true, stays: true); }
                dialog.Text(done <= 0f || enough ? Words.Of("리플레이를 여는 중...", "Opening the replay...") : Words.Of("기록에서 게임을 되짚고 있습니다...", "Reconstructing the game from its record...") + $"\n{Mathf.RoundToInt(done * 100f)}%"
                    + (vain <= Long || enough ? "" : "\n\n" + Words.Of("여기서 기록과 맞지 않아서 다른 길을 찾고 있습니다.\n오래 걸릴 수 있습니다.", "Something does not match the record here, and another way is being looked for.\nThis can take long.")));
                yield return null;
            }
            if (cancel) yield break;
            dialog.Close();
            if (error != null) { Failed(error); yield break; }
            try
            {
                var t = Tape.From(made);
                Plugin.Log.LogInfo($"{t.Steps.Count} answers, {t.Turns.Count} of {t.LastTurn + 1} turns{(t.Complete ? "" : ", not to the end: " + t.Failure)}");
                if (!enough || t.Turns.Count == 0) RecordStore.Keep(of, t.Complete ? (int?)null : t.Turns.Count == 0 ? 0 : t.ReachedTurn + 1);
                Told = t.Complete ? "되짚음" : $"{(t.Turns.Count == 0 ? "되짚지 못함" : $"{t.ReachedTurn + 1}턴까지만 되짚음")}{(enough ? ", 더 기다리지 않음" : "")}: {t.Failure}";
                changed();
                if (Limits.Of(of, out string why) == Limit.All) { Sorry(why); yield break; }
                last = enough ? null : game; tape = t; about = of;
                if (t.Complete || enough) Play();
                else new Dialog(why, Words.Of("재생", "Play"), Play, Cancel);
            }
            catch (Exception e) { Failed(e); }
        }

        private static void Play()
        {
            shown = EndGameDataContainer.Instance;
            Playback.Begin(tape, about.Version);
        }

        private static void Failed(Exception e)
        {
            Plugin.Failed("The replay", e);
            Told = $"오류: {e.GetType().Name}, {e.Message}";
            Sorry(Broken);
        }
    }
}
