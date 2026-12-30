using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace Sierpien80
{
    /// <summary>
    /// Pilnuje płynności w goglach, których modelu z góry nie znamy. Gdy klatek jest za mało, upraszcza obraz o jeden stopień:
    /// najpierw brzegi pola widzenia, potem rozdzielczość. Do dokładniejszego obrazu nie wraca, żeby nic nie migało w trakcie sceny.
    /// </summary>
    public sealed class SmoothnessGuard
    {
        /// <summary>Tyle trwa jedna ocena. Pojedyncze zacięcie, na przykład przy budowaniu sceny, nic wtedy nie znaczy.</summary>
        private const float WindowS = 4;
        /// <summary>Po zmianie sceny albo stopnia obraz musi się najpierw ustalić.</summary>
        private const float SettleS = 3;
        /// <summary>Klatka dłuższa niż tyle okresów wyświetlacza to klatka spóźniona.</summary>
        private const float LatePeriods = 1.4f;
        private const float MostLate = 0.2f;
        /// <summary>Tak długa klatka to przerwa: zdjęte gogle albo budowanie sceny.</summary>
        private const float PauseS = 0.5f;
        private const float UsualRefreshHz = 72;

        private static readonly (float Edges, float Resolution)[] Steps = { (0.6f, 1), (1, 1), (1, 0.9f), (1, 0.8f) };

        private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        private float settleS;
        private float seconds;
        private int frames;
        private int late;

        /// <summary>Zero oznacza pełną jakość.</summary>
        public int Step { get; private set; }

        public SmoothnessGuard() => Apply();

        /// <summary>Nowa scena: od nowa liczy klatki, ale zostaje przy stopniu, który już wybrał.</summary>
        public void Begin()
        {
            settleS = SettleS;
            Forget();
        }

        public void Add(float frameS)
        {
            if (Step == Steps.Length - 1)
            {
                return;
            }
            if (frameS > PauseS)
            {
                Begin();
                return;
            }
            if (settleS > 0)
            {
                settleS -= frameS;
                return;
            }
            seconds += frameS;
            frames++;
            if (frameS > LatePeriods / RefreshHz())
            {
                late++;
            }
            if (seconds < WindowS)
            {
                return;
            }
            if (late > frames * MostLate)
            {
                Step++;
                Apply();
                Debug.Log($"POMIAR plynnosc: {frames / seconds:0.0} kl./s, spoznionych {late} z {frames}, upraszczam obraz do stopnia {Step}");
                settleS = SettleS;
            }
            Forget();
        }

        private void Forget()
        {
            seconds = 0;
            frames = 0;
            late = 0;
        }

        private float RefreshHz()
        {
            foreach (XRDisplaySubsystem display in displays)
            {
                if (display.TryGetDisplayRefreshRate(out float hz) && hz > 1)
                {
                    return hz;
                }
            }
            return UsualRefreshHz;
        }

        private void Apply()
        {
            SubsystemManager.GetSubsystems(displays);
            foreach (XRDisplaySubsystem display in displays)
            {
                display.foveatedRenderingLevel = Steps[Step].Edges;
            }
            // W edytorze ta zmiana zapisałaby się w ustawieniach projektu.
            if (!Application.isEditor && displays.Count > 0 && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                pipeline.renderScale = Steps[Step].Resolution;
            }
        }
    }
}
