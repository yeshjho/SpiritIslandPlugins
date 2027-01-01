using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Boomlagoon.JSON;
using Handelabra;
using Handelabra.SpiritIsland.Engine;
using Handelabra.SpiritIsland.Engine.Controller;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using SpiritIslandReplay.History;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpiritIslandReplay
{
    /// <summary>
    /// A replay on the game's own screen: the scene of a game, in which nobody plays. The answers come from a tape (Player says when), in
    /// the way the game takes the answers of the other players of a multiplayer game. To go to another place the game is opened there, in
    /// the way the game goes back to an earlier state (ReloadFromFile).
    /// </summary>
    internal sealed class Playback : MonoBehaviour, IScreen
    {
        private const string State = "replay:";                    // instead of the name of a file: the state in 'next'
        private const float Read = 2.5f;                           // seconds for a part of an event card

        private static Tape tape;                                  // to be played by the next game screen
        private static Func<string, object[], object> rules;
        private static bool other;                                 // the rules of the game that is watched are not the ones that are running
        private static Playback current;                           // the replay on the screen

        private sealed class Group { public List<Activation> Questions; public ActivationGroup Of; }

        private GameViewController view;
        private CanvasGroup layer;                                 // the panel and the log
        private Panel panel;
        private Story story;
        private Player player;
        private Aim aim;
        private Choice choice;
        private readonly List<Group> groups = new List<Group>();   // of questions the game waits for
        private Button section;                                    // of an event card, to go on
        private float sectionAt = -1;
        private Game next, opening; private byte[] state; private int opened, righted;       // righted: how often nobody had asked for it
        private bool players;                                      // had opened the game that is on the screen in the same place (Driver.Players)
        private bool clearing;                                     // the game clears the screen to open another state

        // ---- the way in and out

        public static void Begin(Tape what, string version)
        {
            tape = what; rules = Versions.Of(version); other = version != Versions.Current;
            Guard.Active = true;
            MenuController.PushViewController("Loading");
        }

        /// <summary>A replay was asked for, and there is none yet.</summary>
        public static bool Asked => tape != null && current is null;

        public static void Leave() => MenuController.PopToViewController("EndGame");

        /// <summary>Where the replay on the screen is, for a report. null: there is none.</summary>
        public static string Told
        {
            get
            {
                var p = current?.player; if (p == null) return null;
                var told = new List<string> { $"답 {p.Tape.Steps.Count}개 가운데 {p.At}개까지" };
                if (p.Phase >= 0) told.Add($"{p.Tape.Phases[p.Phase].Turn + 1}턴 {p.Tape.Phases[p.Phase].Phase}");
                told.Add(p.Lost ? "더 재생할 수 없음" : p.AtEnd ? "끝" : p.Going ? "다른 곳으로 가는 중" : p.Paused ? "멈춤" : "재생 중");
                told.Add("속도 " + Speeds[speed].Korean);
                if (current.righted > 0) told.Add($"화면을 다시 맞춘 횟수 {current.righted}");
                if (!p.Tape.Complete) told.Add("끝까지 되짚지 못함: " + p.Tape.Failure);
                return string.Join("; ", told);
            }
        }

        /// <summary>
        /// No replay is on the screen any more, or about to be. When the game's screen goes away, the engine may have taken away the object of the replay first, and
        /// then calls it null. There is still everything to be done then: what counts here and above is whether there was a replay.
        /// </summary>
        public static void End()
        {
            Guard.Active = false;
            tape = null; rules = null;
            var over = current; if (over is null) return;
            current = null;
            Time.timeScale = 1f;
            over.player?.Dispose();
        }

        // ---- how fast

        /// <summary>What the player goes through with the button for the speed: how fast the game's clock goes, and whether anything moves.</summary>
        public static readonly (string Korean, string English, float Clock, bool Still)[] Speeds = { ("느리게", "Slow", 0.5f, false), ("보통", "Normal", 1f, false), ("빠르게", "Fast", 2.5f, false), ("연출 없이", "Instant", 2.5f, true) };
        private static int speed = 1;                              // for the next replay too
        public static int Speed { get => speed; set { speed = value % Speeds.Length; Time.timeScale = Speeds[speed].Clock; } }

        private static IEnumerator Start(GameViewController view)
        {
            yield return null;
            IEnumerator show;
            try
            {
                current = new GameObject("Replay").AddComponent<Playback>();
                current.view = view;
                current.section = Member<Button>(view.HUDView, "ResolveEventSectionButton");
                current.choice = new Choice(view);
                current.player = new Player(tape, rules, current, Plugin.Log.LogInfo) { Other = other };
                var canvas = Ui.Canvas(current.transform, "Replay Canvas", -1);
                current.layer = canvas.gameObject.AddComponent<CanvasGroup>();
                var start = Versions.Read(tape.Start);
                current.story = Story.Create(canvas, Limits.Unknown(start.Spirits.Select(s => s.Identifier)));
                current.panel = Panel.Create(canvas, current.player);
                Speed = speed;
                try { current.aim = new Aim(view, current.gameObject); }
                catch (Exception e) { Plugin.Failed("What a power is used on cannot be shown", e); }
                view.TutorialManager.EnableTutorial(false);
                view.TutorialManager.EnablePostTutorialHints(false);
                current.opening = start; current.state = tape.Start;
                show = (IEnumerator)displayGame.Invoke(view, new object[] { start, false, false, null, null, false });
            }
            catch (Exception e) { Plugin.Failed("The replay does not start", e); if (current != null) current.enabled = false; EndScreen.Return(EndScreen.Broken); yield break; }
            yield return view.StartCoroutine(show);
        }

        private void Update()
        {
            try
            {
                Cover();
                TurnPage();
                player.Tick();
                Shown(() => { aim?.Update(); return true; });
                panel.Show(view.GetGameController(), ((IScreen)this).Loading);
                Telling();
            }
            catch (Exception e)
            {
                Plugin.Failed("The replay stops", e);
                player.Stop();
                try { panel.Show(view.GetGameController(), false); } catch (Exception again) { Plugin.Failed("The panel cannot tell it", again); }
            }
        }

        /// <summary>The help and the like are screens of their own on top of this one, but below everything that has no camera, as the panel.</summary>
        private void Cover()
        {
            bool covered = SceneManager.sceneCount > 1;
            if (layer.blocksRaycasts == !covered) return;
            layer.alpha = covered ? 0f : 1f; layer.blocksRaycasts = layer.interactable = !covered;
        }

        /// <summary>Nothing of the replay depends on the log: where it fails, it is gone.</summary>
        private void Telling()
        {
            if (story == null) return;
            try { story.Show(view.GetGameController(), ((IScreen)this).Loading); }
            catch (Exception e) { Plugin.Failed("What happens cannot be told", e); story.Clear(); story = null; }
        }

        // ---- the screen, for the player

        private static readonly AccessTools.FieldRef<GameViewController, string> reloading = AccessTools.FieldRefAccess<GameViewController, string>("_reloadingFilename");
        private static readonly AccessTools.FieldRef<GameViewController, Stack<GameAction>> processing = AccessTools.FieldRefAccess<GameViewController, Stack<GameAction>>("_processingGameActions");
        private static readonly AccessTools.FieldRef<GameViewController, Activation> running = AccessTools.FieldRefAccess<GameViewController, Activation>("_runningRemoteActivation");
        private static readonly System.Reflection.MethodInfo runRemote = Method(typeof(GameViewController), "RunRemoteActivation");
        private static readonly System.Reflection.MethodInfo displayGame = Method(typeof(GameViewController), "DisplayGame");

        float IScreen.Now => Time.time;                            // the game's clock: it goes faster and slower with the speed
        GameController IScreen.Game => view.GetGameController();

        bool IScreen.Loading
        {
            get
            {
                var gc = view.GetGameController();
                return gc == null || reloading(view) != null || !view.CanRunGame && !gc.IsGameOver;
            }
        }

        bool IScreen.Covered => SceneManager.sceneCount > 1 || view.MenuPanel.gameObject.activeSelf || Reporting;

        /// <summary>The window for reports is open: this plugin's, or the one of the Korean patch, whose types are others with the same names.</summary>
        private bool Reporting => view.BlockingPanels.Any(p => p != null && p.name == "Report Window" && p.gameObject.activeInHierarchy);

        /// <summary>A window the user has opened holds the game back: the whole log, a card, what lies at a place.</summary>
        private bool Reading => view.BlockingPanels.Any(p => p != null && p.ShouldBlockNextState(view.GetGameController()));

        bool IScreen.Busy
        {
            get
            {
                var gc = view.GetGameController();
                return !gc.DidRunCurrentState || processing(view).Count > 0 || gc.UnresolvedGameActions.Any() || gc.IsReadyToEnterNextState || running(view) != null || view.IntentManager.IsProcessingIntent
                    || groups.Any(g => !g.Of.IsFinished) || gc.Activations.Any(a => a is StartOfGameActivation && a.IsActivated);
            }
        }

        string IScreen.Doing
        {
            get
            {
                var gc = view.GetGameController();
                return $"{gc.StateController} {gc.DidRunCurrentState} {gc.Game.Journal.JournalEntries.Count()} {processing(view).Count} {gc.UnresolvedGameActions.Count()} {gc.UnresolvedGameActions.LastOrDefault()?.GetType().Name} {groups.Count} {running(view)?.InstanceIdentifier}{(Reading ? " " + Time.time : "")}";
            }
        }

        bool IScreen.Showing => processing(view).Count > 0;

        List<Activation> IScreen.Asked
        {
            get
            {
                groups.RemoveAll(g => g.Of.IsFinished);
                return groups.SelectMany(g => g.Questions).Where(CanBeUsed).ToList();
            }
        }

        List<Activation> IScreen.Free => view.GetGameController().Activations.Where(CanBeUsed).ToList();

        private bool CanBeUsed(Activation a) => a.CanBeUsedByView && view.ProcessingActivations.Contains(a);

        /// <summary>A power is shown before it is used, and the cards before one is chosen.</summary>
        bool IScreen.Show(Rebuilder.Step answer, Activation question, float seconds) =>
            question is UsePowerActivation power ? Shown(() => aim == null || aim.Show(power, answer.D.Target(power), seconds)) :
            question is SelectCardActivation card ? Shown(() => choice.Show(card, card.CardChoices.FirstOrDefault(c => answer.D.A.Contains(c.Identifier)), seconds)) : true;

        void IScreen.Hide() => Shown(() => { aim?.Hide(); return true; });

        /// <summary>Nothing of the replay depends on it: where it fails, the answer is given without it.</summary>
        private bool Shown(Func<bool> what)
        {
            try { return what(); }
            catch (Exception e)
            {
                Plugin.Failed("What an answer is going to do cannot be shown", e);
                try { aim?.Clear(); } catch (Exception) { }
                return true;
            }
        }

        void IScreen.Give(Rebuilder.Step answer, Activation question, bool free)
        {
            answer.Give(question);
            if (!free) return;                                     // the game waits for it and goes on (HandleExclusiveActivation)
            running(view) = question;
            view.WillProceedWithActivation(question);
            view.StartCoroutine((IEnumerator)runRemote.Invoke(view, new object[] { question }));
        }

        void IScreen.Open(byte[] state, bool asked, bool players)
        {
            next = opening = Versions.Read(state); this.state = state; this.players = players;
            groups.Clear(); sectionAt = -1; clearing = false;
            Shown(() => { aim?.Clear(); return true; });
            // the game takes this setting along from the game that is on the screen
            view.GetGameController().Game.SetAskAdjacenciesForRuleActions(next.AskAdjacenciesForRuleActions);
            quiet = !asked; if (quiet) righted++;
            try { view.ReloadFromFile(State + ++opened, false, false, false); } finally { quiet = false; }
        }

        /// <summary>The parts of an event card wait for a button.</summary>
        private void TurnPage()
        {
            if (section == null || !section.gameObject.activeInHierarchy || player.Holding || ((IScreen)this).Covered) { sectionAt = -1; return; }
            if (sectionAt < 0) sectionAt = Time.time;
            else if (Time.time - sectionAt > Read) section.gameObject.SetActive(false);
        }

        // ---- the game's own code

        public static void Patch(Harmony harmony)
        {
            HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(Playback), name);
            void Before(Type type, string method, string mine) => harmony.Patch(Method(type, method), prefix: Mine(mine));
            void After(Type type, string method, string mine) => harmony.Patch(Method(type, method), postfix: Mine(mine));
            var screen = typeof(GameViewController);

            Before(screen, "SetupGame", nameof(BeforeSetup));
            harmony.Patch(Method(screen, "OnDestroy"), finalizer: Mine(nameof(AfterDestroy)));      // also when the game stumbles there
            Before(typeof(GameSerializer), "LoadGame", nameof(BeforeLoad));
            Before(typeof(GameSerializer), "ReadBytes", nameof(BeforeRead));
            Before(typeof(GameController), "StartGame", nameof(BeforeStartGame));
            After(typeof(GameController), "RunStartOfGameCoroutines", nameof(AfterStarting));
            Before(typeof(Activation), "Proceed", nameof(BeforeGrowing));
            Before(typeof(GameOverActionView), "DidPerformAction", nameof(BeforeGameOver));

            // the answers
            Before(screen, "HandleExclusiveActivation", nameof(BeforeAsking));
            After(screen, "ShouldBlockGameAction", nameof(Hold));
            After(screen, "ShouldBlockNextState", nameof(Hold));
            Before(screen, "HandleGetAvailableIslandBoards", nameof(BeforeBoards));
            Before(screen, "CheckActionForFinderSpecialRule", nameof(BeforeWays));
            After(typeof(SetAdjacencyActivation), "ShouldAutoResolve", nameof(AfterDecided));
            Before(screen, "ShouldPromptBeforeActivation", nameof(No));
            Before(screen, "CreateUndoIfNecessary", nameof(Nothing));
            Before(screen, "ProceededWithActivation", nameof(BeforeProceeded));
            harmony.Patch(Method(screen, "ProceededWithActivation"), finalizer: Mine(nameof(AfterProceeded)));
            Before(typeof(GrowthPanel), "Restore", nameof(BeforeGrowth));
            After(typeof(SelectCardActivationView), "Activate", nameof(AfterChoice));
            Before(typeof(EffectsHelper), "PlayEffect", nameof(BeforeSound));
            Before(screen, "UpdateDiscordPresence", nameof(Nothing));

            // A Diversity of Spirits: with one player the game draws lots for who is next, with several it hides what the others have. A spectator may see it all
            Before(screen, "UpdateADiversityOfSpiritsFocus", nameof(BeforeLots));
            Before(screen, "ShowSpiritFullViewHandler", nameof(Yes));
            harmony.Patch(AccessTools.GetDeclaredMethods(typeof(MultiplayerManager)).FirstOrDefault(m => m.Name == "IsControllingSpirit" && m.GetParameters()[0].ParameterType == typeof(string)) ?? throw new MissingMethodException("MultiplayerManager", "IsControllingSpirit"), prefix: Mine(nameof(Yes)));

            // a spectator has nothing to click
            Before(typeof(ActivationView), "ControlsActivation", nameof(No));
            Before(typeof(IntentManager), "AddIntent", nameof(OnlyTheStart));
            Before(typeof(SpiritSubPanel), "CanShow", nameof(No));
            Before(typeof(StatePanel), "Show", nameof(BeforeBanner));
            Before(typeof(MessagePanel), "ShowMessage", nameof(BeforeMessage));
            After(typeof(GameConstants), "GetFullCardDuration", nameof(AfterDuration));
            harmony.Patch(AccessTools.DeclaredPropertyGetter(typeof(GameConstants), "UseInstantAnimations"), postfix: Mine(nameof(AfterStill)));
            harmony.Patch(AccessTools.DeclaredPropertySetter(typeof(GameConstants), "UseInstantAnimations"), prefix: Mine(nameof(BeforeStill)));
            After(typeof(IslandZoomer), "UpdateZoomPrefs", nameof(AfterZoom));
            After(typeof(SpiritView), "UpdateInnatePowerViewsAnimated", nameof(AfterInnates));
            Before(typeof(QuickPlayInfoPanel), "Configure", nameof(Nothing));
            Before(typeof(MenuPanel), "QuitClicked", nameof(BeforeQuit));
            After(typeof(MenuPanel), "UpdateGameplay", nameof(AfterGameplay));

            if (runRemote == null || displayGame == null || reloading == null || processing == null || running == null || AccessTools.Field(typeof(HUDView), "ResolveEventSectionButton") == null || AccessTools.Field(typeof(MenuPanel), "GameplayPanel") == null || AccessTools.DeclaredMethod(typeof(RevealAreaView), "ShowTabForSpirit") == null)
                throw new MissingMemberException("the game's screen has changed");
        }

        private static System.Reflection.MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
        private static T Member<T>(object of, string field) where T : class => AccessTools.Field(of.GetType(), field).GetValue(of) as T;

        private static bool BeforeSetup(GameViewController __instance, ref IEnumerator __result)
        {
            if (tape == null) { End(); return true; }              // a real game: nothing may be held back in it
            __result = Start(__instance);
            return false;
        }

        private static void AfterDestroy()
        {
            if (!Guard.Active) return;
            if (Asked) EndScreen.Lost();
            End();
        }

        private static bool BeforeLoad(string name, ref Game __result, ref JSONObject viewData)
        {
            if (current == null || name == null || !name.StartsWith(State)) return true;
            __result = current.next; current.next = null; viewData = null;
            return false;
        }

        private static bool BeforeRead(string name, ref byte[] __result)
        {
            if (current == null || name == null || !name.StartsWith(State)) return true;
            __result = new byte[0];
            return false;
        }

        /// <summary>The pieces of a game that is opened at another place get the order they had there. What the screen asks while it is played leaves nothing behind (Glance, StandIns).</summary>
        private static void BeforeStartGame(GameController __instance)
        {
            if (current == null || current.opening == null || __instance.Game != current.opening) return;
            Glance.Watch(__instance, current.player.Settings, RulesAsk); StandIns.Put(__instance, current.player.Settings); Driver.Order(__instance, current.state);
            current.opening = null; current.state = null;
        }

        /// <summary>Whether what the engine is asked now is asked by the rules, and not by the screen: then whoever has called the engine goes on with one of its coroutines.</summary>
        private static bool RulesAsk()
        {
            var trace = new System.Diagnostics.StackTrace(); System.Reflection.MethodBase last = null;
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var method = trace.GetFrame(i).GetMethod(); var of = method?.DeclaringType?.Assembly; if (of == null) continue;      // a method that is patched has none
                if (of == typeof(GameController).Assembly) last = method;
                else if (last != null && of != typeof(object).Assembly && of != typeof(Enumerable).Assembly) break;
            }
            return last != null && last.Name == "MoveNext" && !typeof(IEnumerable).IsAssignableFrom(last.DeclaringType);
        }

        /// <summary>Where the players had not opened the game themselves, the growth that needs no decision is left to the answers (Driver.Players).</summary>
        private static void AfterStarting(ref IEnumerator __result) { if (current != null && !current.players) __result = Starting(__result); }

        private static bool starting;

        private static IEnumerator Starting(IEnumerator game)
        {
            while (true)
            {
                bool more;
                starting = true;
                try { more = game.MoveNext(); } finally { starting = false; }
                if (!more) yield break;
                yield return game.Current;
            }
        }

        private static bool BeforeGrowing(Activation __instance, ref IEnumerator __result)
        {
            if (!starting || !(__instance is SpiritPhaseActivation growth) || !growth.ShouldUseActivationAutomatically) return true;
            __result = Nobody();
            return false;
        }

        private static IEnumerator Nobody() { yield break; }

        /// <summary>The game would save the game, let the island fade and go to the result screen.</summary>
        private static bool BeforeGameOver(ref IEnumerator __result)
        {
            if (current == null) return true;
            __result = current.Over();
            return false;
        }

        private IEnumerator Over() { while (!player.Over()) yield return null; }

        /// <summary>
        /// The game shows again which innate powers can be used. The view of one that cannot is gone only when the frame is over. When the game
        /// does this twice in one frame, it finds that view once more, wants to take it away in the next frame, fails, and waits for ever for
        /// the end of the action it is showing (a card is forgotten: elements are lost, then energy is gained). So it looks a frame later.
        /// </summary>
        private static void AfterInnates(ref IEnumerator __result) { if (current != null) __result = Later(__result); }

        private static IEnumerator Later(IEnumerator what)
        {
            yield return null;
            while (what.MoveNext()) yield return what.Current;
        }

        private static void BeforeAsking(IEnumerable<Activation> activations, ActivationGroup group)
        {
            if (current != null) current.groups.Add(new Group { Questions = activations.ToList(), Of = group });
        }

        private static void AfterChoice(Activation activation) { if (current != null && activation is SelectCardActivation card) current.Shown(() => { current.choice.Open(card); return true; }); }

        private static void Hold(GameViewController __instance, ref bool __result)
        {
            if (current != null && __instance.CanRunGame && current.player.Holding) __result = true;
        }

        private static bool BeforeBoards(GameViewController __instance, bool thematic, ref IEnumerable<string> __result)
        {
            if (current == null) return true;
            __result = current.player.Settings.Free(__instance.GetGameController(), thematic);
            return false;
        }

        private static bool BeforeWays(GameAction action)
        {
            if (current == null) return true;
            current.player.Settings.Tell(action);
            return false;
        }

        /// <summary>Which neighbours an isolated land keeps is only shown where a player chose something else than the game.</summary>
        private static void AfterDecided(SetAdjacencyActivation __instance, ref bool __result) => __result |= current != null && current.player.Settings.Decided(__instance);

        /// <summary>On this screen every game looks like one of a single player. But in a game of several nobody has drawn these lots, and with other numbers
        /// everything that comes by chance later would be something else.</summary>
        private static bool BeforeLots(GameViewController __instance, ref bool __result)
        {
            if (current == null || !__instance.GetGameController().IsGameMultiplayer) return true;
            __result = false;
            return false;
        }

        /// <summary>After an answer of a spirit that still has to grow the game opens its growth, for its player. Here only a click does.</summary>
        private static bool BeforeGrowth() => current == null || !proceeding;
        private static void BeforeProceeded() => proceeding = true;
        private static void AfterProceeded() => proceeding = false;
        private static bool proceeding;

        /// <summary>The game makes a sound when it goes back to an earlier state. It is only for those who have asked for that.</summary>
        private static bool BeforeSound(string effectID) => !quiet || effectID != "Undo";
        private static bool quiet;

        private static bool Nothing() => current == null;

        private static bool No(ref bool __result)
        {
            if (current != null) __result = false;
            return current == null;
        }

        private static bool Yes(ref bool __result)
        {
            if (current != null) __result = true;
            return current == null;
        }

        private static bool OnlyTheStart(Activation activation) => current == null || activation is StartOfGameActivation;

        private static void BeforeBanner(ref StatePanelInteraction interaction) { if (current != null) interaction = StatePanelInteraction.None; }

        private static void BeforeMessage(ref MessagePriority priority) { if (current != null && priority > MessagePriority.Standard) priority = MessagePriority.Standard; }

        // the setting 'until I click'
        private static void AfterDuration(float canonicalDuration, ref float __result) { if (current != null && __result > 100f) __result = canonicalDuration; }

        // The setting for animations. The game itself turns it off while it clears the screen, and then sets it as it was. In a replay it is
        // never written, so that it is still the player's when a replay ends in between.
        private static void AfterStill(ref bool __result) { if (current != null && (current.clearing || Speeds[speed].Still)) __result = true; }
        private static bool BeforeStill() { if (current != null) current.clearing = !current.clearing; return current == null; }

        // Without animations the map does not go near a land, but it does not find back either, when they were turned off while it was there
        private static void AfterZoom(IslandZoomer __instance, ref bool ____prefInstantAnimations) { if (current != null && !__instance.IsUnzoomed) ____prefInstantAnimations = false; }

        private static bool BeforeQuit()
        {
            if (current == null) return true;
            Leave();
            return false;
        }

        /// <summary>The menu opens.</summary>
        private static void AfterGameplay(MenuPanel __instance)
        {
            if (current == null) return;
            Member<GameObject>(__instance, "GameplayPanel").SetActive(false);
            // 'Main Menu': from a replay one comes back to the result screen
            var quit = Ui.Find(__instance.gameObject, nameof(MenuPanel.QuitClicked));
            if (quit != null) quit.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).text = Words.Of("나가기", "Leave Replay");
        }
    }
}
