using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Odgłosy stoczni: praca, która cichnie, wiatr, syrena, głos z głośników i kroki pochodu. Każdy dobiega
    /// ze swojego miejsca, a uderzenia młotów padają wtedy, kiedy je widać, i różnią się między sobą.
    /// </summary>
    public sealed class YardSounds
    {
        private const float WindLevel = 0.16f;
        private const float WorkLevel = 0.75f;
        private const float FadeInS = 3;
        /// <summary>Młot słychać tym słabiej, im dalej jest od kabiny.</summary>
        private const float HammerLevel = 0.13f;
        private const float HammerAtM = 50;
        /// <summary>Każda stal ma kilka brzmień, bo młot za każdym razem trafia w inne miejsce.</summary>
        private const int StrikesPerSteel = 5;

        private readonly SoundStage stage;
        private readonly Transform yard;
        private readonly Json settings;
        private readonly SeededRandom random = new SeededRandom(6);
        private readonly Sound[] work;
        private readonly Sound[] procession;
        private readonly Dictionary<string, AudioClip[]> strikes = new Dictionary<string, AudioClip[]>();
        private readonly Dictionary<Worker, int> lastStrike = new Dictionary<Worker, int>();
        private readonly Dictionary<string, (AudioClip Clip, Vector3 Place)> cues = new Dictionary<string, (AudioClip, Vector3)>();

        public YardSounds(SoundStage stage, Transform yard, Json scene)
        {
            this.stage = stage;
            this.yard = yard;
            settings = scene["dzwieki"];
            work = Loop("praca", WorkLevel);
            procession = Loop("pochod", 1);
            stage.AddLoop("tlo/wiatr", null, WindLevel).FadeTo(1, FadeInS);
            foreach (string steel in settings["mloty"].Keys)
            {
                var clips = new AudioClip[StrikesPerSteel];
                for (int i = 0; i < StrikesPerSteel; i++)
                {
                    clips[i] = SoundStage.Clip("mlot/" + steel + "_" + i);
                }
                strikes[steel] = clips;
            }
            Json siren = scene["przestrzen"]["zuraw_z_syrena"];
            Json horn = scene["przestrzen"]["glosnik"];
            Vector3 sirenPlace = Curves.Around(siren["promien_m"].Number, siren["kat_deg"].Number, siren["wysokosc_syreny_m"].Number);
            cues["syrena"] = (SoundStage.Clip("odglos/syrena"), At(sirenPlace));
            cues["glos_z_glosnikow"] = (SoundStage.Clip("odglos/glosnik"), At(new Vector3(horn["x_m"].Number, horn["wysokosc_m"].Number, horn["z_m"].Number)));
        }

        public void BeginStage(string id)
        {
            switch (id)
            {
                case "S1-1":
                case "S1-2":
                    Fade(work, 1, FadeInS);
                    break;
                case "S1-3":
                    Fade(work, 0, settings["praca"]["cichnie_przez_s"].Number);
                    break;
                case "S1-4":
                    Fade(procession, 1, settings["pochod"]["narasta_przez_s"].Number);
                    break;
                case "S1-5":
                    Fade(procession, settings["pochod"]["przy_planszy"].Number, FadeInS);
                    break;
            }
        }

        /// <summary>Zdarzenie z przebiegu etapu: dźwięk rozlega się raz, ze swojego miejsca.</summary>
        public void Play(string cue)
        {
            if (cues.TryGetValue(cue, out var sound))
            {
                stage.PlayOnce(sound.Clip, sound.Place, 1);
            }
        }

        /// <summary>Uderzenie młota w stal. To samo brzmienie nigdy nie pada dwa razy z rzędu.</summary>
        public void Strike(Worker worker)
        {
            AudioClip[] clips = strikes[worker.Struck];
            int last = lastStrike.TryGetValue(worker, out int found) ? found : -1;
            int next = (last + 1 + Mathf.FloorToInt(random.Between(0, clips.Length - 1))) % clips.Length;
            lastStrike[worker] = next;
            Vector3 place = At(new Vector3(worker.Journey.From.x, worker.FloorM, worker.Journey.From.y));
            float nearness = HammerAtM / place.magnitude;
            stage.PlayOnce(clips[next], place, HammerLevel * nearness * random.Between(0.4f, 1), random.Between(0.93f, 1.07f));
        }

        /// <summary>Szerokie tło: lewy i prawy kanał nagrania dobiegają z dwóch miejsc stoczni.</summary>
        private Sound[] Loop(string name, float level)
        {
            float[] left = settings[name]["z_lewej"].Numbers();
            float[] right = settings[name]["z_prawej"].Numbers();
            return new[]
            {
                stage.AddLoop("tlo/" + name + "_l", At(new Vector3(left[0], 0, left[1])), level),
                stage.AddLoop("tlo/" + name + "_p", At(new Vector3(right[0], 0, right[1])), level),
            };
        }

        private static void Fade(Sound[] sounds, float share, float seconds)
        {
            foreach (Sound sound in sounds)
            {
                sound.FadeTo(share, seconds);
            }
        }

        private Vector3 At(Vector3 inYard) => yard.TransformPoint(Curves.ToUnity(inYard));
    }

    /// <summary>Odgłosy żurawia gracza: dwa silniki i stuk stali o podpory.</summary>
    public sealed class CraneSounds
    {
        /// <summary>Głośność silnika na pierwszym i drugim biegu. Lektor ma być zawsze wyraźnie głośniejszy.</summary>
        private static readonly float[] MotorLevels = { 0.02f / RenderedAt, 0.028f / RenderedAt };
        /// <summary>Z taką głośnością zapisano pętle silników.</summary>
        private const float RenderedAt = 0.3f;
        private const float MotorFadeS = 0.28f;
        private const float LandingLevel = 0.5f;

        private readonly SoundStage stage;
        private readonly Sound[] slew;
        private readonly Sound[] hoist;
        private readonly AudioClip landing = SoundStage.Clip("odglos/ladunek");
        private readonly Vector3 landingPlace;

        public CraneSounds(SoundStage stage, Transform yard, Json scene)
        {
            this.stage = stage;
            slew = Motor("obrot");
            hoist = Motor("hak");
            Json supports = scene["przestrzen"]["podpory"];
            landingPlace = yard.TransformPoint(Curves.ToUnity(Curves.Around(supports["promien_m"].Number, supports["kat_deg"].Number, supports["wysokosc_m"].Number)));
        }

        /// <summary>Biegi obu dźwigni. Liczy się wielkość, bo kierunku ruchu nie słychać.</summary>
        public void Run(CraneCommand motion)
        {
            Run(slew, Mathf.Abs(motion.Slew));
            Run(hoist, Mathf.Abs(motion.Hoist));
        }

        /// <summary>Ładunek stanął na podporach.</summary>
        public void Clang() => stage.PlayOnce(landing, landingPlace, LandingLevel);

        private static void Run(Sound[] motor, int gear)
        {
            for (int i = 0; i < motor.Length; i++)
            {
                motor[i].FadeTo(gear == i + 1 ? 1 : 0, MotorFadeS);
            }
        }

        private Sound[] Motor(string name) => new[]
        {
            stage.AddLoop("silnik/" + name + "_1", null, MotorLevels[0]),
            stage.AddLoop("silnik/" + name + "_2", null, MotorLevels[1]),
        };
    }
}
