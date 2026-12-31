using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using ICSharpCode.SharpZipLib.BZip2;
using SpiritIslandReplay.History;
using SpiritIslandReport;
using UnityEngine;
using Entry = SpiritIslandReplay.History.Record;

namespace SpiritIslandReplay
{
    /// <summary>
    /// Reports about replays. The window is the one of ../../report, which the Korean patch has too: where that is installed, the two share one. From
    /// here it gets what belongs to a replay: which game it is, where the replay is in it, and the record itself. Besides the key and the button in
    /// the game's menu, which belong to the window, the beetle on the panel opens it, and the message that a game cannot be replayed.
    /// </summary>
    internal static class Reports
    {
        /// <summary>Only a DLL that was built with the key can send a report (Sender).</summary>
        public static bool On { get; private set; }

        private static Func<byte[]> record; private static Entry about;             // the game of the last result screen: every replay begins there

        public static string Patch(Harmony harmony, string version, ConfigFile config)
        {
            Reporter.Start(new Subject
            {
                Name = "리플레이", English = "Replay", Order = 1, Version = version, Log = Plugin.Log, Config = config, Key = KeyCode.F9, Say = Words.Of, Now = () => Guard.Active || Dialog.There,
                Hint = ("실제 게임과 다르게 재생된 곳이나 오류, 바라는 점을 자유롭게 적어 주세요.", "Please write down what went wrong, or what you would like to have."),
                Example = ("예) 몇 턴 어느 페이즈에서 무엇이 실제 게임과 달랐는지, 무엇을 눌렀을 때 문제가 생겼는지", "For example: in which turn and phase something was not as in the real game, or what you pressed when it went wrong"),
                Along = ("리플레이 파일 포함하기", "Include the replay file"), File = File, Facts = Facts, Players = Players,
            }, harmony);
            On = true;
            return "Problems with replays can be reported.";
        }

        /// <summary>From now on reports are about this game. bytes: its record. They are asked for when a report is sent, in another thread.</summary>
        public static void About(Entry game, Func<byte[]> bytes) { about = game; record = bytes; }

        public static void Open() => Reporter.Open(false);

        // ---- what goes along

        private static IEnumerable<KeyValuePair<string, string>> Facts()
        {
            if (about == null) yield break;
            yield return new KeyValuePair<string, string>("기록", $"{about.File ?? "막 끝난 판"}, {about.Version} 버전" + (about.Version == Versions.Current ? "" : $" (지금 게임은 {Versions.Current})"));
            yield return new KeyValuePair<string, string>("리플레이", Playback.Told ?? EndScreen.Told ?? "열지 않음");
        }

        /// <summary>Those of the game, and those the list shows now.</summary>
        private static IEnumerable<string> Players() => UnityEngine.Object.FindObjectsOfType<Cell>().Select(c => c.Shown).Concat(new[] { about }).Where(r => r != null).SelectMany(r => r.Spirits).Select(s => s.Player);

        private static KeyValuePair<string, Func<byte[]>>? File()
        {
            if (record == null) return null;
            var bytes = record;
            return new KeyValuePair<string, Func<byte[]>>((about.File ?? "EndGame.dat") + ".bz2", () => Packed(bytes()));
        }

        /// <summary>
        /// The record as it is sent. In it the game has noted who played, with their names and their numbers on Steam. A replay has no need of that, so it is
        /// taken out, and everything else stays where it was.
        /// </summary>
        private static byte[] Packed(byte[] bytes)
        {
            string who = Driver.Unpack(bytes).ViewData;
            if (!string.IsNullOrEmpty(who))
            {
                var there = Encoding.UTF8.GetBytes(who); int at = -1, found = 0;
                while ((at = Array.IndexOf(bytes, there[0], at + 1)) >= 0 && at + there.Length <= bytes.Length)
                {
                    int same = 1; while (same < there.Length && bytes[at + same] == there[same]) same++;
                    if (same < there.Length) continue;
                    for (int i = 0; i < there.Length; i++) bytes[at + i] = (byte)(i == 0 ? '{' : i == 1 ? '}' : ' ');
                    found++;
                }
                if (found == 0) throw new InvalidDataException("the players are not where they were");
            }
            using (var packed = new MemoryStream())
            {
                using (var z = new BZip2OutputStream(packed)) z.Write(bytes, 0, bytes.Length);
                return packed.ToArray();
            }
        }
    }
}
