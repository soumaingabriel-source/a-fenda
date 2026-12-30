using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Fenda
{
    public enum Ataque : byte { Tiro, TiroFantasma, Golpe, GolpeForte, Onda, Investida, Fuzil, Trilho, Flecha, Carga, Armadilha, Torretas, Escopeta, Estocada, LancaVoa, LancaCrava, Faca, Chama, Dinamite, Duelo, Segunda, Pancada }

    /// <summary>O que pode ficar no chão por um tempo.</summary>
    public enum Chao : byte { Fogo, Veneno, Cura, Flechas, Acido, Roxo, Choque }

    public struct Acerto : INetworkSerializable
    {
        public const byte Fraco = 1, Fogo = 2;
        /// <summary>Escopeta: quantos chumbos pegaram, nos bits de cima das marcas.</summary>
        public int Chumbos => Mathf.Max(1, Marcas >> 2);
        public ulong Alvo;
        public Vector3 Ponto;
        public byte Marcas;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Alvo);
            s.SerializeValue(ref Ponto);
            s.SerializeValue(ref Marcas);
        }
    }

    /// <summary>O que o dono da arma informa ao host: de onde, para onde, com quanta carga e em quem pegou.</summary>
    public struct Golpe : INetworkSerializable
    {
        public Ataque Tipo;
        public Vector3 Origem, Direcao, Fim;
        public float Carga;
        public Acerto[] Acertos;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Tipo);
            s.SerializeValue(ref Origem);
            s.SerializeValue(ref Direcao);
            s.SerializeValue(ref Fim);
            s.SerializeValue(ref Carga);
            byte count = (byte)(Acertos?.Length ?? 0);
            s.SerializeValue(ref count);
            if (s.IsReader) Acertos = new Acerto[count];
            for (int i = 0; i < count; i++) Acertos[i].NetworkSerialize(s);
        }
    }

    /// <summary>Contas do host: dano, caminhos das classes, explosões, áreas e melhorias de dupla.</summary>
    public static class Combate
    {
        sealed class Area { public Vector3 At; public float Radius, Dps, Until, Next; public Chao Kind; public Jogador By; }

        static readonly List<Area> Areas = new List<Area>();
        static readonly List<Inimigo> Near = new List<Inimigo>();
        static int s_depth; // explosão que causa explosão tem limite

        public static void Clear() { Areas.Clear(); s_depth = 0; }

        static void Show(FxKind kind, Vector3 a, Vector3 b = default, float s = 1f) => Partida.Atual.FxRpc(kind, a, b, s);

        static bool Dupla(Melhoria m) => (Partida.Atual.Duplas.Value & 1 << (int)m) != 0;

        /// <summary>Fere um inimigo já contando dano geral, crítico e melhorias de dupla.</summary>
        public static void Ferir(Jogador by, Inimigo target, float damage, Vector3 point, Vector3 direction, bool weak, bool canCrit = true)
        {
            if (target == null || !target.Vivo) return;
            bool crit = false;
            if (by != null)
            {
                Ficha f = by.Ficha;
                damage *= f.Damage;
                if (f.Desespero > 0f && by.Hp.Value < f.MaxHp * 0.4f) damage *= 1f + f.Desespero;
                crit = canCrit && Random.value < f.Crit;
                if (crit) damage *= f.CritMul;
                if (f.Tem(Melhoria.Termico) && (target.Queimando || target.Envenenado || target.Sangrando)) damage *= 1.2f;
                if (f.Tem(Melhoria.Impressao) && target.Hp.Value > target.MaxHp - 0.5f) damage *= 2f;
                if (f.Tem(Melhoria.BolaDeNeve)) damage *= 1f + 0.02f * Mathf.Min(20, by.Neve);
                if (Partida.Atual.Evento.Value == Evento.Vidro) damage *= 1.5f;
                if (by.Classe == Classe.Soldado && target.Preso && Dupla(Melhoria.DuplaArmadilha)) { damage *= 2f; Testes.Conta("Pato sentado: dano dobrado"); }
            }
            Vector3 from = target.Centro;
            target.Damage(damage, by, point, direction, crit, weak);
            if (by != null && target.Vivo && !target.Grande && target.Hp.Value < target.MaxHp * 0.16f && by.Ficha.Tem(Melhoria.Guilhotina)) target.Damage(target.MaxHp, by, point, direction, true, weak);
            if (by != null && canCrit && by.Ficha.Faisca > 0f && Random.value < by.Ficha.Faisca) Pula(by, from, target, 1, 8f, damage * 0.5f);
        }

        /// <summary>Raio que salta para os inimigos mais próximos.</summary>
        public static void Pula(Jogador by, Vector3 from, Inimigo not, int count, float reach, float damage)
        {
            List<Inimigo> near = Perto(from, reach);
            near.Remove(not);
            near.Sort((a, b) => (a.Centro - from).sqrMagnitude.CompareTo((b.Centro - from).sqrMagnitude));
            for (int i = 0; i < near.Count && i < count; i++)
            {
                Show(FxKind.Lightning, from, near[i].Centro);
                near[i].Damage(damage, by, near[i].Centro, (near[i].Centro - from).normalized, false, false);
            }
        }

        public static List<Inimigo> Perto(Vector3 at, float radius)
        {
            Near.Clear();
            foreach (Inimigo e in Inimigo.Todos)
                if (e.Vivo && Vector3.Distance(e.Centro, at) < radius + e.Raio) Near.Add(e);
            return new List<Inimigo>(Near);
        }

        public static void Explodir(Jogador by, Vector3 at, float radius, float damage, FxKind look = FxKind.Explosion, bool burn = false)
        {
            if (s_depth > 3) return;
            s_depth++;
            Show(look, at, default, radius);
            for (int i = 0; i < Mundo.Segredos.Count; i++) if (Mundo.Segredos[i].Parede.SqrDistance(at) < radius * radius * 0.3f) Partida.Atual.ServerRacha(i, 1.5f, Mundo.Segredos[i].Painel);
            foreach (Inimigo e in Perto(at, radius))
            {
                float fall = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(Vector3.Distance(e.Centro, at) / (radius + e.Raio)));
                Vector3 away = (e.Centro - at).normalized;
                Ferir(by, e, damage * fall, e.Centro, away, false, false);
                e.Push(away * Mathf.Min(8f, damage * 0.07f));
                if (burn) e.Burn(by, 9f * (by != null ? by.Ficha.Power : 1f), 3f);
            }
            s_depth--;
        }

        public static void Onda(Jogador by, Vector3 at, float radius, float damage, float push, FxKind look, float stun = 0.5f)
        {
            Show(look, at, default, radius);
            foreach (Inimigo e in Perto(at, radius))
            {
                Vector3 away = e.transform.position - at; away.y = 0f;
                Ferir(by, e, damage, e.Centro, away.normalized, false, false);
                e.Push(away.normalized * push + Vector3.up * 2f);
                e.Stun(stun);
            }
        }

        public static void Pool(Jogador by, Vector3 at, float radius, float dps, float seconds, Chao kind)
        {
            Areas.RemoveAll(a => a.By == by && a.Kind == kind && Vector3.Distance(a.At, at) < 1.2f);
            if (Areas.Count > 30) Areas.RemoveAt(0);
            Areas.Add(new Area { At = at, Radius = radius, Dps = dps, Until = Time.time + seconds, Kind = kind, By = by });
            Partida.Atual.PocaRpc(at, radius, seconds, kind);
        }

        public static void Tick()
        {
            for (int i = Areas.Count - 1; i >= 0; i--)
            {
                Area a = Areas[i];
                if (Time.time > a.Until || a.By == null) { Areas.RemoveAt(i); continue; }
                if (Time.time < a.Next) continue;
                a.Next = Time.time + 0.4f;
                if (a.Kind == Chao.Cura)
                {
                    foreach (Jogador p in Jogador.Todos)
                        if (p.Vivo && Vector3.Distance(p.transform.position, a.At) < a.Radius && p.Hp.Value < p.Ficha.MaxHp) { p.ServerHeal(a.Dps * 0.4f); Show(FxKind.Heal, p.Peito); }
                    continue;
                }
                foreach (Inimigo e in Perto(a.At, a.Radius))
                    if (a.Kind == Chao.Veneno) e.Poison(a.By, a.Dps, 3f);
                    else if (a.Kind == Chao.Fogo) e.Burn(a.By, a.Dps, 1.5f);
                    else Ferir(a.By, e, a.Dps * 0.4f, e.Centro, Vector3.down, false);
            }
        }

        /// <summary>Tiro ou golpe na parede rachada: três bons acertos e ela cai.</summary>
        static void Rachar(Golpe g)
        {
            if (g.Direcao.sqrMagnitude < 0.01f) return;
            float reach = g.Tipo switch { Ataque.Golpe or Ataque.GolpeForte or Ataque.Investida => 3.4f, Ataque.Estocada => 4.6f, Ataque.Chama or Ataque.Escopeta => 7f, _ => Mathf.Max(3f, Vector3.Distance(g.Origem, g.Fim) + 0.8f) };
            for (int i = 0; i < Mundo.Segredos.Count; i++)
            {
                Bounds wall = Mundo.Segredos[i].Parede;
                wall.Expand(0.3f);
                if (!wall.IntersectRay(new Ray(g.Origem, g.Direcao), out float d) || d > reach) continue;
                Partida.Atual.ServerRacha(i, g.Tipo is Ataque.Fuzil or Ataque.Chama or Ataque.Faca ? 0.5f : 1.05f, g.Origem + g.Direcao.normalized * d);
            }
        }

        public static void Resolver(Jogador p, Golpe g)
        {
            if (Mundo.Segredos.Count > 0) Rachar(g);
            g.Acertos ??= System.Array.Empty<Acerto>(); // o host chama direto, sem passar pela rede
            Ficha f = p.Ficha;
            switch (g.Tipo)
            {
                case Ataque.Tiro: case Ataque.TiroFantasma: Bala(p, f, g); break;
                case Ataque.Golpe: case Ataque.GolpeForte: Espada(p, f, g); break;
                case Ataque.Onda:
                    foreach (Acerto a in g.Acertos)
                        if (Inimigo.Achar(a.Alvo) is Inimigo hit)
                        {
                            Ferir(p, hit, (f.Level switch { 1 => 34f, 2 => 30f, 3 => 40f, _ => 46f }) * f.Power, a.Ponto, g.Direcao, false);
                            if (Dupla(Melhoria.DuplaMarca)) hit.Mark(4f);
                        }
                    break;
                case Ataque.Investida:
                    foreach (Acerto a in g.Acertos)
                        if (Inimigo.Achar(a.Alvo) is Inimigo hit)
                        {
                            Ferir(p, hit, 45f, a.Ponto, g.Direcao, false);
                            hit.Push(g.Direcao * 14f + Vector3.up * 4f);
                            hit.Stun(1f);
                            Show(FxKind.Block, a.Ponto, -g.Direcao);
                        }
                    break;
                case Ataque.Fuzil: case Ataque.Trilho: Fuzil(p, f, g); break;
                case Ataque.Flecha: Flecha(p, f, g); break;
                case Ataque.Carga:
                {
                    bool eng = f.Path == 2;
                    float power = eng ? 1.25f * f.Power : 1f;
                    Explodir(p, g.Fim, 4.4f * (eng ? 1.15f * f.Area : 1f), 115f * power);
                    break;
                }
                case Ataque.Escopeta: Chumbo(p, f, g); break;
                case Ataque.Estocada: case Ataque.LancaVoa: Lanca(p, f, g); break;
                case Ataque.LancaCrava: Onda(p, g.Fim, 3.6f * f.Area, 45f * f.Power, 6f, FxKind.Shockwave); break;
                case Ataque.Faca:
                    foreach (Acerto a in g.Acertos)
                        if (Inimigo.Achar(a.Alvo) is Inimigo hit)
                        {
                            bool weak = (a.Marcas & Acerto.Fraco) != 0;
                            if (f.Level >= 2) hit.Bleed(p, 3f * f.Power, 5);
                            Ferir(p, hit, (f.Level switch { 1 => 17f, 2 => 12.5f, 3 => 11.5f, _ => 10f }) * f.Power * (weak ? 1.5f : 1f), a.Ponto, g.Direcao, weak);
                        }
                    break;
                case Ataque.Chama: Chama(p, f, g); break;
                case Ataque.Dinamite:
                    Explodir(p, g.Fim, 5.6f, 135f * f.SegundaForca, FxKind.Explosion, true);
                    Pool(p, g.Fim, 3.6f, 13f * f.SegundaForca, 4f, Chao.Fogo);
                    break;
                case Ataque.Duelo:
                    foreach (Acerto a in g.Acertos) if (Inimigo.Achar(a.Alvo) is Inimigo hit) Ferir(p, hit, 85f * f.SegundaForca, a.Ponto, g.Direcao, true);
                    break;
                case Ataque.Segunda: Segunda(p, f, g); break;
                case Ataque.Pancada:
                {
                    bool iron = f.Tem(Melhoria.Sola);
                    Onda(p, g.Fim, Mathf.Lerp(2.7f, 4.4f, g.Carga) * (iron ? 1.7f : 1f), Mathf.Lerp(30f, 85f, g.Carga) * (1f + 0.2f * f.Level) * (iron ? 2.5f : 1f), 7f, FxKind.Smash, 0.7f);
                    break;
                }
                case Ataque.Armadilha: Engenho.Criar(p, EngenhoTipo.Armadilha, g.Fim, p.Yaw); break;
                case Ataque.Torretas:
                    if (!f.Is(2, 2)) break;
                    Engenho.Criar(p, EngenhoTipo.Torreta, g.Fim, p.Yaw);
                    if (f.Level >= 3) Engenho.Criar(p, EngenhoTipo.Torreta, g.Fim + Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.right * 1.6f, p.Yaw);
                    if (f.Level >= 4) Engenho.Criar(p, EngenhoTipo.Drone, p.Peito + Vector3.up * 1.4f, p.Yaw);
                    break;
            }
        }

        static void Bala(Jogador p, Ficha f, in Golpe g)
        {
            float damage = g.Tipo == Ataque.TiroFantasma ? 15f * f.Power : f.Path == 2 ? 27f : 36f;
            Inimigo first = null;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                first = hit;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                if (hit.Marcado && Dupla(Melhoria.DuplaMarca))
                {
                    hit.Mark(0f);
                    Testes.Conta("Alvo pintado: tiro explodiu");
                    Explodir(p, a.Ponto, 3.4f, 60f);
                }
                Ferir(p, hit, damage * (weak ? 1.7f : 1f), a.Ponto, g.Direcao, weak);
            }
            if (f.Path == 1)
            {
                float radius = (f.Level switch { 1 => 2f, 2 => 2.7f, 3 => 3f, _ => 5.4f }) * f.Area, boom = (f.Level switch { 1 => 20f, 2 => 26f, 3 => 30f, _ => 62f }) * f.Power;
                Explodir(p, g.Fim, radius, boom, f.Level >= 4 ? FxKind.Nuke : FxKind.Explosion, f.Level >= 2);
                if (f.Level >= 2) Pool(p, g.Fim, radius * 0.7f, 7f * f.Power, 2.5f, Chao.Fogo);
                if (f.Level == 3)
                    for (int i = 0; i < 3; i++)
                        {
                        Vector3 at = g.Fim + Vector3.Scale(Random.insideUnitSphere, new Vector3(3f, 0.3f, 3f));
                        Partida.Atual.Depois(0.16f + i * 0.09f, () => Explodir(p, at, 1.7f * f.Area, 16f * f.Power));
                    }
            }
            else if (f.Path == 0) Ricochete(p, f, first, g.Fim, damage);
        }

        static void Ricochete(Jogador p, Ficha f, Inimigo first, Vector3 from, float damage)
        {
            if (first == null && f.Level < 2) return; // na parede, só a partir do nível 2
            int bounces = f.Level switch { 1 => 1, 2 => 3, 3 => 5, _ => 14 };
            float reach = (f.Level switch { 1 => 9f, 2 => 12f, 3 => 14f, _ => 40f }) * f.Area;
            var seen = new HashSet<Inimigo>();
            if (first != null) seen.Add(first);
            for (int i = 0; i < bounces; i++)
            {
                Inimigo next = null;
                float best = reach;
                foreach (Inimigo e in Inimigo.Todos)
                {
                    if (!e.Vivo || seen.Contains(e)) continue;
                    float d = Vector3.Distance(e.Centro, from);
                    if (d >= best || f.Level < 4 && Physics.Linecast(from, e.Centro, Camadas.Solido)) continue;
                    best = d;
                    next = e;
                }
                if (next == null)
                {
                    // Sem mais ninguém: no nível 4 a bala volta em quem já acertou.
                    if (f.Level < 4 || seen.Count == 0 || i > 9) break;
                    seen.Clear();
                    continue;
                }
                seen.Add(next);
                Vector3 to = next.Centro;
                Show(FxKind.Ricochet, from, to, f.Level);
                if (f.Level >= 4) Show(FxKind.Lightning, from, to);
                Ferir(p, next, damage * (f.Level >= 3 ? 0.75f : 0.65f) * f.Power, to, (to - from).normalized, false);
                if (f.Level >= 3) foreach (Inimigo e in Perto(to, 2.2f * f.Area)) if (e != next) { Show(FxKind.Lightning, to, e.Centro); Ferir(p, e, 9f * f.Power, e.Centro, Vector3.up, false, false); }
                from = to;
            }
        }

        static void Espada(Jogador p, Ficha f, in Golpe g)
        {
            bool heavy = g.Tipo == Ataque.GolpeForte;
            float damage = heavy ? Mathf.Lerp(70f, 135f, g.Carga) : g.Carga >= 2f ? 62f : 40f;
            if (f.Is(0, 4)) damage *= 1.35f;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                if (f.Path == 0)
                {
                    hit.Bleed(p, 7f * f.Power, f.Level >= 2 ? 6 : 1);
                    Show(FxKind.Blood, a.Ponto);
                    if (f.Level >= 2) foreach (Inimigo e in Perto(hit.Centro, 2.6f * f.Area)) if (e != hit) { e.Bleed(p, 5f * f.Power, 6); Show(FxKind.Blood, e.Centro); }
                }
                if (Dupla(Melhoria.DuplaMarca)) { hit.Mark(5f); Show(FxKind.Mark, hit.Centro, p.Olho); }
                Ferir(p, hit, damage * (weak ? 1.5f : 1f), a.Ponto, g.Direcao, weak);
                hit.Push(g.Direcao * (heavy ? 8f : g.Carga >= 2f ? 5f : 2.2f));
                if (heavy) hit.Stun(0.8f);
            }
        }

        /// <summary>Habilidades da tecla F que o host resolve sozinho. As de arremesso chegam como explosão.</summary>
        static void Segunda(Jogador p, Ficha f, Golpe g)
        {
            if (f.Segunda < 0) return;
            if (f.Segunda >= 2) { Dons.Usar(p, f, g); return; }
            float power = f.SegundaForca;
            switch (p.Classe)
            {
                case Classe.Cavaleiro when f.Segunda == 0: Onda(p, g.Fim, 5.8f, 100f * power, 11f, FxKind.Smash, 1.4f); break;
                case Classe.Cavaleiro:
                    Onda(p, g.Fim, 8f, 25f * power, 5f, FxKind.Shout, 2f);
                    foreach (Jogador friend in Jogador.Todos)
                        if (friend.Vivo && Vector3.Distance(friend.transform.position, g.Fim) < 16f) { friend.ServerHeal(30f * power); Show(FxKind.Heal, friend.Peito); }
                    break;
                case Classe.Soldado when f.Segunda == 0:
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 off = i == 0 ? Vector2.zero : Random.insideUnitCircle * 4f;
                        Vector3 at = Mundo.NoChao(g.Fim + new Vector3(off.x, 0f, off.y));
                        Partida.Atual.Depois(0.35f + i * 0.2f, () => Partida.Atual.MissilRpc(at + new Vector3(4f, 26f, -6f), at, 0.55f));
                        Partida.Atual.Depois(0.9f + i * 0.2f, () => { if (p != null) Explodir(p, at + Vector3.up * 0.3f, 3.6f, 62f * power, FxKind.Missile); });
                    }
                    break;
                case Classe.Soldado: Pool(p, g.Fim, 4.5f, 9f * power, 8f, Chao.Cura); break;
                case Classe.Cacadora when f.Segunda == 0: Pool(p, g.Fim, 5f, 48f * power, 4f, Chao.Flechas); break;
                case Classe.Cacadora:
                    Show(FxKind.Smoke, g.Fim, default, 6f);
                    p.Invulneravel = Time.time + 2f;
                    foreach (Inimigo e in Perto(g.Fim, 6.5f)) { e.Stun(2.4f * Mathf.Sqrt(power)); Ferir(p, e, 20f * power, e.Centro, Vector3.up, false, false); }
                    break;
            }
        }

        static void Chumbo(Jogador p, Ficha f, in Golpe g)
        {
            bool first = true;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                float far = Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(9f, 26f, Vector3.Distance(g.Origem, a.Ponto)));
                Ferir(p, hit, a.Chumbos * 11f * f.Power * far * (weak ? 1.5f : 1f), a.Ponto, g.Direcao, weak);
                if (f.Level >= 2) hit.Push(g.Direcao * (4f + f.Level * 2f));
                if (f.Level < 3) continue;
                hit.Burn(p, 8f * f.Power, 3f);
                if (first) Explodir(p, a.Ponto, 2.2f * f.Area, 20f * f.Power, FxKind.Explosion, true);
                first = false;
            }
        }

        static void Lanca(Jogador p, Ficha f, in Golpe g)
        {
            // Arremesso: a carga vai de 0 a 1, e negativa na volta.
            float damage = g.Tipo == Ataque.LancaVoa ? Mathf.Lerp(60f, 130f, Mathf.Abs(g.Carga)) * (g.Carga < 0f ? 0.6f : 1f) : f.Level >= 3 ? 34f : 58f;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                if (Dupla(Melhoria.DuplaMarca)) { hit.Mark(5f); Show(FxKind.Mark, hit.Centro, p.Olho); }
                Ferir(p, hit, damage * f.Power * (weak ? 1.5f : 1f), a.Ponto, g.Direcao, weak);
                hit.Push(g.Direcao * (g.Tipo == Ataque.LancaVoa ? 7f : 3f));
                if (f.Level >= 4) Pula(p, a.Ponto, hit, 3, 8f * f.Area, 20f * f.Power);
            }
        }

        static void Chama(Jogador p, Ficha f, in Golpe g)
        {
            float tick = (f.Level switch { 1 => 13f, 2 => 15f, 3 => 22f, _ => 29f }) * f.Power, burn = (f.Level switch { 1 => 8f, 2 => 10f, 3 => 17f, _ => 22f }) * f.Power;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                hit.Burn(p, burn, 3f);
                Ferir(p, hit, tick, a.Ponto, g.Direcao, false);
            }
            // A carga marca, de tempos em tempos, a hora de deixar fogo no chão.
            if (f.Level >= 2 && g.Carga > 0.5f) Pool(p, g.Fim, (f.Level >= 4 ? 2.8f : 1.9f) * f.Area, 9f * f.Power, 2.5f, Chao.Fogo);
        }

        static void Fuzil(Jogador p, Ficha f, in Golpe g)
        {
            float damage = g.Tipo == Ataque.Trilho ? 78f * f.Power : f.Path == 0 ? (f.Level switch { 1 => 14f, 2 => 14f, 3 => 14.5f, _ => 15.5f }) * Mathf.Lerp(1f, f.Power, 0.6f) : f.Path == 1 ? 17f : 14.5f;
            float grow = 1f;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                Ferir(p, hit, damage * grow * (weak ? 1.6f : 1f), a.Ponto, g.Direcao, weak);
                if (f.Path == 1 && f.Level >= 2) grow += 0.3f * f.Power;
                if (f.Is(0, 2)) hit.Burn(p, 5f * f.Power, 2.5f);
                if (f.Path == 1 && f.Level == 3 && g.Tipo == Ataque.Fuzil) Explodir(p, a.Ponto, 1.8f * f.Area, 9f * f.Power, FxKind.Shockwave);
                if (g.Tipo == Ataque.Trilho) { hit.Push(g.Direcao * 7f); Show(FxKind.Lightning, a.Ponto, a.Ponto + Random.insideUnitSphere * 2f); }
            }
        }

        static void Flecha(Jogador p, Ficha f, in Golpe g)
        {
            float damage = Mathf.Lerp(26f, 92f, g.Carga);
            if (f.Path == 0) damage *= f.Level switch { 1 => 0.6f, 2 => 0.46f, 3 => 0.36f, _ => 0.27f } * f.Power;
            bool giant = f.Path == 2 && g.Carga >= 0.98f;
            if (giant) damage *= (f.Level switch { 1 => 1.5f, 2 => 1.9f, 3 => 2.5f, _ => 3.6f }) * f.Power;
            foreach (Acerto a in g.Acertos)
            {
                Inimigo hit = Inimigo.Achar(a.Alvo);
                if (hit == null) continue;
                bool weak = (a.Marcas & Acerto.Fraco) != 0;
                Ferir(p, hit, damage * (weak ? 1.6f : 1f), a.Ponto, g.Direcao, weak);
                if (giant) hit.Push(g.Direcao * (6f + f.Level * 4f) + Vector3.up * 3f);
                if (f.Path == 1) hit.Poison(p, (f.Level switch { 1 => 11f, 2 => 14f, 3 => 17f, _ => 24f }) * f.Power, 5f);
                if ((a.Marcas & Acerto.Fogo) != 0) { hit.Burn(p, 16f, 4f); Show(FxKind.Fire, a.Ponto); }
            }
            // A mensagem final traz o ponto onde a flecha parou.
            if (g.Fim == Vector3.zero) return;
            if (f.Is(1, 2))
            {
                float radius = (f.Level switch { 2 => 2.6f, 3 => 3f, _ => 5.5f }) * f.Area;
                Show(FxKind.PoisonBoom, g.Fim, default, radius);
                Pool(p, g.Fim, radius, (f.Level >= 4 ? 22f : 12f) * f.Power, f.Level >= 4 ? 5f : 3.5f, Chao.Veneno);
            }
            if (giant && f.Level >= 2) Onda(p, g.Fim, (f.Level switch { 2 => 2.6f, 3 => 3.8f, _ => 6.5f }) * f.Area, damage * 0.35f, 6f, FxKind.Shockwave);
        }

        /// <summary>O que acontece quando alguém mata: cura, contagem e efeitos de quem morreu.</summary>
        public static void Abateu(Jogador by, Inimigo dead, bool weak = false)
        {
            if (by == null) return;
            Ficha f = by.Ficha;
            by.Abates.Value++;
            by.ServerAbate(dead, weak);
            if (f.Estouro > 0f && Random.value < f.Estouro)
            {
                Vector3 boom = dead.Centro;
                Partida.Atual.Depois(0.07f, () => { if (by != null) Explodir(by, boom, 3.4f, 45f); });
            }
            if (dead.Queimando && f.ArmaNova && f.Level >= 3 && by.Classe == Classe.Soldado)
            {
                Vector3 boom = dead.Centro;
                Partida.Atual.Depois(0.06f, () => { if (by != null) Explodir(by, boom, 3.4f * f.Area, 42f * f.Power, FxKind.Explosion, true); });
            }
            by.ServerHeal(f.KillHeal);
            if (dead.Sangrando && f.Path == 0 && by.Classe == Classe.Cavaleiro)
            {
                if (f.Level >= 3) { by.ServerHeal(12f); Show(FxKind.Heal, by.Peito); }
                if (f.Level >= 4)
                {
                    Vector3 at = dead.Centro;
                    Partida.Atual.Depois(0.05f, () => { Explodir(by, at, 4.6f * f.Area, 80f * f.Power, FxKind.BloodBoom); foreach (Inimigo e in Perto(at, 4.6f * f.Area)) e.Bleed(by, 7f * f.Power, 6); });
                }
            }
            if (dead.Envenenado && f.Is(1, 4) && by.Classe == Classe.Cacadora)
            {
                Vector3 at = dead.Centro;
                Partida.Atual.Depois(0.08f, () => { Explodir(by, at, 4f * f.Area, 55f * f.Power, FxKind.PoisonBoom); Pool(by, at, 4f * f.Area, 18f * f.Power, 4f, Chao.Veneno); });
            }
        }
    }
}
