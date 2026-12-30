using UnityEngine;

namespace Fenda
{
    /// <summary>Sons e músicas da versão experimental, todos gerados pelo jogo.</summary>
    public static partial class ProceduralAudio
    {
        public static AudioClip Cluck() => Build("Galinha", 0.32f, (t, noise, low) => (Saw(t, 620f + 380f * Hump(t, 0.12f) - t * 500f) * 0.3f + noise * 0.08f) * (Env(t, 0f, 22f) + Env(t, 0.14f, 16f)) * (0.7f + 0.3f * Mathf.Sin(t * 330f)), 0.35f);
        public static AudioClip Slide() => Build("Deslize", 0.6f, (t, noise, low) => (low * 1.9f + (noise - low) * 0.2f) * Mathf.Clamp01(t * 30f) * Mathf.Exp(-t * 4.5f), 0.22f);
        public static AudioClip Chain() => Build("Corrente", 1f, (t, noise, low) => { float link = Mathf.Repeat(t, 0.075f); return (noise * 0.35f + Mathf.Sin(t * Tau * 2350f) * 0.3f + Mathf.Sin(t * Tau * 3310f) * 0.2f) * Mathf.Exp(-link * 65f) * Mathf.Clamp01((1f - t) * 4f) * (0.5f + t * 0.5f); }, 0.4f);
        public static AudioClip Coin() => Build("Caco", 0.22f, (t, noise, low) => (Mathf.Sin(t * Tau * 1975f) * Mathf.Exp(-t * 26f) + Mathf.Sin(t * Tau * 2637f) * Mathf.Exp(-t * 18f) * Mathf.Clamp01(t * 60f)) * 0.4f, 0.3f);
        public static AudioClip Buy() => Build("Compra", 0.5f, (t, noise, low) => noise * Mathf.Exp(-t * 60f) * 0.4f + (Mathf.Sin(t * Tau * 1319f) * Mathf.Exp(-t * 9f) + (t > 0.09f ? Mathf.Sin(t * Tau * 1976f) * Mathf.Exp(-(t - 0.09f) * 8f) : 0f)) * 0.3f, 0.3f);
        public static AudioClip Bell() => Build("Sino", 1.6f, (t, noise, low) => (Mathf.Sin(t * Tau * 880f) + Mathf.Sin(t * Tau * 1407f) * 0.6f + Mathf.Sin(t * Tau * 2233f) * 0.35f) * Mathf.Exp(-t * 3.2f) * 0.28f, 0.3f);
        /// <summary>O locutor do combo: um metal que sobe de tom a cada marca.</summary>
        public static AudioClip Hype(int step) => Build("Combo" + step, 0.7f, (t, noise, low) =>
        {
            float root = 220f * Mathf.Pow(2f, step * 2f / 12f), hit = Mathf.Exp(-t * 5f);
            return (Saw(t, root) + Saw(t, root * 1.26f) + Saw(t, root * 1.5f)) * 0.14f * hit + low * Mathf.Exp(-t * 20f) * 2f;
        }, 0.2f);

        static readonly float[] BossRoots = { 41.2f, 41.2f, 49f, 38.89f }, MenuRoots = { 55f, 43.65f, 65.41f, 49f };
        static readonly int[] BossRiff = { 0, 0, 12, 0, 0, 10, 0, 7, 0, 0, 12, 0, 15, 13, 12, 7 }, MenuArp = { 0, 7, 12, 15, 19, 15, 12, 7 };

        /// <summary>Chefe e minichefe: 160 batidas por minuto e um baixo que não para.</summary>
        public static AudioClip MusicBoss() => Build("MusicaChefe", 12f, (t, noise, low) =>
        {
            const float beat = 0.375f;
            int bar = (int)(t / (beat * 4f)) % 8, eighth = (int)(t / (beat * 0.5f));
            float inBeat = Mathf.Repeat(t, beat), inEighth = Mathf.Repeat(t, beat * 0.5f), root = BossRoots[bar / 2 % 4], note = root * 2f * Mathf.Pow(2f, BossRiff[eighth % 16] / 12f);
            float kick = Mathf.Sin(Tau * (44f * inBeat + 8f * (1f - Mathf.Exp(-inBeat * 34f)))) * Mathf.Exp(-inBeat * 9f);
            float snare = (int)(t / beat) % 2 == 1 ? (noise * 0.55f + Mathf.Sin(t * Tau * 190f) * 0.4f) * Mathf.Exp(-inBeat * 15f) : 0f;
            float hat = (noise - low) * Mathf.Exp(-Mathf.Repeat(t, beat * 0.25f) * 70f) * 0.12f;
            float bass = (Saw(t, note) + Saw(t, note * 1.008f)) * 0.17f * Mathf.Exp(-inEighth * 6f);
            float choir = bar >= 4 ? (Tri(t, root * 8f) + Tri(t, root * 8f * 1.189f) + Tri(t, root * 8f * 1.498f)) * 0.055f * Mathf.Clamp01(Mathf.Repeat(t, beat * 8f) * 2f) : 0f;
            return (kick * 0.62f + snare * 0.36f + hat + bass + choir) * 0.62f;
        }, 0.08f);

        /// <summary>Menu e sala de espera: um arpejo que parece estar longe.</summary>
        public static AudioClip MusicMenu() => Build("MusicaMenu", 16f, (t, noise, low) =>
        {
            const float step = 0.5f;
            int bar = (int)(t / 4f) % 4;
            float root = MenuRoots[bar], sum = 0f;
            for (int echo = 0; echo < 4; echo++)
            {
                float at = t - echo * 0.37f;
                if (at < 0f) break;
                int i = (int)(at / step);
                float local = Mathf.Repeat(at, step), pitch = MenuRoots[(int)(at / 4f) % 4] * 4f * Mathf.Pow(2f, MenuArp[i % 8] / 12f);
                sum += Tri(at, pitch) * Mathf.Exp(-local * 5f) * Mathf.Clamp01(local * 90f) * Mathf.Pow(0.5f, echo) * 0.16f;
            }
            float inBar = Mathf.Repeat(t, 4f), swell = Mathf.Sin(inBar / 4f * Mathf.PI);
            float pad = (Saw(t, root * 2f) + Saw(t, root * 2.009f) + Saw(t, root * 3f) * 0.6f) * 0.03f * swell;
            return (sum + pad + Mathf.Sin(Tau * root * t) * 0.12f * swell + low * 0.12f) * Mathf.Clamp01((16f - t) * 3f) * 0.8f;
        }, 0.05f);
    }
}
