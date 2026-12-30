using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Pracownik stoczni: gdzie i nad czym pracuje, a potem dokąd idzie.</summary>
    public sealed class Worker
    {
        public Journey Journey;
        public Move Job;
        public Move Step;
        public Move Rest;
        public float FloorM;
        public float Offset;

        /// <summary>Rodzaj stali, w którą uderza. Pusty, gdy nie uderza w nic.</summary>
        public string Struck;
        public Patrol Patrol;
        public Walk Walk;

        /// <summary>Narzędzie jest osobną postacią, bo zostaje na ziemi, gdy człowiek odchodzi.</summary>
        public int Tool = -1;
    }

    /// <summary>
    /// Ludzie w stoczni. Najpierw pracują, potem zbierają się w grupy, a na końcu idzie pochód i gęstnieje tłum na placu.
    /// </summary>
    public sealed class YardPeople
    {
        private const float PutDownS = 0.5f;

        /// <summary>Człowiek na placu wyrasta przez tyle sekund. Z prawie dwustu metrów widać tylko, że tłum gęstnieje.</summary>
        private const float AppearS = 2;
        private const string GatheringStage = "S1-3";

        /// <summary>Etapy z pochodem i chwila marszu, od której się zaczynają.</summary>
        private static readonly Dictionary<string, float> ProcessionStages = new Dictionary<string, float> { ["S1-4"] = 0, ["S1-5"] = 42 };

        private readonly MoveLibrary moves;
        private readonly Obstacles obstacles;
        private readonly SeededRandom random = new SeededRandom(3);
        private readonly Worker[] workers;
        private readonly Crowd workerCrowd;
        private readonly Actor signalman;
        private readonly SignalRing ring;
        private readonly WeldingLights welding;
        private readonly Marcher[] marchers;
        private readonly Crowd procession;
        private readonly Crowd square;
        private readonly float[] squarePlan;
        private readonly bool[] isStanding;
        private float clockS;

        /// <summary>Zegar marszu: ujemny, dopóki ludzie nie ruszą.</summary>
        private float walkS = -1;
        private bool isProcession;

        /// <param name="yard">obiekt, którego zero to oś żurawia na ziemi</param>
        public YardPeople(Transform yard, PieceLibrary pieces, Json scene, float cabAheadM)
        {
            DataFile data = pieces.Data;
            moves = new MoveLibrary(data);
            obstacles = new Obstacles(data);
            Material people = Materials.People(false);
            Material shadow = Materials.PeopleSunShadow();
            Json plan = data.Json("robotnicy.plan");
            workers = ReadWorkers(plan["ludzie"]);
            int signalmanAt = (int)plan["sygnalista"].Number;
            workerCrowd = new Crowd(yard, "robotnicy", pieces, moves, new CrowdOptions
            {
                Material = people,
                ShadowMaterial = shadow,
                // Kto stoi na rusztowaniu, nie rzuca cienia na ziemię pod sobą.
                Casts = person => person >= workers.Length || workers[person].FloorM == 0,
                Actors = new[] { signalmanAt },
            });
            Json signal = scene["ludzie"]["sygnalista"];
            float x = signal["x_m"].Number;
            float z = signal["z_m"].Number;
            // Stoi twarzą do kabiny.
            var place = new Placement(x, z, Mathf.Atan2(-x, -cabAheadM - z), signal["wzrost_wzgledem_innych"].Number);
            signalman = new Actor(workerCrowd, moves, signalmanAt, place, "stoi");
            ring = new SignalRing(yard, x, z);
            welding = new WeldingLights(yard, workers, plan["spawanie"].Numbers());
            marchers = ReadMarchers(data.Json("pochod.plan"));
            procession = new Crowd(yard, "pochod", pieces, moves, new CrowdOptions { Material = people, ShadowMaterial = shadow });
            // Cieni z odległości placu nie widać.
            square = new Crowd(yard, "plac", pieces, moves, new CrowdOptions { Material = people });
            squarePlan = data.Floats("plac.plan");
            isStanding = new bool[square.Count];
            Move standing = moves["stoi"];
            for (int person = 0; person < square.Count; person++)
            {
                float at = moves.At(standing, squarePlan[person * 5 + 4]);
                square.Move(person, at, at, 0);
            }
            ShowProcession(false);
        }

        /// <summary>Młoty, które uderzyły w tej klatce. Lista jest ta sama w każdej klatce.</summary>
        public List<Worker> Struck { get; } = new List<Worker>();

        public void BeginStage(string stage)
        {
            if (stage == GatheringStage)
            {
                walkS = 0;
            }
            else if (ProcessionStages.TryGetValue(stage, out float startS))
            {
                walkS = isProcession ? Mathf.Max(walkS, startS) : startS;
                ShowProcession(true);
            }
        }

        public void Update(float deltaS, CraneCommand signal)
        {
            clockS += deltaS;
            walkS += walkS >= 0 ? deltaS : 0;
            Struck.Clear();
            if (isProcession)
            {
                UpdateProcession();
                UpdateSquare();
                return;
            }
            for (int person = 0; person < workers.Length; person++)
            {
                Worker worker = workers[person];
                MoveWorker(worker, person);
                if (worker.Tool >= 0)
                {
                    MoveTool(worker, person);
                }
                if (worker.Struck != null && walkS < worker.Journey.DepartS && worker.Job.HasStruck(clockS, deltaS, worker.Offset))
                {
                    Struck.Add(worker);
                }
            }
            signalman.Perform(SignalMove(signal));
            signalman.Update(deltaS);
            ring.Update(deltaS, signal);
            workerCrowd.Commit();
            welding.Update(deltaS, walkS);
        }

        public void Dispose()
        {
            workerCrowd.Dispose();
            procession.Dispose();
            square.Dispose();
            moves.Dispose();
        }

        private static string SignalMove(CraneCommand signal)
        {
            if (signal.Hoist < 0)
            {
                return "sygnal_w_dol";
            }
            // Dodatni obrót to lewa strona gracza.
            return signal.Slew > 0 ? "sygnal_w_lewo" : signal.Slew < 0 ? "sygnal_w_prawo" : "stoi";
        }

        private static Vector2 Point(Json pair) => new Vector2(pair[0].Number, pair[1].Number);

        private Worker[] ReadWorkers(Json plans)
        {
            var list = new List<Worker>();
            foreach (Json plan in plans)
            {
                Json route = plan["trasa"];
                var journey = ReadJourney(plan);
                float offset = plan["przesuniecie"].Number;
                list.Add(new Worker
                {
                    Journey = journey,
                    Job = moves[plan["zajecie"].Text],
                    Step = moves[plan["krok"].Text],
                    Rest = moves[plan["potem"].Text],
                    FloorM = plan["podloga"].Number,
                    Offset = offset,
                    Struck = string.IsNullOrEmpty(plan["stal"].TextOr(null)) ? null : plan["stal"].Text,
                    Tool = (int)plan["narzedzie"].NumberOr(-1),
                    Walk = new Walk(journey),
                    Patrol = route.Count == 2 ? new Patrol(Point(route[0]), Point(route[1]), journey.PaceMS, offset) : null,
                });
            }
            return list.ToArray();
        }

        private static Journey ReadJourney(Json plan) => new Journey
        {
            From = Point(plan["skad"]),
            Via = Point(plan["przez"]),
            To = Point(plan["dokad"]),
            Facing = plan["zwrot"].Number,
            FacingAtEnd = plan["zwrot_na_koncu"].Number,
            DepartS = plan["rusza_s"].Number,
            PaceMS = plan["tempo"].Number,
        };

        private Marcher[] ReadMarchers(Json plans)
        {
            var list = new List<Marcher>();
            foreach (Json plan in plans)
            {
                list.Add(new Marcher(ReadJourney(plan), plan["grupka"].Number)
                {
                    Rest = moves[plan["potem"].Text],
                    Step = moves[plan["krok"].Text],
                    Scale = plan["wzrost"].Number,
                    Offset = plan["przesuniecie"].Number,
                });
            }
            return list.ToArray();
        }

        private void MoveWorker(Worker worker, int person)
        {
            Stride stride;
            if (worker.Patrol != null)
            {
                stride = worker.Patrol.At(clockS);
                workerCrowd.Place(person, stride.X, worker.FloorM, stride.Z, stride.Facing);
                float carrying = moves.At(worker.Job, Curves.Fraction(stride.GoneM / worker.Job.LoopS));
                workerCrowd.Move(person, carrying, carrying, 0);
                if (walkS >= worker.Journey.DepartS)
                {
                    // Przerywa tam, gdzie akurat jest, i stamtąd idzie do grupy.
                    Journey journey = worker.Journey;
                    journey.From = new Vector2(stride.X, stride.Z);
                    journey.Via = obstacles.BendAround(journey.From, journey.To, random);
                    journey.Facing = stride.Facing;
                    worker.Walk = new Walk(journey);
                    worker.Patrol = null;
                }
                return;
            }
            stride = worker.Walk.At(walkS);
            workerCrowd.Place(person, stride.X, worker.FloorM, stride.Z, stride.Facing);
            float working = moves.At(worker.Job, worker.Job.PhaseAt(clockS, worker.Offset));
            float resting = moves.At(worker.Rest, worker.Rest.PhaseAt(clockS, worker.Offset));
            if (stride.Pace > 0)
            {
                float walking = moves.At(worker.Step, Curves.Fraction(stride.GoneM / worker.Step.LoopS + worker.Offset));
                workerCrowd.Move(person, stride.Settled < 1 ? working : resting, walking, stride.Pace);
            }
            else
            {
                workerCrowd.Move(person, working, resting, stride.Settled);
            }
        }

        /// <summary>Dopóki trwa praca, narzędzie jest w rękach właściciela. Potem zostaje tam, gdzie je odłożył.</summary>
        private void MoveTool(Worker worker, int owner)
        {
            float sinceS = walkS - worker.Journey.DepartS;
            if (sinceS < 0)
            {
                workerCrowd.Copy(owner, worker.Tool);
                return;
            }
            // Skrzynki i wózka nie da się po prostu położyć.
            string left = worker.Job.Name == "skrzynka" ? "postawione" : worker.Job.Name == "wozek" ? "wozek" : "odlozone";
            workerCrowd.BlendTo(worker.Tool, moves.At(left, 0), Mathf.Min(1, sinceS / PutDownS));
        }

        private void UpdateProcession()
        {
            for (int person = 0; person < marchers.Length; person++)
            {
                Marcher marcher = marchers[person];
                Stride stride = marcher.At(walkS);
                procession.Place(person, stride.X, 0, stride.Z, stride.Facing, marcher.Scale);
                procession.Move(
                    person,
                    moves.At(marcher.Rest, Curves.Fraction(clockS / marcher.Rest.LoopS + marcher.Offset)),
                    moves.At(marcher.Step, Curves.Fraction(stride.GoneM / (marcher.Step.LoopS * marcher.Scale) + marcher.Offset)),
                    stride.Pace);
            }
            procession.Commit();
        }

        private void UpdateSquare()
        {
            for (int person = 0; person < isStanding.Length; person++)
            {
                int at = person * 5;
                float appearsS = squarePlan[at + 2];
                if (!isStanding[person] && walkS > appearsS)
                {
                    float grown = Curves.Smooth(appearsS, appearsS + AppearS, walkS);
                    square.Place(person, squarePlan[at], 0, squarePlan[at + 1], Mathf.PI, squarePlan[at + 3] * grown);
                    isStanding[person] = grown >= 1;
                }
            }
            square.Commit();
        }

        private void ShowProcession(bool isVisible)
        {
            isProcession = isVisible;
            procession.Root.SetActive(isVisible);
            square.Root.SetActive(isVisible);
            workerCrowd.Root.SetActive(!isVisible);
            welding.Root.SetActive(!isVisible);
            ring.Root.SetActive(false);
        }

        /// <summary>Uczestnik pochodu: idzie z grupką, raz trochę szybciej, raz wolniej, i lekko się odchyla.</summary>
        private sealed class Marcher
        {
            public Move Rest;
            public Move Step;
            public float Scale;
            public float Offset;

            private const float Turn = 2 * Mathf.PI;

            /// <summary>Nurt pochodu: o ile metrów, co ile metrów drogi i jak zmienia się w poprzek.</summary>
            private static readonly Vector3[] Stream = { new Vector3(0.45f, 52, 40), new Vector3(0.22f, 23, -31) };
            private const float OwnDriftM = 0.12f;
            private const float OwnDriftEveryM = 13;
            private const float SurgeM = 0.4f;
            private const float SurgeEveryS = 14;
            private const float SurgeEveryM = 45;
            private const float OwnSurgeM = 0.2f;
            private const float OwnSurgeEveryS = 9;
            private const float SurgesAfterS = 5;

            private readonly Walk walk;
            private readonly float company;

            public Marcher(Journey journey, float company)
            {
                walk = new Walk(journey);
                this.company = company;
            }

            public Stride At(float walkS)
            {
                float wave = Mathf.Sin(Turn * (walkS / SurgeEveryS + walk.Journey.From.y / SurgeEveryM));
                float own = Mathf.Sin(Turn * (walkS / OwnSurgeEveryS + company));
                Stride stride = walk.At(walkS, Curves.Smooth(0, SurgesAfterS, walkS - walk.Journey.DepartS) * (SurgeM * wave + OwnSurgeM * own));
                float x = stride.X;
                float ownTurns = Turn * (stride.Z / OwnDriftEveryM + company);
                float slope = OwnDriftM * Turn * Mathf.Cos(ownTurns) / OwnDriftEveryM;
                stride.X += OwnDriftM * Mathf.Sin(ownTurns);
                foreach (Vector3 stream in Stream)
                {
                    float turns = Turn * (stride.Z / stream.y + x / stream.z);
                    stride.X += stream.x * Mathf.Sin(turns);
                    slope += stream.x * Turn * Mathf.Cos(turns) / stream.y;
                }
                // Kto idzie w poprzek drogi albo stoi, tego nurt nie obraca.
                stride.Facing -= slope * Mathf.Cos(stride.Facing) * stride.Pace;
                return stride;
            }
        }
    }

    /// <summary>Żółty okrąg na ziemi wokół sygnalisty. Pulsuje, gdy sygnalista coś pokazuje, żeby gracz znalazł go z góry.</summary>
    public sealed class SignalRing
    {
        public readonly GameObject Root;
        private float clockS;

        public SignalRing(Transform parent, float x, float z)
        {
            Root = Scenery.AddRenderer(parent, "Krag_sygnalisty", Shapes.Ring(1.75f, 2.15f, 48), Materials.Unlit(Palette.Hint));
            Root.transform.localPosition = Curves.ToUnity(new Vector3(x, 0.12f, z));
        }

        public void Update(float deltaS, CraneCommand signal)
        {
            clockS += deltaS;
            bool isVisible = signal.Slew != 0 || signal.Hoist != 0;
            if (Root.activeSelf != isVisible)
            {
                Root.SetActive(isVisible);
            }
            Root.transform.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(clockS * Mathf.PI));
        }
    }

    /// <summary>
    /// Światła spawania przy elektrodach. Jasność faluje wolniej niż dwa razy na sekundę, bo szybkie błyski są w VR zakazane.
    /// </summary>
    public sealed class WeldingLights
    {
        private const float SizeM = 2.8f;
        private const float FadeS = 0.6f;
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");

        public readonly GameObject Root;
        private readonly List<(Material Glow, float DepartS)> lights = new List<(Material, float)>();
        private float clockS;

        /// <param name="tip">jak daleko przed spawaczem i jak wysoko jest koniec elektrody</param>
        public WeldingLights(Transform parent, IEnumerable<Worker> workers, float[] tip)
        {
            Root = new GameObject("Spawanie");
            Root.transform.SetParent(parent, false);
            foreach (Worker worker in workers)
            {
                if (worker.Job.Name != "spawanie")
                {
                    continue;
                }
                Journey journey = worker.Journey;
                float x = journey.From.x + Mathf.Sin(journey.Facing) * tip[0];
                float z = journey.From.y + Mathf.Cos(journey.Facing) * tip[0];
                Material glow = Materials.Glow(new Color(0.839f, 0.902f, 1), 1);
                GameObject light = Scenery.AddRenderer(Root.transform, "Luk", Scenery.Quad(SizeM, SizeM), glow);
                light.transform.localPosition = Curves.ToUnity(new Vector3(x, worker.FloorM + tip[1], z));
                light.transform.rotation = Quaternion.LookRotation(light.transform.position);
                lights.Add((glow, journey.DepartS));
            }
        }

        /// <summary>Światło gaśnie, gdy spawacz przerywa pracę.</summary>
        public void Update(float deltaS, float walkS)
        {
            clockS += deltaS;
            for (int i = 0; i < lights.Count; i++)
            {
                float time = clockS + i * 3.7f;
                // Kilka sekund spawania, chwila przerwy, a w trakcie łagodne falowanie.
                float burst = Curves.Smooth(0, 1, Mathf.Sin(time * 0.62f) * 2.2f + 0.9f);
                float flicker = 0.72f + 0.18f * Mathf.Sin(time * 8.3f) + 0.1f * Mathf.Sin(time * 5.1f + i);
                float fade = 1 - Curves.Smooth(lights[i].DepartS, lights[i].DepartS + FadeS, walkS);
                lights[i].Glow.SetFloat(StrengthId, burst * flicker * fade);
            }
        }
    }
}
