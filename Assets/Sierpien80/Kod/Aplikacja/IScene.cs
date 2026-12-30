using System;

namespace Sierpien80
{
    /// <summary>Scena w goglach. Powstaje, gdy obraz jest zasłonięty.</summary>
    public interface IScene
    {
        /// <summary>Miejsce gracza w tym etapie.</summary>
        PlayerStart Start { get; }

        /// <summary>Etap działającej sceny, na przykład „S1-3”.</summary>
        string StageName { get; }

        /// <summary>Numer kwestii, która teraz pada, albo <c>null</c>.</summary>
        string Saying { get; }

        /// <summary>Przyciski, które da się teraz wybrać.</summary>
        ButtonPointer Buttons { get; }

        /// <summary>Gracz stoi już na miejscu, a obraz jest jeszcze ciemny.</summary>
        void Prepare();

        void Update(float deltaS);

        void Dispose();
    }

    /// <summary>Co scena może zrobić z całą aplikacją.</summary>
    public sealed class SceneActions
    {
        /// <summary>Wygasza obraz i zaczyna podaną scenę od początku.</summary>
        public Action<int> GoTo;
        /// <summary>Wraca do ekranu startowego.</summary>
        public Action Leave;
        /// <summary>Krótkie ściemnienie. To, co podasz, dzieje się po ciemku.</summary>
        public Action<Action> Blink;
    }
}
