using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Promienie z obu dłoni, którymi gracz wskazuje ludzi i wybiera ich spustem.</summary>
    public sealed class PersonPointer
    {
        /// <summary>Długość promienia, który w nikogo nie celuje.</summary>
        private const float IdleReachM = 3;

        /// <summary>Osoba jako cel: pionowy odcinek od kolan do dymku nad głową i połowa szerokości ciała.</summary>
        private const float KneesM = 0.4f;
        private const float TopM = 2.2f;
        private const float BodyRadiusM = 0.24f;
        /// <summary>O tyle stopni można chybić. Dłoń zawsze trochę drży, a dalsza osoba jest mała.</summary>
        private const float MostMissedDeg = 4;

        private readonly PlayerRig rig;
        private readonly IReadOnlyList<Speaker> people;
        private readonly Beam[] beams = new Beam[2];
        private readonly int[] targets = { -1, -1 };

        public PersonPointer(Transform parent, PlayerRig rig, IReadOnlyList<Speaker> people)
        {
            this.rig = rig;
            this.people = people;
            for (int i = 0; i < beams.Length; i++)
            {
                beams[i] = new Beam(parent);
            }
        }

        /// <summary>Czy ta dłoń celuje teraz w kogoś. Jej spust należy wtedy do rozmowy.</summary>
        public bool IsAiming(Hand hand) => targets[(int)hand.Side] >= 0;

        public bool IsAimedAt(int person) => targets[0] == person || targets[1] == person;

        /// <param name="isOpen">Czy w tej chwili można pytać ludzi.</param>
        /// <param name="busyHand">Dłoń z paczką: jej promień widać tylko wtedy, gdy w kogoś celuje.</param>
        /// <returns>Numer osoby wybranej spustem albo <c>null</c>.</returns>
        public int? Update(bool isOpen, Side busyHand)
        {
            int? chosen = null;
            foreach (Hand hand in rig.Hands)
            {
                int side = (int)hand.Side;
                bool isUsed = isOpen && hand.IsTracked;
                Vector3 point = hand.Aim.GetPoint(IdleReachM);
                int target = isUsed ? AimAt(hand.Aim, ref point) : -1;
                if (target >= 0 && target != targets[side])
                {
                    hand.Pulse(Haptic.Hover);
                }
                targets[side] = target;
                if (target >= 0 && hand.WasTriggerPressed)
                {
                    chosen = target;
                    hand.Pulse(Haptic.Press);
                }
                beams[side].Show(isUsed && (target >= 0 || hand.Side != busyHand), hand.Aim.origin, point, target >= 0);
            }
            return chosen;
        }

        /// <summary>Wybiera osobę, w którą celuje promień: najbliższą z trafionych, a bez nich tę, od której chybił najmniej.</summary>
        private int AimAt(Ray ray, ref Vector3 point)
        {
            int best = -1;
            float bestMissed = Mathf.Tan(MostMissedDeg * Mathf.Deg2Rad);
            float bestReachM = float.PositiveInfinity;
            for (int person = 0; person < people.Count; person++)
            {
                Vector2 place = people[person].Place;
                var knees = new Vector3(place.x, KneesM, -place.y);
                Closest(ray, knees, TopM - KneesM, out float along, out Vector3 onBody);
                if (along < 0.05f)
                {
                    continue;
                }
                float missM = Vector3.Distance(ray.GetPoint(along), onBody);
                float missed = Mathf.Max(0, missM - BodyRadiusM) / along;
                if (missed < bestMissed || (Mathf.Approximately(missed, bestMissed) && best >= 0 && along < bestReachM))
                {
                    best = person;
                    bestMissed = missed;
                    bestReachM = along;
                    point = Vector3.Lerp(onBody, ray.origin, BodyRadiusM / along);
                }
            }
            return best;
        }

        /// <summary>Najbliższe sobie punkty promienia i pionowego odcinka.</summary>
        private static void Closest(Ray ray, Vector3 bottom, float heightM, out float along, out Vector3 onBody)
        {
            Vector3 way = ray.direction;
            Vector3 from = ray.origin - bottom;
            float slope = way.y;
            float across = 1 - slope * slope;
            float up = across < 1e-5f ? 0 : (from.y - slope * Vector3.Dot(way, from)) / across;
            up = Mathf.Clamp(up, 0, heightM);
            onBody = bottom + Vector3.up * up;
            along = Mathf.Max(0, Vector3.Dot(way, onBody - ray.origin));
        }

        private sealed class Beam
        {
            private readonly GameObject root;
            private readonly Transform line;
            private readonly Transform tip;
            private readonly Material material;

            public Beam(Transform parent)
            {
                root = new GameObject("Promien");
                root.transform.SetParent(parent, false);
                material = Materials.Panel(Texture2D.whiteTexture, false, 6);
                line = Scenery.AddRenderer(root.transform, "Pasmo", Shapes.Tube(1, 0.0014f, 0.005f, 6), material).transform;
                tip = Scenery.AddRenderer(root.transform, "Koniec", Shapes.Sphere(0.018f, 8, 12), Materials.Unlit(Palette.Hint)).transform;
                root.SetActive(false);
            }

            /// <summary>Promień przeskakuje na osobę, w którą celuje, nawet gdy dłoń trochę chybia.</summary>
            public void Show(bool isVisible, Vector3 from, Vector3 to, bool isAimed)
            {
                root.SetActive(isVisible);
                if (!isVisible)
                {
                    return;
                }
                Vector3 way = to - from;
                root.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
                line.localScale = new Vector3(1, 1, way.magnitude);
                tip.localPosition = new Vector3(0, 0, way.magnitude);
                tip.gameObject.SetActive(isAimed);
                Color color = isAimed ? Palette.Hint : Palette.Ink;
                color.a = isAimed ? 0.85f : 0.5f;
                material.SetColor("_Tint", color);
            }
        }
    }
}
