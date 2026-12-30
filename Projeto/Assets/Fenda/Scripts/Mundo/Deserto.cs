using UnityEngine;

namespace Fenda
{
    /// <summary>Terceiro mundo: um faroeste montado com o que sobrou das outras épocas. Nove salas e o ninho do Escorpião.</summary>
    public static partial class Construir
    {
        static Material Rocha => Mats.Var("ermo_rocha", new Color(0.86f, 0.92f, 1f), 0.22f);
        static Material Rocha2 => Mats.Var("ermo_rocha", new Color(0.72f, 0.56f, 0.5f), 0.3f, 0.9f);
        static Material Areia => Mats.Var("ermo_areia", new Color(0.78f, 0.86f, 1f), 0.22f);
        static Material Lata => Mats.Var("ermo_lata", Color.white, 0.5f);
        static Material Lata2 => Mats.Var("ermo_lata", new Color(0.55f, 0.72f, 0.72f), 0.5f, 0.9f);
        static Material Tabua => Mats.Var("castelo_madeira", new Color(1f, 0.8f, 0.6f), 0.6f);
        static Material Lona => Mats.Var("castelo_tecido", new Color(0.95f, 0.75f, 0.45f), 0.6f);
        static Material Borracha => Mats.Flat(new Color(0.06f, 0.055f, 0.06f), 0f, 0.2f);
        static readonly Color Brasa = new Color(1f, 0.5f, 0.16f), Sol = new Color(1f, 0.78f, 0.45f), Acido = new Color(0.65f, 1f, 0.2f), Letreiro = new Color(1f, 0.35f, 0.2f);

        static Sala Ermo(Transform p, int kind, float z, System.Random r) => kind switch
        {
            0 => Vila(p, z, r), 1 => Canion(p, z, r), 2 => Mina(p, z, r), 3 => Avioes(p, z, r), 4 => Posto(p, z, r),
            5 => Acampamento(p, z, r), 6 => Trem(p, z, r), 7 => Petroleo(p, z, r), 8 => Rinha(p, z, r), _ => Ninho(p, z, r)
        };

        // ---------- peças ----------

        static void Cacto(Obra o, float x, float z, float size)
        {
            Material green = Mats.Var("ermo_areia", new Color(0.32f, 0.62f, 0.32f), 1.4f);
            o.Col(x, z, 0.3f * size, 2.6f * size, green, 8);
            Kit.Ball(o.Root, o.At(x, 2.6f * size, z), 0.62f * size, green);
            foreach (int s in new[] { -1, 1 })
            {
                float y = (s > 0 ? 1.5f : 1.05f) * size;
                Kit.Tube(o.Root, o.At(x + s * 0.45f * size, y, z), 0.17f * size, 0.7f * size, green, new Vector3(0f, 0f, 90f), 1f, 8, "Cacto");
                Kit.Tube(o.Root, o.At(x + s * 0.76f * size, y + 0.4f * size, z), 0.17f * size, 0.9f * size, green, default, 0.9f, 8, "Cacto");
                Kit.Ball(o.Root, o.At(x + s * 0.76f * size, y + 0.85f * size, z), 0.32f * size, green);
            }
            Kit.Ball(o.Root, o.At(x, 2.92f * size, z), 0.24f * size, Mats.Flat(new Color(1f, 0.35f, 0.55f)));
        }

        static void Rochedo(Obra o, float x, float z, float size)
        {
            float yaw = o.Rnd(0f, 90f);
            o.Box(x, z, 1.7f * size, 0.8f * size, 1.5f * size, Rocha2, -0.1f, yaw);
            o.Box(x + 0.15f * size, z - 0.1f * size, 1.1f * size, 0.7f * size, 1f * size, Rocha, 0.6f * size, yaw + 28f);
        }

        /// <summary>Moinho de vento de fazenda, com pás tortas.</summary>
        static void Moinho(Obra o, Vector3 at, float high)
        {
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                Kit.Box(o.Root, at + new Vector3(a * 0.9f, high * 0.5f, b * 0.9f), new Vector3(0.18f, high, 0.18f), Wood2, new Vector3(b * -3f, 0f, a * 3f), "Moinho");
            for (int i = 1; i < 4; i++) Kit.Box(o.Root, at + Vector3.up * high * i * 0.24f, new Vector3(2.2f - i * 0.3f, 0.12f, 2.2f - i * 0.3f), Wood2, default, "Moinho");
            for (int i = 0; i < 10; i++) Kit.Box(o.Root, at + new Vector3(0f, high, -1.3f) + Quaternion.Euler(0f, 0f, i * 36f) * new Vector3(0f, 1.7f, 0f), new Vector3(0.62f, 2.4f, 0.06f), i % 4 == 1 ? Lata2 : Lata, new Vector3(0f, 14f, i * 36f), "Moinho");
            Kit.Box(o.Root, at + new Vector3(0f, high, 1.6f), new Vector3(0.08f, 1.2f, 2.2f), Lata, default, "Moinho");
        }

        static void Caveira(Obra o, float x, float y, float z, float size, float yaw)
        {
            Transform t = Kit.Group(o.Root, "Caveira", o.At(x, y, z), new Vector3(0f, yaw, 0f));
            Material bone = Mats.Var("arma_couro", new Color(1.5f, 1.35f, 1.1f), 1f, 0.4f), hole = Mats.Flat(new Color(0.05f, 0.03f, 0.03f));
            t.localScale = new Vector3(size * o.Miudo, size, size * o.Miudo);
            Kit.Ball(t, Vector3.zero, new Vector3(0.62f, 0.55f, 0.6f), bone); Kit.Box(t, new Vector3(0f, -0.32f, 0.2f), new Vector3(0.32f, 0.5f, 0.34f), bone, new Vector3(18f, 0f, 0f));
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Ball(t, new Vector3(s * 0.17f, 0f, 0.24f), new Vector3(0.18f, 0.2f, 0.12f), hole);
                Kit.Tube(t, new Vector3(s * 0.5f, 0.2f, 0f), 0.09f, 0.55f, bone, new Vector3(0f, 0f, s * -70f), 0.75f, 8); Kit.Tube(t, new Vector3(s * 0.85f, 0.42f, 0f), 0.07f, 0.5f, bone, new Vector3(0f, 0f, s * -20f), 0.1f, 8);
            }
        }

        static void Pneus(Obra o, float x, float z, int high)
        {
            for (int i = 0; i < high; i++) { Kit.Tube(o.Root, o.At(x + o.Rnd(-0.08f, 0.08f), 0.16f + i * 0.31f, z), 0.6f, 0.29f, Borracha, default, 1f, 14, "Pneu"); Kit.Tube(o.Root, o.At(x, 0.17f + i * 0.31f, z), 0.32f, 0.3f, Lata, default, 1f, 10, "Pneu"); }
            o.M.Box(o.At(x, high * 0.155f, z), new Vector3(1.05f, high * 0.31f, 1.05f), null, true);
        }

        static void Fogueira(Obra o, float x, float z)
        {
            for (int i = 0; i < 7; i++) Kit.Ball(o.Root, o.At(x, 0.08f, z) + Quaternion.Euler(0f, i * 51f, 0f) * Vector3.forward * 0.62f, 0.32f, Rocha2);
            for (int i = 0; i < 4; i++) Kit.Tube(o.Root, o.At(x, 0.24f, z), 0.07f, 0.95f, Wood2, new Vector3(62f, i * 90f, 0f), 1f, 6);
            o.Fogo(o.At(x, 0.42f, z), o.Lamp(o.At(x, 1.2f, z), Brasa, 36f, 13f));
        }

        /// <summary>Casa de fachada falsa encostada na parede do lado "s".</summary>
        static void Fachada(Obra o, int s, float z, float wide, string sign, Material wall)
        {
            float x = s * (o.W * 0.5f - 0.9f);
            o.Box(x, z, 1.8f, 5.4f, wide, wall); o.Box(x - s * 0.5f, z, 1f, 1.5f, wide * 0.82f, Tabua, 5.2f);
            o.Box(x - s * 2f, z, 2.4f, 0.22f, wide, Wood2, 0f); o.Box(x - s * 2.1f, z, 2.6f, 0.14f, wide, Lata, 2.95f, 0f, true, 0f, s * 6f);
            foreach (int k in new[] { -1, 1 }) o.Box(x - s * 3f, z + k * (wide * 0.5f - 0.3f), 0.2f, 2.9f, 0.2f, Wood);
            Kit.Box(o.Root, o.At(x - s * 0.93f, 1.35f, z), new Vector3(0.08f, 2.1f, 1.3f), Wood2, default, "Porta");
            foreach (int k in new[] { -1, 1 }) if (wide > 5f) { Kit.Box(o.Root, o.At(x - s * 0.93f, 1.6f, z + k * wide * 0.3f), new Vector3(0.08f, 1.1f, 1.2f), Mats.Glow(Sol, 1.4f), default, "Janela"); Kit.Box(o.Root, o.At(x - s * 0.97f, 1.6f, z + k * wide * 0.3f), new Vector3(0.08f, 1.2f, 0.1f), Wood2); }
            Kit.Box(o.Root, o.At(x - s * 1.06f, 5.95f, z), new Vector3(0.1f, 0.85f, wide * 0.6f), Wood2, default, sign);
            for (int i = 0; i < 5; i++) Kit.Ball(o.Root, o.At(x - s * 1.14f, 5.95f, z + (i - 2) * wide * 0.12f), 0.2f, Mats.Glow(i % 2 == 0 ? Letreiro : Sol, 3f));
            o.Lamp(o.At(x - s * 2.6f, 2.5f, z), Sol, 26f, 11f);
        }

        /// <summary>Paredão de pedra irregular encostado na parede.</summary>
        static void Paredao(Obra o, int s, float from, float to)
        {
            for (float z = from; z < to; z += 2.6f) { float w = o.Rnd(1f, 2.6f), h = o.Rnd(4f, o.H + 2f); o.Box(s * (o.W * 0.5f - w * 0.5f + 0.2f), z + 1.3f, w, h, 3f, o.R.Next(2) == 0 ? Rocha : Rocha2, -0.2f, o.Rnd(-9f, 9f)); }
        }

        static void Destrocos(Obra o, int count)
        {
            for (int i = 0; i < count; i++) o.Box(o.Rnd(-o.W * 0.34f, o.W * 0.34f), o.Rnd(5f, o.L - 4f), o.Rnd(0.25f, 0.7f), 0.1f, o.Rnd(0.25f, 0.7f), i % 3 == 0 ? Lata2 : i % 3 == 1 ? Lata : Wood2, 0f, o.Rnd(0f, 90f), false);
        }

        // ---------- salas ----------

        static Sala Vila(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Vila fantasma", z, 32f, 34f, 7f, r);
            Shell(o, Rocha, Areia, false);
            Fachada(o, -1, 8f, 8f, "Saloon", Tabua); Fachada(o, -1, 26f, 7f, "Banco", Wood2); Fachada(o, 1, 17f, 9f, "Delegacia", Tabua); Fachada(o, 1, 28.5f, 5f, "Funerária", Wood2);
            // Bebedouro de cavalo, carroça sem dono e a forca na praça.
            o.Box(-7f, 16.5f, 1.2f, 0.75f, 3.6f, Wood2); o.Box(-7f, 16.5f, 0.9f, 0.05f, 3.3f, Mats.Glow(new Color(0.2f, 0.5f, 0.6f), 0.7f), 0.7f, 0f, false);
            o.Box(4.6f, 9f, 2f, 0.4f, 3.8f, Wood, 0.75f, 24f); foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(4.6f, 0.7f, 9f) + Quaternion.Euler(0f, 24f, 0f) * new Vector3(s * 1.15f, 0f, k * 1.25f), 0.7f, 0.12f, Wood2, new Vector3(0f, 24f, 90f), 1f, 14, "Roda");
            o.Box(0f, 19f, 3.6f, 1f, 3.6f, Wood); o.Box(-1.5f, 19f, 0.25f, 4.2f, 0.25f, Wood2, 1f); o.Box(-0.4f, 19f, 2.4f, 0.22f, 0.22f, Wood2, 5f); Kit.Tube(o.Root, o.At(0.5f, 4.3f, 19f), 0.03f, 1.4f, Lona); Kit.Ring(o.Root, o.At(0.5f, 3.4f, 19f), 0.28f, Lona, 0.2f, new Vector3(90f, 0f, 0f));
            Barrel(o, -4.6f, 25f, Wood, Iron); Barrel(o, -5.4f, 25.6f, Wood, Iron); Crate(o, 5f, 25f, 1.2f, Wood); Crate(o, -4.6f, 7.4f, 1.2f, Wood); Cacto(o, 8f, 6.2f, 1f);
            Caveira(o, 0f, 6.4f, 0.75f, 1.6f, 0f);
            Destrocos(o, 8);
            return o.Finish("Vila fantasma", "pedra");
        }

        static Sala Canion(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Cânion", z, 30f, 34f, 9f, r);
            Shell(o, Rocha, Areia, false);
            int side = r.Next(2) == 0 ? -1 : 1;
            Paredao(o, side, 3f, 31f); Paredao(o, -side, 3f, 11f); Paredao(o, -side, 22f, 31f);
            // Arco de pedra no meio e uma ponte por cima.
            foreach (int s in new[] { -1, 1 }) { o.Box(s * 5.6f, 17f, 2.6f, 4.6f, 3f, Rocha2, 0f, s * 8f); o.Box(s * 4.2f, 17f, 2f, 1.6f, 2.6f, Rocha, 4.1f, 0f, true, 0f, s * -24f); }
            o.Box(0f, 17f, 7.4f, 1.3f, 2.6f, Rocha2, 5.2f);
            Rochedo(o, -3f, 9f, 1.3f); Rochedo(o, 4f, 12f, 1f); Rochedo(o, 3f, 24.5f, 1.4f); Rochedo(o, -4.6f, 27f, 1f);
            Cacto(o, -0.4f, 28.6f, 1.1f); Cacto(o, 7.4f, 7f, 0.9f); Cacto(o, -7.2f, 21f, 1.3f);
            Caveira(o, 0f, 5f, 15.5f, 1.4f, 180f);
            // Costelas gigantes enterradas.
            for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(s * 1.5f, 0.9f, 20.6f + i * 1.1f), 0.12f, 2.3f, Mats.Var("arma_couro", new Color(1.5f, 1.35f, 1.1f), 1f, 0.4f), new Vector3(0f, 0f, s * 28f), 0.35f, 7, "Costela");
            o.Lamp(o.At(0f, 3.4f, 17f), Sol, 34f, 15f);
            return o.Finish("Cânion", "pedra");
        }

        static Sala Mina(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Mina", z, 28f, 32f, 6.4f, r);
            Shell(o, Rocha2, Mats.Var("ermo_areia", new Color(0.7f, 0.58f, 0.5f), 0.3f), true, Rocha2);
            // Escoras, trilho com carrinhos e cristais.
            for (int i = 0; i < 4; i++)
            {
                float cz = 5f + i * 7.4f;
                foreach (int s in new[] { -1, 1 }) o.Box(s * 6.4f, cz, 0.6f, 6f, 0.6f, Wood);
                o.Box(0f, cz, 13.6f, 0.55f, 0.65f, Wood, 5.6f, 0f, false);
                o.Lamp(o.At(i % 2 == 0 ? -5.6f : 5.6f, 4.2f, cz), Brasa, 34f, 14f); Kit.Ball(o.Root, o.At(i % 2 == 0 ? -6f : 6f, 4.4f, cz - 0.42f), 0.3f, Mats.Glow(Sol, 5f));
            }
            for (int i = 0; i < 15; i++) o.Box(0f, 2.4f + i * 2f, 2.2f, 0.07f, 0.4f, Wood2, 0f, o.Rnd(-4f, 4f), false);
            foreach (int s in new[] { -1, 1 }) o.Box(s * 0.75f, 16f, 0.12f, 0.16f, 30f, Iron, 0f, 0f, false);
            foreach (float cz in new[] { 10.6f, 21.4f })
            {
                o.Box(0f, cz, 1.7f, 1f, 2.4f, Lata, 0.45f); o.Box(0f, cz, 1.4f, 0.35f, 2f, cz < 15f ? Mats.Glow(new Color(1f, 0.75f, 0.2f), 0.8f) : Rocha, 1.35f, 0f, false);
                foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(s * 0.8f, 0.3f, cz + k * 0.75f), 0.3f, 0.14f, Iron, new Vector3(0f, 0f, 90f));
            }
            Color[] gems = { new Color(0.3f, 0.95f, 0.8f), new Color(0.75f, 0.4f, 1f) };
            foreach (int s in new[] { -1, 1 })
                foreach (float cz in new[] { 7.2f, 25f })
                {
                    float x = s * 11.6f; Color c = gems[(s + 1) / 2];
                    o.Box(x, cz, 3f, 1f, 3f, Rocha2, -0.1f, 20f);
                    for (int i = 0; i < 5; i++) Kit.Blade(o.Root, o.At(x + o.Rnd(-0.8f, 0.8f), 0.8f, cz + o.Rnd(-0.8f, 0.8f)), 0.4f, 0.4f, o.Rnd(1f, 2.2f), Mats.Glow(c, 1.5f), new Vector3(-90f + o.Rnd(-28f, 28f), o.Rnd(0f, 90f), 0f));
                    o.Lamp(o.At(x - s, 2f, cz), c, 26f, 10f);
                }
            Crate(o, -4f, 16f, 1.2f, Wood); Crate(o, 3.8f, 14.6f, 1.1f, Wood); Barrel(o, 4.6f, 17f, Red, Iron); Barrel(o, -4.2f, 27.6f, Red, Iron); Rochedo(o, 4.4f, 27.4f, 1f);
            return o.Finish("Mina", "pedra");
        }

        static Sala Avioes(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Cemitério de aviões", z, 32f, 36f, 7f, r);
            Shell(o, Rocha, Areia, false);
            Material white = Mats.Var("ermo_lata", new Color(1.2f, 1.2f, 1.15f), 0.4f, 0.8f), red = Mats.Var("robo_chapa", new Color(0.9f, 0.3f, 0.22f), 0.5f, 0.9f);
            // Fuselagem partida em duas, com janelas: dá para passar por baixo da asa.
            void Body(float x, float cz, float yaw, float length, bool nose)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Kit.Tube(o.Root, o.At(x, 1.9f, cz), 1.9f, length, white, new Vector3(90f, yaw, 0f), 1f, 16, "Fuselagem");
                Kit.Tube(o.Root, o.At(x, 1.95f, cz), 1.93f, 0.5f, red, new Vector3(90f, yaw, 0f), 1f, 16);
                if (nose) Kit.Ball(o.Root, o.At(x, 1.9f, cz) + q * Vector3.forward * length * 0.5f, new Vector3(3.8f, 3.8f, 4.4f), white, new Vector3(0f, yaw, 0f), "Bico");
                foreach (int s in new[] { -1, 1 }) for (int i = 0; i < (int)(length / 1.2f); i++) Kit.Ball(o.Root, o.At(x, 2.4f, cz) + q * new Vector3(s * 1.82f, 0f, (i + 0.5f) * 1.2f - length * 0.5f), new Vector3(0.12f, 0.5f, 0.42f), i % 3 == 0 ? Mats.Glow(Sol, 1.2f) : Borracha, new Vector3(0f, yaw, 0f), "Janela");
                o.M.Box(o.At(x, 1.8f, cz), new Vector3(3.2f, 3.6f, length + (nose ? 2f : 0f)), null, true, new Vector3(0f, yaw, 0f));
            }
            Body(-5.4f, 11f, 28f, 8f, true); Body(5.6f, 23f, -52f, 8f, false);
            o.Box(-2f, 16.4f, 9.4f, 0.3f, 2.8f, white, 2.6f, -34f, true, 0f, 8f); o.Box(1.6f, 13.6f, 0.8f, 2.4f, 0.8f, Lata);
            // Leme em pé e motor caído.
            o.Box(9.4f, 9f, 0.4f, 4.6f, 3f, red, 0f, 20f); Kit.Tube(o.Root, o.At(-7f, 0.95f, 25f), 0.95f, 2.6f, Lata2, new Vector3(90f, 40f, 0f), 0.85f, 14, "Motor"); o.M.Box(o.At(-7f, 0.95f, 25f), new Vector3(1.8f, 1.9f, 2.5f), null, true, new Vector3(0f, 40f, 0f));
            for (int i = 0; i < 8; i++) Kit.Box(o.Root, o.At(-7f, 0.95f, 25f) + Quaternion.Euler(0f, 40f, 0f) * (Vector3.forward * 1.36f + Quaternion.Euler(0f, 0f, i * 45f) * Vector3.up * 0.45f), new Vector3(0.16f, 0.8f, 0.05f), Iron, new Vector3(0f, 40f, i * 45f));
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) o.Box(s * (1.6f + i * 1.3f), 28.6f + i * 0.6f, 0.9f, 1.1f, 0.9f, red, 0f, s * 15f);
            Rochedo(o, 10.6f, 30f, 1.2f); Cacto(o, -10.8f, 17f, 1.1f); Cacto(o, 0.6f, 8f, 0.8f); Pneus(o, 4.4f, 15f, 3); Crate(o, -3f, 22f, 1.1f, Lata);
            o.Lamp(o.At(0f, 3.6f, 18f), Sol, 30f, 15f);
            Destrocos(o, 12);
            return o.Finish("Cemitério de aviões", "pedra");
        }

        static Sala Posto(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Posto da última chance", z, 30f, 34f, 7f, r);
            Shell(o, Rocha, Mats.Var("cidade_asfalto", new Color(1.1f, 0.9f, 0.72f), 0.25f), false);
            // Cobertura das bombas.
            foreach (int s in new[] { -1, 1 }) foreach (float cz in new[] { 12f, 19f }) o.Box(s * 5f, cz, 0.6f, 5f, 0.6f, Lata);
            o.Box(0f, 15.5f, 13f, 0.7f, 10f, Mats.Var("robo_chapa", new Color(0.9f, 0.32f, 0.2f), 0.4f, 0.9f), 5f, 0f, false);
            foreach (int s in new[] { -1, 1 }) o.Neon(0f, 5.35f, 15.5f + s * 5.05f, new Vector3(13f, 0.16f, 0.06f), Letreiro, 3.5f);
            o.Lamp(o.At(0f, 4.4f, 15.5f), new Color(1f, 0.92f, 0.75f), 60f, 17f);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 2.6f, 15.5f, 1.6f, 0.24f, 6f, Lata2);
                foreach (int k in new[] { -1, 1 }) { o.Box(s * 2.6f, 15.5f + k * 1.7f, 0.8f, 1.9f, 1f, k > 0 ? Red : Lata, 0.24f); Kit.Box(o.Root, o.At(s * 2.6f, 1.7f, 15.5f + k * 1.7f), new Vector3(0.84f, 0.4f, 0.7f), Mats.Glow(Acido, 1.6f)); }
            }
            // Loja de conveniência com a frente arrombada.
            o.Box(-10.6f, 27.6f, 8f, 3.6f, 7f, Tabua); o.Box(-10.6f, 27.6f, 8.6f, 0.4f, 7.6f, Lata, 3.6f); Kit.Box(o.Root, o.At(-6.55f, 1.7f, 27f), new Vector3(0.08f, 1.6f, 3.4f), Mats.Glow(Sol, 1.2f)); o.Lamp(o.At(-5.4f, 2f, 27f), Sol, 24f, 10f);
            Car(o, 9f, 9f, 30f, new Color(0.85f, 0.6f, 0.35f)); Car(o, 6f, 26f, -64f, new Color(0.45f, 0.65f, 0.62f)); Car(o, -8.6f, 8.6f, 96f, new Color(0.9f, 0.4f, 0.3f));
            Pneus(o, 1f, 7.4f, 4); Pneus(o, 2.3f, 7.8f, 2); Barrel(o, 7.6f, 15f, Red, Iron); Barrel(o, -7.6f, 15.4f, Red, Iron); Cacto(o, 12f, 28f, 1.4f);
            // Placa alta da estrada.
            o.Box(11.6f, 16.5f, 0.35f, 7.6f, 0.35f, Lata); o.Neon(11f, 6.6f, 16.5f, new Vector3(0.24f, 1.6f, 3.4f), Letreiro, 2.2f, 0f, 24f);
            return o.Finish("Posto da última chance", "pedra");
        }

        static Sala Acampamento(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Acampamento", z, 32f, 34f, 6f, r);
            Shell(o, Lata, Areia, false);
            for (float cz = 1.5f; cz < o.L; cz += 2.2f) foreach (int s in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(s * (o.W * 0.5f + 0.5f), 6.7f, cz), 0.18f, 1.5f, Wood2, new Vector3(0f, 0f, s * o.Rnd(-6f, 22f)), 0.05f, 6, "Estaca");
            void Tent(float x, float cz, float yaw, Material cloth)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                foreach (int s in new[] { -1, 1 }) { Vector3 at = q * new Vector3(s * 0.95f, 0f, 0f); o.Box(x + at.x, cz + at.z, 0.14f, 3f, 4f, cloth, -0.1f, yaw, false, 0f, s * 34f); }
                o.M.Box(o.At(x, 1.1f, cz), new Vector3(2.6f, 2.2f, 4f), null, true, new Vector3(0f, yaw, 0f));
                Kit.Tube(o.Root, o.At(x, 2.5f, cz), 0.06f, 4.6f, Wood2, new Vector3(90f, yaw, 0f), 1f, 6);
            }
            Tent(-9.4f, 8f, 24f, Lona); Tent(9.6f, 10f, -30f, Red); Tent(-9.8f, 25.6f, 70f, Red); Tent(9.4f, 27f, -78f, Lona);
            Fogueira(o, 0f, 17f);
            for (int i = 0; i < 4; i++) { float a = i * 90f + 45f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 3.3f; o.Box(d.x, 17f + d.z, 2.2f, 0.55f, 0.6f, Wood2, 0f, a); }
            // Torre de vigia e barricadas de carro.
            o.Box(-5.4f, 17.6f, 2.4f, 3.4f, 2.4f, Wood, 0f, 10f); o.Box(-5.4f, 17.6f, 3.2f, 0.25f, 3.2f, Tabua, 3.4f, 10f); o.Box(-5.4f, 17.6f, 3.4f, 0.16f, 3.4f, Lata, 5.6f, 10f, false); foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) Kit.Box(o.Root, o.At(-5.4f + s * 1.4f, 4.6f, 17.6f + k * 1.4f), new Vector3(0.14f, 2.2f, 0.14f), Wood2);
            Car(o, 5.6f, 20f, 80f, new Color(0.7f, 0.5f, 0.35f)); o.Box(3f, 9f, 3.6f, 1.2f, 0.8f, Lata2, 0f, 16f); o.Box(-3.2f, 26.6f, 3.6f, 1.2f, 0.8f, Lata, 0f, -14f); Pneus(o, 0.4f, 10f, 3); Pneus(o, 4.4f, 27f, 4);
            foreach (int s in new[] { -1, 1 }) { Caveira(o, s * 4.4f, 6.6f, 0.75f, 1.1f, 0f); foreach (float cz in new[] { 14f, 21.5f }) { o.Box(s * 12f, cz, 0.18f, 2.6f, 0.18f, Wood2); o.Fogo(o.At(s * 12f, 2.8f, cz), o.Lamp(o.At(s * 11.6f, 3f, cz), Brasa, 30f, 12f)); } }
            Barrel(o, 7f, 14.4f, Red, Iron); Crate(o, -6.6f, 12.4f, 1.2f, Wood); Crate(o, -7.6f, 13f, 0.9f, Wood);
            return o.Finish("Acampamento", "pedra");
        }

        static Sala Trem(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Trem assaltado", z, 32f, 36f, 7f, r);
            Shell(o, Rocha, Areia, false);
            for (int i = 0; i < 16; i++) o.Box(0f, 2.4f + i * 2.1f, 3.4f, 0.08f, 0.5f, Wood2, 0f, 0f, false);
            foreach (int s in new[] { -1, 1 }) o.Box(s * 1.1f, 18f, 0.14f, 0.2f, 34f, Iron, 0f, 0f, false);
            // Vagões fora do trilho, em zigue-zague, com plataforma no teto do baixo.
            void Wagon(float x, float cz, float yaw, Material body, float tall, bool open)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                o.Box(x, cz, 3f, tall, 7f, body, 0.75f, yaw); o.Box(x, cz, 3.3f, 0.25f, 7.3f, Iron, 0.6f, yaw);
                foreach (int k in new[] { -1, 1 }) foreach (int s in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(x, 0.45f, cz) + q * new Vector3(s * 1.3f, 0f, k * 2.3f), 0.45f, 0.2f, Iron, new Vector3(0f, yaw, 90f), 1f, 14, "Roda");
                if (open) foreach (int s in new[] { -1, 1 }) Kit.Box(o.Root, o.At(x, 1.9f, cz) + q * new Vector3(s * 1.52f, 0f, 0f), new Vector3(0.05f, 1.8f, 2.4f), Borracha, new Vector3(0f, yaw, 0f), "Vão");
                else foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Kit.Box(o.Root, o.At(x, 2.4f, cz) + q * new Vector3(s * 1.52f, 0f, -2.4f + i * 1.6f), new Vector3(0.05f, 0.8f, 0.9f), Mats.Glow(Sol, 1.3f), new Vector3(0f, yaw, 0f), "Janela");
            }
            Wagon(-3.4f, 9.6f, 34f, Red, 2.8f, false); Wagon(4.2f, 17.6f, -28f, Tabua, 2.6f, true); Wagon(-3.6f, 25.4f, 40f, Lata2, 2.6f, false);
            // Locomotiva tombada no fundo.
            Kit.Tube(o.Root, o.At(8.6f, 1.6f, 28f), 1.6f, 6f, Iron, new Vector3(90f, 64f, 0f), 1f, 16, "Caldeira"); o.M.Box(o.At(8.6f, 1.6f, 28f), new Vector3(3f, 3.2f, 6f), null, true, new Vector3(0f, 64f, 0f));
            Kit.Ring(o.Root, o.At(5.86f, 1.6f, 26.66f), 1.3f, Mats.Glow(Brasa, 2.4f), 0.3f, new Vector3(90f, 64f, 0f)); o.Lamp(o.At(4.8f, 2f, 26f), Brasa, 38f, 12f); Kit.Tube(o.Root, o.At(7.4f, 3.7f, 27.3f), 0.5f, 1.3f, Iron, default, 1.6f, 12, "Chaminé");
            // Cofre arrombado com moedas.
            o.Box(-9f, 16.6f, 1.8f, 1.9f, 1.8f, Iron, 0f, 20f); for (int i = 0; i < 12; i++) Kit.Tube(o.Root, o.At(-8f + o.Rnd(-0.8f, 0.9f), 0.04f, 17.4f + o.Rnd(-0.8f, 0.8f)), 0.13f, 0.04f, Mats.Var("arma_metal", new Color(1f, 0.8f, 0.3f), 2f), default, 1f, 10, "Moeda");
            Crate(o, 9f, 10f, 1.4f, Wood); Crate(o, 10.4f, 10.8f, 1.1f, Wood); Barrel(o, 2.4f, 23f, Red, Iron); Rochedo(o, -11f, 28f, 1.3f); Cacto(o, 11f, 20f, 1.2f); Cacto(o, -10.6f, 7f, 1f);
            Destrocos(o, 10);
            return o.Finish("Trem assaltado", "pedra");
        }

        static Sala Petroleo(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Poços de petróleo", z, 32f, 34f, 7f, r);
            Shell(o, Lata, Mats.Var("ermo_areia", new Color(0.75f, 0.64f, 0.56f), 0.25f), false);
            // Cavalo de pau: bomba de petróleo.
            void Pump(float x, float cz, float yaw)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                o.Box(x, cz, 2f, 0.5f, 5f, Lata2, 0f, yaw);
                foreach (int s in new[] { -1, 1 }) Kit.Box(o.Root, o.At(x, 1.9f, cz) + q * new Vector3(s * 0.6f, 0f, 0f), new Vector3(0.24f, 3.2f, 0.24f), Iron, new Vector3(0f, yaw, s * 9f), "Bomba");
                Kit.Box(o.Root, o.At(x, 3.6f, cz), new Vector3(0.4f, 0.5f, 5.4f), Red, new Vector3(-13f, yaw, 0f), "Bomba"); Kit.Box(o.Root, o.At(x, 4f, cz) + q * Vector3.forward * 2.7f, new Vector3(0.5f, 1.7f, 0.7f), Red, new Vector3(-13f, yaw, 0f), "Bomba");
                Kit.Tube(o.Root, o.At(x, 1.8f, cz) + q * Vector3.forward * 2.9f, 0.05f, 3.4f, Iron); Kit.Tube(o.Root, o.At(x, 1.2f, cz) - q * Vector3.forward * 2f, 0.9f, 0.4f, Lata, new Vector3(0f, yaw, 90f), 1f, 14, "Bomba");
                o.M.Box(o.At(x, 1.4f, cz), new Vector3(1.8f, 2.8f, 4.8f), null, true, new Vector3(0f, yaw, 0f));
            }
            Pump(-6f, 10f, 20f); Pump(6.4f, 17f, -160f); Pump(-6.4f, 25f, 40f);
            // Torre em chamas no meio e tanques nos cantos.
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) o.Box(a * 1.3f, 17.5f + b * 1.3f, 0.26f, 8.6f, 0.26f, Iron, 0f, 0f, true, b * -5f, a * 5f);
            o.Box(0f, 17.5f, 2.8f, 1f, 2.8f, Lata2); for (int i = 0; i < 3; i++) o.Box(0f, 17.5f, 2.5f - i * 0.5f, 0.14f, 2.5f - i * 0.5f, Iron, 2.6f + i * 2.2f, 0f, false);
            for (int i = 0; i < 4; i++) o.Fogo(o.At(o.Rnd(-0.3f, 0.3f), 1.4f + i * 0.5f, 17.5f + o.Rnd(-0.3f, 0.3f)), null); o.Lamp(o.At(0f, 3f, 15f), Brasa, 70f, 20f); o.Lamp(o.At(0f, 3f, 20f), Brasa, 50f, 16f);
            foreach (int s in new[] { -1, 1 }) { o.Col(s * 12.4f, s > 0 ? 7f : 17.5f, 2.2f, 4.2f, Lata, 16); Kit.Ring(o.Root, o.At(s * 12.4f, 3f, s > 0 ? 7f : 17.5f), 2.26f, Mats.Var("robo_chapa", new Color(0.9f, 0.32f, 0.2f), 0.6f), 0.06f); }
            // Poças de óleo.
            for (int i = 0; i < 5; i++) Kit.Disc(o.Root, o.At(o.Rnd(-10f, 10f), 0.02f + i * 0.002f, o.Rnd(6f, 30f)), o.Rnd(0.9f, 2f), Mats.Flat(new Color(0.03f, 0.025f, 0.04f), 0.3f, 0.95f));
            Barrel(o, 3.4f, 9f, Red, Iron); Barrel(o, 4.2f, 9.6f, Lata, Iron); Barrel(o, 2.8f, 25.6f, Red, Iron); Barrel(o, 9f, 25f, Red, Iron); Barrel(o, 9.8f, 25.8f, Lata, Iron); o.Box(4.6f, 27.4f, 3.4f, 1.2f, 0.8f, Lata2, 0f, 12f); Crate(o, -1.6f, 28f, 1.2f, Lata);
            return o.Finish("Poços de petróleo", "pedra");
        }

        static Sala Rinha(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Rinha de robôs", z, 32f, 34f, 7f, r);
            Shell(o, Lata, Areia, false);
            // Gaiola aberta no meio, com arquibancadas e holofotes.
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 8f;
                Kit.Tube(o.Root, o.At(d.x, 2.2f, 17f + d.z), 0.13f, 4.4f, Iron, default, 1f, 8, "Poste");
                Kit.Box(o.Root, o.At(d.x * 0.66f, 5f, 17f + d.z * 0.66f), new Vector3(0.12f, 0.12f, 5.6f), Iron, new Vector3(16f, a, 0f), "Arco");
                o.M.Box(o.At(d.x, 2.2f, 17f + d.z), new Vector3(0.35f, 4.4f, 0.35f), null, true);
                if (i % 3 == 1) { Vector3 m = Quaternion.Euler(0f, a + 15f, 0f) * Vector3.forward * 7.75f; o.Box(m.x, 17f + m.z, 3.8f, 1.2f, 0.16f, i % 2 == 0 ? Lata : Lata2, 0f, a + 15f); }
            }
            Kit.Ring(o.Root, o.At(0f, 4.4f, 17f), 8.1f, Iron, 0.03f); Kit.Ring(o.Root, o.At(0f, 0.03f, 17f), 6.6f, Mats.Glow(Letreiro, 1f), 0.03f);
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 3; i++) o.Box(s * (12.2f + i * 1.3f), 27f, 1.3f, 0.7f + i * 0.7f, 8f, Tabua); // arquibancada
                o.Box(s * 12f, 8.4f, 0.3f, 5.6f, 0.3f, Lata); o.Neon(s * 11.6f, 5.5f, 8.4f, new Vector3(0.7f, 0.7f, 1f), new Color(1f, 0.95f, 0.8f), 5f); o.Lamp(o.At(s * 9.6f, 4.6f, 10f), new Color(1f, 0.92f, 0.75f), 60f, 18f);
                Pneus(o, s * 4.6f, 5f, 3); Pneus(o, s * 3f, 29f, 2);
                Caveira(o, s * 5f, 6.4f, 0.75f, 1.2f, 0f);
            }
            // Robôs vencidos.
            for (int i = 0; i < 2; i++) { float x = i == 0 ? -3f : 3.4f, cz = i == 0 ? 19.6f : 14.6f; o.Box(x, cz, 1.6f, 1f, 1.3f, Plate, 0f, 30f + i * 80f, true, 0f, 14f); Kit.Ball(o.Root, o.At(x + 1.1f, 0.35f, cz - 0.6f), 0.7f, Metal); Kit.Tube(o.Root, o.At(x - 0.9f, 0.2f, cz + 0.8f), 0.14f, 1.4f, Metal, new Vector3(88f, 30f, 0f)); }
            o.Box(0f, 28.4f, 3.4f, 1.1f, 1f, Tabua); Crate(o, -9.6f, 17f, 1.2f, Lata); Barrel(o, 10f, 17f, Red, Iron);
            return o.Finish("Rinha de robôs", "pedra");
        }

        static Sala Ninho(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Ninho do Escorpião", z, 50f, 52f, 9f, r);
            Shell(o, Rocha, Areia, false);
            Back(o, Rocha);
            Paredao(o, -1, 2f, 48f); Paredao(o, 1, 2f, 48f);
            for (int i = 0; i < 8; i++)
            {
                // Dentes de pedra em volta e ovos brilhando entre eles.
                float a = i * 45f + 22f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 16.5f;
                o.Box(d.x, 26f + d.z, 2.4f, i % 2 == 0 ? 3.4f : 5.6f, 2.2f, i % 2 == 0 ? Rocha2 : Rocha, -0.2f, a);
                o.Box(d.x * 1.04f, 26f + d.z * 1.04f, 1.5f, 1.6f, 1.4f, Rocha, i % 2 == 0 ? 3f : 5.2f, a + 20f);
                Vector3 e = Quaternion.Euler(0f, a + 22f, 0f) * Vector3.forward * 20f;
                for (int k = 0; k < 3; k++) Kit.Ball(o.Root, o.At(e.x + o.Rnd(-1f, 1f), 0.4f, 26f + e.z + o.Rnd(-1f, 1f)), new Vector3(0.7f, 1f, 0.7f) * o.Rnd(0.7f, 1.3f), Mats.Glow(Acido, 0.9f), default, "Ovo");
                if (i % 2 == 0) o.Lamp(o.At(e.x * 0.9f, 1.8f, 26f + e.z * 0.9f), Acido, 36f, 13f);
            }
            for (int i = 0; i < 3; i++) Kit.Ring(o.Root, o.At(0f, 0.03f, 26f), 6f + i * 5f, Mats.Var("ermo_areia", new Color(0.55f, 0.42f, 0.34f), 0.4f), 0.05f);
            // Ossada de algo que era ainda maior.
            for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(s * (3.6f - i * 0.2f), 2.6f - i * 0.2f, 40f + i * 1.7f), 0.26f, 6.2f - i * 0.5f, Mats.Var("arma_couro", new Color(1.5f, 1.35f, 1.1f), 1f, 0.4f), new Vector3(0f, 0f, s * 24f), 0.3f, 8, "Costela");
            Caveira(o, 0f, 6.4f, 50.4f, 5f, 180f);
            Rachadura(o.Root, o.At(0f, 18f, 58f), 10f, Violet, Quaternion.identity);
            o.Lamp(o.At(0f, 7f, 26f), Sol, 60f, 26f);
            return o.Finish("Ninho do Escorpião", "pedra");
        }
    }
}
