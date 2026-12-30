using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Sierpien80
{
    /// <summary>Uruchamia aplikację. Cały świat powstaje w kodzie, więc scena w Unity jest pusta.</summary>
    public sealed class App : MonoBehaviour
    {
        /// <summary>Dłuższa klatka to przerwa, a nie ruch.</summary>
        private const float LongestFrameS = 0.1f;
        /// <summary>Po takim czasie bez gogli na głowie aplikacja wraca do ekranu startowego, dla następnej osoby.</summary>
        private const float NextVisitorAfterS = 20;

        private PlayerRig rig;
        private HandShapes shapes;
        private Director director;
        private FrameMeter meter;
        private float notWornS;
        private bool isFocused = true;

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
            director = new Director(rig, Build);
            director.Open(StartAt.Scene);
            SetFoveation();
        }

        private IScene Build(int number, SceneActions actions)
        {
            meter.Begin(number);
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
            if (!Rehearsal.IsRunning && !IsWatched(deltaS))
            {
                return;
            }
            director.Update(deltaS);
            if (director.IsRunning)
            {
                meter.Add(Time.unscaledDeltaTime);
            }
        }

        /// <summary>Zdjęte gogle albo otwarte menu wstrzymują scenę razem z dźwiękiem.</summary>
        private bool IsWatched(float deltaS)
        {
            bool isWorn = PlayerRig.IsWorn;
            notWornS = isWorn ? 0 : notWornS + deltaS;
            bool isWatched = isWorn && (isFocused || !PlayerRig.HasHeadset);
            AudioListener.pause = !isWatched;
            if (notWornS > NextVisitorAfterS && director.Number != Director.StartScreen)
            {
                director.Open(Director.StartScreen);
                notWornS = 0;
            }
            // Ekran startowy buduje się od razu, żeby czekał gotowy na następną osobę.
            return isWatched || !director.IsRunning;
        }

        private void OnApplicationFocus(bool hasFocus) => isFocused = hasFocus;

        /// <summary>Brzegi obrazu, na które oko patrzy najrzadziej, rysują się z mniejszą dokładnością.</summary>
        private static void SetFoveation()
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (XRDisplaySubsystem display in displays)
            {
                display.foveatedRenderingLevel = 0.6f;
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
