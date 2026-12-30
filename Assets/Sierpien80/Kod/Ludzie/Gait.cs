using UnityEngine;

namespace Sierpien80
{
    /// <summary>Czym różni się chód jednego człowieka od drugiego.</summary>
    public struct Gait
    {
        /// <summary>Droga dwóch kroków w metrach. Dłuższy krok sam mocniej unosi i opuszcza biodra.</summary>
        public float StrideM;

        /// <summary>Wymach rąk: 1 to zwykły spacer.</summary>
        public float Arms;
        public float LeanDeg;

        /// <summary>Kołysanie bioder i barków: 1 to przeciętne.</summary>
        public float Sway;

        public Gait(float strideM, float arms, float leanDeg, float sway)
        {
            StrideM = strideM;
            Arms = arms;
            LeanDeg = leanDeg;
            Sway = sway;
        }

        public static readonly Gait Stroll = new Gait(1.42f, 1, 3, 1);

        /// <summary>Stopa w cyklu kroku. Zero to chwila, w której pięta dotyka ziemi.</summary>
        private const float ToeOff = 0.6f;

        /// <summary>Od kostki do pięty, do nasady palców i do czubka buta. Tędy przetacza się po ziemi stopa, która podpiera.</summary>
        private const float HeelM = -0.06f;
        private const float BallM = 0.12f;
        private const float TipM = 0.175f;

        /// <summary>Kostka mija biodro w tej części cyklu.</summary>
        private const float UnderHip = 0.25f;
        private const float FootApartM = 0.072f;

        /// <summary>Obrót stopy: palce w górę przy lądowaniu, potem cała podeszwa na ziemi, a na końcu odbicie z palców.</summary>
        private static readonly Vector2[] FootPitchDeg =
        {
            new Vector2(0, -20), new Vector2(0.07f, -2), new Vector2(0.12f, 0), new Vector2(0.32f, 0), new Vector2(0.42f, 6), new Vector2(0.5f, 19),
            new Vector2(ToeOff, 50), new Vector2(0.67f, 62), new Vector2(0.8f, 20), new Vector2(0.9f, -12), new Vector2(1, -20),
        };

        /// <summary>Wysokość kostki w powietrzu: część czasu przelotu i metry ponad zwykłą wysokość kostki.</summary>
        private static readonly Vector2[] LiftM =
        {
            new Vector2(0, 0.105f), new Vector2(0.22f, 0.128f), new Vector2(0.6f, 0.055f), new Vector2(0.85f, 0.022f), new Vector2(1, 0.016f),
        };

        /// <summary>
        /// Krok: <paramref name="phase"/> od 0 do 1 to dwa kroki, od dotknięcia ziemi lewą piętą. Stopa, która stoi, cofa się
        /// względem ciała dokładnie tak szybko, jak człowiek idzie, więc nie ślizga się po ziemi.
        /// </summary>
        public void Walk(float phase, Stance target)
        {
            System.Array.Clear(target.Values, 0, Stance.Size);
            Vector3 left = Foot(phase);
            Vector3 right = Foot(phase + 0.5f);
            // Biodra są najniżej, gdy obie stopy stoją na ziemi, a najwyżej nad stopą, która podpiera.
            float reachM = UnderHip * StrideM + HeelM + 0.029f;
            float lowM = Mathf.Sqrt((Skeleton.LegM - 0.004f) * (Skeleton.LegM - 0.004f) - reachM * reachM) + 0.096f - Skeleton.Joints[Skeleton.LegL].y;
            const float highM = -0.006f;
            float twist = Cos(phase - 0.02f);
            float lean = Mathf.Sin((phase - 0.05f) * 2 * Mathf.PI);
            float nod = Cos(2 * phase - 0.1f);
            target[Stance.Hips] = new Vector3(0.02f * Sway * lean, (lowM + highM) / 2 - (highM - lowM) / 2 * Cos(2 * (phase - 0.03f)), 0.01f);
            target[Stance.HipsTurn] = new Vector3(1, -5 * Sway * twist, -2.6f * Sway * lean);
            target[Stance.ChestTurn] = new Vector3(LeanDeg - 1 + 0.9f * nod, 11 * Sway * twist, 3.4f * Sway * lean);
            target[Stance.HeadTurn] = new Vector3(-LeanDeg + 1 - 0.9f * nod, -6 * Sway * twist, -0.8f * Sway * lean);
            target.Values[Stance.GripL] = 0.28f;
            target.Values[Stance.GripR] = 0.28f;
            SwingArm(target, 1, phase);
            SwingArm(target, -1, phase + 0.5f);
            target[Stance.FootL] = new Vector3(FootApartM, left.x, left.y);
            target[Stance.FootR] = new Vector3(-FootApartM, right.x, right.y);
            target[Stance.FootTurnL] = new Vector3(left.z, 6, 0);
            target[Stance.FootTurnR] = new Vector3(right.z, -6, 0);
            target[Stance.KneeL] = new Vector3(0.1f, 0, 1);
            target[Stance.KneeR] = new Vector3(-0.1f, 0, 1);
        }

        private static float Cos(float phase) => Mathf.Cos(phase * 2 * Mathf.PI);

        /// <summary>Przy krótkim kroku stopa mniej się przetacza i niżej unosi. Jedynka to krok ze spaceru.</summary>
        private float Roll => Mathf.Min(1.08f, 0.4f + 0.6f * StrideM / Stroll.StrideM);

        /// <summary>Kostka jednej nogi względem bioder: wysokość, droga do przodu i pochylenie stopy.</summary>
        private Vector3 Foot(float phase)
        {
            float step = Curves.Fraction(phase);
            if (step <= ToeOff)
            {
                return Planted(step);
            }
            float flown = (step - ToeOff) / (1 - ToeOff);
            Vector3 start = Planted(ToeOff);
            Vector3 end = Planted(0);
            float roll = Roll;
            float lift = Curves.Through(LiftM, flown) * roll;
            // Kostka odrywa się i ląduje tam i z taką prędkością, jaką miała i będzie miała na ziemi.
            float landing = -StrideM * (1 - ToeOff);
            return new Vector3(
                lift + Curves.Mix(start.x - LiftM[0].y * roll, end.x - LiftM[LiftM.Length - 1].y * roll, flown),
                Curves.Hermite(flown, start.y, 0.4f * landing, end.y, landing),
                Curves.Through(FootPitchDeg, step) * roll);
        }

        /// <summary>Kostka, gdy stopa dotyka ziemi: toczy się po pięcie, stoi płasko, a potem unosi się na palcach.</summary>
        private Vector3 Planted(float step)
        {
            float pitch = Curves.Through(FootPitchDeg, step) * Roll;
            float pivotM = pitch < 0 ? HeelM : BallM + (TipM - BallM) * Mathf.Min(1, pitch / 45);
            float sin = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float cos = Mathf.Cos(pitch * Mathf.Deg2Rad);
            return new Vector3(Skeleton.AnkleM * cos + pivotM * sin, (UnderHip - step) * StrideM + pivotM + Skeleton.AnkleM * sin - pivotM * cos, pitch);
        }

        /// <summary>Ręka idzie w parze z przeciwną nogą. Przedramię zgina się trochę później niż ramię, jak przy luźnym wymachu.</summary>
        private void SwingArm(Stance target, int side, float phase)
        {
            float swing = (3 - 22 * Cos(phase - 0.02f)) * Arms;
            float elbow = 13 + 11 * Arms * (1 - Cos(phase - 0.09f));
            const float aside = 7;
            float inwards = 6 * Arms * (1 - Cos(phase - 0.05f));
            Vector3 shoulder = Skeleton.UpperArmL;
            Vector3 upper = Direction(side, swing, aside);
            Vector3 fore = Direction(side, swing + elbow, aside - inwards);
            target[side > 0 ? Stance.HandL : Stance.HandR] = new Vector3(side * shoulder.x, shoulder.y, shoulder.z) + upper * Skeleton.UpperArmM + fore * Skeleton.ForearmM;
            target[side > 0 ? Stance.ElbowL : Stance.ElbowR] = new Vector3(side * 0.3f, -Mathf.Sin(swing * Mathf.Deg2Rad), -1);
        }

        private static Vector3 Direction(int side, float aheadDeg, float asideDeg)
        {
            float ahead = aheadDeg * Mathf.Deg2Rad;
            float aside = asideDeg * Mathf.Deg2Rad;
            return new Vector3(side * Mathf.Sin(aside), -Mathf.Cos(ahead) * Mathf.Cos(aside), Mathf.Sin(ahead) * Mathf.Cos(aside));
        }
    }
}
