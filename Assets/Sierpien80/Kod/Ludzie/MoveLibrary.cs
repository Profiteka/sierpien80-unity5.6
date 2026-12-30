using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Jeden ruch: długość pętli, przerwy między seriami i chwila uderzenia narzędzia.</summary>
    public sealed class Move
    {
        public int Row;
        public string Name;
        public float LoopS;

        /// <summary>Gra tyle pętli z każdych <see cref="SeriesLength"/>. Zero oznacza ruch bez przerw.</summary>
        public int SeriesPlays;
        public int SeriesLength;

        /// <summary>Część pętli, w której narzędzie uderza. Liczba ujemna oznacza brak uderzeń.</summary>
        public float StrikeAt;

        /// <summary>Czy postać pokazuje w tym ruchu rzecz trzymaną w dłoniach.</summary>
        public bool ShowsProp;

        /// <summary>Część pętli w danej chwili. W przerwie między seriami postać czeka w pozie z początku pętli.</summary>
        public float PhaseAt(float clockS, float offset)
        {
            float beat = BeatAt(clockS, offset);
            return IsPlaying(beat) ? Curves.Fraction(beat) : 0;
        }

        /// <summary>Czy narzędzie uderzyło w ciągu ostatnich <paramref name="deltaS"/> sekund. Dzięki temu uderzenie widać i słychać razem.</summary>
        public bool HasStruck(float clockS, float deltaS, float offset)
        {
            if (StrikeAt < 0)
            {
                return false;
            }
            float strike = Mathf.Floor(BeatAt(clockS, offset) - StrikeAt);
            return strike > Mathf.Floor(BeatAt(clockS - deltaS, offset) - StrikeAt) && IsPlaying(strike);
        }

        private float BeatAt(float clockS, float offset) => clockS / LoopS + offset * (SeriesPlays > 0 ? SeriesLength : 1);

        private bool IsPlaying(float beat) => SeriesPlays <= 0 || Mathf.Repeat(Mathf.Floor(beat), SeriesLength) < SeriesPlays;
    }

    /// <summary>
    /// Ruchy zapisane w teksturze: pozioma oś to czas pętli, a wiersze to kości. Dzięki temu setki postaci
    /// poruszają się bez pracy procesora. Te same ruchy jako pozy służą osobom, które liczy procesor.
    /// </summary>
    public sealed class MoveLibrary
    {
        /// <summary>Na tyle póz dzielimy pętlę. Pozy pośrednie wylicza karta graficzna.</summary>
        public const int Frames = 64;

        public readonly Texture2D Texture;
        private readonly Move[] moves;
        private readonly Dictionary<string, Move> byName = new Dictionary<string, Move>();
        private readonly float[] stances;

        public MoveLibrary(DataFile people)
        {
            Json list = people.Json("ruchy.spis");
            moves = new Move[list.Count];
            for (int i = 0; i < moves.Length; i++)
            {
                Json item = list[i];
                moves[i] = new Move
                {
                    Row = i,
                    Name = item["nazwa"].Text,
                    LoopS = item["petla"].Number,
                    SeriesPlays = (int)item["gra"].Number,
                    SeriesLength = (int)item["z"].Number,
                    StrikeAt = item["uderza"].Number,
                    ShowsProp = item["rzecz"].Number > 0,
                };
                byName[moves[i].Name] = moves[i];
            }
            stances = people.Floats("ruchy.postawy");
            Texture = new Texture2D(Frames, Skeleton.BoneCount * 3 * moves.Length, TextureFormat.RGBAHalf, false, true)
            {
                name = "Ruchy",
                // W poziomie pętla się zamyka i łączy sąsiednie pozy. Wiersze czytamy dokładnie ze środka.
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            Texture.SetPixelData(people.Bytes("ruchy.macierze"), 0);
            Texture.Apply(false, true);
        }

        public Move this[string name] => byName.TryGetValue(name, out Move move) ? move : throw new ArgumentException($"Ruchu „{name}” nie ma w bibliotece");

        /// <summary>Zapis ruchu i jego chwili w jednej liczbie, tak jak czyta go program cieniujący.</summary>
        public float At(Move move, float phase) => move.Row + Mathf.Min(0.9999f, Mathf.Max(0, phase));

        public float At(string name, float phase) => At(this[name], phase);

        /// <summary>Wpisuje do <paramref name="target"/> pozę z podanej chwili pętli.</summary>
        public void Pose(Move move, float phase, Stance target)
        {
            float at = Curves.Fraction(phase) * Frames;
            int frame = Mathf.Min(Frames - 1, (int)at);
            float share = at - frame;
            int first = (move.Row * Frames + frame) * Stance.Size;
            int second = (move.Row * Frames + (frame + 1) % Frames) * Stance.Size;
            for (int i = 0; i < Stance.Size; i++)
            {
                target.Values[i] = stances[first + i] + (stances[second + i] - stances[first + i]) * share;
            }
        }

        public void Dispose() => UnityEngine.Object.Destroy(Texture);
    }
}
