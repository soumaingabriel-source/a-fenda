using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>As habilidades da tecla F que chegaram com o Deserto. O host faz as contas; o desenho vai por FxKind.</summary>
    static class Dons
    {
        static void Show(FxKind kind, Vector3 a, Vector3 b = default, float s = 1f) => Partida.Atual.FxRpc(kind, a, b, s);
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static List<Inimigo> Perto(Vector3 at, float reach, int most, bool sees)
        {
            var list = Inimigo.Todos.FindAll(e => e.Vivo && Vector3.Distance(e.Centro, at) - e.Raio < reach && (!sees || !Physics.Linecast(at, e.Centro, Camadas.Solido)));
            list.Sort((a, b) => (a.Centro - at).sqrMagnitude.CompareTo((b.Centro - at).sqrMagnitude));
            if (list.Count > most) list.RemoveRange(most, list.Count - most);
            return list;
        }

        /// <summary>Repete uma ação de tempos em tempos. Para sozinho se o jogador sair ou cair.</summary>
        static void Repetir(Jogador p, int times, float every, System.Action<int> go)
        {
            for (int i = 0; i < times; i++) { int k = i; Partida.Atual.Depois(i * every, () => { if (p != null && p.IsSpawned) go(k); }); }
        }

        public static void Usar(Jogador p, Ficha f, Golpe g)
        {
            float power = f.SegundaForca;
            bool third = f.Segunda == 2;
            switch (p.Classe)
            {
                case Classe.Pistoleiro when third: Laco(p, g, power); break;
                case Classe.Pistoleiro: Parceiro(p, power); break;
                case Classe.Cavaleiro when third: Espadona(p, g.Fim, power); break;
                case Classe.Cavaleiro: Pirueta(p, power); break;
                case Classe.Soldado when third: Satelite(p, g.Fim, power); break;
                case Classe.Soldado: Gravidade(p, g.Fim, power); break;
                case Classe.Cacadora when third: Falcao(p, g, power); break;
                default: Raizes(p, g.Fim, power); break;
            }
        }

        /// <summary>Laça todo mundo da frente e arrasta para perto.</summary>
        static void Laco(Jogador p, Golpe g, float power)
        {
            foreach (Inimigo e in Perto(g.Origem, 20f, 9, true))
            {
                if (Vector3.Angle(Flat(g.Direcao), Flat(e.Centro - g.Origem)) > 52f) continue;
                Show(FxKind.Laco, p.Peito, e.Centro);
                Combate.Ferir(p, e, 45f * power, e.Centro, g.Direcao, false, false);
                if (e == null || !e.Vivo) continue;
                e.Stun(1.7f);
                e.Push(Flat(p.transform.position - e.transform.position).normalized * Mathf.Min(22f, Mathf.Max(0f, Vector3.Distance(p.transform.position, e.transform.position) - 3f) * 2.6f));
            }
        }

        /// <summary>O fantasma de um velho parceiro fica no lugar e atira por oito segundos.</summary>
        static void Parceiro(Jogador p, float power)
        {
            Vector3 at = Mundo.NoChao(p.transform.position + Quaternion.Euler(0f, p.Yaw, 0f) * new Vector3(1.3f, 0f, 0.4f));
            Show(FxKind.Parceiro, at, p.Frente, 8f);
            Repetir(p, 22, 0.35f, i =>
            {
                if (i == 0) return;
                List<Inimigo> near = Perto(at + Vector3.up * 1.4f, 26f, 1, true);
                if (near.Count == 0) return;
                Show(FxKind.TiroFantasma, at + Vector3.up * 1.4f, near[0].Centro);
                Combate.Ferir(p, near[0], 34f * power, near[0].Centro, (near[0].Centro - at).normalized, false);
            });
        }

        /// <summary>Uma espada do tamanho de um poste cai do céu e fica dando choque.</summary>
        static void Espadona(Jogador p, Vector3 at, float power)
        {
            Show(FxKind.Espadona, at, default, 5.5f);
            Partida.Atual.Depois(0.55f, () =>
            {
                if (p == null) return;
                Combate.Onda(p, at, 5f, 190f * power, 8f, FxKind.Smash, 1.2f);
                Repetir(p, 8, 0.6f, i =>
                {
                    if (i == 0) return;
                    foreach (Inimigo e in Perto(at + Vector3.up * 1.5f, 8f, 4, false)) { Show(FxKind.Lightning, at + Vector3.up * 3.2f, e.Centro); Combate.Ferir(p, e, 26f * power, e.Centro, (e.Centro - at).normalized, false, false); e.Stun(0.25f); }
                });
            });
        }

        /// <summary>Roda com a arma aberta e leva junto quem estiver perto. Dá para andar.</summary>
        static void Pirueta(Jogador p, float power) => Repetir(p, 11, 0.24f, i =>
        {
            if (!p.Vivo) return;
            Show(FxKind.Pirueta, p.transform.position + Vector3.up, default, 4f);
            foreach (Inimigo e in Perto(p.Peito, 4f, 20, false)) { Combate.Ferir(p, e, 24f * power, e.Centro, (e.Centro - p.Peito).normalized, false); e.Push(Flat(p.transform.position - e.transform.position).normalized * 2f); }
        });

        /// <summary>Um raio desce do céu e vai atrás de quem estiver mais perto dele.</summary>
        static void Satelite(Jogador p, Vector3 at, float power)
        {
            Vector3 spot = at;
            Repetir(p, 26, 0.15f, i =>
            {
                List<Inimigo> near = Perto(spot, 18f, 1, false);
                if (near.Count > 0) spot = Vector3.MoveTowards(spot, Mundo.NoChao(near[0].transform.position), 1.15f);
                Show(FxKind.Satelite, spot, default, 2.6f);
                foreach (Inimigo e in Perto(spot + Vector3.up, 2.6f, 20, false)) { Combate.Ferir(p, e, 22f * power, e.Centro, Vector3.down, false, false); e.Burn(p, 9f * power, 2f); }
            });
        }

        /// <summary>Junta todo mundo num ponto e só depois estoura.</summary>
        static void Gravidade(Jogador p, Vector3 at, float power)
        {
            Vector3 core = at + Vector3.up * 1.2f;
            Show(FxKind.Gravidade, core, default, 2.4f);
            Repetir(p, 12, 0.2f, i =>
            {
                foreach (Inimigo e in Perto(core, 9f, 30, false))
                {
                    Vector3 to = Flat(core - e.transform.position);
                    e.Push(to.normalized * Mathf.Min(7f, to.magnitude * 2.2f));
                    if (i % 3 == 0) Combate.Ferir(p, e, 9f * power, e.Centro, to.normalized, false, false);
                }
            });
            Partida.Atual.Depois(2.45f, () => { if (p != null) Combate.Explodir(p, core, 5.2f, 165f * power, FxKind.HeadBoom); });
        }

        /// <summary>O falcão visita um inimigo de cada vez e deixa todos marcados.</summary>
        static void Falcao(Jogador p, Golpe g, float power)
        {
            Vector3 from = p.Olho + Vector3.up * 2.5f;
            var seen = new Dictionary<Inimigo, int>();
            Repetir(p, 9, 0.22f, i =>
            {
                List<Inimigo> near = Perto(p.Peito, 28f, 30, false);
                if (near.Count == 0) return;
                near.Sort((a, b) => (seen.TryGetValue(a, out int x) ? x : 0).CompareTo(seen.TryGetValue(b, out int y) ? y : 0));
                Inimigo e = near[0];
                seen[e] = seen.TryGetValue(e, out int n) ? n + 1 : 1;
                Show(FxKind.Falcao, from, e.Centro);
                from = e.Centro + Vector3.up * 2.4f;
                e.Mark(5f);
                e.Bleed(p, 8f * power, 4);
                Combate.Ferir(p, e, 52f * power, e.Centro, Vector3.down, false);
            });
        }

        /// <summary>Raízes prendem e envenenam uma área grande.</summary>
        static void Raizes(Jogador p, Vector3 at, float power)
        {
            Show(FxKind.Raizes, at, default, 6.5f);
            foreach (Inimigo e in Perto(at + Vector3.up, 6.5f, 30, false)) { Combate.Ferir(p, e, 40f * power, e.Centro, Vector3.up, false, false); e.Stun(3.2f * Mathf.Sqrt(power)); }
            Combate.Pool(p, at, 6f, 16f * power, 5f, Chao.Veneno);
        }

        // ---------- desenho, igual em todas as telas ----------

        /// <summary>Uma peça que nasce, faz alguma coisa e some.</summary>
        sealed class Peca : MonoBehaviour
        {
            public System.Action<float, float> Quadro;
            public float Vida;
            float _t;
            void Update() { _t += Time.deltaTime; if (_t >= Vida) { Destroy(gameObject); return; } Quadro?.Invoke(_t, Time.deltaTime); }
        }

        static Peca Nova(string name, Vector3 at, float life)
        {
            var piece = new GameObject(name).AddComponent<Peca>();
            piece.transform.position = at;
            piece.Vida = life;
            return piece;
        }

        static float s_beam;
        static Peca s_ray;

        public static void Mostrar(FxKind kind, Vector3 a, Vector3 b, float s)
        {
            Color ghost = new Color(0.35f, 0.95f, 1f), steel = new Color(0.5f, 0.75f, 1f);
            switch (kind)
            {
                case FxKind.Laco:
                    for (int i = 0; i < 3; i++) Fx.Line(a, b, new Color(0.95f, 0.75f, 0.4f, 1f), 0.09f, 0.25f + i * 0.12f);
                    Fx.Ring(b, 1.3f, 0.4f, new Color(1f, 0.8f, 0.4f, 1f), 0.35f, 0.16f);
                    Sfx.At(b, ProceduralAudio.Swing(1), 0.6f, 40f, 1.3f);
                    break;
                case FxKind.Parceiro:
                {
                    Peca spirit = Nova("Parceiro", a, s);
                    spirit.transform.rotation = Quaternion.LookRotation(b.sqrMagnitude > 0.1f ? Vector3.ProjectOnPlane(b, Vector3.up) : Vector3.forward);
                    Boneco body = Boneco.Criar(spirit.transform, "pistoleiro");
                    foreach (Renderer r in body.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = Mats.Add(new Color(0.12f, 0.55f, 0.75f, 0.5f)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                    body.Hold("SegurarArma");
                    spirit.Quadro = (t, dt) =>
                    {
                        Inimigo near = null; float best = 26f;
                        foreach (Inimigo e in Inimigo.Todos) { float d = Vector3.Distance(e.transform.position, a); if (e.Vivo && d < best) { best = d; near = e; } }
                        if (near != null) { Vector3 way = near.transform.position - a; way.y = 0f; if (way.sqrMagnitude > 0.1f) spirit.transform.rotation = Quaternion.Slerp(spirit.transform.rotation, Quaternion.LookRotation(way), dt * 9f); }
                        spirit.transform.position = a + Vector3.up * (0.12f + Mathf.Sin(t * 2.4f) * 0.08f);
                        if (Random.value < dt * 24f) Fx.Glow(a + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0f, 1.8f), Random.Range(-0.4f, 0.4f)), Vector3.up * 0.8f, ghost, 0.12f, 0.8f);
                    };
                    Fx.Burst(a + Vector3.up, ghost, 34, 4f, 0.25f, 0.8f);
                    Sfx.At(a, ProceduralAudio.Rift(), 0.5f, 40f, 1.6f);
                    break;
                }
                case FxKind.TiroFantasma:
                    Fx.Line(a, b, new Color(0.35f, 0.95f, 1f, 1f), 0.07f, 0.18f);
                    Fx.Burst(b, ghost, 7, 2.5f, 0.16f);
                    Fx.Flash(a, ghost, 10f, 6f, 0.07f);
                    Sfx.At(a, ProceduralAudio.Bolt2(), 0.5f, 40f, 1.25f);
                    break;
                case FxKind.Espadona:
                {
                    Fx.Warn(a, 5f, 0.55f, steel);
                    Peca sword = Nova("Espadona", a, s);
                    Transform t0 = Kit.Group(sword.transform, "Lamina", Vector3.up * 26f, new Vector3(180f, 25f, 0f));
                    Material blade = Mats.Var("arma_metal", new Color(0.9f, 0.96f, 1.1f), 0.8f), gold = Mats.Var("arma_metal", new Color(1.3f, 0.92f, 0.35f), 1f), edge = Mats.Glow(steel, 3f);
                    Kit.Box(t0, new Vector3(0f, 0.6f, 0f), new Vector3(0.9f, 5.2f, 0.18f), blade); Kit.Box(t0, new Vector3(0f, 0.6f, 0f), new Vector3(0.16f, 5f, 0.22f), edge);
                    Kit.Box(t0, new Vector3(0f, -2.1f, 0f), new Vector3(2.6f, 0.3f, 0.4f), gold); Kit.Tube(t0, new Vector3(0f, -2.9f, 0f), 0.14f, 1.4f, Mats.Var("arma_couro", Color.white, 1f)); Kit.Ball(t0, new Vector3(0f, -3.7f, 0f), 0.45f, gold);
                    Kit.NoShadow(sword.transform);
                    sword.Quadro = (t, dt) =>
                    {
                        t0.localPosition = Vector3.up * (t < 0.55f ? Mathf.Lerp(26f, 2.6f, t / 0.55f) : 2.6f - Mathf.Clamp01(t - s + 0.5f) * 8f);
                        if (t > 0.55f && Random.value < dt * 14f) Fx.Sparks(a + Vector3.up * Random.Range(0.5f, 4f), Random.onUnitSphere, steel, 3, 1f);
                    };
                    Sfx.At(a, ProceduralAudio.Whistle(), 0.7f, 60f, 1.2f);
                    break;
                }
                case FxKind.Pirueta:
                    Fx.Ring(a, s * 0.5f, s, new Color(0.65f, 0.85f, 1f, 0.95f), 0.22f, 0.2f);
                    Fx.Ring(a + Vector3.down * 0.4f, s * 0.8f, s * 0.9f, new Color(1f, 0.9f, 0.6f, 0.6f), 0.18f, 0.1f);
                    Sfx.At(a, ProceduralAudio.Swing(Random.Range(0, 3)), 0.7f, 35f, 1.1f);
                    break;
                case FxKind.Satelite:
                    if (s_ray == null)
                    {
                        s_ray = Nova("Satelite", a, 9f);
                        Transform beam = Kit.Group(s_ray.transform, "Raio");
                        Kit.Tube(beam, Vector3.up * 20f, s * 0.75f, 40f, Mats.Add(new Color(1f, 0.35f, 0.1f, 0.28f)), default, 1f, 14); Kit.Tube(beam, Vector3.up * 20f, s * 0.32f, 40f, Mats.Add(new Color(1f, 0.9f, 0.6f, 0.9f)), default, 1f, 12);
                        Kit.NoShadow(s_ray.transform);
                        Peca me = s_ray;
                        me.Quadro = (t, dt) => { if (Time.time > s_beam + 0.3f) { Object.Destroy(me.gameObject); return; } float w = 0.85f + Random.value * 0.3f; beam.localScale = new Vector3(w, 1f, w); };
                        Sfx.At(a, ProceduralAudio.Beam(), 0.9f, 70f, 0.8f);
                    }
                    s_beam = Time.time;
                    s_ray.transform.position = a;
                    Fx.Sparks(a + Vector3.up * 0.2f, Vector3.up, Fx.Fire, 8, 1.6f, 1.3f); Fx.Dust(a, Vector3.up, new Color(0.3f, 0.25f, 0.22f, 0.5f), 2, 1.2f, 2f); Fx.ShakeAt(a, 0.12f, 18f);
                    break;
                case FxKind.Gravidade:
                {
                    Peca hole = Nova("Gravidade", a, s);
                    Transform ball = Kit.Ball(hole.transform, Vector3.zero, 0.9f, Mats.Flat(new Color(0.02f, 0f, 0.05f))), halo = Kit.Ring(hole.transform, Vector3.zero, 1.1f, Mats.Glow(new Color(0.7f, 0.3f, 1f), 4f), 0.12f, new Vector3(24f, 0f, 10f));
                    Kit.NoShadow(hole.transform);
                    hole.Quadro = (t, dt) =>
                    {
                        ball.localScale = Vector3.one * (0.5f + t * 0.5f + Mathf.Sin(t * 30f) * 0.05f); halo.Rotate(0f, 420f * dt, 90f * dt);
                        Vector3 d = Random.onUnitSphere * Random.Range(3f, 7f); d.y *= 0.4f;
                        if (Random.value < dt * 90f) Fx.Glow(a + d, -d * 2f, new Color(0.75f, 0.4f, 1f), 0.2f, 0.45f);
                    };
                    Sfx.At(a, ProceduralAudio.Rift(), 0.9f, 60f, 0.6f);
                    break;
                }
                case FxKind.Falcao:
                    Fx.Line(a, b, new Color(1f, 0.55f, 0.35f, 0.9f), 0.14f, 0.3f); Fx.Line(b, b + Vector3.up * 2.4f, new Color(1f, 0.85f, 0.6f, 0.7f), 0.08f, 0.3f);
                    Fx.Chips(b, Vector3.up, new Color(0.7f, 0.45f, 0.25f), 8, 0.08f, 1.1f);
                    Sfx.At(b, ProceduralAudio.Whistle(), 0.45f, 40f, 2.2f);
                    break;
                case FxKind.Raizes:
                {
                    Peca roots = Nova("Raizes", a, 4.6f);
                    Material wood = Mats.Var("castelo_madeira", new Color(0.55f, 0.8f, 0.4f), 1.2f), thorn = Mats.Glow(new Color(0.6f, 1f, 0.3f), 1.6f);
                    for (int i = 0; i < 22; i++)
                    {
                        Vector2 r = Random.insideUnitCircle * s * 0.95f;
                        Transform root = Kit.Group(roots.transform, "Raiz", new Vector3(r.x, 0f, r.y), new Vector3(Random.Range(-28f, 28f), Random.Range(0f, 360f), Random.Range(-28f, 28f)));
                        float h = Random.Range(0.8f, 1.9f);
                        Kit.Tube(root, Vector3.up * h * 0.5f, 0.13f, h, wood, default, 0.1f, 6); if (i % 3 == 0) Kit.Ball(root, Vector3.up * h * 0.6f, 0.13f, thorn);
                    }
                    roots.Quadro = (t, dt) => roots.transform.localScale = new Vector3(1f, Mathf.Clamp01(t * 5f) * Mathf.Clamp01((4.6f - t) * 2f) + 0.01f, 1f);
                    Fx.Dust(a, Vector3.up, new Color(0.45f, 0.35f, 0.22f, 0.7f), 26, 1.4f, 3f); Fx.Ring(a + Vector3.up * 0.1f, 0.4f, s, new Color(0.5f, 1f, 0.3f, 0.8f), 0.5f, 0.14f);
                    Sfx.At(a, ProceduralAudio.Smash(), 0.7f, 50f, 0.8f);
                    break;
                }
            }
        }
    }
}
