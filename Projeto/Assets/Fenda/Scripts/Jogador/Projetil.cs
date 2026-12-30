using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>
    /// Flecha, onda de energia ou granada de um jogador. Só a cópia do dono acerta de verdade; as outras são enfeite.
    /// </summary>
    public sealed class Projetil : MonoBehaviour
    {
        Jogador _by;
        Ataque _kind;
        Vector3 _velocity, _direction;
        float _gravity, _radius, _life, _charge, _homing, _fuse, _spin;
        int _pierce;
        bool _real, _fire, _tree, _back;
        float _flown;
        readonly HashSet<ulong> _seen = new HashSet<ulong>();
        static readonly Collider[] Near = new Collider[32];

        static Projetil New(string name, Jogador by, Ataque kind, Vector3 from, Vector3 velocity, bool real)
        {
            var p = new GameObject(name).AddComponent<Projetil>();
            p.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity));
            p._by = by; p._kind = kind; p._velocity = velocity; p._direction = velocity.normalized; p._real = real;
            return p;
        }

        public static void Flecha(Jogador by, Vector3 from, Vector3 direction, float charge, bool real)
        {
            Ficha f = by.Ficha;
            bool giant = f.Path == 2 && charge >= 0.98f;
            Projetil p = New("Flecha", by, Ataque.Flecha, from, direction * Mathf.Lerp(34f, 78f, charge) * (giant ? 0.85f : 1f), real);
            p._charge = charge;
            p._gravity = Mathf.Lerp(12f, 4f, charge);
            p._life = 3f;
            p._radius = giant ? 0.2f + f.Level * 0.28f : 0.09f;
            p._pierce = giant ? 99 : 1;
            p._homing = f.Path == 0 ? f.Level switch { 1 => 0f, 2 => 1.6f, 3 => 5f, _ => 8f } : 0f;
            p._tree = giant && f.Level == 4;
            Transform look = Kit.Group(p.transform, "Visual");
            ModeloArma.FlechaVisual(look, giant || f.Path != 2 ? f.Path : -1, giant || f.Path != 2 ? f.Level : 0);
            if (giant) look.localScale = Vector3.one * (f.Level switch { 1 => 1.5f, 2 => 2.1f, 3 => 3.2f, _ => 4.2f });
            Color c = f.Path == 1 ? Fx.Venom : f.Path == 0 ? new Color(1f, 0.4f, 0.75f) : new Color(1f, 0.9f, 0.7f);
            p.Trail(new Color(c.r, c.g, c.b, f.Path < 0 ? 0.35f : 0.8f), giant ? 0.12f + f.Level * 0.12f : 0.035f + (f.Path >= 0 ? 0.02f : 0f), 0.16f);
        }

        public static void Onda(Jogador by, Vector3 from, Vector3 direction, float size, bool real)
        {
            Projetil p = New("Onda", by, Ataque.Onda, from, direction * 27f, real);
            p._life = by.Ficha.Level >= 4 ? 1.7f : by.Ficha.Level >= 3 ? 1.2f : 0.8f;
            p._radius = size * 0.8f;
            p._pierce = by.Ficha.Level >= 3 ? 99 : 2 + by.Ficha.Level;
            float alpha = 0.55f + by.Ficha.Level * 0.1f;
            Transform moon = Kit.Moon(p.transform, Vector3.zero, size, Mats.Add(new Color(0.2f, 0.75f, 1f, alpha)));
            moon.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-22f, 22f));
            Kit.Moon(moon, Vector3.forward * 0.06f, 0.94f, Mats.Add(new Color(0.8f, 1f, 1f, 0.6f)));
            Kit.Moon(moon, Vector3.back * 0.25f, 0.9f, Mats.Add(new Color(0.1f, 0.3f, 1f, 0.35f)));
        }

        public static void Granada(Jogador by, Vector3 from, Vector3 velocity, bool real)
        {
            Projetil p = New("Carga", by, Ataque.Carga, from, velocity, real);
            p._gravity = 18f; p._life = 6f; p._radius = 0.12f; p._fuse = 1.1f; p._pierce = 1; p._spin = 500f;
            // A carga remota do Exile, agora com pavio curto.
            Kit.Box(p.transform, Vector3.zero, new Vector3(0.2f, 0.13f, 0.09f), Mats.Var("robo_chapa", new Color(0.75f, 0.6f, 0.3f), 2f));
            Kit.Box(p.transform, Vector3.zero, new Vector3(0.05f, 0.14f, 0.095f), Mats.Flat(new Color(0.1f, 0.1f, 0.1f)));
            Kit.Box(p.transform, new Vector3(0.06f, 0.03f, 0.05f), new Vector3(0.03f, 0.03f, 0.012f), Mats.Glow(Color.red, 5f));
            p.Trail(new Color(1f, 0.4f, 0.2f, 0.6f), 0.05f, 0.25f);
        }

        public static void Dinamite(Jogador by, Vector3 from, Vector3 velocity, bool real)
        {
            Projetil p = New("Dinamite", by, Ataque.Dinamite, from, velocity, real);
            p._gravity = 17f; p._life = 6f; p._radius = 0.12f; p._fuse = 1.3f; p._pierce = 1; p._spin = 620f;
            Material red = Mats.Flat(new Color(0.75f, 0.1f, 0.07f)), band = Mats.Flat(new Color(0.12f, 0.1f, 0.09f));
            for (int i = 0; i < 3; i++) Kit.Tube(p.transform, Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.035f, 0.03f, 0.26f, red, default, 1f, 8);
            Kit.Tube(p.transform, Vector3.zero, 0.075f, 0.05f, band);
            Kit.Tube(p.transform, Vector3.up * 0.16f, 0.006f, 0.08f, band, default, 1f, 5);
            Kit.Ball(p.transform, Vector3.up * 0.21f, 0.05f, Mats.Glow(new Color(1f, 0.7f, 0.2f), 6f));
            p.Trail(new Color(1f, 0.6f, 0.2f, 0.7f), 0.05f, 0.3f);
        }

        /// <summary>A lança vai até bater ou cansar, e volta para a mão do dono.</summary>
        public static void Lanca(Jogador by, Vector3 from, Vector3 direction, float charge, bool real)
        {
            Projetil p = New("Lança", by, Ataque.LancaVoa, from, direction * 46f, real);
            p._charge = charge; p._gravity = 1.5f; p._life = 3f; p._radius = 0.32f; p._pierce = 999;
            Transform look = Kit.Group(p.transform, "Visual", Vector3.back * 0.6f);
            ModeloArma.LancaVisual(look, by.Ficha.Level);
            p.Trail(by.Ficha.Level >= 4 ? new Color(0.4f, 0.8f, 1f, 0.9f) : new Color(1f, 0.9f, 0.65f, 0.55f), 0.1f + by.Ficha.Level * 0.03f, 0.2f);
        }

        /// <summary>Várias facas de uma vez, abertas em leque.</summary>
        public static void Leque(Jogador by, Vector3 from, Vector3 direction, int count, float fan, bool real)
        {
            Quaternion look = Quaternion.LookRotation(direction);
            for (int i = 0; i < count; i++)
            {
                float side = count == 1 ? 0f : ((float)i / (count - 1) - 0.5f) * fan;
                Faca(by, from + look * Vector3.right * side * 0.006f, look * Quaternion.Euler(0f, side, 0f) * Vector3.forward, real);
            }
        }

        static void Faca(Jogador by, Vector3 from, Vector3 direction, bool real)
        {
            int level = by.Ficha.Level;
            Projetil p = New("Faca", by, Ataque.Faca, from, direction * 45f, real);
            p._gravity = 4f; p._life = 1.5f; p._radius = 0.1f; p._pierce = level >= 3 ? 2 : 1;
            p._homing = level switch { 3 => 4f, 4 => 6.5f, _ => 0f };
            ModeloArma.FacaVisual(Kit.Group(p.transform, "Visual"), level);
            Color c = level >= 3 ? new Color(1f, 0.35f, 0.5f, 0.75f) : new Color(0.95f, 0.95f, 1f, 0.45f);
            p.Trail(c, 0.035f, 0.1f);
        }

        void Trail(Color color, float width, float seconds)
        {
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Mats.Get("fx_particula");
            trail.time = seconds;
            trail.startWidth = width;
            trail.endWidth = 0f;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Rastro curto da espada, preso à câmera.</summary>
        public static void RastroDeGolpe(Transform cam, Color color, float roll, float radius)
        {
            var arc = new GameObject("RastroDaEspada").AddComponent<RastroCurto>();
            arc.transform.SetParent(cam, false);
            arc.transform.localPosition = new Vector3(0f, -0.12f, 0.55f);
            arc.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            arc.Material = new Material(Mats.Get("fx_soma"));
            arc.Color = color;
            Kit.Moon(arc.transform, Vector3.zero, radius, arc.Material);
            arc.Refresh();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f || _by == null) { End(transform.position, false); return; }
            if (_back) { Return(dt); return; }
            if (_fuse > 0f)
            {
                _fuse -= dt;
                if (_fuse <= 0f) { End(transform.position, true); return; }
            }
            if (_homing > 0f) Seek(dt);
            _velocity += Vector3.down * _gravity * dt;
            Vector3 from = transform.position, step = _velocity * dt;
            float length = step.magnitude;
            if (length < 1e-4f) return;
            Vector3 way = step / length;

            float reach = length;
            bool wall = Physics.Raycast(from, way, out RaycastHit hit, length + 0.05f, Camadas.Solido, QueryTriggerInteraction.Ignore);
            if (wall) reach = hit.distance;
            Enemies(from, from + way * reach);
            if (this == null || !enabled) return;
            if (!_fire && _kind == Ataque.Flecha) Shield();
            _flown += length;
            if (_kind == Ataque.LancaVoa && (wall || _flown > 27f)) { Stick(wall ? hit.point : from, wall); return; }
            if (wall && _kind != Ataque.Onda && !(_tree && Mathf.Abs(hit.normal.y) > 0.6f && _life > 2.2f))
            {
                if (_kind is Ataque.Carga or Ataque.Dinamite)
                {
                    // Gruda onde bate, como a carga do Exile.
                    transform.position = hit.point + hit.normal * 0.06f;
                    _velocity = Vector3.zero; _gravity = 0f; _spin = 0f;
                    if (_fuse > 0.45f) _fuse = 0.45f;
                    return;
                }
                Fx.Impact(hit.point, hit.normal, Mundo.Superficie);
                End(hit.point, true);
                return;
            }
            if (wall && _kind == Ataque.Onda) { Fx.Burst(hit.point, Fx.Energy, 12, 4f, 0.25f); End(hit.point, true); return; }
            transform.position = from + step;
            if (_spin > 0f) transform.Rotate(_spin * dt, _spin * 0.6f * dt, 0f);
            else transform.rotation = Quaternion.LookRotation(_velocity) * (_tree ? Quaternion.Euler(0f, 0f, Time.time * 300f) : Quaternion.identity);
            if (_fire) Fx.Glow(transform.position, Random.insideUnitSphere, Fx.Fire, 0.3f, 0.35f);
            if (_tree) Fx.Chips(transform.position, -way, new Color(0.3f, 0.7f, 0.2f), 2, 0.12f);
        }

        /// <summary>Cravou: no nível 2 treme o chão. Depois faz o caminho de volta.</summary>
        void Stick(Vector3 at, bool wall)
        {
            _back = true;
            _life = 2.5f;
            _homing = 0f;
            transform.position = at - _direction * 0.3f;
            if (wall) { Fx.Impact(at, -_direction, Mundo.Superficie); Sfx.At(at, ProceduralAudio.Clang(), 0.6f, 45f, 1.2f); }
            if (_by.Ficha.Level < 2) return;
            _seen.Clear();
            if (_real) _by.AtacarRpc(new Golpe { Tipo = Ataque.LancaCrava, Origem = at, Direcao = _direction, Fim = Mundo.NoChao(at) + Vector3.up * 0.2f });
        }

        void Return(float dt)
        {
            Vector3 to = _by.Peito - transform.position;
            float step = 52f * dt;
            if (to.magnitude < step + 0.8f)
            {
                if (_real && _by.Arma is Fenda.Lanca mine) { mine.Voltou(); Sfx.Flat(ProceduralAudio.Bolt(), 0.4f, 1.3f); }
                Remove();
                return;
            }
            Vector3 from = transform.position;
            _direction = to.normalized;
            transform.SetPositionAndRotation(from + _direction * step, Quaternion.LookRotation(-_direction));
            if (_by.Ficha.Level < 2) return;
            _charge = -Mathf.Abs(_charge);
            Enemies(from, transform.position);
        }

        void Seek(float dt)
        {
            Inimigo best = null;
            float angle = 40f;
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo || _seen.Contains(e.NetworkObjectId)) continue;
                Vector3 to = e.Centro - transform.position;
                float a = Vector3.Angle(_velocity, to);
                if (to.magnitude > 30f || a > angle) continue;
                angle = a;
                best = e;
            }
            if (best == null) return;
            _velocity = Vector3.RotateTowards(_velocity, (best.Centro - transform.position).normalized * _velocity.magnitude, _homing * dt, 0f);
            _gravity = 0f;
        }

        void Shield()
        {
            foreach (Jogador p in Jogador.Todos)
            {
                if (p == _by || !p.Vivo || p.Classe != Classe.Cavaleiro || !p.Has(Pose.Bloqueando)) continue;
                if (Vector3.Distance(transform.position, p.Peito + p.Frente * 0.8f) > (p.Ficha.Is(2, 3) ? 2.8f : 1.8f)) continue;
                if (Partida.Atual == null || (Partida.Atual.Duplas.Value & 1 << (int)Melhoria.DuplaFogo) == 0) return;
                _fire = true;
                Testes.Conta("flecha pegou fogo no escudo");
                Fx.Burst(transform.position, Fx.Fire, 14, 3f, 0.3f);
                return;
            }
        }

        void Enemies(Vector3 from, Vector3 to)
        {
            int count = Physics.OverlapCapsuleNonAlloc(from, to, _radius, Near, 1 << Camadas.Inimigo, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (!Near[i].TryGetComponent(out Alvo zone) || zone.Dono == null || !zone.Dono.Vivo || _seen.Contains(zone.Dono.NetworkObjectId)) continue;
                Inimigo enemy = zone.Dono;
                bool weak = zone.Fraco;
                for (int k = i + 1; k < count && !weak; k++) weak = Near[k].TryGetComponent(out Alvo other) && other.Dono == enemy && other.Fraco;
                _seen.Add(enemy.NetworkObjectId);
                Vector3 point = Near[i].ClosestPoint((from + to) * 0.5f);
                bool last = --_pierce <= 0;
                if (_real && _kind is not (Ataque.Carga or Ataque.Dinamite))
                    _by.AtacarRpc(new Golpe
                    {
                        Tipo = _kind, Origem = from, Direcao = _direction, Fim = last ? point : Vector3.zero, Carga = _charge,
                        Acertos = new[] { new Acerto { Alvo = enemy.NetworkObjectId, Ponto = point, Marcas = (byte)((weak ? Acerto.Fraco : 0) | (_fire ? Acerto.Fogo : 0)) } }
                    });
                Fx.Sparks(point, -_direction, _kind == Ataque.Onda ? Fx.Energy : new Color(1f, 0.85f, 0.6f), 8);
                Sfx.At(point, _kind == Ataque.Onda ? ProceduralAudio.Slash() : ProceduralAudio.Impact(Surface.Flesh), 0.5f);
                if (!last && _kind == Ataque.Faca)
                {
                    // Pula para o próximo que ainda não levou esta faca.
                    Inimigo next = null;
                    float best = 11f;
                    foreach (Inimigo e in Inimigo.Todos)
                    {
                        float d = Vector3.Distance(e.Centro, point);
                        if (!e.Vivo || _seen.Contains(e.NetworkObjectId) || d >= best || Physics.Linecast(point, e.Centro, Camadas.Solido)) continue;
                        best = d;
                        next = e;
                    }
                    if (next == null) { Remove(); return; }
                    _velocity = (next.Centro - point).normalized * _velocity.magnitude;
                    _direction = _velocity.normalized;
                    _life = 0.6f;
                    return;
                }
                if (!last) continue;
                if (_kind is Ataque.Carga or Ataque.Dinamite) End(point, true); else Remove();
                return;
            }
        }

        void End(Vector3 at, bool hit)
        {
            // Flecha e faca só avisam o host quando acertam alguém; na parede rachada também precisam avisar.
            bool crack = hit && _kind is Ataque.Flecha or Ataque.Faca && Mundo.Segredos.Exists(s => s.Parede.SqrDistance(at) < 0.4f);
            if (_real && hit && _by != null && (crack || _kind is Ataque.Carga or Ataque.Dinamite || _kind == Ataque.Flecha && _by.Ficha.Path is 1 or 2))
                _by.AtacarRpc(new Golpe { Tipo = _kind, Origem = at, Direcao = _direction, Fim = at + Vector3.up * 0.05f, Carga = _charge });
            Remove();
        }

        void Remove()
        {
            enabled = false;
            Destroy(gameObject);
        }
    }

    public sealed class RastroCurto : MonoBehaviour
    {
        public Material Material;
        public Color Color;
        float _t;

        public void Refresh()
        {
            Color c = Color; c.a *= 1f - _t;
            Material.SetColor("_BaseColor", c);
            transform.localScale = Vector3.one * (0.85f + _t * 0.25f);
        }

        void Update()
        {
            _t += Time.deltaTime / 0.17f;
            if (_t >= 1f) Destroy(gameObject); else Refresh();
        }

        void OnDestroy() => Destroy(Material);
    }
}
