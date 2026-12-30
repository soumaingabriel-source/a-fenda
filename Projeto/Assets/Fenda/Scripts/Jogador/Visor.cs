using UnityEngine;

namespace Fenda
{
    /// <summary>A arma na tela do dono: posição, balanço, coice, recarga, golpes e parada no acerto. Ideias do WeaponView do Exile.</summary>
    public sealed class Visor
    {
        struct Pega { public Vector3 Pos, Rot; public Pega(float x, float y, float z, float rx, float ry, float rz) { Pos = new Vector3(x, y, z); Rot = new Vector3(rx, ry, rz); } }

        readonly Jogador _p;
        readonly Transform _root;
        Vector2 _lag, _last;
        float _bob, _kickRight, _kickLeft, _freeze, _equip, _bowUp;
        Vector3 _rightPos, _leftPos;
        Quaternion _rightRot = Quaternion.identity, _leftRot = Quaternion.identity;

        public ModeloArma M { get; private set; }

        // O que a arma pede a cada quadro.
        public int Swing = -1; public float SwingT, ChargeT, ReloadT, BlockT, DrawT, AimT, BashT;
        public bool HasArrow = true;

        // Espada: começo e fim de cada golpe.
        static readonly Pega Rest = new Pega(0.33f, -0.3f, 0.5f, -58f, -14f, 12f);
        static readonly Pega[] From = { new Pega(0.5f, -0.02f, 0.42f, -25f, 75f, -75f), new Pega(-0.42f, -0.05f, 0.45f, -20f, -78f, 80f), new Pega(0.14f, 0.2f, 0.36f, -118f, 5f, 0f), new Pega(0.55f, 0.08f, 0.3f, -40f, 110f, -60f) };
        static readonly Pega[] To = { new Pega(-0.42f, -0.24f, 0.5f, 12f, -85f, -100f), new Pega(0.5f, -0.2f, 0.5f, 10f, 82f, 100f), new Pega(0.02f, -0.42f, 0.62f, 62f, -4f, 0f), new Pega(-0.6f, -0.3f, 0.55f, 18f, -125f, -110f) };
        static readonly Pega ChargePose = new Pega(0.5f, 0f, 0.26f, -70f, 60f, -40f);

        public Visor(Jogador p, Transform eye)
        {
            _p = p;
            _root = Kit.Group(eye, "ArmaNaTela");
        }

        public void Rebuild()
        {
            if (M != null) Object.Destroy(M.Root.gameObject);
            Ficha f = _p.Ficha;
            M = _p.Classe == Classe.Nenhuma ? null : ModeloArma.Montar(_root, _p.Classe, f.Path, f.Level, true);
            _equip = 1f;
            Swing = -1;
        }

        public void Kick(float amount, bool left = false)
        {
            if (left) _kickLeft = Mathf.Min(1.3f, _kickLeft + amount); else _kickRight = Mathf.Min(1.3f, _kickRight + amount);
        }

        /// <summary>Parada curtíssima no acerto da espada.</summary>
        public void Freeze(float seconds) => _freeze = seconds;
        public bool Frozen => _freeze > 0f;

        public void Tick(float dt)
        {
            bool show = _p.Vivo && M != null;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;
            _freeze -= dt;
            _equip = Mathf.MoveTowards(_equip, 0f, dt * 3.2f);
            _kickRight *= Mathf.Exp(-13f * dt);
            _kickLeft *= Mathf.Exp(-13f * dt);

            var view = new Vector2(_p.Yaw, _p.Pitch);
            _lag = Vector2.ClampMagnitude((_lag - new Vector2(Mathf.DeltaAngle(_last.x, view.x), Mathf.DeltaAngle(_last.y, view.y)) * 0.18f) * Mathf.Exp(-13f * dt), 5f);
            _last = view;
            _bob += _p.Move.Speed * dt * 1.35f;
            float bob = _p.Move.Grounded ? Mathf.Clamp01(_p.Move.Speed / 6f) * 0.014f * (1f - AimT * 0.85f) : 0f;
            float step = Mathf.Sin(_bob);
            _root.localPosition = new Vector3(Mathf.Cos(_bob) * bob, step * step * bob - _p.Move.Dip * 0.4f - _equip * _equip * 0.45f + Mathf.Sin(Time.time * 1.8f) * 0.002f, 0f);
            _root.localRotation = Quaternion.Euler(-_lag.y, _lag.x, _lag.x * 0.5f);

            switch (_p.Classe)
            {
                case Classe.Pistoleiro when _p.Ficha.ArmaNova: case Classe.Soldado when _p.Ficha.ArmaNova: Rifle(dt); break;
                case Classe.Cavaleiro when _p.Ficha.ArmaNova: Spear(dt); break;
                case Classe.Cacadora when _p.Ficha.ArmaNova: Knives(dt); break;
                case Classe.Pistoleiro: Guns(dt); break;
                case Classe.Soldado: Rifle(dt); break;
                case Classe.Cavaleiro: Sword(dt); break;
                case Classe.Cacadora: Bow(dt); break;
            }
            M.Idle();
        }

        void Set(Transform t, ref Vector3 pos, ref Quaternion rot, Vector3 toPos, Quaternion toRot, float speed, float dt)
        {
            float k = speed <= 0f ? 1f : 1f - Mathf.Exp(-speed * dt);
            pos = Vector3.Lerp(pos, toPos, k);
            rot = Quaternion.Slerp(rot, toRot, k);
            t.SetLocalPositionAndRotation(pos, rot);
        }

        void Guns(float dt)
        {
            float reload = Mathf.Sin(Mathf.Clamp01(ReloadT) * Mathf.PI);
            bool dual = M.Muzzle2 != null;
            Vector3 right = new Vector3(dual ? 0.25f : 0.2f, -0.2f, 0.42f) + new Vector3(0f, -0.08f * reload, -_kickRight * 0.09f);
            Set(M.Right, ref _rightPos, ref _rightRot, right, Quaternion.Euler(-_kickRight * 24f - reload * 48f, -2f, reload * 28f), 30f, dt);
            if (dual) Set(M.Left, ref _leftPos, ref _leftRot, new Vector3(-0.25f, -0.2f - 0.08f * reload, 0.42f - _kickLeft * 0.09f), Quaternion.Euler(-_kickLeft * 24f - reload * 48f, 2f, -reload * 28f), 30f, dt);
            float turn = ReloadT > 0f ? ReloadT * 1080f : 0f;
            if (M.Drum != null) M.Drum.localRotation = Quaternion.Slerp(M.Drum.localRotation, Quaternion.Euler(0f, 0f, _drum * 60f + turn), 1f - Mathf.Exp(-24f * dt));
            if (M.Drum2 != null) M.Drum2.localRotation = M.Drum.localRotation;
        }

        int _drum;
        public void TurnDrum() => _drum = (_drum + 1) % 6;

        void Rifle(float dt)
        {
            float reload = Mathf.Sin(Mathf.Clamp01(ReloadT) * Mathf.PI);
            var hip = new Vector3(0.19f, -0.2f, 0.4f);
            var aim = new Vector3(0f, -0.105f, 0.32f);
            Vector3 pos = Vector3.Lerp(hip, aim, AimT) + new Vector3(0f, -0.07f * reload, -_kickRight * 0.055f);
            Set(M.Right, ref _rightPos, ref _rightRot, pos, Quaternion.Euler(-_kickRight * Mathf.Lerp(4f, 1f, AimT) + reload * 14f, 0f, reload * 26f), 32f, dt);
        }

        void Sword(float dt)
        {
            Vector3 pos = Rest.Pos;
            Quaternion rot = Quaternion.Euler(Rest.Rot);
            float speed = 14f;
            if (Swing >= 0)
            {
                // Sai rápido, passa pelo alvo e desacelera no fim.
                float t = Mathf.Clamp01(SwingT), k = t < 0.22f ? 0f : 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 0.22f) / 0.4f), 3f);
                Pega a = From[Swing], b = To[Swing];
                pos = Vector3.Lerp(a.Pos, b.Pos, k) + Vector3.forward * Mathf.Sin(k * Mathf.PI) * 0.22f;
                rot = Quaternion.Slerp(Quaternion.Euler(a.Rot), Quaternion.Euler(b.Rot), k);
                if (Mathf.Abs(Mathf.DeltaAngle(a.Rot.y, b.Rot.y)) > 150f)
                {
                    Quaternion mid = Quaternion.Euler(-8f, 0f, a.Rot.z);
                    rot = k < 0.5f ? Quaternion.Slerp(Quaternion.Euler(a.Rot), mid, k * 2f) : Quaternion.Slerp(mid, Quaternion.Euler(b.Rot), k * 2f - 1f);
                }
                speed = t < 0.22f ? 30f : 60f;
            }
            else if (ChargeT > 0f)
            {
                pos = ChargePose.Pos + Random.insideUnitSphere * ChargeT * 0.006f;
                rot = Quaternion.Euler(ChargePose.Rot);
                speed = 11f;
            }
            if (!Frozen) Set(M.Right, ref _rightPos, ref _rightRot, pos, rot, speed, dt);
            Shield(dt);
        }

        void Shield(float dt)
        {
            float up = Mathf.Max(BlockT, BashT);
            Vector3 low = new Vector3(-0.42f, -0.4f, 0.5f), high = new Vector3(-0.06f, -0.13f, 0.5f + BashT * 0.18f);
            Set(M.Left, ref _leftPos, ref _leftRot, Vector3.Lerp(low, high, up) - Vector3.forward * _kickLeft * 0.14f, Quaternion.Slerp(Quaternion.Euler(12f, -28f, 10f), Quaternion.Euler(-4f, 4f, 0f), up), 24f, dt);
            if (M.Dome != null) M.Dome.gameObject.SetActive(BlockT > 0.5f);
        }

        void Spear(float dt)
        {
            var pos = new Vector3(0.3f, -0.27f, 0.3f);
            Quaternion rot = Quaternion.Euler(-5f, -5f, 0f);
            float speed = 15f;
            if (Swing >= 0)
            {
                // Puxa um dedo para trás, estica de uma vez e recolhe.
                float t = Mathf.Clamp01(SwingT), k = t < 0.18f ? -t * 0.6f : t < 0.4f ? Mathf.Lerp(-0.1f, 1f, (t - 0.18f) / 0.22f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f);
                pos = Vector3.Lerp(pos, new Vector3(0.1f, -0.17f, 1.05f), Mathf.Max(0f, k)) + Vector3.forward * Mathf.Min(0f, k);
                rot = Quaternion.Euler(-3f, -3f, 0f);
                speed = 55f;
            }
            else if (ChargeT > 0f)
            {
                pos = new Vector3(0.34f, 0.02f, 0.02f - ChargeT * 0.22f) + Random.insideUnitSphere * ChargeT * 0.004f;
                rot = Quaternion.Euler(0f, -4f, 0f);
                speed = 12f;
            }
            if (M.Right.gameObject.activeSelf != HasArrow) M.Right.gameObject.SetActive(HasArrow);
            if (!Frozen) Set(M.Right, ref _rightPos, ref _rightRot, pos, rot, speed, dt);
            Shield(dt);
        }

        void Knives(float dt)
        {
            // A mão que acabou de jogar aparece esticada e volta.
            Set(M.Right, ref _rightPos, ref _rightRot, new Vector3(0.27f, -0.2f + _kickRight * 0.05f, 0.42f + _kickRight * 0.2f), Quaternion.Euler(-24f + _kickRight * 50f, -8f, 14f), 40f, dt);
            Set(M.Left, ref _leftPos, ref _leftRot, new Vector3(-0.27f, -0.2f + _kickLeft * 0.05f, 0.42f + _kickLeft * 0.2f), Quaternion.Euler(-24f + _kickLeft * 50f, 8f, -14f), 40f, dt);
        }

        void Bow(float dt)
        {
            _bowUp = Mathf.MoveTowards(_bowUp, DrawT > 0.02f ? 1f : 0f, dt * 7f);
            Vector3 pos = Vector3.Lerp(new Vector3(-0.2f, -0.24f, 0.6f), new Vector3(-0.05f, -0.1f, 0.62f), _bowUp) + Vector3.forward * _kickRight * 0.07f + (DrawT > 0.97f ? Random.insideUnitSphere * 0.0025f : Vector3.zero);
            Set(M.Left, ref _leftPos, ref _leftRot, pos, Quaternion.Euler(-_kickRight * 5f, 0f, Mathf.Lerp(-32f, -14f, _bowUp)), 26f, dt);
            M.PullBow(DrawT);
            if (M.Arrow.gameObject.activeSelf != HasArrow) M.Arrow.gameObject.SetActive(HasArrow);
        }
    }
}
