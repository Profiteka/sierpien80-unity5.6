using System;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Krzywe, kąty i zamiana układów współrzędnych.</summary>
    public static class Curves
    {
        public static float Mix(float from, float to, float share) => from + (to - from) * share;

        /// <summary>Łagodne przejście od 0 do 1, gdy <paramref name="value"/> rośnie od <paramref name="from"/> do <paramref name="to"/>.</summary>
        public static float Smooth(float from, float to, float value)
        {
            float share = Mathf.Clamp01((value - from) / (to - from));
            return share * share * (3 - 2 * share);
        }

        /// <summary>Gładka krzywa przez punkty (chwila, wartość), bez wychodzenia poza sąsiednie wartości.</summary>
        public static float Through(Vector2[] points, float at)
        {
            int next = 1;
            while (next < points.Length - 1 && points[next].x < at)
            {
                next++;
            }
            Vector2 a = points[next - 1];
            Vector2 b = points[next];
            float width = b.x - a.x;
            float slope = (b.y - a.y) / width;
            return Hermite((at - a.x) / width, a.y, Tangent(points, next - 1, slope) * width, b.y, Tangent(points, next, slope) * width);
        }

        public static float Hermite(float share, float from, float fromSpeed, float to, float toSpeed)
        {
            float s2 = share * share;
            float s3 = s2 * share;
            return (2 * s3 - 3 * s2 + 1) * from + (s3 - 2 * s2 + share) * fromSpeed + (3 * s2 - 2 * s3) * to + (s3 - s2) * toSpeed;
        }

        /// <summary>Ten sam obrót, ale najwyżej o pół koła w jedną albo w drugą stronę. Kąty w radianach.</summary>
        public static float ShorterWay(float turn) => Mathf.Atan2(Mathf.Sin(turn), Mathf.Cos(turn));

        public static float TurnBetween(float from, float to, float share) => from + ShorterWay(to - from) * share;

        /// <summary>Zwrot postaci w stronę punktu: zero to +Z źródła, plus to lewa strona postaci.</summary>
        public static float Towards(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y);

        /// <summary>
        /// Treść scen jest opisana w układzie prawoskrętnym, w którym do bramy prowadzi −Z. W Unity do bramy prowadzi +Z.
        /// Cała logika liczy w układzie treści, a zamiana następuje dopiero przy ustawianiu rzeczy w scenie.
        /// </summary>
        public static Vector3 ToUnity(Vector3 source) => new Vector3(source.x, source.y, -source.z);

        /// <summary>Obrót podany w układzie treści (YXZ w stopniach, z odwróconym przechyłem) zamieniony na obrót Unity.</summary>
        public static Quaternion ToUnity(Quaternion source) => new Quaternion(-source.x, -source.y, source.z, source.w);

        /// <summary>Miejsce wokół osi: promień, kąt od kierunku bramy (plus w lewo) i wysokość, w układzie treści.</summary>
        public static Vector3 Around(float radiusM, float angleDeg, float heightM)
        {
            float angle = angleDeg * Mathf.Deg2Rad;
            return new Vector3(-radiusM * Mathf.Sin(angle), heightM, -radiusM * Mathf.Cos(angle));
        }

        public static float Fraction(float value) => value - Mathf.Floor(value);

        /// <summary>Dochodzenie do celu ze stałą szybkością względną, niezależne od liczby klatek.</summary>
        public static float Approach(float value, float target, float speed, float deltaS) => value + (target - value) * (1 - Mathf.Exp(-speed * deltaS));

        private static float Tangent(Vector2[] points, int index, float slope)
        {
            if (index == 0 || index == points.Length - 1)
            {
                return slope;
            }
            float into = (points[index].y - points[index - 1].y) / (points[index].x - points[index - 1].x);
            float outOf = (points[index + 1].y - points[index].y) / (points[index + 1].x - points[index].x);
            return into * outOf <= 0 ? 0 : 2 * into * outOf / (into + outOf);
        }
    }

    /// <summary>Losowość, która przy każdym uruchomieniu daje to samo: scena wygląda zawsze tak samo.</summary>
    public sealed class SeededRandom
    {
        private int state;

        public SeededRandom(int seed) => state = seed;

        public float Between(float min, float max)
        {
            unchecked
            {
                state += 0x6d2b79f5;
                int mixed = (state ^ (int)((uint)state >> 15)) * (1 | state);
                mixed = (mixed + (mixed ^ (int)((uint)mixed >> 7)) * (61 | mixed)) ^ mixed;
                return (float)(min + (uint)(mixed ^ (int)((uint)mixed >> 14)) / 4294967296.0 * (max - min));
            }
        }

        public T Pick<T>(System.Collections.Generic.IReadOnlyList<T> options) => options[Math.Min(options.Count - 1, (int)Between(0, options.Count))];
    }
}
