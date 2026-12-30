using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Os nove modelos de sala de cada mundo, as duas arenas e a sala de espera.</summary>
    public static partial class Construir
    {
        sealed class Obra
        {
            public Transform Root;
            public Malha M = new Malha();
            /// <summary>A parede da frente, com a porta. Fica à parte porque também aparece para quem está na sala anterior.</summary>
            public Malha F = new Malha();
            public float X, Z, W, L, H;
            /// <summary>
            /// Escala do chão. As salas são desenhadas em metros "de planta" e esticadas em X e Z no fim; a altura não muda,
            /// então rampa, cobertura e pulo continuam valendo. Porta e parede usam medida real: T e G já vêm divididos.
            /// </summary>
            public float E = 1f;
            public float T => Thick / E;
            public float G => Gap / E;
            public Vector3 Real(Vector3 p) => new Vector3(X + (p.x - X) * E, p.y, Z + (p.z - Z) * E);
            public void Esticar(Transform t) { t.localScale = new Vector3(E, 1f, E); t.localPosition = new Vector3(X * (1f - E), 0f, Z * (1f - E)); }
            public void Escala(float e)
            {
                E = e;
                foreach (Malha m in new[] { M, F }) { m.Estica = e; m.Desvio = new Vector2(X * (1f - e), Z * (1f - e)); }
            }
            /// <summary>Móvel pequeno cresce menos que a sala, para não virar uma panqueca.</summary>
            public float Miudo => 1.15f / Mathf.Max(1.15f, E);
            public void Fogo(Vector3 at, Light light) => Mundo.Tocha(Real(at), light);
            /// <summary>As paredes laterais só entram no fim, quando já se sabe onde cabe uma porta.</summary>
            public Material Parede, Chao, Teto;
            public bool Encaixa;
            /// <summary>Quanto de chão livre uma porta lateral precisa ter na frente. As celas da Masmorra pedem mais, para não abrir atrás da grade.</summary>
            public float Folga;
            public System.Random R;
            public readonly List<Light> Luzes = new List<Light>();

            public float Rnd(float a, float b) => a + (float)R.NextDouble() * (b - a);
            public Vector3 At(float x, float y, float z) => new Vector3(X + x, y, Z + z);

            /// <summary>Caixa apoiada na altura "y", centro em x,z contados a partir da entrada da sala.</summary>
            public void Box(float x, float z, float sx, float sy, float sz, Material m, float y = 0f, float yaw = 0f, bool solid = true, float pitch = 0f, float roll = 0f) =>
                M.Box(At(x, y + sy * 0.5f, z), new Vector3(sx, sy, sz), m, solid, new Vector3(pitch, yaw, roll));

            /// <summary>Caixa da parede da frente.</summary>
            public void Face(float x, float z, float sx, float sy, float sz, Material m, float y = 0f) => F.Box(At(x, y + sy * 0.5f, z), new Vector3(sx, sy, sz), m);

            public void Col(float x, float z, float r, float h, Material m, int sides = 10) => M.Column(At(x, 0f, z), r, h, m, sides);

            /// <summary>Rampa que sobe na direção do giro.</summary>
            public void Ramp(float x, float z, float width, float run, float rise, Material m, float yaw)
            {
                float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg, length = Mathf.Sqrt(run * run + rise * rise);
                Quaternion q = Quaternion.Euler(-angle, yaw, 0f);
                M.Box(At(x, rise * 0.5f, z) - q * Vector3.up * 0.2f, new Vector3(width, 0.4f, length), m, true, new Vector3(-angle, yaw, 0f));
            }

            public Light Lamp(Vector3 at, Color color, float power, float range)
            {
                var light = Kit.Group(Root, "Luz", at).gameObject.AddComponent<Light>();
                light.color = color; light.intensity = power * (1f + (E - 1f) * 1.1f); light.range = range * (1f + (E - 1f) * 0.8f); light.shadows = LightShadows.None;
                Luzes.Add(light);
                return light;
            }

            public void Torch(float x, float y, float z, Vector3 off, bool lit = true)
            {
                Vector3 at = At(x, y, z) + off * 0.35f;
                Transform t = Kit.Group(Root, "Tocha", at);
                Kit.Tube(t, Vector3.zero, 0.05f, 0.6f, Wood, new Vector3(off.z * 18f, 0f, -off.x * 18f), 1.3f, 6);
                Kit.Tube(t, off * 0.09f + Vector3.up * 0.28f, 0.1f, 0.14f, Iron, default, 1.3f, 8);
                Fogo(at + off * 0.1f + Vector3.up * 0.42f, lit ? Lamp(at + off * 0.5f + Vector3.up * 0.4f, new Color(1f, 0.5f, 0.18f), 32f, 13f) : null);
            }

            public void Neon(float x, float y, float z, Vector3 size, Color c, float power = 3f, float yaw = 0f, float light = 0f)
            {
                Kit.Box(Root, At(x, y, z), size, Mats.Glow(c, power), new Vector3(0f, yaw, 0f), "Neon");
                if (light > 0f) Lamp(At(x, y, z) + Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.8f, c, light, 13f);
            }

            public Sala Finish(string name, string floor)
            {
                if (Parede != null) Laterais(this);
                M.Finish("Paredes", Root);
                Renderer[] parts = Root.GetComponentsInChildren<Renderer>();
                Renderer[] front = F.Finish("Frente", Root).GetComponentsInChildren<Renderer>();
                foreach (Collider c in Root.GetComponentsInChildren<Collider>()) c.gameObject.layer = Camadas.Mundo;
                Esticar(Root);
                return new Sala { Nome = name, Piso = floor, X = X, Z0 = Z, Largura = W * E, Comprimento = L * E, Altura = H, Parede = Parede, Chao = Chao, Teto = Teto, Partes = parts, Frente = front, Luzes = Luzes.ToArray() };
            }
        }

        const float Gap = 5f, GapHeight = 4.5f, Thick = 1.2f;
        static readonly Color Pink = new Color(1f, 0.2f, 0.6f), Blue = new Color(0.15f, 0.7f, 1f), Violet = new Color(0.65f, 0.3f, 1f);

        static Material Stone => Mats.Var("castelo_parede", Color.white, 0.32f);
        static Material Stone2 => Mats.Var("castelo_parede", new Color(0.78f, 0.7f, 0.66f), 0.5f, 0.8f);
        static Material Floor => Mats.Var("castelo_chao", Color.white, 0.3f);
        static Material Wood => Mats.Var("castelo_madeira", Color.white, 0.6f);
        static Material Wood2 => Mats.Var("castelo_madeira", new Color(0.62f, 0.5f, 0.42f), 0.5f, 0.9f);
        static Material Iron => Mats.Var("castelo_ferro", new Color(0.8f, 0.8f, 0.85f), 1f, 0.7f);
        static Material Red => Mats.Var("castelo_tecido", new Color(1f, 0.32f, 0.22f), 0.6f);
        static Material Gold => Mats.Var("castelo_tecido", new Color(1f, 0.72f, 0.25f), 0.6f);

        static Material Road => Mats.Var("cidade_asfalto", Color.white, 0.25f);
        static Material Wall => Mats.Var("cidade_concreto", new Color(0.8f, 0.82f, 0.95f), 0.25f);
        static Material Wall2 => Mats.Var("cidade_concreto", new Color(0.5f, 0.48f, 0.62f), 0.35f, 0.9f);
        static Material Metal => Mats.Var("cidade_metal", new Color(0.8f, 0.82f, 0.95f), 0.5f);
        static Material Rust => Mats.Var("cidade_metal", new Color(0.9f, 0.55f, 0.42f), 0.5f, 0.9f);
        static Material Sign => Mats.Var("cidade_neon", Color.white, 0.25f);
        static Material Plate => Mats.Var("robo_chapa", new Color(1f, 0.75f, 0.3f), 0.5f);

        static Obra Start(Transform parent, string name, float z, float w, float l, float h, System.Random r)
        {
            var o = new Obra { Root = new GameObject(name).transform, X = LadoX, Encaixa = LadoX == 0f, Z = z, W = w, L = l, H = h, R = r };
            o.Root.SetParent(parent, false);
            o.Escala(s_escala);
            return o;
        }

        /// <summary>Quanto a planta das salas, das arenas e das encruzilhadas cresce.</summary>
        const float EscalaSala = 1.4f, EscalaArena = 1.24f;
        static float s_escala = 1f;

        static void Shell(Obra o, Material wall, Material floor, bool roof, Material roofMat = null)
        {
            float half = o.W * 0.5f, thick = o.T, gap = o.G;
            o.Box(0f, o.L * 0.5f, o.W + 2f / o.E, 1f, o.L, floor, -1f);
            o.Parede = wall; o.Chao = floor; o.Teto = roof ? roofMat ?? wall : null;
            // Parede da frente, alta o bastante para tapar a sala vizinha.
            // Nas bifurcações as salas ficam lado a lado, então ela vai só até a própria parede.
            float high = 9f, side = (o.X != 0f ? half + thick : Mathf.Max(half + thick + 8f / o.E, 33f / o.E)) - gap * 0.5f;
            foreach (int s in new[] { -1, 1 }) o.Face(s * (gap * 0.5f + side * 0.5f), 0f, side, high, thick, wall);
            o.Face(0f, 0f, gap, high - GapHeight, thick, wall, GapHeight);
            if (roof) o.Box(0f, o.L * 0.5f, o.W + 2f / o.E, 0.8f, o.L, roofMat ?? wall, o.H);
        }

        static void Back(Obra o, Material wall) => o.Box(0f, o.L, o.W + o.T * 2f, 9f, o.T, wall);

        static void Crate(Obra o, float x, float z, float size, Material m, float y = 0f) => o.Box(x, z, size * o.Miudo, size, size * o.Miudo, m, y, o.Rnd(-25f, 25f));

        static void Barrel(Obra o, float x, float z, Material m, Material band)
        {
            float k = o.Miudo;
            Kit.Tube(o.Root, o.At(x, 0.55f, z), 0.42f * k, 1.1f, m, default, 1f, 12, "Barril");
            foreach (float y in new[] { 0.25f, 0.85f }) Kit.Tube(o.Root, o.At(x, y, z), 0.44f * k, 0.07f, band);
            o.M.Box(o.At(x, 0.55f, z), new Vector3(0.75f * k, 1.1f, 0.75f * k), null, true);
        }

        static void Banner(Obra o, float x, float y, float z, Vector3 off, Material m)
        {
            bool side = Mathf.Abs(off.x) > 0.5f;
            Vector3 at = o.At(x, y, z) + off * 0.12f;
            Kit.Box(o.Root, at, side ? new Vector3(0.05f, 3.2f, 1.4f) : new Vector3(1.4f, 3.2f, 0.05f), m, default, "Estandarte");
            Kit.Box(o.Root, at + off * 0.03f, side ? new Vector3(0.05f, 1.4f, 0.4f) : new Vector3(0.4f, 1.4f, 0.05f), Gold, default, "Estandarte");
            Kit.Box(o.Root, at + Vector3.up * 1.65f, side ? new Vector3(0.12f, 0.1f, 1.7f) : new Vector3(1.7f, 0.1f, 0.12f), Iron);
        }

        static void Battlement(Obra o, Material m)
        {
            for (float z = 1f; z < o.L; z += 2.4f) foreach (int s in new[] { -1, 1 }) o.Box(s * (o.W * 0.5f + 0.6f), z, 1.2f, 1.1f, 1.2f, m, o.H);
        }

        /// <summary>Rachadura luminosa: a própria Fenda.</summary>
        public static void Rachadura(Transform parent, Vector3 at, float size, Color color, Quaternion turn)
        {
            Transform root = Kit.Group(parent, "Fenda", at);
            root.localRotation = turn;
            var random = new System.Random(7);
            Vector3 from = Vector3.down * size;
            Material hot = Mats.Glow(new Color(0.92f, 0.8f, 1f), 5f), halo = Mats.Add(new Color(color.r, color.g, color.b, 0.35f));
            const int parts = 9;
            for (int i = 1; i <= parts; i++)
            {
                float t = i / (float)parts, wide = Mathf.Sin(t * Mathf.PI * 0.94f) * size * 0.09f + size * 0.012f;
                Vector3 to = new Vector3(((float)random.NextDouble() - 0.5f) * size * 0.45f, (t * 2f - 1f) * size, 0f), way = to - from;
                Vector3 turnZ = new Vector3(0f, 0f, -Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg);
                Kit.Box(root, (from + to) * 0.5f, new Vector3(wide, way.magnitude * 1.08f, 0.05f), hot, turnZ);
                Kit.Box(root, (from + to) * 0.5f + Vector3.forward * 0.05f, new Vector3(wide * 3.4f, way.magnitude * 1.15f, 0.04f), halo, turnZ);
                from = to;
            }
            Kit.NoShadow(root);
        }

        // ---------- sala de espera ----------

        public static Sala Espera(Transform parent)
        {
            Obra o = Start(parent, "Sala de espera", -16f, 32f, 32f, 0f, new System.Random(3));
            Material half = Mats.Var("cidade_concreto", new Color(0.62f, 0.55f, 0.85f), 0.3f);
            // Metade castelo, metade cidade, emendadas pela Fenda.
            o.Box(-7f, 16f, 14f, 1.2f, 28f, Floor, -1.2f);
            o.Box(7f, 16f, 14f, 1.2f, 28f, half, -1.2f);
            o.Box(0f, 16f, 0.35f, 0.04f, 28f, Mats.Glow(Violet, 4f), 0f, 0f, false);
            for (int i = 0; i < 26; i++) o.Box(o.Rnd(-14f, 14f), o.Rnd(3f, 29f), o.Rnd(2f, 5f), o.Rnd(1.5f, 5f), o.Rnd(2f, 5f), i % 2 == 0 ? Stone2 : Wall2, -6.4f + o.Rnd(-2f, 0f), o.Rnd(0f, 90f), false);
            // Beirada baixa que segura todo mundo na plataforma.
            foreach (int s in new[] { -1, 1 }) { o.Box(s * 14f, 16f, 0.7f, 1.1f, 28f, s < 0 ? Stone : Wall); o.Box(0f, 16f + s * 14f, 28f, 1.1f, 0.7f, s < 0 ? Stone : Wall); }
            foreach (int s in new[] { -1, 1 })
            {
                var wall = new GameObject("Limite") { layer = Camadas.Mundo }.AddComponent<BoxCollider>();
                wall.transform.SetParent(o.Root, false); wall.center = o.At(s * 14.2f, 5f, 16f); wall.size = new Vector3(0.6f, 12f, 30f);
                wall = new GameObject("Limite") { layer = Camadas.Mundo }.AddComponent<BoxCollider>();
                wall.transform.SetParent(o.Root, false); wall.center = o.At(0f, 5f, 16f + s * 14.2f); wall.size = new Vector3(30f, 12f, 0.6f);
            }
            foreach (float z in new[] { 6f, 16f, 26f }) { o.Col(-10.5f, z, 0.6f, z == 16f ? 3.2f : 5.5f, Stone); o.Torch(-10.5f, 2.4f, z, Vector3.right * 1.8f); }
            foreach (float z in new[] { 6f, 26f }) { o.Box(10.5f, z, 1.6f, 4.2f, 1.6f, Metal); o.Neon(9.65f, 2.6f, z, new Vector3(0.08f, 1.6f, 0.9f), z < 10f ? Pink : Blue, 3f, 0f, 22f); }
            Crate(o, -5f, 24f, 1.2f, Wood); Crate(o, -6.3f, 24.5f, 0.9f, Wood); Crate(o, -5.2f, 24.1f, 0.8f, Wood, 1.2f);
            Barrel(o, -7.4f, 9f, Wood, Iron); Barrel(o, 6f, 9f, Rust, Metal); Barrel(o, 6.9f, 9.7f, Rust, Metal);
            o.Box(6.5f, 24f, 3.4f, 1f, 1.7f, Plate, 0f, 20f);
            o.Box(0f, 25.5f, 7f, 0.5f, 5f, Stone2);
            Rachadura(o.Root, o.At(0f, 5.8f, 27.5f), 5f, Violet, Quaternion.identity);
            o.Lamp(o.At(0f, 4f, 24.5f), Violet, 60f, 20f);
            // Pedaços de épocas flutuando em volta.
            for (int i = 0; i < 34; i++)
            {
                float a = i / 34f * Mathf.PI * 2f, d = o.Rnd(24f, 62f);
                Transform rock = Kit.Box(o.Root, o.At(Mathf.Cos(a) * d, o.Rnd(-14f, 22f), 16f + Mathf.Sin(a) * d), new Vector3(o.Rnd(2f, 7f), o.Rnd(2f, 9f), o.Rnd(2f, 7f)), i % 3 == 0 ? Stone : i % 3 == 1 ? Wall : Metal, new Vector3(o.Rnd(-30f, 30f), o.Rnd(0f, 90f), o.Rnd(-30f, 30f)), "Pedaço");
                if (i % 3 == 2) Kit.Box(rock, new Vector3(0f, 0f, -0.51f), new Vector3(0.6f, 0.05f, 0.02f), Mats.Glow(i % 2 == 0 ? Pink : Blue, 4f));
            }
            return o.Finish("Sala de espera", "pedra");
        }

        /// <summary>Corredor curto onde o grupo aparece ao entrar no mundo. A Fenda fica nas costas.</summary>
        public static Sala Antessala(Transform parent, int world)
        {
            Obra o = Start(parent, "Entrada", 0f, 12f, 14f, 6f, new System.Random(1));
            Material wall = ParedeDe(world);
            o.Box(0f, 7f, 14f, 1f, 16f, ChaoDe(world), -1f);
            foreach (int s in new[] { -1, 1 }) o.Box(s * 6.6f, 7f, Thick, 9f, 16f, wall);
            o.Box(0f, -0.6f, 14f, 9f, Thick, wall);
            Rachadura(o.Root, o.At(0f, 3.2f, 0.25f), 2.8f, Violet, Quaternion.identity);
            o.Lamp(o.At(0f, 3f, 2f), Violet, 40f, 14f);
            if (world == 1) { o.Torch(-6f, 2.6f, 10f, Vector3.right); o.Torch(6f, 2.6f, 10f, Vector3.left); }
            else if (world == 3) { o.Lamp(o.At(0f, 4.4f, 10f), new Color(1f, 0.8f, 0.5f), 30f, 14f); Crate(o, -4.6f, 11f, 1.1f, Wood); Barrel(o, 4.8f, 10.6f, Lata, Iron); }
            else { o.Neon(-5.95f, 3f, 9f, new Vector3(0.08f, 0.5f, 3f), Pink, 3f, 0f, 20f); o.Neon(5.95f, 3f, 9f, new Vector3(0.08f, 0.5f, 3f), Blue, 3f, 0f, 20f); }
            return o.Finish("Entrada", "pedra");
        }

        /// <summary>Passado no lugar do modelo, pede a arena do chefe.</summary>
        public const int Arena = -1;

        public static Sala Fazer(Transform parent, int world, int kind, float z, System.Random r)
        {
            s_escala = kind == Arena ? EscalaArena : EscalaSala;
            Sala made = Montada(parent, world, kind, z, r);
            s_escala = 1f;
            return made;
        }

        static Sala Montada(Transform parent, int world, int kind, float z, System.Random r) =>
            world == 1
                ? kind switch { 0 => Patio(parent, z, r), 1 => Salao(parent, z, r), 2 => Masmorra(parent, z, r), 3 => Muralha(parent, z, r), 4 => Capela(parent, z, r), 5 => Forja(parent, z, r), 6 => Biblioteca(parent, z, r), 7 => Cemiterio(parent, z, r), 8 => Adega(parent, z, r), _ => Trono(parent, z, r) }
                : world == 3
                ? Ermo(parent, kind, z, r)
                : kind switch { 0 => Rua(parent, z, r), 1 => Mercado(parent, z, r), 2 => Fabrica(parent, z, r), 3 => Telhado(parent, z, r), 4 => Estacao(parent, z, r), 5 => Garagem(parent, z, r), 6 => Boate(parent, z, r), 7 => Laboratorio(parent, z, r), 8 => FerroVelho(parent, z, r), _ => Patamar(parent, z, r) };

        // ---------- castelo ----------

        static Sala Patio(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Pátio", z, 30f, 32f, 7f, r);
            Shell(o, Stone, Floor, false);
            Battlement(o, Stone);
            // Poço no meio.
            for (int i = 0; i < 8; i++) { float a = i * 45f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 1.9f; o.Box(d.x, 16f + d.z, 1.6f, 1f, 0.5f, Stone2, 0f, a); }
            o.Box(0f, 16f, 3.2f, 0.7f, 3.2f, Mats.Glow(new Color(0.1f, 0.35f, 0.6f), 0.8f), 0f, 22f, false);
            foreach (int s in new[] { -1, 1 }) o.Box(s * 1.9f, 16f, 0.25f, 3f, 0.25f, Wood);
            o.Box(0f, 16f, 4.6f, 0.2f, 2.6f, Wood2, 3f);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 12.5f, 22f, 5f, 1.8f, 12f, Stone2);
                o.Ramp(s * 12.5f, 13f, 4f, 6f, 1.8f, Stone2, 0f);
                o.Torch(s * 15f, 3.4f, 6f, Vector3.left * s); o.Torch(s * 15f, 4.4f, 24f, Vector3.left * s);
                Banner(o, s * 15f, 4.4f, 15f, Vector3.left * s, Red);
                o.Box(s * 7f, 8f, 2.4f, 1.1f, 1.2f, Wood, 0f, s * 20f);
                Barrel(o, s * 8.5f, 25f, Wood, Iron);
            }
            Crate(o, -5f, 24f, 1.4f, Wood); Crate(o, 5.5f, 21f, 1.2f, Wood2); Crate(o, 5.7f, 21.1f, 0.9f, Wood, 1.2f); Crate(o, 7f, 14f, 1.1f, Wood);
            for (int i = 0; i < 4; i++) o.Box(-9f + i * 0.4f, 9f + i * 0.9f, 1.3f, 0.9f, 1.1f, Mats.Var("castelo_tecido", new Color(1f, 0.85f, 0.4f), 1f, 1f), 0f, i * 25f);
            return o.Finish("Pátio", "pedra");
        }

        static Sala Salao(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Salão", z, 28f, 32f, 9f, r);
            Shell(o, Stone, Floor, true, Wood2);
            o.Box(0f, 16f, 5f, 0.04f, 28f, Red, 0f, 0f, false);
            for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) { o.Col(s * 9.5f, 5f + i * 7.2f, 0.7f, 9f, Stone); if (i % 2 == 0) o.Torch(s * 9.5f, 3f, 5f + i * 7.2f, Vector3.left * s * 2.2f); }
            for (int i = 0; i < 5; i++) o.Box(0f, 3f + i * 6.6f, 28f, 0.5f, 0.6f, Wood, 8.3f, 0f, false);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 5.6f, 15f, 1.7f, 0.95f, 11f, Wood);
                foreach (int k in new[] { -1, 1 }) o.Box(s * 5.6f + k * 1.4f, 15f, 0.5f, 0.45f, 10f, Wood2);
                for (int i = 0; i < 5; i++) { Kit.Tube(o.Root, o.At(s * 5.6f + o.Rnd(-0.5f, 0.5f), 1.05f, 11f + i * 2f), 0.09f, 0.2f, Mats.Var("arma_metal", new Color(1.1f, 0.8f, 0.3f), 2f)); Kit.Ball(o.Root, o.At(s * 5.6f + o.Rnd(-0.5f, 0.5f), 1f, 10f + i * 2.1f), new Vector3(0.36f, 0.12f, 0.36f), Wood2); }
                Banner(o, s * 14f, 5f, 8.5f, Vector3.left * s, Red); Banner(o, s * 14f, 5f, 16f, Vector3.left * s, Gold); Banner(o, s * 14f, 5f, 23f, Vector3.left * s, Red);
            }
            o.Box(0f, 27f, 9f, 0.35f, 3f, Stone2);
            foreach (float zz in new[] { 10f, 22f })
            {
                Kit.Ring(o.Root, o.At(0f, 6.2f, zz), 1.6f, Iron, 0.12f); Kit.Tube(o.Root, o.At(0f, 7.6f, zz), 0.04f, 2.8f, Iron);
                for (int i = 0; i < 6; i++) Kit.Ball(o.Root, o.At(0f, 6.35f, zz) + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 1.6f, 0.16f, Mats.Glow(new Color(1f, 0.65f, 0.25f), 5f));
                o.Lamp(o.At(0f, 5.8f, zz), new Color(1f, 0.62f, 0.28f), 55f, 18f);
            }
            return o.Finish("Salão", "pedra");
        }

        static Sala Masmorra(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Masmorra", z, 28f, 30f, 6f, r);
            o.Folga = 5.4f;
            Material dark = Mats.Var("castelo_parede", new Color(0.62f, 0.6f, 0.66f), 0.4f, 0.9f);
            Shell(o, dark, Mats.Var("castelo_chao", new Color(0.68f, 0.66f, 0.7f), 0.35f, 0.9f), true, dark);
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++)
                {
                    float cz = 4.5f + i * 7f;
                    o.Box(s * 11.5f, cz + 3.5f, 5f, 6f, 0.6f, dark);
                    if ((i + (s + 1) / 2) % 3 == 0) continue; // cela aberta
                    for (int k = 0; k < 11; k++) Kit.Box(o.Root, o.At(s * 9.1f, 2.2f, cz - 3f + k * 0.6f), new Vector3(0.09f, 4.4f, 0.09f), Iron, default, "Grade");
                    o.M.Box(o.At(s * 9.1f, 2.2f, cz), new Vector3(0.15f, 4.4f, 6.4f), null, true);
                    Kit.Box(o.Root, o.At(s * 9.1f, 4.4f, cz), new Vector3(0.16f, 0.2f, 6.4f), Iron);
                }
                o.Torch(s * 9f, 2.7f, 8f, Vector3.left * s); o.Torch(s * 9f, 2.7f, 22f, Vector3.left * s);
            }
            foreach (float cz in new[] { 9f, 21f }) foreach (int s in new[] { -1, 1 }) o.Box(s * 4.2f, cz, 1.5f, 6f, 1.5f, dark);
            for (int i = 0; i < 9; i++) Kit.Tube(o.Root, o.At(o.Rnd(-7f, 7f), 5f, o.Rnd(4f, 27f)), 0.035f, 2f, Iron, new Vector3(o.Rnd(-8f, 8f), 0f, 0f), 1f, 5, "Corrente");
            o.Box(0f, 15f, 3f, 0.8f, 1.2f, Wood2); Crate(o, 6.5f, 14f, 1.1f, Wood2); Crate(o, -6.5f, 16f, 1.2f, Wood2); Barrel(o, 6.8f, 26f, Wood, Iron); Barrel(o, -6.4f, 4.4f, Wood, Iron);
            o.Lamp(o.At(0f, 4.5f, 15f), new Color(0.6f, 0.9f, 0.45f), 24f, 14f);
            return o.Finish("Masmorra", "pedra");
        }

        static Sala Muralha(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Muralha", z, 28f, 32f, 6f, r);
            Shell(o, Stone, Floor, false);
            Battlement(o, Stone);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 11.5f, 16f, 5f, 2.4f, 20f, Stone);
                o.Ramp(s * 11.5f, 2.2f + 1f, 4f, 6.2f, 2.4f, Stone2, 0f);
                o.Ramp(s * 11.5f, 28.8f, 4f, 6.2f, 2.4f, Stone2, 180f);
                for (int i = 0; i < 5; i++) o.Box(s * 9.3f, 8f + i * 4f, 0.6f, 0.9f, 1.6f, Stone2, 2.4f);
                o.Torch(s * 14f, 4.6f, 10f, Vector3.left * s); o.Torch(s * 14f, 4.6f, 22f, Vector3.left * s);
            }
            // Balista quebrada e barricadas.
            o.Box(0f, 16f, 1f, 0.9f, 3.6f, Wood, 0f, 30f); o.Box(0f, 16f, 4.4f, 0.3f, 0.4f, Wood2, 0.9f, 30f);
            o.Box(-4f, 9f, 3.4f, 1.2f, 0.7f, Wood, 0f, 14f); o.Box(4f, 23f, 3.4f, 1.2f, 0.7f, Wood, 0f, -12f); o.Box(4.5f, 10f, 2f, 1.5f, 1.4f, Stone2, 0f, 40f); o.Box(-5f, 22f, 2.2f, 1.6f, 1.6f, Stone2, 0f, 15f);
            Banner(o, 0f, 6.8f, 0.6f, Vector3.forward, Red);
            Barrel(o, -7.4f, 5f, Wood, Iron); Barrel(o, 7.6f, 27f, Wood, Iron);
            return o.Finish("Muralha", "pedra");
        }

        static Sala Capela(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Capela", z, 26f, 32f, 9f, r);
            Shell(o, Stone, Floor, true, Stone2);
            Color[] glass = { new Color(1f, 0.45f, 0.15f), new Color(1f, 0.75f, 0.2f), new Color(0.9f, 0.2f, 0.25f), new Color(0.35f, 0.55f, 1f) };
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 4; i++)
                {
                    float wz = 5f + i * 7.2f;
                    for (int k = 0; k < 6; k++) Kit.Box(o.Root, o.At(s * 12.95f, 3f + k * 0.75f, wz + (k % 2) * 0.55f - 0.28f), new Vector3(0.1f, 0.68f, 1f), Mats.Glow(glass[(i + k) % 4], 1.6f), default, "Vitral");
                    o.Lamp(o.At(s * 11f, 4.5f, wz), glass[i], 20f, 11f);
                    if (i > 0) o.Col(s * 9.5f, wz - 3.6f, 0.55f, 9f, Stone);
                }
            for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) if ((i * 3 + s) % 7 != 0) { o.Box(s * 4.8f, 6f + i * 3.4f, 5f, 0.5f, 0.7f, Wood, 0f, o.Rnd(-6f, 6f)); o.Box(s * 4.8f, 6.35f + i * 3.4f, 5f, 1.1f, 0.12f, Wood2); }
            o.Box(0f, 27f, 10f, 0.5f, 5f, Stone2); o.Box(0f, 27.4f, 3f, 1.1f, 1.2f, Gold, 0.5f);
            Kit.Box(o.Root, o.At(0f, 5f, 31.2f), new Vector3(0.35f, 3f, 0.2f), Mats.Glow(new Color(1f, 0.8f, 0.4f), 2f)); Kit.Box(o.Root, o.At(0f, 5.6f, 31.2f), new Vector3(1.8f, 0.35f, 0.2f), Mats.Glow(new Color(1f, 0.8f, 0.4f), 2f));
            o.Torch(-4f, 1.4f, 27f, Vector3.zero); o.Torch(4f, 1.4f, 27f, Vector3.zero);
            return o.Finish("Capela", "pedra");
        }

        static Sala Forja(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Forja", z, 28f, 30f, 7f, r);
            Shell(o, Stone2, Floor, true, Wood2);
            Material lava = Mats.Glow(new Color(1f, 0.32f, 0.05f), 3.2f);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 12f, 15f, 4f, 3.4f, 6f, Stone); o.Box(s * 9.95f, 15f, 0.14f, 1.5f, 3.2f, lava, 0.7f, 0f, false);
                o.Box(s * 12f, 15f, 2.4f, 3.6f, 3f, Stone, 3.4f);
                o.Lamp(o.At(s * 8.6f, 1.8f, 15f), new Color(1f, 0.4f, 0.1f), 60f, 15f);
                o.Fogo(o.At(s * 9.8f, 1.2f, 14.4f), null); o.Fogo(o.At(s * 9.8f, 1.2f, 15.6f), null);
                for (int i = 0; i < 4; i++) { Kit.Blade(o.Root, o.At(s * 13.8f, 1.8f, 4f + i * 1f), 0.14f, 0.05f, 1.6f, Iron, new Vector3(-90f, 90f, 0f)); Kit.Blade(o.Root, o.At(s * 13.8f, 1.8f, 23f + i * 1f), 0.14f, 0.05f, 1.6f, Iron, new Vector3(-90f, 90f, 0f)); }
                o.Box(s * 13.6f, 5.5f, 0.3f, 0.2f, 5f, Wood, 2.4f, 0f, false);
                o.Torch(s * 14f, 3.4f, 25f, Vector3.left * s);
                // Bigorna.
                o.Box(s * 5.5f, 12f, 0.8f, 0.8f, 0.8f, Wood); o.Box(s * 5.5f, 12f, 0.6f, 0.4f, 1.5f, Iron, 0.8f);
                o.Box(s * 6f, 21.5f, 4f, 1f, 1.4f, Wood, 0f, s * 12f);
            }
            for (int i = 0; i < 2; i++) o.Col(0f, 9.5f + i * 11f, 0.8f, 7f, Stone);
            o.Box(0f, 15f, 4f, 0.55f, 1.6f, Stone2); o.Box(0f, 15f, 3.4f, 0.06f, 1f, lava, 0.55f, 0f, false);
            Crate(o, -3f, 5.4f, 1.2f, Wood); Crate(o, 9.6f, 6.5f, 1.3f, Wood2); Barrel(o, -9.8f, 7f, Wood, Iron); Barrel(o, -9f, 24f, Wood, Iron); Crate(o, 3.4f, 25.5f, 1.1f, Wood);
            return o.Finish("Forja", "pedra");
        }

        static Sala Biblioteca(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Biblioteca", z, 30f, 34f, 8f, r);
            Shell(o, Stone, Floor, true, Wood2);
            Material[] books = { Mats.Var("castelo_tecido", new Color(0.75f, 0.2f, 0.16f), 1f), Mats.Var("castelo_tecido", new Color(0.2f, 0.42f, 0.3f), 1f), Mats.Var("castelo_tecido", new Color(0.25f, 0.3f, 0.6f), 1f), Mats.Var("castelo_tecido", new Color(0.8f, 0.6f, 0.25f), 1f) };
            // Uma estante cheia: a caixa é sólida, os livros são só enfeite.
            void Shelf(float x, float zz, float wide, float tall, bool side)
            {
                o.Box(x, zz, side ? 0.9f : wide, tall, side ? wide : 0.9f, Wood2);
                for (int row = 0; row < (int)(tall / 0.85f); row++)
                    for (int i = 0; i < 4; i++)
                    {
                        float at = (i - 1.5f) * wide * 0.23f, h = o.Rnd(0.42f, 0.6f);
                        o.Box(x + (side ? 0f : at), zz + (side ? at : 0f), side ? 1f : wide * 0.2f, h, side ? wide * 0.2f : 1f, books[o.R.Next(4)], 0.22f + row * 0.85f, 0f, false);
                    }
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) Shelf(s * (i % 2 == 0 ? 7.2f : 9.4f), 7.5f + i * 6.4f, 6.6f, 3.6f, false);
                for (int i = 0; i < 4; i++) Shelf(s * 14.4f, 6f + i * 7.4f, 5f, 5.4f, true);
                o.Torch(s * 14.8f, 5.9f, 9.7f, Vector3.left * s); o.Torch(s * 14.8f, 5.9f, 24.5f, Vector3.left * s);
                o.Box(s * 3.4f, 28.6f, 1.6f, 0.9f, 1.6f, Wood, 0f, s * 20f);
            }
            // Mesa de leitura com o globo.
            o.Box(0f, 17f, 2.6f, 0.95f, 5.6f, Wood);
            Kit.Ball(o.Root, o.At(0f, 1.75f, 17f), 1.1f, Mats.Var("castelo_tecido", new Color(0.4f, 0.65f, 0.8f), 0.8f)); Kit.Ring(o.Root, o.At(0f, 1.75f, 17f), 0.75f, Gold, 0.08f, new Vector3(28f, 0f, 0f));
            foreach (float zz in new[] { 14.9f, 19.1f }) { Kit.Tube(o.Root, o.At(0.6f, 1.12f, zz), 0.05f, 0.32f, Mats.Flat(new Color(0.95f, 0.92f, 0.8f))); o.Fogo(o.At(0.6f, 1.33f, zz), null); }
            foreach (float zz in new[] { 9f, 25f })
            {
                Kit.Ring(o.Root, o.At(0f, 5.6f, zz), 1.5f, Iron, 0.12f); Kit.Tube(o.Root, o.At(0f, 6.8f, zz), 0.04f, 2.4f, Iron);
                for (int i = 0; i < 6; i++) Kit.Ball(o.Root, o.At(0f, 5.75f, zz) + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 1.5f, 0.16f, Mats.Glow(new Color(1f, 0.7f, 0.3f), 5f));
                o.Lamp(o.At(0f, 5.2f, zz), new Color(1f, 0.68f, 0.34f), 52f, 18f);
            }
            for (int i = 0; i < 7; i++) o.Box(o.Rnd(-4.5f, 4.5f), o.Rnd(6f, 30f), 0.5f, 0.12f, 0.36f, books[i % 4], 0f, o.Rnd(0f, 180f), false);
            return o.Finish("Biblioteca", "pedra");
        }

        static Sala Cemiterio(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Cemitério", z, 32f, 34f, 5f, r);
            Shell(o, Stone2, Mats.Var("castelo_chao", new Color(0.55f, 0.62f, 0.48f), 0.35f, 1f), false);
            Battlement(o, Stone2);
            Color ghost = new Color(0.45f, 1f, 0.6f);
            foreach (int s in new[] { -1, 1 })
            {
                for (int row = 0; row < 4; row++)
                    for (int i = 0; i < 2; i++)
                    {
                        float x = s * (5f + i * 3.4f), zz = 6.5f + row * 4.6f, tall = o.Rnd(1.1f, 1.6f), lean = o.Rnd(-9f, 9f);
                        o.Box(x, zz, 1.1f, tall, 0.32f, Stone, -0.1f, o.Rnd(-12f, 12f), true, 0f, lean);
                        o.Box(x, zz + s * 0f - 1.2f, 1.2f, 0.12f, 2f, Mats.Var("castelo_chao", new Color(0.42f, 0.34f, 0.28f), 0.5f, 1f), 0f, 0f, false);
                        if (i == 0 && row % 2 == 0) o.Fogo(o.At(x + 0.8f, 0.18f, zz - 0.4f), null);
                    }
                // Cripta com a porta brilhando.
                o.Box(s * 12.4f, 26f, 5.4f, 3.4f, 6f, Stone); o.Box(s * 12.4f, 26f, 6.2f, 0.5f, 6.8f, Stone2, 3.4f); o.Box(s * 12.4f, 26f, 4f, 0.5f, 4.6f, Stone2, 3.9f);
                o.Box(s * 9.66f, 26f, 0.1f, 2.3f, 1.5f, Mats.Glow(ghost, 1.4f), 0f, 0f, false);
                foreach (int k in new[] { -1, 1 }) o.Col(s * 9.2f, 26f + k * 1.7f, 0.26f, 3.4f, Stone, 8);
                o.Lamp(o.At(s * 8.4f, 1.6f, 26f), ghost, 34f, 13f);
                // Árvore seca.
                float tx = s * 13.2f, tz = 12f;
                o.Col(tx, tz, 0.38f, 4.2f, Wood2, 7);
                for (int i = 0; i < 6; i++) Kit.Tube(o.Root, o.At(tx, 3.1f + i * 0.32f, tz) + Quaternion.Euler(0f, i * 61f, 0f) * new Vector3(0f, 0.5f, 0.8f), 0.09f, 2.1f, Wood2, new Vector3(48f, i * 61f, 0f), 0.15f, 5, "Galho");
                o.Torch(s * 16f, 3f, 6f, Vector3.left * s); o.Torch(s * 16f, 3f, 18f, Vector3.left * s);
            }
            // Mausoléu do meio, com um anjo sem cabeça.
            o.Box(0f, 17f, 3.4f, 0.7f, 3.4f, Stone2); o.Box(0f, 17f, 2f, 1.3f, 2f, Stone, 0.7f);
            Kit.Tube(o.Root, o.At(0f, 2.9f, 17f), 0.42f, 1.8f, Stone, default, 0.6f, 9, "Anjo");
            Kit.Box(o.Root, o.At(0f, 3.5f, 16.95f), new Vector3(1f, 0.4f, 0.5f), Stone, default, "Ombros");
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Kit.Box(o.Root, o.At(s * (0.42f + i * 0.27f), 3.55f + i * 0.2f, 17.3f), new Vector3(0.34f, 1.9f - i * 0.28f, 0.14f), Stone, new Vector3(0f, 0f, -s * (14f + i * 13f)), "Pena");
            o.Lamp(o.At(0f, 4.6f, 14f), ghost, 40f, 18f); o.Lamp(o.At(0f, 3.4f, 29f), new Color(0.6f, 0.65f, 1f), 26f, 15f);
            for (int i = 0; i < 9; i++) o.Box(o.Rnd(-13f, 13f), o.Rnd(7f, 30f), o.Rnd(0.3f, 0.6f), 0.22f, o.Rnd(0.3f, 0.6f), Stone2, 0f, o.Rnd(0f, 90f), false);
            return o.Finish("Cemitério", "pedra");
        }

        static Sala Adega(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Adega", z, 28f, 32f, 6.4f, r);
            Material brick = Mats.Var("castelo_parede", new Color(0.8f, 0.58f, 0.46f), 0.4f, 0.8f);
            Shell(o, brick, Mats.Var("castelo_chao", new Color(0.75f, 0.62f, 0.55f), 0.35f, 0.8f), true, brick);
            // Tonel deitado, com a boca virada para o corredor.
            void Cask(float x, float zz, int s, float size)
            {
                Kit.Tube(o.Root, o.At(x, size, zz), size, size * 2.1f, Wood, new Vector3(0f, 0f, 90f), 1f, 16, "Tonel");
                foreach (float k in new[] { -0.8f, 0f, 0.8f }) Kit.Tube(o.Root, o.At(x + k * size, size, zz), size * 1.03f, 0.14f, Iron, new Vector3(0f, 0f, 90f), 1f, 16);
                Kit.Tube(o.Root, o.At(x - s * size * 1.08f, size * 0.55f, zz), 0.07f, 0.3f, Gold, new Vector3(0f, 0f, 90f), 1f, 8);
                o.M.Box(o.At(x, size, zz), new Vector3(size * 2.1f, size * 2f, size * 1.7f), null, true);
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 5; i++) Cask(s * 11.8f, 5f + i * 5.6f, s, 1.75f);
                for (int i = 0; i < 3; i++)
                {
                    float cz = 8f + i * 8f;
                    o.Box(s * 5.4f, cz, 1.3f, 6.4f, 1.3f, brick);
                    o.Box(s * 5.4f, cz, 1.7f, 0.5f, 1.7f, Stone2); o.Box(s * 5.4f, cz, 1.7f, 0.4f, 1.7f, Stone2, 4.6f);
                    o.Torch(s * 5.4f, 2.7f, cz, Vector3.left * s * 2f);
                }
            }
            // Arcos ligando os pilares.
            for (int i = 0; i < 3; i++) { o.Box(0f, 8f + i * 8f, 9.6f, 0.7f, 1f, brick, 5.7f, 0f, false); foreach (int s in new[] { -1, 1 }) o.Box(s * 3.9f, 8f + i * 8f, 2.4f, 0.6f, 0.9f, brick, 4.9f, 0f, false, 0f, s * -32f); }
            Barrel(o, -1.2f, 12f, Wood, Iron); Barrel(o, 0f, 12.5f, Wood2, Iron); Barrel(o, 1.1f, 11.8f, Wood, Iron);
            o.Box(0.6f, 20f, 3.6f, 0.95f, 1.6f, Wood, 0f, 14f); Barrel(o, -2.6f, 20.6f, Wood, Iron);
            for (int i = 0; i < 5; i++) Kit.Tube(o.Root, o.At(-0.6f + i * 0.6f, 1.15f, 20f + (i % 2) * 0.25f), 0.07f, 0.4f, Mats.Var("cidade_metal", new Color(0.2f, 0.45f, 0.25f), 1f, 0.2f), default, 0.6f, 8, "Garrafa");
            Crate(o, -8.4f, 28f, 1.2f, Wood); Crate(o, 8.2f, 5f, 1.1f, Wood2);
            // Vinho derramado.
            Kit.Disc(o.Root, o.At(-7.2f, 0.02f, 16.4f), 1.7f, Mats.Flat(new Color(0.35f, 0.02f, 0.07f), 0f, 0.95f)); Kit.Disc(o.Root, o.At(-8f, 0.021f, 15.4f), 0.9f, Mats.Flat(new Color(0.35f, 0.02f, 0.07f), 0f, 0.95f));
            o.Lamp(o.At(0f, 4.2f, 16f), new Color(1f, 0.55f, 0.25f), 34f, 17f); o.Lamp(o.At(0f, 4f, 29f), new Color(1f, 0.5f, 0.3f), 24f, 12f);
            return o.Finish("Adega", "pedra");
        }

        static Sala Trono(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Trono do Rei", z, 44f, 46f, 9f, r);
            Shell(o, Stone, Floor, false);
            Back(o, Stone);
            Battlement(o, Stone);
            o.Box(0f, 22f, 6f, 0.04f, 38f, Red, 0f, 0f, false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + 30f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 14.5f;
                bool broken = i % 2 == 0;
                o.Col(d.x, 23f + d.z, 1.1f, broken ? 4f : 8f, Stone, 12);
                o.Torch(d.x, 2.8f, 23f + d.z, -d.normalized * 3.2f);
                if (broken) o.Box(d.x * 1.2f, 23f + d.z * 1.2f, 1.8f, 1.5f, 3f, Stone2, 0f, a + 30f);
            }
            // Trono partido, grande demais para qualquer um.
            o.Box(0f, 41.5f, 14f, 0.6f, 7f, Stone2); o.Box(0f, 42.5f, 9f, 0.6f, 4.6f, Stone2, 0.6f);
            o.Box(0f, 43.6f, 4.4f, 6.5f, 1f, Gold, 1.2f); o.Box(0f, 42.4f, 3.6f, 1.5f, 2.2f, Red, 1.2f);
            foreach (int s in new[] { -1, 1 }) { o.Box(s * 2.2f, 42.4f, 0.7f, 2.4f, 2.4f, Gold, 1.2f); Kit.Ball(o.Root, o.At(s * 2f, 8f, 43.6f), 0.9f, Mats.Glow(Violet, 2.5f)); Banner(o, s * 22f, 5.6f, 14f, Vector3.left * s, Red); Banner(o, s * 22f, 5.6f, 23f, Vector3.left * s, Gold); Banner(o, s * 22f, 5.6f, 32f, Vector3.left * s, Red); o.Torch(s * 22f, 3.4f, 18.5f, Vector3.left * s); o.Torch(s * 22f, 3.4f, 28f, Vector3.left * s); }
            Rachadura(o.Root, o.At(0f, 15f, 47f), 8f, Violet, Quaternion.identity);
            o.Lamp(o.At(0f, 8f, 40f), Violet, 70f, 24f);
            return o.Finish("Trono do Rei", "pedra");
        }

        // ---------- cidade ----------

        static void Car(Obra o, float x, float z, float yaw, Color c)
        {
            Material paint = Mats.Var("robo_chapa", c, 0.6f, 0.6f), dark = Mats.Flat(new Color(0.05f, 0.05f, 0.08f), 0.2f, 0.8f);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            o.Box(x, z, 1.9f, 0.75f, 4.3f, paint, 0.35f, yaw);
            Vector3 cab = q * new Vector3(0f, 0f, -0.25f);
            o.Box(x + cab.x, z + cab.z, 1.7f, 0.65f, 2.1f, dark, 1.1f, yaw);
            foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 })
            {
                Kit.Tube(o.Root, o.At(x, 0.36f, z) + q * new Vector3(s * 0.92f, 0f, k * 1.35f), 0.36f, 0.24f, dark, new Vector3(0f, yaw, 90f));
                if (k > 0) Kit.Box(o.Root, o.At(x, 0.78f, z) + q * new Vector3(s * 0.62f, 0f, 2.16f), new Vector3(0.42f, 0.14f, 0.05f), Mats.Glow(new Color(0.8f, 0.95f, 1f), 2.5f), new Vector3(0f, yaw, 0f));
                else Kit.Box(o.Root, o.At(x, 0.78f, z) + q * new Vector3(s * 0.62f, 0f, -2.16f), new Vector3(0.5f, 0.1f, 0.05f), Mats.Glow(new Color(1f, 0.1f, 0.2f), 3f), new Vector3(0f, yaw, 0f));
            }
        }

        static void Facade(Obra o, int s, float z, float length, Color c)
        {
            float x = s * (o.W * 0.5f);
            for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) if (o.R.Next(4) > 0) Kit.Box(o.Root, o.At(x - s * 0.03f, 3.4f + i * 1.9f, z - length * 0.32f + k * length * 0.32f), new Vector3(0.08f, 1f, length * 0.2f), o.R.Next(3) == 0 ? Mats.Glow(c, 0.9f) : Mats.Flat(new Color(0.06f, 0.07f, 0.14f), 0.4f, 0.85f), default, "Janela");
            o.Box(x - s * 0.5f, z, 1f, 0.18f, length * 0.8f, Metal, 2.7f);
            Kit.Box(o.Root, o.At(x - s * 0.98f, 2.5f, z), new Vector3(0.07f, 0.16f, length * 0.78f), Mats.Glow(c, 3.2f), default, "Neon");
            o.Lamp(o.At(x - s * 1.8f, 2.6f, z), c, 30f, 13f);
        }

        static void Billboard(Obra o, float x, float y, float z, Vector3 size, float yaw)
        {
            Kit.Box(o.Root, o.At(x, y, z), size, Sign, new Vector3(0f, yaw, 0f), "Letreiro");
            Kit.Box(o.Root, o.At(x, y, z), size + new Vector3(0.25f, 0.25f, -0.03f), Mats.Var("cidade_metal", new Color(0.3f, 0.3f, 0.4f), 1f), new Vector3(0f, yaw, 0f), "Letreiro");
        }

        static Sala Rua(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Rua", z, 30f, 34f, 9f, r);
            Shell(o, Wall, Road, false);
            for (int i = 0; i < 6; i++) o.Box(0f, 3.5f + i * 5.4f, 0.28f, 0.02f, 2.6f, Mats.Glow(new Color(0.9f, 0.85f, 0.6f), 0.6f), 0f, 0f, false);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 12.8f, 17f, 4.4f, 0.22f, 34f, Wall2);
                Facade(o, s, 7f, 9f, s > 0 ? Pink : Blue); Facade(o, s, 17f, 8f, s > 0 ? Blue : Violet); Facade(o, s, 27f, 9f, s > 0 ? Violet : Pink);
                o.Box(s * 10.8f, 12f, 0.2f, 5f, 0.2f, Metal); o.Box(s * 9.8f, 12f, 2.2f, 0.16f, 0.3f, Metal, 5f); o.Neon(s * 9f, 4.94f, 12f, new Vector3(0.8f, 0.08f, 0.24f), new Color(0.75f, 0.9f, 1f), 5f); o.Lamp(o.At(s * 9f, 4.5f, 12f), new Color(0.7f, 0.85f, 1f), 40f, 14f);
            }
            Car(o, -5f, 9f, 24f, new Color(0.9f, 0.3f, 0.4f)); Car(o, 5.5f, 16f, -70f, new Color(0.35f, 0.75f, 1f)); Car(o, -4f, 25f, 100f, new Color(1f, 0.8f, 0.35f));
            for (int i = 0; i < 3; i++) o.Box(2.5f + i * 2.3f, 25f + i * 0.4f, 2.1f, 1.1f, 0.6f, Wall, 0f, i * 9f);
            o.Box(-8.8f, 17.5f, 2f, 1.4f, 1.4f, Rust, 0.1f, 12f); Barrel(o, 8.6f, 8f, Rust, Metal);
            return o.Finish("Rua", "pedra");
        }

        static Sala Mercado(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Mercado", z, 28f, 32f, 9f, r);
            Shell(o, Wall2, Road, false);
            Color[] c = { Pink, Blue, Violet, new Color(0.2f, 1f, 0.7f) };
            for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 })
            {
                float cz = 7f + i * 9f; Color tone = c[(i * 2 + (s + 1) / 2) % 4];
                o.Box(s * 8f, cz, 1.2f, 1.05f, 4.6f, Metal);
                Kit.Box(o.Root, o.At(s * 7.36f, 0.75f, cz), new Vector3(0.06f, 0.12f, 4.4f), Mats.Glow(tone, 3f));
                foreach (int k in new[] { -1, 1 }) o.Box(s * 7.4f, cz + k * 2.2f, 0.12f, 3f, 0.12f, Metal);
                o.Box(s * 9f, cz, 4.4f, 0.12f, 5.2f, Mats.Var("castelo_tecido", tone, 0.7f), 3f, 0f, false, 0f, s * 9f);
                o.Lamp(o.At(s * 8.4f, 2.5f, cz), tone, 28f, 11f);
                for (int k = 0; k < 4; k++) Kit.Box(o.Root, o.At(s * 8f + o.Rnd(-0.3f, 0.3f), 1.2f, cz - 1.7f + k * 1.1f), Vector3.one * o.Rnd(0.2f, 0.4f), k % 2 == 0 ? Plate : Mats.Glow(tone, 1.2f), new Vector3(0f, o.Rnd(0f, 90f), 0f));
                o.Box(s * 12.6f, cz, 2.4f, 2f, 3f, Rust, 0f, o.Rnd(-5f, 5f));
            }
            for (int i = 0; i < 5; i++) { Kit.Tube(o.Root, o.At(0f, 5.4f, 4f + i * 6f), 0.02f, 28f, Metal, new Vector3(0f, 0f, 90f), 1f, 5); for (int k = -3; k <= 3; k++) Kit.Ball(o.Root, o.At(k * 3f, 5.2f - (3 - Mathf.Abs(k)) * 0.14f, 4f + i * 6f), 0.26f, Mats.Glow(c[(i + k + 8) % 4], 3.5f)); }
            Billboard(o, -13.9f, 6.4f, 12f, new Vector3(0.15f, 3f, 5f), 0f); Billboard(o, 13.9f, 6.4f, 21f, new Vector3(0.15f, 3f, 5f), 0f);
            Crate(o, 0f, 11f, 1.3f, Metal); Crate(o, 1.4f, 11.6f, 1f, Rust); o.Box(0f, 21f, 2.8f, 1.1f, 1.2f, Plate, 0f, 24f);
            return o.Finish("Mercado", "pedra");
        }

        static Sala Fabrica(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Fábrica", z, 30f, 34f, 9f, r);
            Shell(o, Wall2, Mats.Var("cidade_metal", new Color(0.55f, 0.56f, 0.7f), 0.4f, 0.7f), true, Metal);
            Material belt = Mats.Flat(new Color(0.07f, 0.07f, 0.09f), 0f, 0.4f);
            foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 6f, 17f, 2.2f, 0.9f, 18f, Metal); o.Box(s * 6f, 17f, 1.7f, 0.05f, 18f, belt, 0.9f, 0f, false);
                for (int i = 0; i < 5; i++) if ((i + s) % 3 != 0) o.Box(s * 6f, 10f + i * 3.5f, 1f, 0.9f, 1f, i % 2 == 0 ? Plate : Rust, 0.95f, o.Rnd(-20f, 20f));
                foreach (float pz in new[] { 9f, 25f }) { o.Box(s * 6f, pz, 3.2f, 0.7f, 2f, Plate, 3.4f); foreach (int k in new[] { -1, 1 }) o.Box(s * 6f + k * 1.45f, pz, 0.3f, 3.4f, 0.5f, Rust); o.Neon(s * 6f, 3.4f, pz, new Vector3(2.6f, 0.1f, 1.6f), new Color(1f, 0.5f, 0.15f), 3f); o.Lamp(o.At(s * 6f, 2.8f, pz), new Color(1f, 0.5f, 0.2f), 30f, 10f); }
                o.Box(s * 12.8f, 17f, 3.4f, 2f, 12f, Metal); o.Ramp(s * 12.8f, 7.6f, 3f, 6.8f, 2f, Rust, 0f);
                for (int i = 0; i < 3; i++) Kit.Tube(o.Root, o.At(s * 14.4f, 5f + i * 1.1f, 17f), 0.24f, 33f, i == 1 ? Rust : Metal, new Vector3(90f, 0f, 0f), 1f, 10, "Cano");
                o.Neon(s * 14.9f, 4f, 17f, new Vector3(0.08f, 0.18f, 28f), s > 0 ? Pink : Blue, 3f); o.Lamp(o.At(s * 12.5f, 4.4f, 9f), s > 0 ? Pink : Blue, 34f, 14f); o.Lamp(o.At(s * 12.5f, 4.4f, 26f), s > 0 ? Pink : Blue, 34f, 14f);
            }
            for (int i = 0; i < 4; i++) { o.Neon(0f, 8.2f, 5f + i * 8f, new Vector3(4f, 0.12f, 0.5f), new Color(0.75f, 0.9f, 1f), 4f); o.Lamp(o.At(0f, 7f, 5f + i * 8f), new Color(0.65f, 0.8f, 1f), 44f, 15f); }
            Crate(o, 0f, 13f, 1.5f, Rust); Crate(o, -0.4f, 22.5f, 1.4f, Metal); Crate(o, 0.9f, 22f, 1f, Plate); Barrel(o, 1.4f, 13.8f, Rust, Metal);
            return o.Finish("Fábrica", "metal");
        }

        static Sala Telhado(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Telhado", z, 30f, 34f, 1.5f, r);
            Shell(o, Wall, Wall2, false);
            foreach (int s in new[] { -1, 1 })
            {
                var wall = new GameObject("Limite") { layer = Camadas.Mundo }.AddComponent<BoxCollider>();
                wall.transform.SetParent(o.Root, false); wall.center = o.At(s * 15.6f, 6f, 17f); wall.size = new Vector3(1f, 14f, 35f);
                o.Neon(s * 15f, 1.55f, 17f, new Vector3(0.12f, 0.1f, 33f), s > 0 ? Blue : Pink, 3.5f);
                foreach (float az in new[] { 8f, 20f }) { o.Box(s * 8f, az, 3.4f, 1.5f, 2.6f, Metal); Kit.Tube(o.Root, o.At(s * 8f, 1.54f, az), 0.95f, 0.12f, Mats.Flat(new Color(0.05f, 0.05f, 0.07f)), default, 1f, 16); Kit.Box(o.Root, o.At(s * 8f, 1.62f, az), new Vector3(1.7f, 0.04f, 0.2f), Rust, new Vector3(0f, 35f, 0f)); o.Lamp(o.At(s * 10.5f, 2f, az), s > 0 ? Blue : Pink, 30f, 13f); }
                o.Box(s * 11.5f, 28f, 5f, 2f, 7f, Wall2); o.Ramp(s * 11.5f, 21.4f, 3.4f, 6.4f, 2f, Metal, 0f);
            }
            o.Box(0f, 17f, 4.6f, 3.2f, 4.6f, Wall); o.Neon(0f, 2.3f, 14.65f, new Vector3(1.6f, 0.14f, 0.06f), Pink, 4f, 0f, 24f); o.Neon(0f, 2.3f, 19.35f, new Vector3(1.6f, 0.14f, 0.06f), Blue, 4f, 180f, 24f);
            Kit.Tube(o.Root, o.At(0f, 6.4f, 17f), 0.1f, 6.4f, Metal, default, 0.4f); Kit.Ball(o.Root, o.At(0f, 9.7f, 17f), 0.35f, Mats.Glow(new Color(1f, 0.15f, 0.2f), 5f));
            Billboard(o, -20f, 6f, 17f, new Vector3(0.3f, 7f, 14f), 0f); Billboard(o, 20f, 7f, 24f, new Vector3(0.3f, 7f, 12f), 0f);
            Crate(o, 3.6f, 9f, 1.2f, Metal); Crate(o, -4.4f, 25.5f, 1.4f, Rust); o.Box(4.6f, 26f, 2.6f, 1.1f, 0.7f, Wall, 0f, -18f);
            return o.Finish("Telhado", "metal");
        }

        static Sala Estacao(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Estação", z, 30f, 34f, 7f, r);
            Shell(o, Wall, Mats.Var("cidade_concreto", new Color(0.62f, 0.64f, 0.8f), 0.4f), true, Wall2);
            // Trem descarrilado no meio, com vão para passar.
            foreach (float tz in new[] { 10.5f, 24f })
            {
                float yaw = tz < 15f ? 7f : -9f; Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                o.Box(0f, tz, 3f, 3f, 9.5f, Metal, 0.35f, yaw);
                foreach (int s in new[] { -1, 1 }) { Kit.Box(o.Root, o.At(0f, 2.3f, tz) + q * new Vector3(s * 1.52f, 0f, 0f), new Vector3(0.05f, 0.9f, 8f), Mats.Glow(new Color(0.55f, 0.8f, 1f), 1.1f), new Vector3(0f, yaw, 0f)); Kit.Box(o.Root, o.At(0f, 1.1f, tz) + q * new Vector3(s * 1.53f, 0f, 0f), new Vector3(0.05f, 0.22f, 9.3f), Mats.Glow(s > 0 ? Pink : Blue, 3f), new Vector3(0f, yaw, 0f)); }
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) { o.Box(s * 8.5f, 5f + i * 8f, 1f, 7f, 1f, Wall2); Kit.Box(o.Root, o.At(s * 7.97f, 2.4f, 5f + i * 8f), new Vector3(0.05f, 1.8f, 0.6f), Mats.Glow(i % 2 == 0 ? Pink : Blue, 2.4f)); }
                for (int i = 0; i < 3; i++) { o.Box(s * 12.8f, 9f + i * 8f, 0.7f, 0.5f, 3f, Metal); o.Neon(s * 11f, 6.4f, 9f + i * 8f, new Vector3(0.3f, 0.12f, 5f), new Color(0.75f, 0.88f, 1f), 4f); o.Lamp(o.At(s * 10.5f, 5.4f, 9f + i * 8f), new Color(0.62f, 0.76f, 1f), 38f, 14f); }
                Billboard(o, s * 14.9f, 3.6f, 17f, new Vector3(0.12f, 2.4f, 5f), 0f);
                o.Neon(s * 14.95f, 1.2f, 17f, new Vector3(0.06f, 0.14f, 32f), s > 0 ? Pink : Blue, 2.5f);
            }
            Barrel(o, 5.2f, 4.5f, Rust, Metal); Crate(o, -5.4f, 17f, 1.2f, Rust); Crate(o, 5.4f, 17f, 1.2f, Metal); o.Box(5.4f, 28f, 2f, 1.1f, 0.9f, Plate, 0f, 30f);
            return o.Finish("Estação", "metal");
        }

        static Sala Garagem(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Garagem", z, 30f, 34f, 6f, r);
            Shell(o, Wall2, Road, true, Wall2);
            for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 })
            {
                o.Box(s * 5.5f, 7f + i * 10f, 1.1f, 6f, 1.1f, Wall); o.Box(s * 5.5f, 7f + i * 10f, 1.16f, 0.5f, 1.16f, Plate, 1f, 0f, false);
                o.Neon(s * 5.5f, 5.85f, 12f + i * 8f, new Vector3(0.3f, 0.1f, 4f), (i + s) % 2 == 0 ? Pink : Blue, 4f); o.Lamp(o.At(s * 5.5f, 5f, 12f + i * 8f), (i + s) % 2 == 0 ? Pink : Blue, 42f, 15f);
                for (int k = 0; k < 2; k++) o.Box(s * 12f, 5f + i * 10f + k * 4f, 5f, 0.02f, 0.14f, Mats.Glow(Color.white, 0.5f), 0f, 0f, false);
            }
            Car(o, -11.6f, 7f, 90f, new Color(0.5f, 0.9f, 0.8f)); Car(o, 11.6f, 17f, -90f, new Color(1f, 0.45f, 0.7f)); Car(o, -11.6f, 27f, 84f, new Color(0.65f, 0.55f, 1f)); Car(o, 1.6f, 21f, 35f, new Color(1f, 0.7f, 0.3f));
            o.Box(11.5f, 7f, 6f, 1.6f, 5f, Wall); o.Ramp(11.5f, 12.4f, 4f, 5.8f, 1.6f, Metal, 180f);
            for (int i = 0; i < 4; i++) o.Box(-2.5f + i * 0.2f, 12f + i * 1.7f, 0.6f, 1f, 1.5f, i % 2 == 0 ? Plate : Wall, 0f, 8f * i);
            Barrel(o, 2.4f, 9f, Rust, Metal); Barrel(o, -8f, 17.5f, Rust, Metal); Crate(o, 7.8f, 27.5f, 1.3f, Metal);
            o.Neon(0f, 3.6f, 33.2f, new Vector3(8f, 0.3f, 0.06f), Violet, 3f, 0f, 30f);
            return o.Finish("Garagem", "pedra");
        }

        static Sala Boate(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Boate", z, 30f, 34f, 8f, r);
            Shell(o, Wall2, Mats.Var("cidade_metal", new Color(0.3f, 0.28f, 0.42f), 0.35f, 0.4f), true, Wall2);
            // Pista de dança acesa.
            Color[] tones = { Pink, Blue, Violet };
            for (int i = 0; i < 6; i++) for (int k = 0; k < 6; k++) o.Box(-5f + i * 2f, 12f + k * 2f, 1.92f, 0.03f, 1.92f, Mats.Glow(tones[(i * 2 + k) % 3], (i + k) % 2 == 0 ? 1.1f : 0.25f), 0f, 0f, false);
            Kit.Ball(o.Root, o.At(0f, 6.2f, 17f), 1.5f, Mats.Flat(new Color(0.9f, 0.9f, 1f), 1f, 0.95f)); Kit.Tube(o.Root, o.At(0f, 7.4f, 17f), 0.03f, 1.4f, Metal);
            for (int i = 0; i < 8; i++) { Vector3 d = Quaternion.Euler(24f, i * 45f, 0f) * Vector3.forward; Kit.Tube(o.Root, o.At(0f, 6.2f, 17f) + d * 3.4f, 0.045f, 5.6f, Mats.Add(new Color(tones[i % 3].r, tones[i % 3].g, tones[i % 3].b, 0.14f)), new Vector3(24f + 90f, i * 45f, 0f), 1f, 6, "Facho"); }
            foreach (int s in new[] { -1, 1 })
            {
                // Caixas de som de dois andares.
                foreach (float zz in new[] { 7.2f, 27.5f })
                {
                    o.Box(s * 8.6f, zz, 2f, 3.6f, 1.6f, Mats.Flat(new Color(0.06f, 0.06f, 0.08f), 0.2f, 0.5f), 0f, s * (zz < 17f ? -28f : 28f));
                    for (int k = 0; k < 2; k++) Kit.Ball(o.Root, o.At(s * 8.2f, 1f + k * 1.7f, zz + (zz < 17f ? 0.45f : -0.45f)), new Vector3(1.2f, 1.2f, 0.8f), Mats.Glow(s > 0 ? Pink : Blue, 0.7f));
                }
                o.Lamp(o.At(s * 5f, 5f, 12f), s > 0 ? Pink : Blue, 46f, 16f); o.Lamp(o.At(s * 5f, 5f, 23f), s > 0 ? Violet : Pink, 46f, 16f);
                o.Neon(s * 14.95f, 5.2f, 17f, new Vector3(0.08f, 0.2f, 30f), s > 0 ? Pink : Blue, 3.5f);
            }
            // Balcão do bar de um lado, sofás do outro.
            o.Box(-11f, 17f, 1.3f, 1.15f, 11f, Metal); Kit.Box(o.Root, o.At(-10.3f, 0.8f, 17f), new Vector3(0.06f, 0.14f, 10.8f), Mats.Glow(Pink, 3f));
            o.Box(-14.5f, 17f, 0.8f, 3.6f, 10f, Wall2);
            for (int i = 0; i < 12; i++) Kit.Tube(o.Root, o.At(-14f, 1.5f + i % 3 * 0.8f, 12.8f + i * 0.75f), 0.09f, 0.45f, Mats.Glow(tones[i % 3], 1.6f), default, 0.6f, 7, "Garrafa");
            for (int i = 0; i < 5; i++) Kit.Tube(o.Root, o.At(-9.2f, 0.4f, 13f + i * 2f), 0.28f, 0.8f, Rust, default, 1f, 10, "Banco");
            for (int i = 0; i < 3; i++) { o.Box(12.6f, 10.5f + i * 6.5f, 1.4f, 0.55f, 4f, Mats.Var("castelo_tecido", new Color(0.6f, 0.15f, 0.55f), 0.7f)); o.Box(13.5f, 10.5f + i * 6.5f, 0.5f, 1.4f, 4f, Mats.Var("castelo_tecido", new Color(0.6f, 0.15f, 0.55f), 0.7f)); o.Box(10.3f, 10.5f + i * 6.5f, 1.3f, 0.7f, 1.3f, Metal); }
            // DJ no fundo, com passagem dos dois lados.
            o.Box(0f, 28.6f, 5f, 1.15f, 1.6f, Mats.Flat(new Color(0.08f, 0.07f, 0.12f), 0.3f, 0.7f)); Kit.Box(o.Root, o.At(0f, 0.65f, 27.76f), new Vector3(4.6f, 0.5f, 0.05f), Mats.Glow(Violet, 3f));
            foreach (int s in new[] { -1, 1 }) Kit.Tube(o.Root, o.At(s * 1.3f, 1.19f, 28.6f), 0.5f, 0.07f, Mats.Flat(new Color(0.03f, 0.03f, 0.04f), 0.2f, 0.9f), default, 1f, 18, "Prato");
            Billboard(o, 0f, 6.4f, 33.2f, new Vector3(8f, 2.2f, 0.12f), 0f);
            return o.Finish("Boate", "metal");
        }

        static Sala Laboratorio(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Laboratório", z, 28f, 32f, 7f, r);
            Material clean = Mats.Var("cidade_concreto", new Color(1.05f, 1.1f, 1.2f), 0.3f, 0.3f);
            Shell(o, clean, Mats.Var("cidade_metal", new Color(0.75f, 0.8f, 0.95f), 0.4f, 0.4f), true, Wall2);
            Color slime = new Color(0.25f, 1f, 0.5f), ice = new Color(0.3f, 0.85f, 1f);
            // Tanque de vidro com um bicho boiando dentro.
            void Tank(float x, float zz, Color c)
            {
                o.Col(x, zz, 1.15f, 0.6f, Metal, 14);
                Kit.Tube(o.Root, o.At(x, 2.2f, zz), 1f, 3.2f, Mats.Add(new Color(c.r, c.g, c.b, 0.22f)), default, 1f, 16, "Vidro");
                Kit.Tube(o.Root, o.At(x, 4.05f, zz), 1.15f, 0.55f, Metal, default, 1f, 14);
                Kit.Ball(o.Root, o.At(x, 2.2f, zz), new Vector3(0.7f, 1.3f, 0.6f), Mats.Glow(c * 0.6f, 0.7f)); Kit.Ball(o.Root, o.At(x, 3.05f, zz), 0.55f, Mats.Glow(c * 0.7f, 0.8f));
                Kit.Ring(o.Root, o.At(x, 0.64f, zz), 1.1f, Mats.Glow(c, 3f), 0.12f);
                o.M.Box(o.At(x, 2.2f, zz), new Vector3(1.8f, 4.4f, 1.8f), null, true);
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) { Tank(s * 9.6f, 6f + i * 6.6f, (i + s) % 2 == 0 ? slime : ice); o.Lamp(o.At(s * 8f, 2.4f, 6f + i * 6.6f), (i + s) % 2 == 0 ? slime : ice, 22f, 10f); }
                // Bancadas com monitores.
                foreach (float zz in new[] { 10.5f, 21.5f })
                {
                    o.Box(s * 4.7f, zz, 1.3f, 1f, 4.2f, Metal);
                    for (int k = 0; k < 2; k++) Kit.Box(o.Root, o.At(s * 4.7f, 1.5f, zz - 1.1f + k * 2.2f), new Vector3(0.08f, 0.7f, 1.1f), k == 0 ? Sign : Mats.Glow(ice, 1.4f), new Vector3(0f, s * 14f, 0f), "Tela");
                }
                for (int i = 0; i < 3; i++) Kit.Tube(o.Root, o.At(s * 13.4f, 5.2f + i * 0.5f, 16f), 0.16f, 31f, i == 1 ? Plate : Metal, new Vector3(90f, 0f, 0f), 1f, 8, "Cano");
                o.Neon(s * 13.95f, 3.2f, 16f, new Vector3(0.08f, 0.12f, 30f), s > 0 ? slime : ice, 2.5f);
            }
            // Reator no meio.
            o.Col(0f, 16f, 1.7f, 0.5f, Metal, 16); o.Box(0f, 16f, 1.6f, 3f, 1.6f, Metal, 0.4f, 45f); Kit.Ball(o.Root, o.At(0f, 4.4f, 16f), 1.5f, Mats.Glow(slime, 3f));
            for (int i = 0; i < 3; i++) Kit.Ring(o.Root, o.At(0f, 4.4f, 16f), 1.25f + i * 0.2f, Plate, 0.07f, new Vector3(i * 60f, i * 40f, 0f));
            o.Lamp(o.At(0f, 5f, 13.6f), slime, 50f, 17f);
            for (int i = 0; i < 3; i++) { o.Neon(0f, 6.4f, 5f + i * 11f, new Vector3(3f, 0.1f, 0.5f), new Color(0.85f, 0.95f, 1f), 4f); o.Lamp(o.At(0f, 5.6f, 5f + i * 11f), new Color(0.8f, 0.92f, 1f), 36f, 14f); }
            Crate(o, 1.4f, 26f, 1.2f, Plate); Crate(o, -1.2f, 6.8f, 1f, Metal);
            Kit.Disc(o.Root, o.At(-3f, 0.02f, 26.5f), 1.5f, Mats.Glow(slime, 0.8f)); Kit.Disc(o.Root, o.At(6.9f, 0.02f, 15.6f), 1.1f, Mats.Glow(slime, 0.8f));
            return o.Finish("Laboratório", "metal");
        }

        static Sala FerroVelho(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Ferro-velho", z, 32f, 34f, 7f, r);
            Shell(o, Rust, Road, false);
            Color[] paint = { new Color(0.9f, 0.35f, 0.3f), new Color(0.35f, 0.65f, 0.9f), new Color(0.95f, 0.75f, 0.3f), new Color(0.5f, 0.8f, 0.55f) };
            // Pilha de carros prensados.
            void Pile(float x, float zz, int high, float yaw)
            {
                for (int i = 0; i < high; i++)
                {
                    float turn = yaw + o.Rnd(-8f, 8f);
                    o.Box(x + o.Rnd(-0.15f, 0.15f), zz + o.Rnd(-0.15f, 0.15f), 2.2f, 1.05f, 4f, Mats.Var("robo_chapa", paint[o.R.Next(4)], 0.6f, 0.95f), i * 1.1f, turn);
                    o.Box(x, zz, 2.24f, 0.26f, 2.3f, Mats.Flat(new Color(0.03f, 0.04f, 0.06f), 0.2f, 0.9f), i * 1.1f + 0.62f, turn, false);
                    foreach (float k in new[] { -1.35f, 1.35f }) { Vector3 w = Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0f, k); o.Box(x + w.x, zz + w.z, 2.28f, 0.5f, 0.6f, Mats.Flat(new Color(0.04f, 0.04f, 0.05f)), i * 1.1f, turn, false); }
                    o.Box(x, zz, 1.7f, 0.12f, 3.4f, Rust, i * 1.1f + 1.02f, turn, false);
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                Pile(s * 12.6f, 7f, 4, 0f); Pile(s * 10f, 7.4f, 2, 6f * s); Pile(s * 12.8f, 17f, 3, 90f); Pile(s * 12.4f, 27f, 5, 0f); Pile(s * 9.6f, 26.4f, 2, -8f * s);
                Pile(s * 5.6f, 13f, s > 0 ? 2 : 1, 74f); Pile(s * 5.2f, 22f, s > 0 ? 1 : 2, -68f);
                for (int i = 0; i < 4; i++) Kit.Tube(o.Root, o.At(s * 8.6f + o.Rnd(-0.1f, 0.1f), 0.14f + i * 0.27f, 17.6f), 0.55f, 0.25f, Mats.Flat(new Color(0.05f, 0.05f, 0.06f)), default, 1f, 14, "Pneu");
                o.M.Box(o.At(s * 8.6f, 0.6f, 17.6f), new Vector3(1f, 1.2f, 1f), null, true);
                // Poste de obra.
                o.Box(s * 15.2f, 12f, 0.3f, 6.6f, 0.3f, Metal); o.Neon(s * 14.6f, 6.5f, 12f, new Vector3(1f, 0.16f, 0.6f), new Color(1f, 0.75f, 0.4f), 5f); o.Lamp(o.At(s * 13.2f, 5.6f, 12f), new Color(1f, 0.66f, 0.32f), 55f, 18f);
                o.Neon(s * 15.95f, 5f, 24f, new Vector3(0.08f, 0.3f, 7f), s > 0 ? Pink : Blue, 3f); o.Lamp(o.At(s * 13.8f, 4.4f, 22.5f), s > 0 ? Pink : Blue, 34f, 15f);
            }
            // Ímã gigante segurando mais um carro.
            Kit.Tube(o.Root, o.At(0f, 9.2f, 17f), 0.05f, 6f, Metal); Kit.Tube(o.Root, o.At(0f, 6.1f, 17f), 1.7f, 0.5f, Plate, default, 1f, 18, "Ímã"); Kit.Ring(o.Root, o.At(0f, 5.83f, 17f), 1.6f, Mats.Glow(Blue, 3f), 0.14f);
            Kit.Box(o.Root, o.At(0f, 5.2f, 17f), new Vector3(2f, 0.9f, 4.1f), Mats.Var("robo_chapa", paint[0], 0.6f, 0.9f), new Vector3(7f, 32f, 5f), "Carro");
            Kit.Box(o.Root, o.At(0f, 0.02f, 17f), new Vector3(4f, 0.02f, 4f), Mats.Glow(new Color(1f, 0.75f, 0.2f), 0.5f), new Vector3(0f, 45f, 0f));
            Car(o, -1f, 28.4f, 82f, new Color(0.6f, 0.55f, 0.6f)); Barrel(o, 2.6f, 9f, Rust, Metal); Barrel(o, 3.5f, 8.4f, Rust, Metal); Crate(o, -3f, 8.6f, 1.2f, Rust);
            for (int i = 0; i < 12; i++) o.Box(o.Rnd(-8f, 8f), o.Rnd(6f, 31f), o.Rnd(0.2f, 0.6f), 0.1f, o.Rnd(0.2f, 0.6f), i % 2 == 0 ? Rust : Metal, 0f, o.Rnd(0f, 90f), false);
            return o.Finish("Ferro-velho", "metal");
        }

        static Sala Patamar(Transform p, float z, System.Random r)
        {
            Obra o = Start(p, "Canteiro do Guindaste", z, 50f, 52f, 9f, r);
            Shell(o, Wall, Mats.Var("cidade_metal", new Color(0.6f, 0.6f, 0.78f), 0.25f, 0.7f), false);
            Back(o, Wall);
            for (int i = 0; i < 3; i++) Kit.Ring(o.Root, o.At(0f, 0.03f, 26f), 7f + i * 6f, Mats.Glow(i % 2 == 0 ? Pink : Blue, 1.6f), 0.025f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 17f;
                o.Box(d.x, 26f + d.z, 2.2f, 3.6f, 2.2f, i % 2 == 0 ? Rust : Metal, 0f, a);
                Kit.Box(o.Root, o.At(d.x, 3.3f, 26f + d.z), new Vector3(2.3f, 0.12f, 2.3f), Mats.Glow(i % 2 == 0 ? Pink : Blue, 3f), new Vector3(0f, a, 0f));
                o.Lamp(o.At(d.x, 4.6f, 26f + d.z), i % 2 == 0 ? Pink : Blue, 55f, 17f);
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 3; i++) { o.Box(s * 22.5f, 10f + i * 13f, 3f, 2.8f, 7f, i == 1 ? Plate : Rust); if (i != 1) o.Box(s * 22.7f, 10f + i * 13f, 2.8f, 2.8f, 6.6f, Metal, 2.8f); }
                o.Neon(s * 24.95f, 7.5f, 26f, new Vector3(0.1f, 0.25f, 46f), s > 0 ? Pink : Blue, 3.5f);
                Billboard(o, s * 24.9f, 7f, 17f, new Vector3(0.14f, 3f, 8f), 0f); Billboard(o, s * 24.9f, 7f, 36f, new Vector3(0.14f, 3f, 8f), 0f);
            }
            Billboard(o, 0f, 6.4f, 51.3f, new Vector3(16f, 4.4f, 0.14f), 0f);
            Rachadura(o.Root, o.At(0f, 18f, 58f), 10f, Violet, Quaternion.identity);
            return o.Finish("Canteiro do Guindaste", "metal");
        }

        /// <summary>Silhuetas fora do mapa: torres do castelo ou prédios acesos.</summary>
        public static void Horizonte(Transform parent, int world, float end, System.Random r)
        {
            Obra o = Start(parent, "Horizonte", 0f, 0f, 0f, 0f, r);
            var sky = new Malha();
            for (float z = -20f; z < end + 40f; z += world == 2 ? 13f : 26f)
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * o.Rnd(world == 1 ? 62f : world == 3 ? 74f : 62f, 102f);
                    if (world == 3)
                    {
                        // Mesas de pedra em degraus, e um ou outro moinho parado.
                        float h = o.Rnd(12f, 30f), w = o.Rnd(12f, 24f);
                        for (int i = 0; i < 3; i++) sky.Column(new Vector3(x + o.Rnd(-1f, 1f), -4f + h * 0.33f * i, z + o.Rnd(-1f, 1f)), w * (0.62f - i * 0.1f), h * 0.36f, i == 1 ? Rocha2 : Rocha, 9, false);
                        if (o.R.Next(3) == 0) Moinho(o, new Vector3(s * 62f, 0f, z + 8f), 13f);
                    }
                    else if (world == 1)
                    {
                        float h = o.Rnd(13f, 30f), w = o.Rnd(5f, 9f);
                        sky.Column(new Vector3(x, -4f, z), w * 0.5f, h, Stone2, 10, false);
                        Kit.Tube(o.Root, new Vector3(x, h - 4f + w * 0.6f, z), w * 0.72f, w * 1.2f, Red, default, 0.02f, 10, "Telhado");
                        for (int i = 0; i < 3; i++) Kit.Box(o.Root, new Vector3(x - s * w * 0.5f, h * (0.35f + i * 0.16f), z), new Vector3(0.2f, 1.2f, 0.7f), Mats.Glow(new Color(1f, 0.6f, 0.2f), 3f), default, "Janela");
                    }
                    else
                    {
                        float h = o.Rnd(16f, 52f), w = o.Rnd(8f, 14f);
                        sky.Box(new Vector3(x, h * 0.5f - 12f, z), new Vector3(w, h, w), Mats.Var("cidade_concreto", new Color(0.3f, 0.3f, 0.48f), 0.12f), false);
                        for (int i = 0; i < 4; i++) sky.Box(new Vector3(x - s * w * 0.5f, h * (0.3f + i * 0.17f) - 12f, z + o.Rnd(-1f, 1f)), new Vector3(0.2f, o.Rnd(0.4f, 1.6f), w * o.Rnd(0.4f, 0.9f)), Mats.Glow(i % 2 == 0 ? Pink : i % 3 == 0 ? new Color(1f, 0.8f, 0.5f) : Blue, 1.8f), false);
                    }
                }
            sky.Finish("Silhuetas", o.Root);
            Kit.NoShadow(o.Root);
        }
    }
}
