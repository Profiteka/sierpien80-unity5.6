using System;
using System.Collections.Generic;

namespace Sierpien80
{
    /// <summary>
    /// Przebieg sceny 1 bez grafiki i dźwięku: etapy, kwestie, polecenia, podpowiedzi i pomoc sceny.
    /// Scena podaje położenia dźwigni i czas, a w zamian dostaje zdarzenia.
    /// </summary>
    public sealed class CraneStory : SceneStory
    {
        public const string LearnSlew = "nauka_obrotu";
        public const string LearnHoist = "nauka_haka";
        public const string TurnRight = "obroc_w_prawo";
        public const string TurnLeft = "obroc_w_lewo";
        public const string Lower = "opusc";
        public const string Help = "pomoc";

        /// <summary>Tyle trzeba poruszać dźwignią, żeby zobaczyć, co robi.</summary>
        private const float LearningS = 1;

        /// <summary>Część zadania, którą liczymy jako postęp.</summary>
        private const float ProgressStep = 0.015f;

        /// <summary>Zapas czasu, żeby pomoc sceny skończyła przed limitem etapu.</summary>
        private const float HelpMarginS = 2;

        private static readonly List<StoryEvent> Nothing = new List<StoryEvent>();

        private float slewUseS;
        private float hoistUseS;
        private float bestProgress;
        private bool isHelping;

        public CraneStory(string startStage) : base(SceneContent.Get(1), startStage) => BeginStage();

        public CraneState Crane { get; } = new CraneState();

        /// <summary>Czy gracz ma teraz zadanie z ładunkiem.</summary>
        public bool IsTransporting => Stage.Instruction != null && !Crane.IsPlaced;

        /// <summary>Bieżące polecenie dla gracza. Klucze odpowiadają tekstom w interfejs.json.</summary>
        public string Task
        {
            get
            {
                if (!IsRunning)
                {
                    return null;
                }
                if (IsLearning)
                {
                    return slewUseS < LearningS ? LearnSlew : hoistUseS < LearningS ? LearnHoist : null;
                }
                if (!IsTransporting)
                {
                    return null;
                }
                if (isHelping)
                {
                    return Help;
                }
                if (Crane.IsAligned)
                {
                    // Opuszczać można dopiero wtedy, gdy powie o tym lektor.
                    return Crane.IsLandingAllowed ? Lower : null;
                }
                return Crane.Travelled < 1 ? TurnRight : TurnLeft;
            }
        }

        /// <summary>Ruch dźwigni, który trzeba pokazać graczowi strzałką. Przy nauce strzałka jest od razu.</summary>
        public CraneCommand Hint => Task != null && (IsLearning || Clock.NeedsHint) ? MoveFor(Task) : CraneCommand.Standstill;

        /// <summary>Ruch, który sygnalista pokazuje rękami.</summary>
        public CraneCommand Signal => HelpMove ?? (Task == null || IsLearning ? CraneCommand.Standstill : MoveFor(Task));

        /// <summary>Ruch wykonywany za gracza albo null, gdy żurawiem steruje gracz.</summary>
        public CraneCommand? HelpMove => isHelping && !Crane.IsPlaced ? Crane.NextMove() : (CraneCommand?)null;

        public override bool IsHelping => isHelping;

        protected override bool IsGoalReached
        {
            get
            {
                switch (Stage.EndsWhen)
                {
                    case "uzyte_obie_dzwignie":
                        return slewUseS >= LearningS && hoistUseS >= LearningS;
                    case "ladunek_w_polowie_drogi":
                        return Crane.Travelled >= CraneState.Halfway;
                    case "ladunek_na_podporach":
                        return Crane.IsPlaced;
                    case "koniec_przebiegu":
                        return true;
                    default:
                        throw new InvalidOperationException("Nieznany warunek przejścia: " + Stage.EndsWhen);
                }
            }
        }

        private bool IsLearning => Stage.EndsWhen == "uzyte_obie_dzwignie";

        private bool IsLandingStage => Stage.EndsWhen == "ladunek_na_podporach";

        /// <summary>Postęp zadania od 0 do 2: najpierw droga nad podpory, potem opuszczanie.</summary>
        private float Progress => 1 - Math.Abs(1 - Crane.Travelled) + (Crane.IsAligned ? Crane.LoweredShare : 0);

        public List<StoryEvent> Update(float deltaS, CraneCommand levers, bool someoneSpeaks)
        {
            CraneCommand? help = HelpMove;
            Crane.Update(deltaS, help ?? levers, help.HasValue);
            slewUseS += levers.Slew == 0 ? 0 : deltaS;
            hoistUseS += levers.Hoist == 0 ? 0 : deltaS;
            if (!IsRunning)
            {
                return Nothing;
            }
            List<StoryEvent> events = Advance(deltaS, someoneSpeaks);
            Crane.IsLandingAllowed = IsLandingStage && Script.HasReached(Stage.Instruction);
            if (Progress > bestProgress + ProgressStep)
            {
                bestProgress = Progress;
                Clock.Progress();
            }
            if (IsLandingStage)
            {
                // Pomoc rusza najpóźniej, jak się da: gracz ma jak najwięcej czasu dla siebie.
                isHelping |= Clock.RemainingS <= Crane.SecondsToPlace + HelpMarginS;
            }
            return events;
        }

        public override void NextStage()
        {
            base.NextStage();
            BeginStage();
        }

        private void BeginStage()
        {
            isHelping = false;
            // Gdy graczowi skończył się czas, scena w ciemności przesuwa ładunek do miejsca, od którego zaczyna się etap.
            float start = Stage.Id == "S1-3" ? CraneState.Halfway : Stage.Id == "S1-4" || Stage.Id == "S1-5" ? 1 : 0;
            if (Crane.Travelled < start || (start >= 1 && !Crane.IsPlaced))
            {
                Crane.JumpTo(start);
            }
            Crane.SlewRangeDeg = IsLearning ? Crane.LearningRangeDeg : Crane.FullRangeDeg;
            bestProgress = Progress;
        }

        private static CraneCommand MoveFor(string task)
        {
            switch (task)
            {
                case LearnSlew:
                case TurnRight:
                    return new CraneCommand(-1, 0);
                case TurnLeft:
                    return new CraneCommand(1, 0);
                case LearnHoist:
                case Lower:
                    return new CraneCommand(0, -1);
                default:
                    return CraneCommand.Standstill;
            }
        }
    }
}
