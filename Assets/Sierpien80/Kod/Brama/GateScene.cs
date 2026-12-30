using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Scena 2: tłum pod zamkniętą bramą wieczorem 27 sierpnia. Gracz pyta ludzi, czeka na wywołanie brata
    /// i podaje mu paczkę przez kratę. Przebieg prowadzi <see cref="GateStory"/>, a ta klasa pokazuje go i odgrywa.
    /// </summary>
    public sealed class GateScene : IScene
    {
        public const string InCrowd = "w_tlumie";
        public const string BeforeBars = "przed_krata";
        public const string AtBars = "przy_kracie";

        /// <summary>Oczy osoby stojącej. Tak samo wysoko dla kogoś, kto naprawdę siedzi na krześle.</summary>
        public const float StandingEyesM = 1.65f;

        private const float MouthM = 1.6f;
        /// <summary>Przycisk wyjścia jest z prawej strony gracza i idzie za nim, gdy zmienia się miejsce.</summary>
        private const float ExitDeg = -82;
        private const float ExitDistanceM = 1.2f;
        private const float ExitHeightM = 1.05f;
        /// <summary>Rozjaśnienie ludzi, których można zapytać, i osoby wskazanej promieniem.</summary>
        private const float OpenGlow = 0.15f;
        private const float AimedGlow = 0.6f;

        private readonly GameObject root;
        private readonly PlayerRig rig;
        private readonly SceneActions actions;
        private readonly SceneContent content = SceneContent.Get(2);
        private readonly GateSpace space;
        private readonly GateStory story;
        private readonly GatePeople people;
        private readonly SoundStage sounds;
        private readonly SpeechPlayer speech;
        private readonly GateSounds gateSounds;
        private readonly PersonPointer persons;
        private readonly ButtonPointer buttons;
        private readonly SpeakerMarks marks;
        private readonly Parcel parcel;
        private readonly HandoverMark handover;
        private readonly SoundSign megaphone;
        private readonly SubtitleStand subtitles;
        private readonly PanelButton exit;
        private readonly HandModel[] hands;
        private readonly Vector3 horns;
        /// <summary>Osoba, którą gracz zapytał jako ostatnią, i ta, która właśnie odpowiada.</summary>
        private Speaker asked;
        private Speaker answering;
        private Vector2? voicePlace;
        private bool wasOpen;
        private bool wasHinting;

        public GateScene(PlayerRig rig, HandShapes shapes, SceneActions actions, string startStage)
        {
            this.rig = rig;
            this.actions = actions;
            root = new GameObject("Scena_2");
            Transform home = root.transform;
            Json scene = content.Json;
            DataFile data = DataFile.Load("brama");
            Atmosphere.SetDusk(scene);
            space = new GateSpace(scene);
            story = new GateStory(startStage);
            _ = new GateScenery(home, data, scene);
            people = new GatePeople(home, new PieceLibrary(DataFile.Load("ludzie")), scene, space);
            persons = new PersonPointer(home, rig, people.Speakers);
            buttons = new ButtonPointer(home, rig);
            marks = new SpeakerMarks(home, people.Speakers, space.PlayerPlace(InCrowd));
            parcel = new Parcel(home, data, rig);
            handover = new HandoverMark(home, space);
            subtitles = new SubtitleStand(home, space, StandingEyesM);

            sounds = new SoundStage(home);
            speech = new SpeechPlayer(sounds, content.Lines.Values);
            gateSounds = new GateSounds(sounds, scene);
            Json pole = scene["przestrzen"]["slup_z_glosnikami"];
            // Środek między dwiema tubami na słupie.
            horns = new Vector3(pole["x_m"].Number + 0.075f, pole["wysokosc_m"].Number - 1.05f, pole["z_m"].Number + 0.32f);
            Vector2 listener = space.PlayerPlace(BeforeBars);
            megaphone = new SoundSign(home, horns, Mathf.Atan2(listener.x - horns.x, listener.y - horns.z) * Mathf.Rad2Deg, 0.4f, 3.6f, content.Lines["M2-01"].LengthS);
            exit = buttons.Add(new PanelButton(home, "przycisk/wyjscie_brama", actions.Leave));
            hands = new[] { new HandModel(home, shapes, Side.Left, false), new HandModel(home, shapes, Side.Right, false) };
        }

        public PlayerStart Start
        {
            get
            {
                Vector2 place = space.PlayerPlace(Place);
                return new PlayerStart(new Vector3(place.x, 0, place.y), space.PlayerTurnDeg(Place), StandingEyesM);
            }
        }

        public string StageName => story.Stage.Id;

        public string Saying => speech.Current?.Id;

        public ButtonPointer Buttons => buttons;

        public GateStory Story => story;

        public IReadOnlyList<Speaker> Speakers => people.Speakers;

        public GateSpace Space => space;

        public Parcel Parcel => parcel;

        private string Place => story.Stage.Place;

        public void Prepare() => BeginStage();

        public void Update(float deltaS)
        {
            FinishAnswer();
            string kind = AskPerson();
            bool hasGiven = PassParcel();
            foreach (StoryEvent happening in story.Update(deltaS, kind, hasGiven, speech.IsSpeaking))
            {
                React(happening);
            }
            Guide(deltaS);
            parcel.Update(deltaS, hand => !persons.IsAiming(hand) && !buttons.IsPointing(hand));
            people.Update(deltaS, rig.EyesInScene, parcel.InScene);
            if (people.LeafletsPassedAt.HasValue)
            {
                gateSounds.Rustle(people.LeafletsPassedAt.Value);
            }
            megaphone.Update(deltaS);
            speech.Update(deltaS);
            sounds.Update(deltaS, speech.IsSpeaking);
            gateSounds.Update(deltaS, !speech.IsSpeaking && (story.CanAsk || story.IsParcelAwaited || story.IsOver));
            subtitles.Update(deltaS, rig.HeadTurnDeg, voicePlace, speech.Subtitle, story.Task);
            buttons.Update();
            ShowHands(deltaS);
        }

        public void Dispose()
        {
            speech.Stop();
            sounds.Dispose();
            people.Dispose();
            Scenery.Destroy(root);
        }

        /// <summary>Pierwsza klatka etapu. Obraz jest jeszcze ciemny, więc gracz nie widzi, jak zmieniają miejsce tabliczki i ludzie.</summary>
        private void BeginStage()
        {
            PlayerStart start = Start;
            // Gracz mógł zmienić miejsce, więc w kałużach widać teraz coś innego.
            Vector3 eyes = Curves.ToUnity(start.Floor) + Vector3.up * start.EyesM;
            GateScenery.CapturePuddles(eyes, start.TurnDeg);
            voicePlace = null;
            subtitles.Begin(Place);
            PlaceExit(start);
            if (Place == BeforeBars)
            {
                people.BringLeaflets();
            }
            if (story.IsOver)
            {
                parcel.IsVisible = false;
                Transform board = EndBoard.Add(root.transform, buttons, "scena2", content.Buttons, new System.Action[] { actions.Leave, () => actions.GoTo(2) });
                board.SetPositionAndRotation(
                    eyes + Quaternion.Euler(0, -start.TurnDeg, 0) * new Vector3(0, EndBoard.AboveEyesM, EndBoard.DistanceM),
                    Quaternion.Euler(0, -start.TurnDeg, 0));
            }
        }

        private void PlaceExit(PlayerStart start)
        {
            Quaternion way = Quaternion.Euler(0, -(start.TurnDeg + ExitDeg), 0);
            exit.Root.SetPositionAndRotation(Curves.ToUnity(start.Floor) + way * Vector3.forward * ExitDistanceM + Vector3.up * ExitHeightM, way);
        }

        private void React(StoryEvent happening)
        {
            switch (happening.Kind)
            {
                case StoryEventKind.Line:
                    Say(content.Lines[happening.Name]);
                    break;
                case StoryEventKind.Cue:
                    if (happening.Name == "kartki")
                    {
                        people.PassLeaflets();
                    }
                    else if (happening.Name == "brat_podchodzi")
                    {
                        people.Brother.Approach();
                    }
                    break;
                case StoryEventKind.StageEnd:
                    actions.Blink(() =>
                    {
                        story.NextStage();
                        BeginStage();
                    });
                    break;
            }
        }

        /// <summary>Każdy głos dobiega z miejsca osoby, która mówi. Lektora słychać tak samo z każdej strony.</summary>
        private void Say(Line line)
        {
            voicePlace = null;
            switch (line.Role)
            {
                case "lektor":
                    speech.Play(line);
                    break;
                case "głos z megafonu":
                    megaphone.Show();
                    speech.Play(line, Curves.ToUnity(horns));
                    break;
                case "brat":
                    SayFrom(space.BrotherPlace, line);
                    break;
                default:
                    // Gdy gracz nikogo nie zapytał, odzywa się sam stoczniowiec, który stoi najbliżej środka bramy.
                    answering = asked ?? people.MiddleWorker;
                    answering.Answer();
                    marks.SetAnswered(answering);
                    SayFrom(answering.Place, line);
                    break;
            }
        }

        private void SayFrom(Vector2 place, Line line)
        {
            voicePlace = place;
            speech.Play(line, Curves.ToUnity(new Vector3(place.x, MouthM, place.y)));
        }

        private void FinishAnswer()
        {
            if (answering != null && !speech.IsSpeaking)
            {
                answering.Rest();
                answering = null;
            }
        }

        /// <summary>Wskazana osoba od razu odwraca się do gracza, a odpowiada, gdy nikt inny nie mówi.</summary>
        private string AskPerson()
        {
            int? chosen = persons.Update(story.CanAsk, parcel.HeldBy);
            if (chosen == null)
            {
                return null;
            }
            Speaker speaker = people.Speakers[chosen.Value];
            if (asked != null && asked != speaker && asked != answering)
            {
                asked.Rest();
            }
            asked = speaker;
            speaker.Answer();
            return speaker.Kind;
        }

        /// <summary>Brat bierze paczkę, gdy gracz wsunie ją między pręty, a po limicie czasu sięga po nią sam.</summary>
        private bool PassParcel()
        {
            Brother brother = people.Brother;
            if (brother.ShowsParcel)
            {
                parcel.IsVisible = false;
            }
            if (!story.IsParcelAwaited || !brother.IsReaching || !(story.IsHelping || brother.CanReach(parcel.InScene)))
            {
                return false;
            }
            brother.TakeParcel();
            parcel.Give(space.Handover);
            gateSounds.Rustle(space.Handover);
            rig.Hands[(int)parcel.HeldBy].Pulse(Haptic.Success);
            return true;
        }

        /// <summary>Pokazuje, z kim można rozmawiać i gdzie podać paczkę. Po dłuższej przerwie robi to wyraźniej.</summary>
        private void Guide(float deltaS)
        {
            bool canAsk = story.CanAsk;
            bool isHinting = canAsk && story.NeedsHint;
            string task = story.Task;
            for (int person = 0; person < people.Speakers.Count; person++)
            {
                Speaker speaker = people.Speakers[person];
                speaker.IsNoticed = canAsk && persons.IsAimedAt(person);
                speaker.Highlight(!canAsk ? 0 : speaker.IsNoticed ? AimedGlow : OpenGlow);
                if (speaker == asked)
                {
                    continue;
                }
                if (canAsk != wasOpen)
                {
                    speaker.SetOpen(canAsk);
                }
                if (speaker.Kind == GateStory.Worker && isHinting != wasHinting)
                {
                    if (isHinting)
                    {
                        speaker.Beckon();
                    }
                    else
                    {
                        speaker.Rest();
                    }
                }
            }
            wasOpen = canAsk;
            wasHinting = isHinting;
            marks.Update(deltaS, canAsk, persons.IsAimedAt, speaker => task == "zapytaj_przy_bramie" ? speaker.Kind == GateStory.Worker : isHinting);
            handover.Update(deltaS, story.IsParcelAwaited, story.NeedsHint);
            people.Brother.Highlight(story.IsParcelAwaited ? OpenGlow : 0);
        }

        private void ShowHands(float deltaS)
        {
            foreach (Hand hand in rig.Hands)
            {
                HandPose pose = parcel.IsHeld && parcel.HeldBy == hand.Side ? HandPose.Parcel
                    : persons.IsAiming(hand) || buttons.IsPointing(hand) || story.CanAsk ? HandPose.Point
                    : HandPose.Rest;
                hands[(int)hand.Side].Update(deltaS, hand, pose);
            }
        }
    }
}
