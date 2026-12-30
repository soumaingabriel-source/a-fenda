using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    /// <summary>
    /// O dono do Castelo. Luta em sequência, como o Escorpião: espadadas que aceleram, cortes que rasgam o chão da arena,
    /// a própria cabeça quicando em chamas e um sumiço pela Fenda para reaparecer nas costas de alguém.
    /// </summary>
    sealed class Rei : Cerebro
    {
        const float Corredor = 1.3f, Alcance = 26f;
        bool _fury, _charging, _gone;
        float _summon = 14f, _head = 5f, _chargeCd = 3.5f, _rift = 11f, _cut = 7f, _under;
        int _chain, _combo;
        Vector3 _way;
        readonly List<Jogador> _hit = new List<Jogador>();

        public Rei(Inimigo e) : base(e) => Cooldown = 1.5f;
        public override float Pressa => _gone ? 15f / E.Dados.Speed : _fury ? 1.5f : 1.15f;
        public override bool Furia => _fury;
        public override bool Escondido => _gone;

        public override void Ferido(float left)
        {
            if (_fury || _gone || left > 0.5f) return;
            _fury = true;
            Pending = null;
            _charging = false;
            _combo = 0;
            Stop();
            Busy = 1.4f;
            _head = 0f; _rift = 5f; _cut = 3f;
            E.AvisoRpc(Ato.Urro, T.position, default, 1.4f);
        }

        protected override void Think(float dt)
        {
            _summon -= dt; _head -= dt; _chargeCd -= dt; _rift -= dt; _cut -= dt;
            float d = Distance;
            if (Cooldown <= 0f)
            {
                if (_summon <= 0f && Partida.Atual.InimigosVivos < 4) { Summon(); return; }
                if (_rift <= 0f) { _chain = _fury ? 3 : 1; Vanish(); return; }
                if (_head <= 0f) { _chain = _fury ? 3 : 1; Head(); return; }
                if (_cut <= 0f && d > 3f) { _chain = _fury ? 2 : 1; Cut(); return; }
                if (_chargeCd <= 0f && d > 6f && Sees(Target)) { _chain = _fury ? 2 : 1; Charge(0.85f); return; }
                if (d < 4f) { _chain = _fury ? 5 : 3; _combo = 0; Slash(); return; }
            }
            if (d > 2f) Go(Target.transform.position, dt); else { Stop(); Face(ToTarget, 260f, dt); }
        }

        void Summon()
        {
            _summon = 20f;
            Prepare(Ato.Invocar, 1.1f, T.position, default, () =>
            {
                Cooldown = 0.7f;
                int count = 2 + Jogador.Todos.Count;
                for (int i = 0; i < count; i++) Partida.Atual.ServerNasce(Bicho.Esqueleto, T.position + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * 6f);
            });
        }

        /// <summary>Espadada atrás de espadada: ele avança entre uma e outra, e cada uma vem mais depressa.</summary>
        void Slash()
        {
            if (Target == null) { Cooldown = 0.5f; return; }
            const float r = 4.2f;
            T.rotation = Quaternion.LookRotation(ToTarget);
            Vector3 at = Mundo.NoChao(T.position + ToTarget * Mathf.Clamp(Distance, 1.6f, 4.6f));
            float wait = Mathf.Max(_fury ? 0.46f : 0.56f, (_combo == 0 ? 0.9f : 0.76f - _combo * 0.08f) * (_fury ? 0.85f : 1f));
            _combo++;
            _chain--;
            Prepare(Ato.Espadada, wait, at, Vector3.one * r, () =>
            {
                Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
                Area(at, r, Dmg * 0.85f, 7f);
                if (_chain > 0 && Target != null && Distance < 9f) { Busy = 0.12f; Pending = Slash; return; }
                _combo = 0; Busy = 0.45f; Cooldown = _fury ? 0.7f : 1.2f;
            });
        }

        /// <summary>A espada desce e o corte corre pelo chão, em leque. Dá para passar no meio ou pular.</summary>
        void Cut()
        {
            if (Target == null) { Cooldown = 0.5f; return; }
            _cut = _fury ? 7f : 9f;
            _chain--;
            T.rotation = Quaternion.LookRotation(ToTarget);
            Vector3 from = Mundo.NoChao(T.position);
            int lanes = _fury ? 5 : 3;
            const float spread = 24f;
            // A segunda leva passa onde a primeira deixou livre.
            float turn = _fury && _chain == 0 ? spread * 0.5f : 0f;
            var ways = new List<Vector3>();
            for (int i = 0; i < lanes; i++) ways.Add(Quaternion.Euler(0f, (i - (lanes - 1) * 0.5f) * spread + turn, 0f) * ToTarget);
            float wait = _fury ? turn > 0f ? 0.62f : 0.8f : 1f;
            for (int i = 1; i < lanes; i++) E.AvisoRpc(Ato.Corte, from, ways[i], wait);
            Prepare(Ato.Corte, wait, from, ways[0], () =>
            {
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    if (!p.Vivo || p.transform.position.y - from.y > 0.6f) continue;
                    Vector3 to = Flat(p.transform.position - from);
                    foreach (Vector3 way in ways)
                    {
                        float along = Vector3.Dot(to, way);
                        if (along < 0f || along > Alcance || (to - way * along).magnitude > Corredor + 0.3f) continue;
                        p.ServerHit(Dmg, from, E, true, way * 8f + Vector3.up * 4f);
                        break;
                    }
                }
                if (_fury) for (int i = 1; i < 5; i++) Partida.Atual.ServerAcido(E, from + ways[lanes / 2] * i * 4.5f, 1.8f, Dmg * 0.5f, 3.5f, Chao.Roxo);
                if (_chain > 0 && Target != null) { Busy = 0.1f; Pending = Cut; return; }
                Busy = 0.4f; Cooldown = _fury ? 0.6f : 1f;
            });
        }

        /// <summary>A cabeça vai aonde você está e deixa fogo roxo. Na fúria ela quica três vezes.</summary>
        void Head()
        {
            if (Target == null) { Cooldown = 0.5f; return; }
            const float r = 3.8f;
            Vector3 at = Mundo.NoChao(Target.transform.position + Flat(Target.Velocidade) * 0.35f);
            _chain--;
            Prepare(Ato.Cabeca, _fury ? 0.85f : 1.2f, at, Vector3.one * r, () =>
            {
                Partida.Atual.FxRpc(FxKind.HeadBoom, at, default, r);
                Area(at, r, Dmg * 1.05f, 9f);
                Partida.Atual.ServerAcido(E, at, 3f, Dmg * 0.5f, _fury ? 7f : 5f, Chao.Roxo);
                if (_chain > 0 && Target != null) { Busy = 0.08f; Pending = Head; return; }
                _head = _fury ? 8f : 10f; Cooldown = 0.6f;
            });
        }

        void Charge(float wait)
        {
            if (Target == null) { Cooldown = 0.5f; return; }
            _chain--;
            _way = ToTarget;
            T.rotation = Quaternion.LookRotation(_way);
            Prepare(Ato.Investida, wait * (_fury ? 0.8f : 1f), T.position, _way, () =>
            {
                _charging = true;
                _hit.Clear();
                Busy = 0.85f;
                Pending = () =>
                {
                    _charging = false;
                    if (_chain > 0 && Target != null && Distance > 4f) { Charge(0.6f); return; }
                    _chargeCd = _fury ? 6f : 8f; Cooldown = _fury ? 0.5f : 0.9f; Busy = 0.3f;
                };
            });
        }

        /// <summary>Abre a Fenda, some, e volta atrás de alguém.</summary>
        void Vanish()
        {
            _chain--;
            Prepare(Ato.Some, _gone ? 0.15f : 0.55f, T.position, default, () => { _gone = true; _under = _fury ? 0.75f : 1.5f; Busy = 99f; if (E.Agent.isOnNavMesh) E.Agent.isStopped = false; });
        }

        void Surge()
        {
            Vector3 at = T.position;
            if (Target != null)
            {
                Vector3 back = Target.transform.position - Flat(Target.Frente).normalized * 2.6f + Flat(Target.Velocidade) * 0.25f;
                if (NavMesh.SamplePosition(back, out NavMeshHit hit, 2f, NavMesh.AllAreas) || NavMesh.SamplePosition(Target.transform.position, out hit, 3f, NavMesh.AllAreas)) { E.Agent.Warp(hit.position); at = hit.position; }
            }
            Stop();
            at = Mundo.NoChao(at);
            const float r = 4.8f;
            Prepare(Ato.Surge, _fury ? 0.62f : 0.85f, at, Vector3.one * r, () =>
            {
                Partida.Atual.FxRpc(FxKind.HeadBoom, at, default, r);
                Area(at, r, Dmg * 1.2f, 12f);
                if (_chain > 0 && Target != null) { Vanish(); return; }
                _gone = false;
                if (Target != null) T.rotation = Quaternion.LookRotation(ToTarget);
                _rift = _fury ? 13f : 16f;
                if (Target != null && Distance < 6f) { _chain = _fury ? 3 : 2; _combo = 1; Busy = 0.2f; Pending = Slash; return; }
                Busy = 0.4f; Cooldown = _fury ? 0.5f : 1f;
            });
        }

        protected override void During(float dt)
        {
            if (_gone)
            {
                if (_under < -50f) return;
                _under -= dt;
                if (_under > 0f) { if (Target != null && E.Agent.isOnNavMesh) E.Agent.SetDestination(Target.transform.position); return; }
                _under = -100f;
                Surge();
                return;
            }
            // Entre uma espadada e outra ele não larga o osso.
            if (_combo > 1 && Target != null && Distance > 1.8f && E.Agent.isOnNavMesh) E.Agent.Move(ToTarget * (_fury ? 6.5f : 4.5f) * dt);
            if (!_charging) return;
            if (E.Agent.isOnNavMesh) E.Agent.Move(_way * (_fury ? 27f : 22f) * dt);
            foreach (Jogador p in Jogador.Todos.ToArray())
            {
                if (_hit.Contains(p) || Vector3.Distance(Flat(p.transform.position), Flat(T.position)) > 2.3f || p.transform.position.y - T.position.y > 2f) continue;
                if (p.ServerHit(Dmg * 0.95f, T.position, E, true, _way * 13f + Vector3.up * 5f)) _hit.Add(p);
            }
        }
    }

    /// <summary>
    /// O dono da Cidade. Pisa em sequência (dá para pular cada onda), pula alto e cai em cima de alguém,
    /// pesca gente com o gancho e varre a arena com o laser. Sem o braço, eletrifica o chão.
    /// </summary>
    sealed class Guindaste : Cerebro
    {
        public const float BeamHeight = 0.95f, BeamLength = 40f, AimSeconds = 1.1f;
        const float Cabo = 28f;
        bool _half, _air;
        float _missile = 6f, _dogs = 6f, _leap = 10f, _hook = 4f, _from, _to, _sweep, _sweepTotal, _under;
        int _last = -1, _chain, _steps;
        readonly Dictionary<Jogador, float> _burned = new Dictionary<Jogador, float>();

        public Guindaste(Inimigo e) : base(e) => Cooldown = 2f;
        public override bool Furia => _half;
        public override float Pressa => _air ? 13f / E.Dados.Speed : _half ? 2.1f : 1.5f;
        public override bool Escondido => _air;

        public override void Ferido(float left)
        {
            if (_half || _air || left > 0.5f) return;
            _half = true;
            _sweep = 0f;
            Pending = null;
            Stop();
            Busy = 2f;
            _missile = 4f; _leap = 0f;
            E.AvisoRpc(Ato.PerdeBraco, T.position, default, 2f);
        }

        protected override void Think(float dt)
        {
            _missile -= dt; _dogs -= dt; _leap -= dt; _hook -= dt;
            if (Cooldown <= 0f)
            {
                if (_half && _dogs <= 0f && Partida.Atual.InimigosVivos < 4)
                {
                    _dogs = 22f;
                    for (int i = 0; i < 1 + Jogador.Todos.Count; i++) Partida.Atual.ServerNasce(Bicho.Cao, T.position + Quaternion.Euler(0f, i * 70f, 0f) * Vector3.back * 8f);
                }
                if (_leap <= 0f) { _last = 3; _chain = _half ? 3 : 1; Leap(); return; }
                if (Distance < 6.5f && _last != 0) { _last = 0; _chain = _half ? 4 : 3; _steps = 0; Stomp(); return; }
                if (!_half && _hook <= 0f && Distance > 4f && Sees(Target)) { Hook(); return; }
                if (_missile <= 0f) { Missiles(); if (!_half) return; }
                if (_last != 2) { _last = 2; Laser(); return; }
                _last = -1;
                Cooldown = 0.3f;
            }
            Face(ToTarget, 60f, dt);
            if (Distance > 5f) { if (E.Agent.isOnNavMesh) { E.Agent.isStopped = false; E.Agent.SetDestination(Target.transform.position); } } else Stop();
        }

        /// <summary>Pisões no ritmo: cada onda vai mais longe, e todas passam por baixo de quem pula na hora.</summary>
        void Stomp()
        {
            float r = 7f + _steps * 1.7f, wait = _steps == 0 ? _half ? 0.9f : 1.1f : _half ? 0.74f : 0.82f;
            _steps++;
            _chain--;
            Prepare(Ato.Pisao, wait, T.position, Vector3.one * r, () =>
            {
                Partida.Atual.FxRpc(FxKind.Smash, T.position, default, r);
                Area(T.position, r, Dmg * 0.95f, 9f, 0.55f);
                if (_chain > 0) { Busy = 0.04f; Pending = Stomp; return; }
                Busy = 0.5f; Cooldown = _half ? 0.6f : 1.1f;
            });
        }

        /// <summary>Some no céu e desce em cima de alguém. Na fúria, três vezes seguidas.</summary>
        void Leap()
        {
            _chain--;
            Prepare(Ato.Salto, _half ? 0.55f : 0.8f, T.position, default, () => { _air = true; _under = _half ? 0.9f : 1.4f; Busy = 99f; if (E.Agent.isOnNavMesh) E.Agent.isStopped = false; });
        }

        void Fall()
        {
            Stop();
            Vector3 at = Mundo.NoChao(T.position);
            const float r = 6.4f;
            Prepare(Ato.Queda, _half ? 0.72f : 0.95f, at, Vector3.one * r, () =>
            {
                _air = false;
                Partida.Atual.FxRpc(FxKind.Smash, at, default, r);
                Area(at, r, Dmg * 1.35f, 14f);
                if (_half) for (int i = 0; i < 4; i++) Partida.Atual.ServerAcido(E, at + Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * 5.4f, 2.3f, Dmg * 0.55f, 5f, Chao.Choque);
                if (_chain > 0 && Target != null) { Busy = 0.25f; Pending = Leap; return; }
                _leap = _half ? 13f : 15f;
                // A queda ainda solta uma onda: quem escapou da sola tem que pular.
                _steps = 2; _chain = 1; Busy = 0.05f; Pending = Stomp;
            });
        }

        /// <summary>O gancho corre reto pelo chão e traz quem pegar para perto da sola.</summary>
        void Hook()
        {
            _hook = 9f;
            Vector3 way = ToTarget, from = Mundo.NoChao(T.position);
            T.rotation = Quaternion.LookRotation(way);
            Prepare(Ato.Gancho, 0.9f, from, way, () =>
            {
                bool any = false;
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    Vector3 to = Flat(p.transform.position - from);
                    float along = Vector3.Dot(to, way);
                    if (!p.Vivo || along < 0f || along > Cabo || (to - way * along).magnitude > 1.5f || p.transform.position.y - from.y > 2.4f) continue;
                    any |= p.ServerHit(Dmg * 0.7f, from, E, true, -way * Mathf.Clamp(along * 1.5f, 8f, 24f) + Vector3.up * 5f);
                }
                Busy = 0.35f;
                if (any) { _last = 0; _steps = 0; _chain = 2; Pending = Stomp; } else Cooldown = 0.7f;
            });
        }

        void Missiles()
        {
            _missile = _half ? 7f : 9f;
            const float seconds = 1.45f;
            var spots = new List<Vector3>();
            foreach (Jogador p in Jogador.Todos) if (p.Vivo) for (int i = 0; i < (_half ? 5 : 4); i++) spots.Add(Mundo.NoChao(p.transform.position + Flat(p.Velocidade) * i * 0.3f + Flat(Random.insideUnitSphere) * i * 2.6f));
            for (int i = 0; i < 6; i++) spots.Add(Mundo.NoChao(T.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(8f, 22f)));
            Inimigo me = E;
            float damage = Dmg;
            bool shock = _half;
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 at = spots[i];
                float late = i * 0.07f;
                bool live = shock && i % 2 == 0;
                E.AvisoRpc(Ato.Misseis, at, Vector3.one * 2.9f, seconds + late);
                Partida.Atual.Depois(seconds + late, () =>
                {
                    Partida.Atual.FxRpc(FxKind.Missile, at, default, 2.9f);
                    foreach (Jogador p in Jogador.Todos.ToArray()) if (Vector3.Distance(p.transform.position, at) < 3.2f) p.ServerHit(damage, at, me, true, Flat(p.transform.position - at).normalized * 6f);
                    if (live) Partida.Atual.ServerAcido(me, at, 2.4f, damage * 0.55f, 5f, Chao.Choque);
                });
            }
            if (!_half) { Cooldown = 0.8f; Busy = 0.7f; }
        }

        void Laser()
        {
            float aim = Quaternion.LookRotation(ToTarget).eulerAngles.y, side = Random.value < 0.5f ? 1f : -1f;
            _from = aim - 75f * side;
            _to = aim + (_half ? 190f : 100f) * side;
            _sweepTotal = _half ? 3.3f : 2.4f;
            Stop();
            E.AvisoRpc(Ato.Laser, new Vector3(_from, _to, _half ? 1f : 0f), default, _sweepTotal);
            Busy = AimSeconds;
            Pending = () =>
            {
                _burned.Clear();
                _sweep = _sweepTotal;
                Busy = _sweepTotal;
                Pending = () => { _sweep = 0f; Cooldown = _half ? 0.5f : 1f; };
            };
        }

        protected override void During(float dt)
        {
            if (_air)
            {
                if (_under < -50f) return;
                _under -= dt;
                if (_under > 0f) { if (Target != null && E.Agent.isOnNavMesh) E.Agent.SetDestination(Target.transform.position + Flat(Target.Velocidade) * 0.3f); return; }
                _under = -100f;
                Fall();
                return;
            }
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
