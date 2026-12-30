using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Szkielet postaci, wspólny dla obu scen. Postać ma 1,75 m, stoi na ziemi i patrzy w stronę +Z, więc jej lewa strona to +X.
    /// Liczy w układzie treści (prawoskrętnym). Numer kości odczytuje program cieniujący.
    /// </summary>
    public static class Skeleton
    {
        public const int BoneCount = 20;
        public const int Pelvis = 0;
        public const int Chest = 1;
        public const int Head = 2;
        public const int ArmL = 3;
        public const int ArmR = 8;
        public const int LegL = 13;
        public const int LegR = 16;
        public const int PropBone = 19;

        /// <summary>Liczb na pozę: trzy wiersze macierzy po cztery wartości na każdą kość.</summary>
        public const int FloatsPerPose = BoneCount * 12;

        public const float AnkleM = 0.08f;
        public const float UpperArmM = 0.28f;

        /// <summary>Od łokcia do środka dłoni, czyli do miejsca, którym się chwyta.</summary>
        public const float ForearmM = 0.33f;
        public const float LegM = 0.84f;

        public static readonly Vector3 UpperArmL = new Vector3(0.185f, 1.41f, 0);
        public static readonly Vector3 UpperArmR = new Vector3(-0.185f, 1.41f, 0);

        /// <summary>Środki dłoni, gdy postać stoi prosto z opuszczonymi rękami.</summary>
        public static readonly Vector3 PalmL = new Vector3(0.185f, 0.8f, 0);
        public static readonly Vector3 PalmR = new Vector3(-0.185f, 0.8f, 0);

        /// <summary>Stawy, wokół których obracają się kości, gdy postać stoi prosto z opuszczonymi rękami.</summary>
        public static readonly Vector3[] Joints =
        {
            new Vector3(0, 0.95f, 0), new Vector3(0, 1.07f, 0), new Vector3(0, 1.5f, 0),
            UpperArmL, new Vector3(0.185f, 1.13f, 0), new Vector3(0.185f, 0.87f, 0), new Vector3(0.181f, 0.796f, 0.008f), new Vector3(0.176f, 0.764f, 0.008f),
            UpperArmR, new Vector3(-0.185f, 1.13f, 0), new Vector3(-0.185f, 0.87f, 0), new Vector3(-0.181f, 0.796f, 0.008f), new Vector3(-0.176f, 0.764f, 0.008f),
            new Vector3(0.095f, 0.92f, 0), new Vector3(0.095f, 0.5f, 0), new Vector3(0.095f, 0.08f, 0),
            new Vector3(-0.095f, 0.92f, 0), new Vector3(-0.095f, 0.5f, 0), new Vector3(-0.095f, 0.08f, 0),
            Vector3.zero,
        };

        /// <summary>Zgięcie palców w pięść: w nasadzie i w połowie długości.</summary>
        private const float FistBaseDeg = 72;
        private const float FistTipDeg = 88;

        private static readonly Matrix4x4[] Bones = new Matrix4x4[BoneCount];

        /// <summary>Zamienia pozę na macierze kości i zapisuje je wierszami, tak jak czyta je program cieniujący.</summary>
        public static void WritePose(Stance stance, float[] target, int offset)
        {
            Matrix4x4 hands = ChestFrame(stance);
            if (stance.AreHandsOnGround)
            {
                hands = Matrix4x4.identity;
            }
            Bones[Head] = Attach(Bones[Chest], Chest, Head, stance[Stance.HeadTurn]);
            AddArm(stance, hands, ArmL, Stance.HandL, Stance.ElbowL, Stance.WristL, Stance.GripL, 1);
            AddArm(stance, hands, ArmR, Stance.HandR, Stance.ElbowR, Stance.WristR, Stance.GripR, -1);
            AddLeg(stance, LegL, Stance.FootL, Stance.KneeL, Stance.FootTurnL);
            AddLeg(stance, LegR, Stance.FootR, Stance.KneeR, Stance.FootTurnR);
            Matrix4x4 prop = Rotation(stance[Stance.PropTurn]);
            float scale = stance.Values[Stance.PropScale];
            for (int column = 0; column < 3; column++)
            {
                prop.SetColumn(column, prop.GetColumn(column) * scale);
            }
            prop.SetColumn(3, WithOne(stance[Stance.Prop]));
            Bones[PropBone] = hands * prop;
            for (int bone = 0; bone < BoneCount; bone++)
            {
                WriteBone(bone, Bones[bone], target, offset);
            }
        }

        /// <summary>Zapisuje samą trzymaną rzecz, na przykład plik kartek, który jest osobną postacią bez ciała.</summary>
        public static void WriteProp(Matrix4x4 place, float[] target, int offset) => WriteBone(PropBone, place, target, offset);

        /// <summary>Przesunięcie i obrót tułowia względem stania prosto. Zamienia dłonie z układu tułowia na układ ziemi.</summary>
        public static Matrix4x4 ChestFrame(Stance stance)
        {
            Matrix4x4 pelvis = Rotation(stance[Stance.HipsTurn]);
            pelvis.SetColumn(3, WithOne(Joints[Pelvis] + stance[Stance.Hips]));
            Bones[Pelvis] = pelvis;
            Matrix4x4 chest = Attach(pelvis, Pelvis, Chest, stance[Stance.ChestTurn]);
            Bones[Chest] = chest;
            Matrix4x4 frame = chest;
            frame.SetColumn(3, WithOne(chest.MultiplyPoint3x4(-Joints[Chest])));
            return frame;
        }

        /// <summary>Gdzie w zapisanej pozie jest punkt kości podany tak, jakby postać stała prosto z opuszczonymi rękami.</summary>
        public static Vector3 PointOn(float[] pose, int offset, int bone, Vector3 point)
        {
            int at = offset + bone * 12;
            float Row(int index) => pose[at + index] * point.x + pose[at + index + 1] * point.y + pose[at + index + 2] * point.z + pose[at + index + 3];
            return new Vector3(Row(0), Row(4), Row(8));
        }

        /// <summary>Obrót (pochylenie, zwrot, przechył w stopniach) w układzie prawoskrętnym, w kolejności zwrot, pochylenie, przechył.</summary>
        public static Matrix4x4 Rotation(Vector3 turnDeg)
        {
            float x = turnDeg.x * Mathf.Deg2Rad;
            float y = turnDeg.y * Mathf.Deg2Rad;
            float z = -turnDeg.z * Mathf.Deg2Rad;
            float a = Mathf.Cos(x), b = Mathf.Sin(x), c = Mathf.Cos(y), d = Mathf.Sin(y), e = Mathf.Cos(z), f = Mathf.Sin(z);
            var m = Matrix4x4.identity;
            m.m00 = c * e + d * f * b;
            m.m01 = d * e * b - c * f;
            m.m02 = a * d;
            m.m10 = a * f;
            m.m11 = a * e;
            m.m12 = -b;
            m.m20 = c * f * b - d * e;
            m.m21 = d * f + c * e * b;
            m.m22 = a * c;
            return m;
        }

        /// <summary>Odwrotność <see cref="Rotation"/>: kąty obrotu zapisanego w macierzy.</summary>
        public static Vector3 TurnOf(Matrix4x4 m)
        {
            float pitch = Mathf.Asin(-Mathf.Clamp(m.m12, -1, 1));
            bool isFree = Mathf.Abs(m.m12) < 0.9999999f;
            float yaw = isFree ? Mathf.Atan2(m.m02, m.m22) : Mathf.Atan2(-m.m20, m.m00);
            float roll = isFree ? Mathf.Atan2(m.m10, m.m11) : 0;
            return new Vector3(pitch, yaw, -roll) * Mathf.Rad2Deg;
        }

        /// <summary>Bryła jest ustawiona względem ziemi, a kość obraca ją wokół swojego stawu.</summary>
        private static void WriteBone(int bone, Matrix4x4 m, float[] target, int offset)
        {
            Vector3 joint = Joints[bone];
            int at = offset + bone * 12;
            for (int row = 0; row < 3; row++)
            {
                Vector4 r = m.GetRow(row);
                target[at++] = r.x;
                target[at++] = r.y;
                target[at++] = r.z;
                target[at++] = r.w - r.x * joint.x - r.y * joint.y - r.z * joint.z;
            }
        }

        /// <summary>Kość przymocowana do innej w swoim stawie i obrócona względem niej.</summary>
        private static Matrix4x4 Attach(Matrix4x4 parent, int parentBone, int bone, Vector3 turnDeg)
        {
            Matrix4x4 local = Rotation(turnDeg);
            local.SetColumn(3, WithOne(Joints[bone] - Joints[parentBone]));
            return parent * local;
        }

        private static void AddArm(Stance stance, Matrix4x4 hands, int upper, int hand, int elbow, int wrist, int grip, int side)
        {
            Vector3 goal = hands.MultiplyPoint3x4(stance[hand]);
            Vector3 hint = hands.MultiplyVector(stance[elbow]).normalized;
            BendLimb(Bones[Chest], Chest, upper, goal, hint, UpperArmM, ForearmM, -1);
            float bend = stance.Values[grip];
            Bones[upper + 2] = Attach(Bones[upper + 1], upper + 1, upper + 2, stance[wrist]);
            Bones[upper + 3] = Attach(Bones[upper + 2], upper + 2, upper + 3, new Vector3(0, 0, side * FistBaseDeg * bend));
            Bones[upper + 4] = Attach(Bones[upper + 3], upper + 3, upper + 4, new Vector3(0, 0, side * FistTipDeg * bend));
        }

        private static void AddLeg(Stance stance, int thigh, int foot, int knee, int footTurn)
        {
            Vector3 ankle = BendLimb(Bones[Pelvis], Pelvis, thigh, stance[foot], stance[knee], LegM / 2, LegM / 2, 1);
            Matrix4x4 sole = Rotation(stance[footTurn]);
            sole.SetColumn(3, WithOne(ankle));
            Bones[thigh + 2] = sole;
        }

        /// <summary>
        /// Ręka albo noga z dwóch kości: dłoń lub kostka trafia w podany punkt, a zgięcie wystaje w podaną stronę.
        /// <paramref name="front"/> mówi, w którą stronę zgina się staw: kolano do przodu, łokieć do tyłu.
        /// </summary>
        private static Vector3 BendLimb(Matrix4x4 parent, int parentBone, int upper, Vector3 target, Vector3 hint, float upperM, float lowerM, int front)
        {
            Vector3 start = parent.MultiplyPoint3x4(Joints[upper] - Joints[parentBone]);
            Vector3 along = target - start;
            float distance = Mathf.Min(upperM + lowerM - 0.002f, Mathf.Max(Mathf.Abs(upperM - lowerM) + 0.02f, along.magnitude));
            along.Normalize();
            Vector3 aside = (hint - Vector3.Dot(hint, along) * along).normalized;
            // Trójkąt o znanych bokach: rzut zgięcia na prostą od stawu do celu.
            float forward = (upperM * upperM - lowerM * lowerM + distance * distance) / (2 * distance);
            float outward = Mathf.Sqrt(Mathf.Max(0, upperM * upperM - forward * forward));
            Vector3 bend = start + along * forward + aside * outward;
            Vector3 end = start + along * distance;
            Bones[upper] = BoneBetween(start, bend, hint, front);
            Bones[upper + 1] = BoneBetween(bend, end, hint, front);
            return end;
        }

        private static Matrix4x4 BoneBetween(Vector3 from, Vector3 to, Vector3 hint, int front)
        {
            Vector3 up = (from - to).normalized;
            Vector3 ahead = (hint - Vector3.Dot(hint, up) * up).normalized * front;
            // Iloczyn wektorowy ma te same składowe w obu układach, więc macierz zostaje prawoskrętna.
            Vector3 across = Vector3.Cross(up, ahead);
            var m = Matrix4x4.identity;
            m.SetColumn(0, across);
            m.SetColumn(1, up);
            m.SetColumn(2, ahead);
            m.SetColumn(3, WithOne(from));
            return m;
        }

        private static Vector4 WithOne(Vector3 v) => new Vector4(v.x, v.y, v.z, 1);
    }
}
