using System;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Bieg dźwigni obrotu i haka: 0 to postój, 1 wolno, 2 szybciej. Dodatni obrót to lewo, dodatni hak to góra.</summary>
    public readonly struct CraneCommand
    {
        public static readonly CraneCommand Standstill = new CraneCommand(0, 0);

        public readonly int Slew;
        public readonly int Hoist;

        public CraneCommand(int slew, int hoist)
        {
            Slew = slew;
            Hoist = hoist;
        }

        public int this[Lever lever] => lever == Lever.Slew ? Slew : Hoist;
    }

    public enum Lever
    {
        Slew,
        Hoist,
    }

    /// <summary>Ruch żurawia i ładunku bez grafiki: prędkości, ograniczenia i odłożenie na podpory.</summary>
    public sealed class CraneState
    {
        /// <summary>Droga ładunku, od której zaczyna się etap „Stocznia staje”.</summary>
        public const float Halfway = 0.5f;

        /// <summary>Pomoc sceny ustawia ładunek dokładniej, niż wymaga zaliczenie.</summary>
        private const float HelpToleranceDeg = 0.5f;

        /// <summary>Ostatni metr nad podporami pomoc sceny opuszcza wolno.</summary>
        private const float SoftLandingM = 1;

        private readonly float yardRadiusM;
        private readonly float yardDeg;
        private readonly float yardBottomM;
        private readonly float supportsRadiusM;
        private readonly float supportsDeg;
        private readonly float supportsHeightM;
        private readonly float toleranceDeg;
        private readonly float slowNearDeg;
        private readonly float lowestM;
        private readonly float highestM;
        private readonly float[] playerSlew;
        private readonly float[] playerHoist;
        private readonly float[] helpSlew;
        private readonly float[] helpHoist;

        public CraneState()
        {
            Json space = SceneContent.Get(1).Json["przestrzen"];
            Json crane = SceneContent.Get(1).Json["zuraw"];
            yardRadiusM = space["plac"]["promien_m"].Number;
            yardDeg = space["plac"]["kat_deg"].Number;
            yardBottomM = space["plac"]["spod_ladunku_m"].Number;
            supportsRadiusM = space["podpory"]["promien_m"].Number;
            supportsDeg = space["podpory"]["kat_deg"].Number;
            supportsHeightM = space["podpory"]["wysokosc_m"].Number;
            // Ładunek obraca się razem z żurawiem, więc ten sam błąd daje i kąt, i przesunięcie. Wiąże ostrzejszy warunek.
            toleranceDeg = Math.Min(space["tolerancja"]["kat_deg"].Number, space["tolerancja"]["polozenie_m"].Number / supportsRadiusM * Mathf.Rad2Deg);
            slowNearDeg = crane["wolno_przy_podporach_deg"].Number;
            lowestM = crane["spod_ladunku_min_m"].Number;
            highestM = crane["spod_ladunku_max_m"].Number;
            playerSlew = crane["obrot_deg_s"].Numbers();
            playerHoist = crane["hak_m_s"].Numbers();
            helpSlew = crane["pomoc_obrot_deg_s"].Numbers();
            helpHoist = crane["pomoc_hak_m_s"].Numbers();
            FullRangeDeg = crane["zakres_obrotu_deg"].Numbers();
            LearningRangeDeg = crane["zakres_nauki_deg"].Numbers();
            SlewRangeDeg = FullRangeDeg;
            SlewDeg = yardDeg;
            LoadBottomM = yardBottomM;
        }

        public float[] FullRangeDeg { get; }

        /// <summary>W nauce dźwigni zakres jest węższy, żeby ładunek nie odjechał z placu.</summary>
        public float[] LearningRangeDeg { get; }

        public float[] SlewRangeDeg { get; set; }

        public float SlewDeg { get; private set; }

        /// <summary>Wysokość spodu ładunku nad ziemią.</summary>
        public float LoadBottomM { get; private set; }

        /// <summary>Czy ładunek wolno już postawić. Wcześniej zatrzymuje się na bezpiecznej wysokości.</summary>
        public bool IsLandingAllowed { get; set; }

        /// <summary>Ruch w ostatniej klatce. Na krańcu zakresu żuraw stoi, choć dźwignia jest wychylona.</summary>
        public CraneCommand Motion { get; private set; }

        public bool IsPlaced => LoadBottomM <= supportsHeightM;

        /// <summary>Droga ładunku: 0 to plac, 1 to podpory.</summary>
        public float Travelled => (SlewDeg - yardDeg) / (supportsDeg - yardDeg);

        /// <summary>Opuszczanie: 0 to wysokość na placu albo wyżej, 1 to podpory.</summary>
        public float LoweredShare => Mathf.Clamp01((yardBottomM - LoadBottomM) / (yardBottomM - supportsHeightM));

        /// <summary>Wysięg zmienia się sam wraz z obrotem, więc graczowi wystarczą dwie dźwignie.</summary>
        public float RadiusM => yardRadiusM + Mathf.Clamp01(Travelled) * (supportsRadiusM - yardRadiusM);

        public bool IsAligned => Math.Abs(MissingDeg) <= toleranceDeg;

        /// <summary>Czas, którego pomoc sceny potrzebuje, żeby odłożyć ładunek.</summary>
        public float SecondsToPlace
        {
            get
            {
                float missingDeg = Math.Abs(MissingDeg);
                float heightM = LoadBottomM - supportsHeightM;
                return Math.Max(0, missingDeg - slowNearDeg) / helpSlew[1] + Math.Min(missingDeg, slowNearDeg) / helpSlew[0]
                    + Math.Max(0, heightM - SoftLandingM) / helpHoist[1] + Math.Min(heightM, SoftLandingM) / helpHoist[0];
            }
        }

        private float MissingDeg => supportsDeg - SlewDeg;

        private bool IsBelowSafeHeight => LoadBottomM < lowestM;

        /// <summary>Ustawia żuraw na podanej części drogi, a na jej końcu odkłada ładunek.</summary>
        public void JumpTo(float travelled)
        {
            SlewDeg = yardDeg + travelled * (supportsDeg - yardDeg);
            if (travelled >= 1)
            {
                SlewDeg = supportsDeg;
                LoadBottomM = supportsHeightM;
            }
        }

        public void Update(float deltaS, CraneCommand command, bool isHelping)
        {
            if (IsPlaced)
            {
                Motion = CraneCommand.Standstill;
                return;
            }
            float slewDeg = SlewDeg;
            float loadBottomM = LoadBottomM;
            int slew = LimitSlew(command.Slew);
            // Nisko opuszczony ładunek nie może wyjechać poza podpory.
            float minDeg = IsBelowSafeHeight ? supportsDeg - toleranceDeg : SlewRangeDeg[0];
            float maxDeg = IsBelowSafeHeight ? supportsDeg + toleranceDeg : SlewRangeDeg[1];
            SlewDeg = Mathf.Clamp(SlewDeg + Speed(isHelping ? helpSlew : playerSlew, slew) * deltaS, minDeg, maxDeg);
            LoadBottomM = Mathf.Clamp(LoadBottomM + Speed(isHelping ? helpHoist : playerHoist, command.Hoist) * deltaS,
                IsAligned && IsLandingAllowed ? supportsHeightM : lowestM, highestM);
            Motion = new CraneCommand(SlewDeg == slewDeg ? 0 : slew, LoadBottomM == loadBottomM ? 0 : command.Hoist);
        }

        /// <summary>Ruch, którym pomoc sceny prowadzi ładunek na podpory.</summary>
        public CraneCommand NextMove()
        {
            if (IsPlaced)
            {
                return CraneCommand.Standstill;
            }
            if (!IsAligned || (Math.Abs(MissingDeg) > HelpToleranceDeg && !IsBelowSafeHeight))
            {
                return new CraneCommand(MissingDeg > 0 ? 2 : -2, 0);
            }
            return new CraneCommand(0, LoadBottomM > supportsHeightM + SoftLandingM ? -2 : -1);
        }

        /// <summary>Blisko podpór zostaje tylko wolny bieg, żeby łatwiej było trafić.</summary>
        private int LimitSlew(int gear) => Math.Abs(MissingDeg) <= slowNearDeg ? Math.Sign(gear) : gear;

        private static float Speed(float[] gears, int gear) => gear == 0 ? 0 : Math.Sign(gear) * gears[Math.Abs(gear) - 1];
    }
}
