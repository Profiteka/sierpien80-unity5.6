using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Poza opisana tak, jak widzi ją człowiek: gdzie są dłonie i stopy, a nie jakie kąty mają stawy.
    /// Liczby leżą po kolei w jednej tablicy, tak jak w pliku z ruchami. Obroty to pochylenie, zwrot i przechył w stopniach.
    /// </summary>
    public sealed class Stance
    {
        public const int Size = 58;
        public const int Hips = 0;
        public const int HipsTurn = 3;
        public const int ChestTurn = 6;
        public const int HeadTurn = 9;
        public const int HandL = 12;
        public const int HandR = 15;
        public const int ElbowL = 18;
        public const int ElbowR = 21;
        public const int WristL = 24;
        public const int WristR = 27;
        public const int KneeL = 30;
        public const int KneeR = 33;
        public const int FootL = 36;
        public const int FootR = 39;
        public const int FootTurnL = 42;
        public const int FootTurnR = 45;
        public const int Prop = 48;
        public const int PropTurn = 51;
        public const int GripL = 54;
        public const int GripR = 55;
        public const int PropScale = 56;
        public const int HandsWith = 57;

        public readonly float[] Values = new float[Size];

        /// <summary>Dłonie zostają w miejscu, na przykład na pręcie bramy, choć tułów się porusza. Inaczej idą za tułowiem.</summary>
        public bool AreHandsOnGround
        {
            get => Values[HandsWith] > 0.5f;
            set => Values[HandsWith] = value ? 1 : 0;
        }

        public Vector3 this[int part]
        {
            get => new Vector3(Values[part], Values[part + 1], Values[part + 2]);
            set
            {
                Values[part] = value.x;
                Values[part + 1] = value.y;
                Values[part + 2] = value.z;
            }
        }

        public void Set(Stance other) => System.Array.Copy(other.Values, Values, Size);
    }

    /// <summary>Łączenie póz. Dłonie idą po łuku wokół barków, więc ręce nie kurczą się w połowie drogi.</summary>
    public static class StanceMix
    {
        private static readonly Stance ScratchA = new Stance();
        private static readonly Stance ScratchB = new Stance();

        /// <summary>Udziały mówią, jak daleko zaszła zmiana w każdej części ciała: 0 to poza dawna, 1 nowa.</summary>
        public static void Mix(Stance from, Stance to, float head, float torso, float hands, float feet, Stance target)
        {
            bool isAnchored = from.AreHandsOnGround && to.AreHandsOnGround;
            Stance a = isAnchored ? from : WithChest(from, ScratchA);
            Stance b = isAnchored ? to : WithChest(to, ScratchB);
            Vector3 handL = SwingAround(Skeleton.UpperArmL, a[Stance.HandL], b[Stance.HandL], hands);
            Vector3 handR = SwingAround(Skeleton.UpperArmR, a[Stance.HandR], b[Stance.HandR], hands);
            bool onGround = a.AreHandsOnGround;
            for (int i = 0; i < Stance.Size; i++)
            {
                float share = i >= Stance.HeadTurn && i < Stance.HeadTurn + 3 ? head : i < Stance.HeadTurn ? torso : i >= Stance.KneeL && i < Stance.Prop ? feet : hands;
                target.Values[i] = a.Values[i] + (b.Values[i] - a.Values[i]) * share;
            }
            target[Stance.HandL] = handL;
            target[Stance.HandR] = handR;
            target.AreHandsOnGround = onGround;
        }

        /// <summary>Zmienia pozę tak, żeby prawa ręka robiła to, co w <paramref name="other"/>.</summary>
        public static void AddRightArm(Stance stance, Stance other, float share)
        {
            Stance a = WithChest(stance, ScratchA);
            Stance b = WithChest(other, ScratchB);
            Vector3 hand = SwingAround(Skeleton.UpperArmR, a[Stance.HandR], b[Stance.HandR], share);
            Vector3 elbow = Vector3.LerpUnclamped(a[Stance.ElbowR], b[Stance.ElbowR], share);
            Vector3 wrist = Vector3.LerpUnclamped(a[Stance.WristR], b[Stance.WristR], share);
            float grip = Curves.Mix(a.Values[Stance.GripR], b.Values[Stance.GripR], share);
            if (stance != a)
            {
                stance.Set(a);
            }
            stance[Stance.HandR] = hand;
            stance[Stance.ElbowR] = elbow;
            stance[Stance.WristR] = wrist;
            stance.Values[Stance.GripR] = grip;
        }

        /// <summary>Punkt na łuku wokół barku. Odległość od barku zmienia się równo, a kierunek obraca.</summary>
        public static Vector3 SwingAround(Vector3 shoulder, Vector3 from, Vector3 to, float share)
        {
            Vector3 start = from - shoulder;
            Vector3 end = to - shoulder;
            float startM = start.magnitude;
            float endM = end.magnitude;
            float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(start, end) / (startM * endM), -1, 1));
            // Przy prawie tym samym i przy przeciwnym kierunku łuk jest nieokreślony.
            if (angle < 0.02f || angle > 2.9f)
            {
                return Vector3.LerpUnclamped(from, to, share);
            }
            float reachM = Curves.Mix(startM, endM, share);
            float before = Mathf.Sin((1 - share) * angle) / Mathf.Sin(angle) / startM * reachM;
            float after = Mathf.Sin(share * angle) / Mathf.Sin(angle) / endM * reachM;
            return shoulder + start * before + end * after;
        }

        /// <summary>Ta sama poza, w której dłonie i trzymana rzecz są opisane względem tułowia.</summary>
        private static Stance WithChest(Stance stance, Stance scratch)
        {
            if (!stance.AreHandsOnGround)
            {
                return stance;
            }
            Matrix4x4 toChest = Skeleton.ChestFrame(stance).inverse;
            scratch.Set(stance);
            scratch.AreHandsOnGround = false;
            scratch[Stance.HandL] = toChest.MultiplyPoint3x4(stance[Stance.HandL]);
            scratch[Stance.HandR] = toChest.MultiplyPoint3x4(stance[Stance.HandR]);
            scratch[Stance.ElbowL] = toChest.MultiplyVector(stance[Stance.ElbowL]).normalized;
            scratch[Stance.ElbowR] = toChest.MultiplyVector(stance[Stance.ElbowR]).normalized;
            scratch[Stance.Prop] = toChest.MultiplyPoint3x4(stance[Stance.Prop]);
            scratch[Stance.PropTurn] = Skeleton.TurnOf(toChest * Skeleton.Rotation(stance[Stance.PropTurn]));
            return scratch;
        }
    }
}
