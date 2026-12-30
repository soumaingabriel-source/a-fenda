using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Sons provisórios gerados por código, até termos gravações de verdade.</summary>
    public static partial class ProceduralAudio
    {
        const int Rate = 44100;
        const float Tau = 2f * Mathf.PI;

        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip LightShot() => Build("TiroLeve", 0.3f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 75f) * 0.8f + low * Mathf.Exp(-t * 22f) * 1.4f + Mathf.Sin(t * Tau * 110f) * Mathf.Exp(-t * 32f) * 0.5f, 0.18f);

        /// <summary>Bala batendo em cada material.</summary>
        public static AudioClip Impact(Surface surface) => surface switch
        {
            Surface.Wood => Build("BalaMadeira", 0.2f, (t, noise, low) => noise * Mathf.Exp(-t * 120f) * 0.6f + (Mathf.Sin(t * Tau * 310f) + Mathf.Sin(t * Tau * 520f) * 0.5f) * Mathf.Exp(-t * 38f) * 0.4f, 0.2f),
            Surface.Stone => Build("BalaPedra", 0.3f, (t, noise, low) => noise * Mathf.Exp(-t * 95f) * 0.9f + (noise - low) * Mathf.Exp(-t * 16f) * 0.12f, 0.35f),
            Surface.Metal => Build("BalaMetal", 0.45f, (t, noise, low) => noise * Mathf.Exp(-t * 170f) * 0.7f + (Mathf.Sin(t * Tau * (2350f - t * 900f)) + Mathf.Sin(t * Tau * 3610f) * 0.5f) * Mathf.Exp(-t * 13f) * 0.25f, 0.3f),
            Surface.Grass => Build("BalaTerra", 0.2f, (t, noise, low) => low * Mathf.Exp(-t * 32f) * 2.4f + (noise - low) * Mathf.Exp(-t * 28f) * 0.12f, 0.07f),
            Surface.Fabric => Build("BalaTecido", 0.16f, (t, noise, low) => low * Mathf.Exp(-t * 38f) * 2.6f, 0.05f),
            Surface.Glass => Build("BalaVidro", 0.3f, (t, noise, low) => (noise - low) * Mathf.Exp(-t * 40f) * 0.6f + Mathf.Sin(t * Tau * 4700f) * Mathf.Exp(-t * 24f) * 0.2f, 0.5f),
            Surface.Flesh => Build("BalaCorpo", 0.18f, (t, noise, low) => low * Mathf.Exp(-t * 30f) * 2.8f + noise * Mathf.Exp(-t * 150f) * 0.25f + Mathf.Sin(t * Tau * 95f) * Mathf.Exp(-t * 35f) * 0.4f, 0.06f),
            _ => Build("BalaReboco", 0.35f, (t, noise, low) => noise * Mathf.Exp(-t * 70f) * 0.55f + low * Mathf.Exp(-t * 26f) * 1.5f + (noise - low) * Mathf.Exp(-t * 11f) * 0.07f, 0.12f)
        };

        public static AudioClip Click() => Build("Clique", 0.05f, (t, noise, low) => noise * Mathf.Exp(-t * 160f) * 0.5f, 0.3f);

        public static AudioClip MagazineOut() => Build("CarregadorSai", 0.16f, (t, noise, low) => noise * Mathf.Exp(-t * 110f) * 0.45f + (noise - low) * Mathf.Sin(t / 0.16f * Mathf.PI) * 0.12f, 0.35f);
        public static AudioClip MagazineIn() => Build("CarregadorEntra", 0.16f, (t, noise, low) => low * Mathf.Exp(-t * 60f) * 1.8f + noise * Mathf.Exp(-t * 130f) * 0.5f + Mathf.Sin(t * Tau * 420f) * Mathf.Exp(-t * 70f) * 0.3f, 0.2f);
        public static AudioClip Bolt() => Build("Ferrolho", 0.24f, (t, noise, low) =>
            noise * (Mathf.Exp(-t * 120f) * 0.4f + (t > 0.09f ? Mathf.Exp(-(t - 0.09f) * 90f) * 0.6f : 0f)) + (t > 0.09f ? Mathf.Sin(t * Tau * 900f) * Mathf.Exp(-(t - 0.09f) * 55f) * 0.2f : 0f), 0.3f);

        public static AudioClip Steel() => Build("Metal", 0.5f, (t, noise, low) =>
            (Mathf.Sin(t * Tau * 1870f) + Mathf.Sin(t * Tau * 2790f) * 0.6f) * Mathf.Exp(-t * 11f) * 0.35f, 0.3f);

        public static AudioClip Explosion() => Build("Explosao", 1.8f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 20f) * 0.8f + low * Mathf.Exp(-t * 3.2f) * 3.2f + Mathf.Sin(t * Tau * (48f - t * 14f)) * Mathf.Exp(-t * 4f) * 0.8f, 0.04f);

        public static AudioClip Beep() => Build("Bipe", 0.14f, (t, noise, low) => Mathf.Sin(t * Tau * 2300f) * Mathf.Clamp01(t * 200f) * Mathf.Clamp01((0.14f - t) * 60f) * 0.45f, 0.3f);
        public static AudioClip Door() => Build("Porta", 0.4f, (t, noise, low) => low * Mathf.Exp(-t * 9f) * 1.3f + Mathf.Sin(t * Tau * (130f + Mathf.Sin(t * 40f) * 25f)) * Mathf.Exp(-t * 8f) * 0.16f, 0.06f);
        public static AudioClip Locked() => Build("Trancada", 0.22f, (t, noise, low) => noise * (Mathf.Exp(-t * 90f) + (t > 0.1f ? Mathf.Exp(-(t - 0.1f) * 90f) : 0f)) * 0.5f, 0.3f);
        public static AudioClip Glass() => Build("Vidro", 0.7f, (t, noise, low) => (noise - low) * Mathf.Exp(-t * 9f) * 0.5f + Mathf.Sin(t * Tau * 4100f) * Mathf.Exp(-t * 14f) * 0.2f, 0.5f);
        public static AudioClip Crash() => Build("Quebra", 0.9f, (t, noise, low) => low * Mathf.Exp(-t * 6f) * 2.4f + noise * Mathf.Exp(-t * 22f) * 0.5f, 0.09f);
        public static AudioClip Hiss() => Build("Chiado", 2.5f, (t, noise, low) => (noise - low) * Mathf.Clamp01(t * 6f) * Mathf.Clamp01((2.5f - t) * 1.2f) * 0.22f, 0.4f);
        public static AudioClip Ringing() => Build("Zumbido", 3.2f, (t, noise, low) => Mathf.Sin(t * Tau * 3150f) * Mathf.Exp(-t * 1.1f) * 0.25f, 0.4f);
        public static AudioClip Thud() => Build("Queda", 0.3f, (t, noise, low) => low * Mathf.Exp(-t * 18f) * 3f + Mathf.Sin(t * Tau * 60f) * Mathf.Exp(-t * 20f) * 0.6f, 0.04f);
        public static AudioClip Cloth() => Build("Tecido", 0.35f, (t, noise, low) => (noise - low) * Mathf.Sin(t / 0.35f * Mathf.PI) * 0.13f, 0.5f);
        public static AudioClip PowerDown() => Build("Energia", 1.1f, (t, noise, low) => Mathf.Sin(t * Tau * (120f - t * 55f)) * Mathf.Exp(-t * 2.4f) * 0.6f + noise * Mathf.Exp(-t * 60f) * 0.4f, 0.2f);
        public static AudioClip RadioTick() => Build("Radio", 0.09f, (t, noise, low) => (noise - low) * 0.22f * Mathf.Clamp01((0.09f - t) * 40f), 0.4f);
        public static AudioClip Pin() => Build("Pino", 0.08f, (t, noise, low) => Mathf.Sin(t * Tau * 1350f) * Mathf.Exp(-t * 70f) * 0.5f, 0.4f);

        delegate float Voice(float time, float noise, float lowNoise);

        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, float[]> Prontos = new System.Collections.Concurrent.ConcurrentDictionary<string, float[]>();
        [System.ThreadStatic] static bool s_ahead;
        static bool s_warm;

        /// <summary>Calcula os sons compridos em outra linha de execução, para a música não travar o começo da luta.</summary>
        public static void Aquecer()
        {
            if (s_warm) return;
            s_warm = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                s_ahead = true;
                for (int i = 0; i < 3; i++) Ambience(i);
                MusicMenu(); Music(1); Music(2); MusicBoss();
                s_ahead = false;
            });
        }

        static AudioClip Build(string name, float seconds, Voice voice, float lowPass)
        {
            if (s_ahead) { Prontos[name] = Render(name, seconds, voice, lowPass); return null; }
            if (Cache.TryGetValue(name, out AudioClip cached) && cached != null) return cached;
            if (!Prontos.TryRemove(name, out float[] data)) data = Render(name, seconds, voice, lowPass);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }

        static float[] Render(string name, float seconds, Voice voice, float lowPass)
        {
            int seed = 17;
            foreach (char c in name) seed = seed * 31 + c;
            var rng = new System.Random(seed);
            var data = new float[(int)(Rate * seconds)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * lowPass;
                data[i] = Mathf.Clamp(voice(i / (float)Rate, noise, low), -1f, 1f);
            }
            return data;
        }

    }
}
