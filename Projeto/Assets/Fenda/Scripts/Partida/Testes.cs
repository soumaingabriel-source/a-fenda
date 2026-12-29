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
        static bool s_on, s_gone, s_given;
        static int s_errors, s_ended, s_frames, s_tries, s_photo;
        static float s_endAt = -1f, s_joinAt = -1f, s_log, s_time, s_worst, s_nextPhoto, s_quitAt = -1f;
        static string s_state = "";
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

        public static void Tick()
        {
            if (!s_on) return;
            if (s_joinAt > 0f && Time.unscaledTime > s_joinAt) { s_joinAt = -1f; Sessao.Atual.Join(Config.Argument("-entrar")); }
            if (!Piloto.On) return;
            s_frames++;
            s_time += Time.unscaledDeltaTime;
            s_worst = Mathf.Max(s_worst, Time.unscaledDeltaTime);
            Partida m = Partida.Atual;
            Jogador me = Jogador.Local;
            if (s_quitAt > 0f && Time.unscaledTime > s_quitAt) { Application.Quit(); return; }
            if (m == null || me == null) return;
            string state = $"{m.Fase.Value} mundo {Mundo.Qual} sala {m.Sala.Value + 1}";
            if (state != s_state)
            {
                s_state = state;
                Debug.Log($"[TESTE] {Time.unscaledTime:0} s  {state}  vida {me.Hp.Value:0}/{me.Ficha.MaxHp:0} {me.EstadoNet.Value}  {me.Classe} caminho {me.Ficha.Path} nível {me.Ficha.Level}  erros {s_errors}");
                if (m.Fase.Value is Fase.Roleta or Fase.Luta or Fase.Recompensa or Fase.Votacao or Fase.Fim) s_nextPhoto = Time.unscaledTime + (m.Fase.Value == Fase.Luta ? 3.5f : 1.2f);
            }
            if (s_time > 10f)
            {
                Debug.Log($"[FPS] média {s_frames / s_time:0}, pior quadro {s_worst * 1000f:0} ms, inimigos {Inimigo.Todos.Count}, {state}");
                s_time = 0f; s_frames = 0; s_worst = 0f;
            }
            if (Photos != null && s_nextPhoto > 0f && Time.unscaledTime > s_nextPhoto)
            {
                s_nextPhoto = m.Fase.Value == Fase.Luta ? Time.unscaledTime + 6f : -1f;
                Directory.CreateDirectory(Photos);
                ScreenCapture.CaptureScreenshot(Path.Combine(Photos, $"{s_photo++:00}_m{Mundo.Qual}_s{m.Sala.Value + 1}_{m.Fase.Value}.png"));
            }
            if (m.IsServer)
            {
                if (Config.Flag("-imortal")) foreach (Jogador p in Jogador.Todos) p.Imortal = true;
                if (Go != null && !s_gone && m.Fase.Value == Fase.Conversa) { s_gone = true; m.DebugIr(Go[0] - '0', Go[1] - '0'); }
                if (Give > 0 && !s_given && m.Fase.Value >= Fase.Conversa)
                {
                    s_given = true;
                    int path = int.TryParse(Config.Argument("-caminho"), out int c) ? c : 0;
                    foreach (Jogador p in Jogador.Todos) for (int i = 0; i < Give; i++) m.ServerDar(p, (Melhoria)path);
                }
            }
            if (m.Fase.Value != Fase.Fim) { s_endAt = -1f; return; }
            if (s_endAt > 0f && Time.unscaledTime < s_endAt) return;
            if (s_endAt < 0f)
            {
                s_endAt = Time.unscaledTime + 3f;
                s_ended++;
                s_given = false;
                string who = "";
                foreach (Jogador p in Jogador.Todos) who += $" | {p.Classe} caminho {p.Ficha.Path} nível {p.Ficha.Level}, {p.Abates.Value} abates, {p.DanoTotal.Value:0} de dano";
                Debug.Log($"[TESTE] RUN {s_ended} {(m.Vitoria.Value ? "VITÓRIA" : "DERROTA")} em {m.Tempo.Value:0} s, erros {s_errors}{who}");
                return;
            }
            s_endAt = -1f;
            if (s_ended >= Mathf.Max(1, Runs)) { s_quitAt = Time.unscaledTime + (m.IsServer ? 1.5f : 0f); s_endAt = float.MaxValue; Debug.Log($"[TESTE] ACABOU com {s_errors} erros"); }
            else if (m.IsServer) m.ServerNovaRun();
        }
    }
}
