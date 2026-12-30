using System.Collections.Generic;
using System.Linq;

namespace Sierpien80
{
    /// <summary>
    /// Przebieg sceny 2 bez grafiki i dźwięku: kogo gracz pyta, kto odpowiada, kiedy scena podpowiada i pomaga.
    /// Scena podaje to, co zrobił gracz, a w zamian dostaje zdarzenia.
    /// </summary>
    public sealed class GateStory : SceneStory
    {
        public const string Worker = "stoczniowiec";
        public const string Help = "pomoc";

        private const string ParcelGiven = "paczka_podana";

        /// <summary>Zapas czasu, żeby z pomocą sceny wszystkie kwestie skończyły się przed limitem etapu.</summary>
        private const float HelpMarginS = 3;

        private static readonly List<StoryEvent> Nothing = new List<StoryEvent>();

        private readonly List<StoryEvent> events = new List<StoryEvent>();
        private string pendingAsk;
        private bool hasAskedResident;
        private bool isHelping;

        public GateStory(string startStage) : base(SceneContent.Get(2), startStage)
        {
        }

        /// <summary>Czy ludzi można teraz wskazywać i pytać.</summary>
        public bool CanAsk => IsRunning && Script.WaitsFor == Worker;

        /// <summary>Czy brat może przyjąć paczkę.</summary>
        public bool IsParcelAwaited => IsRunning && Script.WaitsFor == ParcelGiven;

        /// <summary>Czy trzeba wyraźniej pokazać graczowi, co ma zrobić.</summary>
        public bool NeedsHint => (CanAsk || IsParcelAwaited) && Clock.NeedsHint;

        public override bool IsHelping => isHelping;

        /// <summary>Bieżące polecenie dla gracza. Klucze odpowiadają tekstom w interfejs.json.</summary>
        public string Task
        {
            get
            {
                if (!IsRunning)
                {
                    return null;
                }
                if (CanAsk)
                {
                    return hasAskedResident ? "zapytaj_przy_bramie" : "zapytaj";
                }
                if (IsParcelAwaited)
                {
                    return isHelping ? Help : "podaj_paczke";
                }
                if (Stage.Instruction == null)
                {
                    return Stage.Place == "przed_krata" ? "czekaj" : null;
                }
                return IsGivingName ? "podajesz_nazwisko" : null;
            }
        }

        protected override bool IsGoalReached => Script.IsFinished;

        /// <summary>Stoczniowiec zapytał o nazwisko i czeka na odpowiedź gracza.</summary>
        private bool IsGivingName => !Script.IsFinished && Stage.Steps.Any(step => step.WaitsFor == Worker && Script.HasReached(step.Line));

        public List<StoryEvent> Update(float deltaS, string asked, bool hasGivenParcel, bool someoneSpeaks)
        {
            if (!IsRunning)
            {
                return Nothing;
            }
            if (hasGivenParcel)
            {
                Script.Signal(ParcelGiven);
            }
            events.Clear();
            string answer = AnswerTo(asked, someoneSpeaks);
            if (answer != null)
            {
                events.Add(new StoryEvent(StoryEventKind.Line, answer));
            }
            events.AddRange(Advance(deltaS, someoneSpeaks || answer != null));
            isHelping |= Script.WaitsFor != null && Clock.RemainingS <= Script.RemainingS(line => Content.Lines[line].LengthS) + HelpMarginS;
            if (isHelping)
            {
                // Stoczniowiec sam zagaduje gracza. Z paczką scena czeka, aż brat po nią sięgnie.
                Script.Signal(Worker);
            }
            return events;
        }

        public override void NextStage()
        {
            base.NextStage();
            pendingAsk = null;
            isHelping = false;
        }

        /// <summary>Pytanie zadane w trakcie cudzej kwestii czeka na jej koniec. Liczy się ostatnie.</summary>
        private string AnswerTo(string asked, bool someoneSpeaks)
        {
            if (!CanAsk)
            {
                return null;
            }
            pendingAsk = asked ?? pendingAsk;
            if (pendingAsk == null || someoneSpeaks)
            {
                return null;
            }
            string addressee = pendingAsk;
            pendingAsk = null;
            Clock.Progress();
            if (addressee == Worker)
            {
                Script.Signal(Worker);
                return null;
            }
            hasAskedResident = true;
            return Stage.Steps.FirstOrDefault(step => step.WhenAsked == addressee)?.Line;
        }
    }
}
