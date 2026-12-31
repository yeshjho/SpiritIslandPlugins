using System;
using System.Collections.Generic;
using System.Linq;

namespace SpiritIslandReplay.History
{
    internal enum Limit { None, Some, All }

    /// <summary>What stands in the way of watching a game again, for the sign on it in the list and on the result screen.</summary>
    internal static class Limits
    {
        private const string Finder = "FinderOfPathsUnseen";

        /// <summary>Which lands this spirit has joined is not in the record of a game. The first line of a replay says it, too.</summary>
        public static string Unknown(IEnumerable<string> spirits) => !spirits.Contains(Finder) ? null :
            Words.Of("'보이지 않는 길을 찾는 자'가 '길을 열다'로 어느 대지를 이었는지는 게임 기록에 남지 않습니다. 이어진 대지가 실제와 다르게 보일 수 있습니다.",
                "The game does not record which lands Finder of Paths Unseen joined with 'Open the Ways'. The joined lands may not be the real ones.");

        /// <summary>All: it cannot be watched. Some: it can, but not everything in it is as it was. why: the reason.</summary>
        public static Limit Of(Record game, out string why)
        {
            if ((why = Never(game)) != null) return Limit.All;
            var some = new[] { game.Reached > 0 ? Words.Of($"기록을 {game.Reached}턴까지만 되짚었습니다. 거기까지만 재생할 수 있습니다.", $"The game could only be reconstructed up to turn {game.Reached}. The replay ends there.") : null, Unknown(game.Spirits.Select(s => s.Id)) };
            why = string.Join("\n", some.Where(s => s != null));
            return why == "" ? Limit.None : Limit.Some;
        }

        /// <summary>Whether nothing stands in the way of a replay but that the game could not be reconstructed.</summary>
        public static bool Failed(Record game) => game.Reached == 0 && !game.Wave && !game.Tutorial && Old(game.Version) == null;

        private static string Never(Record game)
        {
            if (game.Tutorial) return Words.Of("튜토리얼은 리플레이를 지원하지 않습니다.", "Replays of the tutorial are not supported.");
            string old = Old(game.Version); if (old != null) return old;
            if (game.Wave) return Words.Of("앞 게임에서 이어진 웨이브라 재생할 수 없습니다.", "This is a later wave that goes on from another game, so it cannot be replayed.");
            return game.Reached == 0 ? Words.Of("기록에서 게임을 되짚지 못해서 재생할 수 없습니다.", "The game could not be reconstructed from its record, so it cannot be replayed.") : null;
        }

        /// <summary>Null when a game that was played on this version can be replayed.</summary>
        public static string Old(string version)
        {
            switch (Versions.Lacks(version))
            {
                case Versions.Lack.None: return null;
                case Versions.Lack.TooOld: return Words.Of($"너무 오래된 버전에서 한 게임이라 재생할 수 없습니다.\n{Versions.Since:yyyy년 M월} 이후의 버전에서 한 게임만 재생할 수 있습니다.",
                    $"This game was played on a version that is too old, so it cannot be replayed.\nOnly games played on versions since {Versions.Since.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} can be.");
                case Versions.Lack.TooNew: return Words.Of("지금 설치된 버전보다 새로운 버전에서 한 게임이라 재생할 수 없습니다.\n게임을 업데이트해 주세요.", "This game was played on a newer version than the installed one, so it cannot be replayed.\nPlease update the game.");
                case Versions.Lack.OldGame: return Words.Of("설치된 게임이 옛 버전이라, 다른 버전에서 한 게임은 재생할 수 없습니다.\n게임을 업데이트해 주세요.", "The installed game is not up to date, so games played on other versions cannot be replayed.\nPlease update the game.");
                case Versions.Lack.OldPlugin: return Words.Of("게임이 업데이트된 뒤로 이 플러그인이 아직 업데이트되지 않아서, 옛 버전에서 한 게임은 재생할 수 없습니다.\n플러그인을 업데이트해 주세요.", "The game has been updated since this plugin was, so games played on older versions cannot be replayed.\nPlease update the plugin.");
                case Versions.Lack.OtherDlls: return Words.Of("설치된 게임 파일이 원본과 달라서, 옛 버전에서 한 게임은 재생할 수 없습니다.\nSteam에서 게임 파일 무결성을 확인해 주세요.", "The installed game files are not the original ones, so games played on older versions cannot be replayed.\nPlease verify the game files in Steam.");
                default: return Words.Of($"이 게임을 한 버전{(string.IsNullOrEmpty(version) ? "" : $"({version})")}의 규칙이 플러그인에 없어서 재생할 수 없습니다.", $"The plugin does not have the rules of the version this game was played on{(string.IsNullOrEmpty(version) ? "" : $" ({version})")}, so it cannot be replayed.");
            }
        }
    }
}
