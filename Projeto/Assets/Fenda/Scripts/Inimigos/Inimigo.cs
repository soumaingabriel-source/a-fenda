using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    public enum Bicho : byte { Esqueleto, Besteiro, Brutamontes, Rei, Robo, Drone, Cao, Guindaste, Barril, Mina, Espectro, Antena, Carcereiro, Compactador, Saqueador, Bandoleiro, Tatu, Dinamiteiro, Totem, Xerife, Escorpiao, Total }

    /// <summary>Parte do corpo que recebe golpe. As fracas valem mais.</summary>
    public sealed class Alvo : MonoBehaviour
    {
        public Inimigo Dono;
        public bool Fraco;
        public float Alcance = 0.3f;
    }

    [System.Flags]
    public enum Mal : byte { Sangue = 1, Veneno = 2, Fogo = 4, Marca = 8, Preso = 16, Tonto = 32, Furia = 64, Escudo = 128 }

    /// <summary>Um inimigo. O host pensa, anda e decide o dano; os outros computadores só desenham.</summary>
    public sealed class Inimigo : NetworkBehaviour
    {
        public readonly struct Info
        {
            public readonly string Nome, Fala;
            public readonly float Hp, Speed, Radius, Height, Damage;
            public Info(string nome, string fala, float hp, float speed, float radius, float height, float damage) { Nome = nome; Fala = fala; Hp = hp; Speed = speed; Radius = radius; Height = height; Damage = damage; }
        }

        public static readonly Info[] Tabela =
        {
            new Info("Esqueleto", "esqueleto", 78f, 5.4f, 0.4f, 1.8f, 13f),
            new Info("Besteiro", "besteiro", 60f, 4.3f, 0.4f, 1.8f, 16f),
            new Info("Brutamontes", "brutamontes", 340f, 3f, 0.7f, 2.5f, 34f),
            new Info("O Rei Sem Cabeça", "rei", 3600f, 4.4f, 0.95f, 3.2f, 30f),
            new Info("Robô de patrulha", "robo", 105f, 4.2f, 0.5f, 1.9f, 8f),
            new Info("Drone", "drone", 62f, 5.8f, 0.5f, 0.8f, 19f),
            new Info("Cão mecânico", "cao", 68f, 8.6f, 0.5f, 1f, 12f),
            new Info("O Guindaste", "guindaste", 8200f, 1.6f, 2.4f, 9f, 27f),
            new Info("Barril com pernas", "barril", 42f, 7.4f, 0.5f, 1.3f, 26f),
            new Info("Mina rolante", "mina", 46f, 8.2f, 0.5f, 1f, 24f),
            new Info("Espectro", "espectro", 95f, 3.6f, 0.45f, 2.1f, 11f),
            new Info("Antena", "antena", 90f, 3.4f, 0.45f, 2.4f, 9f),
            new Info("O Carcereiro", "carcereiro", 1300f, 3.9f, 0.9f, 3f, 26f),
            new Info("O Compactador", "compactador", 1500f, 3.2f, 1.5f, 2.8f, 22f),
            new Info("Saqueador", "saqueador", 105f, 5.9f, 0.45f, 1.85f, 12f),
            new Info("Bandoleiro", "bandoleiro", 80f, 4.6f, 0.4f, 1.8f, 9f),
            new Info("Tatu de sucata", "tatu", 230f, 5.2f, 0.75f, 1.4f, 18f),
            new Info("Galinha-bomba", "galinha", 42f, 8.4f, 0.45f, 1.1f, 23f),
            new Info("Totem", "totem", 110f, 3.4f, 0.45f, 2.3f, 9f),
            new Info("Xerife de Lata", "xerife", 1500f, 4.4f, 0.85f, 2.9f, 19f),
            new Info("O Escorpião", "escorpiao", 8600f, 3.6f, 2.2f, 3.2f, 24f)
        };

        public static readonly List<Inimigo> Todos = new List<Inimigo>();
        static readonly Dictionary<ulong, Inimigo> Ids = new Dictionary<ulong, Inimigo>();

        public readonly NetworkVariable<float> Hp = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<Mal> Males = new NetworkVariable<Mal>();
        float _maxHp = 1f, _damageScale = 1f;
        Bicho _kind;
        Elite _elite;
        public Elite Elite => _elite;
        public bool MiniChefe => _kind is Bicho.Carcereiro or Bicho.Compactador or Bicho.Xerife;
        /// <summary>Chefe ou minichefe: tem barra própria e não morre de truque.</summary>
        public bool Grande => Chefe || MiniChefe;
        /// <summary>Corre até você e explode.</summary>
        public bool Bomba => _kind is Bicho.Barril or Bicho.Mina or Bicho.Dinamiteiro;
        public bool Suporte => _kind is Bicho.Espectro or Bicho.Antena or Bicho.Totem;
        public float Escala => _elite == Elite.Gigante ? 1.4f : 1f;
        public string NomeInteiro => _elite == Elite.Nenhum ? Dados.Nome : Dados.Nome + " " + Elites.Nome[(int)_elite];

        public readonly List<Alvo> Zonas = new List<Alvo>();
        public Bicho Kind => _kind;
        public Info Dados => Tabela[(int)_kind];
        public bool Chefe => _kind is Bicho.Rei or Bicho.Guindaste or Bicho.Escorpiao;
        public float MaxHp => _maxHp;
        public float Raio => Dados.Radius * Escala;
        public bool Vivo => IsSpawned && !_dying && Hp.Value > 0f;
        public Vector3 Centro => transform.position + Vector3.up * (_kind == Bicho.Drone ? 0f : _kind == Bicho.Guindaste ? 3f : Dados.Height * 0.55f * Escala);
        public Vector3 Topo => transform.position + Vector3.up * (_kind == Bicho.Drone ? 0.6f : Dados.Height * Escala + 0.25f);
        public float DanoVezes => _damageScale;
        public float UltimoGolpe { get; private set; } = -10f;
        public float Nasceu { get; private set; }
        public CorpoInimigo Corpo { get; private set; }

        public bool Tem(Mal m) => (Males.Value & m) != 0;
        public bool Preso => Tem(Mal.Preso);
        public bool Marcado => Tem(Mal.Marca);
        public bool Sangrando => _bleedUntil > Time.time;
        public bool Envenenado => _poisonUntil > Time.time;
        public bool Queimando => _fireUntil > Time.time;

        bool _dying;
        Vector3 _lastPosition;
        float _speed;

        public static Inimigo Achar(ulong id) => Ids.TryGetValue(id, out Inimigo e) && e != null ? e : null;

        /// <summary>Só no host.</summary>
        public static Inimigo Criar(Bicho kind, Vector3 at, float hpScale, float damageScale, Elite elite = Elite.Nenhum)
        {
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 6f, NavMesh.AllAreas)) at = hit.position;
            Inimigo e = Instantiate(Partida.Atual.InimigoPrefab, at, Quaternion.Euler(0f, 180f, 0f)).GetComponent<Inimigo>();
            e._kind = kind;
            e._maxHp = Tabela[(int)kind].Hp * hpScale;
            e._damageScale = damageScale;
            e._elite = elite;
            if (elite != Elite.Nenhum) { e._maxHp *= elite == Elite.Gigante ? 3f : 2f; e._damageScale *= elite == Elite.Gigante ? 1.35f : 1.1f; }
            e.GetComponent<NetworkObject>().Spawn(true);
            return e;
        }

        protected override void OnSynchronize<T>(ref BufferSerializer<T> serializer)
        {
            serializer.SerializeValue(ref _kind);
            serializer.SerializeValue(ref _maxHp);
            serializer.SerializeValue(ref _elite);
            base.OnSynchronize(ref serializer);
        }

        public override void OnNetworkSpawn()
        {
            Nasceu = Time.time;
            Todos.Add(this);
            Ids[NetworkObjectId] = this;
            gameObject.layer = Camadas.Inimigo;
            _lastPosition = transform.position;
            Corpo = CorpoInimigo.Criar(this);
            Corpo.Vestir(_elite);
            if (Escala != 1f) transform.localScale = Vector3.one * Escala;
            if (!IsServer) return;
            _nextShock = Time.time + 3f;
            Hp.Value = _maxHp;
            Agent = gameObject.AddComponent<NavMeshAgent>();
            Agent.speed = Dados.Speed;
            Agent.acceleration = 40f;
            Agent.angularSpeed = 0f;
            Agent.updateRotation = false;
            Agent.radius = Mathf.Min(0.9f, Dados.Radius);
            Agent.height = Mathf.Min(2.4f, Dados.Height);
            Agent.stoppingDistance = 0.1f;
            Agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            Agent.avoidancePriority = Random.Range(20, 80);
            if (_kind == Bicho.Drone) Agent.baseOffset = 4.2f;
            Cerebro = Cerebro.Para(this);
            _stunUntil = Time.time + 0.55f; // tempo de sair da fenda
        }

        public override void OnNetworkDespawn()
        {
            Todos.Remove(this);
            Ids.Remove(NetworkObjectId);
        }

        void Update()
        {
            if (!IsSpawned) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0f;
            _speed = Mathf.Lerp(_speed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            Corpo.Tick(_speed, dt);
            if (IsServer && !_dying) ServerStep(dt);
        }

        // ---------- só no host ----------

        public NavMeshAgent Agent { get; private set; }
        public Cerebro Cerebro { get; private set; }
        float _stunUntil, _trapUntil, _markUntil, _bleedUntil, _bleedDps, _poisonUntil, _poisonDps, _fireUntil, _fireDps, _nextTick;
        int _bleedStacks;
        Jogador _bleedBy, _poisonBy, _fireBy;
        Vector3 _push;

        public void Mover(Vector3 to) { Agent.Warp(to); Nasceu = Time.time; }

        /// <summary>Até quando está tonto, para quem tem barriga mole nessa hora.</summary>
        public float TontoAte => _stunUntil;
        public bool Parado => Time.time < _stunUntil || !Chefe && Time.time < _trapUntil;

        void ServerStep(float dt)
        {
            if (_push.sqrMagnitude > 0.04f)
            {
                if (Agent.isOnNavMesh) Agent.Move(_push * dt);
                _push *= Mathf.Exp(-6f * dt);
            }
            float slow = Time.time < _trapUntil ? 0.35f : 1f;
            Agent.speed = Dados.Speed * slow * Cerebro.Pressa * Ritmo;
            if (Parado && Agent.isOnNavMesh) Agent.velocity = Vector3.zero;
            Cerebro.Tick(dt, Parado);
            Eletrico();

            if (Time.time < _nextTick) return;
            _nextTick = Time.time + 0.4f;
            Mal now = 0;
            if (Sangrando) { now |= Mal.Sangue; Dot(_bleedBy, _bleedDps * _bleedStacks); } else _bleedStacks = 0;
            if (!_dying && Envenenado)
            {
                now |= Mal.Veneno;
                Dot(_poisonBy, _poisonDps);
                // Nível 3 do Veneno: passa para o vizinho.
                if (!_dying && _poisonBy != null && _poisonBy.Ficha.Is(1, 3))
                    foreach (Inimigo e in Combate.Perto(Centro, 2.8f * _poisonBy.Ficha.Area)) if (e != this && !e.Envenenado) { e.Poison(_poisonBy, _poisonDps * 0.8f, 3.5f); Partida.Atual.FxRpc(FxKind.PoisonBoom, e.Centro, default, 1f); break; }
            }
            if (!_dying && Time.time < _fireUntil) { now |= Mal.Fogo; Dot(_fireBy, _fireDps); }
            if (_dying) return;
            if (Time.time < _markUntil) now |= Mal.Marca;
            if (Time.time < _trapUntil) now |= Mal.Preso;
            if (Time.time < _stunUntil) now |= Mal.Tonto;
            if (Cerebro.Furia) now |= Mal.Furia;
            if (Protegido) now |= Mal.Escudo;
            if (Males.Value != now) Males.Value = now;
        }

        // ---------- elites e suporte ----------

        float _shieldUntil, _nextShock, _hasteUntil;
        public bool Protegido => Time.time < _shieldUntil;
        /// <summary>Quanto mais rápido ele anda e ataca: elite veloz e sala em frenesi.</summary>
        public float Ritmo => Partida.Atual.PressaGeral * (_elite == Elite.Veloz ? 1.45f : 1f) * (Time.time < _hasteUntil ? 1.25f : 1f) * (Partida.Atual.Evento.Value == Evento.Frenesi && !Grande ? 1.3f : 1f);

        public void Proteger(float seconds) => _shieldUntil = Mathf.Max(_shieldUntil, Time.time + seconds);
        public void Apressar(float seconds) => _hasteUntil = Time.time + seconds;
        public void Curar(float amount) { if (Vivo) Hp.Value = Mathf.Min(_maxHp, Hp.Value + amount); }

        /// <summary>Acertou um jogador: o vampiro se cura.</summary>
        public void ServerMordeu()
        {
            if (_elite != Elite.Vampiro) return;
            Curar(_maxHp * 0.2f);
            Partida.Atual.FxRpc(FxKind.Heal, Centro, default, 1f);
        }

        void Eletrico()
        {
            if (_elite != Elite.Eletrico || Time.time < _nextShock || Parado) return;
            _nextShock = Time.time + Random.Range(4f, 5.5f);
            Vector3 at = Mundo.NoChao(transform.position);
            const float radius = 3.6f, seconds = 1f;
            float damage = 14f * _damageScale;
            AvisoRpc(Ato.Choque, at, Vector3.one * radius, seconds);
            Partida.Atual.Depois(seconds, () =>
            {
                Partida.Atual.FxRpc(FxKind.EnergyShock, at, default, radius);
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    Vector3 to = p.transform.position - at;
                    if (new Vector2(to.x, to.z).magnitude < radius + 0.3f && Mathf.Abs(to.y) < 1.4f) p.ServerHit(damage, at, null, true);
                }
            });
        }

        /// <summary>Kamikaze chegou a hora: morre estourando, sem dono do abate.</summary>
        public void ServerEstourar() { if (Vivo) Damage(_maxHp * 20f, null, Centro, Vector3.up, false, false); }

        void Dot(Jogador by, float dps)
        {
            if (!_dying && dps > 0f) Damage(dps * 0.4f * (by != null ? by.Ficha.Damage : 1f), by, Centro + Random.insideUnitSphere * 0.3f, Vector3.zero, false, false);
        }

        public void Bleed(Jogador by, float dps, int maxStacks) { _bleedBy = by; _bleedDps = Mathf.Max(Sangrando ? _bleedDps : 0f, dps); _bleedStacks = Sangrando ? Mathf.Min(maxStacks, _bleedStacks + 1) : 1; _bleedUntil = Time.time + 4f; }
        public void Poison(Jogador by, float dps, float seconds) { _poisonBy = by; _poisonDps = Mathf.Max(Envenenado ? _poisonDps : 0f, dps); _poisonUntil = Mathf.Max(_poisonUntil, Time.time + seconds); }
        public void Burn(Jogador by, float dps, float seconds) { _fireBy = by; _fireDps = Mathf.Max(Time.time < _fireUntil ? _fireDps : 0f, dps); _fireUntil = Mathf.Max(_fireUntil, Time.time + seconds); }
        public void Mark(float seconds) { _markUntil = Time.time + seconds; Males.Value = seconds > 0f ? Males.Value | Mal.Marca : Males.Value & ~Mal.Marca; }
        public void Trap(float seconds) { _trapUntil = Time.time + (Chefe ? seconds * 0.6f : seconds); Males.Value |= Mal.Preso; }

        public void Stun(float seconds)
        {
            if (Chefe) return; // chefe não fica tonto
            if (_kind is Bicho.Brutamontes || _elite == Elite.Gigante) seconds *= 0.5f;
            if (MiniChefe) seconds *= 0.25f;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds);
            Cerebro?.Interromper();
        }

        public void Push(Vector3 push)
        {
            if (Chefe) return;
            push.y = 0f;
            _push = Vector3.ClampMagnitude(_push + push * (MiniChefe ? 0.12f : _kind == Bicho.Brutamontes || _elite == Elite.Gigante ? 0.35f : 1f), 16f);
        }

        float _folego = 1f, _folegoAt;

        /// <summary>Quanto tempo e quantos golpes um inimigo comum aguenta: é o que diz se a arma do grupo passou do ponto.</summary>
        public static int MedidaMortos, MedidaGolpes;
        public static float MedidaTempo;
        int _hits;
        float _firstHit;

        /// <summary>Chefe não derrete: o que passa do ritmo que ele aguenta (em fração da vida por segundo) entra só em parte.</summary>
        float Aguenta(float amount)
        {
            float rate = Chefe ? 0.016f : 0.04f, room = Chefe ? 0.06f : 0.14f;
            _folego = Mathf.Min(room, _folego + (Time.time - _folegoAt) * rate);
            _folegoAt = Time.time;
            float full = Mathf.Min(amount, _folego * _maxHp);
            _folego -= full / _maxHp;
            return full + (amount - full) * 0.15f;
        }

        public void Damage(float amount, Jogador by, Vector3 point, Vector3 direction, bool crit, bool weak)
        {
            if (!Vivo) return;
            if (_kind == Bicho.Brutamontes && direction.sqrMagnitude > 0.1f)
            {
                // Armadura na frente, costas abertas.
                Vector3 flat = direction; flat.y = 0f;
                float back = Vector3.Dot(flat.normalized, transform.forward);
                if (back > 0.25f) { amount *= 2f; weak = true; }
                else if (back < -0.2f) { amount *= 0.45f; weak = false; Partida.Atual.FxRpc(FxKind.Block, point, -direction, 1f); }
            }
            else if (_kind == Bicho.Guindaste) amount *= weak ? 1.15f : 0.8f;
            else if (_kind == Bicho.Compactador) amount *= weak ? 1.6f : 0.7f;
            else if (_kind == Bicho.Escorpiao) amount *= weak ? 1.2f : 0.55f;
            else if (_kind == Bicho.Tatu && Cerebro is Tatu shell)
            {
                float open = shell.Casca;
                amount *= open;
                if (open > 1f) weak = true;
                else if (open < 0.5f) { weak = false; Partida.Atual.FxRpc(FxKind.Block, point, -direction, 1f); }
            }
            if (Cerebro.Escondido) amount *= 0.12f;
            if (_elite == Elite.Blindado) amount *= 0.6f;
            if (Protegido && !Suporte) amount *= 0.35f;
            if ((Chefe || MiniChefe) && by != null) amount = Aguenta(amount);
            float before = Hp.Value;
            float left = before - amount;
            if (_hits++ == 0) _firstHit = Time.time;
            if (by != null) by.DanoTotal.Value += Mathf.Min(before, amount);
            GolpeRpc(amount, point, direction, crit, weak, by != null ? by.OwnerClientId : ulong.MaxValue);
            if (left > 0f) { Hp.Value = left; Cerebro.Ferido(left / _maxHp); return; }
            _dying = true;
            if (by != null && !Grande && !Bomba) { MedidaMortos++; MedidaGolpes += _hits; MedidaTempo += Time.time - _firstHit; }
            Combate.Abateu(by, this, weak);
            Hp.Value = 0f;
            MorreRpc(direction, amount);
            Partida.Atual.ServerMorreu(this, by, weak);
            NetworkObject.Despawn();
        }

        // ---------- em todos ----------

        [Rpc(SendTo.Everyone, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        void GolpeRpc(float amount, Vector3 point, Vector3 direction, bool crit, bool weak, ulong by)
        {
            UltimoGolpe = Time.time;
            if (Corpo == null) return;
            bool tick = direction == Vector3.zero;
            if (!tick) Corpo.Impacto(Mathf.Clamp(amount / 900f, 0f, 0.09f), amount > Mathf.Min(60f, _maxHp * 0.3f));
            if (Jogador.Local == null || by != Jogador.Local.OwnerClientId) return;
            Fx.Damage(point, amount, crit, weak);
            if (!tick) Hud.Acertou(crit || weak);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MorreRpc(Vector3 direction, float amount)
        {
            _dying = true;
            Corpo.Morrer(direction * Mathf.Clamp(amount * 0.08f, 1.5f, 11f), amount);
            Hud.Morreu(this);
        }

        /// <summary>Aviso de ataque: o corpo se prepara, o chão marca e o som toca, igual em todos.</summary>
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void AvisoRpc(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Ato.Choque) { Corpo?.Ato(ato, a, b, seconds); return; }
            Fx.Warn(a, b.x, seconds, new Color(0.2f, 0.7f, 1f));
            Sfx.At(a, ProceduralAudio.Zap(), 0.6f, 35f, 0.7f);
        }
    }
}
