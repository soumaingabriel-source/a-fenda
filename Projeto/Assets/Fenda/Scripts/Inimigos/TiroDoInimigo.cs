using UnityEngine;

namespace Fenda
{
    public enum TiroTipo : byte { Virote, Laser, Machado, Bala }

    /// <summary>Tiro de inimigo. A cópia do host confere os jogadores; as outras só voam e somem ao bater.</summary>
    public sealed class TiroDoInimigo : MonoBehaviour
    {
        TiroTipo _kind;
        Vector3 _velocity;
        float _life = 3.5f, _damage;
        Inimigo _by;
        bool _server;
        Jogador _reflected;
        Transform _spin;

        public static void Criar(Inimigo by, TiroTipo kind, Vector3 from, Vector3 velocity, float damage, bool server)
        {
            var shot = new GameObject("TiroInimigo").AddComponent<TiroDoInimigo>();
            shot._by = by; shot._kind = kind; shot._velocity = velocity; shot._damage = damage; shot._server = server;
            shot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity));
            Color c = kind switch { TiroTipo.Virote => new Color(1f, 0.4f, 0.1f), TiroTipo.Machado => new Color(1f, 0.75f, 0.45f), TiroTipo.Bala => new Color(1f, 0.7f, 0.2f), _ => new Color(1f, 0.2f, 0.65f) };
            if (kind == TiroTipo.Virote)
            {
                Kit.Tube(shot.transform, Vector3.zero, 0.018f, 0.7f, Mats.Var("castelo_madeira", Color.white, 2f), new Vector3(90f, 0f, 0f), 1f, 6);
                Kit.Tube(shot.transform, Vector3.forward * 0.4f, 0.045f, 0.14f, Mats.Glow(c, 3f), new Vector3(90f, 0f, 0f), 0.02f, 6);
                Sfx.At(from, ProceduralAudio.Bolt2(), 0.6f, 40f);
            }
            else if (kind == TiroTipo.Machado)
            {
                shot._spin = Kit.Group(shot.transform, "Machado");
                Kit.Tube(shot._spin, Vector3.zero, 0.03f, 0.7f, Mats.Var("castelo_madeira", Color.white, 2f), default, 1f, 6);
                Kit.Box(shot._spin, new Vector3(0f, 0.24f, 0.14f), new Vector3(0.05f, 0.3f, 0.3f), Mats.Var("arma_metal", Color.white, 2f));
                Kit.Box(shot._spin, new Vector3(0f, 0.24f, 0.3f), new Vector3(0.03f, 0.36f, 0.05f), Mats.Glow(c, 2f));
                Sfx.At(from, ProceduralAudio.Swing(1), 0.7f, 35f, 0.8f);
            }
            else if (kind == TiroTipo.Bala)
            {
                Kit.Ball(shot.transform, Vector3.zero, new Vector3(0.16f, 0.16f, 0.5f), Mats.Glow(c, 5f));
                Sfx.At(from, ProceduralAudio.Bolt2(), 0.6f, 50f, 1.5f);
                Fx.Flash(from, c, 9f, 7f, 0.06f);
            }
            else
            {
                Kit.Ball(shot.transform, Vector3.zero, new Vector3(0.13f, 0.13f, 0.7f), Mats.Glow(c, 5f));
                Sfx.At(from, ProceduralAudio.Laser(), 0.45f, 40f);
                Fx.Flash(from, c, 6f, 6f, 0.06f);
            }
            var trail = shot.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Mats.Get("fx_particula");
            trail.time = 0.14f; trail.startWidth = 0.09f; trail.endWidth = 0f;
            trail.startColor = c; trail.endColor = new Color(c.r, c.g, c.b, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_spin != null) _spin.Rotate(1100f * dt, 0f, 0f, Space.Self);
            _life -= dt;
            Vector3 from = transform.position, step = _velocity * dt;
            if (_life <= 0f || step.sqrMagnitude < 1e-8f) { if (_life <= 0f) Destroy(gameObject); return; }
            float reach = step.magnitude;
            bool wall = Physics.Raycast(from, step.normalized, out RaycastHit hit, reach, Camadas.Solido, QueryTriggerInteraction.Ignore);
            if (wall) reach = hit.distance;
            Vector3 to = from + step.normalized * reach;
            if (_reflected != null) { if (HitEnemy(from, to)) return; }
            else if (HitPlayer(from, to)) return;
            if (wall)
            {
                Fx.Sparks(hit.point, hit.normal, new Color(1f, 0.6f, 0.4f), 6);
                Destroy(gameObject);
                return;
            }
            transform.position = from + step;
        }

        bool HitPlayer(Vector3 from, Vector3 to)
        {
            foreach (Jogador p in Jogador.Todos)
            {
                if (!p.Vivo) continue;
                Vector3 feet = p.transform.position + Vector3.up * 0.35f, head = p.transform.position + Vector3.up * p.Topo;
                if (SegmentDistance(from, to, feet, head) > (p.Has(Pose.Deslizando) ? 0.3f : 0.5f)) continue;
                if (p.Has(Pose.Esquivando)) continue;
                bool shield = p.Has(Pose.Bloqueando) && Vector3.Angle(p.Frente, -Vector3.ProjectOnPlane(_velocity, Vector3.up)) < 80f;
                if (_server && !p.ServerHit(_damage, from - _velocity.normalized * 2f, null)) continue;
                if (shield && p.Ficha.Is(2, 2))
                {
                    // Muralha nível 2: devolve o tiro para quem atirou.
                    _reflected = p;
                    Vector3 back = _by != null && _by.Vivo ? (_by.Centro - to).normalized : p.Mira;
                    _velocity = back * _velocity.magnitude * 1.4f;
                    _life = 2f;
                    transform.SetPositionAndRotation(to, Quaternion.LookRotation(_velocity));
                    return true;
                }
                Fx.Sparks(to, -_velocity.normalized, new Color(1f, 0.5f, 0.4f), 8);
                Destroy(gameObject);
                return true;
            }
            return false;
        }

        bool HitEnemy(Vector3 from, Vector3 to)
        {
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo || SegmentDistance(from, to, e.Centro - Vector3.up * 0.5f, e.Centro + Vector3.up * 0.5f) > e.Raio + 0.25f) continue;
                if (_server) Combate.Ferir(_reflected, e, _damage * 2.5f * _reflected.Ficha.Power, to, _velocity.normalized, false);
                Fx.Sparks(to, -_velocity.normalized, Fx.Gold, 12);
                Destroy(gameObject);
                return true;
            }
            return false;
        }

        static float SegmentDistance(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            Vector3 u = a1 - a0, v = b1 - b0, w = a0 - b0;
            float a = Vector3.Dot(u, u), b = Vector3.Dot(u, v), c = Vector3.Dot(v, v), d = Vector3.Dot(u, w), e = Vector3.Dot(v, w), det = a * c - b * b;
            float s = det < 1e-5f ? 0f : Mathf.Clamp01((b * e - c * d) / det);
            float t = c < 1e-5f ? 0f : Mathf.Clamp01((b * s + e) / c);
            s = a < 1e-5f ? 0f : Mathf.Clamp01((b * t - d) / a);
            return Vector3.Distance(a0 + u * s, b0 + v * t);
        }
    }
}
