using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.View;
using Newtonsoft.Json;

namespace SpiritIslandReplay.History
{
    /// <summary>
    /// The files of finished games, newest first. Reading one takes the rules engine up to a few hundred milliseconds, so what the list
    /// needs is written down once; it also stays readable when a later version of the game can no longer read the file.
    /// </summary>
    internal class RecordStore
    {
        public class Item
        {
            public string File;
            public long Size;
            public DateTime Date;
            public Record Record;                                            // null until it is read
            public bool Unreadable;
            public Record Old;                                               // as an earlier version of this plugin wrote it down, in case the file cannot be read any more
        }

        private const string FileName = "GameHistory.json";

        public static string Folder;                                         // of that file

        /// <summary>What the list shows. Games in which the test panel (F8) was used are taken out as soon as they are read.</summary>
        public readonly List<Item> Items = new List<Item>();

        private readonly List<Record> hidden = new List<Record>();

        private readonly Dictionary<string, Record> known = new Dictionary<string, Record>();
        private bool changed;

        private static string CachePath => Path.Combine(Folder, FileName);

        public void Load()
        {
            try
            {
                if (File.Exists(CachePath))
                    foreach (var record in JsonConvert.DeserializeObject<List<Record>>(File.ReadAllText(CachePath)) ?? new List<Record>())
                        if (record?.File != null && record.Format >= Record.Readable) known[record.File] = record;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"{FileName} is not readable and will be written again: {e.Message}"); known.Clear(); }

            foreach (var file in new DirectoryInfo(GameSerializer.PersistentDataPath).GetFiles(Record.Prefix + "*.dat"))
            {
                if (!Record.TryDate(file.Name, out var date)) continue;
                var item = new Item { File = file.Name, Size = file.Length, Date = date };
                if (known.TryGetValue(file.Name, out var record) && record.Size == file.Length) { if (record.Format == Record.CurrentFormat) item.Record = record; else item.Old = record; }
                // another version of this plugin may get further
                if (item.Record != null && item.Record.By != Plugin.Version) { item.Record.Reached = null; item.Record.By = null; }
                if (item.Record != null && item.Record.Cheated) { hidden.Add(item.Record); continue; }
                Items.Add(item);
            }
            Items.Sort((a, b) => b.Date.CompareTo(a.Date));
        }

        /// <summary>false: the game does not belong in the list, and is no longer in Items.</summary>
        public bool Read(Item item)
        {
            byte[] bytes = null;
            try
            {
                bytes = File.ReadAllBytes(Path.Combine(GameSerializer.PersistentDataPath, item.File));
                if (GameSerializer.LoadDataFromFile(item.File, allowCloudSave: false) is Game game)
                {
                    item.Record = Record.FromGame(game, item.File, item.Size, item.Date);
                    item.Record.Version = Record.VersionOf(bytes);
                    item.Record.Cheated = UsedTestPanel(game, bytes);
                    changed = true;
                    if (!item.Record.Cheated) return true;
                    hidden.Add(item.Record);
                    Items.Remove(item);
                    return false;
                }
            }
            catch (Exception e) { Plugin.Failed("Reading " + item.File, e); }
            item.Record = item.Old;
            item.Unreadable = item.Record == null;
            if (item.Record != null && bytes != null) { item.Record.Version = Record.VersionOf(bytes); item.Record.Format = Record.CurrentFormat; changed = true; }
            return true;
        }

        /// <summary>What the replay has found out about a game stays with it, for the list.</summary>
        public static void Keep(Record about, int? reached)
        {
            if (about.Reached == reached) return;
            about.Reached = reached; about.By = reached == null ? null : Plugin.Version;
            if (about.File == null) return;                                  // it has just ended, and the list has not read it yet
            var store = new RecordStore();
            store.Load();
            foreach (var record in store.Items.Select(i => i.Record).Where(r => r != null && r.File == about.File)) { record.Reached = about.Reached; record.By = about.By; store.changed = true; }
            store.Save();
        }

        /// <summary>
        /// The test panel sets the number to 0, which keeps a game out of the statistics. In a file from before the game had achievements
        /// it is 0 as well, but there the file does not have the field.
        /// </summary>
        private static bool UsedTestPanel(Game game, byte[] file) => game.SavedAchievementSupportVersion < 1 &&
            Encoding.ASCII.GetString(file).IndexOf(nameof(Game.SavedAchievementSupportVersion), StringComparison.Ordinal) >= 0;

        public void Save()
        {
            if (!changed) return;
            changed = false;
            try
            {
                Directory.CreateDirectory(Folder);
                var temporary = CachePath + ".tmp";
                File.WriteAllText(temporary, JsonConvert.SerializeObject(Items.Select(i => i.Record ?? i.Old).Where(r => r != null).Concat(hidden)));
                if (File.Exists(CachePath)) File.Delete(CachePath);
                File.Move(temporary, CachePath);
            }
            catch (Exception e) { Plugin.Failed("Writing " + FileName, e); }
        }
    }
}
