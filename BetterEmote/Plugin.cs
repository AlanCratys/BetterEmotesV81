using BepInEx;
using System.IO;
using System.Reflection;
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
        private static readonly string AssetPath = "Assets/MoreEmotes";
        public static new ManualLogSource Logger;

        private Harmony harmony;
        private void Awake()
        {
            Logger = base.Logger;
            Logger.LogInfo($"{PluginInfo.PLUGIN_GUID} loading...");

            if (!loadAssetBundles()) { enabled = false; return; }

            Settings.LoadFromConfig(Config);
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

        private void Update() => EmoteSession.Tick();
        private void OnDestroy()
        {
            EmoteKeybindPatch.Unbind();
            EmoteSession.Detach();
            harmony?.UnpatchSelf();
        }

        private bool loadAssetBundles()
        {
            string basePath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "BetterEmotes");
            string animatorBundlePath = Path.Combine(basePath, "animatorbundle");
            string animationsBundlePath = Path.Combine(basePath, "animationsbundle");
            if (!File.Exists(animatorBundlePath) || !File.Exists(animationsBundlePath))
            {
                Logger.LogWarning($"BetterEmotes V81 disabled. Copy animatorbundle and animationsbundle from BetterEmotes 1.5.8 into {basePath} and restart. See README for setup.");
                return false;
            }
            try
            {
                loadAnimatorControllers(AssetBundle.LoadFromFile(animatorBundlePath));
                loadAnimationObjects(AssetBundle.LoadFromFile(animationsBundlePath));
                if (EmoteKeybindPatch.WheelPrefab == null) throw new InvalidDataException("Missing emote wheel");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not load BetterEmotes 1.5.8 bundles from {basePath}. {ex.Message}");
                return false;
            }
        }

        private void loadAnimatorControllers(AssetBundle bundle)
        {
            EmotePatch.local = bundle.LoadAsset<RuntimeAnimatorController>(Path.Combine(AssetPath, "NEWmetarig.controller"));
            EmotePatch.others = bundle.LoadAsset<RuntimeAnimatorController>(Path.Combine(AssetPath, "NEWmetarigOtherPlayers.controller"));
            if (EmotePatch.local == null || EmotePatch.others == null) throw new InvalidDataException("Missing emote controllers");
        }

        private void loadAnimationObjects(AssetBundle bundle)
        {
            CustomAudioAnimationEvent.claps[0] = bundle.LoadAsset<AudioClip>(Path.Combine(AssetPath, "SingleClapEmote1.wav"));
            CustomAudioAnimationEvent.claps[1] = bundle.LoadAsset<AudioClip>(Path.Combine(AssetPath, "SingleClapEmote2.wav"));
            LocalPlayer.LegsPrefab = bundle.LoadAsset<GameObject>(Path.Combine(AssetPath, "Resources/plegs.prefab"));
            LocalPlayer.SignPrefab = bundle.LoadAsset<GameObject>(Path.Combine(AssetPath, "Resources/Sign.prefab"));
            LocalPlayer.SignUIPrefab = bundle.LoadAsset<GameObject>(Path.Combine(AssetPath, "Resources/SignTextUI.prefab"));
            EmoteKeybindPatch.WheelPrefab = bundle.LoadAsset<GameObject>(Path.Combine(AssetPath, "Resources/MoreEmotesMenu.prefab"));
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