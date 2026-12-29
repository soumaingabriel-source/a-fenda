using UnityEngine;

namespace Fenda
{
    /// <summary>Movimento solto: rápido, com pulo e esquiva. Parte do PlayerMotor do Exile (pulo com folga, câmera amortecida).</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Movimento : MonoBehaviour
    {
        const float WalkSpeed = 6.8f, Acceleration = 75f, Braking = 60f, AirAcceleration = 26f, Gravity = 21f, JumpHeight = 1.25f;
        const float DashSpeed = 19f, DashSeconds = 0.19f, DashCooldown = 1.5f, Height = 1.8f, Eye = 1.66f;

        CharacterController _controller;
        Vector3 _horizontal, _dash;
        float _vertical, _dashTimer, _jumpBuffer, _coyote, _dip, _dipVelocity, _stepLag, _step;
        int _jumpsLeft;
        bool _wasGrounded = true;

        public float DashCharge { get; private set; } = 1f;
        public bool Dashing => _dashTimer > 0f;
        public bool Grounded => _controller.isGrounded;
        public float Speed => new Vector2(_horizontal.x, _horizontal.z).magnitude;
        public Vector3 Velocity => _horizontal + _dash + Vector3.up * _vertical;
        public float EyeHeight => Eye + _stepLag - _dip;
        public float Dip => _dip;
        /// <summary>Investida do Cavaleiro: velocidade imposta enquanto dura.</summary>
        public Vector3 Forced { get; set; }

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _controller.height = Height;
            _controller.radius = 0.35f;
            _controller.center = Vector3.up * Height * 0.5f;
        }

        public void Teleport(Vector3 at)
        {
            _controller.enabled = false;
            transform.position = at;
            _controller.enabled = true;
            _horizontal = _dash = Forced = Vector3.zero;
            _vertical = _dashTimer = 0f;
        }

        public void Push(Vector3 push)
        {
            _horizontal += new Vector3(push.x, 0f, push.z);
            _vertical = Mathf.Max(_vertical, push.y);
        }

        /// <returns>Verdadeiro no quadro em que a esquiva começa.</returns>
        public bool Simulate(in Comando cmd, Ficha f, float scale, float dt)
        {
            Quaternion turn = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Vector3 wish = turn * new Vector3(cmd.Move.x, 0f, cmd.Move.y);
            bool grounded = _controller.isGrounded, dashed = false;
            if (grounded && _vertical < 0f) { _vertical = -3f; _jumpsLeft = f.Jumps; }
            _coyote = grounded ? 0.12f : _coyote - dt;
            _jumpBuffer = cmd.Jump ? 0.13f : _jumpBuffer - dt;
            if (_jumpBuffer > 0f && (_coyote > 0f || _jumpsLeft > 1 && cmd.Jump))
            {
                if (_coyote <= 0f) _jumpsLeft--;
                _vertical = Mathf.Sqrt(2f * Gravity * JumpHeight);
                _jumpBuffer = _coyote = 0f;
            }

            DashCharge = Mathf.Min(f.Dashes, DashCharge + dt / (DashCooldown * f.Cooldown));
            if (cmd.Dash && DashCharge >= 1f && _dashTimer <= 0f && Forced == Vector3.zero)
            {
                DashCharge -= 1f;
                _dashTimer = DashSeconds;
                _dash = (wish.sqrMagnitude > 0.05f ? wish.normalized : turn * Vector3.forward) * DashSpeed;
                _vertical = Mathf.Max(_vertical, 0f);
                dashed = true;
            }

            float speed = WalkSpeed * f.Speed * scale;
            float rate = !grounded ? AirAcceleration : wish.sqrMagnitude > 0.01f ? Acceleration : Braking;
            _horizontal = Vector3.MoveTowards(_horizontal, wish * speed, rate * dt);
            Vector3 move = _horizontal;
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                move = _dash;
                if (_dashTimer <= 0f) { _horizontal = Vector3.ClampMagnitude(_dash, speed); _dash = Vector3.zero; }
            }
            if (Forced != Vector3.zero) move = Forced;

            _vertical -= Gravity * dt * (_dashTimer > 0f ? 0.2f : 1f);
            float falling = -_vertical, before = transform.position.y;
            CollisionFlags hit = _controller.Move((move + Vector3.up * _vertical) * dt);
            if ((hit & CollisionFlags.Above) != 0 && _vertical > 0f) _vertical = 0f;

            grounded = _controller.isGrounded;
            if (grounded && !_wasGrounded && falling > 3f) _dipVelocity = Mathf.Min(falling * 0.35f, 4f);
            else if (grounded && _wasGrounded)
            {
                float rise = transform.position.y - before;
                if (Mathf.Abs(rise) > 0.03f + Speed * dt * 1.1f) _stepLag = Mathf.Clamp(_stepLag - rise, -0.35f, 0.25f);
            }
            _wasGrounded = grounded;
            _dip = Mathf.SmoothDamp(_dip, 0f, ref _dipVelocity, 0.08f, Mathf.Infinity, dt);
            _stepLag *= Mathf.Exp(-13f * dt);
            return dashed;
        }

        /// <returns>Verdadeiro quando o pé bate no chão.</returns>
        public bool Footstep(float dt)
        {
            if (!Grounded || Speed < 1f) return false;
            _step += Speed * dt;
            if (_step < 2.5f) return false;
            _step = 0f;
            return true;
        }
    }
}
