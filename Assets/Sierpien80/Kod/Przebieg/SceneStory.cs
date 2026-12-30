using System.Collections.Generic;

namespace Sierpien80
{
    public enum StoryEventKind
    {
        Line,
        Cue,

        /// <summary>Obraz ma zgasnąć. W ciemności scena woła <see cref="SceneStory.NextStage"/>.</summary>
        StageEnd,
    }

    /// <summary>Zdarzenie, które scena ma odegrać.</summary>
    public readonly struct StoryEvent
    {
        public readonly StoryEventKind Kind;
        public readonly string Name;

        public StoryEvent(StoryEventKind kind, string name = null)
        {
            Kind = kind;
            Name = name;
        }
    }

    /// <summary>
    /// Wspólna część przebiegu obu scen, bez grafiki i dźwięku: etapy, kwestie po kolei, powtórka polecenia i limit czasu.
    /// Dana scena decyduje, co jest zadaniem, postępem i celem etapu.
    /// </summary>
    public abstract class SceneStory
    {
        protected readonly StageClock Clock;
        protected readonly SceneContent Content;
        protected StageScript Script;

        private readonly List<StoryEvent> events = new List<StoryEvent>();
        private bool hasStageEnded;

        protected SceneStory(SceneContent content, string startStage)
        {
            Content = content;
            Clock = new StageClock(content, startStage);
            Script = new StageScript(Stage.Steps);
        }

        public Stage Stage => Clock.Stage;

        /// <summary>Etap bez warunku przejścia kończy scenę.</summary>
        public bool IsOver => Stage.EndsWhen == null;

        /// <summary>Czy scena wykonuje już zadanie za gracza, więc nie ma po co powtarzać polecenia.</summary>
        public abstract bool IsHelping { get; }

        /// <summary>Czy etap trwa: obraz jeszcze nie gaśnie, a scena się nie skończyła.</summary>
        protected bool IsRunning => !IsOver && !hasStageEnded;

        /// <summary>Czy gracz albo scena zrobili to, na czym polega etap.</summary>
        protected abstract bool IsGoalReached { get; }

        private bool KnowsTask => Stage.Instruction == null ? Script.IsFinished : Script.HasReached(Stage.Instruction);

        /// <summary>Woła się po końcu etapu, gdy obraz jest wygaszony.</summary>
        public virtual void NextStage()
        {
            Clock.Next();
            Script = new StageScript(Stage.Steps);
            hasStageEnded = false;
        }

        /// <summary>Dodaje czas trwającemu etapowi i zwraca to, na co przyszła pora.</summary>
        protected List<StoryEvent> Advance(float deltaS, bool someoneSpeaks)
        {
            events.Clear();
            ScriptStep step = Script.Update(deltaS, someoneSpeaks);
            if (step?.Line != null)
            {
                events.Add(new StoryEvent(StoryEventKind.Line, step.Line));
            }
            if (step?.Cue != null)
            {
                events.Add(new StoryEvent(StoryEventKind.Cue, step.Cue));
            }
            if (Clock.Update(deltaS, someoneSpeaks || !KnowsTask) && Stage.Instruction != null && !IsHelping)
            {
                events.Add(new StoryEvent(StoryEventKind.Line, Stage.Instruction));
            }
            // Lektor kończy zdanie, zanim zgaśnie obraz. Limit etapu nie czeka.
            bool isSaid = Script.IsFinished && !someoneSpeaks && step == null;
            if ((IsGoalReached && isSaid) || Clock.RemainingS <= 0)
            {
                hasStageEnded = true;
                events.Add(new StoryEvent(StoryEventKind.StageEnd));
            }
            return events;
        }
    }
}
