using UnityEngine;

namespace Sierpien80
{
    /// <summary>Stopy aktora. Stoją na ziemi tam, gdzie je postawił, i przestępują dopiero wtedy, gdy ciało się od nich oddali.</summary>
    public sealed class Footsteps
    {
        /// <summary>Stopa robi krok, gdy stoi o tyle za daleko od swojego miejsca albo jest o tyle źle obrócona.</summary>
        private const float TooFarM = 0.13f;
        private const float TooFarRad = 0.42f;
        private const float StepS = 0.36f;
        private const float LeastLiftM = 0.035f;
        private const float LiftPerMeter = 0.12f;

        /// <summary>Podczas kroku ciężar ciała przechodzi na drugą nogę.</summary>
        private const float ShiftM = 0.024f;

        private readonly Foot[] feet = { new Foot { Side = 1 }, new Foot { Side = -1 } };

        public bool AreStill => !feet[0].IsStepping && !feet[1].IsStepping;

        /// <summary>Zapamiętuje, gdzie stoją stopy tej pozy. Wywołuj, dopóki człowiekiem porusza zwykły chód albo pętla ruchu.</summary>
        public void Follow(Stance stance, in Placement placement)
        {
            foreach (Foot foot in feet)
            {
                foot.At = foot.Wanted(stance, placement, placement.Facing);
                foot.IsStepping = false;
            }
        }

        /// <param name="turnRadS">szybkość obrotu ciała. Stopa staje tam, gdzie ciało będzie po kroku.</param>
        public void Update(float deltaS, Stance stance, in Placement placement, float turnRadS)
        {
            for (int i = 0; i < 2; i++)
            {
                Foot foot = feet[i];
                Foot other = feet[1 - i];
                if (foot.IsStepping)
                {
                    foot.Advance(deltaS);
                }
                if (!foot.IsStepping && !other.IsStepping && foot.Need(stance, placement) >= Mathf.Max(1, other.Need(stance, placement)))
                {
                    foot.Start = foot.At;
                    foot.Goal = foot.Wanted(stance, placement, placement.Facing + turnRadS * StepS * 0.8f);
                    foot.Share = 0;
                    foot.IsStepping = true;
                }
            }
            foreach (Foot foot in feet)
            {
                foot.Place(stance, placement);
            }
        }

        private struct Spot
        {
            public float X;
            public float Y;
            public float Z;
            public float Yaw;
        }

        /// <summary>Położenie stopy w scenie, a wysokość kostki taka jak w pozie.</summary>
        private sealed class Foot
        {
            public int Side;
            public Spot At = new Spot { Y = Skeleton.AnkleM };
            public bool IsStepping;
            public Spot Start;
            public Spot Goal;
            public float Share;

            private int AnklePart => Side > 0 ? Stance.FootL : Stance.FootR;
            private int TurnPart => Side > 0 ? Stance.FootTurnL : Stance.FootTurnR;

            /// <summary>Miejsce stopy na ziemi, które opisuje poza.</summary>
            public Spot Wanted(Stance stance, Placement placement, float facing)
            {
                placement.Facing = facing;
                Vector3 ankle = stance[AnklePart];
                Vector3 place = placement.ToWorld(ankle);
                return new Spot { X = place.x, Y = ankle.y, Z = place.z, Yaw = facing + stance.Values[TurnPart + 1] * Mathf.Deg2Rad };
            }

            /// <summary>Jak bardzo stopa potrzebuje kroku. Od jedynki w górę robi go od razu.</summary>
            public float Need(Stance stance, in Placement placement)
            {
                Spot wanted = Wanted(stance, placement, placement.Facing);
                float inAir = At.Y > Skeleton.AnkleM + 0.012f ? 1 : 0;
                float farM = Mathf.Sqrt((wanted.X - At.X) * (wanted.X - At.X) + (wanted.Z - At.Z) * (wanted.Z - At.Z));
                return inAir + farM / TooFarM + Mathf.Abs(Curves.ShorterWay(wanted.Yaw - At.Yaw)) / TooFarRad;
            }

            public void Advance(float deltaS)
            {
                Share = Mathf.Min(1, Share + deltaS / StepS);
                float moved = Curves.Smooth(0.06f, 0.94f, Share);
                float lengthM = Mathf.Sqrt((Goal.X - Start.X) * (Goal.X - Start.X) + (Goal.Z - Start.Z) * (Goal.Z - Start.Z));
                At.X = Curves.Mix(Start.X, Goal.X, moved);
                At.Z = Curves.Mix(Start.Z, Goal.Z, moved);
                At.Yaw = Start.Yaw + Curves.ShorterWay(Goal.Yaw - Start.Yaw) * moved;
                At.Y = Curves.Mix(Start.Y, Skeleton.AnkleM, moved) + (LeastLiftM + LiftPerMeter * lengthM) * Mathf.Sin(Mathf.PI * Share);
                if (Share >= 1)
                {
                    At.Y = Skeleton.AnkleM;
                    IsStepping = false;
                }
            }

            /// <summary>Wpisuje do pozy stopę stojącą na ziemi i przechył ciała nad tą, która podpiera.</summary>
            public void Place(Stance stance, in Placement placement)
            {
                Vector3 ankle = placement.ToLocal(new Vector3(At.X, 0, At.Z));
                stance[AnklePart] = new Vector3(ankle.x, At.Y, ankle.z);
                float yaw = Curves.ShorterWay(At.Yaw - placement.Facing) * Mathf.Rad2Deg;
                float pitch = IsStepping ? 15 * Mathf.Sin(Mathf.PI * Mathf.Sqrt(Share)) - 5 * Share : 0;
                stance[TurnPart] = new Vector3(pitch, yaw, 0);
                if (IsStepping)
                {
                    float lifted = Mathf.Sin(Mathf.PI * Share);
                    stance[Stance.Hips] += new Vector3(-Side * ShiftM * lifted, -0.012f * lifted, 0);
                }
            }
        }
    }
}
