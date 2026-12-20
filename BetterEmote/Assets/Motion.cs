using System;

namespace BetterEmote.Assets
{
    internal enum AssetSourceMode { Auto, BuiltIn, ExternalOnly }

    internal static class Motion
    {
        internal static bool UseExternal(AssetSourceMode mode, Func<bool> tryLoad) =>
            mode != AssetSourceMode.BuiltIn && tryLoad();

        internal static int Sector(float degrees) =>
            (int)(((degrees % 360 + 360) % 360) / 45) % 8;

        internal static int WheelStep(float delta, string next, string previous)
        {
            if (!(delta > 0 || delta < 0)) return 0;
            string path = delta > 0 ? "<Mouse>/scroll/up" : "<Mouse>/scroll/down";
            if (string.Equals(next, path, StringComparison.OrdinalIgnoreCase)) return 1;
            return string.Equals(previous, path, StringComparison.OrdinalIgnoreCase) ? -1 : 0;
        }

        internal static int TurnPage(int page, int direction, int pages) =>
            pages < 2 ? 0 : (page + direction + pages) % pages;

        internal static int WheelChoice(int sector, int page, int count)
        {
            int id = sector + 1 + 8 * page;
            return id > 0 && id <= count ? id : 0;
        }

        // Zero velocity at foot contact and full extension.
        internal static float Kick(float swing)
        {
            float x = Math.Clamp(swing, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        // V81 foot bone points 53 degrees forward from down at rest.
        // Keep the planted foot flat, stay relaxed mid-swing, and follow the shin at extension.
        internal static float KickFootPitch(float shinDegrees)
        {
            float s = Math.Clamp(shinDegrees, 0f, 95f);
            return 53f + s * (0.45f + 0.55f * Math.Clamp(s / 80f, 0f, 1f));
        }

        internal static float Blend(float elapsed)
        {
            if (!(elapsed > 0)) return 0;
            float x = Math.Min(1, elapsed / .18f);
            return x * x * (3 - 2 * x);
        }

        // Two damped resonances with staggered contact pulses. No sampled sound.
        internal static float[] Clap(int variant)
        {
            var pcm = new float[variant == 0 ? 8158 : 9261];
            var rng = new Random(1729 + variant);
            double peak = 0, sum = 0, lo = 0, hi = 0, oldLo = 0, oldHi = 0;
            double a = 1.87 * Math.Cos(2 * Math.PI * (1320 + variant * 250) / 44100);
            double b = 1.72 * Math.Cos(2 * Math.PI * (3900 - variant * 480) / 44100);
            for (int i = 0; i < pcm.Length; i++)
            {
                double t = i / 44100.0;
                double x = rng.NextDouble() * 2 - 1;
                (oldLo, lo) = (lo, x + a * lo - .874225 * oldLo);
                (oldHi, hi) = (hi, x + b * hi - .7396 * oldHi);
                double pulse = .17 * Math.Exp(-t * 33);
                for (int j = 0; j < 4; j++)
                {
                    double age = t - j * (.0052 + variant * .0014);
                    if (age >= 0) pulse += Math.Exp(-age * 240 - j * .46);
                }
                double y = Math.Tanh((.049 * lo + .32 * hi + .3 * x) * pulse);
                pcm[i] = (float)y;
                sum += y;
            }
            float mean = (float)(sum / pcm.Length);
            for (int i = 0; i < pcm.Length; i++)
                peak = Math.Max(peak, Math.Abs(pcm[i] -= mean));
            for (int i = 0; i < pcm.Length; i++) pcm[i] *= (float)(.85 / peak);
            return pcm;
        }
    }
}
