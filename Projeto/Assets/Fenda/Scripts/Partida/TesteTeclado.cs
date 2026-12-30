using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fenda
{
    /// <summary>-teclado: aperta teclas e botões pelo sistema de entrada da Unity, como uma pessoa faria, e confere o que cada um faz.</summary>
    public sealed class TesteTeclado : MonoBehaviour
    {
        KeyboardState _keys;
        MouseState _mouse;
        int _bad;

        public static void Comecar()
        {
            if (!Config.Flag("-teclado") || FindAnyObjectByType<TesteTeclado>() != null) return;
            var host = new GameObject("Teste do teclado");
            DontDestroyOnLoad(host);
            host.AddComponent<TesteTeclado>();
        }

        void Check(bool ok, string what) { if (!ok) _bad++; Debug.Log($"[TESTE] {(ok ? "ok" : "FALHOU")}: {what}"); }
        void Keys(params Key[] held) { _keys = new KeyboardState(held); InputSystem.QueueStateEvent(Keyboard.current, _keys); }
        void Mouse(Vector2 delta, bool left = false, bool right = false)
        {
            _mouse = new MouseState { delta = delta }.WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right);
            InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current, _mouse);
        }
        IEnumerator Tap(Key key) { Keys(key); yield return null; yield return null; Keys(); yield return null; yield return null; }
        IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.unscaledTime + seconds; while (!done() && Time.unscaledTime < end) yield return null; }

        IEnumerator Andar(Jogador me, Partida m)
        {
            float limit = Time.unscaledTime + 25f;
            while (m.Fase.Value != Fase.Luta && Time.unscaledTime < limit)
            {
                Vector3 goal = Mundo.Salas[Mathf.Max(0, m.Sala.Value)].Entrada + Vector3.forward * 2f - me.transform.position;
                float turn = Mathf.DeltaAngle(me.Yaw, Mathf.Atan2(goal.x, goal.z) * Mathf.Rad2Deg);
                Mouse(new Vector2(Mathf.Clamp(turn, -20f, 20f) * 4f, 0f)); Keys(Key.W);
                yield return null;
            }
            Keys(); Mouse(default);
        }

        IEnumerator Foto(string name)
        {
            string folder = Config.Argument("-fotos");
            if (folder == null) yield break;
            System.IO.Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return Until(() => Jogador.Local != null && Partida.Atual != null, 15f);
            yield return new WaitForSeconds(1f);
            Jogador me = Jogador.Local;
            Partida m = Partida.Atual;

            Vector3 at = me.transform.position;
            Keys(Key.W); yield return new WaitForSeconds(0.6f); Keys(); yield return null;
            float walked = Vector3.Dot(me.transform.position - at, me.Frente);
            Check(walked > 1.5f, $"W anda para a frente ({walked:0.0} m)");
            at = me.transform.position;
            Keys(Key.D); yield return new WaitForSeconds(0.4f); Keys(); yield return null;
            Check(Vector3.Dot(me.transform.position - at, Vector3.Cross(Vector3.up, me.Frente)) > 0.8f, "D anda para a direita");
            float yaw = me.Yaw, pitch = me.Pitch;
            Mouse(new Vector2(300f, 100f)); yield return null; yield return null; Mouse(default); yield return null;
            Check(Mathf.DeltaAngle(yaw, me.Yaw) > 5f && me.Pitch - pitch > 2f, $"mouse gira a câmera ({Mathf.DeltaAngle(yaw, me.Yaw):0}°, {me.Pitch - pitch:0}° para cima)");
            yield return new WaitForSeconds(0.3f);
            float ground = me.transform.position.y, top = ground;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { top = Mathf.Max(top, me.transform.position.y); yield return null; }
            Check(top - ground > 0.7f, $"espaço pula ({top - ground:0.0} m)");
            yield return new WaitForSeconds(0.6f);
            at = me.transform.position;
            Keys(Key.S); yield return null; Keys(Key.S, Key.LeftShift); yield return new WaitForSeconds(0.25f); Keys(); yield return null;
            Check((me.transform.position - at).magnitude > 2f, $"shift esquiva ({(me.transform.position - at).magnitude:0.0} m em 0,25 s)");

            yield return new WaitForSeconds(0.4f);
            Keys(Key.S); yield return null; Keys(Key.S, Key.LeftCtrl); yield return null; yield return null;
            float low = me.Move.EyeHeight; bool sliding = false;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { sliding |= me.Move.Sliding; low = Mathf.Min(low, me.Move.EyeHeight); yield return null; }
            Keys(); yield return new WaitForSeconds(0.6f);
            Check(sliding && low < 1.3f, $"Ctrl andando desliza (câmera desce a {low:0.0} m)");
            yield return Tap(Key.Space); yield return new WaitForSeconds(0.3f); yield return Tap(Key.LeftCtrl); yield return new WaitForSeconds(0.5f);
            Check((me.Fez & Jogador.Licao.Pancada) != 0 && me.Move.Grounded, "Ctrl no ar despenca");
            Check(me.Fez == Jogador.Licao.Tudo, $"o aquecimento marcou tudo ({me.Fez})");
            int danger = m.Perigo.Value;
            yield return Tap(Key.G);
            Check(m.Perigo.Value == (danger + 1) % 3, $"G troca a dificuldade ({Perigos.Nome[m.Perigo.Value]})");
            yield return Foto("espera");
            yield return Tap(Key.G); yield return Tap(Key.G);
            Entrada.Trocar(Acao.Pular, Key.J);
            yield return Tap(Key.J); yield return null;
            Check(!me.Move.Grounded, "tecla trocada: J pula");
            Entrada.Restaurar();
            yield return new WaitForSeconds(0.8f);
            yield return Tap(Key.Escape);
            Check(Menu.Blocks && !Entrada.Captured, "Esc pausa e solta o mouse");
            yield return Tap(Key.Escape);
            Check(!Menu.Blocks && Entrada.Captured, "Esc de novo volta ao jogo");
            yield return Tap(Key.F1);
            Check(Menu.Blocks, "F1 abre o menu de testes");
            yield return Foto("debug");
            yield return Tap(Key.F1);
            yield return Tap(Key.F);
            Check(me.Pronto.Value, "F marca pronto");
            yield return Until(() => m.Fase.Value == Fase.Luta, 40f);
            Check(m.Fase.Value != Fase.Lobby, "todos prontos começam a run");
            me.Imortal = true;
            // Caminha até a sala: segue em frente com W, mirando a entrada.
            if (m.Fase.Value == Fase.Caminho || m.Fase.Value == Fase.Conversa) yield return Until(() => m.Fase.Value == Fase.Caminho, 20f);
            yield return Andar(me, m);
            float limit = Time.unscaledTime;
            Check(m.Fase.Value == Fase.Luta, "andando até a sala a luta começa e a porta fecha");
            yield return new WaitForSeconds(1.5f);
            string Ammo() => me.Arma.Municao;
            string full = Ammo();
            Mouse(default, true); yield return new WaitForSeconds(0.4f); Mouse(default); yield return new WaitForSeconds(0.2f);
            Check(me.Classe is Classe.Cavaleiro or Classe.Cacadora || Ammo() != full, $"botão esquerdo atira ({full} → {Ammo()})");
            yield return Tap(Key.R); yield return new WaitForSeconds(3f);
            Check(Ammo() == full, $"R recarrega ({Ammo()})");
            yield return Tap(Key.Q); yield return new WaitForSeconds(0.2f);
            Check(me.Arma.HabilidadeEm > 0f, $"Q usa a habilidade (recarga {me.Arma.HabilidadeEm:0.0} s)");
            m.ServerDar(me, me.Classe == Classe.Pistoleiro ? Melhoria.SegundaA : Melhoria.SegundaB); // o Olho do duelo precisa de alvo à vista
            yield return new WaitForSeconds(0.3f);
            yield return Tap(Key.F); yield return new WaitForSeconds(0.2f);
            Check(me.Arma.SegundaEm > 0f, $"F usa a habilidade secundária (recarga {me.Arma.SegundaEm:0.0} s)");
            Mouse(default, false, true); yield return new WaitForSeconds(0.4f);
            Check(me.Classe != Classe.Cavaleiro || me.Has(Pose.Bloqueando), "botão direito mira ou bloqueia");
            Mouse(default);
            while (m.Fase.Value == Fase.Luta && Time.unscaledTime < limit + 40f) { m.DebugMatar(); yield return new WaitForSeconds(0.4f); }
            yield return Until(() => m.Fase.Value == Fase.Recompensa && me.Escolhendo.Value, 10f);
            yield return new WaitForSeconds(1.5f);
            yield return Foto("cartas");
            yield return Tap(Key.Digit2);
            yield return Until(() => me.Ficha.Path >= 0, 3f);
            Check(me.Ficha.Path == 1 && me.Ficha.Level == 1, $"tecla 2 escolhe a segunda carta (caminho {me.Ficha.Path}, nível {me.Ficha.Level})");
            // Menu de testes: direto ao chefe; depois a votação com o teclado e a entrada na Cidade.
            m.DebugIr(1, Mundo.SalasPorMundo);
            yield return Until(() => m.Fase.Value == Fase.Caminho, 8f);
            yield return Andar(me, m);
            yield return Until(() => Inimigo.Todos.Count > 0, 5f);
            yield return new WaitForSeconds(1f);
            limit = Time.unscaledTime + 10f;
            while (m.Fase.Value == Fase.Luta && Time.unscaledTime < limit) { m.DebugMatar(); yield return new WaitForSeconds(0.4f); }
            yield return Until(() => m.Fase.Value == Fase.Votacao, 10f);
            yield return new WaitForSeconds(1.2f);
            yield return Foto("votacao");
            yield return Tap(Key.Digit1);
            yield return Until(() => Mundo.Qual == 2, 15f);
            Check(m.Bencaos.Value != 0 && Mundo.Qual == 2, $"tecla 1 vota e o grupo entra na Cidade (mundo {Mundo.Qual})");
            Debug.Log($"[TESTE] teclado ({me.Classe}): {(_bad == 0 ? "TUDO CERTO" : _bad + " FALHA(S)")}");
            Application.Quit();
        }
    }
}
