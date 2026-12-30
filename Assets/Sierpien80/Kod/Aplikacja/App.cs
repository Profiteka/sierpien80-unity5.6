using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Uruchamia aplikację. Cały świat powstaje w kodzie, więc scena w Unity jest pusta.</summary>
    public sealed class App : MonoBehaviour
    {
        /// <summary>Dłuższa klatka to przerwa, a nie ruch.</summary>
        private const float LongestFrameS = 0.1f;
        /// <summary>Po takim czasie bez gogli na głowie aplikacja wraca do ekranu startowego, dla następnej osoby.</summary>
        private const double NextVisitorAfterS = 20;
        /// <summary>Po dłuższej przerwie gracza trzeba ustawić od nowa: mógł w tym czasie usiąść, wstać albo oddać gogle.</summary>
        private const double SamePlayerS = 1;

        private PlayerRig rig;
        private HandShapes shapes;
        private Director director;
        private FrameMeter meter;
        private SmoothnessGuard guard;
        private DateTime? takenOffAt;
        private bool isFocused = true;
        private bool hasSeenFocus;

        /// <summary>Od której sceny i którego etapu zacząć, na przykład do zrzutów z Unity. Zwykle od ekranu startowego.</summary>
        public static (int Scene, string Stage) StartAt { get; set; } = (Director.StartScreen, null);

        public static App Current { get; private set; }

        public PlayerRig Rig => rig;

        public Director Director => director;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            var item = new GameObject("Aplikacja");
            DontDestroyOnLoad(item);
            item.AddComponent<App>();
        }

        private void Awake()
        {
            Current = this;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            AudioListener.pause = false;
            foreach (Camera old in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                Destroy(old.gameObject);
            }
            Materials.Prepare();
            rig = new PlayerRig();
            shapes = new HandShapes();
            meter = new FrameMeter();
            guard = new SmoothnessGuard();
            director = new Director(rig, Build);
            director.Open(StartAt.Scene);
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            StartRehearsalOnRequest();
#endif
        }

#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Wersja do prób uruchomiona z dopiskiem „proba” sama przechodzi obie sceny i mierzy płynność w goglach.</summary>
        private static void StartRehearsalOnRequest()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            if (intent.Call<bool>("getBooleanExtra", "proba", false))
            {
                var pilot = new Autopilot(line => Debug.Log("PROBA " + line), null);
                pilot.PlayEverything(1);
                Rehearsal.Drive = deltaS =>
                {
                    pilot.Step(deltaS);
                    if (pilot.IsDone)
                    {
                        Rehearsal.Drive = null;
                    }
                };
            }
        }
#endif

        private IScene Build(int number, SceneActions actions)
        {
            meter.Begin(number);
            guard.Begin();
            // Skok do etapu dotyczy tylko pierwszego uruchomienia. „Jeszcze raz” zaczyna od początku.
            string stage = StartAt.Stage;
            StartAt = (Director.StartScreen, null);
            switch (number)
            {
                case 1:
                    return new CraneScene(rig, shapes, actions, stage);
                case 2:
                    return new GateScene(rig, shapes, actions, stage);
                default:
                    return new StartScene(rig, shapes, actions);
            }
        }

        private void Update()
        {
            float deltaS = Mathf.Min(Time.deltaTime, LongestFrameS * Mathf.Max(1, Time.timeScale));
            rig.Update();
            Rehearsal.Drive?.Invoke(deltaS);
            if (!Rehearsal.IsRunning && !IsWatched())
            {
                return;
            }
            director.Update(deltaS);
            if (director.IsRunning)
            {
                meter.Add(Time.unscaledDeltaTime);
                guard.Add(Time.unscaledDeltaTime);
            }
        }

        /// <summary>Zdjęte gogle albo otwarte menu wstrzymują scenę razem z dźwiękiem.</summary>
        private bool IsWatched()
        {
            bool isWorn = rig.IsWorn;
            bool isWatched = isWorn && (IsInFront || !PlayerRig.HasHeadset);
            AudioListener.pause = !isWatched;
            if (!isWorn)
            {
                takenOffAt ??= DateTime.UtcNow;
            }
            if (takenOffAt.HasValue)
            {
                double awayS = (DateTime.UtcNow - takenOffAt.Value).TotalSeconds;
                if (awayS > NextVisitorAfterS && director.Number != Director.StartScreen)
                {
                    director.Open(Director.StartScreen);
                }
                if (isWorn)
                {
                    takenOffAt = null;
                    if (awayS > SamePlayerS)
                    {
                        director.Realign();
                    }
                }
            }
            // Ekran startowy buduje się od razu, żeby czekał gotowy na następną osobę.
            return isWatched || !director.IsRunning;
        }

        /// <summary>Kontrolery działają tylko w aplikacji na wierzchu, więc zastępują powiadomienie, które mogło nie przyjść po starcie.</summary>
        private bool IsInFront => isFocused || (!hasSeenFocus && (rig.Hands[0].IsTracked || rig.Hands[1].IsTracked));

        private void OnApplicationFocus(bool hasFocus)
        {
            isFocused = hasFocus;
            hasSeenFocus |= hasFocus;
        }

        /// <summary>Uśpione gogle zatrzymują całą aplikację. Czas przerwy liczy się wtedy z zegara, bo klatki nie idą.</summary>
        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
            {
                takenOffAt ??= DateTime.UtcNow;
            }
        }
    }

    /// <summary>Liczy klatki i zapisuje do dziennika średnią oraz najgorszy procent każdej sceny.</summary>
    public sealed class FrameMeter
    {
        private const int SkippedAtStart = 40;

        private readonly List<float> frames = new List<float>(30000);
        private int scene = -1;

        public void Begin(int number)
        {
            Report();
            scene = number;
            frames.Clear();
        }

        public void Add(float seconds) => frames.Add(seconds);

        private void Report()
        {
            if (frames.Count < SkippedAtStart * 2)
            {
                return;
            }
            frames.RemoveRange(0, SkippedAtStart);
            float sum = 0;
            frames.ForEach(frame => sum += frame);
            frames.Sort();
            float worst = frames[frames.Count - 1 - frames.Count / 100];
            Debug.Log($"POMIAR scena {scene}: srednio {frames.Count / sum:0.0} kl./s, najgorszy 1% {1 / worst:0.0} kl./s, klatek {frames.Count}");
        }
    }
}
