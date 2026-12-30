using System;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Paczka z jedzeniem, którą gracz trzyma za sznurek. Lekko się buja i nie da się jej zgubić.</summary>
    public sealed class Parcel
    {
        /// <summary>Od dłoni do środka paczki, razem ze sznurkiem, za który trzyma ją gracz.</summary>
        private const float HangsM = 0.17f;
        /// <summary>Wahanie: jak mocno paczka wraca pod dłoń i jak szybko się uspokaja.</summary>
        private const float SwingPull = 70;
        private const float SwingCalm = 4.5f;
        private const float SwingTurn = 7;
        /// <summary>Gdy dłoń nagle znajdzie się dalej, gracz zmienił miejsce, więc paczka przenosi się razem z nim.</summary>
        private const float JumpM = 0.8f;
        /// <summary>Z takiej odległości druga dłoń może przejąć paczkę.</summary>
        private const float GraspM = 0.16f;
        /// <summary>Kontroler, którego nie widać tak długo, leży na stole. Paczka przechodzi wtedy do drugiej ręki.</summary>
        private const float LostHandS = 1.5f;
        private const float FlightS = 0.35f;
        /// <summary>Tyle najwyżej trwa jeden krok wahadła. Dłuższą klatkę liczymy w kilku krokach.</summary>
        private const float LongestStepS = 0.02f;

        private readonly PlayerRig rig;
        private readonly GameObject item;
        private readonly Material material;
        private Vector3 place;
        private Vector3 speed;
        private float turnDeg;
        private float lostS;
        private bool wasReachable;
        private bool hasHung;
        private (Vector3 From, Vector3 To, Quaternion Turn, float FlownS)? flight;

        public Parcel(Transform parent, DataFile data, PlayerRig rig)
        {
            this.rig = rig;
            material = Materials.Solid(Materials.SunShadow.None);
            item = Scenery.AddRenderer(parent, "paczka", Scenery.LoadMesh(data, "paczka"), material);
        }

        /// <summary>Dłoń, która trzyma paczkę.</summary>
        public Side HeldBy { get; private set; } = Side.Left;

        /// <summary>Czy paczka jest jeszcze w dłoni gracza.</summary>
        public bool IsHeld => IsVisible && flight == null;

        /// <summary>Środek paczki w układzie źródłowym sceny.</summary>
        public Vector3 InScene => Curves.ToUnity(place);

        public bool IsVisible
        {
            get => item.activeSelf;
            set => item.SetActive(value);
        }

        /// <summary>Paczka przelatuje z dłoni gracza w podane miejsce i już nie wraca. Miejsce w układzie źródłowym.</summary>
        public void Give(Vector3 to) => flight = (place, Curves.ToUnity(to), item.transform.rotation, 0);

        /// <param name="isFree">Czy spust tej dłoni nie służy teraz do czegoś innego.</param>
        public void Update(float deltaS, Func<Hand, bool> isFree)
        {
            if (flight != null)
            {
                Fly(deltaS);
            }
            else
            {
                ChangeHands(deltaS, isFree);
                int steps = Mathf.CeilToInt(deltaS / LongestStepS);
                for (int i = 0; i < steps; i++)
                {
                    Hang(deltaS / steps);
                }
            }
            item.transform.position = place;
        }

        private void ChangeHands(float deltaS, Func<Hand, bool> isFree)
        {
            Hand holder = rig.Hands[(int)HeldBy];
            Hand other = rig.Hands[1 - (int)HeldBy];
            lostS = holder.IsTracked ? 0 : lostS + deltaS;
            if (lostS > LostHandS && other.IsTracked)
            {
                HeldBy = other.Side;
                return;
            }
            bool isReachable = other.IsTracked && isFree(other) && Vector3.Distance(other.Position, place) < GraspM;
            if (isReachable && !wasReachable)
            {
                other.Pulse(Haptic.Hover);
            }
            wasReachable = isReachable;
            material.SetFloat("_LightScale", isReachable ? 1.6f : 1.15f);
            if (isReachable && other.WasGripped)
            {
                HeldBy = other.Side;
                other.Pulse(Haptic.Press);
            }
        }

        /// <summary>Paczka zwisa pod dłonią jak wahadło. Obraca się za nią trochę później, bo skręca się sznurek.</summary>
        private void Hang(float deltaS)
        {
            Hand hand = rig.Hands[(int)HeldBy];
            Vector3 grip = hand.Position;
            Vector3 pull = grip + Vector3.down * HangsM - place;
            Vector3 ahead = hand.Rotation * Vector3.forward;
            float handDeg = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            if (!hasHung || pull.magnitude > JumpM)
            {
                hasHung = true;
                place += pull;
                pull = Vector3.zero;
                speed = Vector3.zero;
                turnDeg = handDeg;
            }
            speed = (speed + pull * (SwingPull * deltaS)) * Mathf.Exp(-SwingCalm * deltaS);
            place += speed * deltaS;
            Vector3 line = (place - grip).normalized * HangsM;
            if (line == Vector3.zero)
            {
                line = Vector3.down * HangsM;
            }
            place = grip + line;
            turnDeg += Mathf.DeltaAngle(turnDeg, handDeg) * Mathf.Min(1, deltaS * SwingTurn);
            item.transform.rotation = Quaternion.FromToRotation(Vector3.up, -line.normalized) * Quaternion.Euler(0, turnDeg, 0);
        }

        private void Fly(float deltaS)
        {
            var path = flight.Value;
            path.FlownS += deltaS;
            flight = path;
            float share = Curves.Smooth(0, FlightS, path.FlownS);
            place = Vector3.Lerp(path.From, path.To, share);
            item.transform.rotation = Quaternion.Slerp(path.Turn, Quaternion.identity, share);
        }
    }
}
