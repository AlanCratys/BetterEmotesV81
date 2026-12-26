using BepInEx.Bootstrap;
using BetterEmote.Utils;
using HarmonyLib;
using System;
using static BetterEmote.Compatibility.Patcher;

namespace BetterEmote.Compatibility
{
    [CompatPatch(dependency: "io.daxcess.lcvr")]
    [HarmonyPatch]
    internal class LCVRChecks
    {
        [HarmonyPatch(typeof(InitializeGame), "Start")]
        [HarmonyPostfix]
        private static void StartPostfix()
        {
            Plugin.Debug("LCVRChecks.StartPostfix()");
            try
            {
                Type lcvrPlugin = Chainloader.PluginInfos.TryGetValue("io.daxcess.lcvr", out var lcvrInfo) && lcvrInfo?.Instance != null
                    ? lcvrInfo.Instance.GetType().Assembly.GetType("LCVR.Plugin", throwOnError: false)
                    : null;
                lcvrPlugin ??= AccessTools.TypeByName("LCVR.Plugin");
                if (AccessTools.Property(lcvrPlugin, "Flags")?.GetValue(null) is Enum flags && Array.Exists(flags.ToString().Split(','), name => name.Trim() == "VR"))
                {
                    Plugin.Debug($"Found VR mode on LCVR, disabiling self emotes");
                    Settings.DisableModelOverride = true;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Unable to hook into LCVR to see if the player is VR {e.Message}");
            }
        }
    }
}
