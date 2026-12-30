using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Wszystkie dźwięki jednej sceny. Mowa jest zawsze na wierzchu: gdy ktoś mówi, odgłosy cichną.
    /// Odległość niczego nie ścisza, bo głośność każdego dźwięku jest w danych sceny.
    /// </summary>
    public sealed class SoundStage
    {
        private const float DuckedLevel = 0.4f;
        private const float DuckDownS = 0.12f;
        private const float DuckUpS = 0.5f;
        private const int OnceVoices = 18;

        private readonly GameObject root;
        private readonly List<Sound> loops = new List<Sound>();
        private readonly List<Sound> voices = new List<Sound>();
        private int nextVoice;
        private float duck = 1;

        public SoundStage(Transform parent)
        {
            root = new GameObject("Dzwieki");
            root.transform.SetParent(parent, false);
        }

        public static AudioClip Clip(string name)
        {
            AudioClip clip = Resources.Load<AudioClip>("Dzwieki/" + name);
            if (clip == null)
            {
                Debug.LogWarning("Brakuje dźwięku: " + name);
            }
            return clip;
        }

        /// <summary>Zapętlone tło. Zaczyna od ciszy.</summary>
        /// <param name="place">Miejsce w świecie Unity. Bez niego dźwięk otacza gracza.</param>
        public Sound AddLoop(string clip, Vector3? place, float fullLevel)
        {
            Sound sound = NewSound("Petla " + clip);
            sound.StartLoop(Clip(clip), place, fullLevel);
            loops.Add(sound);
            return sound;
        }

        /// <summary>Gra nagranie raz, z podanego miejsca. Odbicie od hal jest już w nagraniu.</summary>
        public void PlayOnce(AudioClip clip, Vector3 place, float volume, float pitch = 1)
        {
            if (clip == null)
            {
                return;
            }
            if (voices.Count < OnceVoices)
            {
                voices.Add(NewSound("Odglos " + voices.Count));
                nextVoice = voices.Count - 1;
            }
            voices[nextVoice].PlayOnce(clip, place, volume, duck, pitch);
            nextVoice = (nextVoice + 1) % OnceVoices;
        }

        public AudioSource NewSource(string name)
        {
            var item = new GameObject(name);
            item.transform.SetParent(root.transform, false);
            var source = item.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0;
            source.spread = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4000;
            source.maxDistance = 5000;
            source.reverbZoneMix = 0;
            source.bypassReverbZones = true;
            return source;
        }

        public void Update(float deltaS, bool someoneSpeaks)
        {
            duck = Curves.Approach(duck, someoneSpeaks ? DuckedLevel : 1, 1 / (someoneSpeaks ? DuckDownS : DuckUpS), deltaS);
            loops.ForEach(sound => sound.Update(deltaS, duck));
            voices.ForEach(sound => sound.Update(deltaS, duck));
        }

        public void Dispose() => Object.Destroy(root);

        private Sound NewSound(string name) => new Sound(NewSource(name));
    }

    /// <summary>Jedno źródło dźwięku. Głośność dochodzi do celu tak wolno, jak każe scena.</summary>
    public sealed class Sound
    {
        private readonly AudioSource source;
        private float fullLevel;
        private float level;
        private float target;
        private float speed;

        public Sound(AudioSource source) => this.source = source;

        /// <summary>Zmienia głośność do podanej części pełnej. Po <paramref name="seconds"/> zmiana jest praktycznie skończona.</summary>
        public void FadeTo(float share, float seconds)
        {
            target = share * fullLevel;
            speed = 4 / Mathf.Max(seconds, 0.01f);
        }

        internal void StartLoop(AudioClip clip, Vector3? place, float full)
        {
            fullLevel = full;
            source.clip = clip;
            source.loop = true;
            source.volume = 0;
            source.spatialBlend = place.HasValue ? 1 : 0;
            source.transform.position = place ?? Vector3.zero;
            if (clip != null)
            {
                source.Play();
            }
        }

        internal void PlayOnce(AudioClip clip, Vector3 place, float volume, float duck, float pitch)
        {
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.spatialBlend = 1;
            source.transform.position = place;
            level = target = volume;
            source.volume = volume * duck;
            source.Play();
        }

        internal void Update(float deltaS, float duck)
        {
            level = Curves.Approach(level, target, speed, deltaS);
            source.volume = level * duck;
        }
    }
}
