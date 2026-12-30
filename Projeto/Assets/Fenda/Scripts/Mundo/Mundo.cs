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
        public float Z0, Largura, Comprimento;
        public Renderer[] Partes;
        public Light[] Luzes;
        public bool Ligada = true;
        public Vector3 Entrada => new Vector3(0f, 0.05f, Z0 + 3.2f);
        public Vector3 Centro => new Vector3(0f, 0f, Z0 + Comprimento * 0.5f);
        public bool Dentro(Vector3 p, float margin) => p.z > Z0 + margin && p.z < Z0 + Comprimento + 0.6f;
    }

    /// <summary>O cenário atual, igual em todos os computadores porque nasce da mesma semente.</summary>
    public static class Mundo
    {
        public const int SalasPorMundo = 7, Modelos = 9;
        public static int Qual { get; private set; } = -1;
        public static readonly List<Sala> Salas = new List<Sala>();
        static readonly List<Porta> Portas = new List<Porta>();
        static readonly List<Vector3> Chamas = new List<Vector3>();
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
        static int s_shown = -99;

        public static string Nome => Qual switch { 1 => "O CASTELO", 2 => "CIDADE DAS MÁQUINAS", _ => "A FENDA" };
        public static Surface Superficie => Qual == 2 ? Surface.Metal : Surface.Stone;
        public static string Piso
        {
            get
            {
                Sala here = Aqui(Jogador.Local != null ? Jogador.Local.transform.position : Vector3.zero);
                return here != null ? here.Piso : "pedra";
            }
        }

        static Sala Aqui(Vector3 p) => Salas.Find(s => p.z >= s.Z0 && p.z < s.Z0 + s.Comprimento);

        public static void Montar(int world, int seed)
        {
            Desmontar();
            Qual = world;
            s_root = new GameObject("Mundo " + world).transform;
            for (int layer = 0; layer < 32; layer++) Physics.IgnoreLayerCollision(Camadas.Solto, layer, layer != Camadas.Mundo && layer != Camadas.Solto);
            Sky(world);
            if (world == 0) Salas.Add(Construir.Espera(s_root));
            else
            {
                var random = new System.Random(seed);
                var order = new List<int>();
                for (int i = 0; i < Modelos; i++) order.Add(i);
                for (int i = 0; i < Modelos; i++) { int j = random.Next(i, Modelos); (order[i], order[j]) = (order[j], order[i]); }
                string fixedRooms = Config.Argument("-salas"); // para os testes: ex. -salas 0123
                float z = 14f;
                for (int i = 0; i < SalasPorMundo; i++)
                {
                    int kind = fixedRooms != null && fixedRooms.Length > i ? fixedRooms[i] - '0' : order[i];
                    Sala room = Construir.Fazer(s_root, world, kind, z, random);
                    Salas.Add(room);
                    z += room.Comprimento;
                }
                Salas.Add(Construir.Fazer(s_root, world, Construir.Arena, z, random));
                Construir.Antessala(s_root, world);
                for (int i = 0; i < Salas.Count; i++) Portas.Add(Porta.Criar(s_root, world, Salas[i].Z0, i));
                Construir.Horizonte(s_root, world, z + Salas[SalasPorMundo].Comprimento, random);
            }
            Physics.SyncTransforms();
            if (Partida.Atual != null && Partida.Atual.IsServer || Piloto.On) Navegar();
            s_shown = -99;
        }

        public static void Desmontar()
        {
            if (s_nav.valid) s_nav.Remove();
            if (s_root != null) { s_root.gameObject.SetActive(false); Object.Destroy(s_root.gameObject); }
            s_root = null;
            Salas.Clear(); Portas.Clear(); Chamas.Clear(); Tremem.Clear();
            Qual = -1;
        }

        static void Navegar()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(s_root, Camadas.Solido, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            // Porta não entra: ela abre e fecha sem refazer o mapa.
            sources.RemoveAll(s => s.component != null && s.component.gameObject.layer == Camadas.Porta);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(new Vector3(0f, 5f, 165f), new Vector3(90f, 40f, 390f)), Vector3.zero, Quaternion.identity);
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
            RenderSettings.skybox = Mats.Get(world switch { 1 => "ceu_castelo", 2 => "ceu_cidade", _ => "ceu_fenda" });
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
            if (world == 1) Set(new Color(1f, 0.66f, 0.36f), 2.4f, new Vector3(38f, -52f, 0f), new Color(0.5f, 0.42f, 0.45f), new Color(0.42f, 0.32f, 0.28f), new Color(0.22f, 0.16f, 0.14f), new Color(0.5f, 0.27f, 0.17f), 30f, 170f, new Color(1f, 0.97f, 0.92f), 0.25f);
            else if (world == 2) Set(new Color(0.45f, 0.6f, 1f), 1.5f, new Vector3(46f, 40f, 0f), new Color(0.28f, 0.32f, 0.55f), new Color(0.36f, 0.24f, 0.44f), new Color(0.16f, 0.1f, 0.2f), new Color(0.13f, 0.08f, 0.24f), 25f, 150f, new Color(0.97f, 0.97f, 1f), 0.35f);
            else Set(new Color(0.85f, 0.75f, 1f), 2.6f, new Vector3(50f, 30f, 0f), new Color(0.62f, 0.52f, 0.85f), new Color(0.5f, 0.38f, 0.6f), new Color(0.15f, 0.1f, 0.22f), new Color(0.11f, 0.05f, 0.2f), 30f, 120f, Color.white, 0.25f);
        }

        public static void AplicarClima(float hurt) => Config.Mood(s_filter, s_exposure - s_dark * 0.75f, hurt);

        public static void Abrir(int mask) { for (int i = 0; i < Portas.Count; i++) Portas[i].Aberta = (mask & 1 << i) != 0; }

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
            if (Qual > 0)
            {
                int here = Salas.FindIndex(s => eye.z >= s.Z0 && eye.z < s.Z0 + s.Comprimento);
                if (eye.z < Salas[0].Z0) here = -1;
                if (here != s_shown)
                {
                    s_shown = here;
                    for (int i = 0; i < Salas.Count; i++)
                    {
                        bool on = Mathf.Abs(i - here) <= 1;
                        Sala room = Salas[i];
                        if (on == room.Ligada) continue;
                        room.Ligada = on;
                        foreach (Renderer r in room.Partes) if (r != null) r.enabled = on;
                        foreach (Light l in room.Luzes) if (l != null) l.enabled = on;
                    }
                }
            }
            for (int i = 0; i < Tremem.Count; i++) if (Tremem[i] != null && Tremem[i].enabled) Tremem[i].intensity = 26f + Mathf.PerlinNoise(Time.time * 7f, i * 3.7f) * 16f;
            if (Time.time > s_nextFlame)
            {
                s_nextFlame = Time.time + 0.07f;
                foreach (Vector3 at in Chamas)
                {
                    if ((at - eye).sqrMagnitude > 900f) continue;
                    Fx.Glow(at + Random.insideUnitSphere * 0.06f, Vector3.up * Random.Range(0.8f, 1.7f), new Color(1f, 0.42f, 0.08f), 0.34f, 0.42f);
                    Fx.Glow(at, Vector3.up * 0.7f, new Color(1f, 0.8f, 0.3f), 0.2f, 0.28f);
                }
            }
            if (Time.time < s_nextEmber) return;
            s_nextEmber = Time.time + 0.09f;
            Color c = Qual == 1 ? new Color(1f, 0.5f, 0.15f) : Qual == 2 ? (Random.value < 0.5f ? new Color(1f, 0.2f, 0.6f) : new Color(0.2f, 0.7f, 1f)) : new Color(0.65f, 0.35f, 1f);
            Fx.Glow(eye + new Vector3(Random.Range(-13f, 13f), Random.Range(-1f, 6f), Random.Range(-13f, 13f)), new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.15f, 0.7f), Random.Range(-0.5f, 0.5f)), c, 0.05f, 3f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Qual = -1; Salas.Clear(); Portas.Clear(); Chamas.Clear(); Tremem.Clear(); s_root = null; s_sun = null; s_nav = default; }
    }

    /// <summary>Porta entre salas: grade no Castelo, barreira de luz na Cidade.</summary>
    public sealed class Porta : MonoBehaviour
    {
        public bool Aberta;
        Transform _gate;
        BoxCollider _wall;
        Light _sign;
        float _open;
        bool _was, _castle;

        public static Porta Criar(Transform parent, int world, float z, int index)
        {
            Transform root = Kit.Group(parent, "Porta " + index, new Vector3(0f, 0f, z));
            var door = root.gameObject.AddComponent<Porta>();
            door._castle = world == 1;
            door._gate = Kit.Group(root, "Folha");
            if (world == 1)
            {
                Material iron = Mats.Var("castelo_ferro", new Color(0.8f, 0.8f, 0.85f), 1f, 0.7f);
                for (int i = -4; i <= 4; i++) { Kit.Box(door._gate, new Vector3(i * 0.58f, 2.25f, 0f), new Vector3(0.12f, 4.5f, 0.12f), iron); Kit.Tube(door._gate, new Vector3(i * 0.58f, 0.02f, 0f), 0.07f, 0.24f, iron, new Vector3(180f, 0f, 0f), 0.05f, 4); }
                for (int i = 0; i < 4; i++) Kit.Box(door._gate, new Vector3(0f, 0.7f + i * 1.05f, 0f), new Vector3(5f, 0.13f, 0.15f), iron);
            }
            else
            {
                Material steel = Mats.Var("cidade_metal", new Color(0.7f, 0.72f, 0.85f), 0.7f);
                for (int i = 0; i < 6; i++) Kit.Box(door._gate, new Vector3(0f, 0.38f + i * 0.75f, 0f), new Vector3(5f, 0.68f, 0.24f), steel);
                Kit.Box(door._gate, new Vector3(0f, 2.3f, -0.15f), new Vector3(4.4f, 0.12f, 0.04f), Mats.Glow(new Color(1f, 0.15f, 0.45f), 3f));
            }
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
