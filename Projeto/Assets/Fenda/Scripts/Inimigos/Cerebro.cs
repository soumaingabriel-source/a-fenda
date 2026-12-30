using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    public enum Ato : byte { Golpe, Mira, Dispara, Pancada, PancadaFim, Espadada, EspadadaFim, Investida, Invocar, Cabeca, Urro, Rajada, Bomba, Bote, Latido, Laser, Pisao, PisaoFim, Misseis, PerdeBraco, Choque, Acende, Corrente, Giro, Arremesso, Rola, Pousa, Duelo, Ferrao, Pinca, Cuspe, Enterra, Emerge, Corte, Some, Surge, Salto, Queda, Gancho }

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
        /// <summary>Debaixo da terra, dentro da Fenda ou lá no alto: quase não toma dano.</summary>
        public virtual bool Escondido => false;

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
}
