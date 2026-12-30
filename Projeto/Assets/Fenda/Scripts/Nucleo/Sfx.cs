using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    public enum Surface { Plaster, Wood, Stone, Metal, Grass, Fabric, Glass, Flesh }

    /// <summary>Toca sons no mapa ou na interface. Versão simples do Sfx do Exile, sem Steam Audio.</summary>
    public static class Sfx
    {
        static readonly List<AudioSource> Pool = new List<AudioSource>();
        static readonly Dictionary<AudioClip, float> LastPlayed = new Dictionary<AudioClip, float>();
        static AudioSource s_flat;
        static int s_next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Pool.Clear(); LastPlayed.Clear(); s_flat = null; }

        static AudioSource New(string name)
        {
            var host = new GameObject(name);
            Object.DontDestroyOnLoad(host);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            return source;
        }

        public static void Flat(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            if (s_flat == null) s_flat = New("SomDaTela");
            s_flat.pitch = pitch;
            s_flat.PlayOneShot(clip, volume * Config.Current.effects);
        }

        public static void At(Vector3 position, AudioClip clip, float volume, float maxDistance = 45f, float pitch = 0f)
        {
            if (clip == null) return;
            // O mesmo som várias vezes no mesmo instante só estoura o volume.
            if (LastPlayed.TryGetValue(clip, out float last) && Time.unscaledTime - last < 0.025f) return;
            LastPlayed[clip] = Time.unscaledTime;
            AudioSource free = Pool.Find(source => source != null && !source.isPlaying);
            if (free == null)
            {
                if (Pool.Count < 36)
                {
                    free = New("SomNoMapa");
                    free.spatialBlend = 1f;
                    free.rolloffMode = AudioRolloffMode.Linear;
                    Pool.Add(free);
                }
                else free = Pool[s_next++ % Pool.Count];
            }
            free.transform.position = position;
            free.minDistance = 3f;
            free.maxDistance = maxDistance;
            free.pitch = pitch > 0f ? pitch : Random.Range(0.94f, 1.06f);
            free.clip = clip;
            free.volume = volume * Config.Current.effects;
            free.Play();
        }

        /// <summary>Tiro gravado do Exile: estampido mais a cauda do lugar.</summary>
        public static void Shot(string gun, Vector3 at, bool own, float volume = 1f, float pitch = 1f)
        {
            AudioClip near = Recording.Get("Tiros/" + gun, "perto").Next(out _), tail = Recording.Get("Tiros/" + gun, "salao").Next(out _);
            float p = pitch * Random.Range(0.97f, 1.03f);
            if (own) { Flat(near, 0.55f * volume, p); Flat(tail, 0.18f * volume, p); }
            else { At(at, near, 0.7f * volume, 70f, p); At(at, tail, 0.25f * volume, 70f, p); }
        }

        public static void Step(string floor, Vector3 at, float volume)
        {
            AudioClip clip = Recording.Get("Passos/" + floor, "", true).Next(out float gain);
            At(at, clip, Mathf.Clamp01(volume * gain), 18f);
        }
    }
}
