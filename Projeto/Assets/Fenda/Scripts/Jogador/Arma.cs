using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>
    /// Uma arma nas mãos do dono. Ela decide na hora em quem pegou (para o tiro ser imediato) e avisa o host, que calcula o dano.
    /// </summary>
    public abstract class Arma
    {
        protected readonly Jogador P;
        protected Ficha F => P.Ficha;
        protected Visor V => P.Visor;
        protected Transform Cam => P.Cam.transform;
        Vector2 _kickWanted, _kickBack;
        float _cooldown, _second;

        protected Arma(Jogador p) => P = p;

        public static Arma Para(Jogador p) => p.Ficha.ArmaNova ? p.Classe switch
        {
            Classe.Pistoleiro => new Escopeta(p), Classe.Cavaleiro => new Lanca(p), Classe.Soldado => new LancaChamas(p), _ => new Facas(p)
        }
        : p.Classe switch
        {
            Classe.Pistoleiro => new Revolver(p), Classe.Cavaleiro => new Espada(p), Classe.Soldado => new FuzilDoSoldado(p), _ => new Arco(p)
        };

        public virtual Pose Flags => 0;
        public virtual float MoveScale => 1f;
        public virtual string Municao => "";
        /// <summary>De 0 a 1: carga da espada ou do arco.</summary>
        public virtual float Carga => 0f;
        public virtual float Recarregando => 0f;
        public float HabilidadeTotal => Dados.RecargaDaHabilidade[(int)P.Classe] * F.Cooldown;
        public float HabilidadeEm => Mathf.Max(0f, _cooldown);
        public float SegundaTotal => F.Segunda < 0 ? 1f : Dados.RecargaDaSegunda[(int)P.Classe, F.Segunda] * F.Cooldown;
        public float SegundaEm => Mathf.Max(0f, _second);
        public virtual void OnBuild() { }

        public void Tick(in Comando cmd, float dt)
        {
            _cooldown -= dt;
            Step(cmd, dt);
            if (cmd.Ability && _cooldown <= 0f && Habilidade()) _cooldown = Eco() ? 0.25f : HabilidadeTotal;
            _second -= dt;
            if (cmd.Second && _second <= 0f && F.Segunda >= 0 && Segunda()) _second = Eco() ? 0.25f : SegundaTotal;
            Duelo(dt);
            Salto(dt);
        }

        /// <summary>Relíquia Eco: às vezes a habilidade volta na hora.</summary>
        bool Eco()
        {
            if (!F.Tem(Melhoria.Eco) || Random.value > 0.35f) return false;
            Fx.Ring(P.Peito, 0.2f, 1.6f, new Color(0.8f, 0.5f, 1f, 0.9f), 0.35f, 0.15f);
            Sfx.Flat(ProceduralAudio.Ready(), 0.6f, 1.3f);
            return true;
        }

        // ---------- habilidades que servem para mais de uma arma ----------

        protected bool Cargas()
        {
            int count = F.Is(2) ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = Quaternion.Euler(0f, (i - (count - 1) * 0.5f) * 14f, 0f) * Cam.forward * 17f + Vector3.up * 3f, from = Cam.position + Cam.forward * 0.4f;
                Projetil.Granada(P, from, velocity, true);
                P.MostrarRpc(Ataque.Carga, from, velocity, 0f);
            }
            if (F.Is(2, 2)) P.AtacarRpc(new Golpe { Tipo = Ataque.Torretas, Origem = Cam.position, Direcao = P.Frente, Fim = Mundo.NoChao(P.transform.position + P.Frente * 2f) });
            Sfx.Flat(ProceduralAudio.Pin(), 0.6f);
            return true;
        }

        protected bool PoeArmadilha()
        {
            Vector3 aim = Cam.position + Cam.forward * 9f;
            if (Physics.Raycast(Cam.position, Cam.forward, out RaycastHit hit, 11f, Camadas.Solido)) aim = hit.point - Cam.forward * 0.6f;
            P.AtacarRpc(new Golpe { Tipo = Ataque.Armadilha, Origem = Cam.position, Direcao = P.Frente, Fim = Mundo.NoChao(aim) });
            Sfx.Flat(ProceduralAudio.Snap(), 0.5f, 0.8f);
            return true;
        }

        // ---------- habilidade da tecla F ----------

        readonly List<Inimigo> _duel = new List<Inimigo>();
        float _duelNext, _leap = -1f;

        bool Segunda()
        {
            Golpe Aviso(Vector3 at) => new Golpe { Tipo = Ataque.Segunda, Origem = Cam.position, Direcao = P.Frente, Fim = at };
            bool first = F.Segunda == 0;
            switch (P.Classe)
            {
                case Classe.Pistoleiro when first:
                {
                    Vector3 from = Cam.position + Cam.forward * 0.4f, velocity = Cam.forward * 16f + Vector3.up * 3.5f;
                    Projetil.Dinamite(P, from, velocity, true);
                    P.MostrarRpc(Ataque.Dinamite, from, velocity, 0f);
                    Sfx.Flat(ProceduralAudio.Pin(), 0.6f, 0.8f);
                    return true;
                }
                case Classe.Pistoleiro when F.Segunda >= 2: P.AtacarRpc(Aviso(P.transform.position)); break;
                case Classe.Pistoleiro:
                    _duel.Clear(); // com o Eco dá para usar de novo antes de o primeiro duelo acabar
                    foreach (Inimigo e in Inimigo.Todos)
                        if (e.Vivo && Vector3.Angle(Cam.forward, e.Centro - Cam.position) < 55f && !Physics.Linecast(Cam.position, e.Centro, Camadas.Solido)) _duel.Add(e);
                    if (_duel.Count == 0) return false;
                    _duel.Sort((a, b) => Vector3.Angle(Cam.forward, a.Centro - Cam.position).CompareTo(Vector3.Angle(Cam.forward, b.Centro - Cam.position)));
                    int most = 5 + F.SegundaNivel;
                    if (_duel.Count > most) _duel.RemoveRange(most, _duel.Count - most);
                    while (_duel.Count < 3) _duel.Add(_duel[0]); // poucos alvos: repete no mesmo
                    foreach (Inimigo e in _duel) Fx.Ring(e.Centro, 1.2f, 0.3f, new Color(1f, 0.25f, 0.15f, 1f), 0.35f, 0.18f, -Cam.forward);
                    _duelNext = 0.25f;
                    Sfx.Flat(ProceduralAudio.Ready(), 0.6f, 0.7f);
                    return true;
                case Classe.Cavaleiro when first:
                    if (!P.Move.Grounded) return false;
                    P.Move.Push(P.Frente * 12f + Vector3.up * 8.6f);
                    _leap = 0f;
                    Sfx.Flat(ProceduralAudio.Dash(), 0.8f, 0.75f);
                    return true;
                case Classe.Cavaleiro when F.Segunda != 2: P.AtacarRpc(Aviso(P.transform.position)); break;
                case Classe.Soldado when F.Segunda == 1: P.AtacarRpc(Aviso(Mundo.NoChao(P.transform.position + P.Frente * 1.2f))); break;
                case Classe.Cacadora when F.Segunda is 1 or 2: P.AtacarRpc(Aviso(P.transform.position)); break;
                default: // Ataque aéreo e chuva de flechas caem onde a mira está.
                {
                    Vector3 at = Physics.Raycast(Cam.position, Cam.forward, out RaycastHit hit, 45f, Camadas.Tiro, QueryTriggerInteraction.Collide) ? hit.point - Cam.forward * 0.4f : Cam.position + Cam.forward * 18f;
                    P.AtacarRpc(Aviso(Mundo.NoChao(at)));
                    Sfx.Flat(ProceduralAudio.RadioTick(), 0.8f);
                    break;
                }
            }
            P.MostrarRpc(Ataque.Segunda, Cam.position, Cam.forward, 0f);
            return true;
        }

        void Duelo(float dt)
        {
            if (_duel.Count == 0) return;
            _duelNext -= dt;
            if (_duelNext > 0f) return;
            _duelNext = 0.09f;
            Inimigo e = _duel[0];
            _duel.RemoveAt(0);
            if (e == null || !e.Vivo || !P.Vivo) return;
            Vector3 from = V.M?.Muzzle != null ? V.M.Muzzle.position : Cam.position, to = e.Centro;
            Fx.Line(from, to, new Color(1f, 0.3f, 0.15f, 1f), 0.07f, 0.25f);
            Fx.Burst(to, new Color(1f, 0.4f, 0.15f), 8, 3f, 0.2f);
            Sfx.Shot("Revolver", from, true, 1.1f, 0.85f);
            V.Kick(0.7f);
            Fx.Shake(0.2f);
            P.AtacarRpc(new Golpe { Tipo = Ataque.Duelo, Origem = Cam.position, Direcao = (to - Cam.position).normalized, Fim = to, Acertos = new[] { new Acerto { Alvo = e.NetworkObjectId, Ponto = to, Marcas = Acerto.Fraco } } });
            P.MostrarRpc(Ataque.Duelo, from, to, 0f);
        }

        void Salto(float dt)
        {
            if (_leap < 0f) return;
            _leap += dt;
            if (!P.Vivo || _leap > 4f) { _leap = -1f; return; }
            if (_leap < 0.2f || !P.Move.Grounded) return;
            _leap = -1f;
            P.AtacarRpc(new Golpe { Tipo = Ataque.Segunda, Origem = Cam.position, Direcao = P.Frente, Fim = P.transform.position + Vector3.up * 0.1f });
            P.MostrarRpc(Ataque.Segunda, Cam.position, Cam.forward, 0f);
            Fx.Shake(0.9f);
        }

        protected abstract void Step(in Comando cmd, float dt);
        protected abstract bool Habilidade();

        protected void Recoil(float up, float side)
        {
            _kickWanted += new Vector2(Random.Range(-side, side), up);
            _kickBack += new Vector2(0f, up * 0.7f);
        }

        /// <summary>Coice suave: sobe rápido e quase tudo volta sozinho.</summary>
        public Vector2 TakeKick(float dt)
        {
            Vector2 now = _kickWanted * (1f - Mathf.Exp(-32f * dt)), back = _kickBack * (1f - Mathf.Exp(-9f * dt));
            _kickWanted -= now;
            _kickBack -= back;
            return now - back;
        }

        protected Vector3 Spread(float degrees)
        {
            Vector2 r = Random.insideUnitCircle * degrees;
            return Cam.rotation * Quaternion.Euler(r.y, r.x, 0f) * Vector3.forward;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[48];

        /// <summary>Bala instantânea. Devolve cada inimigo uma vez, na ordem, e o ponto onde ela parou.</summary>
        protected static List<Acerto> Raio(Vector3 from, Vector3 direction, float range, int pierce, bool throughWalls, out Vector3 end, out RaycastHit wall)
        {
            wall = default;
            float reach = range;
            if (!throughWalls && Physics.Raycast(from, direction, out wall, range, Camadas.Solido, QueryTriggerInteraction.Ignore)) reach = wall.distance;
            end = from + direction * reach;
            var found = new List<Acerto>();
            var enemies = new List<Inimigo>();
            // Um raio fino acha a cabeça; um mais gordo perdoa quem errou por um dedo.
            for (int pass = 0; pass < 2 && enemies.Count == 0; pass++)
            {
                int count = pass == 0 ? Physics.RaycastNonAlloc(from, direction, Hits, reach, 1 << Camadas.Inimigo, QueryTriggerInteraction.Collide)
                    : Physics.SphereCastNonAlloc(from, 0.16f, direction, Hits, reach, 1 << Camadas.Inimigo, QueryTriggerInteraction.Collide);
                System.Array.Sort(Hits, 0, count, Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance)));
                for (int i = 0; i < count; i++)
                {
                    if (!Hits[i].collider.TryGetComponent(out Alvo zone) || zone.Dono == null || !zone.Dono.Vivo) continue;
                    Vector3 point = Hits[i].distance > 0f ? Hits[i].point : zone.transform.position;
                    int at = enemies.IndexOf(zone.Dono);
                    if (at >= 0)
                    {
                        // A cápsula do corpo vem antes da cabeça: vale o ponto fraco.
                        if (zone.Fraco && pass == 0) { Acerto better = found[at]; better.Marcas |= Acerto.Fraco; better.Ponto = point; found[at] = better; }
                        continue;
                    }
                    if (enemies.Count >= pierce) continue;
                    enemies.Add(zone.Dono);
                    found.Add(new Acerto { Alvo = zone.Dono.NetworkObjectId, Ponto = point, Marcas = zone.Fraco && pass == 0 ? Acerto.Fraco : (byte)0 });
                }
            }
            if (found.Count >= pierce && found.Count > 0) end = found[found.Count - 1].Ponto;
            return found;
        }

        protected static void Marca(in RaycastHit wall, Vector3 end)
        {
            if (wall.collider != null && (wall.point - end).sqrMagnitude < 0.01f) Fx.Impact(wall.point, wall.normal, Mundo.Superficie);
        }

        /// <summary>O mesmo ataque, mostrado na tela dos outros jogadores.</summary>
        public static void VistoDeFora(Jogador p, Boneco body, ModeloArma gun, Ataque tipo, Vector3 a, Vector3 b, float carga)
        {
            Ficha f = p.Ficha;
            Vector3 muzzle = gun.Muzzle != null ? gun.Muzzle.position : p.Peito;
            switch (tipo)
            {
                case Ataque.Tiro:
                    if (carga > 0.5f && gun.Muzzle2 != null) muzzle = gun.Muzzle2.position;
                    RastroDeBala(muzzle, b, f, Classe.Pistoleiro);
                    Sfx.Shot("Revolver", muzzle, false);
                    body.Play("Tiro");
                    break;
                case Ataque.TiroFantasma: Fx.Line(a, b, new Color(1f, 0.75f, 0.3f, 0.8f), 0.03f, 0.12f); break;
                case Ataque.Fuzil:
                    RastroDeBala(muzzle, b, f, Classe.Soldado);
                    Sfx.Shot("Fuzil", muzzle, false, 0.8f);
                    gun.SpinSpeed = 1500f;
                    body.Play("Tiro");
                    break;
                case Ataque.Trilho:
                    Fx.Play(FxKind.Rail, muzzle, b, 1f);
                    Sfx.Shot("FuzilDePrecisao", muzzle, false, 1f, 0.8f);
                    body.Play("Tiro");
                    break;
                case Ataque.Golpe:
                case Ataque.GolpeForte:
                    body.Play(tipo == Ataque.GolpeForte ? "GolpeForte" : carga >= 2f ? "Golpe3" : carga >= 1f ? "Golpe2" : "Golpe1");
                    Sfx.At(p.Peito, ProceduralAudio.Swing((int)Mathf.Min(2, carga)), 0.6f);
                    break;
                case Ataque.Onda: Projetil.Onda(p, a, b, carga, false); break;
                case Ataque.Investida: Sfx.At(p.Peito, ProceduralAudio.Dash(), 0.8f, 40f, 0.7f); break;
                case Ataque.Flecha:
                    Projetil.Flecha(p, a, b, carga, false);
                    Sfx.At(a, ProceduralAudio.BowShot(), 0.6f);
                    body.Play("Tiro");
                    break;
                case Ataque.Carga: Projetil.Granada(p, a, b, false); body.Play("Golpe1"); break;
                case Ataque.Dinamite: Projetil.Dinamite(p, a, b, false); body.Play("Golpe1"); break;
                case Ataque.Escopeta:
                    Escopeta.Leque(f, muzzle, b);
                    Sfx.Shot("FuzilDePrecisao", muzzle, false, 0.9f, 0.62f);
                    body.Play("Tiro");
                    break;
                case Ataque.Duelo:
                    Fx.Line(muzzle, b, new Color(1f, 0.3f, 0.15f, 1f), 0.07f, 0.25f);
                    Sfx.Shot("Revolver", muzzle, false, 1f, 0.85f);
                    body.Play("Tiro");
                    break;
                case Ataque.Estocada:
                    Lanca.Risco(f, a, (b - a).normalized);
                    body.Play("Tiro");
                    Sfx.At(p.Peito, ProceduralAudio.Swing(0), 0.6f, 45f, 1.2f);
                    break;
                case Ataque.LancaVoa: Projetil.Lanca(p, a, b, carga, false); body.Play("Golpe3"); break;
                case Ataque.Faca:
                    Projetil.Leque(p, a, b, (int)carga / 100, carga % 100f, false);
                    Sfx.At(a, ProceduralAudio.Swing(0), 0.35f, 30f, 1.6f);
                    body.Play("Tiro");
                    break;
                case Ataque.Chama:
                    LancaChamas.Jato(f, muzzle, (b - muzzle).normalized, carga, 16);
                    Sfx.At(muzzle, ProceduralAudio.Flame(), 0.45f, 40f, Random.Range(0.9f, 1.1f));
                    break;
                case Ataque.Segunda: body.Play(p.Classe == Classe.Cavaleiro ? "Golpe3" : "Golpe1"); break;
            }
        }

        protected static void RastroDeBala(Vector3 from, Vector3 to, Ficha f, Classe c)
        {
            Color color = new Color(1f, 0.85f, 0.5f, 0.85f);
            float width = 0.022f;
            if (c == Classe.Pistoleiro)
            {
                if (f.Path == 0) { color = new Color(0.35f, 0.9f, 1f, 1f); width = 0.03f + f.Level * 0.014f; }
                else if (f.Path == 1) { color = new Color(1f, 0.45f, 0.1f, 1f); width = 0.04f + f.Level * 0.03f; }
                else if (f.Path == 2) { color = new Color(1f, 0.8f, 0.3f, 1f); width = 0.03f; }
            }
            else if (f.Path == 0) { color = Color.Lerp(new Color(1f, 0.8f, 0.4f, 0.9f), new Color(1f, 0.35f, 0.08f, 1f), f.Level / 4f); width = 0.024f + f.Level * 0.006f; }
            else if (f.Path == 1) { color = new Color(1f, 0.9f, 0.4f, 1f); width = 0.03f + f.Level * 0.016f; }
            Fx.Line(from, to, color, width, 0.07f + width);
            Fx.Glow(from, Vector3.zero, new Color(1f, 0.75f, 0.35f), 0.28f + width * 2f, 0.05f);
            Fx.Flash(from, new Color(1f, 0.7f, 0.35f), 5f, 7f, 0.05f);
        }
    }

    public sealed class Revolver : Arma
    {
        int _ammo;
        float _next, _reload, _burstNext;
        int _burst;
        bool _left;

        public Revolver(Jogador p) : base(p) => _ammo = Drum;

        int Drum => F.Is(2) ? 12 : 6;
        float ReloadSeconds => 1.15f * F.Cooldown;
        public override string Municao => $"{_ammo}/{Drum}";
        public override float Recarregando => _reload > 0f ? 1f - _reload / ReloadSeconds : 0f;
        public override void OnBuild() { _ammo = Drum; _reload = 0f; }

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            if (_reload > 0f)
            {
                _reload -= dt;
                if (_reload <= 0f) { _ammo = Drum; Sfx.Flat(ProceduralAudio.MagazineIn(), 0.5f); }
            }
            V.ReloadT = Recarregando;
            if (_burst > 0)
            {
                _burstNext -= dt;
                while (_burst > 0 && _burstNext <= 0f)
                {
                    _burstNext += 0.055f;
                    _burst--;
                    Atira(2.2f);
                    if (_burst == 0) { _ammo = Drum; _next = 0.2f; }
                }
                return;
            }
            bool auto = F.Is(2, 2);
            if ((auto ? cmd.FireHeld : cmd.FireDown || cmd.FireHeld && _next < -0.12f) && _next <= 0f && _reload <= 0f)
            {
                if (_ammo > 0)
                {
                    _ammo--;
                    _next = F.Path == 2 ? (auto ? 0.115f : 0.17f) : F.Is(1, 4) ? 0.5f : 0.27f;
                    Atira(auto ? 1.1f : 0.25f);
                }
                if (_ammo == 0) Recarrega();
            }
            if (cmd.Reload && _ammo < Drum) Recarrega();
        }

        void Recarrega()
        {
            if (_reload > 0f) return;
            _reload = ReloadSeconds;
            Sfx.Flat(ProceduralAudio.MagazineOut(), 0.5f);
        }

        void Atira(float spread)
        {
            bool dual = F.Is(2);
            bool left = dual && _left;
            _left = !_left;
            Transform muzzle = left ? V.M.Muzzle2 : V.M.Muzzle;
            V.Kick(F.Path == 1 ? 0.7f + F.Level * 0.15f : dual ? 0.6f : 0.85f, left);
            V.TurnDrum();
            int lines = F.Is(2, 3) ? 2 : 1;
            for (int i = 0; i < lines; i++)
            {
                Vector3 direction = Spread(spread + i * 0.9f);
                List<Acerto> hits = Raio(Cam.position, direction, 90f, 1, false, out Vector3 end, out RaycastHit wall);
                RastroDeBala(muzzle.position, end, F, Classe.Pistoleiro);
                Marca(wall, end);
                P.AtacarRpc(new Golpe { Tipo = Ataque.Tiro, Origem = Cam.position, Direcao = direction, Fim = end, Acertos = hits.ToArray() });
                P.MostrarRpc(Ataque.Tiro, muzzle.position, end, left ? 1f : 0f);
            }
            if (F.Is(2, 4)) Fantasmas();
            Sfx.Shot("Revolver", muzzle.position, true, F.Is(1, 4) ? 1.25f : 1f, F.Is(1, 4) ? 0.72f : 1f);
            Recoil(F.Path == 1 ? 1f + F.Level * 0.5f : dual ? 0.45f : 0.9f, 0.25f);
            Fx.Shake(F.Is(1, 4) ? 0.5f : 0.16f);
        }

        /// <summary>Os quatro revólveres flutuantes escolhem alvos perto da mira.</summary>
        void Fantasmas()
        {
            var targets = new List<Inimigo>();
            foreach (Inimigo e in Inimigo.Todos)
                if (e.Vivo && Vector3.Angle(Cam.forward, e.Centro - Cam.position) < 50f && !Physics.Linecast(Cam.position, e.Centro, Camadas.Solido)) targets.Add(e);
            targets.Sort((a, b) => Vector3.Angle(Cam.forward, a.Centro - Cam.position).CompareTo(Vector3.Angle(Cam.forward, b.Centro - Cam.position)));
            var hits = new List<Acerto>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 from = V.M.Orbit.Count > i ? V.M.Orbit[i].position : Cam.position, to = Cam.position + Cam.forward * 30f + Random.insideUnitSphere * 2f;
                if (targets.Count > 0)
                {
                    Inimigo e = targets[i % targets.Count];
                    to = e.Centro + Random.insideUnitSphere * 0.2f;
                    hits.Add(new Acerto { Alvo = e.NetworkObjectId, Ponto = to });
                }
                Fx.Line(from, to, new Color(1f, 0.75f, 0.3f, 0.8f), 0.03f, 0.1f);
                P.MostrarRpc(Ataque.TiroFantasma, from, to, 0f);
            }
            if (hits.Count > 0) P.AtacarRpc(new Golpe { Tipo = Ataque.TiroFantasma, Origem = Cam.position, Direcao = Cam.forward, Fim = hits[0].Ponto, Acertos = hits.ToArray() });
        }

        protected override bool Habilidade()
        {
            _burst = Drum;
            _burstNext = _reload = 0f;
            return true;
        }
    }

    /// <summary>O que o Cavaleiro faz com qualquer arma: bloquear e investir com o escudo.</summary>
    public abstract class ComEscudo : Arma
    {
        protected float Bash;
        protected bool Blocking;
        Vector3 _bashDirection;
        readonly HashSet<ulong> _bashed = new HashSet<ulong>();

        protected ComEscudo(Jogador p) : base(p) { }

        /// <summary>Larga o golpe que estava no meio.</summary>
        protected abstract void Larga();

        protected void Bloqueia(bool want, float dt)
        {
            Blocking = want;
            V.BlockT = Mathf.MoveTowards(V.BlockT, want ? 1f : 0f, dt * 9f);
            V.BashT = 0f;
        }

        protected override bool Habilidade()
        {
            Bash = 0.42f;
            Larga();
            _bashed.Clear();
            _bashDirection = P.Frente;
            Sfx.Flat(ProceduralAudio.Dash(), 0.8f, 0.7f);
            P.MostrarRpc(Ataque.Investida, P.Peito, P.Frente, 0f);
            return true;
        }

        protected void Bate(float dt)
        {
            Bash -= dt;
            V.BashT = 1f;
            V.Swing = -1;
            P.Move.Forced = Bash > 0f ? _bashDirection * 19f : Vector3.zero;
            var hits = new List<Acerto>();
            foreach (Inimigo e in Inimigo.Todos)
            {
                Vector3 to = e.Centro - P.Peito;
                if (!e.Vivo || _bashed.Contains(e.NetworkObjectId) || to.magnitude > 2f + e.Raio || Vector3.Dot(to, _bashDirection) < 0f) continue;
                _bashed.Add(e.NetworkObjectId);
                hits.Add(new Acerto { Alvo = e.NetworkObjectId, Ponto = e.Centro - to.normalized * e.Raio });
            }
            if (hits.Count == 0) return;
            P.AtacarRpc(new Golpe { Tipo = Ataque.Investida, Origem = P.Peito, Direcao = _bashDirection, Fim = P.Peito, Acertos = hits.ToArray() });
            V.Kick(0.8f, true);
            Fx.Shake(0.6f);
            Sfx.Flat(ProceduralAudio.Clang(), 0.6f, 0.8f);
        }
    }

    public sealed class Espada : ComEscudo
    {
        static readonly float[] Seconds = { 0.36f, 0.34f, 0.48f, 0.55f };
        const float ChargeSeconds = 0.75f;
        int _step = -1, _nextStep;
        float _t, _sinceSwing, _held, _charge;
        bool _queued, _hitDone, _ready;

        public Espada(Jogador p) : base(p) { }

        public override Pose Flags => (Blocking ? Pose.Bloqueando : 0) | (Bash > 0f ? Pose.Investindo : 0) | (_charge > 0f ? Pose.Carregando : 0);
        public override float MoveScale => Blocking ? 0.55f : _charge > 0f ? 0.75f : 1f;
        public override float Carga => _charge;

        protected override void Step(in Comando cmd, float dt)
        {
            if (V.Frozen) return; // parada no acerto
            if (Bash > 0f) { Bate(dt); return; }
            _sinceSwing += dt;
            Bloqueia(cmd.AltHeld && _step < 0 && _charge <= 0f, dt);

            if (_step >= 0)
            {
                if (cmd.FireDown) _queued = true;
                _t += dt / (Seconds[_step] * Mathf.Lerp(1f, F.Cooldown, 0.4f));
                if (!_hitDone && _t >= 0.3f) Acerta();
                if (_t >= 1f)
                {
                    _step = -1;
                    _sinceSwing = 0f;
                    if (_queued) Comeca(_nextStep);
                }
                V.Swing = _step;
                V.SwingT = _t;
                return;
            }
            V.Swing = -1;
            if (_sinceSwing > 0.7f) _nextStep = 0;
            // Um toque golpeia na hora; continuar segurando carrega o golpe forte.
            if (cmd.FireDown && !Blocking) { _held = 0f; Comeca(_nextStep); return; }
            if (cmd.FireHeld && !Blocking)
            {
                _held += dt;
                if (_held > 0.08f)
                {
                    if (_charge <= 0f) { Sfx.Flat(ProceduralAudio.Charge(), 0.35f); _ready = false; }
                    _charge = Mathf.Min(1f, _charge + dt / (ChargeSeconds * F.Cooldown));
                    if (_charge >= 1f && !_ready) { _ready = true; Sfx.Flat(ProceduralAudio.Ready(), 0.45f); }
                }
            }
            else
            {
                if (_charge > 0.35f) { _step = 3; _t = 0f; _hitDone = _queued = false; Sfx.Flat(ProceduralAudio.Swing(2), 0.7f, 0.8f); Avanca(5f); }
                else _charge = 0f;
                _held = 0f;
            }
            V.ChargeT = _step == 3 ? 0f : _charge;
        }

        void Comeca(int step)
        {
            _step = step;
            _nextStep = (step + 1) % 3;
            _t = 0f;
            _charge = 0f;
            V.ChargeT = 0f;
            _queued = _hitDone = false;
            Sfx.Flat(ProceduralAudio.Swing(step), 0.55f, Random.Range(0.94f, 1.06f));
            Avanca(step == 2 ? 4.5f : 2.8f);
        }

        /// <summary>Puxa um pouco o corpo na direção do alvo próximo.</summary>
        void Avanca(float power)
        {
            foreach (Inimigo e in Inimigo.Todos)
            {
                Vector3 to = e.transform.position - P.transform.position; to.y = 0f;
                if (!e.Vivo || to.magnitude > 5.5f + e.Raio || to.magnitude < 1.6f + e.Raio || Vector3.Angle(P.Frente, to) > 40f) continue;
                P.Move.Push(to.normalized * power);
                return;
            }
        }

        void Acerta()
        {
            _hitDone = true;
            bool heavy = _step == 3;
            float reach = (heavy ? 3.4f : 2.9f) + V.M.BladeLength * 0.45f, arc = heavy ? 85f : 65f;
            Vector3 eye = Cam.position, forward = Cam.forward;
            var hits = new List<Acerto>();
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo) continue;
                Vector3 to = e.Centro - eye, flat = to; flat.y = 0f;
                if (flat.magnitude > reach + e.Raio || Mathf.Abs(to.y) > 2.4f + e.Raio || flat.magnitude > e.Raio + 0.4f && Vector3.Angle(P.Frente, flat) > arc) continue;
                if (Physics.Linecast(eye, e.Centro, Camadas.Solido)) continue;
                Vector3 point = e.Centro - to.normalized * e.Raio * 0.8f;
                byte marks = 0;
                foreach (Alvo zone in e.Zonas) if (zone.Fraco && Vector3.Distance(zone.transform.position, eye + forward * Mathf.Min(reach, to.magnitude)) < zone.Alcance + 0.5f) { marks = Acerto.Fraco; point = zone.transform.position; }
                hits.Add(new Acerto { Alvo = e.NetworkObjectId, Ponto = point, Marcas = marks });
                Fx.Sparks(point, -forward, F.Path == 0 ? new Color(1f, 0.1f, 0.1f) : F.Path == 1 ? Fx.Energy : new Color(1f, 0.85f, 0.5f), heavy ? 26 : 14, heavy ? 1.6f : 1.1f);
            }
            float combo = heavy ? _charge : _step;
            Rastro(heavy);
            P.AtacarRpc(new Golpe { Tipo = heavy ? Ataque.GolpeForte : Ataque.Golpe, Origem = eye, Direcao = P.Frente, Fim = eye + forward * reach, Carga = combo, Acertos = hits.ToArray() });
            P.MostrarRpc(heavy ? Ataque.GolpeForte : Ataque.Golpe, eye, eye + forward * reach, _step);
            if (hits.Count > 0)
            {
                V.Freeze(heavy ? 0.11f : _step == 2 ? 0.08f : 0.055f);
                Fx.Shake(heavy ? 0.75f : _step == 2 ? 0.5f : 0.34f);
                Sfx.Flat(heavy || _step == 2 ? ProceduralAudio.HeavySlash() : ProceduralAudio.Slash(), heavy ? 0.85f : 0.65f, Random.Range(0.92f, 1.08f));
            }
            Ondas(heavy);
            if (heavy) _charge = 0f;
        }

        /// <summary>Meia-lua de luz que mostra por onde a lâmina passou.</summary>
        void Rastro(bool heavy)
        {
            Color c = F.Path == 0 ? new Color(1f, 0.08f, 0.08f, 0.5f) : F.Path == 1 ? new Color(0.25f, 0.8f, 1f, 0.6f) : new Color(1f, 0.95f, 0.8f, 0.3f);
            float roll = _step switch { 0 => 12f, 1 => 168f, 2 => 92f, _ => -20f };
            Projetil.RastroDeGolpe(Cam, c, roll, 1.5f + V.M.BladeLength * 0.7f + (heavy ? 0.6f : 0f));
        }

        void Ondas(bool heavy)
        {
            if (!F.Is(1) || F.Level == 1 && _step != 2 && !heavy) return;
            float size = (F.Level switch { 1 => 0.9f, 2 => 1f, 3 => 1.7f, _ => 3f }) * F.Area * (heavy ? 1.25f : 1f);
            int count = F.Level >= 4 ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, (i - (count - 1) * 0.5f) * 24f, 0f) * Cam.forward, from = Cam.position + direction * 0.8f + Vector3.down * 0.25f;
                Projetil.Onda(P, from, direction, size, true);
                P.MostrarRpc(Ataque.Onda, from, direction, size);
            }
            Sfx.Flat(ProceduralAudio.EnergyWave(), 0.4f, 1.15f - size * 0.12f);
        }

        protected override void Larga() { _step = -1; _charge = 0f; }
    }

    public sealed class FuzilDoSoldado : Arma
    {
        float _ammo, _next, _reload, _heat;

        public FuzilDoSoldado(Jogador p) : base(p) => _ammo = Magazine;

        bool Rail => F.Is(1, 4);
        bool Endless => F.Is(0, 4);
        int Magazine => Rail ? 12 : F.Path == 0 ? F.Level switch { 1 => 60, 2 => 90, _ => 150 } : 30;
        float ReloadSeconds => 1.6f * F.Cooldown;
        public override string Municao => Endless ? "∞" : $"{Mathf.CeilToInt(_ammo)}/{Magazine}";
        public override float Recarregando => _reload > 0f ? 1f - _reload / ReloadSeconds : 0f;
        public override float Carga => F.Is(0, 3) ? _heat : 0f;
        public override float MoveScale => P.Has(Pose.Mirando) ? 0.7f : F.Is(0, 3) && _heat > 0.2f ? 0.85f : 1f;
        public override void OnBuild() { _ammo = Magazine; _reload = 0f; }

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            if (_reload > 0f)
            {
                _reload -= dt;
                if (_reload <= 0f) { _ammo = Magazine; Sfx.Flat(ProceduralAudio.MagazineIn(), 0.5f); }
            }
            V.ReloadT = Recarregando;
            V.AimT = Mathf.MoveTowards(V.AimT, cmd.AltHeld && _reload <= 0f ? 1f : 0f, dt * 7f);
            bool firing = cmd.FireHeld && _reload <= 0f && (_ammo >= 1f || Endless);
            _heat = Mathf.MoveTowards(_heat, firing ? 1f : 0f, dt * (firing ? 0.8f : 1.3f));
            float rpm = Rail ? 200f / F.Cooldown : F.Path == 0 ? F.Level switch { 1 => 720f, 2 => 880f, 3 => Mathf.Lerp(550f, 1150f, _heat), _ => Mathf.Lerp(800f, 1700f, _heat) } : 600f;
            if (firing)
            {
                V.M.SpinSpeed = 400f + rpm;
                while (_next <= 0f && (_ammo >= 1f || Endless))
                {
                    _next = Mathf.Max(_next, -0.02f) + 60f / rpm;
                    if (!Endless) _ammo--;
                    Atira();
                }
            }
            else _next = Mathf.Max(0f, _next);
            if (_reload <= 0f && !Endless && (_ammo < 1f || cmd.Reload && _ammo < Magazine))
            {
                _reload = ReloadSeconds;
                Sfx.Flat(ProceduralAudio.MagazineOut(), 0.5f);
            }
        }

        void Atira()
        {
            float spread = Rail ? 0f : Mathf.Lerp(1f, 0.2f, V.AimT) + (F.Path == 0 ? F.Level * 0.45f : 0f);
            Vector3 direction = Spread(spread);
            int pierce = F.Path == 1 ? F.Level == 1 ? 3 : 30 : F.Is(0, 4) ? 2 : 1;
            List<Acerto> hits = Raio(Cam.position, direction, 95f, pierce, Rail, out Vector3 end, out RaycastHit wall);
            Vector3 muzzle = V.M.Muzzle.position;
            Ataque kind = Rail ? Ataque.Trilho : Ataque.Fuzil;
            if (Rail)
            {
                Fx.Play(FxKind.Rail, muzzle, end, 1f);
                Sfx.Shot("FuzilDePrecisao", muzzle, true, 1.2f, 0.8f);
                Sfx.Flat(ProceduralAudio.Zap(), 0.5f, 0.8f);
                Fx.Shake(0.55f);
                V.Kick(1.2f);
                Recoil(1.7f, 0.3f);
            }
            else
            {
                RastroDeBala(muzzle, end, F, Classe.Soldado);
                Marca(wall, end);
                Sfx.Shot("Fuzil", muzzle, true, F.Path == 0 ? 0.62f : 0.8f);
                Fx.Casing(V.M.Right.TransformPoint(0.05f, 0.03f, 0f), Cam.rotation);
                Fx.Shake(F.Is(0, 4) ? 0.24f : 0.1f);
                V.Kick(0.42f);
                Recoil(F.Path == 0 ? 0.14f : 0.24f, 0.16f);
            }
            P.AtacarRpc(new Golpe { Tipo = kind, Origem = Cam.position, Direcao = direction, Fim = end, Acertos = hits.ToArray() });
            P.MostrarRpc(kind, muzzle, end, 0f);
        }

        protected override bool Habilidade() => Cargas();
    }

    public sealed class Arco : Arma
    {
        float _draw, _next;
        bool _full;

        public Arco(Jogador p) : base(p) { }

        float DrawSeconds => (F.Path == 2 ? 0.8f + F.Level * 0.06f : 0.62f) * F.Cooldown;
        public override float Carga => _draw;
        public override Pose Flags => _draw > 0f ? Pose.Carregando : 0;
        public override float MoveScale => _draw > 0f ? 0.85f : 1f;
        public override string Municao => "";

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            V.HasArrow = _next < 0.12f;
            if (cmd.FireHeld && _next <= 0f)
            {
                if (_draw <= 0f) { Sfx.Flat(ProceduralAudio.BowPull(), 0.35f, 1f / Mathf.Max(0.5f, DrawSeconds)); _full = false; }
                _draw = Mathf.Min(1f, _draw + dt / DrawSeconds);
                if (_draw >= 1f && !_full) { _full = true; Sfx.Flat(ProceduralAudio.Ready(), 0.3f, 1.3f); }
            }
            else if (_draw > 0f)
            {
                if (_draw > 0.18f) Solta();
                _draw = 0f;
            }
            V.DrawT = _draw;
        }

        void Solta()
        {
            int count = F.Path == 0 ? F.Level switch { 1 => 3, 2 => 5, 3 => 9, _ => 20 } : 1;
            float fan = F.Path == 0 ? F.Level switch { 1 => 7f, 2 => 14f, 3 => 26f, _ => 58f } : 0f;
            Vector3 aim = Physics.Raycast(Cam.position, Cam.forward, out RaycastHit hit, 90f, Camadas.Tiro, QueryTriggerInteraction.Collide) && hit.distance > 3f ? hit.point : Cam.position + Cam.forward * 60f;
            for (int i = 0; i < count; i++)
            {
                float side = count == 1 ? 0f : ((float)i / (count - 1) - 0.5f) * fan, up = F.Is(0, 4) ? (i % 3 - 1) * 3f : 0f;
                Vector3 from = Cam.position + Cam.right * -0.06f + Cam.up * -0.08f + Cam.forward * 0.5f;
                Vector3 direction = Quaternion.AngleAxis(side, Cam.up) * Quaternion.AngleAxis(up, Cam.right) * (aim - from).normalized;
                Projetil.Flecha(P, from, direction, _draw, true);
                P.MostrarRpc(Ataque.Flecha, from, direction, _draw);
            }
            bool giant = F.Path == 2 && _draw >= 0.98f;
            Sfx.Flat(ProceduralAudio.BowShot(), 0.65f, giant ? 1.05f - F.Level * 0.14f : 1.05f);
            if (giant && F.Level >= 3) Sfx.Flat(ProceduralAudio.Smash(), 0.5f, 1.3f);
            V.Kick(0.6f + _draw * 0.5f);
            Fx.Shake(giant ? 0.25f + F.Level * 0.14f : 0.14f * _draw);
            Recoil(0.5f + _draw * 0.6f, 0.1f);
            _next = 0.24f * F.Cooldown;
        }

        protected override bool Habilidade() => PoeArmadilha();
    }
}
