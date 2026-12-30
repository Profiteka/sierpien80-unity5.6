using System;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Wymienia sceny. Kolejność jest stała: wygaszenie obrazu, budowa sceny, próbne narysowanie jej w całości,
    /// ustawienie gracza na miejscu startu, rozjaśnienie obrazu.
    /// </summary>
    public sealed class Director
    {
        /// <summary>Numer ekranu startowego.</summary>
        public const int StartScreen = 0;

        private const float FadeInS = 0.8f;
        private const float FadeOutS = 0.5f;
        private const float BlinkOutS = 0.25f;
        private const float BlinkInS = 0.35f;
        /// <summary>Tyle najwyżej czekamy, aż gogle podadzą zmierzone położenie głowy.</summary>
        private const float HeadWaitS = 3;
        /// <summary>Tyle klatek rysuje się cała scena, zanim gracz ją zobaczy. Potem obraz już się nie zacina.</summary>
        private const int WarmUpFrames = 3;

        private enum Phase
        {
            Off,
            Loading,
            WarmingUp,
            Aligning,
            Running,
            Leaving,
        }

        private readonly PlayerRig rig;
        private readonly Func<int, SceneActions, IScene> build;
        private Phase phase = Phase.Off;
        private int next;
        private int frames;
        private float waitedS;
        private Action hideAgain;

        public Director(PlayerRig rig, Func<int, SceneActions, IScene> build)
        {
            this.rig = rig;
            this.build = build;
            // Gracz może w goglach wyśrodkować widok. Układ odniesienia wtedy się przesuwa,
            // więc jeszcze raz ustawiamy go na miejscu startu, znowu na właściwej wysokości.
            rig.Recentered += Realign;
        }

        public IScene Scene { get; private set; }

        public int Number { get; private set; }

        /// <summary>Czy gracz widzi działającą scenę.</summary>
        public bool IsRunning => phase == Phase.Running;

        public void Open(int number)
        {
            Close();
            rig.Fade.Cover();
            next = number;
            frames = 0;
            phase = Phase.Loading;
        }

        /// <summary>Jeszcze raz ustawia gracza na miejscu startu, na przykład gdy gogle założyła następna osoba.</summary>
        public void Realign()
        {
            if (phase == Phase.Running)
            {
                Align();
            }
        }

        public void Update(float deltaS)
        {
            rig.Fade.Update(deltaS);
            switch (phase)
            {
                case Phase.Loading:
                    // Najpierw jedna klatka czerni, bo budowa sceny zatrzymuje na chwilę obraz.
                    if (++frames > 2)
                    {
                        Load();
                    }
                    break;
                case Phase.WarmingUp:
                    if (++frames > WarmUpFrames)
                    {
                        hideAgain();
                        hideAgain = null;
                        Align();
                    }
                    break;
                case Phase.Aligning:
                    waitedS += deltaS;
                    if (rig.IsHeadTracked || waitedS > HeadWaitS)
                    {
                        rig.Place(Scene.Start);
                        if (!isPrepared)
                        {
                            isPrepared = true;
                            Scene.Prepare();
                        }
                        rig.Fade.FadeIn(FadeInS);
                        phase = Phase.Running;
                    }
                    break;
            }
            if (phase == Phase.Running || phase == Phase.Leaving)
            {
                Scene.Update(deltaS);
            }
        }

        private bool isPrepared;

        private void Load()
        {
            Number = next;
            isPrepared = false;
            Scene = build(next, new SceneActions
            {
                GoTo = number => LeaveFor(number),
                Leave = () => LeaveFor(StartScreen),
                Blink = Blink,
            });
            rig.Place(Scene.Start);
            hideAgain = ShowEverything();
            frames = 0;
            phase = Phase.WarmingUp;
        }

        private void LeaveFor(int number)
        {
            if (phase != Phase.Running)
            {
                return;
            }
            phase = Phase.Leaving;
            rig.Fade.FadeOut(FadeOutS, () => Open(number));
        }

        private void Blink(Action onDark)
        {
            IScene scene = Scene;
            rig.Fade.FadeOut(BlinkOutS, () =>
            {
                PlayerStart before = scene.Start;
                onDark();
                PlayerStart after = scene.Start;
                if (before.Floor != after.Floor || !Mathf.Approximately(before.TurnDeg, after.TurnDeg))
                {
                    rig.Place(after);
                }
                rig.Fade.FadeIn(BlinkInS);
            });
        }

        private void Align()
        {
            // Wyśrodkowanie widoku może wypaść w trakcie zmiany etapu. Ta zmiana nie może przepaść.
            rig.Fade.Finish();
            rig.Fade.Cover();
            waitedS = 0;
            phase = Phase.Aligning;
        }

        private void Close()
        {
            if (Scene != null)
            {
                Scene.Dispose();
                Scene = null;
                Materials.Release();
            }
            phase = Phase.Off;
        }

        /// <summary>Odsłania wszystko, co scena na razie ukrywa. Zwraca czynność, która ukrywa to z powrotem.</summary>
        private static Action ShowEverything()
        {
            var hidden = new System.Collections.Generic.List<GameObject>();
            foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                for (Transform item = renderer.transform; item != null; item = item.parent)
                {
                    if (!item.gameObject.activeSelf)
                    {
                        item.gameObject.SetActive(true);
                        hidden.Add(item.gameObject);
                    }
                }
            }
            return () => hidden.ForEach(item => item.SetActive(false));
        }
    }
}
