// What the players of a room tell each other. Who leads it sends what is set and locked; whoever has the plugin as well sees it at once. It goes as an event of its
// own, which the game does not know and leaves alone, so nobody else notices.
//   hello   from someone who has come to the lobby, to the one who leads
//   all     the answer: everything that has to be known for the same numbers. Also to everybody when somebody begins to lead
//   some    what has changed since
//   roll    it has been rolled: what has been drawn anew. It comes after what the game itself sends of it
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using Photon.Client;
using Photon.Realtime;
using UnityEngine;

namespace SpiritIslandRandomizer
{
    /// <summary>What a guest knows from the one who leads. Silent: there is no answer.</summary>
    internal sealed class Told
    {
        public readonly Chances Chances = new Chances(); public readonly Locks Locks = new Locks(); public readonly HashSet<string> Owned = new HashSet<string>(); public readonly Dictionary<int, HashSet<string>> Has = new Dictionary<int, HashSet<string>>();
        public bool Forced, Extra, Islands, Two; public int Most, Version; public bool Known, Silent, Other;
    }

    internal sealed class Room : IOnEventCallback, IInRoomCallbacks
    {
        private const byte Code = 173; private const int Speaks = 1;                            // another number as soon as the others would not understand it any more
        private readonly Table table; public readonly Told Told = new Told(); private readonly Chances sent = new Chances(); private string sentLocks, sentRest; private float next, asked; private int leader; private bool joined;
        public Room(Table table) { this.table = table; }

        public void Begin()
        {
            if (!MultiplayerManager.IsInRoom) return; foreach (var p in Lobby.Players) Has(p); MultiplayerManager.AddCallbackTarget(this); joined = true; Lead();
        }
        public void End() { if (joined) MultiplayerManager.RemoveCallbackTarget(this); joined = false; }

        /// <summary>Somebody leads now: this player, who tells everybody, or another one, who is asked.</summary>
        private void Lead()
        {
            leader = MultiplayerManager.RoomOwner?.ActorNumber ?? 0; Told.Known = Told.Silent = Told.Other = false; Told.Version++; asked = Time.unscaledTime;
            if (MultiplayerManager.IsRoomOwner) All(null); else Send(new PhotonHashtable { ["k"] = "hello" }, new[] { leader });
        }

        /// <summary>Every frame.</summary>
        public void Tick()
        {
            if (!joined || !MultiplayerManager.IsInRoom) return; if ((MultiplayerManager.RoomOwner?.ActorNumber ?? 0) != leader) Lead();
            if (!MultiplayerManager.IsRoomOwner) { if (!Told.Known && !Told.Silent && Time.unscaledTime > asked + 2.5f) { Told.Silent = true; Told.Version++; } return; }
            if (Time.unscaledTime < next || MultiplayerManager.PlayersInCurrentRoom.Count < 2) return; string locks = table.Locks.Text, rest = Rest(); string some = sent.Version == seen && table.Chances.Version == mine ? "" : table.Chances.Since(sent); if (some == "" && locks == sentLocks && rest == sentRest) { Note(); return; }
            next = Time.unscaledTime + .15f; if (rest != sentRest) { All(null); return; } Send(new PhotonHashtable { ["k"] = "some", ["s"] = some, ["l"] = locks }, null); Note(); sentLocks = locks;
        }
        private int seen = -1, mine = -1;
        private void Note() { if (sent.Version == seen && table.Chances.Version == mine) return; sent.Text = table.Chances.Text; seen = sent.Version; mine = table.Chances.Version; }

        // ---- who has what

        private static readonly Dictionary<string, HashSet<string>> known = new Dictionary<string, HashSet<string>>();
        /// <summary>The expansions of a player, as they were when they came: for the next game in the same room the one who leads writes their own ones into everybody.</summary>
        public static HashSet<string> Has(Player p)
        {
            if (p.IsLocal) return new HashSet<string>(DLCHelper.AllUnlockedExpansions); string who = $"{MultiplayerManager.RoomName} {p.ActorNumber} {p.UserId}"; if (known.TryGetValue(who, out var has)) return has;
            var now = new HashSet<string>(p.GetCommaSeparatedProperty("expansions")); if (now.Count > 0) { if (known.Count > 200) known.Clear(); known[who] = now; } return now;
        }

        // ---- what is said

        private static string Rest() => $"{(Lobby.Forced ? 1 : 0)}{(DLCHelper.IsExtraIslandBoardAllowed ? 1 : 0)}{(DLCHelper.IsArchipelagoAllowed ? 1 : 0)}{(DLCHelper.AreTwoAdversariesAllowed ? 1 : 0)}{MultiplayerManager.GetMaxPlayers()}|{string.Join(";", Lobby.Players.Select(p => p.ActorNumber + ":" + string.Join(",", Has(p))))}";
        private void All(int? to)
        {
            string rest = Rest(), locks = table.Locks.Text; Send(new PhotonHashtable { ["k"] = "all", ["s"] = table.Chances.Text, ["l"] = locks, ["r"] = rest, ["o"] = string.Join(",", Lobby.Owned()) }, to is int one ? new[] { one } : null);
            if (to == null) { seen = -1; Note(); sentLocks = locks; sentRest = rest; }
        }
        /// <summary>For those who look on with the window open.</summary>
        public void Rolled(string fresh) { if (joined && MultiplayerManager.IsInRoom && MultiplayerManager.PlayersInCurrentRoom.Count > 1) Send(new PhotonHashtable { ["k"] = "roll", ["w"] = fresh }, null); }
        private static void Send(PhotonHashtable what, int[] to) { what["v"] = Speaks; MultiplayerManager.SendEvent(Code, what, ReceiverGroup.Others, to); }

        public void OnEvent(EventData e)
        {
            if (e.Code != Code) return;
            try
            {
                if (!(e.CustomData is PhotonHashtable said)) return; string Text(string key) => said.TryGetValue(key, out object o) ? o as string ?? "" : ""; int speaks = said.TryGetValue("v", out object v) && v is int n ? n : 0; string kind = Text("k");
                if (kind == "hello") { if (MultiplayerManager.IsRoomOwner) All(e.Sender); return; }
                if (MultiplayerManager.IsRoomOwner || e.Sender != (MultiplayerManager.RoomOwner?.ActorNumber ?? 0)) return;
                Told.Version++; if (speaks != Speaks) { Told.Other = true; return; } if (kind == "roll") { table.Tell(Text("w")); return; }
                if (kind == "all")
                {
                    Told.Chances.Text = Text("s"); var r = Text("r").Split('|'); Told.Forced = r[0][0] == '1'; Told.Extra = r[0][1] == '1'; Told.Islands = r[0][2] == '1'; Told.Two = r[0][3] == '1'; Told.Most = int.Parse(r[0].Substring(4)); Told.Owned.Clear(); Told.Owned.UnionWith(Text("o").Split(','));
                    Told.Has.Clear(); foreach (var one in r[1].Split(';')) { int at = one.IndexOf(':'); if (at > 0) Told.Has[int.Parse(one.Substring(0, at))] = new HashSet<string>(one.Substring(at + 1).Split(',')); } Told.Known = true; Told.Silent = Told.Other = false;
                }
                else if (kind == "some" && Told.Known) Told.Chances.Change(Text("s")); else return;
                Told.Locks.Text = Text("l");
            }
            catch (Exception x) { Plugin.Failed("What another player has sent cannot be read", x); }
        }

        public void OnPlayerEnteredRoom(Player p) => Has(p);
        public void OnPlayerLeftRoom(Player p) { }
        /// <summary>The game has been told before this: what has been rolled is on the screen.</summary>
        public void OnRoomPropertiesUpdate(PhotonHashtable changed) { if (changed.ContainsKey("C1")) Lobby.Shown(); }
        public void OnPlayerPropertiesUpdate(Player p, PhotonHashtable changed) { }
        public void OnMasterClientSwitched(Player now) => Lead();
    }
}
