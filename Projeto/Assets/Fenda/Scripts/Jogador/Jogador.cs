using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Fenda
{
    public enum Estado : byte { Vivo, Caido, Morto }

    [System.Flags]
    public enum Pose : byte { Chao = 1, Bloqueando = 2, Esquivando = 4, Usando = 8, Carregando = 16, Investindo = 32, Mirando = 64 }

    /// <summary>
    /// Um jogador. O dono anda e mira no próprio computador e manda a posição; vida, dano, quedas e melhorias são do host.
    /// </summary>
    public sealed partial class Jogador : NetworkBehaviour
    {
        public const float ReviveSeconds = 3f, BleedSeconds = 30f;

        public static readonly List<Jogador> Todos = new List<Jogador>();
        public static Jogador Local { get; private set; }

        public readonly NetworkVariable<FixedString64Bytes> NomeNet = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<bool> Pronto = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<Classe> ClasseNet = new NetworkVariable<Classe>(Classe.Nenhuma);
        public readonly NetworkVariable<Estado> EstadoNet = new NetworkVariable<Estado>(Estado.Vivo);
        public readonly NetworkVariable<float> Hp = new NetworkVariable<float>(100f);
        public readonly NetworkVariable<float> Levantando = new NetworkVariable<float>();
        public readonly NetworkVariable<float> Sangrando = new NetworkVariable<float>();
        public readonly NetworkVariable<int> Abates = new NetworkVariable<int>();
        public readonly NetworkVariable<float> DanoTotal = new NetworkVariable<float>();
        public readonly NetworkVariable<byte> Chances = new NetworkVariable<byte>();
        public readonly NetworkVariable<bool> Escolhendo = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> Pontos = new NetworkVariable<int>();
        /// <summary>Abates seguidos, um logo depois do outro.</summary>
        public readonly NetworkVariable<byte> Combo = new NetworkVariable<byte>();
        public float ComboDesde { get; private set; }
        public NetworkList<byte> Escolhas;

        Ficha _ficha;
        bool _dirty = true;

        public string Nome => NomeNet.Value.ToString();
        public Classe Classe => ClasseNet.Value;
        public bool Vivo => EstadoNet.Value == Estado.Vivo;
        public Ficha Ficha
        {
            get
            {
                if (!_dirty && _ficha != null) return _ficha;
                var picks = new List<byte>();
                if (Escolhas != null) foreach (byte pick in Escolhas) picks.Add(pick);
                _ficha = Ficha.De(Classe, picks, Partida.Atual != null ? Partida.Atual.Bencaos.Value : 0);
                _dirty = false;
                return _ficha;
            }
        }
        public void Recalcular() => _dirty = true;
        public Color Cor => Classe == Classe.Nenhuma ? new Color(0.7f, 0.72f, 0.78f) : Dados.Cor[(int)Classe];

        // Pose atual, igual para dono e remotos.
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Pose Flags { get; private set; } = Pose.Chao;
        public Vector3 Velocidade { get; private set; }
        public Vector3 Olho => transform.position + Vector3.up * (IsOwner && _move != null ? _move.EyeHeight : 1.66f);
        public Vector3 Peito => transform.position + Vector3.up * (Vivo ? 1.1f : 0.4f);
        public Vector3 Mira => Quaternion.Euler(-Pitch, Yaw, 0f) * Vector3.forward;
        public Vector3 Frente => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public bool Has(Pose flag) => (Flags & flag) != 0;

        public Arma Arma { get; private set; }
        public Movimento Move => _move;
        public Camera Cam { get; private set; }

        Movimento _move;
        Visor _visor;
        public Visor Visor => _visor;
        Boneco _boneco;
        ModeloArma _armaDeFora;
        float _nextPose, _hurtTint;
        string _bonecoKey, _gunKey;
        Estado _shownState;

        struct Snap { public float Time; public Vector3 Pos; public float Yaw, Pitch; }
        readonly List<Snap> _snaps = new List<Snap>();

        void Awake()
        {
            Escolhas = new NetworkList<byte>();
            _move = GetComponent<Movimento>();
        }

        public override void OnNetworkSpawn()
        {
            Todos.Add(this);
            Todos.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            gameObject.layer = Camadas.Jogador;
            ClasseNet.OnValueChanged += (_, _) => Rebuild();
            Escolhas.OnListChanged += _ => Rebuild();
            EstadoNet.OnValueChanged += OnState;
            Combo.OnValueChanged += (_, _) => ComboDesde = Time.time;
            Pontos.OnValueChanged += (before, now) => { if (IsOwner && now > before) Hud.Ganhou(now - before); };
            Hp.OnValueChanged += (before, now) => { if (IsOwner && now < before - 0.5f) Hurt(before - now); };
            if (IsOwner)
            {
                Local = this;
                NomeNet.Value = Config.Current.nickname;
                if (!IsServer) TrocarRanking(RpcTarget.NotMe);
                Transform eye = Kit.Group(transform, "Olho", Vector3.up * 1.66f);
                Cam = eye.gameObject.AddComponent<Camera>();
                eye.gameObject.tag = "MainCamera";
                Cam.nearClipPlane = 0.03f;
                Cam.farClipPlane = 220f;
                Cam.backgroundColor = new Color(0.03f, 0.02f, 0.06f);
                eye.gameObject.AddComponent<AudioListener>();
                Config.Current.ApplyTo(Cam);
                _visor = new Visor(this, eye);
                Menu.OnPlayerSpawned();
            }
            else
            {
                GetComponent<CharacterController>().enabled = false;
                if (IsServer && Local != null) Local.TrocarRanking(RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
            }
            Rebuild();
        }

        public override void OnNetworkDespawn()
        {
            Todos.Remove(this);
            if (Local == this) Local = null;
        }

        /// <summary>Classe ou melhorias mudaram: refaz a arma, os braços e o boneco.</summary>
        void Rebuild()
        {
            int before = _ficha?.Level ?? 0;
            _dirty = true;
            Ficha f = Ficha;
            string key = Classe == Classe.Nenhuma ? "visitante" : Dados.Chave[(int)Classe];
            if (_bonecoKey != key)
            {
                if (_boneco != null) Destroy(_boneco.gameObject);
                _bonecoKey = key;
                _boneco = Boneco.Criar(transform, key);
                if (IsOwner) _boneco.ShadowsOnly();
            }
            string gunKey = key + f.ArmaNova;
            if (_gunKey != gunKey) { _gunKey = gunKey; Arma = IsOwner && Classe != Classe.Nenhuma ? Arma.Para(this) : null; }
            if (_armaDeFora != null) Destroy(_armaDeFora.Root.gameObject);
            _armaDeFora = Classe == Classe.Nenhuma ? null : ModeloArma.Montar(null, Classe, f.Path, f.Level, false);
            if (_armaDeFora != null)
            {
                _armaDeFora.Root.SetParent(transform, false);
                if (IsOwner) Boneco.ShadowsOnly(_armaDeFora.Root);
            }
            _boneco.Hold(f.ArmaNova ? "SegurarArma" : Classe switch { Classe.Pistoleiro or Classe.Soldado => "SegurarArma", Classe.Cacadora => "SegurarArco", Classe.Cavaleiro => "SegurarEspada", _ => "Vazio" });
            _visor?.Rebuild();
            Arma?.OnBuild();
            if (f.Level == 4 && before == 3)
            {
                Fx.Ring(transform.position + Vector3.up * 0.2f, 0.3f, 6f, Cor, 0.9f, 0.2f);
                Fx.Burst(Peito, Cor, 60, 6f, 0.4f, 1.1f);
                if (IsOwner) Sfx.Flat(ProceduralAudio.LevelMax(), 0.7f); else Sfx.At(Peito, ProceduralAudio.LevelMax(), 0.7f);
            }
        }

        void OnState(Estado before, Estado now)
        {
            if (now == Estado.Caido)
            {
                _boneco.Play("Cair");
                Sfx.At(Peito, ProceduralAudio.Thud(), 0.9f);
            }
            else if (now == Estado.Vivo && before != Estado.Vivo)
            {
                _boneco.Play("Levantar");
                Arma?.OnBuild();
            }
            _boneco.gameObject.SetActive(now != Estado.Morto);
            if (_armaDeFora != null) _armaDeFora.Root.gameObject.SetActive(now == Estado.Vivo);
            Menu.Recapture();
        }

        void Hurt(float amount)
        {
            Fx.Shake(Mathf.Clamp(amount / 40f, 0.25f, 0.9f));
            _hurtTint = 1f;
            Sfx.Flat(ProceduralAudio.Hurt(), 0.5f, Random.Range(0.9f, 1.1f));
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerStep(Time.deltaTime);
            else RemoteStep();
            if (IsServer) ServerStep(Time.deltaTime);
            Animate();
        }

        // ---------- dono ----------

        void OwnerStep(float dt)
        {
            if (dt <= 0f) return;
            Comando cmd = Piloto.On ? Piloto.Decidir(this) : Menu.Blocks ? default : Entrada.Read();
            bool frozen = Partida.Atual == null || Partida.Atual.Congelado || !Vivo;
            bool aimHeld = cmd.AltHeld && Classe == Classe.Soldado && !Ficha.ArmaNova && Vivo;
            float zoom = aimHeld ? 0.62f : 1f;
            Yaw += cmd.Look.x * zoom;
            Pitch = Mathf.Clamp(Pitch + cmd.Look.y * zoom, -88f, 88f);
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);

            Comando moving = frozen ? new Comando() : cmd;
            float scale = Arma != null ? Arma.MoveScale : 1f;
            if (_move.Simulate(moving, Ficha, scale, dt))
            {
                Sfx.Flat(ProceduralAudio.Dash(), 0.5f);
                DashRpc();
            }
            if (transform.position.y < -25f) _move.Teleport(Partida.Atual != null ? Partida.Atual.PontoSeguro() : Vector3.up * 2f);
            Velocidade = _move.Velocity;
            if (_move.Footstep(dt)) Sfx.Step(Mundo.Piso, transform.position, 0.22f);

            Pose flags = 0;
            if (_move.Grounded) flags |= Pose.Chao;
            if (_move.Dashing) flags |= Pose.Esquivando;
            if (cmd.Use) flags |= Pose.Usando;
            if (aimHeld) flags |= Pose.Mirando;
            if (Arma != null && !frozen) flags |= Arma.Flags;
            Flags = flags;

            if (Vivo) Cam.transform.localPosition = Vector3.up * _move.EyeHeight;
            UpdateCamera(dt);
            if (Arma != null)
            {
                Arma.Tick(frozen ? new Comando() : cmd, dt);
                Vector2 kick = Arma.TakeKick(dt);
                Yaw += kick.x;
                Pitch = Mathf.Clamp(Pitch + kick.y, -88f, 88f);
            }
            _visor.Tick(dt);

            if (Time.unscaledTime < _nextPose) return;
            _nextPose = Time.unscaledTime + 1f / 30f;
            PoseRpc(transform.position, Yaw, Pitch, Flags);
        }

        void UpdateCamera(float dt)
        {
            float low = 1f - Hp.Value / Mathf.Max(1f, Ficha.MaxHp);
            _hurtTint = Mathf.MoveTowards(_hurtTint, 0f, dt * 2.5f);
            float hurt = EstadoNet.Value != Estado.Vivo ? 0.9f : Mathf.Max(_hurtTint * 0.45f, Mathf.InverseLerp(0.65f, 1f, low) * 0.7f);
            Mundo.AplicarClima(hurt);
            Transform cam = Cam.transform;
            float fov = Config.Current.VerticalFov;
            if (Has(Pose.Mirando)) fov *= 0.72f;
            if (_move.Dashing || Has(Pose.Investindo)) fov *= 1.1f;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, 1f - Mathf.Exp(-14f * dt));

            if (EstadoNet.Value == Estado.Morto)
            {
                Jogador friend = Todos.Find(p => p != this && p.Vivo);
                if (friend == null) return;
                Vector3 from = friend.Peito + Vector3.up * 0.7f, back = Quaternion.Euler(-Pitch * 0.5f + 12f, Yaw, 0f) * Vector3.back;
                float distance = Physics.SphereCast(from, 0.2f, back, out RaycastHit wall, 4f, Camadas.Solido) ? wall.distance : 4f;
                cam.position = from + back * distance;
                cam.rotation = Quaternion.LookRotation(from - cam.position);
                return;
            }
            if (EstadoNet.Value == Estado.Caido)
            {
                cam.localPosition = Vector3.Lerp(cam.localPosition, Vector3.up * 0.5f, 1f - Mathf.Exp(-6f * dt));
                cam.localRotation = Quaternion.Euler(-Pitch, 0f, 18f);
                return;
            }
            cam.localRotation = Quaternion.Euler(-Pitch, 0f, 0f) * Quaternion.Euler(Fx.ShakeAngles);
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        void PoseRpc(Vector3 position, float yaw, float pitch, Pose flags)
        {
            if (IsOwner) return;
            float now = Time.unscaledTime;
            if (_snaps.Count > 0)
            {
                Snap last = _snaps[_snaps.Count - 1];
                if ((last.Pos - position).sqrMagnitude > 64f) _snaps.Clear();
                else Velocidade = Vector3.Lerp(Velocidade, (position - last.Pos) / Mathf.Max(0.02f, now - last.Time), 0.5f);
            }
            _snaps.Add(new Snap { Time = now, Pos = position, Yaw = yaw, Pitch = pitch });
            if (_snaps.Count > 12) _snaps.RemoveAt(0);
            if ((flags & Pose.Bloqueando) != 0 && !Has(Pose.Bloqueando)) _blockSince = Time.time;
            Flags = flags;
        }

        void RemoteStep()
        {
            if (_snaps.Count == 0) return;
            float at = Time.unscaledTime - 0.08f;
            while (_snaps.Count > 2 && _snaps[1].Time < at) _snaps.RemoveAt(0);
            Snap a = _snaps[0], b = _snaps[_snaps.Count > 1 ? 1 : 0];
            float t = b.Time > a.Time ? Mathf.Clamp01((at - a.Time) / (b.Time - a.Time)) : 1f;
            Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
            Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t);
            transform.SetPositionAndRotation(Vector3.Lerp(a.Pos, b.Pos, t), Quaternion.Euler(0f, Yaw, 0f));
        }

        void Animate()
        {
            if (_boneco == null || !_boneco.gameObject.activeSelf) return;
            Vector3 flat = Velocidade; flat.y = 0f;
            _boneco.Walk(Vivo ? flat.magnitude : 0f, Has(Pose.Chao));
            if (_armaDeFora == null || !Vivo) return;
            _armaDeFora.Follow(_boneco, transform.rotation, Pitch, Has(Pose.Bloqueando) || Has(Pose.Investindo));
            _armaDeFora.Idle();
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        void DashRpc()
        {
            Fx.Dust(transform.position + Vector3.up * 0.3f, Vector3.up, new Color(0.8f, 0.8f, 0.85f, 0.4f), 6, 0.6f);
            Sfx.At(transform.position, ProceduralAudio.Dash(), 0.4f);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        public void TeleportRpc(Vector3 to, float yaw)
        {
            _move.Teleport(to);
            Yaw = yaw;
            Pitch = 0f;
            _nextPose = 0f;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void PushRpc(Vector3 push) => _move.Push(push);

        /// <summary>O ataque visto pelos outros: rastro, som e gesto do boneco.</summary>
        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        public void MostrarRpc(Ataque tipo, Vector3 a, Vector3 b, float carga)
        {
            if (_boneco == null || _armaDeFora == null) return;
            Arma.VistoDeFora(this, _boneco, _armaDeFora, tipo, a, b, carga);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void AtacarRpc(Golpe golpe)
        {
            if (Vivo && Partida.Atual != null) Combate.Resolver(this, golpe);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void EscolherRpc(int card) => Partida.Atual?.ServerEscolha(this, card);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void VotarRpc(int card) => Partida.Atual?.ServerVoto(this, card);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        public void FalarRpc(FixedString512Bytes text) => Falas.Mostrar(this, text.ToString());
    }

    /// <summary>A parte que só o host executa: vida, bloqueio, queda e volta.</summary>
    public sealed partial class Jogador
    {
        float _blockSince = -10f, _nextRegen;
        public float Invulneravel { get; set; }
        public bool Imortal { get; set; }

        public void ServerPrepare(Classe classe)
        {
            Escolhas.Clear();
            ClasseNet.Value = classe;
            _dirty = true;
            EstadoNet.Value = Estado.Vivo;
            Hp.Value = Ficha.MaxHp;
            Abates.Value = 0;
            Pontos.Value = 0;
            Combo.Value = 0;
            DanoTotal.Value = 0f;
            Chances.Value = 1;
            Levantando.Value = 0f;
        }

        public void ServerPick(Melhoria melhoria)
        {
            float before = Ficha.MaxHp;
            Escolhas.Add((byte)melhoria);
            _dirty = true;
            float gain = Ficha.MaxHp - before;
            if (gain > 0f && Vivo) Hp.Value += gain;
        }

        public void ServerHeal(float amount)
        {
            if (Vivo && amount > 0f) Hp.Value = Mathf.Min(Ficha.MaxHp, Hp.Value + amount);
        }

        /// <returns>Verdadeiro se o golpe pegou (ou foi bloqueado).</returns>
        public bool ServerHit(float damage, Vector3 from, Inimigo source, bool heavy = false, Vector3 push = default)
        {
            if (!Vivo || Time.time < Invulneravel || Has(Pose.Esquivando) || Partida.Atual.Fase.Value == Fase.Fim) return false;
            Vector3 to = from - transform.position; to.y = 0f;
            bool front = Vector3.Angle(Frente, to) < 80f;
            if (Has(Pose.Investindo) && front) damage *= 0.25f;
            else if (Has(Pose.Bloqueando) && front) return Block(damage, from, source, heavy);
            else if (ProtegidoPor(from) is Jogador wall) { damage *= 0.3f; Partida.Atual.FxRpc(FxKind.Block, wall.Peito + wall.Frente, wall.Frente, 1f); }
            damage *= Ficha.Couro;
            if (Todos.Count == 1) damage *= 0.75f; // sozinho ninguém divide a atenção dos inimigos
            if (Imortal) return true;
            Hp.Value = Mathf.Max(0f, Hp.Value - damage);
            if (push != default) PushRpc(push);
            if (Hp.Value <= 0f) ServerDown();
            return true;
        }

        /// <summary>Muralha nível 3: o escudo do Cavaleiro cobre quem está atrás dele.</summary>
        Jogador ProtegidoPor(Vector3 from)
        {
            foreach (Jogador p in Todos)
            {
                if (p == this || !p.Vivo || p.Classe != Classe.Cavaleiro || !p.Ficha.Is(2, 3) || !p.Has(Pose.Bloqueando)) continue;
                Vector3 mine = transform.position - p.transform.position, threat = from - p.transform.position;
                mine.y = threat.y = 0f;
                if (mine.magnitude < 5f * p.Ficha.Area && Vector3.Angle(p.Frente, threat) < 70f && Vector3.Dot(mine, p.Frente) < 0.8f) return p;
            }
            return null;
        }

        bool Block(float damage, Vector3 from, Inimigo source, bool heavy)
        {
            Ficha f = Ficha;
            bool perfect = Time.time - _blockSince < 0.3f, wall = f.Path == 2;
            Vector3 at = Peito + Frente * 0.7f;
            Partida.Atual.FxRpc(perfect ? FxKind.Parry : FxKind.Block, at, Frente, 1f);
            if (!perfect && !Imortal) Hp.Value = Mathf.Max(1f, Hp.Value - damage * (heavy ? 0.3f : 0.12f) * (wall ? 0.4f : 1f));
            if (wall && perfect && source != null)
            {
                source.Stun(1.4f);
                Combate.Ferir(this, source, 55f * f.Power, source.Centro, Frente, false);
                if (f.Level >= 2) Combate.Onda(this, transform.position + Frente * 1.5f, 3.6f * f.Area, 26f * f.Power, 9f, FxKind.EnergyShock);
            }
            if (f.Is(2, 4) && Time.time > _nextQuake)
            {
                _nextQuake = Time.time + 0.7f;
                Combate.Onda(this, transform.position, 9f * f.Area, 75f * f.Power, 13f, FxKind.EnergyShock);
            }
            return true;
        }

        float _nextQuake;

        void ServerDown()
        {
            EstadoNet.Value = Estado.Caido;
            Levantando.Value = 0f;
            Sangrando.Value = BleedSeconds;
            ServerPontos(-Pontuacao.Queda);
            Combo.Value = 0;
            Partida.Atual.ServerCaiu(this);
        }

        public void ServerRevive(float fraction)
        {
            _dirty = true;
            EstadoNet.Value = Estado.Vivo;
            Hp.Value = Ficha.MaxHp * fraction;
            Levantando.Value = 0f;
            Invulneravel = Time.time + 2f;
            Partida.Atual.FxRpc(FxKind.Revive, transform.position, Vector3.up, 1f);
        }

        void ServerStep(float dt)
        {
            if (IsOwner && Has(Pose.Bloqueando) != _hostWasBlocking) { _hostWasBlocking = !_hostWasBlocking; if (_hostWasBlocking) _blockSince = Time.time; }
            if (Combo.Value > 0 && Time.time > _comboUntil) Combo.Value = 0;
            if (EstadoNet.Value != Estado.Caido || Partida.Atual == null) return;
            Jogador helper = Todos.Find(p => p != this && p.Vivo && p.Has(Pose.Usando) && Vector3.Distance(p.transform.position, transform.position) < 2.8f);
            bool alone = Todos.Count == 1 && Chances.Value > 0 && Has(Pose.Usando);
            bool angel = (Partida.Atual.Bencaos.Value & 1 << (int)Bencao.Anjo) != 0;
            if (helper != null || alone)
            {
                Levantando.Value = Mathf.Min(1f, Levantando.Value + dt / (angel && helper != null ? 1f : ReviveSeconds));
                if (Levantando.Value < 1f) return;
                if (alone && helper == null) Chances.Value--;
                ServerRevive(alone && helper == null ? 0.6f : 0.5f);
                if (helper != null) { helper.ServerPontos(Pontuacao.Levantar); Partida.Atual.FalaRpc(helper, "levantar"); }
                return;
            }
            if (Levantando.Value > 0f) Levantando.Value = Mathf.Max(0f, Levantando.Value - dt);
            Sangrando.Value -= dt;
            if (Sangrando.Value > 0f) return;
            EstadoNet.Value = Estado.Morto;
            Partida.Atual.ServerCaiu(this);
        }

        bool _hostWasBlocking;
        float _comboUntil;

        // ---------- pontos ----------

        public void ServerPontos(int amount) => Pontos.Value = Mathf.Max(0, Pontos.Value + amount);

        public void ServerAbate(Inimigo dead, bool weak)
        {
            if (Combo.Value < 250) Combo.Value++;
            _comboUntil = Time.time + Pontuacao.ComboSegundos;
            // Chefe é do grupo todo: a Partida paga igual para cada um.
            if (!dead.Chefe) ServerPontos(Mathf.RoundToInt((Pontuacao.Valor(dead.Kind) + (weak ? Pontuacao.PontoFraco : 0)) * Pontuacao.Vezes(Combo.Value)));
        }

        /// <summary>Quem entra e o host trocam os rankings, então a turma toda passa a ver os mesmos recordes.</summary>
        void TrocarRanking(BaseRpcTarget to)
        {
            foreach (string line in Ranking.Exportar()) RecordeRpc(line, to);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Owner)]
        void RecordeRpc(string line, RpcParams to) => Ranking.Importar(line);
    }
}
