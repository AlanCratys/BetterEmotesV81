using BetterEmote.Assets;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using BepInEx.Logging;
using System;
using BetterEmote.Patches;
using BetterEmote.AssetScripts;
using BetterEmote.Utils;
using System.Collections.Generic;
using BetterEmote.Compatibility;
using BetterEmote.Netcode;

namespace BetterEmote
{
    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    [BepInDependency("Stoneman.LethalProgression", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.malco.lethalcompany.moreshipupgrades", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("io.daxcess.lcvr", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {

        public static new ManualLogSource Logger;

        private Harmony harmony;
        private void Awake()
        {
            Logger = base.Logger;
            Logger.LogInfo($"{PluginInfo.PLUGIN_GUID} loading...");

            Settings.LoadFromConfig(Config);
            if (!AssetProvider.Initialize()) { enabled = false; return; }
            Settings.Keybinds = new Keybinds();

            // Patches
            harmony = new Harmony(PluginInfo.PLUGIN_GUID);
            Patcher.patchCompat(harmony);
            harmony.PatchAll(typeof(EmotePatch));
            harmony.PatchAll(typeof(SignChatPatch));
            if (Settings.Debug) Settings.DebugAllSettings();
            harmony.PatchAll(typeof(EmoteKeybindPatch));

            Logger.LogInfo($"{PluginInfo.PLUGIN_GUID} loaded");
        }

        private void Update()
        {
            EmoteSession.Tick();
            LegacyBridge.Tick();
        }
        private void OnDestroy()
        {
            LegacyBridge.Detach();
            EmoteKeybindPatch.Unbind();
            EmoteSession.Detach();
            harmony?.UnpatchSelf();
            AssetProvider.Release();
        }

        public static Dictionary<string, long> lastLog = new Dictionary<string, long>();

        public static void Debug(string message)
        {
            if (Settings.Debug)
            {
                Logger.LogDebug($"[DEBUG] {message}");
            }
        }
        public static void Trace(string message)
        {
            if (Settings.Trace)
            {
                long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                if (lastLog.ContainsKey(message))
                {
                    long lastTime = lastLog[message];
                    if (currentTime - lastTime > Settings.LogDelay * 1000)
                    {
                        Logger.LogDebug($"[TRACE] {message}");
                        lastLog[message] = currentTime;
                    }
                } else
                {
                    Logger.LogDebug($"[TRACE] {message}");
                    lastLog.Add(message, currentTime);
                }
            }
        }
    }
}
