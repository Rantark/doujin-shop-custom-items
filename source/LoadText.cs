using System.Collections;
using HarmonyLib;
using Hshop.Build;
using Hshop.Game;

namespace CustomItems
{
    /// Puts the cache building on the loading screen, under the bar, before the save is read.
    internal static class LoadText
    {
        public static void Patch(Harmony h)
        {
            var boot = AccessTools.Method(typeof(HsPlayerBoot), "BootUnderLoader", new[] { typeof(SaveData) });
            if (boot == null) { Plugin.Log.LogInfo("Loading message: no BootUnderLoader here"); return; }
            h.Patch(boot, null, new HarmonyMethod(typeof(LoadText), nameof(AfterBootUnderLoader)));
        }

        private static void AfterBootUnderLoader(ref IEnumerator __result)
        {
            if (__result == null) return;
            __result = Wrap(__result);
        }

        private static IEnumerator Wrap(IEnumerator inner)
        {
            if (Plugin.NeedsReady) yield return Plugin.ReadyUnderLoader();
            yield return inner;
        }
    }
}
