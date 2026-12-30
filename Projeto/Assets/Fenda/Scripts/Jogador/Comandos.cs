using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Fenda
{
    /// <summary>O que o jogador quer fazer neste quadro. O piloto automático dos testes preenche o mesmo pacote.</summary>
    public struct Comando
    {
        public Vector2 Move, Look;
        public bool Jump, Dash, Slide, FireDown, FireHeld, FireUp, AltHeld, AltDown, Reload, Ability, Second, Use;
    }

    /// <summary>O que dá para trocar de tecla. A ordem vai para o arquivo de configuração: só acrescente no fim.</summary>
    public enum Acao { Frente, Tras, Esquerda, Direita, Pular, Esquivar, Deslizar, Recarregar, Habilidade, Segunda, Usar, Total }

    public static class Entrada
    {
        const float DegreesPerCount = 0.08f, PadDegrees = 210f;

        static readonly bool Fake = Config.Flag("-teclado") || Config.Flag("-controle"); // teste: não prende o mouse de quem está no PC
        static bool s_fake;
        public static bool Captured => Fake ? s_fake : Cursor.lockState == CursorLockMode.Locked;
        /// <summary>O último aparelho mexido foi o controle: as dicas mostram os botões dele.</summary>
        public static bool NoControle { get; private set; }

        static readonly Key[] Padrao = { Key.W, Key.S, Key.A, Key.D, Key.Space, Key.LeftShift, Key.LeftCtrl, Key.R, Key.Q, Key.F, Key.E };
        public static readonly string[] Nomes = { "Andar para a frente", "Andar para trás", "Andar para a esquerda", "Andar para a direita", "Pular", "Esquivar", "Deslizar / pancada no chão", "Recarregar", "Habilidade", "Segunda habilidade", "Usar e levantar amigo" };
        static readonly string[] Botoes = { "", "", "", "", "A", "B", "RS", "X", "LB", "RB", "Y" };

        public static Key Tecla(Acao a)
        {
            int[] saved = Config.Current.keys;
            int i = (int)a;
            return i < saved.Length && saved[i] > 0 && saved[i] < Keyboard.KeyCount ? (Key)saved[i] : Padrao[i];
        }

        /// <summary>Troca a tecla. Se outra ação já usava, as duas trocam entre si.</summary>
        public static void Trocar(Acao a, Key key)
        {
            var now = new int[(int)Acao.Total];
            for (int i = 0; i < now.Length; i++) now[i] = (int)Tecla((Acao)i);
            int other = System.Array.IndexOf(now, (int)key);
            if (other >= 0) now[other] = now[(int)a];
            now[(int)a] = (int)key;
            Config.Current.keys = now;
            Config.Current.Save();
        }

        public static void Restaurar() { Config.Current.keys = new int[0]; Config.Current.Save(); }

        /// <summary>Como a ação aparece escrita na tela, no teclado ou no controle.</summary>
        public static string Nome(Acao a) => NoControle ? Botoes[(int)a] : Escrita(a);

        /// <summary>O nome da tecla do teclado, mesmo com o controle na mão.</summary>
        public static string Escrita(Acao a)
        {
            Key key = Tecla(a);
            switch (key)
            {
                case Key.Space: return "Espaço";
                case Key.LeftShift: case Key.RightShift: return "Shift";
                case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                case Key.LeftAlt: case Key.RightAlt: return "Alt";
                case Key.Tab: return "Tab";
                case Key.CapsLock: return "Caps";
            }
            string shown = Keyboard.current != null ? Keyboard.current[key].displayName : null;
            return string.IsNullOrEmpty(shown) ? key.ToString() : shown.ToUpperInvariant();
        }

        public static void Lock(bool locked)
        {
            if (Fake) { s_fake = locked; return; }
            if (Piloto.On) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked && !NoControle;
        }

        /// <summary>Descobre se a pessoa está no controle ou no teclado.</summary>
        public static void Tick()
        {
            Gamepad pad = Gamepad.current;
            bool was = NoControle;
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.16f || pad.rightStick.ReadValue().sqrMagnitude > 0.16f || Algum(pad))) NoControle = true;
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > 16f || Mouse.current.leftButton.wasPressedThisFrame)) NoControle = false;
            if (pad == null) NoControle = false;
            if (was != NoControle && !Fake && !Piloto.On && !Captured) Cursor.visible = !NoControle;
        }

        static bool Algum(Gamepad pad)
        {
            foreach (InputControl c in pad.allControls) if (c is ButtonControl b && !b.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }

        static Vector2 Curva(Vector2 v)
        {
            float m = v.magnitude;
            return m < 0.12f ? Vector2.zero : v / m * Mathf.Pow(Mathf.InverseLerp(0.12f, 0.97f, m), 1.8f);
        }

        public static Comando Read()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            Config s = Config.Current;
            var cmd = new Comando();
            if (mouse != null && keys != null && Captured)
            {
                Vector2 look = mouse.delta.ReadValue() * (DegreesPerCount * s.sensitivity);
                KeyControl K(Acao a) => keys[Tecla(a)];
                float Axis(Acao plus, Acao minus) => (K(plus).isPressed ? 1f : 0f) - (K(minus).isPressed ? 1f : 0f);
                cmd = new Comando
                {
                    Move = Vector2.ClampMagnitude(new Vector2(Axis(Acao.Direita, Acao.Esquerda), Axis(Acao.Frente, Acao.Tras)), 1f),
                    Look = look,
                    Jump = K(Acao.Pular).wasPressedThisFrame,
                    Dash = K(Acao.Esquivar).wasPressedThisFrame,
                    Slide = K(Acao.Deslizar).wasPressedThisFrame,
                    FireDown = mouse.leftButton.wasPressedThisFrame,
                    FireHeld = mouse.leftButton.isPressed,
                    FireUp = mouse.leftButton.wasReleasedThisFrame,
                    AltHeld = mouse.rightButton.isPressed,
                    AltDown = mouse.rightButton.wasPressedThisFrame,
                    Reload = K(Acao.Recarregar).wasPressedThisFrame,
                    Ability = K(Acao.Habilidade).wasPressedThisFrame,
                    Second = K(Acao.Segunda).wasPressedThisFrame,
                    Use = K(Acao.Usar).isPressed
                };
            }
            Gamepad pad = Gamepad.current;
            if (pad != null && (NoControle || Captured))
            {
                cmd.Move = Vector2.ClampMagnitude(cmd.Move + pad.leftStick.ReadValue(), 1f);
                Vector2 aim = Curva(pad.rightStick.ReadValue());
                // Mira mais devagar em cima do inimigo: a ajuda que todo jogo de controle tem.
                float slow = NoControle ? Mathf.Lerp(1f, 0.5f, Grude()) : 1f;
                cmd.Look += new Vector2(aim.x, aim.y * 0.7f) * (PadDegrees * s.padSpeed * slow * Time.unscaledDeltaTime);
                cmd.Jump |= pad.buttonSouth.wasPressedThisFrame;
                cmd.Dash |= pad.buttonEast.wasPressedThisFrame;
                cmd.Slide |= pad.rightStickButton.wasPressedThisFrame;
                cmd.Reload |= pad.buttonWest.wasPressedThisFrame;
                cmd.Use |= pad.buttonNorth.isPressed;
                cmd.Ability |= pad.leftShoulder.wasPressedThisFrame;
                cmd.Second |= pad.rightShoulder.wasPressedThisFrame;
                cmd.FireDown |= pad.rightTrigger.wasPressedThisFrame; cmd.FireHeld |= pad.rightTrigger.isPressed; cmd.FireUp |= pad.rightTrigger.wasReleasedThisFrame;
                cmd.AltDown |= pad.leftTrigger.wasPressedThisFrame; cmd.AltHeld |= pad.leftTrigger.isPressed;
            }
            if (s.invertY) cmd.Look.y = -cmd.Look.y;
            return cmd;
        }

        static float Grude()
        {
            Jogador me = Jogador.Local;
            if (me == null) return 0f;
            float best = 0f;
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo) continue;
                Vector3 to = e.Centro - me.Olho;
                float wide = Mathf.Atan2(e.Raio + 0.35f, to.magnitude) * Mathf.Rad2Deg;
                best = Mathf.Max(best, 1f - Mathf.Clamp01(Vector3.Angle(me.Mira, to) / Mathf.Max(1f, wide * 1.6f)));
            }
            return Mathf.Clamp01(best * 2f);
        }
    }
}
