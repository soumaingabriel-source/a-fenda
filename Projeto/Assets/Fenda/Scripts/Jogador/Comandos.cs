using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenda
{
    /// <summary>O que o jogador quer fazer neste quadro. O piloto automático dos testes preenche o mesmo pacote.</summary>
    public struct Comando
    {
        public Vector2 Move, Look;
        public bool Jump, Dash, FireDown, FireHeld, FireUp, AltHeld, AltDown, Reload, Ability, Second, Use;
    }

    public static class Entrada
    {
        const float DegreesPerCount = 0.08f;

        static readonly bool Fake = Config.Flag("-teclado"); // teste: não prende o mouse de quem está no PC
        static bool s_fake;
        public static bool Captured => Fake ? s_fake : Cursor.lockState == CursorLockMode.Locked;

        public static void Lock(bool locked)
        {
            if (Fake) { s_fake = locked; return; }
            if (Piloto.On) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public static Comando Read()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (mouse == null || keys == null || !Captured) return default;
            Config s = Config.Current;
            Vector2 look = mouse.delta.ReadValue() * (DegreesPerCount * s.sensitivity);
            if (s.invertY) look.y = -look.y;
            float Axis(Key plus, Key minus) => (keys[plus].isPressed ? 1f : 0f) - (keys[minus].isPressed ? 1f : 0f);
            return new Comando
            {
                Move = Vector2.ClampMagnitude(new Vector2(Axis(Key.D, Key.A), Axis(Key.W, Key.S)), 1f),
                Look = look,
                Jump = keys.spaceKey.wasPressedThisFrame,
                Dash = keys.leftShiftKey.wasPressedThisFrame,
                FireDown = mouse.leftButton.wasPressedThisFrame,
                FireHeld = mouse.leftButton.isPressed,
                FireUp = mouse.leftButton.wasReleasedThisFrame,
                AltHeld = mouse.rightButton.isPressed,
                AltDown = mouse.rightButton.wasPressedThisFrame,
                Reload = keys.rKey.wasPressedThisFrame,
                Ability = keys.qKey.wasPressedThisFrame,
                Second = keys.fKey.wasPressedThisFrame,
                Use = keys.eKey.isPressed
            };
        }
    }
}
