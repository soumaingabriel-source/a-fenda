using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fenda
{
    /// <summary>-controle: liga um controle virtual e vai do menu inicial até escolher uma carta só com ele.</summary>
    public sealed class TesteControle : MonoBehaviour
    {
        Gamepad _pad;
        int _bad;

        public static void Comecar()
        {
            if (!Config.Flag("-controle") || FindAnyObjectByType<TesteControle>() != null) return;
            var host = new GameObject("Teste do controle");
            DontDestroyOnLoad(host);
            host.AddComponent<TesteControle>();
        }

        void Check(bool ok, string what) { if (!ok) _bad++; Debug.Log($"[TESTE] {(ok ? "ok" : "FALHOU")}: {what}"); }
        void Hold(GamepadState state) => InputSystem.QueueStateEvent(_pad, state);
        IEnumerator Tap(GamepadButton b) { Hold(new GamepadState(b)); yield return null; yield return null; Hold(default); yield return null; yield return null; yield return null; }
        IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.unscaledTime + seconds; while (!done() && Time.unscaledTime < end) yield return null; }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _pad = InputSystem.AddDevice<Gamepad>();
            yield return new WaitForSeconds(2f);
            yield return Tap(GamepadButton.DpadDown);
            Check(Entrada.NoControle, "o jogo percebe o controle");
            yield return Tap(GamepadButton.DpadUp);
            yield return Tap(GamepadButton.South);
            yield return Until(() => Jogador.Local != null && Partida.Atual != null, 15f);
            Jogador me = Jogador.Local;
            Partida m = Partida.Atual;
            Check(me != null, "A no menu inicial hospeda");
            if (me == null) { Application.Quit(); yield break; }
            yield return new WaitForSeconds(1f);
            Vector3 at = me.transform.position;
            Hold(new GamepadState { leftStick = Vector2.up }); yield return new WaitForSeconds(0.6f); Hold(default); yield return null;
            Check(Vector3.Dot(me.transform.position - at, me.Frente) > 1.5f, "analógico esquerdo anda");
            float yaw = me.Yaw;
            Hold(new GamepadState { rightStick = Vector2.right }); yield return new WaitForSeconds(0.3f); Hold(default); yield return null;
            Check(Mathf.DeltaAngle(yaw, me.Yaw) > 15f, $"analógico direito gira ({Mathf.DeltaAngle(yaw, me.Yaw):0}°)");
            yield return Tap(GamepadButton.South);
            Check(!me.Move.Grounded, "A pula");
            yield return new WaitForSeconds(0.9f);
            var walk = new GamepadState { leftStick = Vector2.down };
            Hold(walk); yield return null; yield return null; Hold(walk.WithButton(GamepadButton.RightStick)); yield return null; yield return null; yield return null;
            Check(me.Move.Sliding, "RS andando desliza");
            Hold(default); yield return new WaitForSeconds(1f);
            Check(Entrada.Nome(Acao.Habilidade) == "LB", "as dicas mostram os botões do controle");
            int danger = m.Perigo.Value;
            yield return Tap(GamepadButton.DpadRight);
            Check(m.Perigo.Value != danger, "direcional direito troca a dificuldade");
            yield return Tap(GamepadButton.DpadRight); yield return Tap(GamepadButton.DpadRight);
            yield return Tap(GamepadButton.Start);
            Check(Menu.Blocks, "Start pausa");
            yield return Tap(GamepadButton.DpadDown); yield return Tap(GamepadButton.South);
            Check(Menu.TelaAberta == "Opcoes", $"direcional e A abrem as opções ({Menu.TelaAberta})");
            yield return Tap(GamepadButton.East);
            Check(Menu.TelaAberta == "Nada" && Menu.Blocks, "B volta uma tela");
            yield return Tap(GamepadButton.East);
            Check(!Menu.Blocks, "B de novo volta ao jogo");
            yield return Tap(GamepadButton.North);
            Check(me.Pronto.Value, "Y marca pronto");
            yield return Until(() => m.Fase.Value == Fase.Caminho, 40f);
            me.Imortal = true;
            m.DeTeste.Value = true;
            me.TeleportRpc(Mundo.Salas[0].Entrada, 0f);
            yield return Until(() => m.Fase.Value == Fase.Luta, 10f);
            yield return new WaitForSeconds(1f);
            string ammo = me.Arma.Municao;
            Hold(new GamepadState { rightTrigger = 1f }); yield return new WaitForSeconds(0.4f); Hold(default); yield return new WaitForSeconds(0.2f);
            if (string.IsNullOrEmpty(ammo)) Debug.Log("[TESTE] pulado: RT, a classe não usa munição");
            else Check(me.Arma.Municao != ammo, $"RT atira ({ammo} → {me.Arma.Municao})");
            yield return Tap(GamepadButton.LeftShoulder); yield return new WaitForSeconds(0.2f);
            Check(me.Arma.HabilidadeEm > 0f, "LB usa a habilidade");
            float limit = Time.unscaledTime + 25f;
            while (m.Fase.Value == Fase.Luta && Time.unscaledTime < limit) { m.DebugMatar(); yield return new WaitForSeconds(0.4f); }
            yield return Until(() => me.Escolhendo.Value, 6f);
            yield return new WaitForSeconds(1.2f);
            yield return Tap(GamepadButton.DpadRight); yield return Tap(GamepadButton.South);
            yield return new WaitForSeconds(0.6f);
            Check(me.Ficha.Path == 1, $"direcional e A escolhem a segunda carta (caminho {me.Ficha.Path})");
            Debug.Log($"[TESTE] teclado e controle ({me.Classe}): {(_bad == 0 ? "TUDO CERTO" : _bad + " FALHA(S)")}");
            Application.Quit();
        }
    }
}
