#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Gracz prowadzony przez komputer. Celuje w przyciski, chwyta dźwignie, pyta ludzi i podaje paczkę,
    /// czyli przechodzi aplikację tą samą drogą co człowiek w goglach. Służy tylko do prób.
    /// </summary>
    public sealed class Autopilot
    {
        /// <summary>Głowa w pokoju, tak jak podałyby ją gogle: ktoś siedzi na krześle albo stoi, w dowolnym miejscu i zwrocie.</summary>
        public static readonly (string Name, Vector3 Place, float TurnDeg)[] Players =
        {
            ("siedzi", new Vector3(0.35f, 1.12f, -0.4f), 35),
            ("stoi", new Vector3(-0.2f, 1.71f, 0.3f), -100),
        };

        /// <summary>Po takim czasie bez końca sceny próba uznaje, że gracz utknął.</summary>
        private const float LongestSceneS = 900;
        private const float LeverTravelM = 0.09f;
        private const float HangsM = 0.17f;
        private static readonly Vector3 RestRight = new Vector3(0.24f, -0.42f, 0.34f);
        private static readonly Vector3 RestLeft = new Vector3(-0.24f, -0.42f, 0.34f);

        private readonly Action<string> write;
        private readonly Func<string, float, float, float, bool> picture;
        private readonly Steps steps = new Steps();
        private readonly Vector3[] places = new Vector3[2];
        private readonly HashSet<string> heard = new HashSet<string>();
        private int player;
        private string stage;
        private string saying;
        private float clockS;
        private float stageS;
        private float deltaS;

        /// <param name="write">zapisuje wiersz raportu</param>
        /// <param name="picture">robi zdjęcie z oczu gracza: nazwa, kąt w prawo, kąt w górę i szerokość kadru w stopniach</param>
        public Autopilot(Action<string> write, Func<string, float, float, float, bool> picture)
        {
            this.write = write;
            this.picture = picture ?? ((name, right, up, wide) => false);
        }

        public bool IsDone => steps.IsDone;

        public bool HasFailed { get; private set; }

        private static App App => App.Current;

        private static PlayerRig Rig => App.Current.Rig;

        private static IScene Scene => App.Current.Director.Scene;

        private static bool IsIn(int number) => App.Current.Director.IsRunning && App.Current.Director.Number == number;

        /// <summary>Cała aplikacja dwa razy: raz dla kogoś, kto siedzi, i raz dla kogoś, kto stoi. Sceny idą w różnej kolejności.</summary>
        public void PlayEverything(int people = 2) => steps.Push(Everything(people));

        /// <summary>Jedna scena od podanego etapu. Po podanym czasie robi zdjęcia i kończy.</summary>
        public void TakePictures(int scene, float afterS, IReadOnlyList<(float Right, float Up, float Wide)> views) => steps.Push(Pictures(scene, afterS, views));

        public void Step(float frameS)
        {
            deltaS = frameS;
            clockS += frameS;
            Follow();
            steps.Advance();
        }

        private IEnumerator Everything(int people)
        {
            for (player = 0; player < people; player++)
            {
                bool isFirst = player == 0;
                write($"== Gracz {Players[player].Name}: głowa w pokoju na {Players[player].Place.y:0.00} m, zwrot {Players[player].TurnDeg:0}°");
                TurnHead(0, 0);
                // Następna osoba zakłada gogle, więc aplikacja ustawia ją od nowa.
                App.Director.Realign();
                yield return Until(() => IsIn(Director.StartScreen), "ekran startowy");
                CheckEyes("ekran startowy");
                Rest();
                yield return Wait(1);
                if (isFirst)
                {
                    picture("start", 0, 0, 80);
                }
                foreach (int scene in isFirst ? new[] { 1, 2 } : new[] { 2, 1 })
                {
                    // Do sceny 2 pierwsza osoba przechodzi przyciskiem „Dalej” z planszy sceny 1.
                    if (IsIn(Director.StartScreen))
                    {
                        yield return Choose("przycisk/scena" + scene);
                    }
                    yield return Until(() => IsIn(scene), "scena " + scene);
                    CheckEyes("scena " + scene);
                    yield return scene == 1 ? PlayCrane(isFirst) : PlayGate(isFirst);
                    if (HasFailed)
                    {
                        yield break;
                    }
                    yield return Wait(2);
                    if (isFirst)
                    {
                        picture($"scena{scene}_plansza", 0, 0, 80);
                    }
                    CheckOrder();
                    if (isFirst && scene == 1)
                    {
                        yield return Choose("przycisk/dalej");
                    }
                    else if (scene == 2)
                    {
                        yield return Choose("przycisk/zakoncz");
                        yield return Until(() => IsIn(Director.StartScreen), "powrót do ekranu startowego");
                        CheckEyes("ekran startowy");
                    }
                    else
                    {
                        // Druga osoba sprawdza drugi przycisk, a potem wyjście w trakcie sceny.
                        yield return Choose("przycisk/jeszcze_raz");
                        yield return Until(() => IsIn(1), "scena 1 od nowa");
                        CheckEyes("scena 1 od nowa");
                        yield return Choose("przycisk/wyjscie_zuraw");
                        yield return Until(() => IsIn(Director.StartScreen), "wyjście ze sceny 1");
                        CheckEyes("ekran startowy");
                    }
                }
            }
            write($"KONIEC: obie sceny skończone, liczba osób: {people}.");
        }

        private IEnumerator Pictures(int scene, float afterS, IReadOnlyList<(float Right, float Up, float Wide)> views)
        {
            TurnHead(0, 0);
            yield return Until(() => IsIn(scene), "scena " + scene);
            Rest();
            float untilS = clockS + afterS;
            var play = new Steps();
            if (scene != Director.StartScreen)
            {
                play.Push(scene == 1 ? PlayCrane(false) : PlayGate(false));
            }
            while (clockS < untilS)
            {
                play.Advance();
                yield return null;
            }
            for (int i = 0; i < views.Count; i++)
            {
                picture($"{Scene.StageName}_{afterS:0}s_{i + 1}", views[i].Right, views[i].Up, views[i].Wide);
            }
        }

        private IEnumerator PlayCrane(bool withPictures)
        {
            var scene = (CraneScene)Scene;
            float startedS = clockS;
            string pictured = null;
            float inStageS = 0;
            var from = new Vector3[2];
            for (int side = 0; side < 2; side++)
            {
                from[side] = scene.Desk.KnobOf((Lever)side);
            }
            while (!scene.Story.IsOver)
            {
                if (IsStuck(startedS))
                {
                    yield break;
                }
                CraneStory story = scene.Story;
                CraneCommand wanted = story.Task == null || story.HelpMove.HasValue ? CraneCommand.Standstill
                    : story.Stage.EndsWhen == "uzyte_obie_dzwignie" ? new CraneCommand(story.Hint.Slew * 2, story.Hint.Hoist * 2)
                    : story.Crane.NextMove();
                // Lewa dłoń trzyma dźwignię obrotu, prawa dźwignię haka. Najpierw chwyt, a dopiero potem ruch.
                float slew = scene.Desk.HeldKnob(Side.Left).HasValue ? wanted.Slew / 2f : 0;
                float hoist = scene.Desk.HeldKnob(Side.Right).HasValue ? wanted.Hoist / 2f : 0;
                Pull(Side.Left, from[0] + Vector3.left * (LeverTravelM * slew));
                Pull(Side.Right, from[1] + Vector3.back * (LeverTravelM * hoist));
                if (withPictures)
                {
                    inStageS = pictured == story.Stage.Id ? inStageS + deltaS : 0;
                    pictured = story.Stage.Id;
                    CranePictures(story.Stage.Id, inStageS);
                }
                yield return null;
            }
            Rest();
            write($"scena 1 skończona po {clockS - startedS:0} s, ładunek na podporach: {(scene.Story.Crane.IsPlaced ? "tak" : "NIE")}");
        }

        private void CranePictures(string id, float inStageS)
        {
            void At(float seconds, string name, float right, float up, float wide)
            {
                if (inStageS >= seconds && inStageS - deltaS < seconds)
                {
                    picture($"{id}_{name}", right, up, wide);
                }
            }
            switch (id)
            {
                case "S1-1":
                    At(6, "na_wprost", 0, -5, 90);
                    At(6.2f, "w_lewo", -75, -5, 90);
                    At(6.4f, "w_prawo", 75, -5, 90);
                    At(6.6f, "do_tylu", 180, -5, 90);
                    At(6.8f, "w_dol_na_dzwignie", 0, -42, 90);
                    At(16, "dlonie_na_galkach", 0, -35, 60);
                    break;
                case "S1-2":
                    At(5, "na_wprost", 0, -18, 80);
                    At(9, "ladunek", 25, -20, 60);
                    break;
                case "S1-3":
                    At(6, "na_wprost", 0, -12, 80);
                    break;
                case "S1-4":
                    At(5, "na_wprost", 0, -10, 80);
                    At(15, "ludzie", 0, -20, 45);
                    break;
            }
        }

        private IEnumerator PlayGate(bool withPictures)
        {
            var scene = (GateScene)Scene;
            float startedS = clockS;
            string pictured = null;
            float inStageS = 0;
            var asked = new HashSet<string>();
            string place = null;
            while (!scene.Story.IsOver)
            {
                if (IsStuck(startedS))
                {
                    yield break;
                }
                GateStory story = scene.Story;
                if (withPictures)
                {
                    inStageS = pictured == story.Stage.Id ? inStageS + deltaS : 0;
                    pictured = story.Stage.Id;
                    GatePictures(story.Stage.Id, inStageS);
                }
                if (place != story.Stage.Place)
                {
                    place = story.Stage.Place;
                    CheckEyes(story.Stage.Id + " " + place);
                    Rest();
                }
                if (story.CanAsk && scene.Saying == null)
                {
                    string kind = asked.Contains("kobieta") ? asked.Contains("mezczyzna") ? GateStory.Worker : "mezczyzna" : "kobieta";
                    Speaker speaker = null;
                    foreach (Speaker candidate in scene.Speakers)
                    {
                        speaker = speaker == null && candidate.Kind == kind ? candidate : speaker;
                    }
                    asked.Add(kind);
                    if (speaker != null)
                    {
                        var chest = new Vector3(speaker.Place.x, 1.3f, -speaker.Place.y);
                        yield return Aim(chest, 0.6f);
                        if (withPictures)
                        {
                            picture($"{story.Stage.Id}_pytanie_{kind}", 0, -8, 80);
                        }
                        yield return Click(chest);
                        yield return Wait(0.5f);
                    }
                }
                else if (story.IsParcelAwaited)
                {
                    yield return Wait(1);
                    yield return Reach(Side.Left, Curves.ToUnity(scene.Space.Handover) + Vector3.up * HangsM, 1.5f, () => !story.IsParcelAwaited);
                    if (withPictures)
                    {
                        picture($"{story.Stage.Id}_podaje_paczke", 0, -15, 80);
                    }
                }
                yield return null;
            }
            Rest();
            write($"scena 2 skończona po {clockS - startedS:0} s, paczka oddana: {(scene.Parcel.IsHeld ? "NIE" : "tak")}");
        }

        private void GatePictures(string id, float inStageS)
        {
            void At(float seconds, string name, float right, float up, float wide)
            {
                if (inStageS >= seconds && inStageS - deltaS < seconds)
                {
                    picture($"{id}_{name}", right, up, wide);
                }
            }
            switch (id)
            {
                case "S2-1":
                    At(5, "na_wprost", 0, 0, 90);
                    At(5.2f, "w_lewo", -80, 0, 90);
                    At(5.4f, "w_prawo", 80, 0, 90);
                    At(5.6f, "do_tylu", 180, 0, 90);
                    At(5.8f, "paczka_w_dloni", -25, -40, 60);
                    break;
                case "S2-2":
                    At(4, "na_wprost", 0, 0, 80);
                    break;
                case "S2-3":
                    At(5, "na_wprost", 0, 0, 80);
                    At(20, "kartki", 0, -5, 60);
                    break;
                case "S2-4":
                    At(6, "na_wprost", 0, 0, 80);
                    break;
            }
        }

        /// <summary>Zapisuje etapy i kwestie, które naprawdę padły.</summary>
        private void Follow()
        {
            stageS += deltaS;
            if (Scene == null)
            {
                return;
            }
            if (Scene.StageName != stage)
            {
                if (stage != null)
                {
                    write($"   {stage} trwał {stageS:0} s");
                }
                stage = Scene.StageName;
                stageS = 0;
            }
            if (Scene.Saying != saying)
            {
                saying = Scene.Saying;
                if (saying != null)
                {
                    heard.Add(saying);
                    write($"   {stage} {stageS:0} s: kwestia {saying}");
                }
            }
        }

        private bool IsStuck(float startedS)
        {
            if (clockS - startedS < LongestSceneS)
            {
                return false;
            }
            HasFailed = true;
            write($"BŁĄD: scena utknęła w etapie {Scene.StageName}");
            steps.Clear();
            return true;
        }

        /// <summary>Oczy mają być dokładnie w miejscu startu, na wysokości z danych sceny, bez względu na to, jak siedzi gracz.</summary>
        private void CheckEyes(string where)
        {
            PlayerStart start = Scene.Start;
            Vector3 eyes = Rig.EyesInScene;
            float aside = new Vector2(eyes.x - start.Floor.x, eyes.z - start.Floor.z).magnitude;
            float up = eyes.y - start.Floor.y;
            float turnDeg = Mathf.DeltaAngle(start.TurnDeg, Rig.HeadTurnDeg);
            bool isRight = aside < 0.005f && Mathf.Abs(up - start.EyesM) < 0.005f && Mathf.Abs(turnDeg) < 0.5f;
            HasFailed |= !isRight;
            write($"{(isRight ? "dobrze" : "BŁĄD")}: {where}, gracz {Players[player].Name}: oczy {up:0.000} m (ma być {start.EyesM:0.00}), w bok {aside:0.000} m, zwrot {turnDeg:0.0}°");
        }

        /// <summary>Główny przycisk planszy ma być po prawej stronie.</summary>
        private void CheckOrder()
        {
            PanelButton main = Scene.Buttons.Find("przycisk/dalej") ?? Scene.Buttons.Find("przycisk/zakoncz");
            PanelButton again = Scene.Buttons.Find("przycisk/jeszcze_raz");
            float right = Vector3.Dot(main.Root.position - again.Root.position, main.Root.right);
            bool isRight = right > 0;
            HasFailed |= !isRight;
            write($"{(isRight ? "dobrze" : "BŁĄD")}: „{main.Name}” jest {Mathf.Abs(right):0.00} m na {(isRight ? "prawo" : "lewo")} od „{again.Name}”");
        }

        private IEnumerator Choose(string button)
        {
            PanelButton found = Scene.Buttons.Find(button);
            if (found == null)
            {
                HasFailed = true;
                write("BŁĄD: brakuje przycisku " + button);
                yield break;
            }
            yield return Aim(found.Root.position, 0.5f);
            yield return Click(found.Root.position);
        }

        private IEnumerator Aim(Vector3 at, float seconds)
        {
            for (float t = 0; t < seconds; t += deltaS)
            {
                Point(Side.Right, at, 0);
                yield return null;
            }
        }

        private IEnumerator Click(Vector3 at)
        {
            for (int frame = 0; frame < 6; frame++)
            {
                Point(Side.Right, at, frame > 0 && frame < 4 ? 1 : 0);
                yield return null;
            }
        }

        private IEnumerator Reach(Side side, Vector3 to, float seconds, Func<bool> isEnough)
        {
            Vector3 from = places[(int)side];
            for (float t = 0; t < seconds * 4 && !isEnough(); t += deltaS)
            {
                Put(side, Vector3.Lerp(from, to, Curves.Smooth(0, seconds, t)), Forward, 0);
                yield return null;
            }
        }

        private IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += deltaS)
            {
                yield return null;
            }
        }

        private IEnumerator Until(Func<bool> isReady, string what)
        {
            float untilS = clockS + 60;
            while (!isReady())
            {
                if (clockS > untilS)
                {
                    HasFailed = true;
                    write("BŁĄD: nie doczekano się: " + what);
                    steps.Clear();
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>Poziomy kierunek, w którym patrzy gracz.</summary>
        private static Vector3 Forward => Vector3.ProjectOnPlane(Rig.Head.forward, Vector3.up).normalized;

        private void TurnHead(float right, float up)
        {
            (string _, Vector3 place, float turnDeg) = Players[player];
            Rig.SimulateHead(place, Quaternion.Euler(0, turnDeg + right, 0) * Quaternion.Euler(-up, 0, 0));
        }

        private void Rest()
        {
            Quaternion body = Quaternion.LookRotation(Forward);
            Put(Side.Right, Rig.Eyes + body * RestRight, body * new Vector3(-0.1f, -0.45f, 1), 0);
            Put(Side.Left, Rig.Eyes + body * RestLeft, body * new Vector3(0.1f, -0.25f, 1), 0);
        }

        private void Point(Side side, Vector3 at, float trigger)
        {
            Quaternion body = Quaternion.LookRotation(Forward);
            Vector3 from = Rig.Eyes + body * (side == Side.Right ? RestRight : RestLeft);
            Put(side, from, at - from, trigger);
        }

        private void Pull(Side side, Vector3 place) => Put(side, place, Forward, 1);

        /// <summary>Dłoń przedłuża przedramię: palce wskazują kierunek ruchu, a kciuk jest u góry.</summary>
        private void Put(Side side, Vector3 place, Vector3 way, float trigger)
        {
            way.Normalize();
            places[(int)side] = place;
            Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, way), -way);
            Rig.Hands[(int)side].Simulate(place, turn, new Ray(place, way), trigger);
        }

        /// <summary>Czynności, które mogą składać się z mniejszych czynności. Jeden krok trwa jedną klatkę.</summary>
        private sealed class Steps
        {
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();

            public bool IsDone => stack.Count == 0;

            public void Push(IEnumerator step) => stack.Push(step);

            public void Clear() => stack.Clear();

            public void Advance()
            {
                while (stack.Count > 0)
                {
                    IEnumerator step = stack.Peek();
                    bool hasMore = step.MoveNext();
                    if (stack.Count == 0)
                    {
                        return;
                    }
                    if (!hasMore)
                    {
                        stack.Pop();
                    }
                    else if (step.Current is IEnumerator inner)
                    {
                        stack.Push(inner);
                    }
                    else
                    {
                        return;
                    }
                }
            }
        }
    }
}
#endif
