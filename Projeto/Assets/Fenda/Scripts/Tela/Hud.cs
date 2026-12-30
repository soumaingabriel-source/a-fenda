using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>O que aparece por cima do jogo: vida, munição, habilidade, amigos, chefe, avisos, falas e números de dano.</summary>
    public static class Hud
    {
        static float s_hit = -1f, s_kill = -1f, s_lagHp = 1f, s_bossLag = 1f;
        static bool s_strongHit;
        static Texture2D s_wheel;
        static int s_lastTick = -1, s_spin = -1;

        public static void Acertou(bool strong)
        {
            s_hit = Time.time;
            s_strongHit = strong;
            Sfx.Flat(strong ? ProceduralAudio.CritHit() : ProceduralAudio.Hit(), strong ? 0.4f : 0.28f, Random.Range(0.94f, 1.06f));
        }

        public static void Morreu(Inimigo e)
        {
            if (Jogador.Local == null || Time.time - s_hit > 0.35f) return;
            s_kill = Time.time;
            Sfx.Flat(ProceduralAudio.Kill(), 0.45f);
        }

        static int s_gain;
        static float s_gainAt = -9f, s_newGun = -99f;
        static bool s_hadGun;

        /// <summary>Pontos que acabaram de entrar. Os que chegam juntos viram um número só.</summary>
        public static void Ganhou(int points)
        {
            s_gain = Time.time - s_gainAt < 0.8f ? s_gain + points : points;
            s_gainAt = Time.time;
        }

        static int s_shards, s_hype = -1;
        static float s_shardsAt = -9f, s_hypeAt = -9f, s_noteAt = -9f, s_tipAt = -99f;
        static string s_note, s_noteSub;
        static Color s_noteColor;
        static int s_tip = -1;

        /// <summary>Cacos que acabaram de entrar.</summary>
        public static void Achou(int count)
        {
            s_shards = Time.time - s_shardsAt < 1.2f ? s_shards + count : count;
            s_shardsAt = Time.time;
        }

        public static void Avisar(string title, string text, Color color) { s_note = title; s_noteSub = text; s_noteColor = color; s_noteAt = Time.time; }

        static readonly int[] Marcas = { 5, 10, 15, 20, 30, 45 };
        static readonly string[] Gritos = { "BOA!", "QUE ISSO!", "MASSACRE!", "SEM FREIO!", "MONSTRO!", "LENDA DA FENDA!" };

        /// <summary>O locutor grita nas marcas do combo.</summary>
        public static void Locutor(int combo)
        {
            int i = System.Array.IndexOf(Marcas, combo);
            if (i < 0) return;
            s_hype = i; s_hypeAt = Time.time;
            Sfx.Flat(ProceduralAudio.Hype(i), 0.4f);
        }

        static void Hype()
        {
            float t = Time.time - s_hypeAt;
            if (s_hype < 0 || t > 1.5f) return;
            float pop = 1f + Mathf.Pow(Mathf.Clamp01(1f - t * 6f), 2f) * 1.2f, a = Mathf.Clamp01((1.5f - t) * 3f);
            Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.2f, 0.25f), s_hype / 5f); c.a = a;
            Matrix4x4 old = GUI.matrix;
            var at = new Vector2(Ui.W * 0.76f, Ui.H * 0.4f);
            GUIUtility.RotateAroundPivot(-7f, at * Ui.S);
            Ui.Text(new Rect(at.x - 420f, at.y - 70f, 840f, 140f), Gritos[s_hype], (58f + s_hype * 6f) * pop, c, TextAnchor.MiddleCenter, true, true);
            GUI.matrix = old;
        }

        static void Note()
        {
            float t = Time.time - s_noteAt;
            if (t > 2.8f || s_note == null) return;
            float a = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((2.8f - t) * 3f), y = Ui.H * 0.34f;
            Color c = s_noteColor; c.a = a;
            Ui.Text(new Rect(0f, y, Ui.W, 44f), s_note, 34f, c, TextAnchor.MiddleCenter, true, true);
            Ui.Text(new Rect(0f, y + 42f, Ui.W, 28f), s_noteSub, 20f, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, false, true);
        }

        /// <summary>Evento da sala e desafio valendo.</summary>
        static void Room(Partida match)
        {
            if (match.Fase.Value != Fase.Luta) return;
            float y = Inimigo.Todos.Exists(e => e.Grande) ? 96f : 30f, cx = Ui.W * 0.5f;
            void Tag(string text, Color c)
            {
                float w = text.Length * (text == text.ToUpperInvariant() ? 13.5f : 10.4f) + 44f;
                Ui.Fill(new Rect(cx - w * 0.5f, y, w, 34f), new Color(0.03f, 0.03f, 0.05f, 0.72f), 8f);
                Ui.Fill(new Rect(cx - w * 0.5f, y, 5f, 34f), c, 2f);
                Ui.Text(new Rect(cx - w * 0.5f, y, w, 34f), text, 19f, c, TextAnchor.MiddleCenter, true);
                y += 40f;
            }
            if (match.Maldita.Value) Tag("SALA MALDITA", new Color(1f, 0.25f, 0.35f));
            Evento now = match.Evento.Value;
            if (now != Evento.Nenhum) Tag(Eventos.Nome[(int)now], Eventos.Cor[(int)now]);
            int n = match.DesafioConta.Value;
            if (match.Desafio.Value == Desafio.Nenhum) return;
            string dare = match.DesafioFim.Value switch
            {
                1 => "Desafio cumprido!", 2 => "Desafio perdido",
                _ => match.Desafio.Value switch
                {
                    Desafio.Rapido => $"Desafio: limpe a sala em {n} s", Desafio.SemDano => n == 1 ? "Desafio: nem mais uma pancada" : $"Desafio: levem menos de {n} pancadas",
                    Desafio.Combo => $"Desafio: {n} abates seguidos", _ => n == 1 ? "Desafio: mais 1 abate no ponto fraco" : $"Desafio: {n} abates no ponto fraco"
                }
            };
            Tag(dare, match.DesafioFim.Value == 1 ? Ui.Good : match.DesafioFim.Value == 2 ? Ui.Dim : new Color(1f, 0.8f, 0.35f));
        }

        /// <summary>Cacos na mão e relíquias que você carrega.</summary>
        static void Bag(Jogador me)
        {
            float x = Ui.W - 296f, y = Ui.H - 148f, since = Time.time - s_shardsAt;
            Color violet = new Color(0.8f, 0.55f, 1f);
            Ui.Fill(new Rect(x, y, 260f, 38f), new Color(0.03f, 0.03f, 0.05f, 0.62f), 8f);
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(x + 24f, y + 19f) * Ui.S);
            Ui.Fill(new Rect(x + 17f, y + 12f, 14f, 14f), violet, 2f);
            GUI.matrix = old;
            Ui.Text(new Rect(x + 46f, y, 90f, 38f), "cacos", 17f, Ui.Dim);
            Ui.Text(new Rect(x + 100f, y, 144f, 38f), me.Cacos.Value.ToString(), 26f * (1f + Mathf.Max(0f, 0.15f - since)), violet, TextAnchor.MiddleRight, true);
            if (since < 1.4f) Ui.Text(new Rect(x - 110f, y, 100f, 38f), "+" + s_shards, 24f, new Color(violet.r, violet.g, violet.b, Mathf.Clamp01((1.4f - since) * 2f)), TextAnchor.MiddleRight, true, true);
            float top = Ui.H - 176f;
            Ficha f = me.Ficha;
            for (Melhoria m = Melhoria.Brasa; m < Melhoria.Total; m++)
            {
                if (!f.Tem(m)) continue;
                string name = Dados.NomeDaReliquia(m);
                float w = name.Length * 8.4f + 26f;
                Ui.Fill(new Rect(36f, top, w, 25f), new Color(0.03f, 0.03f, 0.05f, 0.55f), 5f);
                Ui.Fill(new Rect(36f, top, 4f, 25f), Dados.CorDaReliquia, 2f);
                Ui.Text(new Rect(50f, top, w, 25f), name, 15f, Color.white);
                top -= 29f;
            }
        }

        // ---------- dicas de primeira vez ----------

        static string Dica(int i)
        {
            string slide = Entrada.Nome(Acao.Deslizar), use = Entrada.Nome(Acao.Usar);
            return i switch
            {
                0 => $"{slide} desliza: os tiros altos passam por cima de você.",
                1 => $"No ar, {slide} despenca em cima deles. De mais alto, dói mais.",
                2 => "Esse aí explode. Estoure de longe, de preferência perto dos outros.",
                3 => "Tem alguém protegendo os inimigos. Siga o fio de luz e derrube quem está na ponta.",
                4 => "Inimigo com anel brilhante é um elite: mais difícil, mais cacos.",
                5 => $"O altar oferece um pacto. Segure {use} perto dele se tiver coragem.",
                _ => "Cumpra o desafio lá em cima para ganhar cacos."
            };
        }

        static bool Vale(int i, Jogador me, Partida match) => i switch
        {
            0 => match.Fase.Value == Fase.Luta,
            1 => match.Fase.Value == Fase.Luta && match.Sala.Value >= 1,
            2 => Inimigo.Todos.Exists(e => e.Vivo && e.Bomba),
            3 => Inimigo.Todos.Exists(e => e.Vivo && e.Suporte),
            4 => Inimigo.Todos.Exists(e => e.Vivo && e.Elite != Elite.Nenhum),
            5 => match.Altar.Value != Vector3.zero && match.Fase.Value == Fase.Caminho,
            _ => match.Fase.Value == Fase.Luta && match.Desafio.Value != Desafio.Nenhum
        };

        static void Tips(Jogador me, Partida match)
        {
            float t = Time.time - s_tipAt;
            if (t > 7.5f && match.Correndo && me.Vivo)
                foreach (int i in new[] { 2, 3, 5, 4, 6, 0, 1 })
                {
                    if ((Config.Current.hints & 1 << i) != 0 || !Vale(i, me, match)) continue;
                    s_tip = i; s_tipAt = Time.time; t = 0f;
                    Config.Current.hints |= 1 << i;
                    Config.Current.Save();
                    break;
                }
            if (s_tip < 0 || t > 6.5f) return;
            float a = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((6.5f - t) * 2f), y = Ui.H * 0.695f;
            string text = Dica(s_tip);
            float w = text.Length * 10.6f + 60f, x = (Ui.W - w) * 0.5f;
            Ui.Fill(new Rect(x - 3f, y - 3f, w + 6f, 50f), new Color(0f, 0f, 0f, a), 8f);
            Ui.Fill(new Rect(x, y, w, 44f), new Color(1f, 0.92f, 0.55f, a), 6f);
            Ui.Text(new Rect(x, y, w, 44f), text, 21f, new Color(0.05f, 0.04f, 0.08f, a), TextAnchor.MiddleCenter, true);
        }

        static Camera Cam => Jogador.Local != null ? Jogador.Local.Cam : null;

        static bool Screen2(Vector3 world, out Vector2 at)
        {
            at = default;
            if (Cam == null) return false;
            Vector3 p = Cam.WorldToScreenPoint(world);
            if (p.z < 0.2f) return false;
            at = new Vector2(p.x, Screen.height - p.y) / Ui.S;
            return true;
        }

        public static void Draw()
        {
            Jogador me = Jogador.Local;
            Partida match = Partida.Atual;
            if (me == null || match == null || Event.current.type != EventType.Repaint) return;
            Numbers();
            Enemies(match);
            Friends(me);
            Bubbles(me);
            Fase phase = match.Fase.Value;
            if (phase == Fase.Fim) return;
            if (me.Classe != Classe.Nenhuma) { if (me.Vivo) Crosshair(me); Bottom(me); }
            Top(match);
            if (match.Correndo) Score(me, match);
            if (match.Correndo && me.Classe != Classe.Nenhuma) { Room(match); Bag(me); Hype(); Note(); Tips(me, match); }
            Banner(match);
            Prompts(me, match);
            if (phase == Fase.Roleta) Wheel(match);
        }

        static void Crosshair(Jogador me)
        {
            float x = Ui.W * 0.5f, y = Ui.H * 0.5f;
            Color c = new Color(1f, 1f, 1f, 0.9f), back = new Color(0f, 0f, 0f, 0.45f);
            float gap = me.Classe == Classe.Cavaleiro ? 0f : 7f + me.Velocidade.magnitude * 0.5f;
            if (me.Has(Pose.Mirando)) gap = 3f;
            Ui.Fill(new Rect(x - 2.5f, y - 2.5f, 5f, 5f), back, 3f);
            Ui.Fill(new Rect(x - 1.5f, y - 1.5f, 3f, 3f), c, 2f);
            if (gap > 0f)
                foreach (int s in new[] { -1, 1 })
                {
                    Ui.Fill(new Rect(x + s * (gap + 4f) - 5f, y - 1.5f, 10f, 3f), back); Ui.Fill(new Rect(x + s * (gap + 4f) - 4f, y - 1f, 8f, 2f), c);
                    Ui.Fill(new Rect(x - 1.5f, y + s * (gap + 4f) - 5f, 3f, 10f), back); Ui.Fill(new Rect(x - 1f, y + s * (gap + 4f) - 4f, 2f, 8f), c);
                }
            if (me.Arma != null && me.Arma.Carga > 0.02f)
            {
                float v = Mathf.Clamp01(me.Arma.Carga);
                Ui.Bar(new Rect(x - 45f, y + 34f, 90f, 7f), v, v >= 0.99f ? Color.white : me.Cor);
            }
            if (me.Arma != null && me.Arma.Recarregando > 0f) Ui.Bar(new Rect(x - 45f, y + 34f, 90f, 6f), me.Arma.Recarregando, new Color(0.9f, 0.9f, 0.9f));
            float hit = Time.time - s_hit, kill = Time.time - s_kill;
            if (hit < 0.16f || kill < 0.3f)
            {
                Color mark = kill < 0.3f ? new Color(1f, 0.25f, 0.15f) : s_strongHit ? new Color(1f, 0.8f, 0.2f) : Color.white;
                float far = 12f + (kill < 0.3f ? 8f : 4f) * (1f - hit * 5f);
                Matrix4x4 old = GUI.matrix;
                for (int i = 0; i < 4; i++)
                {
                    GUIUtility.RotateAroundPivot(45f + i * 90f, new Vector2(x, y) * Ui.S);
                    Ui.Fill(new Rect(x + far, y - 1.5f, 13f, 3f), mark, 1f);
                    GUI.matrix = old;
                }
            }
        }

        /// <summary>Placar ao vivo: os seus pontos, o combo e a posição de cada amigo.</summary>
        static void Score(Jogador me, Partida match)
        {
            if (me.Classe == Classe.Nenhuma) return;
            float x = Ui.W - 330f, y = 160f;
            int combo = me.Combo.Value;
            float left = 1f - (Time.time - me.ComboDesde) / Pontuacao.ComboSegundos;
            bool hot = combo > 1 && left > 0f;
            var rows = Jogador.Todos.FindAll(p => p.Classe != Classe.Nenhuma);
            rows.Sort((a, b) => a.Pontos.Value != b.Pontos.Value ? b.Pontos.Value.CompareTo(a.Pontos.Value) : a.OwnerClientId.CompareTo(b.OwnerClientId));
            float list = rows.Count > 1 ? rows.Count * 27f + 8f : 0f;
            Ui.Fill(new Rect(x, y, 294f, 58f + list), new Color(0.03f, 0.03f, 0.05f, 0.55f), 6f);
            float pop = 1f + Mathf.Max(0f, 0.15f - (Time.time - s_gainAt)) * 1.4f;
            Ui.Text(new Rect(x + 14f, y + 4f, 100f, 50f), "Pontos", 18f, Ui.Dim);
            Ui.Text(new Rect(x + 60f, y + 4f, 220f, 50f), Pontuacao.Escreve(me.Pontos.Value), 36f * pop, Ui.Accent, TextAnchor.MiddleRight, true);
            for (int i = 0; i < rows.Count && rows.Count > 1; i++)
            {
                float at = y + 58f + i * 27f;
                bool mine = rows[i] == me;
                Ui.Text(new Rect(x + 14f, at, 180f, 26f), $"{i + 1}º {rows[i].Nome}", 17f, mine ? Color.white : rows[i].Cor, TextAnchor.MiddleLeft, mine);
                Ui.Text(new Rect(x + 150f, at, 130f, 26f), Pontuacao.Escreve(rows[i].Pontos.Value), 17f, mine ? Color.white : Ui.Dim, TextAnchor.MiddleRight, mine);
            }
            if (hot)
            {
                float below = y + 66f + list;
                Color c = Color.Lerp(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.25f, 0.2f), (Pontuacao.Vezes(combo) - 1f) * 0.5f);
                Ui.Text(new Rect(x - 40f, below, 334f, 38f), $"{combo} seguidos   x{Pontuacao.Vezes(combo):0.0}", 26f, c, TextAnchor.MiddleRight, true, true);
                Ui.Bar(new Rect(x + 114f, below + 40f, 180f, 6f), left, c);
            }
            float since = Time.time - s_gainAt;
            if (since < 1.1f && s_gain > 0)
            {
                float a = Mathf.Clamp01((1.1f - since) * 2.5f);
                Ui.Text(new Rect(Ui.W * 0.5f + 46f, Ui.H * 0.5f - 62f - since * 16f, 260f, 34f), "+" + Pontuacao.Escreve(s_gain), 25f, new Color(1f, 0.85f, 0.4f, a), TextAnchor.MiddleLeft, true, true);
            }
        }

        static float s_xp, s_xpFlash = -9f;
        static int s_xpLevel;

        /// <summary>A barra de XP do grupo, de ponta a ponta no pé da tela. Cheia, vem carta.</summary>
        static void Nivel(Partida match, float w)
        {
            if (match == null || !match.Correndo) return;
            float now = match.Xp.Value;
            int level = match.NivelXp.Value;
            if (level != s_xpLevel) { if (level > s_xpLevel) s_xpFlash = Time.time; s_xpLevel = level; s_xp = 0f; }
            s_xp = Mathf.MoveTowards(s_xp, now, Time.deltaTime * 0.7f);
            float flash = Mathf.Clamp01(1.4f - (Time.time - s_xpFlash)), y = Ui.H - 12f;
            Color c = Color.Lerp(new Color(0.65f, 0.4f, 1f), Color.white, now >= 1f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 9f) : flash);
            Ui.Fill(new Rect(0f, y, w, 12f), new Color(0.02f, 0.015f, 0.04f, 0.75f));
            Ui.Fill(new Rect(0f, y + 2f, w * s_xp, 8f), c);
            Ui.Text(new Rect(36f, y - 21f, 400f, 20f), $"XP do grupo  ·  nível {level}", 15f, Ui.Dim, TextAnchor.MiddleLeft, false, true);
        }

        static void Bottom(Jogador me)
        {
            float w = Ui.W, y = Ui.H - 104f;
            Ficha f = me.Ficha;
            float hp = me.Hp.Value / Mathf.Max(1f, f.MaxHp);
            s_lagHp = hp > s_lagHp ? hp : Mathf.MoveTowards(s_lagHp, hp, Time.deltaTime * 0.45f);
            // Vida.
            Ui.Fill(new Rect(36f, y, 400f, 74f), new Color(0.03f, 0.03f, 0.05f, 0.62f), 8f);
            Ui.Fill(new Rect(36f, y, 6f, 74f), me.Cor, 3f);
            Ui.Text(new Rect(58f, y + 6f, 240f, 26f), Dados.Nome[(int)me.Classe], 20f, me.Cor, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(250f, y + 6f, 168f, 26f), $"{Mathf.CeilToInt(me.Hp.Value)} / {Mathf.RoundToInt(f.MaxHp)}", 20f, Color.white, TextAnchor.MiddleRight, true);
            var bar = new Rect(58f, y + 38f, 360f, 20f);
            Ui.Fill(bar, new Color(0f, 0f, 0f, 0.6f), 4f);
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(s_lagHp), bar.height), new Color(1f, 1f, 1f, 0.5f), 4f);
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(hp), bar.height), hp < 0.3f ? new Color(1f, 0.25f + Mathf.Sin(Time.time * 9f) * 0.12f, 0.2f) : new Color(0.35f, 0.85f, 0.42f), 4f);
            // Caminho.
            if (f.Path >= 0)
            {
                Ui.Text(new Rect(58f, y - 34f, 260f, 26f), Dados.Caminho[(int)me.Classe, f.Path], 19f, Color.white, TextAnchor.MiddleLeft, true, true);
                for (int i = 0; i < 4; i++) Ui.Fill(new Rect(260f + i * 26f, y - 26f, 20f, 9f), i < f.Level ? (f.Level == 4 ? Color.Lerp(me.Cor, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f + i)) : me.Cor) : new Color(0f, 0f, 0f, 0.55f), 3f);
            }
            Nivel(Partida.Atual, w);
            // Habilidade e esquiva.
            Arma gun = me.Arma;
            if (gun == null) return;
            float cx = w * 0.5f, left = gun.HabilidadeEm;
            var box = new Rect(cx - 40f, y - 22f, 80f, 80f);
            Ui.Fill(box, new Color(0.03f, 0.03f, 0.05f, 0.7f), 10f);
            float ready = 1f - Mathf.Clamp01(left / Mathf.Max(0.1f, gun.HabilidadeTotal));
            Ui.Fill(new Rect(box.x, box.yMax - box.height * ready, box.width, box.height * ready), new Color(me.Cor.r, me.Cor.g, me.Cor.b, left <= 0f ? 0.85f : 0.3f), 10f);
            Ui.Text(box, left > 0f ? Mathf.CeilToInt(left).ToString() : Entrada.Nome(Acao.Habilidade), 36f, Color.white, TextAnchor.MiddleCenter, true, true);
            Ui.Text(new Rect(cx - 160f, box.yMax + 1f, 320f, 24f), Dados.Habilidade[(int)me.Classe], 17f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
            if (f.Segunda >= 0)
            {
                float wait = gun.SegundaEm, sx = cx - 150f, full = 1f - Mathf.Clamp01(wait / Mathf.Max(0.1f, gun.SegundaTotal));
                var second = new Rect(sx - 34f, y - 10f, 68f, 68f);
                Ui.Fill(second, new Color(0.03f, 0.03f, 0.05f, 0.7f), 9f);
                Ui.Fill(new Rect(second.x, second.yMax - second.height * full, second.width, second.height * full), new Color(0.25f, 0.75f, 0.85f, wait <= 0f ? 0.85f : 0.3f), 9f);
                Ui.Text(second, wait > 0f ? Mathf.CeilToInt(wait).ToString() : Entrada.Nome(Acao.Segunda), 31f, Color.white, TextAnchor.MiddleCenter, true, true);
                Ui.Text(new Rect(sx - 80f, second.yMax + 1f, 160f, 24f), Dados.Segunda[(int)me.Classe, f.Segunda], 16f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
            }
            for (int i = 0; i < f.Dashes; i++) Ui.Bar(new Rect(cx + 56f, box.yMax - 14f - i * 14f, 66f, 9f), Mathf.Clamp01(me.Move.DashCharge - i), new Color(0.6f, 0.9f, 1f));
            Ui.Text(new Rect(cx + 56f, box.y + 4f, 90f, 22f), Entrada.Nome(Acao.Esquivar), 16f, Ui.Dim, TextAnchor.MiddleLeft, false, true);
            // Munição.
            string ammo = gun.Municao;
            Ui.Fill(new Rect(w - 296f, y, 260f, 74f), new Color(0.03f, 0.03f, 0.05f, 0.62f), 8f);
            if (ammo.Length > 0) Ui.Text(new Rect(w - 280f, y + 4f, 228f, 46f), gun.Recarregando > 0f ? "recarregando" : ammo, gun.Recarregando > 0f ? 26f : 40f, Color.white, TextAnchor.MiddleRight, true);
            else
            {
                Ui.Text(new Rect(w - 280f, y + 6f, 228f, 26f), "Carga", 18f, Ui.Dim, TextAnchor.MiddleRight);
                Ui.Bar(new Rect(w - 280f, y + 34f, 228f, 14f), Mathf.Clamp01(gun.Carga), me.Cor);
            }
            Ui.Text(new Rect(w - 280f, y + 48f, 228f, 22f), Dados.ArmaDe(me.Classe, f.Path), 16f, Ui.Dim, TextAnchor.MiddleRight);
        }

        static void Friends(Jogador me)
        {
            float y = 30f;
            foreach (Jogador p in Jogador.Todos)
            {
                if (p == me) continue;
                Ui.Fill(new Rect(30f, y, 290f, 54f), new Color(0.03f, 0.03f, 0.05f, 0.55f), 6f);
                Ui.Fill(new Rect(30f, y, 5f, 54f), p.Cor, 2f);
                Ui.Text(new Rect(46f, y + 3f, 180f, 26f), p.Nome, 19f, Color.white, TextAnchor.MiddleLeft, true);
                Estado s = p.EstadoNet.Value;
                string tag = s == Estado.Caido ? $"CAIU {Mathf.CeilToInt(p.Sangrando.Value)}s" : s == Estado.Morto ? "MORTO" : p.Classe == Classe.Nenhuma ? "" : Dados.Nome[(int)p.Classe];
                Ui.Text(new Rect(150f, y + 3f, 160f, 26f), tag, 16f, s == Estado.Vivo ? p.Cor : Ui.Bad, TextAnchor.MiddleRight, s != Estado.Vivo);
                Ui.Bar(new Rect(46f, y + 33f, 262f, 11f), s == Estado.Vivo ? p.Hp.Value / Mathf.Max(1f, p.Ficha.MaxHp) : 0f, new Color(0.35f, 0.85f, 0.42f));
                y += 62f;
                if (s == Estado.Morto || !Screen2(p.transform.position + Vector3.up * (s == Estado.Caido ? 1f : 2.15f), out Vector2 at)) continue;
                Ui.Text(new Rect(at.x - 120f, at.y - 26f, 240f, 24f), p.Nome, 18f, p.Cor, TextAnchor.MiddleCenter, true, true);
                if (s == Estado.Caido)
                {
                    Ui.Text(new Rect(at.x - 120f, at.y - 52f, 240f, 26f), $"CAIU! Segure {Entrada.Nome(Acao.Usar)} perto", 20f, Ui.Bad, TextAnchor.MiddleCenter, true, true);
                    if (p.Levantando.Value > 0f) Ui.Bar(new Rect(at.x - 60f, at.y, 120f, 9f), p.Levantando.Value, Ui.Good);
                }
            }
        }

        static void Enemies(Partida match)
        {
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (e.Grande) { Boss(e); continue; }
                bool elite = e.Elite != Elite.Nenhum && Cam != null && Vector3.Distance(Cam.transform.position, e.transform.position) < 26f;
                if (!e.Vivo || !elite && Time.time - e.UltimoGolpe > 3f || !Screen2(e.Topo, out Vector2 at)) continue;
                float hp = e.Hp.Value / Mathf.Max(1f, e.MaxHp);
                if (elite)
                {
                    if (Physics.Linecast(Cam.transform.position, e.Topo, Camadas.Solido)) continue;
                    Color c = Elites.Cor[(int)e.Elite];
                    Ui.Text(new Rect(at.x - 160f, at.y - 30f, 320f, 24f), e.NomeInteiro, 17f, c, TextAnchor.MiddleCenter, true, true);
                    Ui.Bar(new Rect(at.x - 46f, at.y - 4f, 92f, 9f), hp, c);
                    continue;
                }
                Ui.Bar(new Rect(at.x - 32f, at.y - 4f, 64f, 7f), hp, new Color(1f, 0.3f, 0.2f));
            }
        }

        static void Boss(Inimigo e)
        {
            float w = Mathf.Min(900f, Ui.W * 0.5f), x = (Ui.W - w) * 0.5f, hp = e.Hp.Value / Mathf.Max(1f, e.MaxHp);
            s_bossLag = hp > s_bossLag ? hp : Mathf.MoveTowards(s_bossLag, hp, Time.deltaTime * 0.12f);
            Ui.Text(new Rect(x, 26f, w, 34f), e.Dados.Nome.ToUpper(), 27f, Color.white, TextAnchor.MiddleCenter, true, true);
            var bar = new Rect(x, 64f, w, 20f);
            Ui.Fill(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), new Color(0f, 0f, 0f, 0.7f), 5f);
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(s_bossLag), bar.height), new Color(1f, 0.9f, 0.7f, 0.7f), 3f);
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(hp), bar.height), e.Tem(Mal.Furia) ? new Color(1f, 0.15f, 0.3f) : e.Kind == Bicho.Rei ? new Color(0.7f, 0.3f, 1f) : e.Kind == Bicho.Escorpiao ? new Color(0.65f, 0.95f, 0.15f) : new Color(1f, 0.55f, 0.15f), 3f);
            Ui.Fill(new Rect(bar.center.x - 1f, bar.y, 2f, bar.height), new Color(0f, 0f, 0f, 0.6f));
        }

        static void Top(Partida match)
        {
            Fase phase = match.Fase.Value;
            float x = Ui.W - 330f;
            if (match.Correndo)
            {
                Ui.Fill(new Rect(x, 30f, 294f, 74f), new Color(0.03f, 0.03f, 0.05f, 0.55f), 6f);
                string room = match.Sala.Value < 0 ? "entrada" : match.Beco.Value >= 0 ? "emboscada" : match.Sala.Value >= Mundo.SalasPorMundo ? "chefe" : $"sala {match.Sala.Value + 1} de {Mundo.SalasPorMundo}";
                Ui.Text(new Rect(x + 14f, 32f, 266f, 36f), (match.Fundo.Value > 0 ? $"Fundo {match.Fundo.Value}  ·  " : "") + $"Mundo {Mathf.Max(1, Mundo.Qual)}  ·  {room}", match.Fundo.Value > 0 ? 16f : 19f, match.Perigo.Value > 0 ? Perigos.Cor[match.Perigo.Value] : Ui.Dim, TextAnchor.MiddleRight);
                // A raiva da Fenda: só sobe.
                float angry = match.Raiva.Value; const float top = 110f;
                int level = Ameaca.Nivel(angry);
                Color heat = Ameaca.Cor[level];
                float beat = level >= 4 ? 0.75f + 0.25f * Mathf.Sin(Time.time * (3f + level)) : 1f;
                Ui.Fill(new Rect(x, top, 294f, 44f), new Color(0.03f, 0.03f, 0.05f, 0.55f), 6f);
                Ui.Text(new Rect(x + 14f, top + 1f, 266f, 26f), Ameaca.Nome[level].ToUpper(), 17f, new Color(heat.r, heat.g, heat.b, beat), TextAnchor.MiddleRight, true, true);
                Ui.Text(new Rect(x + 14f, top + 1f, 120f, 26f), "Ameaça", 15f, Ui.Dim, TextAnchor.MiddleLeft);
                Ui.Bar(new Rect(x + 14f, top + 29f, 266f, 8f), Ameaca.Falta(angry), heat);
                if (phase == Fase.Luta) Ui.Text(new Rect(x - 86f, 64f, 366f, 36f), $"Inimigos: {match.Restantes.Value}" + (match.Ondas.Value > 0 ? $"   onda {match.Onda.Value}/{match.Ondas.Value}" : ""), 21f, Color.white, TextAnchor.MiddleRight, true);
            }
        }

        static void Banner(Partida match)
        {
            float t = Time.time - match.AvisoDesde;
            if (t > 3.6f || string.IsNullOrEmpty(match.Aviso)) return;
            float a = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((3.6f - t) * 2f), y = Ui.H * 0.2f;
            Ui.Fill(new Rect(0f, y, Ui.W, 112f), new Color(0f, 0f, 0f, 0.42f * a));
            Ui.Text(new Rect(0f, y + 8f, Ui.W, 64f), match.Aviso, 54f, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, true, true);
            Ui.Text(new Rect(0f, y + 70f, Ui.W, 32f), match.SubAviso, 23f, new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, a), TextAnchor.MiddleCenter, false, true);
        }

        static void Prompts(Jogador me, Partida match)
        {
            float cx = Ui.W * 0.5f, y = Ui.H * 0.62f;
            void Line(string text, Color c, float size = 26f) { Ui.Text(new Rect(cx - 600f, y, 1200f, 36f), text, size, c, TextAnchor.MiddleCenter, true, true); y += 38f; }
            Estado s = me.EstadoNet.Value;
            if (s == Estado.Caido)
            {
                bool solo = Jogador.Todos.Count == 1;
                Line("VOCÊ CAIU", Ui.Bad, 44f);
                y += 10f;
                if (solo) Line(me.Chances.Value > 0 ? $"Segure {Entrada.Nome(Acao.Usar)} para se levantar (só dá uma vez)" : "Sem mais chances", Color.white);
                else Line($"Um amigo pode te levantar  ·  {Mathf.CeilToInt(me.Sangrando.Value)} s", Color.white);
                if (me.Levantando.Value > 0f) Ui.Bar(new Rect(cx - 150f, y, 300f, 14f), me.Levantando.Value, Ui.Good);
                return;
            }
            if (s == Estado.Morto) { Line("Você morreu. Volta na próxima sala com metade da vida.", Ui.Bad); return; }
            Jogador fallen = Jogador.Todos.Find(p => p != me && p.EstadoNet.Value == Estado.Caido && Vector3.Distance(p.transform.position, me.transform.position) < 2.8f);
            if (fallen != null) { Line($"Segure {Entrada.Nome(Acao.Usar)} para levantar {fallen.Nome}", Ui.Good); Ui.Bar(new Rect(cx - 150f, y, 300f, 14f), fallen.Levantando.Value, Ui.Good); return; }
            if (match.Altar.Value != Vector3.zero && match.Fase.Value == Fase.Caminho && Vector3.Distance(match.Altar.Value, me.transform.position) < 3.2f)
            {
                Line($"Segure {Entrada.Nome(Acao.Usar)}: a próxima sala fica pior e paga uma relíquia", new Color(1f, 0.35f, 0.45f), 24f);
                Ui.Bar(new Rect(cx - 150f, y, 300f, 14f), match.AltarCarga.Value, new Color(1f, 0.2f, 0.3f));
                return;
            }
            if (match.Fase.Value == Fase.Caminho && match.Sala.Value >= 0 && match.Sala.Value < Mundo.Salas.Count)
            {
                Sala room = Mundo.Salas[match.Sala.Value];
                Vector3 here = me.transform.position;
                bool inside = room.Dentro(here, 2.4f) || room.Outra != null && room.Outra.Dentro(here, 2.4f);
                if (inside && Jogador.Todos.Count > 1) Line("Esperando o resto do grupo entrar...", Ui.Dim, 22f);
                else if (!inside && room.Outra != null && here.z > room.Z0 - 21f) { Caminho(room, here); Caminho(room.Outra, here); }
                else if (!inside && Screen2(room.Outra != null ? new Vector3(0f, 2.4f, room.Z0 - 18f) : room.Porta + Vector3.up * 2.4f, out Vector2 at)) Ui.Text(new Rect(at.x - 100f, at.y - 20f, 200f, 40f), "▼", 40f, new Color(0.4f, 1f, 0.55f, 0.85f), TextAnchor.MiddleCenter, true, true);
                int dead = match.BecoLivre;
                if (dead >= 0)
                {
                    Sala trap = Mundo.Becos[dead];
                    Color gold = Rotas.CorDoPremio[(int)trap.Premio];
                    if (trap.Dentro(here, 0f)) Line("A porta fecha quando todo mundo entrar. Tem dono aqui.", gold, 22f);
                    else if (Vector3.Distance(here, trap.Porta) < 26f && Screen2(trap.Porta + Vector3.up * 3f, out Vector2 door))
                    {
                        Ui.Text(new Rect(door.x - 300f, door.y - 34f, 600f, 30f), trap.Nome.ToUpper(), 22f, gold, TextAnchor.MiddleCenter, true, true);
                        Ui.Text(new Rect(door.x - 300f, door.y - 6f, 600f, 26f), $"Emboscada. Paga {Rotas.Paga[(int)trap.Premio]}.", 18f, Color.white, TextAnchor.MiddleCenter, false, true);
                    }
                }
            }
            if (match.Fase.Value == Fase.Caminho)
                for (int i = 0; i < Mundo.Segredos.Count; i++)
                    if ((match.Abertos.Value & 1 << 8 + i) == 0 && Vector3.Distance(me.Peito, Mundo.Segredos[i].Painel) < 2.4f) Line($"A parede está rachada. Bata nela, ou segure {Entrada.Nome(Acao.Usar)} para empurrar", new Color(0.8f, 0.6f, 1f), 22f);
            if (match.Fase.Value == Fase.Recompensa && !me.Escolhendo.Value && Jogador.Todos.Exists(p => p.Escolhendo.Value)) Line("Falta escolher: " + string.Join(", ", Jogador.Todos.FindAll(p => p.Escolhendo.Value).ConvertAll(p => p.Nome)), Ui.Dim, 22f);
            // Pegou uma arma nova: explica como usar por alguns segundos.
            bool gun = me.Classe != Classe.Nenhuma && me.Ficha.ArmaNova;
            if (gun && !s_hadGun) s_newGun = Time.time;
            s_hadGun = gun;
            if (gun && Time.time - s_newGun < 9f && match.Correndo) Line(Dados.DicaDe(me.Classe, me.Ficha.Path), Color.white, 22f);
            if (match.Fase.Value == Fase.Conversa) { Line("A Fenda vai abrir...", new Color(0.8f, 0.6f, 1f), 30f); if (me.Classe != Classe.Nenhuma) Line(Dados.DicaDe(me.Classe, -1), Color.white, 22f); }
        }

        /// <summary>O letreiro de um lado da bifurcação.</summary>
        static void Caminho(Sala room, Vector3 from)
        {
            if (!Screen2(room.Porta + Vector3.up * 3.2f, out Vector2 at)) return;
            Color c = Rotas.Cor[(int)room.Rota];
            Ui.Text(new Rect(at.x - 260f, at.y - 40f, 520f, 40f), Rotas.Nome[(int)room.Rota], 32f, c, TextAnchor.MiddleCenter, true, true);
            Ui.Text(new Rect(at.x - 260f, at.y - 2f, 520f, 28f), Rotas.Texto[(int)room.Rota], 18f, Color.white, TextAnchor.MiddleCenter, false, true);
            Ui.Text(new Rect(at.x - 100f, at.y + 24f, 200f, 34f), "▼", 30f, c, TextAnchor.MiddleCenter, true, true);
        }

        static void Bubbles(Jogador me)
        {
            foreach (KeyValuePair<Jogador, Falas.Balao> b in Falas.Baloes)
            {
                Jogador p = b.Key;
                float t = Time.time - b.Value.Desde;
                if (p == null || t > b.Value.Dura || t < 0f) continue;
                float a = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((b.Value.Dura - t) * 3f);
                float w = Mathf.Min(460f, 60f + b.Value.Texto.Length * 11.5f), h = b.Value.Texto.Length * 11.5f > 400f ? 74f : 46f;
                Rect r;
                if (p == me) r = new Rect(Ui.W * 0.5f - w * 0.5f, Ui.H - 236f - (h - 46f), w, h);
                else if (Screen2(p.transform.position + Vector3.up * 2.35f, out Vector2 at)) r = new Rect(Mathf.Clamp(at.x - w * 0.5f, 10f, Ui.W - w - 10f), Mathf.Clamp(at.y - h - 34f, 10f, Ui.H - 200f), w, h);
                else r = new Rect(336f, 34f + 62f * Mathf.Max(0, Jogador.Todos.FindAll(q => q != me).IndexOf(p)), w, h); // fora da tela: ao lado do nome
                Ui.Fill(r, new Color(0.98f, 0.97f, 0.93f, 0.94f * a), 14f);
                Ui.Fill(new Rect(r.x + 10f, r.yMax - 4f, r.width - 20f, 3f), new Color(p.Cor.r, p.Cor.g, p.Cor.b, a), 2f);
                Ui.Text(new Rect(r.x + 16f, r.y + 2f, r.width - 32f, r.height - 6f), b.Value.Texto, 21f, new Color(0.04f, 0.04f, 0.06f, a), TextAnchor.MiddleCenter, true);
            }
        }

        static void Numbers()
        {
            for (int i = Fx.Numbers.Count - 1; i >= 0; i--)
            {
                Fx.Number n = Fx.Numbers[i];
                float t = Time.time - n.Born;
                if (t > 0.75f || t < 0f) { Fx.Numbers.RemoveAt(i); continue; }
                if (!Screen2(n.At, out Vector2 at)) continue;
                at += new Vector2(n.Drift.x * t, -n.Drift.y * t + 90f * t * t);
                float pop = 1f + Mathf.Max(0f, 0.12f - t) * 5f;
                Color c = n.Color; c.a = Mathf.Clamp01((0.75f - t) * 3.5f);
                Ui.Text(new Rect(at.x - 100f, at.y - 30f, 200f, 60f), n.Text, n.Size * pop, c, TextAnchor.MiddleCenter, true, true);
            }
        }

        // ---------- roleta ----------

        static void Wheel(Partida match)
        {
            if (match.Sorteio == null) return;
            if (s_wheel == null) s_wheel = MakeWheel();
            float t = Time.time - match.SorteioDesde;
            int turn = Mathf.Clamp((int)(t / Partida.GiroSegundos), 0, match.Sorteio.Length - 1);
            float local = t - turn * Partida.GiroSegundos;
            (ulong id, Classe classe) = match.Sorteio[turn];
            Jogador who = Jogador.Todos.Find(p => p.OwnerClientId == id);
            const float spin = 2.3f;
            float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(local / spin), 3f);
            float angle = eased * (1800f - ((int)classe + (turn % 2 == 0 ? 0 : 4) + 0.5f) * 45f);
            bool done = local >= spin;
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.02f, 0.01f, 0.05f, 0.6f));
            Vector2 center = new Vector2(Ui.W * 0.5f, Ui.H * 0.47f);
            const float size = 520f;
            Ui.Text(new Rect(0f, 70f, Ui.W, 60f), who != null ? who.Nome : "", 48f, Color.white, TextAnchor.MiddleCenter, true, true);
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center * Ui.S);
            GUI.DrawTexture(Ui.Px(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size)), s_wheel);
            Matrix4x4 spun = GUI.matrix;
            for (int i = 0; i < 8; i++)
            {
                GUI.matrix = old;
                GUIUtility.RotateAroundPivot(angle + (i + 0.5f) * 45f, center * Ui.S);
                Ui.Text(new Rect(center.x - 90f, center.y - size * 0.43f, 180f, 34f), Dados.Nome[i % 4], 23f, Color.white, TextAnchor.MiddleCenter, true, true);
            }
            GUI.matrix = old;
            Ui.Fill(new Rect(center.x - 34f, center.y - 34f, 68f, 68f), new Color(0.05f, 0.04f, 0.08f), 34f);
            Ui.Text(new Rect(center.x - 40f, center.y - size * 0.5f - 44f, 80f, 60f), "▼", 52f, Color.white, TextAnchor.MiddleCenter, true, true);
            int tick = Mathf.FloorToInt(angle / 45f) + turn * 1000;
            if (!done && tick != s_lastTick) { s_lastTick = tick; Sfx.Flat(ProceduralAudio.Tick(), 0.35f); }
            if (done)
            {
                if (s_spin != turn) { s_spin = turn; Sfx.Flat(ProceduralAudio.Win(), 0.6f); }
                float pop = 1f + Mathf.Max(0f, 0.18f - (local - spin)) * 1.6f;
                Ui.Text(new Rect(0f, center.y + size * 0.5f + 16f, Ui.W, 80f), Dados.Nome[(int)classe].ToUpper() + "!", 66f * pop, Dados.Cor[(int)classe], TextAnchor.MiddleCenter, true, true);
            }
            else s_spin = -1;
            // Quem já saiu.
            for (int i = 0; i < match.Sorteio.Length; i++)
            {
                bool known = i < turn || i == turn && done;
                Jogador p = Jogador.Todos.Find(q => q.OwnerClientId == match.Sorteio[i].Id);
                float y = Ui.H * 0.5f - match.Sorteio.Length * 35f + i * 70f;
                Ui.Fill(new Rect(60f, y, 340f, 60f), new Color(0f, 0f, 0f, 0.5f), 6f);
                Ui.Text(new Rect(78f, y, 170f, 60f), p != null ? p.Nome : "saiu", 21f, Color.white, TextAnchor.MiddleLeft, i == turn);
                Ui.Text(new Rect(220f, y, 164f, 60f), known ? Dados.Nome[(int)match.Sorteio[i].Classe] : "?", 21f, known ? Dados.Cor[(int)match.Sorteio[i].Classe] : Ui.Dim, TextAnchor.MiddleRight, true);
            }
        }

        static Texture2D MakeWheel()
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Roleta", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 360f);
                    int slice = (int)(a / 45f) % 8;
                    Color c = Dados.Cor[slice % 4] * (slice < 4 ? 0.95f : 0.72f);
                    float edge = Mathf.Min(Mathf.Repeat(a, 45f), 45f - Mathf.Repeat(a, 45f)) * r;
                    if (edge < 0.7f) c = Color.white * 0.95f;
                    c *= 0.72f + 0.28f * Mathf.Clamp01(1.1f - r * 0.5f);
                    if (r > 0.93f) c = new Color(0.93f, 0.7f, 0.28f);
                    c.a = Mathf.Clamp01((0.995f - r) * n * 0.5f);
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
