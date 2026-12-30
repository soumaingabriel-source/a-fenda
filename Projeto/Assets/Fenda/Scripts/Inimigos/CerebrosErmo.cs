using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    /// <summary>Saqueador do deserto: corre com dois machados e arremessa um quando você acha que está longe.</summary>
    sealed class Saqueador : Cerebro
    {
        float _throw = Random.Range(1f, 3f);
        public Saqueador(Inimigo e) : base(e) => Cooldown = Random.Range(0f, 0.5f);

        protected override void Think(float dt)
        {
            _throw -= dt * E.Ritmo;
            float d = Distance;
            if (_throw <= 0f && d > 5f && d < 17f && Sees(Target))
            {
                _throw = Random.Range(4f, 6f);
                Face(ToTarget, 900f, dt);
                Prepare(Ato.Arremesso, 0.6f, E.Centro, Target.Peito, () =>
                {
                    Busy = 0.3f;
                    if (Target == null) return;
                    Vector3 from = E.Centro + T.forward * 0.6f + Vector3.up * 0.4f;
                    Partida.Atual.TiroInimigo(E, TiroTipo.Machado, from, (Lead(20f, 0.7f) - from).normalized * 20f, Dmg * 1.15f);
                });
                return;
            }
            if (d > 1.5f) { Go(Target.transform.position, dt); return; }
            Face(ToTarget, 540f, dt);
            Stop();
            if (Cooldown > 0f) return;
            Prepare(Ato.Golpe, 0.46f, T.position, T.forward, () =>
            {
                Cooldown = Random.Range(0.6f, 1.1f);
                Busy = 0.3f;
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    Vector3 to = Flat(p.transform.position - T.position);
                    if (to.magnitude < 2.6f && Vector3.Angle(T.forward, to) < 65f && Mathf.Abs(p.transform.position.y - T.position.y) < 1.7f) { p.ServerHit(Dmg, E.Centro, E, false, T.forward * 4f); break; }
                }
            });
        }

        protected override void During(float dt) { if (Pending != null) Face(ToTarget, 260f, dt); }
    }

    /// <summary>Bandoleiro: três tiros rápidos e troca de lugar.</summary>
    sealed class Bandoleiro : Cerebro
    {
        int _shots;
        float _next, _repath;
        Vector3 _spot;
        public Bandoleiro(Inimigo e) : base(e) => Cooldown = Random.Range(0.6f, 1.8f);

        protected override void Think(float dt)
        {
            if (_shots > 0)
            {
                Face(ToTarget, 260f, dt);
                _next -= dt;
                if (_next > 0f) return;
                _next = 0.22f;
                _shots--;
                Vector3 from = E.Centro + T.forward * 0.8f + Vector3.up * 0.25f, to = Lead(36f, 0.55f) + Random.insideUnitSphere * 0.45f;
                Partida.Atual.TiroInimigo(E, TiroTipo.Bala, from, (to - from).normalized * 36f, Dmg);
                if (_shots == 0) { Cooldown = Random.Range(1.5f, 2.4f); _repath = 0f; }
                return;
            }
            if (Time.time > _repath) { _repath = Time.time + Random.Range(1.8f, 2.8f); _spot = Spot(9f, 17f); }
            if (Cooldown <= 0f && Sees(Target) && Distance < 26f)
            {
                Face(ToTarget, 540f, dt);
                Prepare(Ato.Mira, 0.75f, E.Centro, Target.Peito, () => { _shots = 3; _next = 0f; });
                return;
            }
            if (Vector3.Distance(T.position, _spot) > 0.8f) Go(_spot, dt); else { Stop(); Face(ToTarget, 300f, dt); }
        }

        protected override void During(float dt) => Face(ToTarget, 220f, dt);
        public override void Interromper() { base.Interromper(); _shots = 0; }
    }

    /// <summary>Tatu de sucata: enrolado quase não sente nada. Bateu na parede, fica tonto e com a barriga aberta.</summary>
    sealed class Tatu : Cerebro
    {
        bool _rolling;
        float _left;
        Vector3 _way, _last;
        readonly List<Jogador> _hit = new List<Jogador>();
        public Tatu(Inimigo e) : base(e) => Cooldown = Random.Range(0.5f, 1.6f);

        /// <summary>Quanto do golpe passa pela casca agora.</summary>
        public float Casca => _rolling ? 0.35f : Time.time < E.TontoAte ? 1.8f : 0.8f;

        protected override void Think(float dt)
        {
            float d = Distance;
            if (d < 16f && Cooldown <= 0f && Sees(Target))
            {
                _way = ToTarget;
                T.rotation = Quaternion.LookRotation(_way);
                Prepare(Ato.Rola, 0.75f, T.position, _way, () =>
                {
                    _rolling = true; _left = 1.25f; _last = T.position; _hit.Clear();
                    Busy = 99f;
                });
                return;
            }
            Vector3 around = Target.transform.position + Quaternion.Euler(0f, 40f, 0f) * -ToTarget * 7f;
            Go(d > 9f ? Target.transform.position : around, dt);
        }

        protected override void During(float dt)
        {
            if (!_rolling) return;
            _left -= dt;
            if (E.Agent.isOnNavMesh) E.Agent.Move(_way * 21f * dt);
            bool wall = _left < 1.1f && Vector3.Distance(Flat(T.position), Flat(_last)) < 21f * dt * 0.35f;
            _last = T.position;
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                if (_hit.Contains(p) || Vector3.Distance(Flat(p.transform.position), Flat(T.position)) > 1.5f || p.transform.position.y - T.position.y > 1.4f) continue;
                if (p.ServerHit(Dmg, T.position, E, true, _way * 11f + Vector3.up * 4f)) _hit.Add(p);
            }
            if (!wall && _left > 0f) return;
            _rolling = false;
            Busy = 0.01f;
            Pending = () => { Cooldown = Random.Range(1.6f, 2.6f); };
            if (!wall) { E.AvisoRpc(Ato.Pousa, T.position, default, 0.2f); return; }
            E.AvisoRpc(Ato.Pousa, T.position, _way, 1.9f);
            E.Stun(1.9f);
        }

        /// <summary>Rolando ele não para para ninguém.</summary>
        public override void Interromper() { if (!_rolling) base.Interromper(); }
    }

    /// <summary>Minichefe do Deserto: leque de tiros, duelo ao meio-dia e dinamite.</summary>
    sealed class Xerife : Cerebro
    {
        float _fan = 1.5f, _duel = 5f, _boom = 3f, _call = 9f;
        int _wave;
        public Xerife(Inimigo e) : base(e) => Cooldown = 1.2f;
        public override bool Furia => E.Hp.Value < E.MaxHp * 0.45f;
        public override float Pressa => Furia ? 1.4f : 1f;
        public override void Interromper() { }

        protected override void Think(float dt)
        {
            _fan -= dt; _duel -= dt; _boom -= dt; _call -= dt;
            float d = Distance, haste = Furia ? 0.75f : 1f;
            if (Cooldown <= 0f)
            {
                if (_call <= 0f && Partida.Atual.InimigosVivos < 5)
                {
                    _call = 17f;
                    Prepare(Ato.Invocar, 0.9f, T.position, default, () => { Cooldown = 0.8f; for (int i = 0; i < 1 + Jogador.Todos.Count; i++) Partida.Atual.ServerNasce(Bicho.Dinamiteiro, T.position + Quaternion.Euler(0f, i * 100f, 0f) * Vector3.back * 5f); });
                    return;
                }
                if (_duel <= 0f && Sees(Target) && d > 4f)
                {
                    // Duelo: a linha segue você até o tiro sair. Esquive no estalo.
                    _duel = Furia ? 5.5f : 8f;
                    Jogador foe = Target;
                    E.AvisoRpc(Ato.Duelo, E.Centro, default, 1.35f);
                    Busy = 1.35f * haste;
                    Stop();
                    Pending = () =>
                    {
                        Cooldown = 0.6f; Busy = 0.4f;
                        if (foe == null) return;
                        Vector3 from = E.Centro + T.forward * 0.9f + Vector3.up * 0.3f;
                        Partida.Atual.TiroInimigo(E, TiroTipo.Bala, from, (foe.Peito - from).normalized * 74f, Dmg * 1.9f);
                    };
                    return;
                }
                if (_boom <= 0f)
                {
                    _boom = Furia ? 3.6f : 5.5f;
                    Cooldown = 0.6f; Busy = 0.4f;
                    Inimigo me = E;
                    float damage = Dmg;
                    foreach (Jogador p in Jogador.Todos)
                        for (int i = 0; p.Vivo && i < (Furia ? 4 : 2); i++)
                        {
                            Vector3 at = Mundo.NoChao(p.transform.position + Flat(p.Velocidade) * i * 0.4f + Flat(Random.insideUnitSphere) * i * 2f);
                            float wait = 1.1f + i * 0.18f;
                            E.AvisoRpc(Ato.Misseis, at, Vector3.one * 2.8f, wait);
                            Partida.Atual.Depois(wait, () =>
                            {
                                Partida.Atual.FxRpc(FxKind.Missile, at, default, 2.8f);
                                foreach (Jogador q in Jogador.Todos.ToArray()) if (Vector3.Distance(q.transform.position, at) < 3f) q.ServerHit(damage, at, me, true, Flat(q.transform.position - at).normalized * 6f);
                            });
                        }
                    return;
                }
                if (_fan <= 0f && Sees(Target))
                {
                    _fan = 1.6f;
                    _wave = Furia ? 3 : 2;
                    Prepare(Ato.Mira, 0.55f * haste, E.Centro, Target.Peito, Fan);
                    return;
                }
                if (d < 2.6f)
                {
                    Vector3 at = T.position + ToTarget * 1.6f;
                    Prepare(Ato.Pancada, 0.7f * haste, at, Vector3.one * 3.4f, () => { Cooldown = 0.7f; Busy = 0.3f; Partida.Atual.FxRpc(FxKind.Smash, at, default, 3.4f); Area(at, 3.4f, Dmg * 1.2f, 11f); });
                    return;
                }
            }
            Vector3 side = Target.transform.position - ToTarget * 7.5f + Vector3.Cross(Vector3.up, ToTarget) * Mathf.Sin(Time.time * 0.7f) * 6f;
            if (d > 3f) Go(side, dt); else { Stop(); Face(ToTarget, 260f, dt); }
        }

        void Fan()
        {
            Vector3 from = E.Centro + T.forward * 0.9f + Vector3.up * 0.2f;
            Vector3 way = Target != null ? (Target.Peito - from).normalized : T.forward;
            bool odd = _wave % 2 == 0;
            for (int i = -3; i <= 3; i++) Partida.Atual.TiroInimigo(E, TiroTipo.Bala, from, Quaternion.Euler(0f, i * 11f + (odd ? 5.5f : 0f), 0f) * way * 21f, Dmg * 0.6f);
            if (--_wave <= 0) { Cooldown = 0.8f; Busy = 0.2f; return; }
            Busy = 0.42f;
            Pending = Fan;
        }

        protected override void During(float dt) => Face(ToTarget, 170f, dt);
    }

    /// <summary>O chefe do Deserto: ferroadas em série, pinças, ácido e um mergulho na areia que termina debaixo de você.</summary>
    sealed class Escorpiao : Cerebro
    {
        bool _half, _buried;
        float _sting = 1f, _acid = 3f, _dig = 10f, _call = 4f, _under;
        int _chain, _last = -1;

        public Escorpiao(Inimigo e) : base(e) => Cooldown = 1.8f;
        public override bool Escondido => _buried;
        public override bool Furia => _half;
        public override float Pressa => _buried ? 4.2f : _half ? 1.5f : 1f;

        public override void Ferido(float left)
        {
            if (_half || _buried || left > 0.5f) return;
            _half = true;
            Pending = null;
            Stop();
            Busy = 1.6f;
            _dig = 0f; _call = 0f;
            E.AvisoRpc(Ato.Urro, T.position, default, 1.6f);
        }

        protected override void Think(float dt)
        {
            _sting -= dt; _acid -= dt; _dig -= dt; _call -= dt;
            float d = Distance;
            if (Cooldown <= 0f)
            {
                if (_half && _call <= 0f && Partida.Atual.InimigosVivos < 5)
                {
                    _call = 18f;
                    for (int i = 0; i < 1 + Jogador.Todos.Count; i++) Partida.Atual.ServerNasce(Bicho.Tatu, T.position + Quaternion.Euler(0f, 120f + i * 60f, 0f) * T.forward * 9f);
                }
                if (_dig <= 0f) { Dig(); return; }
                if (d < 3.4f && _last != 0)
                {
                    _last = 0;
                    Vector3 at = T.position + ToTarget * 3.4f;
                    T.rotation = Quaternion.LookRotation(ToTarget);
                    Prepare(Ato.Pinca, _half ? 0.62f : 0.8f, at, Vector3.one * 4.8f, () => { Cooldown = _half ? 0.4f : 0.9f; Busy = 0.35f; Partida.Atual.FxRpc(FxKind.Smash, at, default, 4.8f); Area(at, 4.8f, Dmg * 1.1f, 12f); });
                    return;
                }
                if (_acid <= 0f) { Spit(); return; }
                if (_sting <= 0f && d < 15f) { _last = 1; _chain = _half ? 5 : 3; Sting(); return; }
                _last = -1;
            }
            if (d > 3f) Go(Target.transform.position, dt); else { Stop(); Face(ToTarget, 170f, dt); }
        }

        /// <summary>A cauda cai onde você está, várias vezes, cada vez mais depressa.</summary>
        void Sting()
        {
            if (Target == null) { Cooldown = 0.5f; return; }
            Vector3 at = Mundo.NoChao(Target.transform.position + Flat(Target.Velocidade) * 0.3f);
            float wait = _half ? 0.62f : 0.82f;
            const float r = 2.9f;
            Prepare(Ato.Ferrao, wait, at, Vector3.one * r, () =>
            {
                Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
                Area(at, r, Dmg, 6f);
                if (_half) Partida.Atual.ServerAcido(E, at, 2.4f, Dmg * 0.55f, 4f);
                if (--_chain > 0) { Busy = 0.12f; Pending = Sting; return; }
                _sting = 2.6f; Cooldown = _half ? 0.7f : 1.1f; Busy = 0.3f;
            });
        }

        void Spit()
        {
            _acid = _half ? 6f : 8.5f;
            const float wait = 1.2f;
            var spots = new List<Vector3>();
            foreach (Jogador p in Jogador.Todos) if (p.Vivo) for (int i = 0; i < (_half ? 4 : 3); i++) spots.Add(Mundo.NoChao(p.transform.position + Flat(p.Velocidade) * i * 0.45f + Flat(Random.insideUnitSphere) * i * 2.4f));
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 at = spots[i];
                float late = wait + i * 0.09f, damage = Dmg;
                Inimigo me = E;
                E.AvisoRpc(Ato.Cuspe, at, Vector3.one * 2.7f, late);
                Partida.Atual.Depois(late, () =>
                {
                    foreach (Jogador q in Jogador.Todos.ToArray()) if (Vector3.Distance(q.transform.position, at) < 2.9f) q.ServerHit(damage * 0.8f, at, me, true);
                    Partida.Atual.ServerAcido(me, at, 2.7f, damage * 0.55f, _half ? 8f : 6f);
                });
            }
            Stop();
            Busy = 0.7f; Cooldown = 0.8f;
        }

        void Dig()
        {
            _dig = _half ? 11f : 15f;
            Prepare(Ato.Enterra, 0.8f, T.position, default, () => { _buried = true; _under = _half ? 1.5f : 2f; Busy = 99f; if (E.Agent.isOnNavMesh) E.Agent.isStopped = false; });
        }

        protected override void During(float dt)
        {
            if (!_buried) { if (Pending != null && _last != 0) Face(ToTarget, 90f, dt); return; }
            _under -= dt;
            if (_under > 0f && Target != null && E.Agent.isOnNavMesh) { E.Agent.SetDestination(Target.transform.position); return; }
            if (_under > -50f)
            {
                _under = -100f;
                Vector3 at = Mundo.NoChao(T.position);
                const float r = 5.4f;
                Stop();
                Prepare(Ato.Emerge, _half ? 0.75f : 0.95f, at, Vector3.one * r, () =>
                {
                    _buried = false;
                    Busy = 0.4f; Cooldown = _half ? 0.5f : 1.1f;
                    Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
                    Area(at, r, Dmg * 1.35f, 15f);
                });
            }
        }
    }
}
