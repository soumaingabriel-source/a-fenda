using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>O que espera de cada lado da bifurcação.</summary>
    public enum Rota : byte { Nenhuma, Cacada, Horda, Arsenal, Calma }

    /// <summary>O que uma sala sem saída ou secreta paga.</summary>
    public enum Premio : byte { Nenhum, Reliquia, Carta, Cacos }

    public static class Rotas
    {
        public static readonly string[] Nome = { "", "CAÇADA", "HORDA", "ARSENAL", "ATALHO" };
        public static readonly string[] Texto =
        {
            "", "Quase todos são elite. Paga uma relíquia.", "Vem gente demais. Paga quase o dobro de XP e de cacos.",
            "Luta comum. Paga uma carta extra.", "Pouca gente e cura no fim. Pouco XP."
        };
        public static readonly Color[] Cor = { Color.white, new Color(1f, 0.25f, 0.2f), new Color(1f, 0.6f, 0.12f), new Color(0.35f, 0.7f, 1f), new Color(0.35f, 1f, 0.5f) };
        public static readonly string[] Paga = { "", "uma relíquia", "uma carta extra", "muitos cacos" };
        public static readonly Color[] CorDoPremio = { Color.white, new Color(0.8f, 0.45f, 1f), new Color(1f, 0.8f, 0.25f), new Color(0.3f, 0.85f, 1f) };
    }

    /// <summary>Uma sala escondida atrás da parede: onde está a parede fraca e o baú.</summary>
    public sealed class Segredo
    {
        public int Passo;
        public Vector3 Painel, Bau;
        public Bounds Parede;
        public Premio Premio;
        public PainelSecreto Peca;
    }

    /// <summary>A parte dos mapas que não é linha reta: bifurcações, salas sem saída e salas secretas.</summary>
    public static partial class Construir
    {
        /// <summary>Quanto as salas de uma bifurcação ficam longe do meio.</summary>
        public const float Afasta = 18f * EscalaSala;
        const float LadoDoBeco = 15f, HallLargura = 46f, EscalaBeco = 1.3f;
        /// <summary>Em que x a próxima sala nasce.</summary>
        public static float LadoX;
        public static bool QuerBeco, QuerSegredo;
        public static Premio PremioDoBeco, PremioDoSegredo;
        public static Sala FezBeco;
        public static Segredo FezSegredo;

        static Material ParedeDe(int world) => world switch { 1 => Stone, 2 => Wall, _ => Rocha };
        static Material ChaoDe(int world) => world switch { 1 => Floor, 2 => Road, _ => Areia };
        static Material EscuraDe(int world) => world switch { 1 => Stone2, 2 => Wall2, _ => Rocha2 };
        static Color LuzDe(int world) => world switch { 1 => new Color(1f, 0.58f, 0.25f), 2 => Violet, _ => new Color(1f, 0.86f, 0.62f) };

        // ---------- portas nas paredes laterais ----------

        /// <summary>Levanta as paredes dos lados. Se a sala pediu, abre espaço para uma sala sem saída ou uma passagem secreta.</summary>
        static void Laterais(Obra o)
        {
            FezBeco = null; FezSegredo = null;
            float half = o.W * 0.5f;
            var holes = new Dictionary<int, (float Z, float W, float H)>();
            if (o.Encaixa && o.H >= 4.9f && (QuerBeco || QuerSegredo))
            {
                int first = o.R.Next(2) == 0 ? -1 : 1;
                foreach (int s in new[] { first, -first })
                {
                    if (QuerBeco && FezBeco == null && Vaga(o, s, (Gap + 0.5f) / o.E, GapHeight, 3.4f / o.E, 5.2f) is float z) { FezBeco = Beco(o, s, z); holes[s] = (z, o.G, GapHeight); continue; }
                    if (QuerSegredo && FezSegredo == null && Vaga(o, s, 3f / o.E, 3f, 2f / o.E, 5.4f) is float y) { FezSegredo = Esconder(o, s, y); holes[s] = (y, 2.4f / o.E, 2.9f); }
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * (half + o.T * 0.5f);
                if (!holes.TryGetValue(s, out (float Z, float W, float H) h)) { o.Box(x, o.L * 0.5f, o.T, o.H, o.L, o.Parede); continue; }
                float a = h.Z - h.W * 0.5f, b = h.Z + h.W * 0.5f;
                o.Box(x, a * 0.5f, o.T, o.H, a, o.Parede);
                o.Box(x, (b + o.L) * 0.5f, o.T, o.H, o.L - b, o.Parede);
                o.Box(x, h.Z, o.T, o.H - h.H, h.W, o.Parede, h.H);
                // Canos e fios de luz que correm pela parede são cortados no vão.
                foreach (Renderer r in o.Root.GetComponentsInChildren<Renderer>()) if (Fio(o, r)) Cortar(r.transform, r.bounds, o.Z + a - 0.15f, o.Z + b + 0.15f, s, o.X + s * (half - 1.6f), h.H);
            }
        }

        static bool Fio(Obra o, Renderer r)
        {
            Bounds b = r.bounds;
            return b.size.z > 8f && b.size.x < 0.9f && b.size.y < 1f && Mathf.Abs(b.center.x - o.X) > o.W * 0.5f - 1.6f;
        }

        static void Cortar(Transform t, Bounds b, float from, float to, int side, float limit, float height)
        {
            if ((b.center.x - limit) * side < 0f || b.min.y > height || b.min.z > to || b.max.z < from) return;
            int axis = -1;
            for (int i = 0; i < 3; i++) { Vector3 unit = default; unit[i] = 1f; if (Mathf.Abs((t.localRotation * unit).z) > 0.98f) axis = i; }
            if (axis < 0) return;
            void Fit(Transform piece, float a, float c)
            {
                if (c - a < 0.1f) { piece.gameObject.SetActive(false); return; }
                Vector3 scale = piece.localScale; scale[axis] *= (c - a) / b.size.z; piece.localScale = scale;
                Vector3 at = piece.localPosition; at.z = (a + c) * 0.5f; piece.localPosition = at;
            }
            Transform copy = Object.Instantiate(t.gameObject, t.parent).transform;
            Fit(t, b.min.z, from);
            Fit(copy, to, b.max.z);
        }

        /// <summary>Procura um trecho livre da parede, sem móvel, tocha nem estandarte na frente.</summary>
        static float? Vaga(Obra o, int side, float width, float height, float deep, float margin)
        {
            deep = Mathf.Max(deep, o.Folga);
            var taken = new List<Bounds>();
            foreach (Bounds b in o.M.Ocupado) if (b.max.y > 0.3f && b.min.y < height) taken.Add(b);
            foreach (Renderer r in o.Root.GetComponentsInChildren<Renderer>())
            {
                Bounds b = r.bounds;
                if (b.max.y > 0.3f && b.min.y < height && !Fio(o, r)) taken.Add(b);
            }
            float half = o.W * 0.5f, near = o.X + side * (half - deep), wall = o.X + side * (half + 0.3f), x0 = Mathf.Min(near, wall), x1 = Mathf.Max(near, wall);
            var free = new List<float>();
            for (float z = margin; z <= o.L - margin; z += 0.4f)
            {
                float a = o.Z + z - width * 0.5f, c = o.Z + z + width * 0.5f;
                if (!taken.Exists(b => b.max.x > x0 && b.min.x < x1 && b.max.z > a && b.min.z < c)) free.Add(z);
            }
            return free.Count == 0 ? (float?)null : free[o.R.Next(free.Count)];
        }

        // ---------- sala sem saída ----------

        static Sala Beco(Obra from, int side, float doorPlan)
        {
            int world = Mundo.Qual;
            const float w = LadoDoBeco, l = LadoDoBeco, real = LadoDoBeco * EscalaBeco;
            // Conta em metros reais: a sala principal e esta têm escalas diferentes.
            float inner = from.W * 0.5f * from.E + Thick, doorReal = doorPlan * from.E, z0 = Mathf.Clamp(doorReal - real * 0.5f + from.Rnd(-3f, 3f), 2.2f, from.L * from.E - real - 2.2f);
            z0 = Mathf.Clamp(z0, doorReal - real + 3.4f, doorReal - 3.4f);
            string name = world switch { 1 => from.R.Next(2) == 0 ? "Tesouraria" : "Cela esquecida", 2 => from.R.Next(2) == 0 ? "Depósito lacrado" : "Beco sem saída", _ => from.R.Next(2) == 0 ? "Mina fechada" : "Toca de saqueador" };
            var o = new Obra { Root = new GameObject(name).transform, X = from.X + side * (inner + real * 0.5f), Z = from.Z + z0, W = w, L = l, H = Mathf.Min(6f, from.H), R = from.R };
            o.Escala(EscalaBeco);
            o.Root.SetParent(from.Root.parent, false);
            Material wall = EscuraDe(world), floor = ChaoDe(world);
            float thick = o.T;
            o.Box(0f, l * 0.5f, w + thick, 1f, l + thick * 2f, floor, -1f);
            o.Box(side * (w * 0.5f + thick * 0.5f), l * 0.5f, thick, o.H, l + thick * 2f, wall);
            foreach (float z in new[] { -thick * 0.5f, l + thick * 0.5f }) o.Box(0f, z, w, o.H, thick, wall);
            o.Box(side * thick * 0.5f, l * 0.5f, w + thick, 0.8f, l + thick * 2f, wall, o.H);
            // Soleira do vão, que fica entre os dois pisos.
            o.Box(-side * (w * 0.5f + thick * 0.5f), (doorReal - z0) / o.E, thick, 0.96f, o.G, floor, -1f);
            Color light = LuzDe(world), prize = Rotas.CorDoPremio[(int)PremioDoBeco];
            o.Lamp(o.At(-side * 2f, 4f, l * 0.5f), light, 42f, 16f);
            o.Lamp(o.At(side * 4.6f, 3.4f, l * 0.5f), prize, 34f, 11f);
            // Estrado do baú e quatro cobertas nos cantos.
            o.Box(side * 5.4f, l * 0.5f, 3f, 0.25f, 4.6f, wall);
            foreach (int k in new[] { -1, 1 })
            {
                float cz = l * 0.5f + k * 4.4f;
                if (world == 1) { o.Col(side * 1.6f, cz, 0.6f, o.H, Stone); Barrel(o, side * 6.2f, cz + k * 1.4f, Wood, Iron); o.Torch(side * (w * 0.5f), 2.6f, cz, Vector3.left * side); }
                else if (world == 2) { o.Box(side * 1.6f, cz, 1.6f, 2.6f, 1.6f, Metal, 0f, k * 12f); Crate(o, side * 5.8f, cz + k * 1.1f, 1.3f, Rust); o.Neon(side * (w * 0.5f - 0.06f), 3.4f, cz, new Vector3(0.08f, 0.2f, 3f), k > 0 ? Pink : Blue, 3f); }
                else { o.Box(side * 1.6f, cz, 1.8f, 1.7f, 1.4f, Rocha, 0f, k * 24f); foreach (int j in new[] { -1, 1 }) o.Box(side * 1.6f + j * 4.4f, cz, 0.45f, o.H, 0.45f, Wood); o.Box(side * 1.6f, cz, 9.4f, 0.45f, 0.5f, Wood, o.H - 0.5f, 0f, false); }
                if (o.R.Next(2) == 0) Crate(o, -side * 2.4f, l * 0.5f + k * 5.6f, 1.2f, world == 2 ? Metal : Wood);
            }
            Sala room = o.Finish(name, world == 2 ? "metal" : "pedra");
            room.Lado = side; room.PortaZ = from.Z + doorReal; room.Premio = PremioDoBeco; room.Teto = wall;
            room.Junta(Bau.Criar(o.Root, o.At(side * 5.4f, 0.25f, l * 0.5f), -side * 90f, PremioDoBeco, room, null, o.E));
            // Moldura colorida do lado de fora: dá para ver de longe o que tem lá dentro.
            foreach (int k in new[] { -1, 1 }) from.Neon(side * (from.W * 0.5f - 0.05f), GapHeight * 0.5f, doorPlan + k * (from.G * 0.5f + 0.1f), new Vector3(0.12f, GapHeight, 0.16f), prize, 2.4f);
            from.Neon(side * (from.W * 0.5f - 0.05f), GapHeight + 0.1f, doorPlan, new Vector3(0.12f, 0.16f, from.G + 0.35f), prize, 2.4f);
            return room;
        }

        // ---------- sala secreta ----------

        static Segredo Esconder(Obra o, int side, float doorZ)
        {
            const float size = 4.6f, tall = 2.9f;
            float wide = 2.4f / o.E;
            float x = side * (o.W * 0.5f + o.T + size * 0.5f), high = 3.4f;
            Material dark = EscuraDe(Mundo.Qual);
            o.Box(x - side * o.T * 0.5f, doorZ, size + o.T, 1f, size, o.Chao, -1f);
            o.Box(x + side * (size * 0.5f + 0.3f), doorZ, 0.6f, high, size + 1.2f, dark);
            foreach (int k in new[] { -1, 1 }) o.Box(x, doorZ + k * (size * 0.5f + 0.3f), size, high, 0.6f, dark);
            o.Box(x, doorZ, size, 0.5f, size, dark, high);
            Color prize = Rotas.CorDoPremio[(int)PremioDoSegredo];
            o.Lamp(o.At(x, 2.4f, doorZ), Violet, 26f, 7f);
            for (int i = 0; i < 6; i++) Kit.Ball(o.Root, o.At(x + o.Rnd(-1.8f, 1.8f), o.Rnd(0.1f, 0.3f), doorZ + (i % 2 == 0 ? 1.8f : -1.8f)), o.Rnd(0.15f, 0.4f), Mats.Glow(i % 2 == 0 ? Violet : prize, 2f));
            Gnomo(o.Root, o.At(x + side * 1.5f, 0f, doorZ + 1.5f), -side * 60f);
            var hidden = new Segredo { Painel = o.Real(o.At(side * o.W * 0.5f, tall * 0.5f, doorZ)), Bau = o.Real(o.At(x + side * 0.9f, 0f, doorZ)), Premio = PremioDoSegredo };
            // A tampa é a mesma parede, só que rachada e com luz vazando.
            var lid = new GameObject("Parede rachada").transform;
            lid.SetParent(o.Root.parent, false);
            var mesh = new Malha { Estica = o.E, Desvio = o.M.Desvio };
            Vector3 middle = o.At(side * (o.W * 0.5f + o.T * 0.5f + 0.02f), tall * 0.5f, doorZ);
            mesh.Box(middle, new Vector3(o.T, tall, wide), o.Parede, false);
            mesh.Finish("Tampa", lid);
            var stop = new GameObject("Trava") { layer = Camadas.Porta }.AddComponent<BoxCollider>();
            stop.transform.SetParent(lid, false); stop.center = middle; stop.size = new Vector3(o.T, tall, wide);
            Material crack = Mats.Glow(new Color(0.75f, 0.45f, 1f), 1.7f), black = Mats.Flat(new Color(0.03f, 0.02f, 0.04f));
            var from = new Vector2(o.Rnd(-0.4f, 0.4f), 0.15f);
            for (int i = 0; i < 9; i++)
            {
                Vector2 to = i % 3 == 2 ? new Vector2(from.x + o.Rnd(-0.9f, 0.9f), from.y + o.Rnd(-0.2f, 0.5f)) : new Vector2(Mathf.Clamp(from.x + o.Rnd(-0.55f, 0.55f), -1f, 1f), from.y + o.Rnd(0.3f, 0.55f));
                if (to.y > tall - 0.1f) break;
                Vector2 way = to - from, mid = (from + to) * 0.5f;
                Vector3 turn = new Vector3(Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f, 0f);
                Vector3 at = o.At(side * (o.W * 0.5f), mid.y, doorZ + mid.x);
                Kit.Box(lid, at, new Vector3(0.05f, way.magnitude * 1.1f, 0.09f), black, turn, "Racha");
                Kit.Box(lid, at - Vector3.right * side * 0.012f, new Vector3(0.05f, way.magnitude * 0.9f, 0.03f), crack, turn, "Racha");
                if (i % 3 != 2) from = to;
            }
            Kit.NoShadow(lid);
            o.Esticar(lid);
            hidden.Parede = new Bounds(o.Real(middle), Vector3.Scale(stop.size, new Vector3(o.E, 1f, o.E)));
            hidden.Peca = lid.gameObject.AddComponent<PainelSecreto>();
            hidden.Peca.Dono = hidden;
            Bau.Criar(o.Root, o.At(x + side * 0.9f, 0f, doorZ), -side * 90f, hidden.Premio, null, hidden, o.E);
            return hidden;
        }

        /// <summary>O gnomo de jardim que mora em toda sala secreta. Não faz nada. Ninguém sabe por quê.</summary>
        static void Gnomo(Transform parent, Vector3 at, float yaw)
        {
            Transform g = Kit.Group(parent, "Gnomo", at, new Vector3(0f, yaw, 0f));
            Kit.Tube(g, Vector3.up * 0.18f, 0.16f, 0.36f, Mats.Flat(new Color(0.15f, 0.35f, 0.75f)), default, 0.7f, 10);
            Kit.Ball(g, Vector3.up * 0.42f, 0.24f, Mats.Flat(new Color(0.95f, 0.72f, 0.55f)));
            Kit.Ball(g, new Vector3(0f, 0.34f, 0.08f), new Vector3(0.22f, 0.24f, 0.14f), Mats.Flat(new Color(0.95f, 0.95f, 0.92f)));
            Kit.Ball(g, new Vector3(0f, 0.43f, 0.13f), 0.07f, Mats.Flat(new Color(1f, 0.5f, 0.45f)));
            Kit.Tube(g, Vector3.up * 0.65f, 0.15f, 0.38f, Mats.Flat(new Color(0.85f, 0.1f, 0.12f)), new Vector3(-6f, 0f, 0f), 0.05f, 10);
        }

        // ---------- bifurcação ----------

        /// <summary>Uma parede atravessada com dois vãos, um para cada lado.</summary>
        static void DuasPortas(Obra o, float z, float reach, Material wall, bool front)
        {
            const float high = 9f;
            void Put(float x, float wide, float tall, float y)
            {
                if (front) o.Face(x, z, wide, tall, o.T, wall, y); else o.Box(x, z, wide, tall, o.T, wall, y);
            }
            float door = Afasta / o.E, a = door - o.G * 0.5f, b = door + o.G * 0.5f;
            foreach (int s in new[] { -1, 1 })
            {
                Put(s * a * 0.5f, a, high, 0f);
                Put(s * (b + reach) * 0.5f, reach - b, high, 0f);
                Put(s * door, o.G, high - GapHeight, GapHeight);
            }
        }

        static void Enfeite(Obra o, int world)
        {
            float mid = o.L * 0.5f;
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * 9f;
                if (world == 1) { o.Col(x, mid, 0.8f, 7f, Stone, 12); o.Torch(x, 2.8f, mid, Vector3.back * 2.5f); o.Torch(x, 2.8f, mid, Vector3.forward * 2.5f, false); Barrel(o, s * 21.5f, mid, Wood, Iron); Banner(o, s * 23f, 5f, mid, Vector3.left * s, s > 0 ? Red : Gold); }
                else if (world == 2) { o.Box(x, mid, 1.4f, 5f, 1.4f, Metal); o.Neon(x, 3f, mid - 0.72f, new Vector3(1f, 2.6f, 0.06f), s > 0 ? Pink : Blue, 3f, 0f, 30f); Crate(o, s * 21f, mid, 1.4f, Rust); Billboard(o, s * 22.8f, 5.4f, mid, new Vector3(0.15f, 2.6f, 5f), 0f); }
                else { Cacto(o, x, mid, 1.2f); Rochedo(o, s * 21f, mid + 1f, 2.2f); Barrel(o, s * 13f, mid - 2f, Lata, Iron); }
                o.Lamp(o.At(s * 16f, 5f, mid), LuzDe(world), 44f, 18f);
            }
            o.Lamp(o.At(0f, 5.4f, mid), LuzDe(world), 44f, 18f);
        }

        /// <summary>Encruzilhada: uma porta para entrar e duas para sair.</summary>
        public static Sala Bifurcacao(Transform parent, int world, float z, System.Random r)
        {
            s_escala = EscalaSala;
            Obra o = Start(parent, "Bifurcação", z, HallLargura, 14f, 9f, r);
            o.Encaixa = false;
            Shell(o, ParedeDe(world), ChaoDe(world), false);
            s_escala = 1f;
            DuasPortas(o, o.L - o.T, HallLargura * 0.5f, ParedeDe(world), false);
            Enfeite(o, world);
            // Seta no chão para quem está decidindo.
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) o.Box(s * (5f + i * 2.2f), 4.2f + i * 0.9f, 1.4f, 0.03f, 0.3f, Mats.Glow(LuzDe(world), 0.9f), 0f, -s * 22f, false);
            return o.Finish("Bifurcação", world == 2 ? "metal" : "pedra");
        }

        /// <summary>Onde os dois lados se encontram de novo.</summary>
        public static Sala Reencontro(Transform parent, int world, float z, System.Random r)
        {
            s_escala = EscalaSala;
            Obra o = Start(parent, "Reencontro", z, HallLargura, 12f, 9f, r);
            s_escala = 1f;
            o.Encaixa = false;
            o.Parede = ParedeDe(world); o.Chao = ChaoDe(world);
            o.Box(0f, o.L * 0.5f, o.W + 2f / o.E, 1f, o.L, o.Chao, -1f);
            DuasPortas(o, 0f, 36f, o.Parede, true);
            Enfeite(o, world);
            return o.Finish("Reencontro", world == 2 ? "metal" : "pedra");
        }

        /// <summary>Completa a sala mais curta da bifurcação para as duas acabarem juntas.</summary>
        public static void Emenda(Transform parent, int world, Sala room, float length)
        {
            var o = new Obra { Root = new GameObject("Emenda").transform, X = room.X, Z = room.Z0 + room.Comprimento, W = room.Largura, L = length, H = room.Altura, R = new System.Random(5), Parede = room.Parede, Chao = room.Chao };
            o.Root.SetParent(parent, false);
            o.Box(0f, length * 0.5f, o.W + 2f, 1f, length, room.Chao, -1f);
            if (room.Teto != null) o.Box(0f, length * 0.5f, o.W + 2f, 0.8f, length, room.Teto, o.H);
            if (o.H < 4f)
                foreach (int s in new[] { -1, 1 })
                {
                    var wall = new GameObject("Limite") { layer = Camadas.Mundo }.AddComponent<BoxCollider>();
                    wall.transform.SetParent(o.Root, false); wall.center = o.At(s * (o.W * 0.5f + 0.6f), 6f, length * 0.5f); wall.size = new Vector3(1f, 14f, length + 1f);
                }
            o.Finish(room.Nome, room.Piso);
            room.Comprimento += length;
            room.Junta(o.Root);
        }

        /// <summary>Placa acesa em cima da porta: caveira, muitos olhos, arma ou cruz.</summary>
        public static void Placa(Transform parent, int world, Sala room, Sala hall)
        {
            Color c = Rotas.Cor[(int)room.Rota];
            Transform t = Kit.Group(parent, "Placa " + Rotas.Nome[(int)room.Rota], new Vector3(room.X, 5.9f, room.Z0 - Thick * 1.5f - 0.12f));
            Material glow = Mats.Glow(c, 3f), back = Mats.Flat(new Color(0.05f, 0.04f, 0.07f), 0.1f, 0.4f);
            Kit.Box(t, Vector3.zero, new Vector3(3.4f, 1.9f, 0.12f), back);
            foreach (int s in new[] { -1, 1 }) { Kit.Box(t, new Vector3(0f, s * 0.95f, -0.03f), new Vector3(3.5f, 0.1f, 0.14f), glow); Kit.Box(t, new Vector3(s * 1.7f, 0f, -0.03f), new Vector3(0.1f, 1.9f, 0.14f), glow); }
            const float z = -0.1f;
            void Skull(float x, float size)
            {
                Kit.Ball(t, new Vector3(x, 0.1f * size, z), new Vector3(0.9f, 0.8f, 0.2f) * size, glow);
                Kit.Box(t, new Vector3(x, -0.36f * size, z), new Vector3(0.5f, 0.34f, 0.14f) * size, glow);
                foreach (int s in new[] { -1, 1 }) Kit.Ball(t, new Vector3(x + s * 0.2f * size, 0.08f * size, z - 0.09f * size), new Vector3(0.24f, 0.28f, 0.12f) * size, back);
            }
            switch (room.Rota)
            {
                case Rota.Cacada: Skull(0f, 1.25f); foreach (int s in new[] { -1, 1 }) Kit.Blade(t, new Vector3(s * 1.1f, -0.6f, z), 0.2f, 0.06f, 1.3f, glow, new Vector3(-90f, 0f, 0f)); break;
                case Rota.Horda: Skull(-0.95f, 0.8f); Skull(0f, 1f); Skull(0.95f, 0.8f); break;
                case Rota.Arsenal: Kit.Box(t, new Vector3(0f, 0.1f, z), new Vector3(1.9f, 0.3f, 0.1f), glow); Kit.Box(t, new Vector3(-0.7f, -0.25f, z), new Vector3(0.3f, 0.6f, 0.1f), glow, new Vector3(0f, 0f, -14f)); Kit.Box(t, new Vector3(0.1f, -0.2f, z), new Vector3(0.22f, 0.45f, 0.1f), glow); break;
                default: Kit.Box(t, new Vector3(0f, 0f, z), new Vector3(1.3f, 0.4f, 0.1f), glow); Kit.Box(t, new Vector3(0f, 0f, z), new Vector3(0.4f, 1.3f, 0.1f), glow); break;
            }
            Light lamp = Kit.Group(t, "Luz", new Vector3(0f, -1.4f, -1.6f)).gameObject.AddComponent<Light>();
            lamp.color = c; lamp.intensity = 46f; lamp.range = 12f; lamp.shadows = LightShadows.None;
            Kit.NoShadow(t);
            hall.Junta(t);
        }
    }

    /// <summary>A parede fraca. O host decide quando ela cai; aqui ela só se desmancha.</summary>
    public sealed class PainelSecreto : MonoBehaviour
    {
        public Segredo Dono;
        bool _open;
        float _next;

        void Update()
        {
            Partida match = Partida.Atual;
            if (_open || match == null) return;
            int i = Mundo.Segredos.IndexOf(Dono);
            if (i >= 0 && (match.Abertos.Value & 1 << 8 + i) != 0)
            {
                _open = true;
                foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
                Vector3 at = Dono.Parede.center, away = (Dono.Painel - at).normalized;
                Fx.Chips(at, away, Mundo.Qual == 2 ? new Color(0.5f, 0.5f, 0.6f) : Mundo.Qual == 3 ? new Color(0.75f, 0.45f, 0.3f) : new Color(0.55f, 0.52f, 0.5f), 26);
                Fx.Dust(at, away, new Color(0.7f, 0.65f, 0.6f, 0.6f), 26, 1.6f, 3f);
                Fx.Burst(at, new Color(0.75f, 0.45f, 1f), 30, 5f, 0.3f, 0.9f);
                Sfx.At(at, ProceduralAudio.Smash(), 0.9f, 60f, 1.2f);
                Sfx.At(at, ProceduralAudio.Win(), 0.6f, 60f, 0.7f);
                return;
            }
            if (Time.time < _next || Jogador.Local == null) return;
            _next = Time.time + 0.45f;
            // De perto, um pozinho roxo escapa pelas frestas.
            if ((Jogador.Local.transform.position - Dono.Painel).sqrMagnitude < 140f) Fx.Glow(Dono.Painel + new Vector3(0f, Random.Range(-1.2f, 1.2f), Random.Range(-0.8f, 0.8f)), (Dono.Painel - Dono.Parede.center).normalized * 0.7f, new Color(0.75f, 0.45f, 1f), 0.09f, 1.6f);
        }
    }

    /// <summary>Baú de sala sem saída ou secreta. Abre para o grupo todo de uma vez.</summary>
    public sealed class Bau : MonoBehaviour
    {
        Transform _lid;
        Light _light;
        Color _color;
        Sala _room;
        Segredo _secret;
        float _open;
        bool _was;

        public static Transform Criar(Transform parent, Vector3 at, float yaw, Premio prize, Sala room, Segredo secret, float stretch)
        {
            Transform t = Kit.Group(parent, "Bau", at, new Vector3(0f, yaw, 0f));
            t.localScale = new Vector3(1f / stretch, 1f, 1f / stretch); // a sala estica, o baú não
            var chest = t.gameObject.AddComponent<Bau>();
            chest._room = room; chest._secret = secret; chest._color = Rotas.CorDoPremio[(int)prize];
            Material wood = Mats.Var("castelo_madeira", new Color(0.85f, 0.6f, 0.42f), 1f), band = Mats.Var("arma_metal", new Color(1f, 0.78f, 0.35f), 2f), glow = Mats.Glow(chest._color, 3f);
            Kit.Box(t, new Vector3(0f, 0.36f, 0f), new Vector3(1.5f, 0.72f, 0.95f), wood);
            foreach (float x in new[] { -0.62f, 0f, 0.62f }) Kit.Box(t, new Vector3(x, 0.36f, 0f), new Vector3(0.14f, 0.76f, 1.01f), band);
            Kit.Box(t, new Vector3(0f, 0.7f, 0f), new Vector3(1.3f, 0.06f, 0.75f), glow);
            chest._lid = Kit.Group(t, "Tampa", new Vector3(0f, 0.74f, -0.46f));
            Kit.Tube(chest._lid, new Vector3(0f, 0.02f, 0.46f), 0.48f, 1.5f, wood, new Vector3(0f, 0f, 90f), 1f, 12);
            foreach (float x in new[] { -0.62f, 0f, 0.62f }) Kit.Tube(chest._lid, new Vector3(x, 0.02f, 0.46f), 0.51f, 0.14f, band, new Vector3(0f, 0f, 90f), 1f, 12);
            Kit.Box(chest._lid, new Vector3(0f, -0.05f, 0.98f), new Vector3(0.3f, 0.34f, 0.1f), glow);
            chest._light = Kit.Group(t, "Luz", new Vector3(0f, 1.5f, 0.3f)).gameObject.AddComponent<Light>();
            chest._light.color = chest._color; chest._light.range = 6f; chest._light.shadows = LightShadows.None;
            return t;
        }

        void Update()
        {
            Partida match = Partida.Atual;
            if (match == null) return;
            int bit = _secret != null ? 16 + Mundo.Segredos.IndexOf(_secret) : Mundo.Becos.IndexOf(_room);
            bool open = bit >= 0 && (match.Abertos.Value & 1 << bit) != 0;
            if (open && !_was) { Fx.Burst(transform.position + Vector3.up, _color, 50, 6f, 0.35f, 1.1f); Sfx.At(transform.position, ProceduralAudio.LevelMax(), 0.6f, 40f, 1.15f); }
            _was = open;
            _open = Mathf.MoveTowards(_open, open ? 1f : 0f, Time.deltaTime * 2.2f);
            _lid.localRotation = Quaternion.Euler(-112f * Mathf.SmoothStep(0f, 1f, _open), 0f, 0f);
            _light.intensity = open ? 40f * (1f - _open) + 6f : 14f + Mathf.Sin(Time.time * 3f) * 5f;
        }
    }
}
