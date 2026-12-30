using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Odtwarza kwestie i podaje nazwę obrazka z napisem pasującym do chwili nagrania.
    /// Gdy pliku z głosem brakuje, zostają same napisy.
    /// </summary>
    public sealed class SpeechPlayer
    {
        /// <summary>Ostatni napis zostaje chwilę po głosie, żeby dało się go doczytać.</summary>
        private const float LingerS = 1.2f;
        /// <summary>W syntezowanym głosie megafonu cisza na końcu pliku nie należy do kwestii.</summary>
        private const string Megaphone = "M2-01";

        private readonly AudioSource source;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private Line line;
        private float lengthS;
        private float elapsedS;

        public SpeechPlayer(SoundStage stage, IEnumerable<Line> lines)
        {
            source = stage.NewSource("Mowa");
            foreach (Line item in lines)
            {
                AudioClip clip = SoundStage.Clip("mowa/" + item.Id);
                if (clip != null)
                {
                    clip.LoadAudioData();
                }
                clips[item.Id] = clip;
            }
        }

        /// <summary>Czy ktoś właśnie mówi. Ostatni napis może zostać na tabliczce dłużej.</summary>
        public bool IsSpeaking => line != null && elapsedS < lengthS;

        /// <summary>Kwestia, której napis jest na tabliczce, albo <c>null</c>.</summary>
        public Line Current => line;

        /// <summary>Nazwa obrazka z napisem na tę chwilę, na przykład „L1-01_2”, albo <c>null</c>.</summary>
        public string Subtitle
        {
            get
            {
                if (line == null)
                {
                    return null;
                }
                int part = 0;
                while (line.SubtitleStartsS != null && part < line.SubtitleStartsS.Length && elapsedS >= line.SubtitleStartsS[part])
                {
                    part++;
                }
                return line.Id + "_" + part;
            }
        }

        /// <param name="place">Miejsce w świecie Unity, z którego dobiega głos. Bez niego słychać go tak samo z każdej strony, jak lektora.</param>
        public void Play(Line next, Vector3? place = null)
        {
            Stop();
            line = next;
            elapsedS = 0;
            AudioClip clip = clips.TryGetValue(next.Id, out AudioClip found) ? found : null;
            lengthS = clip == null || next.Id == Megaphone ? next.LengthS : clip.length;
            if (clip != null)
            {
                source.clip = clip;
                source.volume = 1;
                source.spatialBlend = place.HasValue ? 1 : 0;
                source.transform.position = place ?? Vector3.zero;
                source.Play();
            }
        }

        public void Stop()
        {
            source.Stop();
            line = null;
        }

        public void Update(float deltaS)
        {
            if (line == null)
            {
                return;
            }
            elapsedS += deltaS;
            // Zegarem jest nagranie. W przyspieszonej próbie bez gogli liczy się tylko czas sceny.
            if (source.isPlaying && !Rehearsal.IsRunning)
            {
                elapsedS = source.time;
            }
            if (elapsedS >= lengthS + LingerS)
            {
                line = null;
            }
        }
    }
}
