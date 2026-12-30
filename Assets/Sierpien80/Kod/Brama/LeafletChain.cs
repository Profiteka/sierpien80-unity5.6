using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Plik kartek z komunikatami idzie z rąk do rąk: od stoczniowca, między prętami bramy, w głąb tłumu.
    /// Każdy bierze jedną kartkę i podaje resztę sąsiadowi. Przez chwilę plik trzymają obie osoby, więc nigdy nie
    /// przeskakuje między dłońmi.
    /// </summary>
    public sealed class LeafletChain
    {
        /// <summary>Tyle ma pierwszy odbiorca, żeby puścić kratę i się odwrócić.</summary>
        private const float LeadS = 0.7f;

        // Przebieg jednego podania w sekundach od chwili, w której dający wyciąga rękę.
        private const float ReceiverReachesS = 0.2f;
        private const float BothHoldS = 1.05f;
        private const float GiverLetsGoS = 1.25f;
        private const float ReceiverTurnsS = 1.4f;

        /// <summary>Plik jest już przy piersi, więc kartka odbiorcy może się pojawić schowana w środku.</summary>
        private const float IsDrawnInS = 1.95f;
        private const float NextS = 2.05f;
        private const float ReachS = 0.85f;
        private const float DrawInS = 0.75f;

        /// <summary>Tak daleko od środka pliku chwyta go każda z dwóch dłoni.</summary>
        private const float GripM = 0.085f;
        private const float PassAheadM = 0.47f;
        private const float PassHeightM = 1.2f;

        /// <summary>Nikt nie obraca się do sąsiada zupełnie przodem. Tę część obrotu zostawia barkom i głowie.</summary>
        private const float LeftToShoulders = 0.3f;
        private const float FaceM = 1.56f;

        /// <summary>Plik względem prawej dłoni: przy piersi i w chwili podawania. Podawany jest przechylony, więc gracz widzi kartki.</summary>
        private static readonly Vector3 AtChest = new Vector3(0.085f, 0.02f, 0.05f);
        private const float AtChestPitchDeg = -16;
        private static readonly Vector3 Passed = new Vector3(0, 0.012f, GripM);
        private const float PassedRollDeg = 38;

        private readonly Crowd crowd;
        private readonly IReadOnlyList<Actor> people;

        /// <summary>Plik jest osobną postacią bez ciała.</summary>
        private readonly int stack;
        private readonly float[] stackPose = new float[Skeleton.FloatsPerPose];
        private readonly List<(float AtS, Action Act)> script = new List<(float, Action)>();
        private float? clockS;
        private int done;
        private int holder;

        /// <summary>Czy trzymający oddaje plik następnej osobie, czy dopiero go zabrał poprzedniej.</summary>
        private bool isGiving = true;

        /// <summary>Od ilu sekund plik trzymają dwie osoby.</summary>
        private float? sharedS;
        private Vector3? passedAt;

        public LeafletChain(Crowd crowd, IReadOnlyList<Actor> people, int stack)
        {
            this.crowd = crowd;
            this.people = people;
            this.stack = stack;
            people[0].Holds = true;
            people[0].TurnTo(AlmostFacing(people[0], people[1]));
            for (int i = 0; i + 1 < people.Count; i++)
            {
                AddPassing(i);
            }
        }

        /// <summary>Czy kartki są w drodze albo już ją skończyły.</summary>
        public bool IsPassing => clockS.HasValue;

        public void Start()
        {
            if (clockS.HasValue)
            {
                return;
            }
            clockS = -LeadS;
            people[1].TurnTo(AlmostFacing(people[1], people[0]));
            people[1].LookAt(FaceOf(people[0]));
            people[0].LookAt(FaceOf(people[1]));
        }

        /// <summary>Kieruje ludźmi. Wywołuj przed ich ruchem. Zwraca miejsce, w którym plik właśnie zmienił właściciela.</summary>
        public Vector3? Direct(float deltaS)
        {
            passedAt = null;
            if (clockS.HasValue)
            {
                clockS += deltaS;
                sharedS += deltaS;
                while (done < script.Count && script[done].AtS <= clockS)
                {
                    script[done++].Act();
                }
            }
            return passedAt;
        }

        /// <summary>Kładzie plik w dłoniach. Wywołuj po ruchu ludzi.</summary>
        public void Update()
        {
            Actor before = holder > 0 ? people[holder - 1] : null;
            Actor now = people[holder];
            Actor after = holder + 1 < people.Count ? people[holder + 1] : null;
            (Vector3 place, Quaternion turn) = HoldOf(now, (isGiving ? after : before) ?? before ?? after, isGiving);
            if (sharedS.HasValue && after != null)
            {
                (Vector3 nextPlace, Quaternion nextTurn) = HoldOf(after, now, false);
                float share = Curves.Smooth(0, GiverLetsGoS - BothHoldS, sharedS.Value);
                place = Vector3.Lerp(place, nextPlace, share);
                turn = Quaternion.Slerp(turn, SameSheet(nextTurn, turn), share);
            }
            Skeleton.WriteProp(Matrix4x4.TRS(place, turn, Vector3.one), stackPose, 0);
            crowd.Place(stack, 0, 0, 0, 0, now.IsVisible ? 1 : 0);
            crowd.Act(stack, stackPose, 0, 0);
        }

        /// <summary>Kolejne chwile jednego podania.</summary>
        private void AddPassing(int index)
        {
            Actor giver = people[index];
            Actor receiver = people[index + 1];
            Actor following = index + 2 < people.Count ? people[index + 2] : null;
            Vector3 between = Vector3.Lerp(ChestOf(giver), ChestOf(receiver), 0.5f);
            Vector3 GripOf(Actor person) => Vector3.LerpUnclamped(between, ChestOf(person), GripM / PassAheadM);
            float startS = index * NextS;
            script.Add((startS, () =>
            {
                isGiving = true;
                giver.Perform("podaje_kartki");
                giver.RightHand.Reach(GripOf(giver), ReachS);
                giver.LookAt(FaceOf(receiver));
                if (following != null)
                {
                    following.TurnTo(AlmostFacing(following, receiver));
                    following.LookAt(between);
                }
            }));
            script.Add((startS + ReceiverReachesS, () =>
            {
                receiver.Perform("siega_po_kartki");
                receiver.RightHand.Reach(GripOf(receiver), ReachS);
                receiver.LookAt(between);
            }));
            script.Add((startS + BothHoldS, () =>
            {
                receiver.Perform("trzyma_kartki");
                giver.LookAt(between);
                sharedS = 0;
                passedAt = between;
            }));
            script.Add((startS + GiverLetsGoS, () =>
            {
                holder = index + 1;
                isGiving = false;
                sharedS = null;
                giver.Perform("czyta_kartke");
                giver.RightHand.Release(DrawInS);
                giver.LookAt(null);
                receiver.RightHand.Release(DrawInS);
            }));
            script.Add((startS + ReceiverTurnsS, () =>
            {
                // Ostatnia osoba zostaje z resztą pliku i na nią patrzy.
                receiver.TurnTo(following != null ? AlmostFacing(receiver, following) : receiver.Facing);
                receiver.LookAt(following != null ? FaceOf(following) : (Vector3?)null);
            }));
            script.Add((startS + IsDrawnInS, () => receiver.Holds = true));
        }

        private static Vector3 ChestOf(Actor person) => new Vector3(person.Place.x, PassHeightM, person.Place.y);

        private static Vector3 FaceOf(Actor person) => new Vector3(person.Place.x, FaceM, person.Place.y);

        private static float AlmostFacing(Actor person, Actor other) => Curves.TurnBetween(Curves.Towards(person.Place, other.Place), person.Facing, LeftToShoulders);

        /// <summary>
        /// Plik w prawej dłoni tej osoby. Im dalej sięga ona w stronę drugiej, tym bardziej plik jest już ułożony do podania.
        /// Liczy w układzie treści, a wzory na obroty są w obu układach te same.
        /// </summary>
        private static (Vector3 Place, Quaternion Turn) HoldOf(Actor person, Actor other, bool isGiver)
        {
            float share = person.RightHand.Strength;
            float facing = Curves.TurnBetween(person.Facing, Curves.Towards(person.Place, other.Place), share);
            Vector3 palm = person.RightPalm;
            var around = new Placement(palm.x, palm.z, facing, 1, palm.y);
            // Obie osoby widzą ten sam przechył z przeciwnych stron.
            float roll = (isGiver ? 1 : -1) * PassedRollDeg * share;
            Matrix4x4 turn = Skeleton.Rotation(new Vector3(Curves.Mix(AtChestPitchDeg, 0, share), facing * Mathf.Rad2Deg, roll));
            return (around.ToWorld(Vector3.LerpUnclamped(AtChest, Passed, share)), turn.rotation);
        }

        /// <summary>Plik wygląda tak samo po obrocie o pół koła, więc z dwóch obrotów wybieramy ten, do którego jest bliżej.</summary>
        private static Quaternion SameSheet(Quaternion turn, Quaternion near)
        {
            Quaternion turned = turn * new Quaternion(0, 1, 0, 0);
            return Quaternion.Angle(turned, near) < Quaternion.Angle(turn, near) ? turned : turn;
        }
    }
}
