using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace BetterEmote.Assets
{
    // Use installed fonts only on the sign itself. Never change the global TMP fallback chain.
    internal static class SignFont
    {
        static TMP_FontAsset dynamicFont;
        static Font source;
        static bool tried;

        internal static TMP_FontAsset For(TMP_FontAsset original, string message)
        {
            if (!original || string.IsNullOrEmpty(message)) return original;
            foreach (char ch in message)
            {
                if (ch < 128 || char.IsSurrogate(ch) || original.HasCharacter(ch, true, false)) continue;
                if (!tried) Load();
                if (dynamicFont && dynamicFont.HasCharacter(ch, false, true)) return dynamicFont;
            }
            return original;
        }

        internal static Font LabelFont()
        {
            if (!tried) Load();
            return source;
        }

        static void Load()
        {
            tried = true;
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (string.IsNullOrEmpty(folder)) return;
            foreach (string name in new[] { "msyh.ttc", "simhei.ttf", "simsun.ttc", "msjh.ttc" })
            {
                string file = Path.Combine(folder, name);
                if (!File.Exists(file)) continue;
                try
                {
                    source = new Font(file);
                    source.hideFlags = HideFlags.HideAndDontSave;
                    dynamicFont = TMP_FontAsset.CreateFontAsset(source, 54, 5, GlyphRenderMode.SDFAA,
                        1024, 1024, AtlasPopulationMode.Dynamic, false);
                    if (dynamicFont)
                    {
                        dynamicFont.hideFlags = HideFlags.HideAndDontSave;
                        dynamicFont.name = "Crew sign";
                        return;
                    }
                }
                catch (Exception e) { Plugin.Logger.LogWarning("Sign font unavailable: " + e.Message); }
                if (source) UnityEngine.Object.Destroy(source);
            }
        }

        internal static void Release()
        {
            if (dynamicFont)
            {
                if (dynamicFont.atlasTexture) UnityEngine.Object.Destroy(dynamicFont.atlasTexture);
                if (dynamicFont.material) UnityEngine.Object.Destroy(dynamicFont.material);
                UnityEngine.Object.Destroy(dynamicFont);
            }
            if (source) UnityEngine.Object.Destroy(source);
            dynamicFont = null;
            source = null;
            tried = false;
        }
    }
}
