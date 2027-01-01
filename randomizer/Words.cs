using System;
using HarmonyLib;

namespace SpiritIslandRandomizer
{
    /// <summary>
    /// The language of what the plugin writes itself: Korean when the Korean patch is there, which brings the letters for it and turns the
    /// game's own texts into Korean, else the game's English.
    /// </summary>
    internal static class Words
    {
        private static bool looked;
        private static Func<string, string> translate;                       // of the Korean patch; null without it

        public static string Of(string korean, string english) => Korean ? korean : english;

        /// <summary>First asked for by a screen: then every plugin has been started, in whatever order.</summary>
        public static bool Korean { get { Look(); return translate != null; } }

        /// <summary>
        /// A name of the game's as it is on the screen, to put it in order or to write something behind it. Alone in a label it needs no
        /// care: the patch translates what is put there.
        /// </summary>
        public static string Shown(string name)
        {
            if (!Korean || string.IsNullOrEmpty(name)) return name;
            try { return translate(name) ?? name; }
            catch (Exception e) { Plugin.Failed("The Korean for " + name, e); return name; }
        }

        private static void Look()
        {
            if (looked) return;
            looked = true;
            try
            {
                // it has no translator either when its file with the translation is missing: then the game stays in English
                var patch = AccessTools.TypeByName("SpiritIslandKo.KoPlugin");
                var translator = patch == null ? null : AccessTools.Field(patch, "T")?.GetValue(null);
                if (translator == null) return;
                var shown = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), translator, "TranslateShown");
                // a text without a translation goes into a list of the patch, which is for what is on the screen only
                var miss = AccessTools.Field(translator.GetType(), "OnMiss");
                translate = name =>
                {
                    var had = miss?.GetValue(translator); miss?.SetValue(translator, null);
                    try { return shown(name); } finally { miss?.SetValue(translator, had); }
                };
            }
            catch (Exception e) { Plugin.Failed("The Korean patch is there, but its translation is not where it was", e); }
        }
    }
}
