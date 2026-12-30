using System;

namespace Sierpien80
{
    /// <summary>
    /// Zegar etapów, wspólny dla obu scen. Pilnuje, żeby gracz nie utknął: liczy czas bez postępu do podpowiedzi
    /// i powtórki polecenia oraz czas do limitu etapu. O przejściu dalej decyduje scena.
    /// </summary>
    public sealed class StageClock
    {
        private readonly SceneContent content;
        private int index;
        private float elapsedS;
        private float idleS;
        private bool isRepeated;

        public StageClock(SceneContent content, string startId)
        {
            this.content = content;
            for (int i = 0; i < content.Stages.Count; i++)
            {
                if (content.Stages[i].Id == startId)
                {
                    index = i;
                }
            }
        }

        public Stage Stage => content.Stages[index];

        /// <summary>Gracz od dłuższej chwili nie robi postępu i trzeba mu pokazać, co ma zrobić.</summary>
        public bool NeedsHint => idleS >= content.HintAfterS;

        /// <summary>Czas do limitu etapu. Etap bez limitu trwa, aż gracz go zakończy.</summary>
        public float RemainingS => Stage.LimitS - elapsedS;

        /// <summary>Zwraca true w chwili, w której trzeba powtórzyć polecenie. Czas bez postępu nie płynie, gdy gracz słucha.</summary>
        public bool Update(float deltaS, bool isPlayerListening)
        {
            elapsedS += deltaS;
            idleS += isPlayerListening ? 0 : deltaS;
            bool isRepeatDue = !isRepeated && idleS >= content.RepeatAfterS;
            isRepeated |= isRepeatDue;
            return isRepeatDue;
        }

        /// <summary>Gracz zrobił postęp: czas do podpowiedzi liczy się od nowa.</summary>
        public void Progress()
        {
            idleS = 0;
            isRepeated = false;
        }

        public void Next()
        {
            index = Math.Min(index + 1, content.Stages.Count - 1);
            elapsedS = 0;
            Progress();
        }
    }
}
