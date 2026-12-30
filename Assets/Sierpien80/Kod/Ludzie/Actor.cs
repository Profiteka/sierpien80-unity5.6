using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Osoba, która reaguje na gracza i na innych: płynnie zmienia ruchy, obraca się krokami, patrzy na wybrane
    /// miejsce i sięga dłonią do podanego punktu. Jej pozę liczy procesor, ale tylko wtedy, gdy coś się dzieje.
    /// </summary>
    public sealed class Actor
    {
        /// <summary>Obrót całego ciała: najszybciej, jak szybko się rozpędza i jak łagodnie dochodzi do celu.</summary>
        private const float TurnRadS = 2;
        private const float TurnRadS2 = 8;
        private const float TurnEase = 4.5f;
        private const float SettledRad = 0.02f;

        /// <summary>Kto przez chwilę niczego nie zmienia, wraca do ruchu z biblioteki i przestaje zajmować procesor.</summary>
        private const float RestAfterS = 0.5f;
        private const float RestLastsS = 0.6f;

        /// <summary>Dłoń po drodze do celu lekko się unosi.</summary>
        private const float ArcM = 0.05f;

        public readonly int Person;
        public readonly HandGuide LeftHand = new HandGuide();
        public readonly HandGuide RightHand = new HandGuide();
        public bool IsVisible = true;

        /// <summary>Czy trzyma swoją rzecz: kartkę, paczkę albo kwiaty.</summary>
        public bool Holds;

        private readonly Crowd crowd;
        private readonly MoveLibrary moves;
        private readonly Acting acting;
        private readonly Gaze gaze = new Gaze();
        private readonly Footsteps steps = new Footsteps();
        private readonly Stance stance = new Stance();
        private readonly float[] pose = new float[Skeleton.FloatsPerPose];
        private Placement placement;
        private float wantedFacing;
        private float turnRadS;
        private bool isWalking;

        /// <summary>Od 0 do 1: jak bardzo rządzi już ruch z biblioteki.</summary>
        private float rest = 1;
        private float calmS;

        /// <param name="offset">od 0 do 1, żeby osoby o tym samym ruchu nie poruszały się równo</param>
        public Actor(Crowd crowd, MoveLibrary moves, int person, Placement placement, string move, float offset = 0)
        {
            this.crowd = crowd;
            this.moves = moves;
            Person = person;
            this.placement = placement;
            Move first = moves[move];
            acting = new Acting(moves, first, offset, gaze);
            Holds = first.ShowsProp;
            wantedFacing = placement.Facing;
        }

        /// <summary>Miejsce, w którym stoi.</summary>
        public Vector2 Place => new Vector2(placement.X, placement.Z);
        public float Facing => placement.Facing;

        /// <summary>Czy skończył się obracać i jest już cały w wybranym ruchu.</summary>
        public bool IsSettled => acting.IsSteady && !IsTurning && steps.AreStill;

        private float MissingTurn => Curves.ShorterWay(wantedFacing - placement.Facing);
        private bool IsTurning => Mathf.Abs(MissingTurn) > SettledRad || Mathf.Abs(turnRadS) > SettledRad;

        /// <summary>Czy pozę musi teraz liczyć procesor.</summary>
        private bool IsBusy => isWalking || !IsSettled || !gaze.IsResting || !LeftHand.IsFree || !RightHand.IsFree || Holds != acting.Move.ShowsProp;

        public void Perform(string move) => acting.Perform(moves[move]);

        /// <summary>Prawa ręka wykonuje osobny ruch, a reszta ciała robi dalej swoje. Brak nazwy kończy gest.</summary>
        public void GestureWith(string move) => acting.GestureWith(move == null ? null : moves[move]);

        public void TurnTo(float facing) => wantedFacing = facing;

        /// <summary>Patrzy na punkt w scenie. Brak punktu oddaje głowę ruchowi.</summary>
        public void LookAt(Vector3? target) => gaze.Target = target;

        /// <summary>Idzie. Wywołuj w każdej klatce drogi, przed <see cref="Update"/>.</summary>
        public void WalkTo(in Stride stride, in Gait gait)
        {
            placement.X = stride.X;
            placement.Z = stride.Z;
            placement.Facing = stride.Facing;
            wantedFacing = stride.Facing;
            acting.StepAlong(stride, gait);
            isWalking = true;
        }

        /// <summary>Środek dłoni w scenie po ostatnim <see cref="Update"/>. Działa, dopóki pozę liczy procesor.</summary>
        public Vector3 LeftPalm => placement.ToWorld(Skeleton.PointOn(pose, 0, Skeleton.ArmL + 2, Skeleton.PalmL));
        public Vector3 RightPalm => placement.ToWorld(Skeleton.PointOn(pose, 0, Skeleton.ArmR + 2, Skeleton.PalmR));

        public void Update(float deltaS)
        {
            Settle(deltaS);
            acting.Update(deltaS);
            gaze.Update(deltaS, placement);
            Turn(deltaS);
            crowd.Place(Person, placement.X, placement.FloorM, placement.Z, placement.Facing, IsVisible ? placement.Scale : 0);
            float fromLibrary = acting.Move != null ? moves.At(acting.Move, acting.Phase) : 0;
            if (rest >= 1)
            {
                crowd.Move(Person, fromLibrary, fromLibrary, 0);
                return;
            }
            acting.Write(stance);
            stance.Values[Stance.PropScale] = Holds ? 1 : 0;
            GuideHands(deltaS);
            if (isWalking)
            {
                steps.Follow(stance, placement);
            }
            else
            {
                steps.Update(deltaS, stance, placement, turnRadS);
            }
            isWalking = false;
            Skeleton.WritePose(stance, pose, 0);
            crowd.Act(Person, pose, fromLibrary, acting.Move != null ? Curves.Smooth(0, 1, rest) : 0);
        }

        /// <summary>Przechodzi między pozą liczoną przez procesor a ruchem z biblioteki. Ruszający zaczyna od pozy, którą już widać.</summary>
        private void Settle(float deltaS)
        {
            calmS = IsBusy ? 0 : calmS + deltaS;
            if (rest >= 1 && calmS == 0)
            {
                acting.Write(stance);
                steps.Follow(stance, placement);
                rest = 0;
            }
            else if (rest < 1)
            {
                rest = Mathf.Clamp01(rest + (calmS > RestAfterS ? 1 : -1) * deltaS / RestLastsS);
            }
        }

        private void Turn(float deltaS)
        {
            float wanted = Mathf.Clamp(MissingTurn * TurnEase, -TurnRadS, TurnRadS);
            turnRadS += Mathf.Clamp(wanted - turnRadS, -TurnRadS2 * deltaS, TurnRadS2 * deltaS);
            placement.Facing += turnRadS * deltaS;
        }

        /// <summary>Prowadzi dłonie do wskazanych miejsc. Resztę ręki dopasowuje szkielet.</summary>
        private void GuideHands(float deltaS)
        {
            if (LeftHand.IsFree && RightHand.IsFree)
            {
                return;
            }
            Matrix4x4 toGround = stance.AreHandsOnGround ? Matrix4x4.identity : Skeleton.ChestFrame(stance);
            Matrix4x4 back = toGround.inverse;
            Guide(LeftHand, Stance.HandL, deltaS, toGround, back);
            Guide(RightHand, Stance.HandR, deltaS, toGround, back);
        }

        private void Guide(HandGuide hand, int part, float deltaS, in Matrix4x4 toGround, in Matrix4x4 back)
        {
            hand.Update(deltaS);
            if (hand.IsFree)
            {
                return;
            }
            float strength = hand.Strength;
            Vector3 point = Vector3.LerpUnclamped(toGround.MultiplyPoint3x4(stance[part]), placement.ToLocal(hand.Target), strength);
            point.y += ArcM * Mathf.Sin(Mathf.PI * strength);
            stance[part] = back.MultiplyPoint3x4(point);
        }
    }
}
