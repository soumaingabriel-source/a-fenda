using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Fenda
{
    /// <summary>Uma sala montada: onde começa, o tamanho e o que ligar ou desligar para poupar a placa de vídeo.</summary>
    public sealed class Sala
    {
        public string Nome, Piso;
        public float X, Z0, Largura, Comprimento;
        /// <summary>Em que etapa do mundo ela fica (0 a 7), e o outro lado da bifurcação, se houver.</summary>
        public int Passo = -1;
        public Sala Outra;
        public Rota Rota;
        /// <summary>Sala sem saída: de que lado da sala principal ela fica (-1 ou 1), onde está a porta e o que paga.</summary>
        public int Lado;
        public float PortaZ;
        public Premio Premio;
        public float Altura;
        public Material Parede, Chao, Teto;
        public Renderer[] Partes;
        /// <summary>A parede da porta de entrada: aparece também para quem ainda está na sala anterior.</summary>
        public Renderer[] Frente = System.Array.Empty<Renderer>();
        public Light[] Luzes;
        public bool Ligada = true, FrenteLigada = true, Vista, VistaDeFora;

        /// <summary>Placas, baús e emendas que nascem depois da sala somem e aparecem junto com ela.</summary>
        public void Junta(Transform extra)
        {
            var parts = new List<Renderer>(Partes); parts.AddRange(extra.GetComponentsInChildren<Renderer>()); Partes = parts.ToArray();
            var lights = new List<Light>(Luzes); lights.AddRange(extra.GetComponentsInChildren<Light>()); Luzes = lights.ToArray();
        }

        public void Mostrar(bool on, bool front)
        {
            // Não mexe em "enabled": parede rachada já quebrada usa isso para continuar sumida.
            if (on != Ligada)
            {
                Ligada = on;
                foreach (Renderer r in Partes) if (r != null) r.forceRenderingOff = !on;
                foreach (Light l in Luzes) if (l != null) l.enabled = on;
            }
            if (front == FrenteLigada) return;
            FrenteLigada = front;
            foreach (Renderer r in Frente) if (r != null) r.forceRenderingOff = !front;
        }

        public bool Contem(Vector3 p, float margin = 0f) => p.z >= Z0 - margin && p.z < Z0 + Comprimento + margin && Mathf.Abs(p.x - X) < Largura * 0.5f + margin;
        public Vector3 Entrada => Lado != 0 ? new Vector3(X - Lado * (Largura * 0.5f - 2.4f), 0.05f, PortaZ) : new Vector3(X, 0.05f, Z0 + 3.2f);
        public Vector3 Centro => new Vector3(X, 0f, Z0 + Comprimento * 0.5f);
        /// <summary>O meio do vão da porta.</summary>
        public Vector3 Porta => Lado != 0 ? new Vector3(X - Lado * (Largura * 0.5f + 0.6f), 0f, PortaZ) : new Vector3(X, 0f, Z0);
        public bool Dentro(Vector3 p, float margin) => Lado != 0
            ? p.z > Z0 && p.z < Z0 + Comprimento && Mathf.Abs(p.x - X) < Largura * 0.5f - 1f
            : p.z > Z0 + margin && p.z < Z0 + Comprimento + 0.6f && Mathf.Abs(p.x - X) < Largura * 0.5f + 0.8f;
    }

    /// <summary>O cenário atual, igual em todos os computadores porque nasce da mesma semente.</summary>
    public static class Mundo
    {
        public const int SalasPorMundo = 7, Modelos = 9;
        public static int Qual { get; private set; } = -1;
        /// <summary>A sala de cada etapa. Nas bifurcações, vale o lado que o grupo escolheu.</summary>
        public static readonly List<Sala> Salas = new List<Sala>();
        /// <summary>Tudo que foi construído, inclusive corredores, salas sem saída e o lado que ficou para trás.</summary>
        static readonly List<Sala> Todas = new List<Sala>();
        static readonly List<Sala> Primeiras = new List<Sala>();
        public static readonly List<Sala> Becos = new List<Sala>();
        public static readonly List<Segredo> Segredos = new List<Segredo>();
        static readonly List<Porta> Portas = new List<Porta>();
        static readonly List<Vector3> Chamas = new List<Vector3>();
        /// <summary>De que sala é cada chama.</summary>
        static readonly List<Sala> DonoDaChama = new List<Sala>();
        static Sala s_here;
        static readonly List<Light> Tremem = new List<Light>();
        static Transform s_root;
        static NavMeshDataInstance s_nav;
        static Light s_sun;
        static Color s_filter = Color.white;
        static float s_exposure, s_nextEmber, s_nextFlame;
        static float s_dark, s_darkGoal, s_sunPower, s_fogEnd;
        static Color s_up, s_side, s_down, s_fog;

        /// <summary>De 0 (normal) a 1 (apagão).</summary>
        public static float Penumbra => s_dark;
        public static void Apagar(bool dark) => s_darkGoal = dark ? 1f : 0f;

        static void Escurecer()
        {
            if (s_dark == s_darkGoal || s_sun == null) return;
            s_dark = Mathf.MoveTowards(s_dark, s_darkGoal, Time.deltaTime * 1.6f);
            float light = 1f - s_dark * 0.93f;
            s_sun.intensity = s_sunPower * light;
            RenderSettings.ambientSkyColor = s_up * light; RenderSettings.ambientEquatorColor = s_side * light; RenderSettings.ambientGroundColor = s_down * light;
            RenderSettings.fogColor = s_fog * light;
            RenderSettings.fogEndDistance = Mathf.Lerp(s_fogEnd, 46f, s_dark);
        }
        public const int Mundos = 3;

        public static string Nome => Qual switch { 1 => "O CASTELO", 2 => "CIDADE DAS MÁQUINAS", 3 => "DESERTO DA SUCATA", _ => "A FENDA" };
        public static string Lugar(int world) => world switch { 1 => "Castelo", 2 => "Cidade", 3 => "Deserto", _ => "Mundo " + world };
        public static string DonoDoLugar(int world) => world switch { 1 => "Rei", 2 => "Guindaste", 3 => "Escorpião", _ => "chefe" };
        public static Surface Superficie => Qual == 2 ? Surface.Metal : Surface.Stone;
        public static string Piso
        {
            get
            {
                Sala here = Aqui(Jogador.Local != null ? Jogador.Local.transform.position : Vector3.zero);
                return here != null ? here.Piso : "pedra";
            }
        }

        /// <summary>A sala onde o ponto está. Fora de todas (num vão ou numa sala secreta), a mais próxima.</summary>
        static Sala Aqui(Vector3 p)
        {
            Sala best = null;
            float near = float.MaxValue;
            foreach (Sala s in Todas)
            {
                if (s.Contem(p)) return s;
                float far = Mathf.Max(Mathf.Max(s.Z0 - p.z, p.z - s.Z0 - s.Comprimento), Mathf.Abs(p.x - s.X) - s.Largura * 0.5f);
                if (s == s_here) far -= 3f; // na dúvida, continua onde estava
                if (far < near) { near = far; best = s; }
            }
            return best;
        }

        /// <summary>
        /// Só aparece a sala onde você está e o que dá para alcançar por porta aberta. O resto fica apagado, mesmo que
        /// a parede seja baixa: ninguém vê a sala seguinte antes da hora.
        /// </summary>
        static void Mostrar(Vector3 eye)
        {
            s_here = Aqui(eye);
            if (s_here == null) return;
            foreach (Sala s in Todas) s.Vista = s == s_here;
            for (bool more = true; more;)
            {
                more = false;
                foreach (Porta p in Portas)
                {
                    if (!p.Vaza || p.A == null || p.B == null || p.A.Vista == p.B.Vista) continue;
                    p.A.Vista = p.B.Vista = more = true;
                }
            }
            foreach (Sala s in Todas) s.VistaDeFora = s.Vista;
            foreach (Porta p in Portas) if (p.A != null && p.B != null && p.A.Vista && p.Bit is < 16 or >= 24) p.B.VistaDeFora = true;
            foreach (Sala s in Todas) s.Mostrar(s.Vista, s.VistaDeFora);
            foreach (Porta p in Portas) p.Mostrar(p.A == null || p.A.Vista || p.B != null && p.B.Vista);
        }

        /// <summary>Quantas salas estão acesas agora e quais: para os testes.</summary>
        public static string Vistas => string.Join(", ", Todas.FindAll(s => s.Ligada).ConvertAll(s => $"{s.Nome} ({s.Passo + 1})"));

        /// <summary>Um bit por etapa: ligado quer dizer que o grupo foi pelo lado direito.</summary>
        public static void Escolher(int sides)
        {
            for (int i = 0; i < Salas.Count && i < Primeiras.Count; i++) Salas[i] = Primeiras[i].Outra != null && (sides & 1 << i) != 0 ? Primeiras[i].Outra : Primeiras[i];
        }

        /// <summary>A sala sem saída ligada à sala de uma etapa.</summary>
        public static int BecoDe(int step) => Becos.FindIndex(b => b.Passo == step);

        public static void Montar(int world, int seed)
        {
            Desmontar();
            Qual = world;
            s_root = new GameObject("Mundo " + world).transform;
            for (int layer = 0; layer < 32; layer++) Physics.IgnoreLayerCollision(Camadas.Solto, layer, layer != Camadas.Mundo && layer != Camadas.Solto);
            Sky(world);
            if (world == 0) { Salas.Add(Construir.Espera(s_root)); Todas.Add(Salas[0]); }
            else
            {
                var random = new System.Random(seed);
                var order = new List<int>();
                for (int i = 0; i < Modelos; i++) order.Add(i);
                for (int i = 0; i < Modelos; i++) { int j = random.Next(i, Modelos); (order[i], order[j]) = (order[j], order[i]); }
                string fixedRooms = Config.Argument("-salas"); // para os testes: ex. -salas 0123
                // Duas bifurcações por mundo, uma antes e outra depois do minichefe; duas salas sem saída e uma ou duas secretas nas demais.
                int forkA = random.Next(1, 3), forkB = random.Next(4, 7), deadEnds = 2, secrets = random.Next(100) < 40 ? 2 : 1, spare = SalasPorMundo;
                float z = 14f;
                Sala Kind(int kind, float x, int step)
                {
                    if (fixedRooms != null && fixedRooms.Length > step) kind = fixedRooms[step] - '0';
                    Construir.LadoX = x;
                    Sala made = Construir.Fazer(s_root, world, kind, z, random);
                    Construir.LadoX = 0f;
                    made.Passo = step;
                    Todas.Add(made);
                    return made;
                }
                for (int i = 0; i < SalasPorMundo; i++)
                {
                    if (i == forkA || i == forkB)
                    {
                        Sala hall = Construir.Bifurcacao(s_root, world, z, random);
                        Todas.Add(hall);
                        Portas.Add(Porta.Criar(s_root, world, hall.Porta, i));
                        z += hall.Comprimento;
                        Sala left = Kind(order[i], -Construir.Afasta, i), right = Kind(order[spare++ % Modelos], Construir.Afasta, i);
                        left.Outra = right; right.Outra = left;
                        bool swap = random.Next(2) == 0;
                        Rota hard = random.Next(2) == 0 ? Rota.Cacada : Rota.Horda, soft = random.Next(2) == 0 ? Rota.Arsenal : Rota.Calma;
                        left.Rota = swap ? hard : soft; right.Rota = swap ? soft : hard;
                        Salas.Add(left);
                        Construir.Placa(s_root, world, left, hall); Construir.Placa(s_root, world, right, hall);
                        Portas.Add(Porta.Criar(s_root, world, left.Porta, i)); Portas.Add(Porta.Criar(s_root, world, right.Porta, 8 + i));
                        // As duas salas têm tamanhos diferentes: a mais curta ganha um corredor até o reencontro.
                        float end = Mathf.Max(left.Comprimento, right.Comprimento);
                        foreach (Sala side in new[] { left, right }) if (end - side.Comprimento > 0.1f) Construir.Emenda(s_root, world, side, end - side.Comprimento);
                        z += end;
                        Sala meet = Construir.Reencontro(s_root, world, z, random);
                        Todas.Add(meet);
                        Portas.Add(Porta.Criar(s_root, world, new Vector3(-Construir.Afasta, 0f, z), 24 + i + 1)); Portas.Add(Porta.Criar(s_root, world, new Vector3(Construir.Afasta, 0f, z), 8 + i + 1));
                        z += meet.Comprimento;
                        continue;
                    }
                    // Sobram poucas salas para os extras: perto do fim eles ficam obrigatórios.
                    int left2 = 0;
                    for (int k = i; k < SalasPorMundo; k++) if (k != forkA && k != forkB) left2++;
                    Construir.QuerBeco = deadEnds > 0 && i > 0 && (world == 1 || random.Next(left2) < deadEnds); // no Castelo sobra pouca parede livre: tenta em toda sala
                    Construir.QuerSegredo = secrets > 0 && random.Next(left2) < secrets + 1;
                    Construir.PremioDoBeco = (Premio)(1 + random.Next(3)); Construir.PremioDoSegredo = (Premio)(1 + random.Next(3));
                    Sala room = Kind(order[i], 0f, i);
                    Construir.QuerBeco = Construir.QuerSegredo = false;
                    if (Construir.FezBeco != null) { deadEnds--; Construir.FezBeco.Passo = i; Becos.Add(Construir.FezBeco); Todas.Add(Construir.FezBeco); Portas.Add(Porta.Criar(s_root, world, Construir.FezBeco.Porta, 16 + i, 90f)); }
                    if (Construir.FezSegredo != null) { secrets--; Construir.FezSegredo.Passo = i; Segredos.Add(Construir.FezSegredo); room.Junta(Construir.FezSegredo.Peca.transform); }
                    Salas.Add(room);
                    Portas.Add(Porta.Criar(s_root, world, room.Porta, i));
                    z += room.Comprimento;
                }
                Sala arena = Kind(Construir.Arena, 0f, SalasPorMundo);
                Salas.Add(arena);
                Portas.Add(Porta.Criar(s_root, world, arena.Porta, SalasPorMundo));
                Todas.Add(Construir.Antessala(s_root, world));
                Construir.Horizonte(s_root, world, z + arena.Comprimento, random);
                Primeiras.AddRange(Salas);
                foreach (Porta p in Portas) p.Ligar(Todas);
                foreach (Vector3 at in Chamas) DonoDaChama.Add(Aqui(at));
                if (Partida.Atual != null && Partida.Atual.IsSpawned) Escolher(Partida.Atual.Lados.Value);
            }
            Physics.SyncTransforms();
            if (Partida.Atual != null && Partida.Atual.IsServer || Piloto.On) Navegar();
            s_here = null;
        }

        public static void Desmontar()
        {
            if (s_nav.valid) s_nav.Remove();
            if (s_root != null) { s_root.gameObject.SetActive(false); Object.Destroy(s_root.gameObject); }
            s_root = null;
            Salas.Clear(); Todas.Clear(); Primeiras.Clear(); Becos.Clear(); Segredos.Clear(); Portas.Clear(); Chamas.Clear(); DonoDaChama.Clear(); Tremem.Clear(); s_here = null;
            Qual = -1;
        }

        static void Navegar()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(s_root, Camadas.Solido, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            // Porta não entra: ela abre e fecha sem refazer o mapa.
            sources.RemoveAll(s => s.component != null && s.component.gameObject.layer == Camadas.Porta);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            var all = new Bounds(new Vector3(0f, 5f, 0f), new Vector3(60f, 40f, 40f));
            foreach (Sala s in Todas) all.Encapsulate(new Bounds(new Vector3(s.X, 5f, s.Z0 + s.Comprimento * 0.5f), new Vector3(s.Largura + 20f, 40f, s.Comprimento + 10f)));
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, all, Vector3.zero, Quaternion.identity);
            s_nav = NavMesh.AddNavMeshData(data);
        }

        static void Sky(int world)
        {
            if (s_sun == null)
            {
                s_sun = new GameObject("Sol").AddComponent<Light>();
                s_sun.type = LightType.Directional;
                s_sun.shadows = LightShadows.Soft;
                Object.DontDestroyOnLoad(s_sun.gameObject);
            }
            RenderSettings.sun = s_sun;
            RenderSettings.skybox = Mats.Get(world switch { 1 => "ceu_castelo", 2 => "ceu_cidade", 3 => "ceu_ermo", _ => "ceu_fenda" });
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.reflectionIntensity = 0.35f;
            void Set(Color sun, float power, Vector3 turn, Color up, Color side, Color down, Color fog, float from, float to, Color filter, float exposure)
            {
                s_sun.color = sun; s_sun.intensity = power; s_sun.transform.rotation = Quaternion.Euler(turn);
                RenderSettings.ambientSkyColor = up; RenderSettings.ambientEquatorColor = side; RenderSettings.ambientGroundColor = down;
                RenderSettings.fogColor = fog; RenderSettings.fogStartDistance = from; RenderSettings.fogEndDistance = to;
                s_filter = filter; s_exposure = exposure;
                s_sunPower = power; s_up = up; s_side = side; s_down = down; s_fog = fog; s_fogEnd = to;
                s_dark = s_darkGoal = 0f;
            }
            if (world == 1) Set(new Color(1f, 0.66f, 0.36f), 2.4f, new Vector3(38f, -52f, 0f), new Color(0.72f, 0.66f, 0.74f), new Color(0.6f, 0.52f, 0.5f), new Color(0.36f, 0.3f, 0.3f), new Color(0.5f, 0.27f, 0.17f), 30f, 170f, new Color(1f, 0.97f, 0.92f), 0.25f);
            else if (world == 2) Set(new Color(0.45f, 0.6f, 1f), 1.5f, new Vector3(46f, 40f, 0f), new Color(0.46f, 0.52f, 0.78f), new Color(0.5f, 0.42f, 0.62f), new Color(0.27f, 0.2f, 0.34f), new Color(0.13f, 0.08f, 0.24f), 25f, 150f, new Color(0.97f, 0.97f, 1f), 0.35f);
            else if (world == 3) Set(new Color(1f, 0.93f, 0.8f), 2f, new Vector3(47f, -34f, 0f), new Color(0.56f, 0.72f, 0.92f), new Color(0.62f, 0.6f, 0.6f), new Color(0.4f, 0.33f, 0.28f), new Color(0.84f, 0.77f, 0.66f), 34f, 210f, new Color(0.98f, 1f, 1f), 0.1f);
            else Set(new Color(0.85f, 0.75f, 1f), 2.6f, new Vector3(50f, 30f, 0f), new Color(0.62f, 0.52f, 0.85f), new Color(0.5f, 0.38f, 0.6f), new Color(0.15f, 0.1f, 0.22f), new Color(0.11f, 0.05f, 0.2f), 30f, 120f, Color.white, 0.25f);
        }

        public static void AplicarClima(float hurt) => Config.Mood(s_filter, s_exposure - s_dark * 0.75f, hurt);

        public static void Abrir(int mask) { foreach (Porta p in Portas) p.Aberta = (mask & 1 << p.Bit) != 0; }

        public static Vector3 NoChao(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 14f, 1 << Camadas.Mundo, QueryTriggerInteraction.Ignore)) return hit.point + Vector3.up * 0.03f;
            return new Vector3(at.x, 0.03f, at.z);
        }

        public static void Tocha(Vector3 at, Light light) { Chamas.Add(at); if (light != null) Tremem.Add(light); }

        /// <summary>Chamado todo quadro: salas distantes apagam, tochas tremem, brasas voam.</summary>
        public static void Tick(Vector3 eye)
        {
            if (s_root == null) return;
            Escurecer();
            if (Qual > 0) Mostrar(eye);
            for (int i = 0; i < Tremem.Count; i++) if (Tremem[i] != null && Tremem[i].enabled) Tremem[i].intensity = 26f + Mathf.PerlinNoise(Time.time * 7f, i * 3.7f) * 16f;
            if (Time.time > s_nextFlame)
            {
                s_nextFlame = Time.time + 0.07f;
                for (int i = 0; i < Chamas.Count; i++)
                {
                    Vector3 at = Chamas[i];
                    if ((at - eye).sqrMagnitude > 1600f || i < DonoDaChama.Count && DonoDaChama[i] != null && !DonoDaChama[i].Ligada) continue;
                    Fx.Glow(at + Random.insideUnitSphere * 0.06f, Vector3.up * Random.Range(0.8f, 1.7f), new Color(1f, 0.42f, 0.08f), 0.34f, 0.42f);
                    Fx.Glow(at, Vector3.up * 0.7f, new Color(1f, 0.8f, 0.3f), 0.2f, 0.28f);
                }
            }
            if (Time.time < s_nextEmber) return;
            s_nextEmber = Time.time + 0.09f;
            if (Qual == 3)
            {
                // Areia passando com o vento.
                Fx.Dust(eye + new Vector3(Random.Range(-14f, 14f), Random.Range(-1.4f, 1f), Random.Range(-14f, 14f)), new Vector3(1f, 0.1f, 0.3f), new Color(0.95f, 0.75f, 0.5f, 0.16f), 1, 1f, 3f);
                return;
            }
            Color c = Qual == 1 ? new Color(1f, 0.5f, 0.15f) : Qual == 2 ? (Random.value < 0.5f ? new Color(1f, 0.2f, 0.6f) : new Color(0.2f, 0.7f, 1f)) : new Color(0.65f, 0.35f, 1f);
            Fx.Glow(eye + new Vector3(Random.Range(-13f, 13f), Random.Range(-1f, 6f), Random.Range(-13f, 13f)), new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.15f, 0.7f), Random.Range(-0.5f, 0.5f)), c, 0.05f, 3f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Qual = -1; Salas.Clear(); Todas.Clear(); Primeiras.Clear(); Becos.Clear(); Segredos.Clear(); Portas.Clear(); Chamas.Clear(); DonoDaChama.Clear(); Tremem.Clear(); s_here = null; s_root = null; s_sun = null; s_nav = default; }
    }

    /// <summary>Porta entre salas: grade no Castelo, persiana na Cidade, portão de curral no Deserto.</summary>
    public sealed class Porta : MonoBehaviour
    {
        public bool Aberta;
        Transform _gate;
        BoxCollider _wall;
        Light _sign;
        float _open;
        bool _was, _castle, _shown = true;
        Renderer[] _parts;
        public int Bit;
        /// <summary>As salas dos dois lados: a de quem chega e a de quem entra.</summary>
        public Sala A, B;
        /// <summary>Dá para ver através dela agora.</summary>
        public bool Vaza => Aberta || _open > 0.01f;

        public void Ligar(List<Sala> rooms)
        {
            Vector3 at = transform.position, way = transform.forward;
            Sala Find(Vector3 p) => rooms.Find(s => s.Contem(p));
            A = Find(at - way * 1.5f); B = Find(at + way * 1.5f);
            // Sala sem saída: a de quem chega é sempre a principal.
            if (A != null && A.Lado != 0) (A, B) = (B, A);
        }

        public void Mostrar(bool on)
        {
            if (on == _shown) return;
            _shown = on;
            foreach (Renderer r in _parts) r.forceRenderingOff = !on;
            _sign.enabled = on;
        }

        /// <param name="bit">Qual bit de Partida.Portas abre esta porta: 0 a 7 a etapa, 8 a 15 o lado direito da bifurcação, 16 a 23 a sala sem saída, 24 em diante a volta do lado esquerdo.</param>
        public static Porta Criar(Transform parent, int world, Vector3 at, int bit, float yaw = 0f)
        {
            Transform root = Kit.Group(parent, "Porta " + bit, at, new Vector3(0f, yaw, 0f));
            var door = root.gameObject.AddComponent<Porta>();
            door._castle = world == 1;
            door.Bit = bit;
            door._gate = Kit.Group(root, "Folha");
            if (world == 1)
            {
                Material iron = Mats.Var("castelo_ferro", new Color(0.8f, 0.8f, 0.85f), 1f, 0.7f);
                for (int i = -4; i <= 4; i++) { Kit.Box(door._gate, new Vector3(i * 0.58f, 2.25f, 0f), new Vector3(0.12f, 4.5f, 0.12f), iron); Kit.Tube(door._gate, new Vector3(i * 0.58f, 0.02f, 0f), 0.07f, 0.24f, iron, new Vector3(180f, 0f, 0f), 0.05f, 4); }
                for (int i = 0; i < 4; i++) Kit.Box(door._gate, new Vector3(0f, 0.7f + i * 1.05f, 0f), new Vector3(5f, 0.13f, 0.15f), iron);
            }
            else if (world == 3)
            {
                // Portão de curral remendado com chapa.
                Material wood = Mats.Var("castelo_madeira", new Color(0.85f, 0.66f, 0.5f), 0.7f), tin = Mats.Var("ermo_lata", Color.white, 0.6f);
                for (int i = 0; i < 6; i++) Kit.Box(door._gate, new Vector3(-2.08f + i * 0.83f, 2.25f, 0f), new Vector3(0.78f, 4.4f + (i % 2) * 0.16f, 0.16f), i % 3 == 1 ? tin : wood, new Vector3(0f, 0f, (i % 3 - 1) * 0.7f));
                foreach (float y in new[] { 0.8f, 3.6f }) Kit.Box(door._gate, new Vector3(0f, y, -0.13f), new Vector3(5f, 0.3f, 0.12f), wood);
                Kit.Box(door._gate, new Vector3(0f, 2.2f, -0.14f), new Vector3(5.1f, 0.26f, 0.1f), wood, new Vector3(0f, 0f, 32f));
            }
            else
            {
                Material steel = Mats.Var("cidade_metal", new Color(0.7f, 0.72f, 0.85f), 0.7f);
                for (int i = 0; i < 6; i++) Kit.Box(door._gate, new Vector3(0f, 0.38f + i * 0.75f, 0f), new Vector3(5f, 0.68f, 0.24f), steel);
                Kit.Box(door._gate, new Vector3(0f, 2.3f, -0.15f), new Vector3(4.4f, 0.12f, 0.04f), Mats.Glow(new Color(1f, 0.15f, 0.45f), 3f));
            }
            // O miolo é fechado: pela grade ou pelas frestas não se vê a próxima sala.
            Kit.Box(door._gate, new Vector3(0f, 2.24f, 0.02f), new Vector3(5.04f, 4.52f, 0.08f), world == 1 ? Mats.Var("castelo_madeira", new Color(0.5f, 0.4f, 0.34f), 0.55f, 0.9f) : Mats.Flat(new Color(0.05f, 0.045f, 0.06f), 0.2f, 0.3f), default, "Miolo");
            door._parts = root.GetComponentsInChildren<Renderer>();
            door._wall = new GameObject("Trava") { layer = Camadas.Porta }.AddComponent<BoxCollider>();
            door._wall.transform.SetParent(root, false);
            door._wall.center = new Vector3(0f, 2.5f, 0f);
            door._wall.size = new Vector3(5.4f, 5f, 0.6f);
            door._sign = Kit.Group(root, "Sinal", new Vector3(0f, 5.1f, -1.2f)).gameObject.AddComponent<Light>();
            door._sign.range = 9f; door._sign.shadows = LightShadows.None;
            return door;
        }

        void Update()
        {
            if (Aberta != _was)
            {
                _was = Aberta;
                Sfx.At(transform.position + Vector3.up * 2f, _castle ? ProceduralAudio.Gate() : ProceduralAudio.Door(), 0.9f, 60f, _castle ? 1f : 0.6f);
                if (!Aberta) Fx.Dust(transform.position, Vector3.up, new Color(0.6f, 0.5f, 0.45f, 0.5f), 12, 0.8f, 2f);
            }
            _open = Mathf.MoveTowards(_open, Aberta ? 1f : 0f, Time.deltaTime * (Aberta ? 1.1f : 3.4f));
            _gate.localPosition = Vector3.up * Mathf.SmoothStep(0f, 4.35f, _open);
            _wall.enabled = !Aberta;
            _sign.color = Aberta ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.25f, 0.15f);
            _sign.intensity = 14f + Mathf.Sin(Time.time * 4f) * 4f;
        }
    }
}
