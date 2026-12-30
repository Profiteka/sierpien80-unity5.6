using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Scena 1: kabina żurawia o świcie. Kabina i stocznia stoją w miejscu, a obraca się tylko wysięgnik
    /// z ładunkiem, więc oczy gracza nie widzą ruchu, którego nie czuje jego ciało.
    /// Przebieg sceny prowadzi <see cref="CraneStory"/>, a ta klasa pokazuje go i odgrywa.
    /// </summary>
    public sealed class CraneScene : IScene
    {
        /// <summary>Oczy osoby siedzącej w fotelu. Tak samo wysoko dla kogoś, kto naprawdę stoi.</summary>
        public const float SeatedEyesM = 1.2f;

        private const float PlateDistanceM = 1.2f;
        private const float PlatePitchDeg = -13;
        /// <summary>W czasie pochodu tabliczka wisi nad horyzontem, żeby nie zasłaniać ludzi.</summary>
        private const float ProcessionPitchDeg = 7;
        /// <summary>Tabliczka wędruje w stronę ładunku, ale wolniej od niego.</summary>
        private const float PlateFollows = 0.6f;

        private readonly GameObject root;
        private readonly PlayerRig rig;
        private readonly SceneActions actions;
        private readonly SceneContent content = SceneContent.Get(1);
        private readonly CraneStory story;
        private readonly SoundStage sounds;
        private readonly SpeechPlayer speech;
        private readonly YardSounds yardSounds;
        private readonly CraneSounds craneSounds;
        private readonly Rigging rigging;
        private readonly LeverDesk desk;
        private readonly TargetMark target;
        private readonly SoundSign siren;
        private readonly YardPeople people;
        private readonly SubtitlePlate plate;
        private readonly ButtonPointer pointer;
        private readonly HandModel[] hands;
        private bool wasAligned;
        private bool wasPlaced;

        public CraneScene(PlayerRig rig, HandShapes shapes, SceneActions actions, string startStage)
        {
            this.rig = rig;
            this.actions = actions;
            root = new GameObject("Scena_1");
            Transform home = root.transform;
            Json scene = content.Json;
            DataFile data = DataFile.Load("zuraw");
            Atmosphere.SetDawn(data);
            story = new CraneStory(startStage);
            wasAligned = story.Crane.IsAligned;
            wasPlaced = story.Crane.IsPlaced;

            var scenery = new CraneScenery(home, data, scene);
            rigging = new Rigging(home, data, scene, scenery.Moving);
            desk = new LeverDesk(home, data, scene, scenery.Steel);
            target = new TargetMark(scenery.Yard, scene["przestrzen"]);
            Json horn = scene["przestrzen"]["zuraw_z_syrena"];
            siren = new SoundSign(scenery.Yard, Curves.Around(horn["promien_m"].Number, horn["kat_deg"].Number, horn["wysokosc_syreny_m"].Number),
                horn["kat_deg"].Number, 2, 15, horn["znak_przez_s"].Number);
            people = new YardPeople(scenery.Yard, new PieceLibrary(DataFile.Load("ludzie")), scene, scene["kabina"]["przed_osia_zurawia_m"].Number);

            sounds = new SoundStage(home);
            speech = new SpeechPlayer(sounds, content.Lines.Values);
            yardSounds = new YardSounds(sounds, scenery.Yard, scene);
            craneSounds = new CraneSounds(sounds, scenery.Yard, scene);

            plate = new SubtitlePlate(home, "zuraw", "L1-01_0");
            pointer = new ButtonPointer(home, rig);
            PanelButton exit = pointer.Add(new PanelButton(home, "przycisk/wyjscie_zuraw", actions.Leave));
            float[] exitPlace = scene["kabina"]["wyjscie_m"].Numbers();
            exit.Root.localPosition = Curves.ToUnity(new Vector3(exitPlace[0], exitPlace[1], exitPlace[2]));
            exit.Root.localRotation = Quaternion.Euler(0, 90, 0);
            hands = new[] { new HandModel(home, shapes, Side.Left, true), new HandModel(home, shapes, Side.Right, true) };
            ShowMotion(0);
        }

        public PlayerStart Start => new PlayerStart(Vector3.zero, 0, SeatedEyesM);

        public string StageName => story.Stage.Id;

        public string Saying => speech.Current?.Id;

        public ButtonPointer Buttons => pointer;

        public CraneStory Story => story;

        public LeverDesk Desk => desk;

        public void Prepare()
        {
            CraneScenery.CaptureSea(rig.Eyes);
            BeginStage();
        }

        public void Update(float deltaS)
        {
            CraneCommand levers = desk.Update(deltaS, rig, story.Hint, story.HelpMove);
            foreach (StoryEvent happening in story.Update(deltaS, levers, speech.IsSpeaking))
            {
                React(happening);
            }
            ConfirmResults();
            ShowMotion(deltaS);
            speech.Update(deltaS);
            sounds.Update(deltaS, speech.IsSpeaking);
            plate.Show(speech.Subtitle, story.Task);
            pointer.Update();
            ShowHands(deltaS);
        }

        public void Dispose()
        {
            speech.Stop();
            sounds.Dispose();
            people.Dispose();
            Scenery.Destroy(root);
        }

        private void React(StoryEvent happening)
        {
            switch (happening.Kind)
            {
                case StoryEventKind.Line:
                    speech.Play(content.Lines[happening.Name]);
                    break;
                case StoryEventKind.Cue:
                    yardSounds.Play(happening.Name);
                    if (happening.Name == "syrena")
                    {
                        siren.Show();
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

        /// <summary>Pierwsza klatka etapu. Obraz jest jeszcze ciemny, więc gracz nie widzi przestawiania tabliczek.</summary>
        private void BeginStage()
        {
            people.BeginStage(StageName);
            yardSounds.BeginStage(StageName);
            if (story.IsOver)
            {
                Transform board = EndBoard.Add(root.transform, pointer, "scena1", content.Buttons, new System.Action[] { () => actions.GoTo(2), () => actions.GoTo(1) });
                board.localPosition = new Vector3(0, SeatedEyesM + EndBoard.AboveEyesM, EndBoard.DistanceM);
            }
        }

        /// <summary>Kontrolery drgają, gdy ładunek jest nad podporami i gdy na nich stanie. Wtedy słychać też stal.</summary>
        private void ConfirmResults()
        {
            bool isAligned = story.Crane.IsAligned;
            bool isPlaced = story.Crane.IsPlaced;
            if ((isAligned && !wasAligned) || (isPlaced && !wasPlaced))
            {
                foreach (Hand hand in rig.Hands)
                {
                    hand.Pulse(Haptic.Success);
                }
            }
            if (isPlaced && !wasPlaced)
            {
                craneSounds.Clang();
            }
            wasAligned = isAligned;
            wasPlaced = isPlaced;
        }

        private void ShowMotion(float deltaS)
        {
            rigging.Update(deltaS, story.Crane);
            people.Update(deltaS, story.Signal);
            people.Struck.ForEach(yardSounds.Strike);
            target.Update(deltaS, story.IsTransporting, story.Crane.IsAligned);
            siren.Update(deltaS);
            craneSounds.Run(story.Crane.Motion);
            PlacePlate();
        }

        private void PlacePlate()
        {
            bool isLookingFar = story.Stage.EndsWhen == "koniec_przebiegu";
            float turnDeg = isLookingFar ? 0 : story.Crane.SlewDeg * PlateFollows;
            float pitchDeg = isLookingFar ? ProcessionPitchDeg : PlatePitchDeg;
            Quaternion look = Quaternion.Euler(-pitchDeg, -turnDeg, 0);
            plate.Root.localPosition = new Vector3(0, SeatedEyesM, 0) + look * Vector3.forward * PlateDistanceM;
            plate.Root.localRotation = look;
        }

        private void ShowHands(float deltaS)
        {
            foreach (Hand hand in rig.Hands)
            {
                Pose? knob = desk.HeldKnob(hand.Side);
                HandPose pose = knob.HasValue ? HandPose.Knob : pointer.IsPointing(hand) ? HandPose.Point : desk.IsReaching(hand.Side) ? HandPose.Open : HandPose.Rest;
                hands[(int)hand.Side].Update(deltaS, hand, pose, knob);
            }
        }
    }
}
