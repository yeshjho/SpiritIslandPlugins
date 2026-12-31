using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SpiritIslandReplay
{
    /// <summary>
    /// Mono does not call a method of less than 20 bytes: it puts what the method does into the one that calls it. What a plugin changes is compiled at
    /// once. So when a caller has been changed before one of the short methods it calls, it keeps that as it was, and what is changed there is never seen
    /// from it. The plugin for the presence tracks starts before this one and changes GameViewController.Start; the game then never asked for a replay in
    /// SetupGame, found no game to begin, and went back to the main menu. A method that is changed once more is compiled again, and what has been changed
    /// by then is called. It does not matter who has changed it: some of the callers are this plugin's own.
    /// </summary>
    internal static class Hooks
    {
        private const int Short = 20;

        /// <summary>After everything this plugin changes: compiles the callers of its short methods again that had been changed already. What they are is given back.</summary>
        public static List<string> Renew(Harmony harmony, string id)
        {
            var changed = Harmony.GetAllPatchedMethods().Where(m => Harmony.GetPatchInfo(m)?.Owners.Count > 0).ToList();
            var ours = new HashSet<MethodBase>(changed.Where(m => IsShort(m) && Harmony.GetPatchInfo(m).Owners.Any(o => o.StartsWith(id, StringComparison.Ordinal))));
            var known = new Dictionary<MethodBase, bool>();
            var nothing = new HarmonyMethod(typeof(Hooks), nameof(Nothing));
            var renewed = new List<string>();
            foreach (var caller in changed.Where(m => Calls(m, ours, known)).ToList())
            {
                harmony.Patch(caller, postfix: nothing);
                harmony.Unpatch(caller, nothing.method);
                renewed.Add(caller.DeclaringType?.Name + "." + caller.Name);
            }
            return renewed;
        }

        private static void Nothing() { }

        private static bool IsShort(MethodBase m) => m.GetMethodBody()?.GetILAsByteArray().Length < Short;

        /// <summary>Whether one of these is called in a method, or in a short one that it calls.</summary>
        private static bool Calls(MethodBase m, HashSet<MethodBase> these, Dictionary<MethodBase, bool> known)
        {
            if (known.TryGetValue(m, out bool calls)) return calls;
            known[m] = false;                                                        // for one that calls itself
            if (m.GetMethodBody() == null) return false;
            try { calls = PatchProcessor.ReadMethodBody(m).Any(i => i.Value is MethodBase to && (these.Contains(to) || IsShort(to) && Calls(to, these, known))); }
            catch (Exception) { calls = true; }                                      // not to be read here: better once too often
            return known[m] = calls;
        }
    }
}
