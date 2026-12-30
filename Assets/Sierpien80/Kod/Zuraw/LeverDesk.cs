using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Dwie dźwignie na pulpitach. Każdą da się chwycić dowolną ręką, spustem albo przyciskiem
    /// pod środkowym palcem. Puszczona dźwignia wraca do środka i żuraw staje.
    /// </summary>
    public sealed class LeverDesk
    {
        /// <summary>Z tej odległości od gałki dłoń chwyta dźwignię bezpośrednio.</summary>
        private const float NearM = 0.15f;
        /// <summary>Dalej wystarczy wycelować w gałkę promieniem.</summary>
        private const float RayReachM = 1.6f;
        private const float RayMissM = 0.09f;

        private readonly LeverModel slew;
        private readonly LeverModel hoist;
        private readonly LeverModel[] levers;
        private readonly Hold[] holds = new Hold[2];
        private float clockS;

        public LeverDesk(Transform parent, DataFile data, Json scene)
        {
            Json cab = scene["kabina"];
            slew = new LeverModel(parent, data, cab["dzwignia_obrotu_m"].Numbers(), Vector3.left);
            hoist = new LeverModel(parent, data, cab["dzwignia_haka_m"].Numbers(), Vector3.back);
            levers = new[] { slew, hoist };
            AddSign(parent, "dzwignia/obrot", -1);
            AddSign(parent, "dzwignia/hak", 1);
        }

        /// <summary>Dłoń na gałce: gdzie jest i jak jest zwrócona, albo <c>null</c>, gdy ta ręka niczego nie trzyma.</summary>
        public Pose? HeldKnob(Side side) => holds[(int)side].Lever?.KnobPose(side);

        /// <summary>Czy dłoń jest tuż przy gałce i zaraz ją chwyci.</summary>
        public bool IsReaching(Side side) => holds[(int)side].IsNear;

        /// <summary>Miejsce gałki w świecie Unity, dla próby bez gogli.</summary>
        public Vector3 KnobOf(Lever lever) => (lever == Lever.Slew ? slew : hoist).KnobPosition;

        /// <param name="hint">Ruch, który trzeba pokazać graczowi.</param>
        /// <param name="help">Ruch narzucony przez pomoc sceny albo <c>null</c>, gdy steruje gracz.</param>
        /// <returns>Biegi obu dźwigni.</returns>
        public CraneCommand Update(float deltaS, PlayerRig rig, CraneCommand hint, CraneCommand? help)
        {
            clockS += deltaS;
            slew.IsReachable = hoist.IsReachable = false;
            foreach (Hand hand in rig.Hands)
            {
                if (help.HasValue)
                {
                    holds[(int)hand.Side] = default;
                }
                else
                {
                    UpdateHand(hand);
                }
            }
            MoveLever(rig, slew, deltaS, help?.Slew);
            MoveLever(rig, hoist, deltaS, help?.Hoist);
            slew.Paint(hint.Slew, clockS);
            hoist.Paint(hint.Hoist, clockS);
            return new CraneCommand(slew.Gear, hoist.Gear);
        }

        private void UpdateHand(Hand hand)
        {
            ref Hold hold = ref holds[(int)hand.Side];
            hold.IsNear = false;
            if (hold.Lever != null)
            {
                if (!hand.IsGripping)
                {
                    hold = default;
                }
                return;
            }
            LeverModel lever = hand.IsTracked ? System.Array.Find(levers, candidate => CanReach(hand, candidate)) : null;
            if (lever == null || HolderOf(lever) != null)
            {
                return;
            }
            lever.IsReachable = true;
            hold.IsNear = Vector3.Distance(hand.Position, lever.KnobPosition) < NearM;
            if (!lever.WasReachable)
            {
                hand.Pulse(Haptic.Hover);
            }
            // Początkujący często ściskają spust, zanim dosięgną dźwigni. To też jest chwyt.
            if (hand.WasGripped || (hand.IsGripping && hold.IsNear))
            {
                hold.Lever = lever;
                hold.From = hand.Position;
                hand.Pulse(Haptic.Press);
            }
        }

        private void MoveLever(PlayerRig rig, LeverModel lever, float deltaS, int? forced)
        {
            lever.WasReachable = lever.IsReachable;
            Side? holder = HolderOf(lever);
            if (forced.HasValue)
            {
                lever.Follow(forced.Value / 2f, deltaS);
                lever.Gear = forced.Value;
            }
            else if (holder.HasValue)
            {
                Hand hand = rig.Hands[(int)holder.Value];
                lever.Follow(lever.Travel(hand.Position - holds[(int)holder.Value].From), deltaS);
                if (lever.ShiftGear())
                {
                    hand.Pulse(Haptic.Gear);
                }
            }
            else
            {
                lever.Follow(0, deltaS);
                lever.Gear = 0;
            }
            lever.IsTaken = holder.HasValue;
        }

        private Side? HolderOf(LeverModel lever)
        {
            for (int side = 0; side < holds.Length; side++)
            {
                if (holds[side].Lever == lever)
                {
                    return (Side)side;
                }
            }
            return null;
        }

        private static bool CanReach(Hand hand, LeverModel lever)
        {
            Vector3 knob = lever.KnobPosition;
            if (Vector3.Distance(hand.Position, knob) < NearM)
            {
                return true;
            }
            Vector3 toKnob = knob - hand.Aim.origin;
            float along = Vector3.Dot(toKnob, hand.Aim.direction);
            return along > 0 && along < RayReachM && (toKnob - hand.Aim.direction * along).magnitude < RayMissM;
        }

        /// <summary>Tabliczka na wsporniku za dźwignią: nazwa i kierunki ruchu, zwrócona do gracza.</summary>
        private static void AddSign(Transform parent, string picture, int side)
        {
            var place = new Vector3(side * 0.72f, 0.92f, 0.42f);
            Transform sign = Pictures.AddPanel(parent, picture).transform;
            sign.localPosition = place;
            sign.localRotation = Quaternion.Euler(20, Mathf.Atan2(place.x, place.z) * Mathf.Rad2Deg, 0);
        }

        private struct Hold
        {
            public LeverModel Lever;
            /// <summary>Położenie dłoni w chwili chwytu. Liczy się przesunięcie od niego, a nie miejsce chwytu.</summary>
            public Vector3 From;
            public bool IsNear;
        }
    }

    /// <summary>Drążek z gałką i strzałka podpowiedzi.</summary>
    public sealed class LeverModel
    {
        public const float StickM = 0.2f;
        private const float KnobRadiusM = 0.038f;

        private const float MaxTiltDeg = 28.65f;
        /// <summary>Tyle trzeba przesunąć dłoń, żeby wychylić dźwignię do końca.</summary>
        private const float FullTravelM = 0.09f;
        private const float FollowSpeed = 18;
        /// <summary>Wychylenia, od których działa pierwszy i drugi bieg.</summary>
        private static readonly float[] GearSteps = { 0.25f, 0.75f };
        /// <summary>Zapas przy zmianie biegu w dół, żeby drżenie dłoni nie przełączało biegów.</summary>
        private const float GearSlack = 0.1f;

        private static readonly Color Idle = Palette.Parse("#33383b");
        private static readonly Color StickColor = Palette.Parse("#6f757a");
        private static readonly Color Hint = Palette.Parse("#f2a93b");
        private static readonly Color Reachable = Palette.Parse("#f6f1e7");
        private static readonly Color Held = Palette.Parse("#e8602c");

        public int Gear;
        public bool IsTaken;
        public bool IsReachable;
        public bool WasReachable;

        private readonly Transform root;
        private readonly Transform pivot;
        private readonly Transform knob;
        private readonly Transform arrow;
        private readonly Material knobMaterial;
        /// <summary>Kierunek dodatniego wychylenia w układzie Unity.</summary>
        private readonly Vector3 positive;
        private readonly Vector3 tiltAxis;
        private float tilt;

        public LeverModel(Transform parent, DataFile data, float[] place, Vector3 positive)
        {
            this.positive = positive;
            tiltAxis = Vector3.Cross(Vector3.up, positive);
            root = new GameObject("Dzwignia").transform;
            root.SetParent(parent, false);
            root.localPosition = Curves.ToUnity(new Vector3(place[0], place[1], place[2]));
            pivot = new GameObject("Os").transform;
            pivot.SetParent(root, false);
            Material stickMaterial = Materials.Near(Materials.Solid(Materials.SunShadow.Cab), 2, 0.3f);
            stickMaterial.SetColor("_Tint", StickColor);
            // Drążek ma środek w połowie długości, a obraca się na dolnym końcu.
            Scenery.AddRenderer(pivot, "drazek", Scenery.LoadMesh(data, "drazek"), stickMaterial).transform.localPosition = new Vector3(0, StickM / 2, 0);
            knobMaterial = Materials.Solid(Materials.SunShadow.Cab, 0.6f);
            knob = Scenery.AddRenderer(pivot, "galka", Shapes.Knob(KnobRadiusM, 20, 36), knobMaterial).transform;
            knob.localPosition = new Vector3(0, StickM, 0);
            Material sign = Materials.Unlit(Hint);
            arrow = Scenery.AddRenderer(root, "strzalka", Scenery.LoadMesh(data, "strzalka"), sign).transform;
            Paint(0, 0);
        }

        public Vector3 KnobPosition => knob.position;

        /// <summary>
        /// Chwyt gałki: pięść obejmuje ją z boku, kciukiem do góry, i przechyla się razem z drążkiem.
        /// Przedramię dochodzi od strony gracza.
        /// </summary>
        public Pose KnobPose(Side side)
        {
            float inwards = side == Side.Left ? 14 : -14;
            // Oś +Z dłoni biegnie przez pięść od małego palca do kciuka, a +Y od palców do nadgarstka.
            Quaternion grip = Quaternion.LookRotation(Vector3.up, Quaternion.Euler(0, inwards, 0) * Vector3.back);
            return new Pose(knob.position, pivot.rotation * grip);
        }

        /// <summary>Zamienia przesunięcie dłoni na wychylenie od −1 do 1.</summary>
        public float Travel(Vector3 movement) => Mathf.Clamp(Vector3.Dot(movement, positive) / FullTravelM, -1, 1);

        public void Follow(float target, float deltaS)
        {
            tilt += (target - tilt) * Mathf.Min(1, deltaS * FollowSpeed);
            pivot.localRotation = Quaternion.AngleAxis(tilt * MaxTiltDeg, tiltAxis);
        }

        /// <summary>Dobiera bieg do wychylenia. Zwraca <c>true</c>, gdy bieg się zmienił.</summary>
        public bool ShiftGear()
        {
            int previous = Gear;
            bool isSameSide = System.Math.Sign(tilt) == System.Math.Sign(previous);
            int reached = 0;
            for (int step = 0; step < GearSteps.Length; step++)
            {
                bool isEngaged = isSameSide && Mathf.Abs(previous) > step;
                if (Mathf.Abs(tilt) >= GearSteps[step] - (isEngaged ? GearSlack : 0))
                {
                    reached++;
                }
            }
            Gear = System.Math.Sign(tilt) * reached;
            return Gear != previous;
        }

        /// <summary>Kolor gałki i strzałka mówią, co się dzieje: podpowiedź, dłoń w zasięgu albo chwyt.</summary>
        public void Paint(int hint, float clockS)
        {
            bool isLit = IsTaken || IsReachable || hint != 0;
            Color color = IsTaken ? Held : IsReachable ? Reachable : hint != 0 ? Hint : Idle;
            knobMaterial.SetColor("_Tint", color);
            knobMaterial.SetFloat("_LightScale", isLit ? 2.1f : 1.3f);
            knob.localScale = Vector3.one * (IsReachable && !IsTaken ? 1.15f : 1);

            arrow.gameObject.SetActive(hint != 0);
            if (hint != 0)
            {
                Vector3 way = positive * System.Math.Sign(hint);
                arrow.localPosition = way * (0.06f + 0.02f * Mathf.Sin(clockS * Mathf.PI * 2)) + Vector3.up * (StickM + 0.09f);
                arrow.localRotation = Quaternion.LookRotation(Vector3.down, way);
            }
        }
    }
}
