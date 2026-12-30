using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Żółte dymki nad ludźmi, których można zapytać.</summary>
    public sealed class SpeakerMarks
    {
        private const float SizeM = 0.3f;
        private const float HeightM = 2.08f;
        /// <summary>Stoczniowiec stoi za kratą, więc jego dymek jest wysunięty przed pręty.</summary>
        private const float AheadOfBarsM = 0.55f;
        /// <summary>Wielkość dymku: ktoś, kogo można zapytać, ktoś wskazany promieniem i ktoś, kto już odpowiedział.</summary>
        private const float Waiting = 1;
        private const float Aimed = 1.35f;
        private const float Answered = 0.6f;
        /// <summary>Dymki, na które gracz ma teraz zwrócić uwagę, są większe i pulsują.</summary>
        private const float Urgent = 1.3f;
        private const float UrgentSwing = 0.16f;
        private const float GrowthPerS = 9;

        private readonly IReadOnlyList<Speaker> speakers;
        private readonly Transform[] marks;
        private readonly float[] scales;
        private readonly HashSet<Speaker> answered = new HashSet<Speaker>();
        private float clockS;

        public SpeakerMarks(Transform parent, IReadOnlyList<Speaker> speakers, Vector2 player)
        {
            this.speakers = speakers;
            marks = new Transform[speakers.Count];
            scales = new float[speakers.Count];
            Material bubble = Materials.Panel(Pictures.Load("rysunek/dymek"), false, 0);
            Mesh quad = Scenery.Quad(SizeM, SizeM);
            for (int i = 0; i < marks.Length; i++)
            {
                Vector2 place = speakers[i].Place;
                float turn = Curves.Towards(place, player);
                float ahead = speakers[i].Kind == GateStory.Worker ? AheadOfBarsM : 0;
                marks[i] = Scenery.AddRenderer(parent, "Dymek", quad, bubble).transform;
                marks[i].localPosition = Curves.ToUnity(new Vector3(place.x + Mathf.Sin(turn) * ahead, HeightM, place.y + Mathf.Cos(turn) * ahead));
                marks[i].localRotation = Quaternion.Euler(0, -turn * Mathf.Rad2Deg, 0);
                marks[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Ta osoba już odpowiedziała. Jej dymek maleje, ale dalej można ją zapytać.</summary>
        public void SetAnswered(Speaker speaker) => answered.Add(speaker);

        /// <param name="isOpen">Czy teraz można pytać ludzi.</param>
        /// <param name="isAimedAt">Czy gracz celuje w osobę o tym numerze.</param>
        /// <param name="isUrgent">Czy tę osobę trzeba pokazać wyraźniej.</param>
        public void Update(float deltaS, bool isOpen, Func<int, bool> isAimedAt, Func<Speaker, bool> isUrgent)
        {
            clockS += deltaS;
            for (int i = 0; i < marks.Length; i++)
            {
                float wanted = isOpen ? SizeOf(speakers[i], isAimedAt(i), isUrgent(speakers[i])) : 0;
                scales[i] += (wanted - scales[i]) * Mathf.Min(1, deltaS * GrowthPerS);
                marks[i].gameObject.SetActive(scales[i] > 0.01f);
                marks[i].localScale = Vector3.one * scales[i];
            }
        }

        private float SizeOf(Speaker speaker, bool isAimed, bool isUrgent)
        {
            if (isAimed)
            {
                return Aimed;
            }
            return isUrgent ? Urgent + UrgentSwing * Mathf.Sin(clockS * Mathf.PI * 2) : answered.Contains(speaker) ? Answered : Waiting;
        }
    }

    /// <summary>Żółty pierścień na kracie: tędy gracz podaje paczkę. Jest tuż przed prętami, tam, gdzie brat wyciąga dłoń.</summary>
    public sealed class HandoverMark
    {
        private const float RadiusM = 0.17f;
        private const float BeforeBarsM = 0.06f;
        private const float CalmPulse = 0.05f;
        private const float UrgentPulse = 0.16f;

        private readonly GameObject ring;
        private float clockS;

        public HandoverMark(Transform parent, GateSpace space)
        {
            ring = Scenery.AddRenderer(parent, "Pierscien_podania", Shapes.Hoop(RadiusM, 0.009f), Materials.Unlit(Palette.Hint));
            ring.transform.localPosition = Curves.ToUnity(new Vector3(space.Handover.x, space.Handover.y, space.GateZ + BeforeBarsM));
            ring.SetActive(false);
        }

        public void Update(float deltaS, bool isVisible, bool isUrgent)
        {
            clockS += deltaS;
            ring.SetActive(isVisible);
            ring.transform.localScale = Vector3.one * (1 + (isUrgent ? UrgentPulse : CalmPulse) * Mathf.Sin(clockS * Mathf.PI * 2));
        }
    }

    /// <summary>Napisy i polecenia w scenie 2: pod osobą, która mówi, albo tam, gdzie gracz patrzy.</summary>
    public sealed class SubtitleStand
    {
        /// <summary>Tabliczka, która krąży wokół gracza, trochę poniżej wzroku. Przed kratą wisi niżej, żeby nie zasłaniać dłoni z kartkami.</summary>
        private const float DistanceM = 1.2f;
        private const float PitchDeg = -13;
        private const float PitchBelowHandsDeg = -20;
        /// <summary>Przy kracie nie ma na nią miejsca, więc inna tabliczka wisi na prętach, z lewej strony brata.</summary>
        private const float AsideM = 0.33f;
        private const float BeforeBarsM = 0.12f;
        private const float AboveEyesM = 0.06f;
        private const float BarsTurnDeg = 20;
        /// <summary>Tabliczka staje pod osobą, która mówi, jeśli gracz ma ją w polu widzenia.</summary>
        private const float InViewDeg = 42;

        private readonly GateSpace space;
        private readonly float eyesM;
        private readonly SubtitlePlate around;
        private readonly SubtitlePlate atBars;
        private readonly GazeFollower direction = new GazeFollower();
        private Vector2 player;
        private bool isAtBars;
        private bool hasMoved;
        private bool wasShown;
        private float pitchDeg = PitchDeg;

        public SubtitleStand(Transform parent, GateSpace space, float eyesM)
        {
            this.space = space;
            this.eyesM = eyesM;
            around = new SubtitlePlate(parent, "brama", "L2-01_0");
            atBars = new SubtitlePlate(parent, "krata", "L2-05_0");
        }

        /// <summary>Nowy etap: gracz mógł zmienić miejsce i patrzeć teraz gdzie indziej.</summary>
        public void Begin(string place)
        {
            hasMoved = true;
            player = space.PlayerPlace(place);
            isAtBars = place == GateScene.AtBars;
            pitchDeg = place == GateScene.BeforeBars ? PitchBelowHandsDeg : PitchDeg;
            atBars.Root.localPosition = Curves.ToUnity(new Vector3(player.x - AsideM, eyesM + AboveEyesM, space.GateZ + BeforeBarsM));
            atBars.Root.localRotation = Quaternion.Euler(0, -BarsTurnDeg, 0);
        }

        /// <param name="gazeDeg">Kierunek, w którym patrzy gracz.</param>
        /// <param name="voice">Miejsce osoby, która mówi, albo <c>null</c>, gdy to lektor.</param>
        public void Update(float deltaS, float gazeDeg, Vector2? voice, string subtitle, string task)
        {
            (isAtBars ? around : atBars).Show(null, null);
            (isAtBars ? atBars : around).Show(subtitle, task);
            bool isShown = subtitle != null || task != null;
            float wanted = WantedDeg(gazeDeg, voice);
            if ((isShown && !wasShown) || hasMoved)
            {
                hasMoved = false;
                direction.JumpTo(wanted);
            }
            else
            {
                direction.Update(deltaS, wanted);
            }
            wasShown = isShown;
            Quaternion look = Quaternion.Euler(-pitchDeg, -direction.TurnDeg, 0);
            around.Root.localPosition = new Vector3(player.x, eyesM, -player.y) + look * Vector3.forward * DistanceM;
            around.Root.localRotation = look;
        }

        private float WantedDeg(float gazeDeg, Vector2? voice)
        {
            if (voice == null)
            {
                return gazeDeg;
            }
            float voiceDeg = Mathf.Atan2(player.x - voice.Value.x, player.y - voice.Value.y) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(gazeDeg, voiceDeg)) < InViewDeg ? voiceDeg : gazeDeg;
        }
    }
}
