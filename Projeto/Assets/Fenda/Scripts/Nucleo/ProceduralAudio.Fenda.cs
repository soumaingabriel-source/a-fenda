using UnityEngine;

namespace Fenda
{
    /// <summary>Sons novos da Fenda, sintetizados do mesmo jeito que os do Exile.</summary>
    public static partial class ProceduralAudio
    {
        static float Env(float t, float at, float decay) => t < at ? 0f : Mathf.Exp(-(t - at) * decay);
        static float Tri(float t, float freq) => Mathf.PingPong(t * freq * 4f + 1f, 2f) - 1f;
        static float Saw(float t, float freq) => Mathf.Repeat(t * freq, 1f) * 2f - 1f;
        static float Hump(float t, float length) => Mathf.Sin(Mathf.Clamp01(t / length) * Mathf.PI);

        /// <summary>Sopro grave do lança-chamas.</summary>
        public static AudioClip Flame() => Build("Chama", 0.5f, (t, noise, low) => (low * 2.6f + (noise - low) * 0.12f) * Hump(t, 0.5f) * (0.85f + 0.15f * Mathf.Sin(t * 90f)), 0.12f);

        // Espada
        public static AudioClip Swing(int step) => Build("Golpe" + step, 0.26f + step * 0.04f, (t, noise, low) => (low * 1.9f + (noise - low) * 0.10f) * Mathf.Pow(Hump(t, 0.2f + step * 0.04f), 2f) * 0.85f, 0.16f - step * 0.035f);
        public static AudioClip Slash() => Build("Corte", 0.5f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 85f) * 0.8f + low * Mathf.Exp(-t * 26f) * 2.6f + Mathf.Sin(t * Tau * 78f) * Mathf.Exp(-t * 24f) * 0.9f
            + (Mathf.Sin(t * Tau * 2140f) + Mathf.Sin(t * Tau * 3370f) * 0.6f + Mathf.Sin(t * Tau * 5230f) * 0.3f) * Mathf.Exp(-t * 14f) * 0.13f, 0.1f);
        public static AudioClip HeavySlash() => Build("CorteForte", 0.8f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 50f) * 0.9f + low * Mathf.Exp(-t * 13f) * 3.2f + Mathf.Sin(t * Tau * (70f - t * 30f)) * Mathf.Exp(-t * 11f) * 1.1f
            + (Mathf.Sin(t * Tau * 1480f) + Mathf.Sin(t * Tau * 2570f) * 0.5f) * Mathf.Exp(-t * 9f) * 0.12f, 0.08f);
        public static AudioClip Clang() => Build("Bloqueio", 0.7f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 130f) * 0.8f + (Mathf.Sin(t * Tau * 620f) + Mathf.Sin(t * Tau * 1390f) * 0.8f + Mathf.Sin(t * Tau * 2230f) * 0.5f) * Mathf.Exp(-t * 8f) * 0.28f + low * Mathf.Exp(-t * 30f) * 1.4f, 0.15f);
        public static AudioClip Parry() => Build("Aparo", 0.9f, (t, noise, low) =>
            noise * Mathf.Exp(-t * 120f) * 0.7f + (Mathf.Sin(t * Tau * 1760f) + Mathf.Sin(t * Tau * 2640f) * 0.7f + Mathf.Sin(t * Tau * 3520f) * 0.4f) * Mathf.Exp(-t * 5.5f) * 0.27f, 0.2f);
        public static AudioClip EnergyWave() => Build("Onda", 0.45f, (t, noise, low) =>
            (Saw(t, 420f - t * 620f) * 0.22f + Mathf.Sin(t * Tau * (900f - t * 1300f)) * 0.3f + (noise - low) * 0.12f) * Mathf.Exp(-t * 7f), 0.3f);
        public static AudioClip Charge() => Build("Carga", 0.5f, (t, noise, low) => (Mathf.Sin(t * Tau * (220f + t * 900f)) * 0.22f + low * 0.3f) * Mathf.Clamp01(t * 8f) * Mathf.Clamp01((0.5f - t) * 14f), 0.2f);
        public static AudioClip Ready() => Build("CargaPronta", 0.25f, (t, noise, low) => (Mathf.Sin(t * Tau * 1320f) + Mathf.Sin(t * Tau * 1980f) * 0.5f) * Mathf.Exp(-t * 16f) * 0.3f, 0.3f);

        // Arco e armadilha
        public static AudioClip BowPull() => Build("PuxarArco", 0.6f, (t, noise, low) => (Mathf.Sin(t * Tau * (90f + t * 110f)) * low * 3f + (noise - low) * 0.03f) * Hump(t, 0.6f), 0.2f);
        public static AudioClip BowShot() => Build("SoltarArco", 0.4f, (t, noise, low) =>
            Tri(t, 145f - t * 60f) * Mathf.Exp(-t * 17f) * 0.6f + noise * Mathf.Exp(-t * 95f) * 0.6f + (noise - low) * Mathf.Exp(-t * 11f) * 0.12f, 0.2f);
        public static AudioClip Snap() => Build("Armadilha", 0.4f, (t, noise, low) => (noise * 0.9f + Mathf.Sin(t * Tau * 990f) * 0.5f) * (Mathf.Exp(-t * 60f) + Env(t, 0.05f, 45f)) + low * Mathf.Exp(-t * 20f), 0.3f);

        // Interface e partida
        public static AudioClip Tick() => Build("Roleta", 0.05f, (t, noise, low) => (Mathf.Sin(t * Tau * 1500f) * 0.5f + noise * 0.4f) * Mathf.Exp(-t * 110f), 0.3f);
        public static AudioClip Win() => Build("Sorteado", 1.1f, (t, noise, low) =>
            (Tri(t, 523f) * Env(t, 0f, 6f) + Tri(t, 659f) * Env(t, 0.1f, 6f) + Tri(t, 784f) * Env(t, 0.2f, 5f) + Tri(t, 1046f) * Env(t, 0.32f, 4f)) * 0.24f, 0.3f);
        public static AudioClip Pick() => Build("Escolha", 0.5f, (t, noise, low) => (Tri(t, 660f) * Env(t, 0f, 12f) + Tri(t, 990f) * Env(t, 0.08f, 9f)) * 0.3f, 0.3f);
        public static AudioClip LevelMax() => Build("NivelMaximo", 1.8f, (t, noise, low) =>
            (Saw(t, 196f) * 0.12f + Saw(t, 294f) * 0.1f + Tri(t, 784f) * Env(t, 0.25f, 3f) * 0.3f + Tri(t, 1176f) * Env(t, 0.45f, 2.5f) * 0.3f) * Mathf.Clamp01(t * 5f) * Mathf.Exp(-t * 1.4f) + low * Mathf.Exp(-t * 5f) * 1.2f, 0.05f);
        public static AudioClip Gate() => Build("Portao", 1.2f, (t, noise, low) => low * 2.4f * (Mathf.Exp(-t * 2.4f) * (0.5f + 0.5f * Mathf.Sin(t * 55f)) + Env(t, 0.75f, 12f) * 1.6f), 0.07f);
        public static AudioClip Rift() => Build("Fenda", 2.2f, (t, noise, low) => (Mathf.Sin(t * Tau * (60f + 240f * t * t)) * 0.3f + low * 1.3f + Mathf.Sin(t * Tau * (900f + Mathf.Sin(t * 30f) * 200f)) * 0.05f) * Hump(t, 2.2f), 0.1f);
        public static AudioClip Fail() => Build("Derrota", 2f, (t, noise, low) => (Tri(t, 220f) * Env(t, 0f, 2.2f) + Tri(t, 185f) * Env(t, 0.45f, 2.2f) + Tri(t, 147f) * Env(t, 0.9f, 1.8f)) * 0.3f, 0.2f);
        public static AudioClip Hit() => Build("Acerto", 0.09f, (t, noise, low) => (Mathf.Sin(t * Tau * 1050f) * 0.5f + noise * 0.35f) * Mathf.Exp(-t * 65f), 0.4f);
        public static AudioClip CritHit() => Build("Critico", 0.22f, (t, noise, low) => (Mathf.Sin(t * Tau * 1568f) + Mathf.Sin(t * Tau * 2349f) * 0.6f) * Mathf.Exp(-t * 22f) * 0.36f + noise * Mathf.Exp(-t * 90f) * 0.4f, 0.4f);
        public static AudioClip Kill() => Build("Abate", 0.3f, (t, noise, low) => (Mathf.Sin(t * Tau * (420f + t * 1100f)) * 0.35f + low * 1.4f) * Mathf.Exp(-t * 14f), 0.15f);
        public static AudioClip Hurt() => Build("Dor", 0.3f, (t, noise, low) => low * Mathf.Exp(-t * 16f) * 3f + Mathf.Sin(t * Tau * (150f - t * 160f)) * Mathf.Exp(-t * 14f) * 0.6f, 0.08f);
        public static AudioClip Heal() => Build("Cura", 0.6f, (t, noise, low) => (Mathf.Sin(t * Tau * 660f) * Env(t, 0f, 7f) + Mathf.Sin(t * Tau * 880f) * Env(t, 0.12f, 6f)) * 0.22f, 0.3f);
        public static AudioClip Dash() => Build("Esquiva", 0.3f, (t, noise, low) => (low * 1.6f + (noise - low) * 0.18f) * Mathf.Pow(Hump(t, 0.28f), 1.5f), 0.25f);

        // Inimigos: avisos precisam ser reconhecidos de ouvido
        public static AudioClip Bones() => Build("Ossos", 0.5f, (t, noise, low) => noise * (Env(t, 0f, 70f) + Env(t, 0.07f, 80f) + Env(t, 0.13f, 60f) + Env(t, 0.24f, 70f) + Env(t, 0.33f, 60f)) * 0.45f + Mathf.Sin(t * Tau * 640f) * Mathf.Exp(-t * 20f) * 0.15f, 0.3f);
        public static AudioClip WarnMelee() => Build("AvisoGolpe", 0.35f, (t, noise, low) => (Saw(t, 170f + t * 260f) * 0.22f + low * 0.9f) * Mathf.Clamp01(t * 10f) * Mathf.Clamp01((0.35f - t) * 12f), 0.2f);
        public static AudioClip WarnShot() => Build("AvisoTiro", 0.5f, (t, noise, low) => Mathf.Sin(t * Tau * (700f + t * 900f)) * 0.22f * Mathf.Clamp01(t * 10f) * Mathf.Clamp01((0.5f - t) * 12f), 0.2f);
        public static AudioClip WarnHeavy() => Build("AvisoForte", 0.9f, (t, noise, low) => (Saw(t, 72f + t * 50f) * 0.32f + low * 1.8f + Mathf.Sin(t * Tau * (140f + t * 90f)) * 0.25f) * Mathf.Clamp01(t * 4f) * Mathf.Clamp01((0.9f - t) * 10f), 0.08f);
        public static AudioClip Smash() => Build("Pancada", 1f, (t, noise, low) => noise * Mathf.Exp(-t * 26f) * 0.7f + low * Mathf.Exp(-t * 6f) * 3.4f + Mathf.Sin(t * Tau * (52f - t * 18f)) * Mathf.Exp(-t * 6f), 0.05f);
        public static AudioClip Roar() => Build("Urro", 1.5f, (t, noise, low) => (Saw(t, 82f + Mathf.Sin(t * 21f) * 14f - t * 18f) * 0.4f + low * 1.7f) * Mathf.Clamp01(t * 7f) * Mathf.Clamp01((1.5f - t) * 2f), 0.12f);
        public static AudioClip Bolt2() => Build("Virote", 0.25f, (t, noise, low) => noise * Mathf.Exp(-t * 70f) * 0.7f + Tri(t, 210f) * Mathf.Exp(-t * 26f) * 0.5f, 0.3f);
        public static AudioClip Laser() => Build("TiroLaser", 0.22f, (t, noise, low) => (Saw(t, 1250f - t * 4200f) * 0.26f + Mathf.Sin(t * Tau * (900f - t * 2700f)) * 0.3f) * Mathf.Exp(-t * 15f), 0.3f);
        public static AudioClip Beam() => Build("Feixe", 1.2f, (t, noise, low) => (Saw(t, 110f) * 0.18f + Saw(t, 111.7f) * 0.18f + Mathf.Sin(t * Tau * 880f) * 0.08f + low * 0.7f) * Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1.2f - t) * 6f), 0.2f);
        public static AudioClip Bark() => Build("Latido", 0.28f, (t, noise, low) => (Saw(t, 310f - t * 420f) * 0.34f + Saw(t, 317f - t * 430f) * 0.2f + noise * 0.12f) * (Env(t, 0f, 24f) + Env(t, 0.13f, 26f)), 0.3f);
        public static AudioClip Scrap() => Build("Sucata", 0.8f, (t, noise, low) => noise * Mathf.Exp(-t * 26f) * 0.7f + (Mathf.Sin(t * Tau * 540f) + Mathf.Sin(t * Tau * 870f) * 0.7f + Mathf.Sin(t * Tau * 1630f) * 0.4f) * (Mathf.Exp(-t * 11f) + Env(t, 0.16f, 18f) * 0.7f) * 0.2f + low * Mathf.Exp(-t * 9f) * 1.6f, 0.1f);
        public static AudioClip Whistle() => Build("Assobio", 0.9f, (t, noise, low) => Mathf.Sin(t * Tau * (1500f - t * 950f)) * 0.18f * Mathf.Clamp01(t * 8f) * Mathf.Clamp01((0.9f - t) * 10f), 0.2f);
        public static AudioClip Zap() => Build("Choque", 0.35f, (t, noise, low) => (noise - low) * Mathf.Exp(-t * 14f) * 0.5f * (0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 260f))) + Saw(t, 95f) * Mathf.Exp(-t * 11f) * 0.2f, 0.4f);
        public static AudioClip Splat() => Build("Molhado", 0.35f, (t, noise, low) => low * Mathf.Exp(-t * 15f) * 2.6f + (noise - low) * Mathf.Exp(-t * 34f) * 0.35f, 0.12f);
        public static AudioClip Bubble() => Build("Bolhas", 0.7f, (t, noise, low) => Mathf.Sin(t * Tau * (280f + 160f * Mathf.Sin(t * 34f))) * 0.22f * Hump(t, 0.7f) + low * 0.6f * Hump(t, 0.7f), 0.1f);

        /// <summary>Ambiente contínuo de cada mundo: 0 saguão, 1 castelo, 2 cidade, 3 deserto.</summary>
        public static AudioClip Ambience(int world) => Build("Ambiente" + world, 8f, (t, noise, low) =>
        {
            float loop = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((8f - t) * 2f); // o corte do laço fica no silêncio
            float w = Tau * t;
            float body = world switch
            {
                1 => low * 1.1f * (0.6f + 0.4f * Mathf.Sin(w * 0.25f)) + (Mathf.Sin(w * 55f) + Mathf.Sin(w * 82.5f) * 0.6f) * 0.07f,
                2 => (Saw(t, 55f) + Saw(t, 55.25f)) * 0.035f + low * 0.7f + Mathf.Sin(w * 440f) * 0.012f * Mathf.Max(0f, Mathf.Sin(w * 0.5f)),
                3 => low * 1.7f * (0.45f + 0.55f * Mathf.Sin(w * 0.125f) * Mathf.Sin(w * 0.375f + 1f)) + Mathf.Sin(w * (590f + 6f * Mathf.Sin(w * 0.5f))) * 0.012f * Mathf.Max(0f, Mathf.Sin(w * 0.25f)),
                _ => (Mathf.Sin(w * 65.5f) + Mathf.Sin(w * 98f) * 0.7f + Mathf.Sin(w * 131.25f) * 0.4f * Mathf.Sin(w * 0.25f)) * 0.08f + low * 0.5f
            };
            return body * loop;
        }, 0.02f);

        static readonly float[] CastleBass = { 55f, 55f, 65.41f, 49f }, CityBass = { 55f, 65.41f, 43.65f, 49f }, DesertBass = { 55f, 49f, 43.65f, 41.2f };
        static readonly int[] CastleTune = { 0, -1, 3, -1, 7, -1, 5, 3, 0, -1, -1, 3, 2, -1, -1, -1 }, CityTune = { 0, 7, 12, 7, 3, 7, 10, 7, 0, 7, 12, 15, 10, 7, 3, 7 };
        static readonly int[] DesertTune = { 0, 5, 0, 5, 0, -1, -1, -1, 0, 5, 0, 5, -4, -1, -2, -1 };

        /// <summary>Deserto: galope, violão de cordas graves e um assobio que ninguém sabe de onde vem.</summary>
        static AudioClip MusicDesert() => Build("Musica3", 8.4210526f, (t, noise, low) =>
        {
            const float beat = 0.52631579f;
            int bar = (int)(t / (beat * 4f)) % 4, half = (int)(t / (beat * 0.5f)), step = half % 16, note = DesertTune[step];
            float inBeat = Mathf.Repeat(t, beat), root = DesertBass[bar], quarter = beat * 0.25f, inQuarter = Mathf.Repeat(t, quarter);
            int hoof = (int)(t / quarter) % 4;
            float gallop = hoof == 1 ? 0f : (Mathf.Sin(Tau * (hoof == 0 ? 62f : 96f) * inQuarter) * Mathf.Exp(-inQuarter * 30f) + (noise - low) * Mathf.Exp(-inQuarter * 90f) * 0.25f) * (hoof == 0 ? 0.55f : 0.3f);
            float pluck = root * 2f * (hoof == 0 ? 1f : hoof == 2 ? 1.5f : 2f), twang = Saw(t, pluck) * Mathf.Exp(-inQuarter * 14f) * 0.13f + Tri(t, pluck * 2f) * Mathf.Exp(-inQuarter * 9f) * 0.08f;
            float clap = (int)(t / beat) % 2 == 1 ? (noise - low) * Mathf.Exp(-inBeat * 28f) * 0.2f : 0f;
            float inHalf = Mathf.Repeat(t, beat * 0.5f), whistle = note == -1 ? 0f : Mathf.Sin(Tau * (root * 16f * Mathf.Pow(2f, note / 12f) * t + 0.35f * Mathf.Sin(t * 34f))) * 0.075f * Mathf.Clamp01(inHalf * 40f) * Mathf.Exp(-inHalf * 2.4f);
            return (gallop + twang + clap + whistle + Mathf.Sin(Tau * root * t) * 0.09f) * 0.8f;
        }, 0.08f);

        /// <summary>Música de luta em laço: tambores no Castelo, sintetizador na Cidade, galope no Deserto.</summary>
        public static AudioClip Music(int world) => world == 3 ? MusicDesert() : Build("Musica" + world, world == 2 ? 7.5f : 8f, (t, noise, low) =>
        {
            float beat = world == 2 ? 0.46875f : 0.5f;
            int bar = (int)(t / (beat * 4f)) % 4, half = (int)(t / (beat * 0.5f));
            float inBeat = Mathf.Repeat(t, beat), inHalf = Mathf.Repeat(t, beat * 0.5f), root = (world == 2 ? CityBass : CastleBass)[bar];
            int step = half % 16, note = (world == 2 ? CityTune : CastleTune)[step];
            float tune = note < 0 ? 0f : root * 4f * Mathf.Pow(2f, note / 12f);
            if (world == 2)
            {
                float kick = Mathf.Sin(Tau * (46f * inBeat + 7f * (1f - Mathf.Exp(-inBeat * 32f)))) * Mathf.Exp(-inBeat * 9f);
                float hat = (noise - low) * Mathf.Exp(-Mathf.Repeat(t + beat * 0.5f, beat) * 42f) * 0.16f, snare = (half / 2) % 2 == 1 ? noise * Mathf.Exp(-inBeat * 17f) * 0.24f : 0f;
                float bass = Saw(t, root) * 0.2f * Mathf.Exp(-inHalf * 5f), lead = (Saw(t, tune) + Saw(t, tune * 1.006f)) * 0.045f * Mathf.Exp(-inHalf * 8f);
                return (kick * 0.62f + hat + snare + bass + lead) * 0.62f;
            }
            float Drum(float at, float pitch, float fall) => at < 0f ? 0f : (Mathf.Sin(Tau * (pitch * at + 3f * (1f - Mathf.Exp(-at * 24f)))) + low * 1.6f) * Mathf.Exp(-at * fall);
            float big = Drum(Mathf.Repeat(t, beat * 4f), 48f, 5f) + Drum(Mathf.Repeat(t, beat * 4f) - beat * 1.5f, 48f, 6f) * 0.8f + Drum(Mathf.Repeat(t, beat * 4f) - beat * 2.5f, 52f, 6f) * 0.7f;
            float small = (step % 4 == 2 || step % 8 == 7) ? Drum(inHalf, 105f, 15f) * 0.4f : 0f;
            float strings = (Saw(t, root * 2f) + Saw(t, root * 2.007f) + Saw(t, root * 3f) * 0.6f) * 0.045f * (0.55f + 0.45f * Mathf.Exp(-inHalf * 6f)), horn = note < 0 ? 0f : Tri(t, tune) * 0.09f * Mathf.Exp(-inHalf * 3.5f);
            return (big * 0.6f + small + strings + horn) * 0.6f;
        }, 0.06f);
    }
}
