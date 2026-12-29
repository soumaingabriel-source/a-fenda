using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Fenda
{
    public enum EngenhoTipo : byte { Armadilha, Torreta, Drone }

    /// <summary>O que os jogadores deixam no mapa: armadilha da Caçadora, torreta e drone do Engenheiro.</summary>
    public sealed class Engenho : NetworkBehaviour
    {
        static readonly List<Engenho> All = new List<Engenho>();
        EngenhoTipo _kind;
        ulong _ownerId;
        byte _level;
        Jogador _by;
        float _age, _next, _missile, _yaw;
        Transform _head, _spin;
        int _caught;

        /// <summary>Só no host.</summary>
        public static void Criar(Jogador by, EngenhoTipo kind, Vector3 at, float yaw)
        {
            int limit = kind == EngenhoTipo.Armadilha ? 2 : kind == EngenhoTipo.Torreta ? (by.Ficha.Level >= 3 ? 2 : 1) : 1;
            List<Engenho> mine = All.FindAll(e => e._by == by && e._kind == kind);
            while (mine.Count >= limit) { mine[0].Sumir(); mine.RemoveAt(0); }
            Engenho made = Instantiate(Partida.Atual.EngenhoPrefab, at, Quaternion.Euler(0f, yaw, 0f)).GetComponent<Engenho>();
            made._kind = kind;
            made._by = by;
            made._ownerId = by.OwnerClientId;
            made._level = (byte)by.Ficha.Level;
            made.GetComponent<NetworkObject>().Spawn(true);
        }

        public static void LimparTudo() { foreach (Engenho e in All.ToArray()) e.Sumir(); }

        void Sumir()
        {
            All.Remove(this);
            if (IsSpawned) NetworkObject.Despawn();
        }

        protected override void OnSynchronize<T>(ref BufferSerializer<T> serializer)
        {
            serializer.SerializeValue(ref _kind);
            serializer.SerializeValue(ref _ownerId);
            serializer.SerializeValue(ref _level);
            base.OnSynchronize(ref serializer);
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            if (_by == null) _by = Jogador.Todos.Find(p => p.OwnerClientId == _ownerId);
            Material plate = Mats.Var("robo_chapa", new Color(0.65f, 0.85f, 0.45f), 2f), dark = Mats.Var("arma_metal", new Color(0.4f, 0.4f, 0.42f), 2f, 0.5f), glow = Mats.Glow(new Color(0.3f, 1f, 0.5f), 3f);
            switch (_kind)
            {
                case EngenhoTipo.Armadilha:
                    Kit.Tube(transform, Vector3.up * 0.05f, 0.4f, 0.08f, Mats.Var("arma_couro", new Color(0.7f, 0.45f, 0.25f), 2f));
                    for (int i = 0; i < 12; i++) Kit.Tube(transform, Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 0.42f + Vector3.up * 0.14f, 0.035f, 0.24f, Mats.Flat(new Color(0.95f, 0.9f, 0.78f)), Quaternion.Euler(0f, i * 30f, 0f).eulerAngles + new Vector3(24f, 0f, 0f), 0.05f, 5);
                    Kit.Ring(transform, Vector3.up * 0.07f, 1.7f, Mats.Add(new Color(1f, 0.6f, 0.25f, 0.35f)), 0.05f);
                    Kit.Ball(transform, Vector3.up * 0.12f, 0.14f, Mats.Glow(new Color(1f, 0.4f, 0.3f), 3f));
                    break;
                case EngenhoTipo.Torreta:
                    for (int i = 0; i < 3; i++) Kit.Box(transform, Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.3f, 0.2f), new Vector3(0.07f, 0.68f, 0.07f), dark, new Vector3(-34f, i * 120f, 0f));
                    _head = Kit.Group(transform, "Cabeca", Vector3.up * 0.85f);
                    Kit.Box(_head, Vector3.zero, new Vector3(0.34f, 0.28f, 0.42f), plate);
                    foreach (int s in _level >= 3 ? new[] { -1, 1 } : new[] { 0 }) Kit.Tube(_head, new Vector3(s * 0.09f, 0.02f, 0.36f), 0.035f, 0.4f, dark, new Vector3(90f, 0f, 0f));
                    Kit.Ball(_head, new Vector3(0f, 0.17f, 0f), 0.09f, glow);
                    if (_level >= 4) foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) Kit.Tube(_head, new Vector3(s * 0.26f, 0.08f + i * 0.12f, 0.05f), 0.05f, 0.4f, Mats.Glow(new Color(1f, 0.35f, 0.15f), 1.2f), new Vector3(90f, 0f, 0f), 0.7f);
                    Sfx.At(transform.position, ProceduralAudio.Bolt(), 0.7f);
                    break;
                case EngenhoTipo.Drone:
                    _head = Kit.Group(transform, "Casco");
                    Kit.Ball(_head, Vector3.zero, new Vector3(0.4f, 0.22f, 0.4f), plate);
                    Kit.Ball(_head, Vector3.forward * 0.17f, 0.12f, glow);
                    _spin = Kit.Group(_head, "Helice", Vector3.up * 0.14f);
                    Kit.Box(_spin, Vector3.zero, new Vector3(0.7f, 0.012f, 0.06f), dark);
                    Kit.Tube(_head, new Vector3(0f, -0.12f, 0.15f), 0.03f, 0.3f, dark, new Vector3(90f, 0f, 0f));
                    break;
            }
            Fx.Ring(transform.position + Vector3.up * 0.1f, 0.2f, 1.4f, new Color(0.6f, 1f, 0.6f, 0.8f), 0.35f);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Fx.Sparks(transform.position + Vector3.up * 0.4f, Vector3.up, Fx.Gold, 10);
        }

        void Update()
        {
            if (!IsSpawned) return;
            float dt = Time.deltaTime;
            _age += dt;
            if (_spin != null) _spin.Rotate(0f, 1600f * dt, 0f);
            Inimigo target = _kind == EngenhoTipo.Armadilha ? null : Nearest(_kind == EngenhoTipo.Drone ? 16f : 22f);
            if (_head != null && target != null) _head.rotation = Quaternion.Slerp(_head.rotation, Quaternion.LookRotation(target.Centro - _head.position), 1f - Mathf.Exp(-12f * dt));
            if (_kind == EngenhoTipo.Drone && _by != null)
                transform.position = Vector3.Lerp(transform.position, _by.Peito + Quaternion.Euler(0f, Time.time * 50f, 0f) * Vector3.forward * 1.5f + Vector3.up * (1.2f + Mathf.Sin(Time.time * 2f) * 0.15f), 1f - Mathf.Exp(-4f * dt));
            if (!IsServer) return;
            if (_by == null || _age > (_kind == EngenhoTipo.Armadilha ? 25f : 16f)) { Sumir(); return; }
            if (_kind == EngenhoTipo.Armadilha) { Prende(); return; }
            if (target == null) return;
            Ficha f = _by.Ficha;
            _next -= dt;
            if (_next <= 0f)
            {
                _next = (_level >= 3 ? 0.13f : 0.2f) * (_kind == EngenhoTipo.Drone ? 1.5f : 1f);
                Vector3 from = _head.position + _head.forward * 0.5f;
                Partida.Atual.FxRpc(FxKind.Turret, from, target.Centro, 1f);
                Combate.Ferir(_by, target, 9f * f.Power, target.Centro, (target.Centro - from).normalized, false);
            }
            if (_level < 4 || _kind != EngenhoTipo.Torreta) return;
            _missile -= dt;
            if (_missile > 0f) return;
            _missile = 1.5f;
            Vector3 at = target.Centro;
            Jogador by = _by;
            Partida.Atual.MissilRpc(_head.position + Vector3.up * 0.3f, at, 0.5f);
            Partida.Atual.Depois(0.5f, () => { if (by != null) Combate.Explodir(by, at, 3.2f * f.Area, 48f * f.Power, FxKind.Missile); });
        }

        Inimigo Nearest(float reach)
        {
            Inimigo best = null;
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo) continue;
                float d = Vector3.Distance(e.Centro, transform.position);
                if (d >= reach || Physics.Linecast(transform.position + Vector3.up * 0.9f, e.Centro, Camadas.Solido)) continue;
                reach = d;
                best = e;
            }
            return best;
        }

        void Prende()
        {
            if (_age < 0.35f) return;
            foreach (Inimigo e in Combate.Perto(transform.position + Vector3.up * 0.5f, 1.2f))
            {
                if (e.Kind == Bicho.Drone) continue;
                foreach (Inimigo near in Combate.Perto(transform.position + Vector3.up * 0.5f, 3f))
                {
                    if (near.Kind == Bicho.Drone) continue;
                    near.Trap(4f);
                    Combate.Ferir(_by, near, 30f, near.Centro, Vector3.up, false);
                    if (_by.Ficha.Is(1)) near.Poison(_by, 12f * _by.Ficha.Power, 4f);
                }
                SnapRpc();
                Sumir();
                return;
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SnapRpc()
        {
            Sfx.At(transform.position, ProceduralAudio.Snap(), 0.9f, 45f);
            Fx.Ring(transform.position + Vector3.up * 0.2f, 0.4f, 3f, new Color(1f, 0.6f, 0.25f, 1f), 0.35f, 0.2f);
        }
    }
}
