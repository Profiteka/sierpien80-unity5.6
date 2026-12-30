using System;

namespace Sierpien80
{
    /// <summary>Próba bez gogli: komputer sam prowadzi głowę i dłonie gracza, żeby sprawdzić, czy obie sceny da się skończyć.</summary>
    public static class Rehearsal
    {
        /// <summary>Woła się na początku każdej klatki, zanim ruszy scena. Dostaje czas klatki w sekundach.</summary>
        public static Action<float> Drive { get; set; }

        public static bool IsRunning => Drive != null;
    }
}
