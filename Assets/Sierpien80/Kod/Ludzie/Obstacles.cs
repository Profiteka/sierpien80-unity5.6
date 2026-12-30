using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Prostokąty na ziemi, przez które nikt nie przejdzie: stosy, stanowiska, stopy żurawi i hale.</summary>
    public sealed class Obstacles
    {
        /// <summary>Tyle miejsca od środka człowieka do rzeczy wystarcza, żeby jej nie dotykał.</summary>
        private const float RoomM = 0.35f;

        /// <summary>Metr drogi przez przeszkodę jest gorszy niż tyle metrów naokoło.</summary>
        private const float BlockedCosts = 25;

        private const int Sides = 16;

        /// <summary>W której części drogi człowiek może skręcić i o ile zboczyć.</summary>
        private static readonly float[] BendsAt = { 0.5f, 0.3f, 0.7f, 0.12f, 0.88f };
        private static readonly float[] AsideM = { 0, 1.5f, -1.5f, 3, -3, 5, -5, 7.5f, -7.5f, 11, -11, 15, -15 };

        /// <summary>Kto stoi przy stanowisku, może najpierw odejść od niego w dowolną stronę na taką odległość.</summary>
        private static readonly float[] StepAsideM = { 2, 3.5f, 6, 10 };

        private readonly float[] boxes;

        public Obstacles(DataFile people) => boxes = people.Floats("przeszkody");

        /// <summary>Miejsce, w którym trzeba skręcić, żeby dojść z punktu do punktu najkrótszą wolną drogą.</summary>
        public Vector2 BendAround(Vector2 from, Vector2 to, SeededRandom random)
        {
            Vector2 way = to - from;
            float lengthM = Mathf.Max(0.01f, way.magnitude);
            var stray = new Vector2(random.Between(-0.7f, 0.7f), random.Between(-0.7f, 0.7f));
            var bends = new List<Vector2>();
            foreach (float share in BendsAt)
            {
                foreach (float asideM in AsideM)
                {
                    bends.Add(from + way * share + new Vector2(way.y, -way.x) / lengthM * asideM + stray);
                }
            }
            foreach (float reachM in StepAsideM)
            {
                for (int side = 0; side < Sides; side++)
                {
                    float angle = (side + stray.x) / Sides * 2 * Mathf.PI;
                    bends.Add(from + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * reachM);
                }
            }
            return FreestBend(from, bends, to);
        }

        /// <summary>Wybiera zakręt, przez który prowadzi najkrótsza wolna droga.</summary>
        private Vector2 FreestBend(Vector2 from, List<Vector2> bends, Vector2 to)
        {
            Vector2 best = bends[0];
            float bestCost = float.PositiveInfinity;
            foreach (Vector2 bend in bends)
            {
                float lengthM = Vector2.Distance(from, bend) + Vector2.Distance(bend, to);
                if (lengthM >= bestCost)
                {
                    continue;
                }
                float cost = lengthM + BlockedCosts * (BlockedM(from, bend) + BlockedM(bend, to));
                if (cost < bestCost)
                {
                    best = bend;
                    bestCost = cost;
                }
            }
            return best;
        }

        /// <summary>Ile metrów prostego odcinka prowadzi przez przeszkody.</summary>
        private float BlockedM(Vector2 from, Vector2 to)
        {
            float share = 0;
            for (int at = 0; at < boxes.Length; at += 6)
            {
                share += ShareInside(at, from, to);
            }
            return Vector2.Distance(from, to) * share;
        }

        /// <summary>Jaka część odcinka leży w przeszkodzie powiększonej o miejsce dla człowieka.</summary>
        private float ShareInside(int at, Vector2 from, Vector2 to)
        {
            var middle = new Vector2(boxes[at], boxes[at + 1]);
            float sin = boxes[at + 2];
            float cos = boxes[at + 3];
            Vector2 a = from - middle;
            Vector2 b = to - middle;
            // Punkty odcinka w układzie prostokąta, w którym ma on boki równoległe do osi.
            Vector2 alongX = Between(a.x * cos - a.y * sin, b.x * cos - b.y * sin, boxes[at + 4] + RoomM);
            Vector2 alongZ = Between(a.x * sin + a.y * cos, b.x * sin + b.y * cos, boxes[at + 5] + RoomM);
            return Mathf.Max(0, Mathf.Min(alongX.y, alongZ.y) - Mathf.Max(alongX.x, alongZ.x));
        }

        /// <summary>Od której do której części drogi liczba jest najwyżej o <paramref name="half"/> od zera.</summary>
        private static Vector2 Between(float from, float to, float half)
        {
            float step = to - from;
            if (Mathf.Abs(step) < 1e-6f)
            {
                return Mathf.Abs(from) < half ? new Vector2(0, 1) : new Vector2(1, 0);
            }
            float first = (-half - from) / step;
            float second = (half - from) / step;
            return new Vector2(Mathf.Max(0, Mathf.Min(first, second)), Mathf.Min(1, Mathf.Max(first, second)));
        }
    }
}
