using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    public enum Ato : byte { Golpe, Mira, Dispara, Pancada, PancadaFim, Espadada, EspadadaFim, Investida, Invocar, Cabeca, Urro, Rajada, Bomba, Bote, Latido, Laser, Pisao, PisaoFim, Misseis, PerdeBraco, Choque, Acende, Corrente, Giro, Arremesso, Rola, Pousa, Duelo, Ferrao, Pinca, Cuspe, Enterra, Emerge }

    /// <summary>A cabeça de um inimigo. Roda só no host.</summary>
    public abstract class Cerebro
    {
        protected readonly Inimigo E;
        protected Jogador Target;
        float _nextTarget, _nextPath;
        protected float Busy, Cooldown;
        protected System.Action Pending;

        public virtual float Pressa => 1f;
        public virtual bool Furia => false;

        protected Cerebro(Inimigo e) => E = e;

        public static Cerebro Para(Inimigo e) => e.Kind switch
        {
            Bicho.Esqueleto => new Esqueleto(e), Bicho.Besteiro => new Besteiro(e), Bicho.Brutamontes => new Brutamontes(e), Bicho.Rei => new Rei(e),
            Bicho.Robo => new Robo(e), Bicho.Drone => new Drone(e), Bicho.Cao => new Cao(e), Bicho.Barril or Bicho.Mina or Bicho.Dinamiteiro => new Kamikaze(e),
            Bicho.Espectro or Bicho.Antena or Bicho.Totem => new Suporte(e), Bicho.Carcereiro => new Carcereiro(e), Bicho.Compactador => new Compactador(e), Bicho.Saqueador => new Saqueador(e), Bicho.Bandoleiro => new Bandoleiro(e), Bicho.Tatu => new Tatu(e), Bicho.Xerife => new Xerife(e), Bicho.Escorpiao => new Escorpiao(e), _ => new Guindaste(e)
        };

        protected Transform T => E.transform;
        protected float Dmg => E.Dados.Damage * E.DanoVezes;
        protected float Distance => Target == null ? 999f : Vector3.Distance(Flat(Target.transform.position), Flat(T.position)) - E.Raio;
        protected static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        protected Vector3 ToTarget => Target == null ? T.forward : Flat(Target.transform.position - T.position).normalized;

        public void Tick(float dt, bool stopped)
        {
            if (Time.time > _nextTarget || Target == null || !Target.Vivo) Choose();
            if (stopped) return;
            Cooldown -= dt * E.Ritmo;
            if (Busy > 0f)
            {
                Busy -= dt;
                During(dt);
                if (Busy <= 0f && Pending != null) { System.Action go = Pending; Pending = null; go(); }
                return;
            }
            if (Target == null) { Stop(); return; }
            Think(dt);
        }

        void Choose()
        {
            _nextTarget = Time.time + Random.Range(0.7f, 1.4f);
            Jogador best = null;
            float score = float.MaxValue;
            foreach (Jogador p in Jogador.Todos)
            {
                if (!p.Vivo) continue;
                float d = Vector3.Distance(p.transform.position, T.position) * (p == Target ? 0.75f : 1f);
                if (d >= score) continue;
                score = d;
                best = p;
            }
            Target = best;
        }

        protected abstract void Think(float dt);
        protected virtual void During(float dt) { }
        public virtual void Interromper() { if (Busy > 0f && Pending != null) { Pending = null; Busy = 0.2f; Cooldown = Mathf.Max(Cooldown, 0.8f); } }
        public virtual void Ferido(float left) { }

        /// <summary>Avisa, espera e só então faz.</summary>
        protected void Prepare(Ato act, float seconds, Vector3 a, Vector3 b, System.Action then)
        {
            Stop();
            Busy = seconds;
            Pending = then;
            E.AvisoRpc(act, a, b, seconds);
        }

        protected void Face(Vector3 direction, float speed, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f) T.rotation = Quaternion.RotateTowards(T.rotation, Quaternion.LookRotation(direction), speed * dt);
        }

        protected void Go(Vector3 to, float dt)
        {
            if (!E.Agent.isOnNavMesh) return;
            if (Time.time > _nextPath)
            {
                _nextPath = Time.time + Random.Range(0.12f, 0.22f);
                E.Agent.isStopped = false;
                E.Agent.SetDestination(to);
            }
            Face(E.Agent.desiredVelocity.sqrMagnitude > 0.3f ? E.Agent.desiredVelocity : ToTarget, 540f, dt);
        }

        protected void Stop()
        {
            if (!E.Agent.isOnNavMesh) return;
            E.Agent.isStopped = true;
            E.Agent.velocity = Vector3.zero;
        }

        protected bool Sees(Jogador p) => p != null && !Physics.Linecast(E.Centro, p.Peito, Camadas.Solido, QueryTriggerInteraction.Ignore);

        /// <summary>Fere quem está no círculo. "height" deixa pular por cima de onda no chão.</summary>
        protected bool Area(Vector3 at, float radius, float damage, float push = 0f, float height = 3.5f)
        {
            bool any = false;
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                Vector3 to = p.transform.position - at;
                if (new Vector2(to.x, to.z).magnitude > radius + 0.35f || Mathf.Abs(to.y) > height) continue;
                any |= p.ServerHit(damage, at, E, true, push > 0f ? Flat(to).normalized * push + Vector3.up * push * 0.45f : default);
            }
            return any;
        }

        /// <summary>Lugar bom para atirar: a uma certa distância, com visão.</summary>
        protected Vector3 Spot(float min, float max)
        {
            Vector3 center = Target.transform.position;
            for (int i = 0; i < 8; i++)
            {
                Vector3 at = center + Quaternion.Euler(0f, Random.Range(-100f, 100f), 0f) * -ToTarget * Random.Range(min, max);
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                if (!Physics.Linecast(hit.position + Vector3.up * 1.4f, Target.Peito, Camadas.Solido)) return hit.position;
            }
            return center;
        }

        protected Vector3 Lead(float speed, float amount)
        {
            float time = Vector3.Distance(E.Centro, Target.Peito) / speed;
            Vector3 v = Target.Velocidade; v.y = 0f;
            return Target.Peito + v * time * amount;
        }
    }

    sealed class Esqueleto : Cerebro
    {
        public Esqueleto(Inimigo e) : base(e) => Cooldown = Random.Range(0f, 0.5f);

        protected override void Think(float dt)
        {
            if (Distance > 1.5f) { Go(Target.transform.position, dt); return; }
            Face(ToTarget, 540f, dt);
            Stop();
            if (Cooldown > 0f) return;
            Prepare(Ato.Golpe, 0.52f, T.position, T.forward, () =>
            {
                Cooldown = Random.Range(0.8f, 1.4f);
                Busy = 0.35f;
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    Vector3 to = Flat(p.transform.position - T.position);
                    if (to.magnitude < 2.5f && Vector3.Angle(T.forward, to) < 60f && Mathf.Abs(p.transform.position.y - T.position.y) < 1.7f) { p.ServerHit(Dmg, E.Centro, E, false, T.forward * 3f); break; }
                }
            });
        }

        protected override void During(float dt) { if (Pending != null && Busy > 0.2f) Face(ToTarget, 240f, dt); }
    }

    sealed class Besteiro : Cerebro
    {
        Vector3 _spot;
        float _repath;
        public Besteiro(Inimigo e) : base(e) => Cooldown = Random.Range(0.6f, 1.6f);

        protected override void Think(float dt)
        {
            float d = Distance;
            if (d < 6.5f || d > 22f || !Sees(Target) || Time.time < _repath && Vector3.Distance(T.position, _spot) > 1f)
            {
                if (Time.time > _repath) { _repath = Time.time + 2f; _spot = Spot(10f, 16f); }
                Go(_spot, dt);
                if (Vector3.Distance(T.position, _spot) > 1f && d > 3f) { if (Cooldown > -1.5f || !Sees(Target)) return; }
            }
            Stop();
            Face(ToTarget, 540f, dt);
            if (Cooldown > 0f || !Sees(Target)) return;
            Prepare(Ato.Mira, 0.95f, E.Centro, Target.Peito, () =>
            {
                Cooldown = Random.Range(1.4f, 2.4f);
                Busy = 0.3f;
                if (Target == null) return;
                Vector3 from = E.Centro + T.forward * 0.8f + Vector3.up * 0.25f;
                Partida.Atual.TiroInimigo(E, TiroTipo.Virote, from, (Lead(30f, 0.6f) - from).normalized * 30f, Dmg);
            });
        }

        protected override void During(float dt) { if (Pending != null) Face(ToTarget, 200f, dt); }
    }

    sealed class Brutamontes : Cerebro
    {
        public Brutamontes(Inimigo e) : base(e) { }

        protected override void Think(float dt)
        {
            if (Distance > 2.1f) { Go(Target.transform.position, dt); return; }
            Face(ToTarget, 130f, dt); // vira devagar: dá para chegar nas costas
            Stop();
            if (Cooldown > 0f || Vector3.Angle(T.forward, ToTarget) > 40f) return;
            Vector3 at = T.position + T.forward * 2.3f;
            Prepare(Ato.Pancada, 1.05f, at, Vector3.one * 3.1f, () =>
            {
                Cooldown = 1.5f;
                Busy = 0.8f;
                Partida.Atual.FxRpc(FxKind.Smash, at, default, 3.1f);
                Area(at, 3.1f, Dmg, 9f);
            });
        }
    }

    sealed class Rei : Cerebro
    {
        bool _fury, _charging;
        float _summon = 9f, _head = 3f, _chargeCd = 4f;
        Vector3 _way;
        readonly List<Jogador> _hit = new List<Jogador>();

        public Rei(Inimigo e) : base(e) => Cooldown = 1.5f;
        public override float Pressa => _fury ? 1.45f : 1f;
        public override bool Furia => _fury;

        public override void Ferido(float left)
        {
            if (_fury || left > 0.5f) return;
            _fury = true;
            E.AvisoRpc(Ato.Urro, T.position, default, 1.4f);
            Pending = null;
            _charging = false;
            Stop();
            Busy = 1.4f;
            _head = 0.5f;
        }

        protected override void Think(float dt)
        {
            _summon -= dt; _head -= dt; _chargeCd -= dt;
            float d = Distance, haste = _fury ? 0.7f : 1f;
            if (Cooldown <= 0f)
            {
                if (_summon <= 0f && Partida.Atual.InimigosVivos < 6)
                {
                    _summon = _fury ? 15f : 18f;
                    Prepare(Ato.Invocar, 1.1f, T.position, default, () =>
                    {
                        Cooldown = 1f;
                        int count = 2 + Jogador.Todos.Count;
                        for (int i = 0; i < count; i++) Partida.Atual.ServerNasce(Bicho.Esqueleto, T.position + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * 5f);
                    });
                    return;
                }
                if (_fury && _head <= 0f)
                {
                    _head = 6.5f;
                    Vector3 at = Mundo.NoChao(Target.transform.position + Flat(Target.Velocidade) * 0.35f);
                    Prepare(Ato.Cabeca, 1.35f, at, Vector3.one * 4.2f, () =>
                    {
                        Cooldown = 0.8f;
                        Partida.Atual.FxRpc(FxKind.HeadBoom, at, default, 4.2f);
                        Area(at, 4.2f, Dmg * 1.15f, 10f);
                    });
                    return;
                }
                if (_chargeCd <= 0f && d > 6f && Sees(Target))
                {
                    _chargeCd = _fury ? 5f : 8f;
                    _way = ToTarget;
                    float seconds = 0.85f * haste;
                    T.rotation = Quaternion.LookRotation(_way);
                    Prepare(Ato.Investida, seconds, T.position, _way, () =>
                    {
                        _charging = true;
                        _hit.Clear();
                        Busy = 0.8f;
                        Pending = () => { _charging = false; Cooldown = 0.9f * haste; Busy = 0.3f; };
                    });
                    return;
                }
                if (d < 3.2f)
                {
                    float r = 4.6f, seconds = 0.9f * haste;
                    Vector3 at = T.position + ToTarget * 2.2f;
                    T.rotation = Quaternion.LookRotation(ToTarget);
                    Prepare(Ato.Espadada, seconds, at, Vector3.one * r, () =>
                    {
                        Cooldown = 1.2f * haste;
                        Busy = 0.45f;
                        Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
                        Area(at, r, Dmg, 9f);
                    });
                    return;
                }
            }
            if (d > 2f) Go(Target.transform.position, dt); else { Stop(); Face(ToTarget, 260f, dt); }
        }

        protected override void During(float dt)
        {
            if (!_charging) return;
            if (E.Agent.isOnNavMesh) E.Agent.Move(_way * (_fury ? 25f : 20f) * dt);
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                if (_hit.Contains(p) || Vector3.Distance(Flat(p.transform.position), Flat(T.position)) > 2.3f || p.transform.position.y - T.position.y > 2f) continue;
                if (p.ServerHit(Dmg * 0.95f, T.position, E, true, _way * 13f + Vector3.up * 5f)) _hit.Add(p);
            }
        }
    }

    sealed class Robo : Cerebro
    {
        int _shots;
        float _next, _repath;
        Vector3 _spot;
        public Robo(Inimigo e) : base(e) => Cooldown = Random.Range(0.5f, 1.6f);

        protected override void Think(float dt)
        {
            if (_shots > 0)
            {
                Face(ToTarget, 300f, dt);
                _next -= dt;
                if (_next > 0f) return;
                _next = 0.13f;
                _shots--;
                Vector3 from = E.Centro + T.forward * 0.7f;
                Vector3 to = Lead(27f, 0.45f) + Random.insideUnitSphere * 0.5f;
                Partida.Atual.TiroInimigo(E, TiroTipo.Laser, from, (to - from).normalized * 27f, Dmg);
                if (_shots == 0) { Cooldown = Random.Range(1.3f, 2.3f); _repath = 0f; }
                return;
            }
            if (Time.time > _repath) { _repath = Time.time + Random.Range(1.6f, 2.6f); _spot = Spot(7f, 14f); }
            if (Cooldown <= 0f && Sees(Target) && Distance < 24f)
            {
                Face(ToTarget, 540f, dt);
                Prepare(Ato.Rajada, 0.55f, E.Centro, Target.Peito, () => { _shots = 4; _next = 0f; });
                return;
            }
            if (Vector3.Distance(T.position, _spot) > 0.8f) Go(_spot, dt); else { Stop(); Face(ToTarget, 300f, dt); }
        }

        protected override void During(float dt) => Face(ToTarget, 300f, dt);
        public override void Interromper() { base.Interromper(); _shots = 0; }
    }

    sealed class Drone : Cerebro
    {
        float _angle;
        public Drone(Inimigo e) : base(e) { Cooldown = Random.Range(1f, 2.4f); _angle = Random.value * 360f; }

        protected override void Think(float dt)
        {
            _angle += dt * 40f;
            // Perto do Cavaleiro ele voa ao alcance da espada; para os outros, só dá um rasante depois de soltar a bomba.
            float height = Target.Classe == Classe.Cavaleiro ? 2.5f : Cooldown > 1.4f ? 3f : 4.2f;
            E.Agent.baseOffset = Mathf.MoveTowards(E.Agent.baseOffset, height, dt * 2.2f);
            Go(Target.transform.position + Quaternion.Euler(0f, _angle, 0f) * Vector3.forward * 3f, dt);
            Face(ToTarget, 300f, dt);
            if (Cooldown > 0f || Distance > 9f) return;
            Cooldown = Random.Range(2.4f, 3.6f);
            Vector3 at = Mundo.NoChao(Target.transform.position + Flat(Target.Velocidade) * 0.3f);
            E.AvisoRpc(Ato.Bomba, at, Vector3.one * 2.5f, 1.05f);
            Inimigo me = E;
            float damage = Dmg;
            Partida.Atual.Depois(1.05f, () =>
            {
                Partida.Atual.FxRpc(FxKind.Bomb, at, default, 2.5f);
                foreach (Jogador p in Jogador.Todos.ToArray()) if (Vector3.Distance(p.transform.position, at) < 2.8f) p.ServerHit(damage, at, me, true, Flat(p.transform.position - at).normalized * 5f);
            });
        }
    }

    sealed class Cao : Cerebro
    {
        float _angle, _leap;
        Vector3 _way;
        bool _bit;
        public Cao(Inimigo e) : base(e) { _angle = Random.Range(-75f, 75f); Cooldown = Random.Range(0.2f, 1.1f); }

        protected override void Think(float dt)
        {
            float d = Distance;
            if (d < 6f && Cooldown <= 0f && Sees(Target))
            {
                Face(ToTarget, 900f, dt);
                Prepare(Ato.Bote, 0.42f, T.position, ToTarget, () =>
                {
                    _way = ToTarget;
                    T.rotation = Quaternion.LookRotation(_way);
                    _leap = 0.42f;
                    _bit = false;
                    Busy = 0.42f;
                    Pending = () => { Cooldown = Random.Range(1.3f, 2.2f); _angle = Random.Range(-85f, 85f); };
                });
                return;
            }
            // Chega pelos lados, para cercar.
            Vector3 around = Target.transform.position + Quaternion.Euler(0f, _angle, 0f) * -ToTarget * (Cooldown > 0f ? 6.5f : 1.5f);
            Go(around, dt);
        }

        protected override void During(float dt)
        {
            if (_leap <= 0f) { Face(ToTarget, 500f, dt); return; }
            _leap -= dt;
            if (E.Agent.isOnNavMesh) E.Agent.Move(_way * 15f * dt);
            if (_bit) return;
            foreach (Jogador p in Jogador.Todos.ToArray())
                if (Vector3.Distance(p.transform.position, T.position) < 1.5f && p.ServerHit(Dmg, T.position, E, false, _way * 4f)) { _bit = true; return; }
        }

        public override void Interromper() { base.Interromper(); _leap = 0f; }
    }

    sealed class Guindaste : Cerebro
    {
        public const float BeamHeight = 0.95f, BeamLength = 34f;
        bool _half;
        float _missile = 4f, _dogs = 6f, _from, _to, _sweep, _sweepTotal;
        int _last = -1;
        readonly Dictionary<Jogador, float> _burned = new Dictionary<Jogador, float>();

        public Guindaste(Inimigo e) : base(e) => Cooldown = 2f;
        public override bool Furia => _half;
        public override float Pressa => _half ? 1.5f : 1f;

        public override void Ferido(float left)
        {
            if (_half || left > 0.5f) return;
            _half = true;
            _sweep = 0f;
            Pending = null;
            Stop();
            Busy = 2f;
            _missile = 0f;
            E.AvisoRpc(Ato.PerdeBraco, T.position, default, 2f);
        }

        protected override void Think(float dt)
        {
            _missile -= dt;
            _dogs -= dt;
            if (Cooldown <= 0f)
            {
                if (_half && _dogs <= 0f && Partida.Atual.InimigosVivos < 5)
                {
                    _dogs = 20f;
                    for (int i = 0; i < 1 + Jogador.Todos.Count; i++) Partida.Atual.ServerNasce(Bicho.Cao, T.position + Quaternion.Euler(0f, i * 70f, 0f) * Vector3.back * 8f);
                }
                if (Distance < 5.5f && _last != 0)
                {
                    _last = 0;
                    float r = 8f;
                    Prepare(Ato.Pisao, _half ? 0.9f : 1.15f, T.position, Vector3.one * r, () =>
                    {
                        Cooldown = _half ? 0.9f : 1.5f;
                        Busy = 0.5f;
                        Partida.Atual.FxRpc(FxKind.Smash, T.position, default, r);
                        Area(T.position, r, Dmg * 1.2f, 12f, 1.1f);
                    });
                    return;
                }
                if (_missile <= 0f) { Missiles(); if (!_half) return; }
                if (_last != 2) { _last = 2; Laser(); return; }
                _last = -1;
                Cooldown = 0.4f;
            }
            Face(ToTarget, 45f, dt);
            if (Distance > 6f) { E.Agent.isStopped = false; if (E.Agent.isOnNavMesh) E.Agent.SetDestination(Target.transform.position); } else Stop();
        }

        void Missiles()
        {
            _missile = _half ? 5.5f : 8f;
            const float seconds = 1.55f;
            var spots = new List<Vector3>();
            foreach (Jogador p in Jogador.Todos) if (p.Vivo) for (int i = 0; i < (_half ? 4 : 3); i++) spots.Add(Mundo.NoChao(p.transform.position + Flat(p.Velocidade) * i * 0.3f + Flat(Random.insideUnitSphere) * i * 2.6f));
            for (int i = 0; i < 4; i++) spots.Add(Mundo.NoChao(T.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(7f, 17f)));
            Inimigo me = E;
            float damage = Dmg;
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 at = spots[i];
                float late = i * 0.07f;
                E.AvisoRpc(Ato.Misseis, at, Vector3.one * 2.9f, seconds + late);
                Partida.Atual.Depois(seconds + late, () =>
                {
                    Partida.Atual.FxRpc(FxKind.Missile, at, default, 2.9f);
                    foreach (Jogador p in Jogador.Todos.ToArray()) if (Vector3.Distance(p.transform.position, at) < 3.2f) p.ServerHit(damage, at, me, true, Flat(p.transform.position - at).normalized * 6f);
                });
            }
            if (!_half) { Cooldown = 1.2f; Busy = 0.7f; }
        }

        void Laser()
        {
            float aim = Quaternion.LookRotation(ToTarget).eulerAngles.y, side = Random.value < 0.5f ? 1f : -1f;
            _from = aim - 75f * side;
            _to = aim + (_half ? 150f : 85f) * side;
            _sweepTotal = _half ? 3.1f : 2.6f;
            Stop();
            E.AvisoRpc(Ato.Laser, new Vector3(_from, _to, _half ? 1f : 0f), default, _sweepTotal);
            Busy = AimSeconds;
            Pending = () =>
            {
                _burned.Clear();
                _sweep = _sweepTotal;
                Busy = _sweepTotal;
                Pending = () => { _sweep = 0f; Cooldown = _half ? 0.8f : 1.4f; };
            };
        }

        public const float AimSeconds = 1.1f;

        protected override void During(float dt)
        {
            if (_sweep <= 0f) return;
            _sweep -= dt;
            float yaw = Mathf.Lerp(_from, _to, 1f - _sweep / _sweepTotal);
            Beam(yaw);
            if (_half) Beam(yaw + 180f);
        }

        void Beam(float yaw)
        {
            Vector3 from = T.position + Vector3.up * BeamHeight, way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float reach = Physics.Raycast(from + way * 2.5f, way, out RaycastHit wall, BeamLength, Camadas.Solido) ? wall.distance + 2.5f : BeamLength;
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                if (!p.Vivo || _burned.TryGetValue(p, out float until) && Time.time < until) continue;
                Vector3 to = p.transform.position - from;
                float along = Vector3.Dot(Flat(to), way);
                if (along < 0f || along > reach + 0.4f || (Flat(to) - way * along).magnitude > 0.75f) continue;
                if (p.transform.position.y > from.y - 0.1f) continue; // pulou por cima
                if (p.ServerHit(Dmg, from, E, true, way * 4f)) _burned[p] = Time.time + 0.9f;
            }
        }
    }
}
