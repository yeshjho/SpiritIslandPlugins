// What lies on the table: what is set, what is locked, what the lobby has, and how likely everything is with it. That is worked out again as soon as one of
// them changes. In a room all of it is that of the player who leads; the others look on (Room).
using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.View;
using UnityEngine;

namespace SpiritIslandRandomizer
{
    internal sealed class Table
    {
        private readonly Chances own = new Chances(); private readonly Locks locks = new Locks(); public readonly Room Room; private readonly System.Random random = new System.Random();
        private readonly List<Setup> before = new List<Setup>(); private string players = "", lobby, asked; private float look;

        public Chances Chances => Guest ? Room.Told.Chances : own;
        public Locks Locks => Guest ? Room.Told.Locks : locks;
        public Situation Situation { get; private set; }
        public Draw Draw { get; private set; }
        /// <summary>Counts up whenever something is not as it was.</summary>
        public int Version { get; private set; }
        /// <summary>Counts up with every roll, also when one is taken back, and in a room with those of the one who leads. Fresh: what has been drawn anew with the last one (Locks.All).</summary>
        public int Rolled { get; private set; }
        public string Fresh { get; private set; } = "";
        public void Tell(string fresh) { Fresh = fresh; Rolled++; look = 0; }

        /// <summary>Somebody else leads the room.</summary>
        public static bool Guest => MultiplayerManager.IsInRoom && !MultiplayerManager.IsRoomOwner;
        /// <summary>Settings can be changed. Mine: and the lobby.</summary>
        public bool Sets => !Guest;
        public bool Mine => Lobby.Mine;
        public bool Rolls => Mine && Draw != null && Draw.Works;
        public bool Undoes => Mine && before.Count > 0;

        public Table() { own.Text = Plugin.Settings.Value; Room = new Room(this); }
        public void Save() { string now = own.Text; if (Plugin.Settings.Value != now) Plugin.Settings.Value = now; }

        /// <summary>Every frame while somebody looks. now: also if the lobby has just been looked at.</summary>
        public void Tick(bool now = false)
        {
            if (!Lobby.Open) return; if (now || Time.unscaledTime >= look) { look = Time.unscaledTime + .2f; lobby = Lobby.Print() + Room.Told.Version; if (Sets) Forget(); }
            string asks = $"{Chances.Version} {Locks.Text} {lobby} {Guest}"; if (asks == asked && Draw != null) return; asked = asks; Situation = Lobby.Situation(Guest ? Room.Told : null); Draw = new Draw(Chances, Situation, Locks); Version++;
        }
        /// <summary>A spirit that has gone is not locked any more, and when other people play, nobody wants what was there before them.</summary>
        private void Forget()
        {
            var there = Lobby.Spirits; locks.One.RemoveWhere(x => !there.Contains(x)); string who = MultiplayerManager.IsInRoom ? string.Join(",", Lobby.Players.Select(p => p.ActorNumber)) : ""; if (who != players) { players = who; before.Clear(); }
        }

        public void Lock(char what) { if (Sets) locks[what] = !locks[what]; }
        public void Lock(string spirit) { if (Sets && !locks.One.Remove(spirit)) locks.One.Add(spirit); }

        /// <summary>only: one of Locks.All, to draw just that anew. False if nothing fits.</summary>
        public bool Roll(char? only = null)
        {
            if (!Mine) return false; Tick(true); var draw = Draw;
            // what is drawn alone need not fit what was asked for: the rest may be what does not
            if (only is char what) { draw = new Draw(own, Situation, locks.But(what)); if (!draw.Works) draw = new Draw(own, Situation, locks.But(what), true); }
            var next = draw.Works ? draw.Next(random) : null; if (next == null) return false; before.Add(Situation.Now); if (before.Count > 50) before.RemoveAt(0); Lobby.Show(next); Save(); Tick(true); Tell(string.Concat(Locks.All.Where(c => only is char o ? c == o : !locks[c] && (c == 'S' || !Situation.Wave)))); Room.Rolled(Fresh); return true;
        }
        /// <summary>Whether just that can be drawn.</summary>
        public bool Rolls1(char what) => Mine && !locks[what] && Situation != null && (what == 'S' || !Situation.Wave) && (what != 'S' || Situation.Now.Seats.Any(x => !locks.One.Contains(x.Spirit)) || Situation.Now.Seats.Count == 0);
        public void Undo() { Tick(true); if (!Undoes) return; var last = before[before.Count - 1]; before.RemoveAt(before.Count - 1); Lobby.Show(last); Tick(true); Tell(""); Room.Rolled(Fresh); }
    }
}
