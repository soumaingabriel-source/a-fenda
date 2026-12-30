using System.IO;
using UnityEngine;

namespace Fenda
{
    /// <summary>
    /// Ligações da linha de comando para testar a build sem ninguém no teclado:
    /// -host, -entrar IP, -jogadores N, -runs N, -tempo X, -imortal, -forte, -fotos PASTA, -ir 14 (mundo 1, sala 4), -dar 3 (melhorias do caminho na largada).
    /// </summary>
    public static class Testes
    {
        static readonly int Runs = int.TryParse(Config.Argument("-runs"), out int n) ? n : 0;
        static readonly string Photos = Config.Argument("-fotos");
        static readonly string Go = Config.Argument("-ir");
        static readonly int Give = int.TryParse(Config.Argument("-dar"), out int g) ? g : 0;
        static readonly int Cards = int.TryParse(Config.Argument("-cartas"), out int cards) ? cards : 0;
        static bool s_cards;
        static bool s_on, s_gone, s_given, s_relics;
        static int s_errors, s_ended, s_frames, s_tries, s_photo;
        static float s_endAt = -1f, s_joinAt = -1f, s_log, s_time, s_worst, s_nextPhoto, s_quitAt = -1f;
        static string s_state = "";
        static readonly System.Collections.Generic.Dictionary<ulong, Estado> s_states = new System.Collections.Generic.Dictionary<ulong, Estado>();
        static int s_players;
        static readonly float Each = float.TryParse(Config.Argument("-cada"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float e) ? e : 6f;
        public static bool SemTela { get; private set; }

        public static void Comecar(Menu menu)
        {
            if (!s_on)
            {
                s_on = true;
                Application.logMessageReceived += (text, trace, type) =>
                {
                    if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                    s_errors++;
                    if (s_errors < 30) System.Console.WriteLine($"[ERRO] {text}\n{trace}");
                };
                if (float.TryParse(Config.Argument("-tempo"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float scale)) { Time.timeScale = scale; Time.maximumDeltaTime = 0.12f; }
            }
            if (Config.Flag("-host") && s_tries++ == 0) Sessao.Atual.Host();
            else if (Config.Argument("-entrar") != null && s_tries++ < 12) s_joinAt = Time.unscaledTime + 1f;
        }

        static int s_step;
        static float s_stepAt, s_hp;

        /// <summary>
        /// Roteiro -queda. Em dupla: o amigo cai e é levantado; cai de novo, ninguém ajuda, morre e volta na sala seguinte com metade da vida.
        /// Sozinho: cai e se levanta pela única chance; cai de novo e a run acaba.
        /// </summary>
        static void Queda(Partida m, Jogador me)
        {
            bool solo = Jogador.Todos.Count == 1;
            Jogador who = solo ? me : Jogador.Todos.Find(p => p != me);
            if (who == null) return;
            if (!solo) me.Imortal = true;
            bool Wait(float seconds) { if (Time.time < s_stepAt + seconds) return false; return true; }
            bool Down() { who.ServerHit(9999f, who.transform.position - who.Frente * 3f, null, true); return !who.Vivo; }
            void Next(string text) { s_step++; s_stepAt = Time.time; Debug.Log("[QUEDA] " + text); }
            switch (s_step)
            {
                case 0: if (m.Fase.Value == Fase.Luta) Next("começou"); break;
                case 1: if (Wait(2f) && Down()) Next($"derrubado: {who.EstadoNet.Value}"); break;
                case 2: if (who.Vivo) Next($"LEVANTOU com {who.Hp.Value:0} de {who.Ficha.MaxHp:0}, chances {who.Chances.Value}"); else if (Wait(20f)) Next("FALHOU: ninguém levantou"); break;
                case 3: if (m.Fase.Value == Fase.Luta && m.Sala.Value >= 1 && Wait(4f) && Down()) { Piloto.NaoAjuda = true; Next($"derrubado de novo: {who.EstadoNet.Value}"); } break;
                case 4: if (solo ? m.Fase.Value == Fase.Fim : who.EstadoNet.Value == Estado.Morto) { Next(solo ? "RUN ACABOU, como devia" : $"MORREU depois de {Time.time - s_stepAt:0} s"); Piloto.NaoAjuda = false; } else if (Wait(45f)) Next("FALHOU: não morreu"); break;
                case 5: if (!solo && who.Vivo) { Piloto.NaoAjuda = false; Next($"VOLTOU com {who.Hp.Value:0} de {who.Ficha.MaxHp:0} na sala {m.Sala.Value + 1}"); } break;
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, int> s_counts = new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>Anota no log dos testes que um efeito raro aconteceu.</summary>
        public static void Conta(string what)
        {
            if (!Piloto.On) return;
            s_counts.TryGetValue(what, out int n);
            s_counts[what] = ++n;
            if (n == 1 || n == 10 || n == 100) Debug.Log($"[DUPLA] {what} ({n}x)");
        }

        public static void Tick()
        {
            if (!s_on) return;
            if (s_joinAt > 0f && Time.unscaledTime > s_joinAt) { s_joinAt = -1f; Sessao.Atual.Join(Config.Argument("-entrar")); }
            if (!Piloto.On) return;
            s_frames++;
            s_time += Time.unscaledDeltaTime;
            s_worst = Mathf.Max(s_worst, Time.unscaledDeltaTime);
            if (Time.unscaledDeltaTime > 0.15f) Debug.Log($"[LENTO] {Time.unscaledDeltaTime * 1000f:0} ms em {s_state}, {Time.unscaledTime:0.0} s");
            Partida m = Partida.Atual;
            Jogador me = Jogador.Local;
            if (s_quitAt > 0f && Time.unscaledTime > s_quitAt) { Application.Quit(); return; }
            if (m == null || me == null) return;
            string state = $"{m.Fase.Value} mundo {Mundo.Qual} sala {m.Sala.Value + 1}";
            if (state != s_state)
            {
                s_state = state;
                Debug.Log($"[TESTE] {Time.unscaledTime:0} s  {state}  vida {me.Hp.Value:0}/{me.Ficha.MaxHp:0} {me.EstadoNet.Value}  {me.Classe} caminho {me.Ficha.Path} nível {me.Ficha.Level}  cacos {me.Cacos.Value} relíquias {me.Ficha.Reliquias} fundo {m.Fundo.Value} evento {m.Evento.Value} desafio {m.Desafio.Value}/{m.DesafioFim.Value}{(m.Maldita.Value ? " MALDITA" : "")}  erros {s_errors}, vejo: {Mundo.Vistas}");
                if (m.Fase.Value is Fase.Lobby or Fase.Conversa or Fase.Roleta or Fase.Luta or Fase.Recompensa or Fase.Votacao or Fase.Loja or Fase.Fim) s_nextPhoto = Time.unscaledTime + (m.Fase.Value == Fase.Luta ? Mathf.Min(3.5f, Each) : 1.2f);
            }
            foreach (Jogador p in Jogador.Todos)
            {
                if (s_states.TryGetValue(p.OwnerClientId, out Estado was) && was == p.EstadoNet.Value) continue;
                if (s_states.ContainsKey(p.OwnerClientId)) Debug.Log($"[VEJO] {(p == me ? "eu" : "amigo")} ({p.Classe}): {was} → {p.EstadoNet.Value}, vida {p.Hp.Value:0}, {state}");
                s_states[p.OwnerClientId] = p.EstadoNet.Value;
            }
            if (s_players != Jogador.Todos.Count) { Debug.Log($"[VEJO] {Jogador.Todos.Count} jogador(es), {state}"); s_players = Jogador.Todos.Count; }
            if (s_time > 10f)
            {
                Debug.Log($"[FPS] média {s_frames / s_time:0}, pior quadro {s_worst * 1000f:0} ms, inimigos {Inimigo.Todos.Count}, {state}, em {me.transform.position}");
                s_time = 0f; s_frames = 0; s_worst = 0f;
            }
            if (Photos != null && s_nextPhoto > 0f && Time.unscaledTime > s_nextPhoto)
            {
                s_nextPhoto = m.Fase.Value == Fase.Luta ? Time.unscaledTime + Each : -1f;
                Directory.CreateDirectory(Photos);
                ScreenCapture.CaptureScreenshot(Path.Combine(Photos, $"{s_photo++:00}_m{Mundo.Qual}_s{m.Sala.Value + 1}_{m.Fase.Value}.png"));
            }
            if (m.IsServer && Config.Flag("-queda")) Queda(m, me);
            if (m.IsServer)
            {
                if (Config.Flag("-reliquias") && !s_relics && m.Fase.Value == Fase.Luta) { s_relics = true; m.DeTeste.Value = true; foreach (Jogador p in Jogador.Todos) for (Melhoria r = Melhoria.Brasa; r < Melhoria.Total; r++) m.ServerDar(p, r); }
                if (Config.Flag("-imortal")) foreach (Jogador p in Jogador.Todos) p.Imortal = true;
                if (Config.Flag("-duplas") && m.Fase.Value == Fase.Conversa && m.Duplas.Value == 0) m.Duplas.Value = ~0;
                if (Give > 0 && !s_given && m.Fase.Value == Fase.Conversa)
                {
                    s_given = true;
                    int path = int.TryParse(Config.Argument("-caminho"), out int c) ? c : 0;
                    foreach (Jogador p in Jogador.Todos) for (int i = 0; i < Give; i++) m.ServerDar(p, Dados.CartaDoCaminho(path));
                    // -segunda 0 ou 1: já começa com a habilidade da tecla F.
                    if (int.TryParse(Config.Argument("-segunda"), out int second)) foreach (Jogador p in Jogador.Todos) m.ServerDar(p, (Melhoria)((int)Melhoria.SegundaA + Mathf.Clamp(second, 0, 3)));
                    m.DeTeste.Value = true;
                }
                // -cartas N: chega com o poder de quem já passou por N recompensas, mais uma relíquia a cada quatro.
                if (Cards > 0 && !s_cards && m.Fase.Value == Fase.Conversa)
                {
                    s_cards = m.DeTeste.Value = true;
                    int path = int.TryParse(Config.Argument("-caminho"), out int road) ? road : 0;
                    foreach (Jogador p in Jogador.Todos)
                        for (int i = 0; i < Cards; i++)
                        {
                            m.ServerDar(p, i == 0 ? Dados.CartaDoCaminho(path) : m.CartaParaTeste(p, i));
                            if (i % 2 == 1) { System.Collections.Generic.List<Melhoria> relics = Dados.ReliquiasNovas(p.Ficha); if (relics.Count > 0) m.ServerDar(p, relics[0]); }
                        }
                    foreach (Jogador p in Jogador.Todos) p.ServerHeal(9999f);
                    m.Bencaos.Value = (1 << Mathf.Min(6, Cards / 4)) - 1;
                }
                if (Go != null && !s_gone && m.Fase.Value == Fase.Conversa) { s_gone = true; m.DebugIr(Go[0] - '0', Go[1] - '0'); }
            }
            if (m.Fase.Value != Fase.Fim) { s_endAt = -1f; return; }
            if (s_endAt > 0f && Time.unscaledTime < s_endAt) return;
            if (s_endAt < 0f)
            {
                s_endAt = Time.unscaledTime + 3f;
                s_ended++;
                s_given = s_gone = false;
                string who = "";
                foreach (Jogador p in Jogador.Todos) who += $" | {p.Classe} caminho {p.Ficha.Path} nível {p.Ficha.Level}, {p.Abates.Value} abates, {p.DanoTotal.Value:0} de dano, {p.Pontos.Value} pontos";
                Debug.Log($"[TESTE] RUN {s_ended} {(m.Vitoria.Value ? "VITÓRIA" : "DERROTA")} em {m.Tempo.Value:0} s, erros {s_errors}{who}");
                return;
            }
            s_endAt = float.MaxValue;
            if (s_ended >= Mathf.Max(1, Runs)) { s_quitAt = Time.unscaledTime + (m.IsServer ? 1.5f : 0f); Debug.Log($"[TESTE] ACABOU com {s_errors} erros"); }
            else if (m.IsServer) m.ServerNovaRun();
        }
    }
}
