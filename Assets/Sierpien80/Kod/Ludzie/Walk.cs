using UnityEngine;

namespace Sierpien80
{
    /// <summary>Droga jednej osoby: skąd, którędy i dokąd idzie. Zwroty w radianach, zero to strona +Z.</summary>
    public struct Journey
    {
        public Vector2 From;
        public Vector2 Via;
        public Vector2 To;
        public float Facing;
        public float FacingAtEnd;

        /// <summary>Chwila wyjścia, liczona zegarem marszu.</summary>
        public float DepartS;
        public float PaceMS;
    }

    /// <summary>Położenie osoby w drodze.</summary>
    public struct Stride
    {
        public float X;
        public float Z;
        public float Facing;
        public float GoneM;

        /// <summary>Jak szybko idzie: 0 to postój, 1 pełny krok.</summary>
        public float Pace;

        /// <summary>Co robi, gdy nie idzie: 0 to samo co przed drogą, 1 to samo co na jej końcu.</summary>
        public float Settled;
    }

    /// <summary>Przejście z miejsca na miejsce: rozpędzanie, zakręt po łuku i łagodne zatrzymanie.</summary>
    public sealed class Walk
    {
        /// <summary>Tyle trwa rozpędzanie się i zwalnianie.</summary>
        private const float StartS = 0.7f;
        private const float StopS = 0.9f;

        /// <summary>Kto rusza albo staje, obraca się przez tyle sekund.</summary>
        private const float TurnS = 0.8f;

        /// <summary>W tej odległości od zakrętu człowiek zaczyna i kończy skręcać.</summary>
        private const float BendM = 0.8f;

        public readonly Journey Journey;
        private readonly float firstM;
        private readonly float totalM;
        private readonly float headingBefore;
        private readonly float headingAfter;

        /// <summary>Szybkość między ruszeniem a zwalnianiem. Na krótkiej drodze nikt nie zdąży się rozpędzić.</summary>
        private readonly float speedMS;
        private readonly float lastsS;

        public Walk(Journey journey)
        {
            Journey = journey;
            firstM = Vector2.Distance(journey.From, journey.Via);
            float secondM = Vector2.Distance(journey.Via, journey.To);
            totalM = firstM + secondM;
            headingBefore = firstM > 0.01f ? Curves.Towards(journey.From, journey.Via) : Curves.Towards(journey.Via, journey.To);
            headingAfter = secondM > 0.01f ? Curves.Towards(journey.Via, journey.To) : headingBefore;
            const float rampsS = StartS + StopS;
            speedMS = Mathf.Min(journey.PaceMS, totalM / (rampsS / 2));
            lastsS = totalM > 0 ? rampsS / 2 + totalM / speedMS : TurnS;
        }

        /// <param name="timeS">chwila według zegara marszu</param>
        /// <param name="aheadM">o tyle człowiek wyprzedził swoje zwykłe tempo, a gdy liczba jest ujemna, został w tyle</param>
        public Stride At(float timeS, float aheadM = 0)
        {
            float walkedS = Mathf.Min(lastsS, Mathf.Max(0, timeS - Journey.DepartS));
            float leftS = lastsS - walkedS;
            if (totalM <= 0)
            {
                // Kto zostaje na miejscu, ten tylko przerywa zajęcie i się obraca.
                float settled = Curves.Smooth(0, TurnS, walkedS);
                return new Stride { X = Journey.From.x, Z = Journey.From.y, Facing = Curves.TurnBetween(Journey.Facing, Journey.FacingAtEnd, settled), Settled = settled };
            }
            float goneM = Mathf.Clamp(GoneAfter(walkedS, leftS) + aheadM, 0, totalM);
            Vector2 place = goneM < firstM
                ? Vector2.LerpUnclamped(Journey.From, Journey.Via, goneM / firstM)
                : Vector2.LerpUnclamped(Journey.Via, Journey.To, (goneM - firstM) / Mathf.Max(0.001f, totalM - firstM));
            float heading = Curves.TurnBetween(headingBefore, headingAfter, Curves.Smooth(firstM - BendM, firstM + BendM, goneM));
            float started = Curves.TurnBetween(Journey.Facing, heading, Curves.Smooth(0, TurnS, walkedS));
            return new Stride
            {
                X = place.x,
                Z = place.y,
                Facing = Curves.TurnBetween(started, Journey.FacingAtEnd, 1 - Curves.Smooth(0, TurnS, leftS)),
                GoneM = goneM,
                Pace = Curves.Smooth(0, StartS, walkedS) * Curves.Smooth(0, StopS, leftS) * speedMS / Journey.PaceMS,
                Settled = goneM > totalM / 2 ? 1 : 0,
            };
        }

        /// <summary>Droga po <paramref name="walkedS"/> sekundach. Szybkość rośnie i maleje łagodnie.</summary>
        private float GoneAfter(float walkedS, float leftS)
        {
            if (walkedS < StartS)
            {
                return speedMS * StartS * RampShare(walkedS / StartS);
            }
            return leftS < StopS ? totalM - speedMS * StopS * RampShare(leftS / StopS) : speedMS * (walkedS - StartS / 2);
        }

        /// <summary>Droga przebyta, gdy szybkość rośnie od zera jak wygładzona rampa: na końcu połowa tej z pełną szybkością.</summary>
        private static float RampShare(float share) => share * share * share - share * share * share * share / 2;
    }

    /// <summary>
    /// Droga tam i z powrotem: dwa równoległe pasy połączone łukami. Człowiek z długą belką zawraca po łuku,
    /// zamiast obracać się w miejscu.
    /// </summary>
    public sealed class Patrol
    {
        /// <summary>Połowa odstępu między pasem „tam” i „z powrotem”, czyli promień zawracania.</summary>
        private const float TurnRadiusM = 1.3f;

        private readonly Vector2 from;
        private readonly float heading;
        private readonly float laneM;
        private readonly float loopM;
        private readonly float paceMS;
        private readonly float startM;

        /// <param name="offset">od 0 do 1: miejsce na trasie, w którym człowiek zaczyna</param>
        public Patrol(Vector2 from, Vector2 to, float paceMS, float offset)
        {
            this.from = from;
            this.paceMS = paceMS;
            heading = Curves.Towards(from, to);
            laneM = Vector2.Distance(from, to);
            loopM = 2 * laneM + 2 * Mathf.PI * TurnRadiusM;
            startM = offset * loopM;
        }

        public Stride At(float clockS)
        {
            float gone = (startM + clockS * paceMS) % loopM;
            bool isReturning = gone >= loopM / 2;
            float half = gone % (loopM / 2);
            // Najpierw prosty pas, potem pół okręgu. Droga powrotna jest taka sama, tylko obrócona.
            float turned = Mathf.Max(0, half - laneM) / TurnRadiusM;
            float ahead = Mathf.Min(half, laneM) + TurnRadiusM * Mathf.Sin(turned) - laneM / 2;
            float aside = -TurnRadiusM * Mathf.Cos(turned);
            float side = isReturning ? -1 : 1;
            float sin = Mathf.Sin(heading);
            float cos = Mathf.Cos(heading);
            return new Stride
            {
                X = from.x + (laneM / 2 + side * ahead) * sin + side * aside * cos,
                Z = from.y + (laneM / 2 + side * ahead) * cos - side * aside * sin,
                Facing = heading + turned + (isReturning ? Mathf.PI : 0),
                GoneM = gone,
                Pace = 1,
            };
        }
    }

    /// <summary>Gdzie stoi człowiek i w którą stronę patrzy. Zwrot w radianach, zero to strona +Z, a plus to jego lewa.</summary>
    public struct Placement
    {
        public float X;
        public float Z;
        public float FloorM;
        public float Facing;
        public float Scale;

        public Placement(float x, float z, float facing, float scale = 1, float floorM = 0)
        {
            X = x;
            Z = z;
            Facing = facing;
            Scale = scale;
            FloorM = floorM;
        }

        /// <summary>Punkt podany w układzie człowieka: +X to jego lewa strona, +Z to przód.</summary>
        public Vector3 ToWorld(Vector3 local)
        {
            float sin = Mathf.Sin(Facing);
            float cos = Mathf.Cos(Facing);
            return new Vector3(X + (local.x * cos + local.z * sin) * Scale, FloorM + local.y * Scale, Z + (local.z * cos - local.x * sin) * Scale);
        }

        public Vector3 ToLocal(Vector3 at)
        {
            float sin = Mathf.Sin(Facing);
            float cos = Mathf.Cos(Facing);
            float dx = (at.x - X) / Scale;
            float dz = (at.z - Z) / Scale;
            return new Vector3(dx * cos - dz * sin, (at.y - FloorM) / Scale, dx * sin + dz * cos);
        }
    }
}
