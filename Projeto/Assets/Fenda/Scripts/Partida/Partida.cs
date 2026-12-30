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
    public enum Fase : byte { Lobby, Roleta, Conversa, Caminho, Luta, Recompensa, Votacao, Loja, Fim }

    /// <summary>A run: o host conduz salas, ondas, recompensas, votação e fim; todos recebem o estado pela rede.</summary>
    public sealed partial class Partida : NetworkBehaviour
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
        /// <summary>Dificuldade: 0 normal, 1 difícil, 2 pesadelo.</summary>
        public readonly NetworkVariable<byte> Perigo = new NetworkVariable<byte>();
        /// <summary>Quantas vezes o grupo já fechou os três mundos e resolveu ir mais fundo.</summary>
        public readonly NetworkVariable<byte> Fundo = new NetworkVariable<byte>();
        public readonly NetworkVariable<Evento> Evento = new NetworkVariable<Evento>();
        public readonly NetworkVariable<Desafio> Desafio = new NetworkVariable<Desafio>();
        /// <summary>O número do desafio (segundos, pancadas, combo) e se já acabou: 0 valendo, 1 cumprido, 2 perdido.</summary>
        public readonly NetworkVariable<int> DesafioConta = new NetworkVariable<int>();
        public readonly NetworkVariable<byte> DesafioFim = new NetworkVariable<byte>();
        /// <summary>Onde está o altar maldito. Zero: não tem.</summary>
        public readonly NetworkVariable<Vector3> Altar = new NetworkVariable<Vector3>();
        public readonly NetworkVariable<float> AltarCarga = new NetworkVariable<float>();
        /// <summary>A sala atual ou a próxima foi amaldiçoada no altar.</summary>
        public readonly NetworkVariable<bool> Maldita = new NetworkVariable<bool>();

        // O que as telas leem.
        public Melhoria[] MinhaOferta { get; private set; }
        public Bencao[] Bencoes { get; private set; }
        public int[] Votos { get; private set; } = new int[3];
        public int MeuVoto { get; set; } = -1;
        public int Escolhida { get; private set; } = -1;
        /// <summary>A votação atual é fechar a Fenda ou ir mais fundo.</summary>
        public bool Decidindo { get; private set; }
        /// <summary>O mercador: cartas (255 é vendida) e preços. As posições 3 e 4 são a cura e a troca.</summary>
        public byte[] LojaCartas { get; private set; }
        public int[] LojaPrecos { get; private set; }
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
        public bool Correndo => Fase.Value >= Fenda.Fase.Caminho && Fase.Value <= Fenda.Fase.Loja;

        float _frozenUntil;
        readonly List<(float At, Action Do)> _later = new List<(float, Action)>();

        void Awake() => Atual = this;

        public override void OnNetworkSpawn()
        {
            Atual = this;
            Bencaos.OnValueChanged += (_, _) => { foreach (Jogador p in Jogador.Todos) p.Recalcular(); };
            Portas.OnValueChanged += (_, now) => Mundo.Abrir(now);
            Abertos.OnValueChanged += (before, now) => Conquistas.Abriu(before, now);
            Lados.OnValueChanged += (_, now) => Mundo.Escolher(now);
            Fase.OnValueChanged += OnFase;
            Evento.OnValueChanged += (_, now) => Mundo.Apagar(now == Fenda.Evento.Apagao);
            Altar.OnValueChanged += (_, now) => AltarMaldito.Mostrar(now);
            DesafioFim.OnValueChanged += (_, now) => { if (now == 1) { Hud.Avisar("DESAFIO CUMPRIDO", "Cacos na mão.", Ui.Good); Sfx.Flat(ProceduralAudio.Win(), 0.45f); if (Correndo) Conquistas.Desafio(); } };
            if (IsServer) Perigo.Value = (byte)Mathf.Clamp(int.TryParse(Config.Argument("-perigo"), out int hard) ? hard : Config.Current.danger, 0, 2);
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
                versao = Application.version, mundo = Mathf.Clamp(Mundo.Qual, 1, Mundo.Mundos), sala = Mathf.Max(0, Sala.Value) + 1, venceu = won, tempo = Mathf.RoundToInt(Tempo.Value), abates = p.Abates.Value,
                jogadores = Jogador.Todos.Count, data = DateTime.Now.ToString("dd/MM/yyyy"), fundo = Fundo.Value, perigo = Perigo.Value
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
            if (NetworkManager.LocalClientId == who) { Meu = r; if (!DeTeste.Value) Conquistas.Run(r); }
            if (!DeTeste.Value || Config.Flag("-rankingteste")) Guarda(r);
        }

        /// <summary>O host vai fechar a sala no meio da run: ninguém perde os pontos.</summary>
        public void Desistir() { if (IsServer && Correndo) Registra(false); }

        public Vector3 LobbySpawn(int index) => new Vector3(-3f + index % 4 * 2f, 0.1f, -8f);

        public Vector3 PontoSeguro()
        {
            if (Mundo.Qual <= 0) return LobbySpawn(OwnerIndex());
            if (Sala.Value < 0 || Sala.Value >= Mundo.Salas.Count) return new Vector3(0f, 0.1f, 4f);
            return Fase.Value == Fenda.Fase.Caminho ? Sala.Value > 0 ? Mundo.Salas[Sala.Value - 1].Centro + Vector3.up * 3f : new Vector3(0f, 0.1f, 4f) : SalaAtual.Entrada;
        }

        static int OwnerIndex() => Jogador.Local != null ? Mathf.Max(0, Jogador.Todos.IndexOf(Jogador.Local)) : 0;

        /// <summary>Faz depois, no tempo do jogo. Some quando o mundo troca.</summary>
        public void Depois(float seconds, Action action) => _later.Add((Time.time + seconds, action));

        void Update()
        {
            if (!IsSpawned) return;
            float now = Time.time;
            Cacos.Tick(Time.deltaTime);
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
            if (now == Fenda.Fase.Loja) Mercador.Montar(Sala.Value >= 0 && Sala.Value < Mundo.Salas.Count ? Mundo.Salas[Sala.Value] : null);
            else if (before == Fenda.Fase.Loja) Mercador.Sair();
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
            Mercador.Sair();
            Mundo.Montar(world, seed);
            Mundo.Abrir(0);
            Conquistas.Entrou(world, Fundo.Value);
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
            Decidindo = false;
            Menu.Recapture();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void DecisaoRpc()
        {
            Votos = new int[3];
            MeuVoto = Escolhida = -1;
            Decidindo = true;
            Conquistas.Fechou();
            Menu.Recapture();
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LojaRpc(byte[] cards, int[] prices, RpcParams to)
        {
            LojaCartas = cards; LojaPrecos = prices;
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
            if (Fase.Value == Fenda.Fase.Luta) ServerSala();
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
            ServerRaiva();
            ServerPocas();
            ServerEmpurrar();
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
            Bencaos.Value = 0; Duplas.Value = 0; Tempo.Value = 0f; _rewards = 0; _xp = 0f; MostraXp(); Fundo.Value = 0; LimparSala(); Maldita.Value = false; _lastEvent = Fenda.Evento.Nenhum; Vitoria.Value = false; Restantes.Value = 0;
            DeTeste.Value = Jogador.Todos.Exists(p => p.Imortal);
            _cleared = 0; _threatExtra = 0f; Raiva.Value = 0f;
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
            for (_world = world; ; _world++, room = 0)
            {
                Fundo.Value = (byte)Mathf.Min(99, (_world - 1) / Mundo.Mundos);
                int theme = Tema(_world);
                yield return Entrar(theme);
                for (int r = room; r <= Mundo.SalasPorMundo; r++)
                {
                    bool boss = r == Mundo.SalasPorMundo;
                    if (r == room && room > 0) foreach (Jogador p in Jogador.Todos) p.TeleportRpc(Mundo.Salas[r].Entrada + Vector3.back * 6f + Vector3.right * (Jogador.Todos.IndexOf(p) - 1.5f), 0f);
                    yield return Caminhar(r);
                    Rota road = Mundo.Salas[r].Rota;
                    bool cursed = Maldita.Value, relic = cursed || r == SalaDoMini || road == Rota.Cacada;
                    SortearSala(r, boss);
                    Fase.Value = Fenda.Fase.Luta;
                    _fell.Clear();
                    float since = Time.time;
                    foreach (Jogador p in Jogador.Todos) p.Sofrido = 0f;
                    Inimigo.MedidaMortos = Inimigo.MedidaGolpes = 0; Inimigo.MedidaTempo = 0f;
                    if (boss) yield return Chefe(theme);
                    else yield return Lutar(theme, r);
                    foreach (Jogador p in Jogador.Todos) Debug.Log($"[MEDIDA] mundo {_world} sala {r + 1} {Rotas.Nome[(int)road]} {(cursed ? "maldita " : "")}{Evento.Value} {p.Classe}: {Time.time - since:0} s, levou {p.Sofrido:0.0} vidas de {p.Ficha.MaxHp:0}, ameaça {Raiva.Value:0.0}, inimigo aguenta {Inimigo.MedidaGolpes / Mathf.Max(1f, Inimigo.MedidaMortos):0.0} golpes e {Inimigo.MedidaTempo / Mathf.Max(1f, Inimigo.MedidaMortos):0.0} s ({Inimigo.MedidaMortos} mortos), {_rewards} níveis, dano x{p.Ficha.Damage:0.00}");
                    FecharDesafio();
                    foreach (Jogador p in Jogador.Todos)
                    {
                        p.ServerPontos((boss ? Pontuacao.Chefe(_world) : Pontuacao.Sala(_cleared)) + (_fell.Contains(p) ? 0 : Pontuacao.SemCair));
                        p.ServerCacos(boss ? 60 : 8);
                    }
                    _cleared++;
                    if (boss) ServerXp(1f);
                    LimparSala();
                    Maldita.Value = false;
                    yield return new WaitForSeconds(boss ? 3.2f : 0.7f);
                    Engenho.LimparTudo();
                    if (boss && theme == Mundo.Mundos)
                    {
                        foreach (Jogador p in Jogador.Todos) p.ServerPontos(Pontuacao.Vitoria + (_world == Mundo.Mundos ? Pontuacao.Pressa(Tempo.Value) : 0));
                        yield return Decidir();
                        if (!_deeper) { Terminar(true); yield break; }
                    }
                    else if (boss) yield return Votar();
                    else
                    {
                        ServerXp(XpDaSala(road) + (DesafioFim.Value == 1 ? 0.2f : 0f) + (cursed ? 0.3f : 0f));
                        if (SubiuDeNivel()) { yield return Premiar(p => Ofertar(p, _rewards), true); MostraXp(); }
                    }
                    if (road == Rota.Arsenal) yield return Premiar(OfertarExtra, false);
                    if (relic) yield return Premiar(OfertarReliquias, false);
                    foreach (Jogador p in Jogador.Todos) if (!p.Vivo) p.ServerRevive(0.5f); else p.ServerHeal(p.Ficha.MaxHp * (boss ? 1f : (Fundo.Value > 0 ? 0.12f : 0.2f) + (road == Rota.Calma ? 0.35f : 0f)));
                    if (r == 2 || r == 5) yield return Mercar();
                    else if (!boss && (r > 0 || _world > 1) && Random.value < 0.5f) Altar.Value = PontoDoAltar(r);
                }
            }
        }

        public const int SalaDoMini = 3;
        static int Tema(int world) => (world - 1) % Mundo.Mundos + 1;

        // ---------- o que muda de sala para sala ----------

        Evento _lastEvent;
        float _nextMeteor, _roomSince;
        int _goal;

        void SortearSala(int r, bool boss)
        {
            Altar.Value = Vector3.zero;
            _roomSince = Time.time;
            foreach (Jogador p in Jogador.Todos) p.Neve = 0;
            Evento now = Fenda.Evento.Nenhum;
            if (!boss && r >= 1 && Random.value < 0.38f + 0.15f * Fundo.Value)
                do now = (Evento)Random.Range(1, (int)Fenda.Evento.Total); while (now == _lastEvent);
            if (int.TryParse(Config.Argument("-evento"), out int forced)) now = (Evento)forced;
            if (now != Fenda.Evento.Nenhum) _lastEvent = now;
            Evento.Value = now;
            Desafio dare = boss || r == 0 || r == SalaDoMini || Random.value < 0.35f ? Fenda.Desafio.Nenhum : (Desafio)Random.Range(1, (int)Fenda.Desafio.Total);
            int crowd = Jogador.Todos.Count;
            _goal = dare switch { Fenda.Desafio.Rapido => 52 + r * 9 + (Tema(_world) >= 2 ? 16 : 0), Fenda.Desafio.SemDano => 2 + crowd * 2, Fenda.Desafio.Combo => 5 + Mathf.Min(4, r), _ => 3 + r / 2 + crowd };
            DesafioConta.Value = _goal;
            DesafioFim.Value = 0;
            Desafio.Value = dare;
            string line = now != Fenda.Evento.Nenhum ? Eventos.Texto[(int)now] : Maldita.Value ? "A Fenda ouviu. Agora aguenta." : "";
            if (now != Fenda.Evento.Nenhum || Maldita.Value) AvisoRpc(new FixedString128Bytes(now != Fenda.Evento.Nenhum ? Eventos.Nome[(int)now] : "SALA MALDITA"), new FixedString128Bytes(line));
        }

        void LimparSala()
        {
            Evento.Value = Fenda.Evento.Nenhum;
            Desafio.Value = Fenda.Desafio.Nenhum;
            Altar.Value = Vector3.zero;
            AltarCarga.Value = 0f;
        }

        void Perde() { if (DesafioFim.Value == 0) DesafioFim.Value = 2; }

        /// <summary>Roda durante a luta: relógio do desafio e pedras caindo.</summary>
        void ServerSala()
        {
            if (Desafio.Value == Fenda.Desafio.Rapido && DesafioFim.Value == 0)
            {
                int left = Mathf.CeilToInt(_goal - (Time.time - _roomSince));
                if (left != DesafioConta.Value) DesafioConta.Value = Mathf.Max(0, left);
                if (left <= 0) Perde();
            }
            else if (Desafio.Value == Fenda.Desafio.Combo && DesafioFim.Value == 0)
                foreach (Jogador p in Jogador.Todos) if (p.Combo.Value >= _goal) { Cumpre(); break; }
            if (Evento.Value != Fenda.Evento.Meteoros || Time.time < _nextMeteor) return;
            _nextMeteor = Time.time + Random.Range(0.7f, 1.3f) / (1f + 0.25f * (Jogador.Todos.Count - 1));
            Jogador near = Jogador.Todos[Random.Range(0, Jogador.Todos.Count)];
            Vector2 off = Random.insideUnitCircle * 6f;
            Vector3 at = Mundo.NoChao(near.transform.position + new Vector3(off.x, 0f, off.y));
            const float seconds = 1.3f, radius = 2.7f;
            MeteoroRpc(at, radius, seconds);
            float damage = 15f * Perigos.Dano[Perigo.Value] * Ameaca.Dano(Raiva.Value * 0.7f), hurt = 70f * Ameaca.Vida(_world);
            Depois(seconds, () =>
            {
                // A pedra não escolhe lado: machuca inimigo também.
                Combate.Explodir(null, at, radius, hurt, FxKind.Bomb);
                foreach (Jogador p in Jogador.Todos.ToArray()) if (Vector3.Distance(p.transform.position, at) < radius + 0.3f) p.ServerHit(damage, at, null, true);
            });
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MeteoroRpc(Vector3 at, float radius, float seconds)
        {
            Fx.Warn(at, radius, seconds, new Color(1f, 0.5f, 0.15f));
            QuedaDeBomba.Criar(at + new Vector3(5f, 24f, 7f), at, seconds, new Color(1f, 0.5f, 0.15f), 0.6f, false);
        }

        void Cumpre()
        {
            if (DesafioFim.Value != 0) return;
            DesafioFim.Value = 1;
            foreach (Jogador p in Jogador.Todos) { p.ServerCacos(25 + 5 * Mathf.Min(6, _world)); p.ServerPontos(400); }
        }

        void FecharDesafio()
        {
            if (Desafio.Value == Fenda.Desafio.Nenhum || DesafioFim.Value != 0) return;
            if (Desafio.Value is Fenda.Desafio.Rapido or Fenda.Desafio.SemDano) Cumpre(); else Perde();
        }

        public void ServerApanhou(Jogador p)
        {
            if (Desafio.Value != Fenda.Desafio.SemDano || DesafioFim.Value != 0) return;
            DesafioConta.Value = Mathf.Max(0, DesafioConta.Value - 1);
            if (DesafioConta.Value == 0) Perde();
        }

        static Vector3 PontoDoAltar(int r)
        {
            Sala room = Mundo.Salas[r];
            for (int i = 0; i < 40; i++)
            {
                var at = new Vector3(room.X + Random.Range(-0.4f, 0.4f) * (room.Largura - 6f), 0.1f, room.Z0 + Random.Range(room.Comprimento * 0.35f, room.Comprimento - 5f));
                if (NavMesh.SamplePosition(at, out NavMeshHit hit, 1f, NavMesh.AllAreas) && hit.position.y < 0.6f && !Physics.CheckSphere(hit.position + Vector3.up * 1.1f, 0.8f, Camadas.Solido) && Alcanca(hit.position, room.Entrada)) return hit.position;
            }
            return Vector3.zero;
        }

        /// <summary>Segurar o botão de usar perto do altar: a próxima sala vem pior e paga com uma relíquia.</summary>
        void ServerAltar()
        {
            if (Altar.Value == Vector3.zero || Maldita.Value) return;
            Jogador who = Jogador.Todos.Find(p => p.Vivo && p.Has(Pose.Usando) && Vector3.Distance(p.transform.position, Altar.Value) < 3.2f);
            float now = Mathf.Clamp01(AltarCarga.Value + Time.deltaTime * (who != null ? 0.8f : -1.5f));
            if (now != AltarCarga.Value) AltarCarga.Value = now;
            if (now < 1f) return;
            Maldita.Value = true;
            FxRpc(FxKind.HeadBoom, Altar.Value + Vector3.up, default, 3f);
            Altar.Value = Vector3.zero;
            AltarCarga.Value = 0f;
            AvisoRpc(new FixedString128Bytes("PACTO FEITO"), new FixedString128Bytes("A próxima sala vem pior. Quem sobreviver leva uma relíquia."));
        }

        public void ServerDestravar(Jogador p)
        {
            if (!Correndo || !p.Vivo || Sala.Value < 0 || Sala.Value >= Mundo.Salas.Count) return;
            Debug.Log($"[RUN] destravado de {p.transform.position}, sala {Sala.Value + 1}");
            // Na porta de uma bifurcação, volta para a encruzilhada: quem escolhe o lado é o grupo.
            p.TeleportRpc(Fase.Value == Fenda.Fase.Caminho && SalaAtual.Outra != null ? new Vector3(0f, 0.1f, SalaAtual.Z0 - 8f) : SalaAtual.Entrada, 0f);
        }

        // ---------- mercador ----------

        sealed class Banca { public Melhoria[] Cartas = new Melhoria[3]; public bool[] Vendida = new bool[3]; public int Trocas; }
        readonly Dictionary<ulong, Banca> _stalls = new Dictionary<ulong, Banca>();

        float Inflacao => 1.25f * (1f + 0.35f * (_world - 1));
        int Preco(Melhoria m) => Mathf.RoundToInt((Dados.EhReliquia(m) ? 130f : m is Melhoria.ForcaDoCaminho or Melhoria.AlcanceDoCaminho ? 85f : 65f) * Inflacao);

        void Arrumar(Jogador p, Banca stall)
        {
            stall.Vendida = new bool[3];
            List<Melhoria> relics = Dados.ReliquiasNovas(p.Ficha);
            stall.Cartas[0] = relics.Count > 0 ? relics[0] : Dados.Gerais[Random.Range(0, Dados.Gerais.Length)];
            stall.Cartas[1] = Dados.Gerais[Random.Range(0, Dados.Gerais.Length)];
            do stall.Cartas[2] = p.Ficha.Path >= 0 && Random.value < 0.5f ? (Random.value < 0.5f ? Melhoria.ForcaDoCaminho : Melhoria.AlcanceDoCaminho) : Dados.Gerais[Random.Range(0, Dados.Gerais.Length)]; while (stall.Cartas[2] == stall.Cartas[1]);
        }

        int[] Precos(Banca stall) => new[] { Preco(stall.Cartas[0]), Preco(stall.Cartas[1]), Preco(stall.Cartas[2]), Mathf.RoundToInt(35f * Inflacao), Mathf.RoundToInt(15f * Inflacao * (1 + stall.Trocas)) };

        void MandarBanca(Jogador p, Banca stall)
        {
            var cards = new byte[3];
            for (int i = 0; i < 3; i++) cards[i] = stall.Vendida[i] ? (byte)255 : (byte)stall.Cartas[i];
            LojaRpc(cards, Precos(stall), RpcTarget.Single(p.OwnerClientId, RpcTargetUse.Temp));
        }

        IEnumerator Mercar()
        {
            _stalls.Clear();
            foreach (Jogador p in Jogador.Todos)
            {
                var stall = new Banca();
                Arrumar(p, stall);
                _stalls[p.OwnerClientId] = stall;
                MandarBanca(p, stall);
                p.Escolhendo.Value = true;
            }
            Fase.Value = Fenda.Fase.Loja;
            float until = Time.time + 75f;
            Prazo.Value = 75f;
            while (Jogador.Todos.Exists(p => p.Escolhendo.Value))
            {
                if (Time.time > until) foreach (Jogador p in Jogador.Todos) p.Escolhendo.Value = false;
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
        }

        public void ServerCompra(Jogador p, int slot)
        {
            if (Fase.Value != Fenda.Fase.Loja || !p.Escolhendo.Value || !_stalls.TryGetValue(p.OwnerClientId, out Banca stall)) return;
            if (slot >= 5) { p.Escolhendo.Value = false; return; }
            if (slot < 0 || slot < 3 && stall.Vendida[slot]) return;
            int price = Precos(stall)[slot];
            if (p.Cacos.Value < price || slot == 3 && (!p.Vivo || p.Hp.Value >= p.Ficha.MaxHp)) return;
            p.Cacos.Value -= price;
            if (slot == 3) { p.ServerHeal(p.Ficha.MaxHp * 0.45f); FxRpc(FxKind.Heal, p.Peito, default, 1f); }
            else if (slot == 4) { stall.Trocas++; Arrumar(p, stall); }
            else { stall.Vendida[slot] = true; ServerDar(p, stall.Cartas[slot]); }
            Debug.Log($"[RUN] {p.Classe} comprou {(slot == 3 ? "cura" : slot == 4 ? "troca" : stall.Cartas[slot].ToString())} por {price}, sobraram {p.Cacos.Value} cacos");
            MandarBanca(p, stall);
        }

        // ---------- fechar ou ir mais fundo ----------

        bool _deeper;

        IEnumerator Decidir()
        {
            _votes.Clear();
            DecisaoRpc();
            Fase.Value = Fenda.Fase.Votacao;
            _deciding = true;
            float until = Time.time + 40f;
            Prazo.Value = 40f;
            while (Time.time < until && _votes.Count < Jogador.Todos.Count) yield return null;
            _deciding = false;
            int[] tally = Tally();
            _deeper = tally[1] > tally[0]; // empate fecha: ninguém é arrastado
            VotosRpc(tally[0], tally[1], 0, _deeper ? 1 : 0);
            Debug.Log($"[RUN] decisão: {(_deeper ? "ir mais fundo" : "fechar a Fenda")} ({tally[0]} a {tally[1]})");
            yield return new WaitForSeconds(2.2f);
        }
        bool _deciding;

        readonly HashSet<Jogador> _fell = new HashSet<Jogador>();
        int _cleared;

        IEnumerator Entrar(int world)
        {
            LimparInimigos();
            LimparSala();
            ZerarRumos();
            _acid.Clear();
            Portas.Value = 0;
            Sala.Value = -1;
            Fase.Value = Fenda.Fase.Caminho;
            foreach (Jogador p in Jogador.Todos) p.CoracaoGasto = false;
            MundoRpc(world, int.TryParse(Config.Argument("-semente"), out int seed) ? seed : Random.Range(1, int.MaxValue));
            for (int i = 0; i < Jogador.Todos.Count; i++) Jogador.Todos[i].TeleportRpc(new Vector3(-2.4f + i * 1.6f, 0.1f, 4f + i % 2), 0f);
            yield return new WaitForSeconds(0.7f);
            AvisoRpc(new FixedString128Bytes(Mundo.Nome), new FixedString128Bytes(Fundo.Value > 0 ? $"Mais fundo {Fundo.Value}: tudo aqui ficou mais forte" : "Mundo " + world));
            foreach (Jogador p in Jogador.Todos) if (Random.value < 0.6f || Jogador.Todos.Count == 1) FalaRpc(p, "mundo " + world);
            yield return new WaitForSeconds(0.8f);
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
            // Do segundo mundo em diante a arma já está forte: cada sala repete a primeira onda no fim.
            Sala room = Mundo.Salas[r];
            Rota road = room.Rota;
            int own = waves.GetLength(0), count = own + (_world > 1 && road != Rota.Calma ? 1 : 0), players = Mathf.Max(1, Jogador.Todos.Count);
            Ondas.Value = (byte)count;
            Bicho[] kinds = Tipos(world);
            bool mini = r == SalaDoMini, invasion = Evento.Value == Fenda.Evento.Invasao;
            // Na segunda volta em diante os mundos vazam uns nos outros.
            float mixed = invasion ? 0.6f : Fundo.Value > 0 ? 0.4f : 0f;
            if (mini) Ondas.Value++;
            _elitesLeft = road == Rota.Cacada ? 99 : 1 + r / 2 + (_world - 1) * 2 + (Maldita.Value ? 2 : 0) + players / 2;
            float more = (1f + 0.5f * (players - 1)) * (1f + Mathf.Min(0.8f, Raiva.Value * 0.01f + (Fundo.Value > 0 ? 0.15f : 0f))) * 1.15f * road switch { Rota.Horda => 1.6f, Rota.Cacada => 0.75f, Rota.Calma => 0.6f, _ => 1f };
            int Count(int w, int k)
            {
                // Kamikazes a partir da segunda sala; suporte a partir da terceira, uma vez por sala.
                if (k == 3) return r == 0 && _world == 1 ? 0 : Mathf.RoundToInt((w == 0 ? 1 : 2) * more);
                if (k == 4) return (r >= 2 || _world > 1) && w == Mathf.Min(1, count - 1) ? 1 + (Fundo.Value > 0 ? 1 : 0) : 0;
                float n = waves[w % own, k] * (k == 2 && world == 1 ? (more + 1f) * 0.5f : more);
                if (world == 2) n = k == 0 ? n * 0.7f : k == 2 ? n * 3f + (w == 1 ? 2f : 0f) : n;
                else if (world == 3) n = k == 0 ? n * 0.8f : k == 2 ? n * 1.6f + (w == 1 ? 1f : 0f) : n;
                return Mathf.RoundToInt(n);
            }
            int later = 0;
            for (int w = 0; w < count; w++) for (int k = 0; k < 5; k++) later += Count(w, k);
            for (int w = 0; w < count; w++)
            {
                Onda.Value = (byte)(w + 1);
                var queue = new List<Bicho>();
                for (int k = 0; k < 5; k++) for (int i = 0; i < Count(w, k); i++) queue.Add(Random.value < mixed ? DoOutroMundo(kinds[k]) : kinds[k]);
                for (int i = 0; i < queue.Count; i++) { int j = Random.Range(i, queue.Count); (queue[i], queue[j]) = (queue[j], queue[i]); }
                while (queue.Count > 0 || _spawning > 0 || InimigosVivos > (w == count - 1 ? 0 : 1))
                {
                    if (queue.Count > 0 && InimigosVivos + _spawning < Mathf.Min(24, 10 + players * 2 + (int)(Raiva.Value / 6f)))
                    {
                        ServerNasce(queue[0], Ponto(room), SortearElite(queue[0], r));
                        queue.RemoveAt(0);
                        later--;
                    }
                    Restantes.Value = later + _spawning + InimigosVivos;
                    if (queue.Count == 0 && _spawning == 0 && InimigosVivos <= 4) Desencalhar(room);
                    yield return new WaitForSeconds(0.14f);
                }
            }
            if (mini)
            {
                Onda.Value = Ondas.Value;
                Vector3 at = Ponto(room);
                Bicho kind = MiniDe(world);
                AvisoRpc(new FixedString128Bytes(Inimigo.Tabela[(int)kind].Nome.ToUpper()), new FixedString128Bytes(FalaDoMini[world]));
                FxRpc(FxKind.Rift, at + Vector3.up, Vector3.up, 2.5f);
                yield return new WaitForSeconds(0.9f);
                ServerNasce(kind, at);
                while (_spawning > 0 || InimigosVivos > 0) { Restantes.Value = _spawning + InimigosVivos; yield return new WaitForSeconds(0.14f); }
            }
            Restantes.Value = 0;
            FxRpc(FxKind.Rift, room.Centro, default, 1f);
        }

        static readonly string[] FalaDoMini = { "", "Ele perdeu as chaves. Desconta em vocês.", "O ponto fraco é a caldeira, nas costas.", "Esta fenda é pequena demais para vocês dois." };
        static readonly string[] FalaDoChefe = { "", "Ele perdeu a cabeça. Literalmente.", "Mire nas juntas que brilham.", "Os olhos e o ferrão doem mais. Olhe para o chão." };

        int _elitesLeft;

        /// <summary>O mesmo papel, só que de outro mundo.</summary>
        static Bicho DoOutroMundo(Bicho b)
        {
            for (int theme = 1; theme <= Mundo.Mundos; theme++)
            {
                int role = Array.IndexOf(Tipos(theme), b);
                if (role >= 0) return Tipos((theme + Random.Range(0, 2)) % Mundo.Mundos + 1)[role];
            }
            return b;
        }

        Elite SortearElite(Bicho kind, int r)
        {
            if (kind is Bicho.Barril or Bicho.Mina or Bicho.Dinamiteiro or Bicho.Espectro or Bicho.Antena or Bicho.Totem || _elitesLeft <= 0) return Elite.Nenhum;
            float chance = Mathf.Min(0.55f, (_world == 1 && r == 0 ? 0f : 0.04f + 0.012f * Raiva.Value) + 0.05f * Perigo.Value + (Maldita.Value ? 0.25f : 0f));
            if (RotaAtual == Rota.Cacada) chance = 0.85f;
            if (Config.Flag("-elites")) chance = 1f;
            if (Random.value > chance) return Elite.Nenhum;
            _elitesLeft--;
            return UmElite(kind);
        }

        int _spawning;

        /// <summary>Abre uma fendinha e, logo depois, o inimigo sai dela.</summary>
        public void ServerNasce(Bicho kind, Vector3 at, Elite elite = Elite.Nenhum)
        {
            at = NavMesh.SamplePosition(at, out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : at;
            FxRpc(Mundo.Qual == 2 ? FxKind.MachineSpawn : FxKind.Spawn, at, Vector3.up, 1f);
            _spawning++;
            StartCoroutine(Born(kind, at, elite));
        }

        /// <summary>Peso do mundo, da profundidade, da dificuldade e da maldição.</summary>
        float VidaVezes => Ameaca.Vida(_world) * Perigos.Vida[Perigo.Value] * (Maldita.Value ? 1.3f : 1f);
        float DanoVezes => (Fundo.Value > 0 ? 1.3f : 1f) * Ameaca.Dano(Raiva.Value) * Perigos.Dano[Perigo.Value] * (Maldita.Value ? 1.15f : 1f);

        IEnumerator Born(Bicho kind, Vector3 at, Elite elite)
        {
            yield return new WaitForSeconds(0.75f);
            _spawning--;
            if (Fase.Value != Fenda.Fase.Luta) yield break;
            int players = Mathf.Max(1, Jogador.Todos.Count);
            bool mini = kind is Bicho.Carcereiro or Bicho.Compactador or Bicho.Xerife;
            float hp = VidaVezes * (1f + (mini ? 0.75f : 0.3f) * (players - 1)) * (1f + Mathf.Max(0, Sala.Value) * 0.09f);
            Inimigo.Criar(kind, at, hp, DanoVezes * (1f + 0.08f * (players - 1)), elite);
        }

        static bool Alcanca(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(to, out NavMeshHit b, 3f, NavMesh.AllAreas) && NavMesh.CalculatePath(from, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Ninguém se fere há muito tempo com poucos inimigos restando: traz os perdidos para perto.</summary>
        void Desencalhar(Sala room)
        {
            foreach (Inimigo e in Inimigo.Todos.ToArray())
            {
                if (e.Grande || !e.Vivo || Time.time - Mathf.Max(e.UltimoGolpe, e.Nasceu) < 22f) continue;
                Vector3 to = Ponto(room);
                Debug.Log($"[RUN] {e.Kind} encalhado em {e.transform.position}, movido para {to}");
                FxRpc(FxKind.Spawn, to, Vector3.up, 1f);
                e.Mover(to);
            }
        }

        static Vector3 Ponto(Sala room)
        {
            for (int i = 0; i < 40; i++)
            {
                var at = new Vector3(room.X + Random.Range(-0.5f, 0.5f) * (room.Largura - 4f), 0.1f, room.Z0 + Random.Range(4f, room.Comprimento - 3f));
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) || hit.position.y > 0.6f) continue;
                bool near = false;
                // Nem em cima de alguém, nem do outro lado de uma sala enorme.
                float close = float.MaxValue;
                foreach (Jogador p in Jogador.Todos) if (p.Vivo) close = Mathf.Min(close, Vector3.Distance(p.transform.position, hit.position));
                near = close < (i < 25 ? 10f : 5f) || i < 25 && close > 30f && close < float.MaxValue;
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
            // Nos ciclos seguintes o chefe acompanha o que o grupo ficou forte.
            float hp = (world switch { 1 => 1.75f, 2 => 2.5f, _ => 3.3f }) * (Fundo.Value > 0 ? Ameaca.Vida(_world) / Ameaca.Vida(world) * 0.65f : 1f);
            Inimigo boss = Inimigo.Criar(ChefeDe(world), at, hp * Perigos.Vida[Perigo.Value] * (1f + 0.8f * (players - 1)), Ameaca.Dano(Mathf.Min(Raiva.Value, 36f) * 0.6f + Mathf.Max(0f, Raiva.Value - 36f) * 0.3f) * 0.95f * (1f + 0.1f * (players - 1)) * Perigos.Dano[Perigo.Value]);
            Debug.Log($"[RUN] chefe {boss.Kind} vida {boss.MaxHp:0}");
            AvisoRpc(new FixedString128Bytes(boss.Dados.Nome.ToUpper()), new FixedString128Bytes(FalaDoChefe[world]));
            FxRpc(world == 2 ? FxKind.MachineSpawn : FxKind.Spawn, at, Vector3.up, 4f);
            if (Jogador.Todos.Count > 0) FalaRpc(Jogador.Todos[Random.Range(0, Jogador.Todos.Count)], "chefe " + boss.Dados.Fala);
            bool helped = Fundo.Value == 0;
            while (boss != null && boss.IsSpawned)
            {
                Restantes.Value = InimigosVivos;
                if (!helped && boss.Vivo && boss.Hp.Value < boss.MaxHp * 0.5f)
                {
                    // Do segundo ciclo em diante, ninguém luta sozinho.
                    helped = true;
                    Bicho friend = MiniDe(Random.Range(1, Mundo.Mundos + 1));
                    AvisoRpc(new FixedString128Bytes("ELE CHAMOU REFORÇO"), new FixedString128Bytes(Inimigo.Tabela[(int)friend].Nome));
                    ServerNasce(friend, Ponto(room));
                }
                yield return new WaitForSeconds(0.1f);
            }
            foreach (Inimigo e in Inimigo.Todos.ToArray()) if (e.Vivo) e.Damage(99999f, null, e.Centro, Vector3.up, false, false);
            Restantes.Value = 0;
        }

        public void ServerMorreu(Inimigo e, Jogador by, bool weak)
        {
            int value = e.Chefe ? 0 : e.MiniChefe ? 45 : e.Kind switch { Bicho.Brutamontes => 7, Bicho.Espectro or Bicho.Antena or Bicho.Totem => 6, Bicho.Tatu => 4, Bicho.Barril or Bicho.Mina or Bicho.Dinamiteiro => 1, _ => 2 };
            if (e.Elite != Elite.Nenhum) value = value * 2 + 3;
            if (Evento.Value == Fenda.Evento.Frenesi) value *= 2;
            if (RotaAtual == Rota.Horda) value *= 2;
            if (value > 0)
            {
                foreach (Jogador p in Jogador.Todos) p.ServerCacos(value);
                FxRpc(FxKind.Cacos, e.Centro, default, value);
            }
            if (weak && Desafio.Value == Fenda.Desafio.PontoFraco && DesafioFim.Value == 0)
            {
                DesafioConta.Value = Mathf.Max(0, DesafioConta.Value - 1);
                if (DesafioConta.Value == 0) Cumpre();
            }
            if (!e.Bomba && e.Elite != Elite.Explosivo) return;
            // Kamikaze machuca os dois lados na hora; o elite explosivo avisa antes.
            Vector3 at = Mundo.NoChao(e.transform.position) + Vector3.up * 0.4f;
            bool bomb = e.Bomba;
            float radius = bomb ? Kamikaze.Raio : 3.4f, damage = (bomb ? Inimigo.Tabela[(int)e.Kind].Damage : 20f) * e.DanoVezes, hurt = (bomb ? 105f : 60f) * VidaVezes, wait = bomb ? 0.06f : 0.9f;
            if (!bomb) AvisoAreaRpc(at, radius, wait);
            Depois(wait, () =>
            {
                Combate.Explodir(by, at, radius + (bomb ? 0.8f : 0f), hurt, FxKind.Explosion, true);
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    float d = Vector3.Distance(p.Peito, at);
                    if (d < radius) p.ServerHit(damage * Mathf.Lerp(1f, 0.45f, d / radius), at, null, true, (p.transform.position - at).normalized * 6f);
                }
            });
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void AvisoAreaRpc(Vector3 at, float radius, float seconds)
        {
            Fx.Warn(at - Vector3.up * 0.35f, radius, seconds, new Color(1f, 0.45f, 0.1f));
            Sfx.At(at, ProceduralAudio.Hiss(), 0.6f, 35f, 1.4f);
        }

        // ---------- recompensas ----------

        Melhoria[] OfertarReliquias(Jogador p)
        {
            List<Melhoria> all = Dados.ReliquiasNovas(p.Ficha);
            var offer = new Melhoria[3];
            for (int i = 0; i < 3; i++) offer[i] = i < all.Count ? all[i] : Dados.Gerais[Random.Range(0, Dados.Gerais.Length)];
            return offer;
        }

        IEnumerator Premiar(Func<Jogador, Melhoria[]> make, bool step)
        {
            _offers.Clear();
            foreach (Jogador p in Jogador.Todos)
            {
                Melhoria[] offer = make(p);
                if (step && offer.Length == 3 && p.Ficha.Tem(Melhoria.Dado))
                {
                    Melhoria more;
                    do more = Dados.Gerais[Random.Range(0, Dados.Gerais.Length)]; while (Array.IndexOf(offer, more) >= 0);
                    offer = new[] { offer[0], offer[1], offer[2], more };
                }
                _offers[p.OwnerClientId] = offer;
                p.Escolhendo.Value = true;
                OfertaRpc(Array.ConvertAll(offer, m => (byte)m), RpcTarget.Single(p.OwnerClientId, RpcTargetUse.Temp));
            }
            if (step) _rewards++;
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
            int limit = reward >= 5 ? 4 : reward >= 3 ? 3 : 2;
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
            if (Random.value < (f.Segunda < 0 ? 0.8f : f.SegundaNivel < 3 ? 0.3f : 0f)) second = f.Segunda >= 0 && Random.value < 0.6f ? (Melhoria)((int)Melhoria.SegundaA + f.Segunda) : (Melhoria)((int)Melhoria.SegundaA + Random.Range(0, 4));
            return new[] { climb ? Dados.CartaDoCaminho(f.Path) : force, second, Third() };
        }

        /// <summary>A carta que uma pessoa pegaria na recompensa de número i.</summary>
        public Melhoria CartaParaTeste(Jogador p, int i)
        {
            Melhoria[] offer = Ofertar(p, i);
            return offer[Dados.CaminhoDe(offer[0]) >= 0 || Random.value < 0.35f ? 0 : p.Ficha.Segunda < 0 && Dados.EhSegunda(offer[1]) ? 1 : Random.Range(0, 3)];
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
            if (Fase.Value != Fenda.Fase.Votacao || card < 0 || card > (_deciding ? 1 : 2)) return;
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
            Registra(won);
            LimparSala();
            Maldita.Value = false;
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
            Portas.Value = 0; Sala.Value = -1; Bencaos.Value = 0; Duplas.Value = 0; Restantes.Value = 0; Fundo.Value = 0; Raiva.Value = 0f;
            ZerarRumos();
            LimparSala();
            Maldita.Value = false;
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
            // Quem pula para longe pega a raiva que teria chegando a pé.
            _cleared = (world - 1) * (Mundo.SalasPorMundo + 1) + room;
            _rewards = Mathf.Max(_rewards, NiveisAte(_cleared)); _xp = 0f; MostraXp();
            _threatExtra = Mathf.Max(0f, _cleared * 0.5f - Tempo.Value / 120f);
            _run = StartCoroutine(Run(world, room));
        }

        public void DebugPular()
        {
            if (!Correndo) { DebugIr(1, 0); return; }
            int room = Mathf.Max(0, Sala.Value) + 1, world = Mathf.Max(1, _world);
            if (room > Mundo.SalasPorMundo) { room = 0; world++; }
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
                Chao.Veneno => new Color(0.2f, 0.75f, 0.08f, 0.4f), Chao.Cura => new Color(0.15f, 0.8f, 0.5f, 0.35f), Chao.Flechas => new Color(0.9f, 0.3f, 0.4f, 0.25f), Chao.Acido => new Color(0.6f, 1f, 0.05f, 0.55f), Chao.Roxo => new Color(0.6f, 0.15f, 1f, 0.5f), Chao.Choque => new Color(0.1f, 0.6f, 1f, 0.45f), _ => new Color(1f, 0.35f, 0.05f, 0.4f)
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
            else if (_kind == Chao.Acido) { Fx.Glow(at, Vector3.up * 1.1f, new Color(0.7f, 1f, 0.15f), 0.34f, 0.6f); if (Random.value < 0.3f) Fx.Burst(at, new Color(0.8f, 1f, 0.3f), 2, 1.6f, 0.12f, 0.4f); }
            else if (_kind == Chao.Roxo) { Fx.Glow(at, Vector3.up * 1.9f, new Color(0.65f, 0.25f, 1f), 0.42f, 0.55f); Fx.Glow(at, Vector3.up * 1.2f, new Color(1f, 0.6f, 1f), 0.18f, 0.4f); }
            else if (_kind == Chao.Choque)
            {
                Fx.Glow(at, Vector3.up * 0.8f, new Color(0.35f, 0.8f, 1f), 0.24f, 0.35f);
                if (Random.value < 0.4f) { Vector2 b = Random.insideUnitCircle * _radius; Fx.Zigzag(at, transform.position + new Vector3(b.x, 0.15f + Random.value * 0.5f, b.y), new Color(0.5f, 0.85f, 1f, 0.9f), 0.05f, 0.12f); }
            }
            else if (_kind == Chao.Veneno) { Fx.Glow(at, Vector3.up * 0.7f, Fx.Venom, 0.28f, 0.8f); Fx.Dust(at, Vector3.up, new Color(0.3f, 0.8f, 0.15f, 0.22f), 1, 1.1f, 0.6f); }
            else { Fx.Glow(at, Vector3.up * 1.7f, Fx.Fire, 0.42f, 0.5f); Fx.Glow(at, Vector3.up * 1.2f, new Color(1f, 0.8f, 0.3f), 0.2f, 0.4f); }
        }
    }
}
