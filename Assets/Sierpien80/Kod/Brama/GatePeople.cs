using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Wszyscy ludzie pod bramą. Rozmówcy, brat i podający kartki reagują, a reszta tłumu czeka, rozmawia i patrzy na bramę.</summary>
    public sealed class GatePeople
    {
        public readonly IReadOnlyList<Speaker> Speakers;
        public readonly Brother Brother;

        private readonly Crowd crowd;
        private readonly MoveLibrary moves;
        private readonly List<Actor> passers = new List<Actor>();
        private readonly LeafletChain leaflets;
        private readonly List<(int Person, Move Move, float Offset)> bystanders = new List<(int, Move, float)>();
        private float clockS;

        public GatePeople(Transform parent, PieceLibrary pieces, Json scene, GateSpace space)
        {
            Json people = scene["ludzie"];
            moves = new MoveLibrary(pieces.Data);
            Json chain = people["kartki"]["lancuch"];
            List<Json> arriving = chain.Where(link => link["x_m"].Exists).ToList();
            // Postacie są ponumerowane w tej kolejności, a po nich idą wszyscy, którzy tylko stoją.
            int brotherAt = people["rozmowcy"].Count;
            int passersAt = brotherAt + 1;
            int stackAt = passersAt + arriving.Count;
            int bystandersAt = stackAt + 1;
            Json plan = pieces.Data.Json("brama.plan");
            crowd = new Crowd(parent, "brama", pieces, moves, new CrowdOptions
            {
                Material = Materials.People(true),
                ShadowMaterial = Materials.PeopleContactShade(),
                HasContactShade = true,
                Actors = Enumerable.Range(0, bystandersAt).ToArray(),
                StandsAt = person => person < bystandersAt ? (Vector2?)null : new Vector2(plan[person - bystandersAt]["x"].Number, plan[person - bystandersAt]["z"].Number),
            });
            var speakers = new List<Speaker>();
            var byId = new Dictionary<string, Actor>();
            foreach (Json speaker in people["rozmowcy"])
            {
                speakers.Add(new Speaker(crowd, moves, speakers.Count, speaker, space));
                byId[speaker["id"].Text] = speakers[speakers.Count - 1].Actor;
            }
            Speakers = speakers;
            Brother = new Brother(crowd, moves, brotherAt, people["brat"], space);
            foreach (Json link in arriving)
            {
                float z = link["z_m"].Number;
                var place = new Placement(link["x_m"].Number, z, z < space.GateZ ? 0 : Mathf.PI);
                var passer = new Actor(crowd, moves, passersAt + passers.Count, place, link["ruch"].Text, passers.Count * 0.3f) { IsVisible = false };
                passers.Add(passer);
                byId[link["id"].Text] = passer;
            }
            leaflets = new LeafletChain(crowd, chain.Select(link => byId[link["id"].Text]).ToList(), stackAt);
            for (int i = 0; i < plan.Count; i++)
            {
                Json look = plan[i];
                crowd.Place(bystandersAt + i, look["x"].Number, 0, look["z"].Number, look["zwrot"].Number, look["wzrost"].Number);
                bystanders.Add((bystandersAt + i, moves[look["ruch"].Text], look["przesuniecie"].Number));
            }
        }

        /// <summary>Stoczniowiec za kratą, który stoi najbliżej środka bramy.</summary>
        public Speaker MiddleWorker => Speakers.Where(speaker => speaker.Kind == GateStory.Worker).OrderBy(speaker => Mathf.Abs(speaker.Place.x)).First();

        /// <summary>Miejsce, w którym kartki w tej klatce zmieniły właściciela.</summary>
        public Vector3? LeafletsPassedAt { get; private set; }

        /// <summary>Stawia na miejscach ludzi z kartkami. Wywołaj, gdy obraz jest ciemny.</summary>
        public void BringLeaflets() => passers.ForEach(passer => passer.IsVisible = true);

        /// <summary>Kartki zaczynają iść z rąk do rąk.</summary>
        public void PassLeaflets() => leaflets.Start();

        /// <param name="playersEyes">oczy gracza: patrzą na nie ci, którzy z nim rozmawiają</param>
        /// <param name="parcel">środek paczki w dłoni gracza</param>
        public void Update(float deltaS, Vector3 playersEyes, Vector3 parcel)
        {
            clockS += deltaS;
            foreach ((int person, Move move, float offset) in bystanders)
            {
                float at = moves.At(move, move.PhaseAt(clockS, offset));
                crowd.Move(person, at, at, 0);
            }
            LeafletsPassedAt = leaflets.Direct(deltaS);
            // Ludzie, którzy podają sobie kartki, patrzą na siebie, a nie na gracza.
            foreach (Speaker speaker in Speakers)
            {
                speaker.Update(deltaS, leaflets.IsPassing ? (Vector3?)null : playersEyes);
            }
            Brother.Update(deltaS, playersEyes, parcel);
            foreach (Actor passer in passers)
            {
                passer.Update(deltaS);
            }
            leaflets.Update();
            crowd.Commit();
        }

        public void Dispose()
        {
            crowd.Dispose();
            moves.Dispose();
        }
    }

    /// <summary>Miejsca pod bramą: gdzie staje gracz, gdzie jest krata i dokąd sięga dłoń brata.</summary>
    public sealed class GateSpace
    {
        public readonly float GateZ;
        private readonly Json places;

        public GateSpace(Json scene)
        {
            places = scene["przestrzen"]["miejsca_gracza"];
            GateZ = scene["przestrzen"]["brama"]["z_m"].Number;
            Json route = scene["ludzie"]["brat"]["droga"];
            BrotherPlace = new Vector2(route[2][0].Number, route[2][1].Number);
            Handover = new Vector3(BrotherPlace.x, 1.15f, GateZ + 0.21f);
        }

        public Vector2 GateMiddle => new Vector2(0, GateZ);

        /// <summary>Miejsce za kratą, w którym brat staje i rozmawia.</summary>
        public Vector2 BrotherPlace { get; }

        /// <summary>Miejsce, w które brat wyciąga dłoń między prętami.</summary>
        public Vector3 Handover { get; }

        public Vector2 PlayerPlace(string name) => new Vector2(places[name]["x_m"].Number, places[name]["z_m"].Number);

        /// <summary>Kierunek patrzenia gracza w stopniach: 0 na bramę, plus w lewo.</summary>
        public float PlayerTurnDeg(string name) => places[name]["zwrot_deg"].Number;
    }

    /// <summary>Osoba, którą gracz może wskazać i zapytać.</summary>
    public sealed class Speaker
    {
        /// <summary>Mieszkańcy, których można zapytać, stoją półbokiem: widzą i bramę, i gracza.</summary>
        private const float HalfTurned = 0.55f;
        private const float WorkerTurned = 0.4f;
        private static readonly string[] Pointing = { "pokazuje_w_lewo", "pokazuje_w_prawo", "pokazuje_przed_siebie_w_lewo", "pokazuje_przed_siebie_w_prawo" };

        /// <summary>Do kogo zwraca się gracz: kobieta, mezczyzna albo stoczniowiec. Od tego zależy, którą kwestię usłyszy.</summary>
        public readonly string Kind;
        public readonly Vector2 Place;
        public readonly Actor Actor;

        /// <summary>Czy gracz ją właśnie wskazuje. Wtedy na niego patrzy, jak ktoś, kto czuje na sobie czyjś wzrok.</summary>
        public bool IsNoticed;

        private readonly Crowd crowd;
        private readonly string restingMove;
        private readonly string gesture;
        private readonly float alone;
        private readonly float open;
        private readonly float answering;
        private bool isOpen;
        private bool isFacingPlayer;

        public Speaker(Crowd crowd, MoveLibrary moves, int person, Json plan, GateSpace space)
        {
            this.crowd = crowd;
            Kind = plan["kogo"].Text;
            Place = new Vector2(plan["x_m"].Number, plan["z_m"].Number);
            restingMove = plan["ruch"].Text;
            bool isWorker = Kind == GateStory.Worker;
            answering = Curves.Towards(Place, space.PlayerPlace("w_tlumie"));
            alone = isWorker ? 0 : Curves.Towards(Place, space.GateMiddle);
            open = Curves.TurnBetween(alone, answering, isWorker ? WorkerTurned : HalfTurned);
            gesture = isWorker ? "rozmawia" : PointingAt(space.GateMiddle);
            Actor = new Actor(crowd, moves, person, new Placement(Place.x, Place.y, alone), restingMove, person * 0.37f % 1);
        }

        /// <summary>Mieszkańcy zwracają się trochę do gracza, gdy może ich zapytać.</summary>
        public void SetOpen(bool isOpenNow)
        {
            isOpen = isOpenNow;
            Rest();
        }

        /// <summary>Odwraca się do gracza i odpowiada: mieszkaniec pokazuje przy tym bramę.</summary>
        public void Answer() => FacePlayer(gesture);

        /// <summary>Macha do gracza, żeby zwrócić jego uwagę.</summary>
        public void Beckon() => FacePlayer("macha");

        public void Rest()
        {
            isFacingPlayer = false;
            Actor.TurnTo(isOpen ? open : alone);
            Actor.Perform(restingMove);
        }

        public void Highlight(float strength) => crowd.Highlight(Actor.Person, strength);

        /// <param name="playersEyes">oczy gracza, na które patrzy, gdy z nim rozmawia. Brak zostawia wzrok komuś innemu.</param>
        public void Update(float deltaS, Vector3? playersEyes)
        {
            if (playersEyes.HasValue)
            {
                Actor.LookAt(isFacingPlayer || IsNoticed ? playersEyes : null);
            }
            Actor.Update(deltaS);
        }

        private void FacePlayer(string move)
        {
            isFacingPlayer = true;
            Actor.TurnTo(answering);
            Actor.Perform(move);
        }

        /// <summary>Wybiera rękę i kierunek gestu zależnie od tego, gdzie jest brama względem kogoś, kto patrzy na gracza.</summary>
        private string PointingAt(Vector2 gate)
        {
            float turn = Curves.ShorterWay(Curves.Towards(Place, gate) - answering);
            bool isAhead = Mathf.Abs(turn) < 1.2f;
            return Pointing[(isAhead ? 2 : 0) + (turn > 0 ? 0 : 1)];
        }
    }
}
