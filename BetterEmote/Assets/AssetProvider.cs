using System;
using System.IO;
using BetterEmote.AssetScripts;
using BetterEmote.Patches;
using BetterEmote.Utils;
using UnityEngine;

namespace BetterEmote.Assets
{
    internal static class AssetProvider
    {
        internal static bool External { get; private set; }
        private static AssetBundle controllers, objects;
        private const string Root = "Assets/MoreEmotes/";

        internal static bool Initialize()
        {
            External = Motion.UseExternal(Settings.AssetSource, TryExternal);
            if (!External && Settings.AssetSource == AssetSourceMode.ExternalOnly)
            {
                Plugin.Logger.LogError("ExternalOnly requires both valid BetterEmotes 1.5.8 bundles beside the plugin in BetterEmotes/. Plugin disabled.");
                return false;
            }
            Plugin.Logger.LogInfo(External ? "[Assets] External (BetterEmotes 1.5.8)" : "[Assets] BuiltIn (MIT procedural)");
            return true;
        }

        private static T Require<T>(AssetBundle bundle, string file) where T : UnityEngine.Object
        {
            var item = bundle ? bundle.LoadAsset<T>(Root + file) : null;
            if (!item) throw new InvalidDataException(file);
            return item;
        }

        private static bool TryExternal()
        {
            string path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "BetterEmotes");
            string a = Path.Combine(path, "animatorbundle"), b = Path.Combine(path, "animationsbundle");
            if (!File.Exists(a) || !File.Exists(b)) return false;
            try
            {
                objects = AssetBundle.LoadFromFile(b);
                var clap = Require<AudioClip>(objects, "SingleClapEmote1.wav");
                var alt = Require<AudioClip>(objects, "SingleClapEmote2.wav");
                var legs = Require<GameObject>(objects, "Resources/plegs.prefab");
                var sign = Require<GameObject>(objects, "Resources/Sign.prefab");
                var input = Require<GameObject>(objects, "Resources/SignTextUI.prefab");
                var wheel = Require<GameObject>(objects, "Resources/MoreEmotesMenu.prefab");
                if (!input.transform.Find("InputField") || !wheel.transform.Find("FunctionalContent") ||
                    !sign.transform.Find("Text") || !legs.transform.Find("Mesh"))
                    throw new InvalidDataException("Unexpected prefab layout");
                controllers = AssetBundle.LoadFromFile(a);
                var localRaw = Require<RuntimeAnimatorController>(controllers, "NEWmetarig.controller");
                var otherRaw = Require<RuntimeAnimatorController>(controllers, "NEWmetarigOtherPlayers.controller");
                EmotePatch.local = new AnimatorOverrideController(localRaw);
                EmotePatch.others = new AnimatorOverrideController(otherRaw);
                Plugin.Debug($"[Assets] External clips local={EmotePatch.local.animationClips.Length} others={EmotePatch.others.animationClips.Length}");
                CustomAudioAnimationEvent.claps = new[] { clap, alt };
                LocalPlayer.LegsPrefab = legs;
                LocalPlayer.SignPrefab = sign;
                LocalPlayer.SignUIPrefab = input;
                EmoteKeybindPatch.WheelPrefab = wheel;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("External assets unavailable: " + e.Message);
                Release();
                return false;
            }
        }

        internal static void PrepareClaps()
        {
            if (External || CustomAudioAnimationEvent.claps[0]) return;
            for (int i = 0; i < 2; i++)
            {
                float[] pcm = Motion.Clap(i);
                var clip = AudioClip.Create("Palm " + i, pcm.Length, 1, 44100, false);
                clip.SetData(pcm, 0);
                CustomAudioAnimationEvent.claps[i] = clip;
            }
        }

        internal static void Release()
        {
            SignFont.Release();
            if (EmotePatch.local is AnimatorOverrideController localCtrl) UnityEngine.Object.Destroy(localCtrl);
            if (EmotePatch.others is AnimatorOverrideController otherCtrl) UnityEngine.Object.Destroy(otherCtrl);
            EmotePatch.local = EmotePatch.others = null;
            if (controllers) controllers.Unload(true);
            if (objects) objects.Unload(true);
            if (!External)
                foreach (var clip in CustomAudioAnimationEvent.claps)
                    if (clip) UnityEngine.Object.Destroy(clip);
            controllers = objects = null;
        }
    }
}
