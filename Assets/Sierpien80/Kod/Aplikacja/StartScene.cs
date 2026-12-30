using UnityEngine;

namespace Sierpien80
{
    /// <summary>Ekran startowy w goglach: krótka instrukcja i wybór sceny. Tu też wraca się po zakończeniu.</summary>
    public sealed class StartScene : IScene
    {
        private const float EyesM = 1.4f;
        private const float DistanceM = 1.2f;
        private const float GapM = 0.02f;

        private readonly GameObject root;
        private readonly PlayerRig rig;
        private readonly ButtonPointer pointer;
        private readonly HandModel[] hands;

        public StartScene(PlayerRig rig, HandShapes shapes, SceneActions actions)
        {
            this.rig = rig;
            root = new GameObject("Ekran_startowy");
            Transform home = root.transform;
            Atmosphere.SetDusk(SceneContent.Get(2).Json);
            Atmosphere.AddSky(home, true);
            Material ground = Materials.Create("Ziemia");
            ground.SetFloat("_HasMap", 0);
            ground.SetFloat("_IsDusk", 1);
            ground.SetFloat("_Wet", 0.4f);
            ground.SetColor("_Tint", Palette.Parse("#6d6772"));
            ground.SetVector("_Field", new Vector4(-400, 400, -400, 400));
            ground.SetTexture("_Baked", EveningLight());
            Scenery.AddRenderer(home, "Plac", Shapes.Floor(-400, 400, -400, 400, 0, 16), ground);

            Transform board = new GameObject("Plansza").transform;
            board.SetParent(home, false);
            board.localPosition = new Vector3(0, EyesM + 0.08f, DistanceM);
            Pictures.AddPanel(board, "plansza/start", 1);
            pointer = new ButtonPointer(home, rig) { IsChoosing = true };
            float y = -Pictures.SizeOf("plansza/start").y / 2;
            for (int scene = 1; scene <= 2; scene++)
            {
                int number = scene;
                PanelButton button = pointer.Add(new PanelButton(board, "przycisk/scena" + scene, () => actions.GoTo(number)));
                y -= GapM + button.Size.y / 2;
                button.Root.localPosition = new Vector3(0, y, -0.01f);
                y -= button.Size.y / 2;
            }
            hands = new[] { new HandModel(home, shapes, Side.Left, false), new HandModel(home, shapes, Side.Right, false) };
        }

        public PlayerStart Start => new PlayerStart(Vector3.zero, 0, EyesM);

        public string StageName => "start";

        public string Saying => null;

        public ButtonPointer Buttons => pointer;

        public void Prepare()
        {
        }

        public void Update(float deltaS)
        {
            pointer.Update();
            foreach (Hand hand in rig.Hands)
            {
                hands[(int)hand.Side].Update(deltaS, hand, pointer.IsPointing(hand) ? HandPose.Point : HandPose.Rest);
            }
        }

        public void Dispose() => Scenery.Destroy(root);

        private static Texture2D EveningLight()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "Zmierzch" };
            texture.SetPixel(0, 0, new Color(0.36f, 0.36f, 0.46f, 1));
            texture.Apply(false, true);
            return Materials.Own(texture);
        }
    }
}
