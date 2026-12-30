using System;
using System.Collections.Generic;
using System.Linq;

namespace Sierpien80
{
    /// <summary>
    /// Kwestie i zdarzenia etapu po kolei. Każdy krok czeka, aż skończy się poprzednia kwestia, potem jeszcze podany czas,
    /// a czasem także na zdarzenie w scenie. Odpowiedzi rozmówców nie mają kolejności, więc tu ich nie ma.
    /// </summary>
    public sealed class StageScript
    {
        private readonly List<ScriptStep> steps;
        private readonly HashSet<string> happened = new HashSet<string>();
        private int index;
        private float waitedS;

        public StageScript(IEnumerable<ScriptStep> steps) => this.steps = steps.Where(step => step.WhenAsked == null).ToList();

        /// <summary>Wszystkie kroki już się zaczęły. Ostatnia kwestia może jeszcze trwać.</summary>
        public bool IsFinished => index == steps.Count;

        /// <summary>Zdarzenie, bez którego następny krok nie ruszy, albo null.</summary>
        public string WaitsFor => !IsFinished && steps[index].WaitsFor != null && !happened.Contains(steps[index].WaitsFor) ? steps[index].WaitsFor : null;

        public void Signal(string happening) => happened.Add(happening);

        /// <summary>Czy dana kwestia już padła albo właśnie pada.</summary>
        public bool HasReached(string line) => steps.Take(index).Any(step => step.Line == line);

        /// <summary>Najkrótszy czas do końca pozostałych kroków.</summary>
        public float RemainingS(Func<string, float> lengthOf) => steps.Skip(index).Sum(step => step.AfterS + (step.Line != null ? lengthOf(step.Line) : 0));

        /// <summary>Zwraca krok, na który przyszła pora, albo null.</summary>
        public ScriptStep Update(float deltaS, bool someoneSpeaks)
        {
            if (IsFinished || someoneSpeaks || WaitsFor != null)
            {
                return null;
            }
            waitedS += deltaS;
            ScriptStep step = steps[index];
            if (waitedS < step.AfterS)
            {
                return null;
            }
            waitedS = 0;
            index++;
            return step;
        }
    }
}
