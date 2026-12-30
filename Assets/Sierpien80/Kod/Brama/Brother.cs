using UnityEngine;

namespace Sierpien80
{
    /// <summary>Brat Jan: wychodzi z głębi stoczni, macha, sięga przez kratę i zabiera paczkę.</summary>
    public sealed class Brother
    {
        /// <summary>Idzie szybko, bo ktoś na niego czeka.</summary>
        private static readonly Gait Hurried = new Gait(1.54f, 1.1f, 4, 1.05f);

        /// <summary>Wychodzi z głębi stoczni już w marszu.</summary>
        private const float AlreadyWalksS = 1;

        /// <summary>Zauważa gracza i macha mu w drodze, od tej do tej sekundy.</summary>
        private const float WavesFromS = 0.7f;
        private const float WavesToS = 3.6f;

        /// <summary>Paczka dociera do jego dłoni, palce się na niej zamykają i dopiero wtedy przyciąga ją do siebie.</summary>
        private const float GrabsS = 0.35f;
        private const float DrawsInS = 0.6f;

        /// <summary>Tyle patrzy na paczkę, zanim znów podniesie wzrok, i wtedy kiwa głową.</summary>
        private const float LooksUpS = 1.1f;
        private const float NodFromS = 1.7f;
        private const float NodToS = 2.4f;
        private const float NodM = 0.45f;

        /// <summary>Gdy paczka jest blisko, dłoń wychodzi jej naprzeciw, ale tylko o tyle.</summary>
        private const float MeetsWithinM = 0.75f;
        private const float MeetsAsideM = 0.16f;
        private const float MeetsDownM = 0.2f;
        private const float MeetsUpM = 0.14f;
        private const float MeetsAheadM = 0.08f;
        private const float PalmBelowM = 0.075f;
        private const float ReachS = 0.5f;

        private readonly Crowd crowd;
        private readonly Actor actor;
        private readonly Walk walk;
        private readonly GateSpace space;
        private float? walkedS;
        private bool isWaving;
        private bool isAtBars;

        /// <summary>Od ilu sekund ma paczkę.</summary>
        private float? tookS;

        public Brother(Crowd crowd, MoveLibrary moves, int person, Json plan, GateSpace space)
        {
            this.crowd = crowd;
            this.space = space;
            Json route = plan["droga"];
            var from = new Vector2(route[0][0].Number, route[0][1].Number);
            var via = new Vector2(route[1][0].Number, route[1][1].Number);
            walk = new Walk(new Journey { From = from, Via = via, To = space.BrotherPlace, Facing = Curves.Towards(from, via), PaceMS = plan["tempo_m_s"].Number });
            actor = new Actor(crowd, moves, person, new Placement(from.x, from.y, 0), "stoi") { IsVisible = false };
        }

        /// <summary>Czy stoi przy kracie i wyciąga rękę.</summary>
        public bool IsReaching => isAtBars && tookS == null && actor.IsSettled;

        /// <summary>Czy paczka jest już widoczna w jego dłoni, więc ta z dłoni gracza może zniknąć.</summary>
        public bool ShowsParcel => actor.Holds;

        /// <summary>Brat pojawia się w głębi stoczni i idzie do kraty.</summary>
        public void Approach()
        {
            walkedS ??= AlreadyWalksS;
            actor.IsVisible = true;
        }

        public void TakeParcel() => tookS ??= 0;

        public void Highlight(float strength) => crowd.Highlight(actor.Person, strength);

        /// <summary>Czy brat dosięgnie paczki, która jest w tym miejscu. Wystarczy wsunąć ją między pręty albo położyć na dłoni.</summary>
        public bool CanReach(Vector3 parcel)
        {
            Vector3 hand = space.Handover;
            bool isBetweenBars = parcel.z < space.GateZ + 0.12f && Mathf.Abs(parcel.x - hand.x) < 0.55f && parcel.y > 0.4f && parcel.y < 1.9f;
            return isBetweenBars || Vector3.Distance(parcel, hand) < 0.2f;
        }

        /// <param name="parcel">środek paczki, którą trzyma gracz</param>
        public void Update(float deltaS, Vector3 playersEyes, Vector3 parcel)
        {
            if (walkedS.HasValue)
            {
                actor.LookAt(playersEyes);
                if (!isAtBars)
                {
                    walkedS += deltaS;
                    StepTowardsBars(walkedS.Value);
                }
                else if (tookS == null)
                {
                    MeetParcel(parcel);
                }
                else
                {
                    tookS += deltaS;
                    DrawParcelIn(tookS.Value, playersEyes);
                }
            }
            actor.Update(deltaS);
        }

        private void StepTowardsBars(float timeS)
        {
            Stride stride = walk.At(timeS);
            float sinceS = timeS - AlreadyWalksS;
            bool shouldWave = sinceS > WavesFromS && sinceS < WavesToS;
            if (shouldWave != isWaving)
            {
                actor.GestureWith(shouldWave ? "macha" : null);
                isWaving = shouldWave;
            }
            if (stride.Settled >= 1 && stride.Pace <= 0)
            {
                isAtBars = true;
                actor.Perform("siega");
            }
            else
            {
                actor.WalkTo(stride, Hurried);
            }
        }

        /// <summary>Dłoń podąża za paczką, którą gracz podsuwa do kraty.</summary>
        private void MeetParcel(Vector3 parcel)
        {
            Vector3 hand = space.Handover;
            Vector3 away = parcel - hand;
            if (away.magnitude < MeetsWithinM)
            {
                actor.RightHand.Reach(
                    hand + new Vector3(Mathf.Clamp(away.x, -MeetsAsideM, MeetsAsideM), Mathf.Clamp(away.y, -MeetsDownM, MeetsUpM) - PalmBelowM, Mathf.Clamp(away.z, 0, MeetsAheadM) - 0.04f),
                    ReachS);
            }
            else
            {
                actor.RightHand.Release(ReachS);
            }
        }

        private void DrawParcelIn(float timeS, Vector3 playersEyes)
        {
            actor.RightHand.Release(GrabsS);
            actor.Holds = timeS > GrabsS;
            if (timeS > DrawsInS)
            {
                actor.Perform("trzyma_paczke");
            }
            float middle = Curves.Mix(NodFromS, NodToS, 0.45f);
            float nod = Curves.Smooth(NodFromS, middle, timeS) * (1 - Curves.Smooth(middle, NodToS, timeS));
            actor.LookAt(timeS < LooksUpS ? space.Handover : playersEyes + Vector3.down * (NodM * nod));
        }
    }
}
