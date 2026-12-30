using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Fenda
{
    public enum Fase : byte { Lobby, Roleta, Conversa, Caminho, Luta, Recompensa, Votacao, Fim }

    /// <summary>A run: o host conduz salas, ondas, recompensas, votação e fim; todos recebem o estado pela rede.</summary>
    public sealed class Partida : NetworkBehaviour
    {
        public static Partida Atual { get; private set; }

        [SerializeField] GameObject inimigoPrefab, engenhoPrefab;
        public GameObject InimigoPrefab => inimigoPrefab;
        public GameObject EngenhoPrefab => engenhoPrefab;

        public readonly NetworkVariable<Fase> Fase = new NetworkVariable<Fase>();
        public readonly NetworkVariable<int> Portas = new NetworkVariable<int>();
        public readonly NetworkVariable<sbyte> Sala = new NetworkVariable<sbyte>(-1);
        public readonly NetworkVariable<int> Restantes = new NetworkVariable<int>();
        public readonly NetworkVariable<byte> Onda = new NetworkVariable<byte>();
        public readonly NetworkVariable<byte> Ondas = new NetworkVariable<byte>();
        public readonly NetworkVariable<int> Bencaos = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Duplas = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> Vitoria = new NetworkVariable<bool>();
        public readonly NetworkVariable<float> Prazo = new NetworkVariable<float>();
        public readonly NetworkVariable<float> Tempo = new NetworkVariable<float>();
        /// <summary>Alguém usou o menu de testes: a run vale para brincar, mas não entra no ranking.</summary>
        public readonly NetworkVariable<bool> DeTeste = new NetworkVariable<bool>();

        // O que as telas leem.
        public Melhoria[] MinhaOferta { get; private set; }
        public Bencao[] Bencoes { get; private set; }
        public int[] Votos { get; private set; } = new int[3];
        public int MeuVoto { get; set; } = -1;
        public int Escolhida { get; private set; } = -1;
        public (ulong Id, Classe Classe)[] Sorteio { get; private set; }
        public float SorteioDesde { get; private set; }
        public string Aviso { get; private set; } = "";
        public string SubAviso { get; private set; } = "";
        public float AvisoDesde { get; private set; } = -10f;

        /// <summary>O resultado de cada um na run que acabou, na ordem dos pontos.</summary>
        public readonly List<Registro> Resultado = new List<Registro>();
        public Registro Meu { get; private set; }

        public const float GiroSegundos = 3.1f;
        public static int RunsTerminadas;

        public bool AcceptsPlayers => Fase.Value == Fenda.Fase.Lobby;
        public bool Congelado => Fase.Value == Fenda.Fase.Fim || Time.time < _frozenUntil;
        public int InimigosVivos => Inimigo.Todos.Count;
        public bool Correndo => Fase.Value >= Fenda.Fase.Caminho && Fase.Value <= Fenda.Fase.Votacao;

        float _frozenUntil;
        readonly List<(float At, Action Do)> _later = new List<(float, Action)>();

        void Awake() => Atual = this;

        public override void OnNetworkSpawn()
        {
            Atual = this;
            Bencaos.OnValueChanged += (_, _) => { foreach (Jogador p in Jogador.Todos) p.Recalcular(); };
            Portas.OnValueChanged += (_, now) => Mundo.Abrir(now);
            Fase.OnValueChanged += OnFase;
            Mundo.Montar(0, 0);
        }

        public override void OnNetworkDespawn()
        {
            // Quem sai no meio, ou perde o host, leva para casa o que já tinha feito.
            if (_draft != null && Resultado.Count == 0) Guarda(_draft);
            _draft = null;
            if (Atual == this) Atual = null;
        }

        Registro _draft;
        float _nextDraft;

        static bool ValeRanking => !Piloto.On || Config.Argument("-config") != null;
        static void Guarda(Registro r) { if (ValeRanking) Ranking.Registrar(r); }

        Registro Anota(Jogador p, bool won)
        {
            Ficha f = p.Ficha;
            return new Registro
            {
                id = System.Guid.NewGuid().ToString("N").Substring(0, 16), nome = p.Nome, classe = (int)p.Classe, caminho = f.Path, nivel = f.Level, pontos = p.Pontos.Value,
                mundo = Mathf.Clamp(Mundo.Qual, 1, 2), sala = Mathf.Max(0, Sala.Value) + 1, venceu = won, tempo = Mathf.RoundToInt(Tempo.Value), abates = p.Abates.Value,
                jogadores = Jogador.Todos.Count, data = DateTime.Now.ToString("dd/MM/yyyy")
            };
        }

        /// <summary>Só no host: fecha as contas e manda o resultado de cada um para todos.</summary>
        void Registra(bool won)
        {
            if (Resultado.Count > 0) return;
            foreach (Jogador p in Jogador.Todos)
                if (p.Classe != Classe.Nenhuma && p.Pontos.Value > 0) ResultadoRpc(p.OwnerClientId, JsonUtility.ToJson(Anota(p, won)));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ResultadoRpc(ulong who, string line)
        {
            Registro r = JsonUtility.FromJson<Registro>(line);
            Resultado.Add(r);
            Resultado.Sort((a, b) => b.pontos.CompareTo(a.pontos));
            if (NetworkManager.LocalClientId == who) Meu = r;
            if (!DeTeste.Value || Config.Flag("-rankingteste")) Guarda(r);
        }

        /// <summary>O host vai fechar a sala no meio da run: ninguém perde os pontos.</summary>
        public void Desistir() { if (IsServer && Correndo) Registra(false); }

        public Vector3 LobbySpawn(int index) => new Vector3(-3f + index % 4 * 2f, 0.1f, -8f);

        public Vector3 PontoSeguro()
        {
            if (Mundo.Qual <= 0) return LobbySpawn(OwnerIndex());
            if (Sala.Value < 0 || Sala.Value >= Mundo.Salas.Count) return new Vector3(0f, 0.1f, 4f);
            Sala room = Mundo.Salas[Sala.Value];
            return Fase.Value == Fenda.Fase.Caminho ? Sala.Value > 0 ? Mundo.Salas[Sala.Value - 1].Centro + Vector3.up * 3f : new Vector3(0f, 0.1f, 4f) : room.Entrada;
        }

        static int OwnerIndex() => Jogador.Local != null ? Mathf.Max(0, Jogador.Todos.IndexOf(Jogador.Local)) : 0;

        /// <summary>Faz depois, no tempo do jogo. Some quando o mundo troca.</summary>
        public void Depois(float seconds, Action action) => _later.Add((Time.time + seconds, action));

        void Update()
        {
            if (!IsSpawned) return;
            float now = Time.time;
            for (int i = 0; i < _later.Count; i++)
            {
                if (_later[i].At > now) continue;
                Action go = _later[i].Do;
                _later.RemoveAt(i--);
                go();
            }
            Ranking.Tick();
            if (IsServer) ServerStep();
            if (Time.unscaledTime < _nextDraft) return;
            _nextDraft = Time.unscaledTime + 1f;
            Jogador me = Jogador.Local;
            _draft = Correndo && !DeTeste.Value && me != null && me.Classe != Classe.Nenhuma && me.Pontos.Value > 0 ? Anota(me, false) : null;
        }

        void OnFase(Fase before, Fase now)
        {
            if (now == Fenda.Fase.Lobby && Jogador.Local != null) Jogador.Local.Pronto.Value = false;
            if (now == Fenda.Fase.Fim)
            {
                Sfx.Flat(Vitoria.Value ? ProceduralAudio.LevelMax() : ProceduralAudio.Fail(), 0.7f);
                RunsTerminadas++;
            }
            MeuVoto = -1;
            Menu.Recapture();
        }

        // ---------- mensagens para todos ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void FxRpc(FxKind kind, Vector3 a, Vector3 b, float s) => Fx.Play(kind, a, b, s);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void PocaRpc(Vector3 at, float radius, float seconds, Chao kind) => Poca.Criar(at, radius, seconds, kind);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void MissilRpc(Vector3 from, Vector3 to, float seconds) => QuedaDeBomba.Criar(from, to, seconds, new Color(1f, 0.5f, 0.2f), 0.22f, true);

        public void TiroInimigo(Inimigo by, TiroTipo kind, Vector3 from, Vector3 velocity, float damage) => TiroRpc(by, kind, from, velocity, damage);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void TiroRpc(NetworkBehaviourReference by, TiroTipo kind, Vector3 from, Vector3 velocity, float damage)
        {
            by.TryGet(out Inimigo e);
            TiroDoInimigo.Criar(e, kind, from, velocity, damage, IsServer);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MundoRpc(int world, int seed)
        {
            _later.Clear();
            Combate.Clear();
            Fx.Clear();
            foreach (Poca pool in FindObjectsByType<Poca>()) Destroy(pool.gameObject);
            Mundo.Montar(world, seed);
            Mundo.Abrir(0);
            _frozenUntil = Time.time + 0.4f;
            if (world > 0) Sfx.Flat(ProceduralAudio.Rift(), 0.7f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void AvisoRpc(FixedString128Bytes title, FixedString128Bytes text)
        {
            Aviso = title.ToString(); SubAviso = text.ToString(); AvisoDesde = Time.time;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RoletaRpc(ulong[] ids, byte[] classes)
        {
            Resultado.Clear();
            Meu = null;
            Sorteio = new (ulong, Classe)[ids.Length];
            for (int i = 0; i < ids.Length; i++) Sorteio[i] = (ids[i], (Classe)classes[i]);
            SorteioDesde = Time.time;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void OfertaRpc(byte[] cards, RpcParams to)
        {
            MinhaOferta = Array.ConvertAll(cards, c => (Melhoria)c);
            Menu.Recapture();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void VotacaoRpc(byte a, byte b, byte c)
        {
            Bencoes = new[] { (Bencao)a, (Bencao)b, (Bencao)c };
            Votos = new int[3];
            MeuVoto = Escolhida = -1;
            Menu.Recapture();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void VotosRpc(int a, int b, int c, int winner)
        {
            Votos = new[] { a, b, c };
            if (winner < 0) return;
            Escolhida = winner;
            Sfx.Flat(ProceduralAudio.Win(), 0.6f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MostrarFalaRpc(NetworkBehaviourReference who, FixedString512Bytes text)
        {
            if (who.TryGet(out Jogador p)) Falas.Mostrar(p, text.ToString());
        }

        /// <summary>Só no host: escolhe uma fala do evento e mostra para todos.</summary>
        public void FalaRpc(Jogador p, string evento)
        {
            if (p == null || p.Classe == Classe.Nenhuma || !Falas.PodeFalar(p, evento)) return;
            string text = Falas.Escolher(p.Classe, evento);
            if (text != null) MostrarFalaRpc(p, new FixedString512Bytes(text));
        }

        // ---------- só no host ----------

        readonly Dictionary<ulong, Melhoria[]> _offers = new Dictionary<ulong, Melhoria[]>();
        readonly Dictionary<ulong, int> _votes = new Dictionary<ulong, int>();
        float _loseAt = -1f, _allReady;
        int _rewards, _world;
        Coroutine _run;

        void ServerStep()
        {
            Combate.Tick();
            if (Fase.Value == Fenda.Fase.Lobby)
            {
                int wanted = int.TryParse(Config.Argument("-jogadores"), out int n) ? n : 1;
                bool all = Jogador.Todos.Count >= wanted;
                foreach (Jogador p in Jogador.Todos) all &= p.Pronto.Value;
                _allReady = all ? _allReady + Time.deltaTime : 0f;
                if (_allReady > 0.6f) { _allReady = 0f; _run = StartCoroutine(Inicio()); }
                return;
            }
            if (!Correndo) return;
            Tempo.Value += Time.deltaTime;
            bool alive = false, chance = false;
            foreach (Jogador p in Jogador.Todos)
            {
                alive |= p.Vivo;
                chance |= Jogador.Todos.Count == 1 && p.EstadoNet.Value == Estado.Caido && p.Chances.Value > 0;
            }
            // Entre salas ninguém perde: quem caiu volta quando a porta abrir.
            if (alive || chance || Fase.Value != Fenda.Fase.Luta) { _loseAt = -1f; return; }
            if (_loseAt < 0f) _loseAt = Time.time + 1.6f;
            else if (Time.time > _loseAt) Terminar(false);
        }

        IEnumerator Inicio()
        {
            Fase.Value = Fenda.Fase.Roleta;
            var classes = new List<Classe> { Classe.Pistoleiro, Classe.Cavaleiro, Classe.Soldado, Classe.Cacadora };
            for (int i = 0; i < 4; i++) { int j = Random.Range(i, 4); (classes[i], classes[j]) = (classes[j], classes[i]); }
            string forced = Config.Argument("-classes"); // testes: ex. -classes 01
            if (forced != null) for (int i = 0; i < forced.Length && i < 4; i++) { Classe want = (Classe)(forced[i] - '0'); classes.Remove(want); classes.Insert(i, want); }
            Jogador[] players = Jogador.Todos.ToArray();
            var ids = new ulong[players.Length];
            var bytes = new byte[players.Length];
            for (int i = 0; i < players.Length; i++) { ids[i] = players[i].OwnerClientId; bytes[i] = (byte)classes[i]; }
            Bencaos.Value = 0; Duplas.Value = 0; Tempo.Value = 0f; _rewards = 0; Vitoria.Value = false; Restantes.Value = 0;
            DeTeste.Value = Jogador.Todos.Exists(p => p.Imortal);
            _cleared = 0;
            RoletaRpc(ids, bytes);
            for (int i = 0; i < players.Length; i++)
            {
                yield return new WaitForSeconds(GiroSegundos);
                if (players[i] != null && players[i].IsSpawned) players[i].ServerPrepare((Classe)bytes[i]);
            }
            yield return new WaitForSeconds(0.8f);
            Fase.Value = Fenda.Fase.Conversa;
            // Papo entre as classes antes de partir.
            float until = Time.time + (Jogador.Todos.Count > 1 ? 9f : 4f);
            Prazo.Value = until - Time.time;
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; Time.time < until; i++)
            {
                if (Jogador.Todos.Count > 1)
                {
                    Jogador a = Jogador.Todos[i % Jogador.Todos.Count], b = Jogador.Todos[(i + 1) % Jogador.Todos.Count];
                    string text = a.Classe != Classe.Nenhuma && b.Classe != Classe.Nenhuma ? Falas.Escolher(a.Classe, "com " + Dados.Chave[(int)b.Classe]) : null;
                    if (text != null) MostrarFalaRpc(a, new FixedString512Bytes(text));
                }
                yield return new WaitForSeconds(2.4f);
            }
            _run = StartCoroutine(Run(1, 0));
        }

        IEnumerator Run(int world, int room)
        {
            for (_world = world; _world <= 2; _world++, room = 0)
            {
                yield return Entrar(_world);
                for (int r = room; r <= Mundo.SalasPorMundo; r++)
                {
                    bool boss = r == Mundo.SalasPorMundo;
                    if (r == room && room > 0) foreach (Jogador p in Jogador.Todos) p.TeleportRpc(Mundo.Salas[r].Entrada + Vector3.back * 6f + Vector3.right * (Jogador.Todos.IndexOf(p) - 1.5f), 0f);
                    yield return Caminhar(r);
                    Fase.Value = Fenda.Fase.Luta;
                    _fell.Clear();
                    if (boss) yield return Chefe(_world);
                    else yield return Lutar(_world, r);
                    foreach (Jogador p in Jogador.Todos) p.ServerPontos((boss ? Pontuacao.Chefe(_world) : Pontuacao.Sala(_cleared)) + (_fell.Contains(p) ? 0 : Pontuacao.SemCair));
                    _cleared++;
                    yield return new WaitForSeconds(boss ? 3.2f : 0.7f);
                    Engenho.LimparTudo();
                    if (boss && _world == 2) { Terminar(true); yield break; }
                    if (boss) yield return Votar();
                    else yield return Premiar();
                    foreach (Jogador p in Jogador.Todos) if (!p.Vivo) p.ServerRevive(0.5f); else p.ServerHeal(p.Ficha.MaxHp * (boss ? 1f : 0.2f));
                }
            }
        }

        readonly HashSet<Jogador> _fell = new HashSet<Jogador>();
        int _cleared;

        IEnumerator Entrar(int world)
        {
            LimparInimigos();
            Portas.Value = 0;
            Sala.Value = -1;
            Fase.Value = Fenda.Fase.Caminho;
            MundoRpc(world, int.TryParse(Config.Argument("-semente"), out int seed) ? seed : Random.Range(1, int.MaxValue));
            for (int i = 0; i < Jogador.Todos.Count; i++) Jogador.Todos[i].TeleportRpc(new Vector3(-2.4f + i * 1.6f, 0.1f, 4f + i % 2), 0f);
            yield return new WaitForSeconds(0.7f);
            AvisoRpc(new FixedString128Bytes(Mundo.Nome), new FixedString128Bytes("Mundo " + world));
            foreach (Jogador p in Jogador.Todos) if (Random.value < 0.6f || Jogador.Todos.Count == 1) FalaRpc(p, "mundo " + world);
            yield return new WaitForSeconds(0.8f);
        }

        IEnumerator Caminhar(int r)
        {
            Fase.Value = Fenda.Fase.Caminho;
            Sala.Value = (sbyte)r;
            Restantes.Value = 0;
            Portas.Value = 1 << r;
            Sala room = Mundo.Salas[r];
            float first = -1f;
            while (true)
            {
                yield return null;
                int inside = 0, alive = 0;
                foreach (Jogador p in Jogador.Todos) { if (!p.Vivo) continue; alive++; if (room.Dentro(p.transform.position, 2.4f)) inside++; }
                if (alive == 0) continue;
                if (inside == alive) break;
                if (inside > 0 && first < 0f) { first = Time.time; Prazo.Value = 30f; }
                if (first < 0f || Time.time < first + 30f) continue;
                // Alguém ficou enrolando: puxa para dentro.
                foreach (Jogador p in Jogador.Todos) if (p.Vivo && !room.Dentro(p.transform.position, 2.4f)) p.TeleportRpc(room.Entrada, 0f);
                yield return new WaitForSeconds(0.6f);
            }
            Portas.Value = 0;
            AvisoRpc(new FixedString128Bytes(room.Nome), new FixedString128Bytes(r < Mundo.SalasPorMundo ? $"Sala {r + 1} de {Mundo.SalasPorMundo}" : "Chefe"));
            yield return new WaitForSeconds(1f);
        }

        // Composição de cada onda: comuns, atiradores, especiais.
        static readonly int[][,] Lutas =
        {
            new[,] { { 4, 0, 0 }, { 3, 2, 0 } },
            new[,] { { 4, 1, 0 }, { 3, 2, 0 } },
            new[,] { { 4, 1, 0 }, { 3, 2, 0 }, { 4, 1, 0 } },
            new[,] { { 3, 1, 1 }, { 5, 2, 0 } },
            new[,] { { 4, 2, 0 }, { 3, 1, 1 }, { 5, 2, 0 } },
            new[,] { { 6, 3, 0 }, { 4, 2, 1 }, { 4, 1, 1 } },
            new[,] { { 5, 2, 1 }, { 4, 3, 1 }, { 6, 2, 2 } }
        };

        IEnumerator Lutar(int world, int r)
        {
            int[,] waves = Lutas[r];
            // Na Cidade a arma já está forte: cada sala repete a primeira onda no fim.
            int own = waves.GetLength(0), count = own + (world == 2 ? 1 : 0), players = Mathf.Max(1, Jogador.Todos.Count);
            Ondas.Value = (byte)count;
            Bicho[] kinds = world == 1 ? new[] { Bicho.Esqueleto, Bicho.Besteiro, Bicho.Brutamontes } : new[] { Bicho.Robo, Bicho.Drone, Bicho.Cao };
            float more = 1f + 0.5f * (players - 1);
            int Count(int w, int k)
            {
                float n = waves[w % own, k] * (k == 2 && world == 1 ? 1f + 0.34f * (players - 1) : more);
                if (world == 2) n = k == 0 ? n * 0.7f : k == 2 ? n * 3f + (w == 1 ? 2f : 0f) : n;
                return Mathf.RoundToInt(n);
            }
            int later = 0;
            for (int w = 0; w < count; w++) for (int k = 0; k < 3; k++) later += Count(w, k);
            for (int w = 0; w < count; w++)
            {
                Onda.Value = (byte)(w + 1);
                var queue = new List<Bicho>();
                for (int k = 0; k < 3; k++) for (int i = 0; i < Count(w, k); i++) queue.Add(kinds[k]);
                for (int i = 0; i < queue.Count; i++) { int j = Random.Range(i, queue.Count); (queue[i], queue[j]) = (queue[j], queue[i]); }
                while (queue.Count > 0 || _spawning > 0 || InimigosVivos > (w == count - 1 ? 0 : 1))
                {
                    if (queue.Count > 0 && InimigosVivos + _spawning < 9 + players * 2)
                    {
                        ServerNasce(queue[0], Ponto(r));
                        queue.RemoveAt(0);
                        later--;
                    }
                    Restantes.Value = later + _spawning + InimigosVivos;
                    if (queue.Count == 0 && _spawning == 0 && InimigosVivos <= 4) Desencalhar(r);
                    yield return new WaitForSeconds(0.14f);
                }
            }
            Restantes.Value = 0;
            FxRpc(FxKind.Rift, Mundo.Salas[r].Centro, default, 1f);
        }

        int _spawning;

        /// <summary>Abre uma fendinha e, logo depois, o inimigo sai dela.</summary>
        public void ServerNasce(Bicho kind, Vector3 at)
        {
            at = NavMesh.SamplePosition(at, out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : at;
            FxRpc(Mundo.Qual == 2 ? FxKind.MachineSpawn : FxKind.Spawn, at, Vector3.up, 1f);
            _spawning++;
            StartCoroutine(Born(kind, at));
        }

        IEnumerator Born(Bicho kind, Vector3 at)
        {
            yield return new WaitForSeconds(0.75f);
            _spawning--;
            if (Fase.Value != Fenda.Fase.Luta) yield break;
            int players = Mathf.Max(1, Jogador.Todos.Count);
            float hp = (_world == 2 ? 2f : 1f) * (1f + 0.3f * (players - 1)) * (1f + Mathf.Max(0, Sala.Value) * 0.09f);
            Inimigo.Criar(kind, at, hp, (_world == 2 ? 1.3f : 1f) * (1f + 0.08f * (players - 1)));
        }

        static bool Alcanca(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(to, out NavMeshHit b, 3f, NavMesh.AllAreas) && NavMesh.CalculatePath(from, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Ninguém se fere há muito tempo com poucos inimigos restando: traz os perdidos para perto.</summary>
        void Desencalhar(int r)
        {
            foreach (Inimigo e in Inimigo.Todos.ToArray())
            {
                if (e.Chefe || !e.Vivo || Time.time - Mathf.Max(e.UltimoGolpe, e.Nasceu) < 22f) continue;
                Vector3 to = Ponto(r);
                Debug.Log($"[RUN] {e.Kind} encalhado em {e.transform.position}, movido para {to}");
                FxRpc(FxKind.Spawn, to, Vector3.up, 1f);
                e.Mover(to);
            }
        }

        static Vector3 Ponto(int r)
        {
            Sala room = Mundo.Salas[r];
            for (int i = 0; i < 40; i++)
            {
                var at = new Vector3(Random.Range(-0.5f, 0.5f) * (room.Largura - 4f), 0.1f, room.Z0 + Random.Range(4f, room.Comprimento - 3f));
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) || hit.position.y > 0.6f) continue;
                bool near = false;
                foreach (Jogador p in Jogador.Todos) near |= p.Vivo && Vector3.Distance(p.transform.position, hit.position) < (i < 25 ? 9f : 5f);
                if (!near && Alcanca(hit.position, room.Entrada)) return hit.position;
            }
            return room.Centro + Vector3.forward * room.Comprimento * 0.3f;
        }

        IEnumerator Chefe(int world)
        {
            Sala room = Mundo.Salas[Mundo.SalasPorMundo];
            Vector3 at = room.Centro + Vector3.forward * 9f;
            Onda.Value = Ondas.Value = 0;
            FxRpc(FxKind.Rift, at, Vector3.up, 3f);
            yield return new WaitForSeconds(1.4f);
            int players = Mathf.Max(1, Jogador.Todos.Count);
            Inimigo boss = Inimigo.Criar(world == 1 ? Bicho.Rei : Bicho.Guindaste, at, (world == 1 ? 1.25f : 1.4f) * (1f + 0.8f * (players - 1)), 1f + 0.1f * (players - 1));
            Debug.Log($"[RUN] chefe {boss.Kind} vida {boss.MaxHp:0}");
            AvisoRpc(new FixedString128Bytes(boss.Dados.Nome.ToUpper()), new FixedString128Bytes(world == 1 ? "Ele perdeu a cabeça. Literalmente." : "Mire nas juntas que brilham."));
            FxRpc(world == 1 ? FxKind.Spawn : FxKind.MachineSpawn, at, Vector3.up, 4f);
            if (Jogador.Todos.Count > 0) FalaRpc(Jogador.Todos[Random.Range(0, Jogador.Todos.Count)], "chefe " + boss.Dados.Fala);
            while (boss != null && boss.IsSpawned) { Restantes.Value = InimigosVivos; yield return new WaitForSeconds(0.1f); }
            foreach (Inimigo e in Inimigo.Todos.ToArray()) if (e.Vivo) e.Damage(99999f, null, e.Centro, Vector3.up, false, false);
            Restantes.Value = 0;
        }

        public void ServerMorreu(Inimigo e) { }

        // ---------- recompensas ----------

        IEnumerator Premiar()
        {
            _offers.Clear();
            foreach (Jogador p in Jogador.Todos)
            {
                Melhoria[] offer = Ofertar(p, _rewards);
                _offers[p.OwnerClientId] = offer;
                p.Escolhendo.Value = true;
                OfertaRpc(Array.ConvertAll(offer, m => (byte)m), RpcTarget.Single(p.OwnerClientId, RpcTargetUse.Temp));
            }
            _rewards++;
            Fase.Value = Fenda.Fase.Recompensa;
            float until = Time.time + 60f;
            Prazo.Value = 60f;
            while (Jogador.Todos.Exists(p => p.Escolhendo.Value))
            {
                if (Time.time > until) foreach (Jogador p in Jogador.Todos.ToArray()) if (p.Escolhendo.Value) ServerEscolha(p, 0);
                yield return null;
            }
            yield return new WaitForSeconds(0.35f);
        }

        /// <summary>
        /// A primeira escolha mostra os quatro caminhos. Depois, uma carta é o próximo nível até o máximo; outra é habilidade da tecla F ou reforço do caminho;
        /// a terceira é geral ou de dupla.
        /// </summary>
        Melhoria[] Ofertar(Jogador p, int reward)
        {
            Ficha f = p.Ficha;
            if (f.Path < 0) return new[] { Melhoria.CaminhoA, Melhoria.CaminhoB, Melhoria.CaminhoC, Melhoria.ArmaNova };
            int limit = reward >= 6 ? 4 : reward >= 3 ? 3 : 2;
            bool climb = f.Level < limit;
            Melhoria force = Melhoria.ForcaDoCaminho, reach = Melhoria.AlcanceDoCaminho;
            if (Random.value < 0.5f) (force, reach) = (reach, force);
            Melhoria Third()
            {
                Melhoria duo = p.Classe switch
                {
                    Classe.Pistoleiro => Melhoria.DuplaMarca, Classe.Soldado => Melhoria.DuplaArmadilha,
                    Classe.Cacadora => Tem(Classe.Cavaleiro) && (Duplas.Value & 1 << (int)Melhoria.DuplaFogo) == 0 ? Melhoria.DuplaFogo : Melhoria.DuplaArmadilha,
                    _ => Tem(Classe.Pistoleiro) && (Duplas.Value & 1 << (int)Melhoria.DuplaMarca) == 0 ? Melhoria.DuplaMarca : Melhoria.DuplaFogo
                };
                bool possible = (Duplas.Value & 1 << (int)duo) == 0 && duo switch
                {
                    Melhoria.DuplaMarca => Tem(Classe.Pistoleiro) && Tem(Classe.Cavaleiro),
                    Melhoria.DuplaArmadilha => Tem(Classe.Soldado) && Tem(Classe.Cacadora),
                    _ => Tem(Classe.Cavaleiro) && Tem(Classe.Cacadora)
                };
                if (possible && (reward >= 2 || Random.value < 0.5f)) return duo;
                return Dados.Gerais[Random.Range(0, Dados.Gerais.Length)];
            }
            // Sem habilidade secundária ela aparece logo; depois volta de vez em quando para ficar mais forte.
            Melhoria second = climb ? force : reach;
            if (Random.value < (f.Segunda < 0 ? 0.8f : f.SegundaNivel < 3 ? 0.3f : 0f)) second = Random.value < 0.5f ? Melhoria.SegundaA : Melhoria.SegundaB;
            return new[] { climb ? Dados.CartaDoCaminho(f.Path) : force, second, Third() };
        }

        static bool Tem(Classe c) => Jogador.Todos.Exists(p => p.Classe == c);

        public void ServerEscolha(Jogador p, int card)
        {
            if (!p.Escolhendo.Value || !_offers.TryGetValue(p.OwnerClientId, out Melhoria[] offer)) return;
            Melhoria pick = offer[Mathf.Clamp(card, 0, offer.Length - 1)];
            p.Escolhendo.Value = false;
            ServerDar(p, pick);
        }

        public void ServerDar(Jogador p, Melhoria pick)
        {
            if (Dados.EhDupla(pick)) Duplas.Value |= 1 << (int)pick;
            int before = p.Ficha.Level;
            p.ServerPick(pick);
            Debug.Log($"[RUN] {p.Classe} pegou {pick}, caminho {p.Ficha.Path} nível {p.Ficha.Level}");
            if (p.Ficha.Level == 4 && before == 3) FalaRpc(p, "nivel4");
        }

        IEnumerator Votar()
        {
            var all = new List<Bencao>();
            for (int i = 0; i < (int)Bencao.Total; i++) all.Add((Bencao)i);
            for (int i = 0; i < 3; i++) { int j = Random.Range(i, all.Count); (all[i], all[j]) = (all[j], all[i]); }
            _votes.Clear();
            VotacaoRpc((byte)all[0], (byte)all[1], (byte)all[2]);
            Fase.Value = Fenda.Fase.Votacao;
            float until = Time.time + 25f;
            Prazo.Value = 25f;
            while (Time.time < until && _votes.Count < Jogador.Todos.Count) yield return null;
            int[] tally = Tally();
            int top = Mathf.Max(tally[0], Mathf.Max(tally[1], tally[2]));
            var tied = new List<int>();
            for (int i = 0; i < 3; i++) if (tally[i] == top) tied.Add(i);
            int winner = tied[Random.Range(0, tied.Count)]; // empate vai no sorteio
            VotosRpc(tally[0], tally[1], tally[2], winner);
            yield return new WaitForSeconds(2.4f);
            Bencaos.Value |= 1 << (int)all[winner];
            foreach (Jogador p in Jogador.Todos)
            {
                p.Recalcular();
                if (all[winner] == Bencao.Casca && p.Vivo) p.Hp.Value += 50f;
                if (all[winner] == Bencao.Anjo) p.Chances.Value++;
            }
            Debug.Log($"[RUN] bênção {all[winner]} com {top} voto(s), {tied.Count} empatada(s)");
        }

        int[] Tally() { var t = new int[3]; foreach (int v in _votes.Values) t[v]++; return t; }

        public void ServerVoto(Jogador p, int card)
        {
            if (Fase.Value != Fenda.Fase.Votacao || card < 0 || card > 2) return;
            _votes[p.OwnerClientId] = card;
            int[] t = Tally();
            VotosRpc(t[0], t[1], t[2], -1);
        }

        public void ServerCaiu(Jogador p)
        {
            Debug.Log($"[RUN] {p.Nome} agora está {p.EstadoNet.Value}");
            _fell.Add(p);
            if (p.EstadoNet.Value == Estado.Caido) FalaRpc(p, "cair");
        }

        // ---------- fim ----------

        void Terminar(bool won)
        {
            StopAllCoroutines();
            _spawning = 0;
            _loseAt = -1f;
            Vitoria.Value = won;
            if (won) foreach (Jogador p in Jogador.Todos) p.ServerPontos(Pontuacao.Vitoria + Pontuacao.Pressa(Tempo.Value));
            Registra(won);
            foreach (Jogador p in Jogador.Todos) p.Escolhendo.Value = false;
            LimparInimigos();
            Engenho.LimparTudo();
            Portas.Value = 0;
            Fase.Value = Fenda.Fase.Fim;
            Debug.Log($"[RUN] fim: {(won ? "VITÓRIA" : "DERROTA")} no mundo {Mundo.Qual}, sala {Sala.Value + 1}, {Tempo.Value:0} s");
        }

        void LimparInimigos()
        {
            foreach (Inimigo e in Inimigo.Todos.ToArray()) if (e != null && e.IsSpawned) e.NetworkObject.Despawn();
        }

        /// <summary>Outra run sem fechar o jogo: todos voltam para a sala de espera.</summary>
        public void ServerNovaRun()
        {
            if (!IsServer) return;
            StopAllCoroutines();
            _spawning = 0;
            LimparInimigos();
            Engenho.LimparTudo();
            Portas.Value = 0; Sala.Value = -1; Bencaos.Value = 0; Duplas.Value = 0; Restantes.Value = 0;
            MundoRpc(0, 0);
            for (int i = 0; i < Jogador.Todos.Count; i++)
            {
                Jogador p = Jogador.Todos[i];
                p.ServerPrepare(Classe.Nenhuma);
                p.TeleportRpc(LobbySpawn(i), 0f);
            }
            Fase.Value = Fenda.Fase.Lobby;
        }

        // ---------- menu de debug (F1) ----------

        public void DebugIr(int world, int room)
        {
            DeTeste.Value = true;
            StopAllCoroutines();
            _spawning = 0;
            LimparInimigos();
            Engenho.LimparTudo();
            foreach (Jogador p in Jogador.Todos)
            {
                p.Escolhendo.Value = false;
                if (p.Classe == Classe.Nenhuma) { for (int c = 0; c < 4; c++) if (!Tem((Classe)c)) { p.ServerPrepare((Classe)c); break; } }
                else if (!p.Vivo) p.ServerRevive(1f);
            }
            _run = StartCoroutine(Run(world, room));
        }

        public void DebugPular()
        {
            if (!Correndo) { DebugIr(1, 0); return; }
            int room = Mathf.Max(0, Sala.Value) + 1, world = Mathf.Max(1, Mundo.Qual);
            if (room > Mundo.SalasPorMundo) { room = 0; world++; }
            if (world > 2) { Terminar(true); return; }
            DebugIr(world, room);
        }

        public void DebugMatar() { DeTeste.Value = true; foreach (Inimigo e in Inimigo.Todos.ToArray()) if (e.Vivo) e.Damage(e.MaxHp * 10f, Jogador.Local, e.Centro, Vector3.up, false, false); }
    }

    /// <summary>Fogo, veneno, cura ou chuva de flechas no chão. Só visual: o dano é do host.</summary>
    public sealed class Poca : MonoBehaviour
    {
        float _until, _next, _radius;
        Chao _kind;
        Transform _disc;

        public static void Criar(Vector3 at, float radius, float seconds, Chao kind)
        {
            var pool = new GameObject("Poça").AddComponent<Poca>();
            pool.transform.position = Mundo.NoChao(at);
            pool._until = Time.time + seconds; pool._radius = radius; pool._kind = kind;
            pool._disc = Kit.Disc(pool.transform, Vector3.up * 0.02f, 1f, Mats.Add(kind switch
            {
                Chao.Veneno => new Color(0.2f, 0.75f, 0.08f, 0.4f), Chao.Cura => new Color(0.15f, 0.8f, 0.5f, 0.35f), Chao.Flechas => new Color(0.9f, 0.3f, 0.4f, 0.25f), _ => new Color(1f, 0.35f, 0.05f, 0.4f)
            }));
            Kit.NoShadow(pool.transform);
        }

        void Update()
        {
            float left = _until - Time.time;
            if (left <= 0f) { Destroy(gameObject); return; }
            _disc.localScale = Vector3.one * _radius * Mathf.Clamp01(left * 2f) * (1f + Mathf.Sin(Time.time * 6f) * 0.03f);
            if (Time.time < _next) return;
            _next = Time.time + (_kind == Chao.Flechas ? 0.03f : 0.12f / Mathf.Max(1f, _radius * 0.5f));
            Vector2 r = Random.insideUnitCircle * _radius;
            Vector3 at = transform.position + new Vector3(r.x, 0.1f, r.y);
            if (_kind == Chao.Flechas)
            {
                Fx.Line(at + new Vector3(0.7f, 7f, 0.3f), at, new Color(1f, 0.75f, 0.6f, 0.8f), 0.035f, 0.12f);
                if (Random.value < 0.35f) Fx.Dust(at, Vector3.up, new Color(0.7f, 0.65f, 0.6f, 0.3f), 1, 0.8f, 0.4f);
                if (Random.value < 0.2f) Sfx.At(at, ProceduralAudio.Swing(0), 0.25f, 25f, Random.Range(1.4f, 1.8f));
            }
            else if (_kind == Chao.Cura) { Fx.Glow(at, Vector3.up * 1.4f, new Color(0.3f, 1f, 0.6f), 0.24f, 0.9f); }
            else if (_kind == Chao.Veneno) { Fx.Glow(at, Vector3.up * 0.7f, Fx.Venom, 0.28f, 0.8f); Fx.Dust(at, Vector3.up, new Color(0.3f, 0.8f, 0.15f, 0.22f), 1, 1.1f, 0.6f); }
            else { Fx.Glow(at, Vector3.up * 1.7f, Fx.Fire, 0.42f, 0.5f); Fx.Glow(at, Vector3.up * 1.2f, new Color(1f, 0.8f, 0.3f), 0.2f, 0.4f); }
        }
    }
}
