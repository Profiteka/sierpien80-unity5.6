using UnityEngine;

namespace Sierpien80
{
    /// <summary>Dźwięki pod bramą: szmer tłumu, dalekie głośniki i szelest papieru.</summary>
    public sealed class GateSounds
    {
        private const float EarsM = 1.5f;
        private const float FadeInS = 3;
        private const float RustleLevel = 0.5f;
        /// <summary>Nagranie głośnika zapisano cztery razy głośniej, niż potrzebuje ta scena.</summary>
        private const float FarVoicesLevel = 0.25f;

        private readonly SoundStage stage;
        private readonly SeededRandom random = new SeededRandom(9);
        private readonly AudioClip rustle = SoundStage.Clip("odglos/szelest");
        private readonly AudioClip farVoices = SoundStage.Clip("odglos/glosnik");
        private readonly Vector3 farPlace;
        private readonly float[] pauses;
        private float silentS;
        private float pauseS;

        public GateSounds(SoundStage stage, Json scene)
        {
            this.stage = stage;
            Json murmur = scene["dzwieki"]["szmer"];
            AddMurmur("tlo/szmer_l", murmur["z_lewej"].Numbers());
            AddMurmur("tlo/szmer_p", murmur["z_prawej"].Numbers());
            Json far = scene["dzwieki"]["dalekie_glosy"];
            farPlace = Curves.ToUnity(new Vector3(far["x_m"].Number, far["y_m"].Number, far["z_m"].Number));
            pauses = far["przerwa_s"].Numbers();
            pauseS = far["pierwszy_po_s"].Number;
        }

        /// <summary>Szelest papieru, gdy paczka albo kartki zmieniają właściciela. Miejsce w układzie źródłowym.</summary>
        public void Rustle(Vector3 place) => stage.PlayOnce(rustle, Curves.ToUnity(place), RustleLevel);

        /// <param name="isWaiting">Czy scena czeka na gracza. Tylko wtedy odzywają się dalekie głosy, żeby nie wejść w żadną kwestię.</param>
        public void Update(float deltaS, bool isWaiting)
        {
            silentS = isWaiting ? silentS + deltaS : 0;
            if (silentS > pauseS)
            {
                silentS = 0;
                pauseS = random.Between(pauses[0], pauses[1]);
                stage.PlayOnce(farVoices, farPlace, FarVoicesLevel);
            }
        }

        private void AddMurmur(string clip, float[] place) => stage.AddLoop(clip, Curves.ToUnity(new Vector3(place[0], EarsM, place[1])), 1).FadeTo(1, FadeInS);
    }
}
