using System;
using System.Collections.Generic;
using System.Linq;
using Handelabra.SpiritIsland.Engine.Model;
using Handelabra.SpiritIsland.Engine.Model.Definitions;
using Handelabra.SpiritIsland.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpiritIslandReplay.History
{
    /// <summary>
    /// The row of dropdowns above the list. Each leaves only the games that have one thing: won or lost, a spirit, an adversary and so on. It offers
    /// what is in the games that the others leave, so there is always something to show. They are copies of the one for the spirit of a quick game.
    /// </summary>
    internal class Filters : MonoBehaviour
    {
        private const float High = 40f, Gap = 8f, ResetWidth = 70f, Narrow = 112f;

        /// <summary>One thing a game can have. Key: "" is none of it.</summary>
        private struct Option { public string Key, Text, Order; public Sprite Picture; }

        private class Filter
        {
            public string All;                                               // what it says while it leaves every game
            public Func<Record, IEnumerable<string>> Of;                     // the keys of a game
            public Func<string, Option> Show;
            public TMP_Dropdown Box;
            public List<string> Keys = new List<string>();                   // of the lines of the dropdown, after the first
            public float Wide = 150f;                                        // the list of them, at least
            public bool Pictures;                                            // at the right end of its lines
        }

        private const int Adversary = 2, Level = 3;
        // what is chosen, null for everything. It stays for coming back from a result screen
        private static readonly string[] chosen = new string[8];

        private readonly Dictionary<string, Option> options = new Dictionary<string, Option>();
        private Filter[] filters;
        private RectTransform place;
        private Button reset;
        private Pictures pictures;
        private Func<IEnumerable<Record>> games;
        private bool stale;
        private float looked;

        /// <summary>Something else was chosen.</summary>
        public Action Changed;

        public static void Forget() => Array.Clear(chosen, 0, chosen.Length);

        /// <summary>Whether they leave out any game.</summary>
        public static bool On => chosen.Any(c => c != null);

        public bool Leave(RecordStore.Item item) => !On || item.Record != null && Fits(item.Record, -1);

        private bool Fits(Record game, int but)
        {
            for (int i = 0; i < filters.Length; i++)
                if (i != but && chosen[i] != null && !filters[i].Of(game).Contains(chosen[i])) return false;
            return true;
        }

        // ---- what there is to choose

        private void Name()
        {
            string[] Is(string key) => new[] { key };
            Option Plain(string key, string text) => new Option { Key = key, Text = text, Order = key };
            Option Number(string key, string korean, string english) => new Option { Key = key, Text = string.Format(Words.Of(korean, english), key), Order = key.PadLeft(4, '0') };
            filters = new[]
            {
                new Filter
                {
                    All = Words.Of("승패 전체", "Any result"),
                    Of = r => Is(r.Won ? "1" : "2"),
                    Show = k => Plain(k, k == "1" ? Words.Of("승리", "Victory") : Words.Of("패배", "Defeat")),
                },
                new Filter
                {
                    All = Words.Of("정령 전체", "Any spirit"),
                    Of = r => r.Spirits.SelectMany(s => s.Aspect == null ? Is(s.Id) : new[] { s.Id, s.Id + "/" + s.Aspect }),
                    Show = Spirit, Wide = 345f, Pictures = true,
                },
                // the level is that of the adversary that is chosen, and an adversary the one with the level that is chosen: there may be two
                new Filter
                {
                    All = Words.Of("적대국 전체", "Any adversary"),
                    Of = r => r.Adversaries.Count == 0 ? Is("") : r.Adversaries.Where(a => chosen[Level] == null || LevelOf(a) == chosen[Level]).Select(a => a.Id),
                    Show = Nation, Wide = 240f, Pictures = true,
                },
                new Filter
                {
                    All = Words.Of("레벨 전체", "Any level"),
                    Of = r => r.Adversaries.Where(a => chosen[Adversary] == null || a.Id == chosen[Adversary]).Select(LevelOf),
                    Show = k => Number(k, "레벨 {0}", "Level {0}"),
                },
                new Filter { All = Words.Of("시나리오 전체", "Any scenario"), Of = r => Is(r.Scenario ?? ""), Show = Scenario, Wide = 290f, Pictures = true },
                new Filter { All = Words.Of("난이도 전체", "Any difficulty"), Of = r => Is(r.Difficulty.ToString()), Show = k => Number(k, "난이도 {0}", "Difficulty {0}") },
                new Filter { All = Words.Of("정령 수 전체", "Any spirit count"), Of = r => Is(r.Spirits.Count.ToString()), Show = k => Number(k, "정령 {0}명", k == "1" ? "{0} spirit" : "{0} spirits") },
                new Filter
                {
                    All = Words.Of("싱글/멀티", "Any mode"),
                    Of = r => Is(r.Multiplayer ? "2" : "1"),
                    Show = k => Plain(k, k == "1" ? Words.Of("싱글플레이", "Single player") : Words.Of("멀티플레이", "Multiplayer")),
                },
            };
        }

        /// <summary>The game writes down no number for an adversary at its base level, which is level 0.</summary>
        private static string LevelOf(NationEntry adversary) => (adversary.Level ?? 0).ToString();

        // The names are the game's, in the order of the language they are read in. One that a later version of the game does not know any more stays as it is in the file.
        private Option Spirit(string key)
        {
            int cut = key.IndexOf('/'); string id = cut < 0 ? key : key.Substring(0, cut), aspect = cut < 0 ? null : key.Substring(cut + 1);
            var spirit = DefinitionCache.FindDefinitionByIdentifier<SpiritDefinition>(id);
            string name = Words.Shown(spirit?.Title ?? id), order = name;
            if (aspect != null)
            {
                string of = Words.Shown(spirit?.AspectDefinitions?.FirstOrDefault(a => a.Identifier == aspect || a.Identifier == id + "_" + aspect)?.Title ?? aspect);
                name += " (" + of + ")"; order += "\u0001" + of;
            }
            return new Option { Key = key, Text = name, Order = order, Picture = pictures.Flower(id) };
        }

        private Option Nation(string key)
        {
            if (key == "") return new Option { Key = key, Text = Words.Of("적대국 없음", "No adversary"), Order = "" };
            var nation = DefinitionCache.FindDefinitionByIdentifier<AdversaryDefinition>(key);
            string name = Words.Shown(nation?.ShortTitle ?? nation?.Title ?? key);
            return new Option { Key = key, Text = name, Order = name, Picture = pictures.Get(key) };
        }

        private Option Scenario(string key)
        {
            if (key == "") return new Option { Key = key, Text = Words.Of("시나리오 없음", "No scenario"), Order = "" };
            string name = Words.Shown(DefinitionCache.FindDefinitionByIdentifier<ScenarioDefinition>(key)?.Title ?? key);
            return new Option { Key = key, Text = name, Order = name, Picture = pictures.Get(key) };
        }

        private Option Known(int filter, string key)
        {
            string name = filter + " " + key;
            if (!options.TryGetValue(name, out var option)) options[name] = option = filters[filter].Show(key);
            return option;
        }

        /// <summary>The lines of all dropdowns, for what is chosen now.</summary>
        public void Fill()
        {
            var all = games().ToList();
            for (int i = 0; i < filters.Length; i++)
            {
                var filter = filters[i]; var keys = new HashSet<string>();
                foreach (var game in all) if (Fits(game, i)) keys.UnionWith(filter.Of(game));
                if (chosen[i] != null) keys.Add(chosen[i]);
                var lines = keys.Select(k => Known(i, k)).OrderBy(o => o.Order, StringComparer.Ordinal).ToList();
                filter.Keys = lines.Select(o => o.Key).ToList();
                filter.Box.options = lines.Select(o => new TMP_Dropdown.OptionData(o.Text, o.Picture)).Prepend(new TMP_Dropdown.OptionData(filter.All)).ToList();
                filter.Box.SetValueWithoutNotify(filter.Keys.IndexOf(chosen[i]) + 1);
                filter.Box.interactable = lines.Count > 1 || chosen[i] != null;
                filter.Box.image.color = chosen[i] != null ? new Color(1f, 0.82f, 0.45f) : Color.white;
            }
            Ui.Enable(reset, On);
            stale = false; looked = Time.unscaledTime;
        }

        /// <summary>More games have been read. The lines wait while somebody looks at them.</summary>
        public void Stale() => stale = true;

        private void Update()
        {
            if (stale && Time.unscaledTime > looked + 0.5f && !filters.Any(f => f.Box.IsExpanded)) Fill();
        }

        private void Choose(int filter, int line)
        {
            chosen[filter] = line == 0 ? null : filters[filter].Keys[line - 1];
            Fill();
            Changed?.Invoke();
        }

        // ---- the row

        public static Filters Create(RectTransform place, TMP_Dropdown original, Pictures pictures, Func<IEnumerable<Record>> games)
        {
            var row = place.gameObject.AddComponent<Filters>();
            row.place = place; row.pictures = pictures; row.games = games;
            row.Name();
            for (int i = 0; i < row.filters.Length; i++)
            {
                int filter = i;
                var box = row.filters[i].Box = Instantiate(original, place);
                box.name = "Filter " + i;
                box.gameObject.SetActive(true);
                box.onValueChanged = new TMP_Dropdown.DropdownEvent();
                box.onValueChanged.AddListener(line => row.Choose(filter, line));
                box.navigation = new Navigation { mode = Navigation.Mode.None };
                // the pictures are in the list only: names are long
                if (box.captionImage != null) box.captionImage.gameObject.SetActive(false);
                box.captionImage = null;
                var label = box.captionText;
                Cell.Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(11f, 2f); label.rectTransform.offsetMax = new Vector2(-33f, -2f);
                label.enableWordWrapping = true; label.enableAutoSizing = true; label.fontSizeMin = 8f; label.fontSizeMax = 15f; label.lineSpacing = -20f;
                label.overflowMode = TextOverflowModes.Ellipsis; label.alignment = TextAlignmentOptions.MidlineLeft;
                var line = box.itemText;
                line.rectTransform.offsetMax = new Vector2(row.filters[i].Pictures ? -44f : -6f, line.rectTransform.offsetMax.y);
                line.enableWordWrapping = false; line.fontSizeMax = line.fontSize; line.fontSizeMin = 8f; line.enableAutoSizing = true;
                // from the left edge of the box; where it would leave the window it goes to the left from the right edge
                var list = box.template;
                list.anchorMin = list.anchorMax = Vector2.zero; list.pivot = new Vector2(0f, 1f); list.anchoredPosition = new Vector2(0f, 2f);
            }
            row.reset = Ui.Button(Cell.Child("Reset", place), Words.Of("초기화", "Reset"), 15f, row.Reset);
            row.Fill();
            return row;
        }

        private void Reset()
        {
            Forget();
            Fill();
            Changed?.Invoke();
        }

        /// <summary>One row, or two where they would be too narrow in one. Gives its height.</summary>
        public float Arrange(float width)
        {
            int count = filters.Length, columns = count;
            float Wide() => (width - ResetWidth - columns * Gap) / columns;
            if (Wide() < Narrow) columns = (count + 1) / 2;
            float wide = Wide();
            for (int i = 0; i < count; i++)
            {
                Put((RectTransform)filters[i].Box.transform, i % columns * (wide + Gap), i / columns * (High + Gap), wide);
                filters[i].Box.template.sizeDelta = new Vector2(Mathf.Max(wide, filters[i].Wide), 480f);
            }
            Put((RectTransform)reset.transform, width - ResetWidth, 0f, ResetWidth);
            float high = ((count + columns - 1) / columns) * (High + Gap) - Gap;
            place.sizeDelta = new Vector2(width, high);
            return high;
        }

        private static void Put(RectTransform what, float left, float top, float width)
        {
            what.anchorMin = what.anchorMax = what.pivot = new Vector2(0f, 1f);
            what.sizeDelta = new Vector2(width, High); what.anchoredPosition = new Vector2(left, -top);
        }
    }
}
