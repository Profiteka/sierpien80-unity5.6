using UnityEngine;

namespace Sierpien80
{
    /// <summary>Kolory wspólne dla obu scen: podpowiedzi, napisy i przyciski.</summary>
    public static class Palette
    {
        public static readonly Color Hint = Parse("#ffc83d");
        public static readonly Color Ink = Parse("#f6f1e7");
        public static readonly Color PrimaryButton = Parse("#b8431b");
        public static readonly Color SecondaryButton = Parse("#2f5a72");
        public static readonly Color Aligned = Parse("#74f29a");

        /// <summary>Kolor z zapisu szesnastkowego, taki jak na ekranie.</summary>
        public static Color Parse(string hex)
        {
            int value = System.Convert.ToInt32(hex.Substring(1), 16);
            return new Color((value >> 16) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
        }

        /// <summary>Ten sam kolor jako ilość światła, pomnożony przez moc.</summary>
        public static Vector4 Light(string hex, float strength = 1)
        {
            Color color = Parse(hex);
            return new Vector4(ToLight(color.r) * strength, ToLight(color.g) * strength, ToLight(color.b) * strength, 1);
        }

        private static float ToLight(float shown) => shown <= 0.04045f ? shown / 12.92f : Mathf.Pow((shown + 0.055f) / 1.055f, 2.4f);
    }
}
