using UnityEngine;

namespace Sierpien80
{
    /// <summary>Spojrzenie aktora na wybrane miejsce w scenie, na przykład na gracza albo na czyjeś dłonie.</summary>
    public sealed class Gaze
    {
        private const float EyesM = 1.62f;

        /// <summary>Dalej głowa już się nie obróci. Resztę musi zrobić tułów albo nogi.</summary>
        private const float LimitYawDeg = 70;
        private const float LimitUpDeg = -32;
        private const float LimitDownDeg = 30;

        /// <summary>Niżej człowiek patrzy głównie oczami: poniżej tego kąta głowa pochyla się już tylko o tę część.</summary>
        private const float LowersFromDeg = 14;
        private const float LowersShare = 0.45f;

        /// <summary>Tę część obrotu bierze tułów, bo sama głowa obracałaby się jak u lalki.</summary>
        private const float ChestShare = 0.22f;

        /// <summary>Szybkość spojrzenia. Głowa rusza i zatrzymuje się łagodnie, a cały zwrot trwa ok. pół sekundy.</summary>
        private const float Quickness = 8.5f;

        /// <summary>Punkt, na który patrzy. Bez niego głowa robi to, co opisuje ruch.</summary>
        public Vector3? Target;

        private Spring yaw;
        private Spring pitch;
        private Spring strength;

        /// <summary>Czy głowa jest już tylko w rękach ruchu.</summary>
        public bool IsResting => Target == null && strength.Value < 0.01f;

        public void Update(float deltaS, in Placement placement)
        {
            if (IsResting)
            {
                return;
            }
            strength.Update(Target.HasValue ? 1 : 0, deltaS);
            if (!Target.HasValue)
            {
                return;
            }
            Vector3 target = Target.Value;
            float dx = target.x - placement.X;
            float dz = target.z - placement.Z;
            float turn = Curves.ShorterWay(Mathf.Atan2(dx, dz) - placement.Facing) * Mathf.Rad2Deg;
            float down = -Mathf.Atan2(target.y - placement.FloorM - EyesM * placement.Scale, Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
            yaw.Update(Mathf.Clamp(turn, -LimitYawDeg, LimitYawDeg), deltaS);
            float lowered = Mathf.Min(down, LowersFromDeg) + LowersShare * Mathf.Max(0, down - LowersFromDeg);
            pitch.Update(Mathf.Clamp(lowered, LimitUpDeg, LimitDownDeg), deltaS);
        }

        /// <summary>Obraca w pozie głowę i trochę też tułów w stronę celu.</summary>
        public void ApplyTo(Stance stance)
        {
            if (IsResting)
            {
                return;
            }
            float share = strength.Value;
            float[] v = stance.Values;
            float twist = yaw.Value * ChestShare * share;
            float leaning = v[Stance.ChestTurn] + v[Stance.HipsTurn];
            float turned = v[Stance.ChestTurn + 1] + v[Stance.HipsTurn + 1] + twist;
            v[Stance.ChestTurn + 1] += twist;
            v[Stance.HeadTurn] = Curves.Mix(v[Stance.HeadTurn], pitch.Value - leaning, share);
            v[Stance.HeadTurn + 1] = Curves.Mix(v[Stance.HeadTurn + 1], yaw.Value - turned, share);
            v[Stance.HeadTurn + 2] = Curves.Mix(v[Stance.HeadTurn + 2], 0.04f * yaw.Value, share);
        }

        /// <summary>Wartość, która dogania cel jak na sprężynie: bez szarpnięć i bez przelatywania poza niego.</summary>
        private struct Spring
        {
            public float Value;
            private float speed;

            public void Update(float target, float deltaS)
            {
                float pull = Quickness * Quickness * (target - Value) - 2 * Quickness * speed;
                speed += pull * deltaS;
                Value += speed * deltaS;
            }
        }
    }
}
