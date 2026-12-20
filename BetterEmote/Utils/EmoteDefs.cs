using System;

namespace BetterEmote.Utils
{
    public enum Emote : int
    {
        Dance = 1,
        Point = 2,
        Middle_Finger = 3,
        Clap = 4,
        Shy = 5,
        Griddy = 6,
        Twerk = 7,
        Salute = 8,
        Prisyadka = 9,
        Sign = 10
    }
    public enum DoubleEmote : int
    {
        Double_Clap = 1004,
        Double_Middle_Finger = 1003
    }
    public enum AltEmote : int
    {
        Sign_Text = 1010
    }

    internal static class EmoteDefs
    {
        // IDs start at one and are also the indices used by the wheel and settings.
        internal static readonly Emote[] All = (Emote[])Enum.GetValues(typeof(Emote));
        public static int getEmoteCount() => All.Length;

        internal static float MovementSpeed(float speed, int id, float griddy, float prisyadka) =>
            (Emote)id switch
            {
                Emote.Griddy => speed * griddy,
                Emote.Prisyadka => speed * prisyadka,
                _ => speed
            };

        public static int normalizeEmoteNumber(int number)
        {
            if (number >= 1000)
            {
                number -= 1000;
            }
            return number;
        }
    }
}
