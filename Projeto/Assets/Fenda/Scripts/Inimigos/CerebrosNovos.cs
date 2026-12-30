using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    /// <summary>Barril com pernas e mina rolante: corre até alguém, acende e explode. Quem atira antes escolhe onde ele explode.</summary>
    sealed class Kamikaze : Cerebro
    {
        public const float Raio = 3.7f;
        public Kamikaze(Inimigo e) : base(e) { }

        protected override void Think(float dt)
        {
            if (Distance > 1.7f) { Go(Target.transform.position + Flat(Target.Velocidade) * 0.25f, dt); return; }
            Prepare(Ato.Acende, 0.75f, T.position, Vector3.one * Raio, () => E.ServerEstourar());
        }

        /// <summary>Aceso não apaga: atordoar só atrasa.</summary>
        public override void Interromper() { if (Busy > 0f && Pending != null) Busy = Mathf.Max(Busy, 0.3f); }
    }

    /// <summary>Espectro e antena: ficam atrás do grupo e protegem quem está perto. A antena também conserta.</summary>
    sealed class Suporte : Cerebro
    {
        public const float Alcance = 8.5f;
        float _next, _repath;
        Vector3 _spot;

        public Suporte(Inimigo e) : base(e) => Cooldown = Random.Range(1.5f, 3f);

        protected override void Think(float dt)
        {
            if (Time.time > _next)
            {
                _next = Time.time + 0.45f;
                foreach (Inimigo e in Inimigo.Todos)
                {
                    if (e == E || !e.Vivo || e.Suporte || Vector3.Distance(e.transform.position, T.position) > Alcance) continue;
                    e.Proteger(0.7f);
                    if (E.Kind == Bicho.Totem) e.Apressar(0.7f);
                    if (E.Kind == Bicho.Antena && !e.Grande) e.Curar(e.MaxHp * 0.02f);
                }
            }
            if (Time.time > _repath || Distance < 6f && Time.time > _repath - 1.4f)
            {
                _repath = Time.time + 2f;
                _spot = Lugar();
            }
            if (Cooldown <= 0f && Sees(Target) && Distance < 24f)
            {
                Prepare(Ato.Mira, 0.8f, E.Centro, Target.Peito, () =>
                {
                    Cooldown = Random.Range(2.8f, 4f);
                    if (Target == null) return;
                    Vector3 from = E.Centro + T.forward * 0.7f;
                    for (int i = -1; i <= 1; i++) Partida.Atual.TiroInimigo(E, TiroTipo.Laser, from, Quaternion.Euler(0f, i * 9f, 0f) * (Lead(16f, 0.5f) - from).normalized * 16f, Dmg);
                });
                return;
            }
            if (Vector3.Distance(T.position, _spot) > 1f) Go(_spot, dt); else { Stop(); Face(ToTarget, 300f, dt); }
        }

        /// <summary>Atrás do bando, longe de quem joga.</summary>
        Vector3 Lugar()
        {
            Vector3 middle = Vector3.zero;
            int count = 0;
            foreach (Inimigo e in Inimigo.Todos) if (e != E && e.Vivo && !e.Suporte && e.Kind != Bicho.Drone) { middle += e.transform.position; count++; }
            if (count == 0) return Spot(11f, 17f);
            middle /= count;
            Vector3 away = Flat(middle - Target.transform.position).normalized * 4.5f;
            return NavMesh.SamplePosition(middle + away, out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : Spot(10f, 15f);
        }

        protected override void During(float dt) => Face(ToTarget, 240f, dt);
    }

    /// <summary>Minichefe do Castelo: puxa com a corrente, gira a bola de ferro e solta barris.</summary>
    sealed class Carcereiro : Cerebro
    {
        float _barrels = 7f, _chain = 2f;
        public Carcereiro(Inimigo e) : base(e) => Cooldown = 1.2f;
        public override float Pressa => E.Hp.Value < E.MaxHp * 0.4f ? 1.35f : 1f;
        public override bool Furia => E.Hp.Value < E.MaxHp * 0.4f;

        protected override void Think(float dt)
        {
            _barrels -= dt; _chain -= dt;
            float d = Distance;
            if (Cooldown <= 0f)
            {
                if (_barrels <= 0f && Partida.Atual.InimigosVivos < 6)
                {
                    _barrels = 15f;
                    Prepare(Ato.Invocar, 0.9f, T.position, default, () =>
                    {
                        Cooldown = 0.8f;
                        int count = 2 + Jogador.Todos.Count;
                        for (int i = 0; i < count; i++) Partida.Atual.ServerNasce(Bicho.Barril, T.position + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * 5.5f);
                    });
                    return;
                }
                if (_chain <= 0f && d > 5.5f && d < 17f && Sees(Target))
                {
                    _chain = 5.5f;
                    Vector3 way = ToTarget, from = T.position;
                    T.rotation = Quaternion.LookRotation(way);
                    Prepare(Ato.Corrente, 0.9f, from, way, () =>
                    {
                        Cooldown = 0.35f;
                        Busy = 0.4f;
                        foreach (Jogador p in Jogador.Todos.ToArray())
                        {
                            if (!p.Vivo) continue;
                            Vector3 to = Flat(p.transform.position - from);
                            float along = Vector3.Dot(to, way);
                            if (along < 0f || along > 18f || (to - way * along).magnitude > 1.35f || Physics.Linecast(E.Centro, p.Peito, Camadas.Solido)) continue;
                            p.ServerHit(Dmg * 0.6f, from, E, false, -way * Mathf.Min(24f, along * 2.1f) + Vector3.up * 4f);
                        }
                    });
                    return;
                }
                if (d < 4.2f)
                {
                    Vector3 at = T.position;
                    const float r = 5.4f;
                    Prepare(Ato.Giro, 0.95f, at, Vector3.one * r, () => Girar(at, r, 3));
                    return;
                }
            }
            if (d > 2.7f) Go(Target.transform.position, dt); else { Stop(); Face(ToTarget, 260f, dt); }
        }

        void Girar(Vector3 at, float r, int left)
        {
            Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
            Area(at, r, Dmg, 8f, 1.1f); // dá para pular
            if (left <= 1) { Cooldown = 1.3f; Busy = 0.3f; return; }
            Busy = 0.62f;
            Pending = () => Girar(at, r, left - 1);
        }

        public override void Interromper() { }
    }

    /// <summary>Minichefe da Cidade: um caminhão de lixo com raiva. Atropela, atira morteiro e solta minas. A caldeira nas costas é o ponto fraco.</summary>
    sealed class Compactador : Cerebro
    {
        float _run = 4f, _mortar = 2.5f, _mines = 8f;
        bool _running;
        Vector3 _way;
        readonly List<Jogador> _hit = new List<Jogador>();

        public Compactador(Inimigo e) : base(e) => Cooldown = 1.2f;
        public override bool Furia => E.Hp.Value < E.MaxHp * 0.4f;
        public override float Pressa => Furia ? 1.4f : 1f;
        public override void Interromper() { }

        protected override void Think(float dt)
        {
            _run -= dt; _mortar -= dt; _mines -= dt;
            float d = Distance;
            if (Cooldown <= 0f)
            {
                if (_mines <= 0f && Partida.Atual.InimigosVivos < 6)
                {
                    _mines = 14f;
                    Cooldown = 0.6f;
                    for (int i = 0; i < 2 + Jogador.Todos.Count; i++) Partida.Atual.ServerNasce(Bicho.Mina, T.position - T.forward * 3.5f + T.right * (i - 1.5f) * 2f);
                    return;
                }
                if (_run <= 0f && d > 4f && Sees(Target))
                {
                    _run = Furia ? 4.5f : 7f;
                    _way = ToTarget;
                    T.rotation = Quaternion.LookRotation(_way);
                    Prepare(Ato.Investida, 0.95f, T.position, _way, () =>
                    {
                        _running = true;
                        _hit.Clear();
                        Busy = 0.95f;
                        Pending = () => { _running = false; Cooldown = 1f; Busy = 0.7f; };
                    });
                    return;
                }
                if (_mortar <= 0f)
                {
                    _mortar = Furia ? 3.6f : 5f;
                    Cooldown = 0.7f;
                    Inimigo me = E;
                    float damage = Dmg * 0.8f;
                    foreach (Jogador p in Jogador.Todos)
                        for (int i = 0; p.Vivo && i < (Furia ? 4 : 3); i++)
                        {
                            Vector3 at = Mundo.NoChao(p.transform.position + Flat(p.Velocidade) * i * 0.35f + Flat(Random.insideUnitSphere) * i * 1.8f);
                            float wait = 1.25f + i * 0.16f;
                            E.AvisoRpc(Ato.Misseis, at, Vector3.one * 2.5f, wait);
                            Partida.Atual.Depois(wait, () =>
                            {
                                Partida.Atual.FxRpc(FxKind.Missile, at, default, 2.5f);
                                foreach (Jogador q in Jogador.Todos.ToArray()) if (Vector3.Distance(q.transform.position, at) < 2.8f) q.ServerHit(damage, at, me, true, Flat(q.transform.position - at).normalized * 5f);
                            });
                        }
                    return;
                }
                if (d < 2.6f)
                {
                    float r = 5.2f;
                    Prepare(Ato.Pisao, 0.85f, T.position, Vector3.one * r, () =>
                    {
                        Cooldown = 1.1f; Busy = 0.4f;
                        Partida.Atual.FxRpc(FxKind.Smash, T.position, default, r);
                        Area(T.position, r, Dmg, 10f, 1.1f);
                    });
                    return;
                }
            }
            // Vira devagar, como todo caminhão: dá para dar a volta nele.
            Face(ToTarget, 75f, dt);
            if (d > 5f && E.Agent.isOnNavMesh) { E.Agent.isStopped = false; E.Agent.SetDestination(Target.transform.position); } else Stop();
        }

        protected override void During(float dt)
        {
            if (!_running) return;
            if (E.Agent.isOnNavMesh) E.Agent.Move(_way * (Furia ? 25f : 20f) * dt);
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                if (_hit.Contains(p) || Vector3.Distance(Flat(p.transform.position), Flat(T.position)) > 2.5f || p.transform.position.y - T.position.y > 2.2f) continue;
                if (p.ServerHit(Dmg * 1.2f, T.position, E, true, _way * 14f + Vector3.up * 5f)) _hit.Add(p);
            }
        }
    }
}
