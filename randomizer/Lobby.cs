// The game's own screen for new games: what it shows, and how it gets to show what has been drawn. It is set in the way the game itself does it when something
// comes from the other players of a room, so the pictures, the sounds and the difficulty are the game's.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using Photon.Client;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandRandomizer
{
    internal static class Lobby
    {
        /// <summary>Null when it is not there.</summary>
        public static NewGameViewController Screen;
        private static NewGameDataContainer Data => NewGameDataContainer.Instance;

        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
        public static T Get<T>(string name) => (T)Field(typeof(NewGameViewController), name).GetValue(Screen);
        private static void Do(string name, params object[] with)
        {
            var method = typeof(NewGameViewController).GetMethods(All).FirstOrDefault(m => m.Name == name && !m.IsGenericMethod && m.GetParameters().Length == with.Length) ?? throw new MissingMethodException(nameof(NewGameViewController), name);
            try { method.Invoke(Screen, with); } catch (TargetInvocationException e) when (e.InnerException != null) { throw new InvalidOperationException(name, e.InnerException); }
        }

        /// <summary>The next spirits for an island that has been played on already: only they can be chosen.</summary>
        public static bool Wave => Data != null && Data.SecondWaveGameController != null;
        /// <summary>Whether the player can change anything here, as far as the game is concerned.</summary>
        public static bool Mine => !MultiplayerManager.IsInRoom || MultiplayerManager.IsRoomOwner && !MultiplayerManager.IsLocalPlayerReady && !MultiplayerManager.IsResumingGame;
        /// <summary>A game that is gone on with is as it is.</summary>
        public static bool Open => Screen != null && Data != null && !(MultiplayerManager.IsInRoom && MultiplayerManager.IsResumingGame);

        // ---- what it shows

        public static Setup Now()
        {
            var d = Data; var s = new Setup { Boards = d.Boards.ToList(), Layout = d.BoardLayout?.ToList(), Thematic = Get<bool>("_usingThematicMap"), Adversary = d.Adversary, Level = d.AdversaryLevel ?? 0, Second = d.SupportingAdversary, SecondLevel = d.SupportingAdversaryLevel ?? 0, Scenario = d.Scenario, Tokens = d.UseTokens };
            foreach (var id in d.Spirits) s.Seats.Add(new Seat { Spirit = id, Aspect = d.Aspects.TryGetValue(id, out var a) && a != null ? a : "", Player = MultiplayerManager.IsInRoom ? MultiplayerManager.PlayerControllingSpirit(id)?.ActorNumber ?? 0 : 0 });
            s.Difficulty = !Wave ? Draw.Of(s) : int.TryParse(new string(Get<TextMeshProUGUI>("DifficultyLabel").text.Where(char.IsDigit).ToArray()), out int n) ? n : 0; return s;
        }

        /// <summary>told: what the one who leads the room has said of it; null for the one who can change it.</summary>
        public static Situation Situation(Told told)
        {
            var s = new Situation { Now = Now(), Room = MultiplayerManager.IsInRoom, Extra = told?.Extra ?? DLCHelper.IsExtraIslandBoardAllowed, Islands = told?.Islands ?? DLCHelper.IsArchipelagoAllowed, Two = told?.Two ?? DLCHelper.AreTwoAdversariesAllowed, Most = told?.Most ?? (MultiplayerManager.IsInRoom ? MultiplayerManager.GetMaxPlayers() : DLCHelper.MaximumNumberOfSpirits), Wave = Wave, Next = Wave ? Data.SecondWaveNumberOfSpirits : 0 };
            var owned = told?.Owned ?? Owned(); s.Owned = owned.Contains; s.Tokens = Data.UseTokens && !(told?.Forced ?? Forced);
            if (!s.Room) s.People.Add(new Person { Spirits = s.Now.Seats.Count, Can = (x, a) => DLCHelper.IsSpiritPlayable(x.Id) && (a.Id == "" || DLCHelper.IsAspectPlayable(x.Id, a.Id)) });
            // for the next wave the players know how many they get before any spirit is there
            else foreach (var p in Players) s.People.Add(new Person { Actor = p.ActorNumber, Name = p.NickName, Spirits = Wave && s.Now.Seats.Count == 0 ? MultiplayerManager.GetPlayerCommaSeparatedProperty("spirits", p).Count() : s.Now.Seats.Count(x => x.Player == p.ActorNumber), Can = With(told != null && told.Has.TryGetValue(p.ActorNumber, out var has) ? has : Room.Has(p)) });
            if (!Wave) return s;
            // those that have been on the island already do not come again
            var gone = new HashSet<string>(Data.SecondWaveGameController.Game.PreviousGameData.SelectMany(g => g.SpiritsUsed)); foreach (var p in s.People) { var can = p.Can; p.Can = (x, a) => !gone.Contains(x.Id) && (Data.UseTokens || !a.Tokens) && can(x, a); } return s;
        }
        /// <summary>Another text as soon as something in it is another one.</summary>
        public static string Print()
        {
            var d = Data; string Who(string spirit) => MultiplayerManager.IsInRoom ? (MultiplayerManager.PlayerControllingSpirit(spirit)?.ActorNumber ?? 0).ToString() : ""; var layout = d.BoardLayout;
            return string.Join("|", string.Join(",", d.Spirits.Select(x => x + "_" + (d.Aspects.TryGetValue(x, out var a) ? a : "") + Who(x))), string.Join(",", d.Boards), layout == null ? "" : string.Join(",", layout.Select(p => p.Key + p.Value)), d.Adversary, d.AdversaryLevel, d.SupportingAdversary, d.SupportingAdversaryLevel, d.Scenario, d.UseTokens, Forced, Get<bool>("_usingThematicMap"), Mine, MultiplayerManager.IsInRoom ? string.Join(",", Players.Select(p => p.ActorNumber)) : "");
        }
        public static List<string> Spirits => Data.Spirits;
        /// <summary>With these expansions.</summary>
        public static Func<Spirit, Aspect, bool> With(ICollection<string> expansions) => (x, a) => expansions.Contains(x.Expansion) && expansions.Contains(a.Expansion);
        public static IEnumerable<Player> Players => MultiplayerManager.PlayersInCurrentRoom.Values.OrderBy(p => p.ActorNumber);

        private static HashSet<string> owned;
        /// <summary>The boards, adversaries and scenarios that can be played on this computer.</summary>
        public static HashSet<string> Owned() => owned ?? (owned = new HashSet<string>(Facts.Boards.Select(b => b.Id).Where(b => DLCHelper.IsBoardPlayable(b)).Concat(Facts.Adversaries.Select(a => a.Id).Where(DLCHelper.IsAdversaryPlayable)).Concat(Facts.Scenarios.Select(x => x.Id).Where(DLCHelper.IsScenarioPlayable))));

        /// <summary>
        /// Before the game gets the lobby ready. The switches of the expansions are in a panel that nobody has opened yet, and until then they are off, whatever the
        /// player has chosen. The game then switches one on by itself when an aspect needs it, also one of the wave before, and in a room it loses the next spirits over that.
        /// </summary>
        public static void Early(NewGameViewController screen)
        {
            Screen = screen; if (!MultiplayerManager.IsInRoom || MultiplayerManager.IsRoomOwner) foreach (var t in Get<NewGameToggle[]>("MajorExpansionToggles")) t.Initialize();
        }
        public static void Begin(NewGameViewController screen) { Screen = screen; owned = null; forced = null; }
        public static void End() { Screen = null; forced = null; }

        // ---- the expansions: the game switches one of them on when a spirit or an adversary cannot be played without. What has come so goes away again with it

        private static NewGameToggle forced;
        private static List<NewGameToggle> On => Get<NewGameToggle[]>("MajorExpansionToggles").Where(t => t.Toggle.isOn).ToList();
        /// <summary>Whether there are tokens only because of what has been drawn.</summary>
        public static bool Forced { get { if (forced == null) return false; var on = On; return on.Count == 1 && on[0] == forced; } }

        private static void Expansions()
        {
            bool was = Forced; var own = was ? new List<NewGameToggle>() : On; if (was) { forced.SetInteractable(true); forced.Toggle.isOn = false; } else Do("UpdateRequiredExpansionToggles");        // switching it off asks whether it is needed
            forced = On.FirstOrDefault(t => !own.Contains(t));
        }

        // ---- the island on it

        /// <summary>A board as it lies there: its middle, how large it is, how far it is turned, where its name and its spirit are, and how far it reaches. All in the measures of the island, upwards.</summary>
        internal sealed class Lies { public string Board; public Vector2 At, Size, Name, Home, Low, High; public float Turn; }
        private static readonly FieldInfo board = AccessTools.Field(typeof(NewGameBoardItemView), "MainImage"), title = AccessTools.Field(typeof(IslandBoardView), "TitleLabel");
        /// <summary>While the boards move to their places, where they are at the moment.</summary>
        public static List<Lies> Island()
        {
            var all = new List<Lies>(); var view = Screen == null ? null : Screen.IslandView; if (view == null || view.IslandBoardParent == null) return all; var sea = view.transform;
            foreach (Transform one in view.IslandBoardParent)
            {
                if (!one.gameObject.activeSelf || !(one.GetComponent<NewGameBoardItemView>() is NewGameBoardItemView b) || b.IslandBoard == null || !(board.GetValue(b) is Image image)) continue; var box = image.rectTransform; var r = box.rect; Vector2 To(Vector3 v) => sea.InverseTransformPoint(box.TransformPoint(v));
                Vector2 middle = To(r.center), across = To(new Vector3(r.xMax, r.center.y)) - middle, up = To(new Vector3(r.center.x, r.yMax)) - middle; var corners = new[] { across + up, across - up, up - across, -across - up }.Select(v => middle + v * .9f).ToList();        // the land does not fill the corners of its picture
                all.Add(new Lies { Board = b.IslandBoard.Identifier, At = middle, Size = new Vector2(2 * across.magnitude, 2 * up.magnitude), Turn = Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg, Name = title.GetValue(b) is TMP_Text t ? (Vector2)sea.InverseTransformPoint(t.rectTransform.TransformPoint(t.rectTransform.rect.center)) : middle, Home = sea.InverseTransformPoint(b.SpiritParent.position), Low = corners.Aggregate(Vector2.Min), High = corners.Aggregate(Vector2.Max) });
            }
            return all;
        }
        /// <summary>The sea around the boards of one of the two maps.</summary>
        public static Image Sea(bool thematic) => Get<Image>(thematic ? "ThematicBackgroundImage" : "BalancedBackgroundImage");

        // ---- and how it changes

        private static float hushed;
        /// <summary>A spirit calls when it comes. Of those that a roll puts on the island all would do so at the same time, also who has been there before, and before anybody has seen them (Result).</summary>
        public static bool Hushed => Time.unscaledTime < hushed;
        public static void Shown() => hushed = 0;
        /// <summary>This one is heard all the same.</summary>
        public static void Call(string spirit, string aspect) { float was = hushed; hushed = 0; EffectsHelper.PlaySpiritEffect(spirit, aspect == "" ? null : aspect); hushed = was; }

        /// <summary>Puts a game on the screen, and in a room before all others.</summary>
        public static void Show(Setup to)
        {
            bool room = MultiplayerManager.IsInRoom; var d = Data; var players = room ? Players.ToList() : null; hushed = Time.unscaledTime + 3;
            // nobody has agreed to this yet, and the game would begin at once if they all had
            if (room) foreach (var p in players) if (MultiplayerManager.GetPlayerProperty<bool>("ready", p)) MultiplayerManager.SetPlayerProperty("ready", false, p);

            var was = room ? players.ToDictionary(p => p, p => string.Join(",", MultiplayerManager.GetPlayerCommaSeparatedProperty("spirits", p))) : null;
            d.ClearBoardsAndSpirits(); foreach (var x in to.Seats) d.AddSpirit(x.Spirit, x.Aspect == "" ? null : x.Aspect); d.Boards.AddRange(to.Boards); d.BoardLayout = to.Layout?.ToList(); d.ArchipelagoSpacingFactor = 0; d.ArchipelagoAngleAdjustments.Clear();
            if (!Wave)
            {
                d.Adversary = to.Adversary; d.AdversaryLevel = to.Level > 0 ? to.Level : (int?)null; d.SupportingAdversary = to.Second; d.SupportingAdversaryLevel = to.SecondLevel > 0 ? to.SecondLevel : (int?)null; d.Scenario = to.Scenario;
                Map(to.Thematic, to.Scenario); Expansions(); Choices(d);                                // the map first: a switch sends everything to the room at once
            }
            if (room)
            {
                // everybody gets it from the room, this computer too: then its screen changes as all others do
                Do("SetMultiplayerPropertiesFromModel");
                foreach (var p in players) { var own = to.Seats.Where(x => x.Player == p.ActorNumber).Select(x => x.Spirit).ToList(); if (string.Join(",", own) != was[p]) MultiplayerManager.SetPlayerCommaSeparatedProperty("spirits", own, p); }
                if (!Wave) Cards();
            }
            else
            {
                if (!Wave) Do("RefreshAvailableBoards");
                var changed = new PhotonHashtable { ["C1"] = string.Join(",", d.Spirits) }; if (!Wave) foreach (var k in new[] { "boards", "layout", "adversary", "level", "adversary2", "level2", "scenario" }) changed[k] = "";        // it only looks at the names
                Do("UpdateViewToMatchModel", true, changed); Shown();
                if (!Wave) Get<NewGameAdversarySelector>("SupportingAdversarySelector").SetInteractable(d.Adversary != null);
            }
        }

        /// <summary>The sea below, and the button for the other side of the boards.</summary>
        private static void Map(bool thematic, string scenario)
        {
            Field(typeof(NewGameViewController), "_usingThematicMap").SetValue(Screen, thematic); Get<TextMeshProUGUI>("BoardSideLabel").text = thematic ? "Thematic Map" : "Balanced Map";
            var button = Get<Button>("ToggleBoardSideButton"); button.image.sprite = Get<Sprite>(thematic ? "ThematicSideSprite" : "BalancedSideSprite"); button.gameObject.SetActive(scenario != Facts.River); button.interactable = true;
            if (!MultiplayerManager.IsInRoom) Get<Image>("ThematicBackgroundImage").DOFade(thematic ? 1 : 0, GameConstants.CardFlipDuration);
        }

        /// <summary>The lists of adversaries and scenarios. Who leads a room has to set them by hand, as the game thinks that they have been used.</summary>
        private static void Choices(NewGameDataContainer d)
        {
            NewGameAdversarySelector main = Get<NewGameAdversarySelector>("AdversarySelector"), second = Get<NewGameAdversarySelector>("SupportingAdversarySelector");
            Screen.SetAdversary(false, d.Adversary, false); Screen.SetAdversary(true, d.SupportingAdversary, false); main.UpdateLevelLabel(d.AdversaryLevel); main.ShowLevelButton(d.Adversary != null); second.UpdateLevelLabel(d.SupportingAdversaryLevel); second.ShowLevelButton(d.SupportingAdversary != null);
            second.SetInteractable(d.Adversary != null); Get<NewGameScenarioSelector>("ScenarioSelector").SelectIdentifier(d.Scenario, false);
        }
        private static void Cards()
        {
            var gc = typeof(NewGameViewController).GetMethod("UpdateDifficultyLabel", All).Invoke(Screen, new object[] { false });
            Do("UpdateAdversaryCardView", Get<NewGameAdversarySelector>("AdversarySelector"), gc); Do("UpdateAdversaryCardView", Get<NewGameAdversarySelector>("SupportingAdversarySelector"), gc); Do("UpdateScenarioCardView", gc);
        }
    }
}
