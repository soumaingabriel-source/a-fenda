using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Tatu de lataria: anda de quatro e vira uma roda de moer gente.</summary>
    sealed class CorpoTatu : CorpoMaquina
    {
        readonly Transform _walk, _ball, _head, _tail;
        readonly Transform[] _legs = new Transform[4];
        float _wind = -1f, _windTime = 1f, _dizzy;
        bool _roll;

        public CorpoTatu(Inimigo e) : base(e)
        {
            Material shell = Mats.Var("ermo_lata", new Color(1f, 0.82f, 0.62f), 1.1f), edge = Mats.Var("arma_metal", new Color(0.9f, 0.6f, 0.35f), 1.4f), belly = Mats.Glow(new Color(1f, 0.4f, 0.1f), 1.6f);
            _walk = Kit.Group(Root, "Andando", Vector3.up * 0.62f);
            for (int i = 0; i < 5; i++) { float k = Mathf.Sin((i + 0.8f) / 5.6f * Mathf.PI); Kit.Tube(_walk, new Vector3(0f, 0.02f, 0.62f - i * 0.31f), 0.3f + k * 0.42f, 0.34f, i % 2 == 0 ? shell : edge, new Vector3(90f, 0f, 0f), i < 2 ? 1.12f : 0.9f, 12, "Casca"); }
            Kit.Ball(_walk, new Vector3(0f, -0.2f, 0f), new Vector3(0.8f, 0.5f, 1.1f), belly);
            for (int i = 0; i < 4; i++) Kit.Tube(_walk, new Vector3(0f, 0.72f, 0.42f - i * 0.28f), 0.09f, 0.3f, Steel, new Vector3(-14f, 0f, 0f), 0.05f, 6, "Espinho");
            _head = Kit.Group(_walk, "Cabeca", new Vector3(0f, -0.08f, 0.8f));
            Kit.Tube(_head, new Vector3(0f, 0f, 0.16f), 0.21f, 0.5f, shell, new Vector3(90f, 0f, 0f), 0.35f, 10);
            foreach (int s in new[] { -1, 1 }) { Kit.Ball(_head, new Vector3(s * 0.13f, 0.12f, 0.12f), 0.11f, Mats.Glow(new Color(1f, 0.8f, 0.2f), 4f)); Kit.Tube(_head, new Vector3(s * 0.14f, 0.28f, -0.06f), 0.06f, 0.26f, edge, new Vector3(-20f, 0f, s * -18f), 0.4f, 8); }
            _tail = Kit.Group(_walk, "Rabo", new Vector3(0f, -0.05f, -0.75f));
            Kit.Tube(_tail, new Vector3(0f, 0f, -0.35f), 0.13f, 0.75f, edge, new Vector3(-90f, 0f, 0f), 0.15f, 8);
            for (int i = 0; i < 4; i++) { _legs[i] = Kit.Group(Root, "Perna", new Vector3(i % 2 == 0 ? -0.4f : 0.4f, 0.45f, i < 2 ? 0.4f : -0.42f)); Kit.Box(_legs[i], Vector3.down * 0.2f, new Vector3(0.17f, 0.46f, 0.19f), Dark); Kit.Box(_legs[i], new Vector3(0f, -0.4f, 0.08f), new Vector3(0.22f, 0.1f, 0.32f), Steel); }
            _ball = Kit.Group(Root, "Roda", Vector3.up * 0.72f);
            Kit.Tube(_ball, Vector3.zero, 0.72f, 0.5f, shell, new Vector3(0f, 0f, 90f), 1f, 14);
            foreach (int s in new[] { -1, 1 }) { Kit.Tube(_ball, Vector3.right * s * 0.36f, 0.72f, 0.24f, edge, new Vector3(0f, 0f, s * -90f), 0.6f, 14); Kit.Ball(_ball, Vector3.right * s * 0.44f, 0.5f, belly); }
            for (int i = 0; i < 8; i++) Kit.Tube(_ball, Quaternion.Euler(i * 45f, 0f, 0f) * Vector3.up * 0.76f, 0.1f, 0.26f, Steel, new Vector3(i * 45f, 0f, 0f), 0.05f, 6, "Espinho");
            Ready();
            _ball.gameObject.SetActive(false);
            Zone(e.transform, Vector3.up * 0.7f, 0.78f, false);
        }

        protected override void Animate(float dt)
        {
            bool curled = _roll || _wind >= 0f;
            if (_wind >= 0f) { _wind += dt; if (_wind > _windTime) { _wind = -1f; _roll = true; Som(ProceduralAudio.Dash(), 0.8f, 45f, 0.6f); } }
            if (_walk.gameObject.activeSelf == curled) { _walk.gameObject.SetActive(!curled); _ball.gameObject.SetActive(curled); foreach (Transform l in _legs) l.gameObject.SetActive(!curled); }
            if (curled)
            {
                _ball.Rotate(Vector3.right, (_roll ? 1500f : 300f + 1100f * _wind / _windTime) * dt, Space.Self);
                _ball.localPosition = Vector3.up * (0.72f + Random.value * 0.05f);
                if (Random.value < dt * 40f) { Fx.Dust(E.transform.position, -E.transform.forward + Vector3.up * 0.5f, new Color(0.85f, 0.65f, 0.45f, 0.6f), 1, 1.2f, 2f); Fx.Sparks(E.transform.position + Vector3.up * 0.1f, -E.transform.forward + Vector3.up, Fx.Gold, 2, 0.6f); }
                return;
            }
            _dizzy = Mathf.MoveTowards(_dizzy, 0f, dt);
            // Tonto: cai de costas e mostra a barriga acesa.
            Quaternion want = _dizzy > 0.25f ? Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 5f, 0f, 172f + Mathf.Sin(Time.time * 7f) * 6f) : Quaternion.Euler(Mathf.Sin(Phase * 4f) * 3f, 0f, Mathf.Sin(Phase * 2f) * 5f);
            _walk.localRotation = Quaternion.Slerp(_walk.localRotation, want, 1f - Mathf.Exp(-12f * dt));
            for (int i = 0; i < 4; i++) _legs[i].localRotation = Quaternion.Euler(_dizzy > 0.25f ? 150f + Mathf.Sin(Time.time * 22f + i * 2f) * 30f : Mathf.Sin(Phase * 4f + (i == 0 || i == 3 ? 0f : Mathf.PI)) * 34f * Mathf.Clamp01(Speed / 2f), 0f, 0f);
            _tail.localRotation = Quaternion.Euler(12f, Mathf.Sin(Time.time * 5f) * 22f, 0f);
            _head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 3f) * 8f, 0f, 0f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato == Fenda.Ato.Rola) { _wind = 0f; _windTime = seconds; Fx.WarnLane(a, b, 2.2f, 20f, seconds); Som(ProceduralAudio.WarnMelee(), 0.7f, 40f, 0.7f); }
            else if (ato == Fenda.Ato.Pousa)
            {
                _roll = false; _wind = -1f;
                if (b == Vector3.zero) return;
                _dizzy = seconds;
                Fx.Sparks(E.Centro, -b, Fx.Gold, 24, 1.4f); Fx.ShakeAt(a, 0.5f, 18f);
                Som(ProceduralAudio.Clang(), 0.9f, 50f, 0.6f);
            }
        }
    }

    /// <summary>Uma galinha com um cinto de dinamite. O deserto faz isso com as pessoas.</summary>
    sealed class CorpoGalinha : CorpoBomba
    {
        readonly Transform _body, _neck, _wingL, _wingR, _legL, _legR;

        public CorpoGalinha(Inimigo e) : base(e)
        {
            Material feather = Mats.Flat(new Color(0.96f, 0.92f, 0.84f)), brown = Mats.Flat(new Color(0.72f, 0.42f, 0.22f)), beak = Mats.Flat(new Color(1f, 0.65f, 0.12f)), red = Mats.Flat(new Color(0.9f, 0.1f, 0.12f));
            _body = Kit.Group(Root, "Galinha", Vector3.up * 0.62f);
            Kit.Ball(_body, Vector3.zero, new Vector3(0.62f, 0.58f, 0.8f), feather);
            for (int i = 0; i < 5; i++) Kit.Box(_body, new Vector3((i - 2) * 0.07f, 0.26f, -0.42f), new Vector3(0.09f, 0.42f, 0.05f), i % 2 == 0 ? brown : feather, new Vector3(-34f, 0f, (i - 2) * -9f));
            Transform Wing(int s) { Transform w = Kit.Group(_body, "Asa", new Vector3(s * 0.3f, 0.12f, 0.02f)); Kit.Ball(w, new Vector3(s * 0.04f, -0.14f, -0.04f), new Vector3(0.12f, 0.36f, 0.5f), brown); return w; }
            _wingL = Wing(-1); _wingR = Wing(1);
            _neck = Kit.Group(_body, "Pescoco", new Vector3(0f, 0.2f, 0.3f));
            Kit.Tube(_neck, new Vector3(0f, 0.12f, 0.04f), 0.15f, 0.36f, feather, new Vector3(12f, 0f, 0f), 0.7f, 10); Kit.Ball(_neck, new Vector3(0f, 0.34f, 0.09f), 0.3f, feather);
            Kit.Tube(_neck, new Vector3(0f, 0.32f, 0.28f), 0.07f, 0.18f, beak, new Vector3(90f, 0f, 0f), 0.1f, 6); Kit.Ball(_neck, new Vector3(0f, 0.22f, 0.24f), new Vector3(0.07f, 0.14f, 0.07f), red);
            for (int i = 0; i < 3; i++) Kit.Ball(_neck, new Vector3(0f, 0.5f, 0.17f - i * 0.09f), new Vector3(0.05f, 0.14f, 0.1f), red);
            foreach (int s in new[] { -1, 1 }) { Kit.Ball(_neck, new Vector3(s * 0.11f, 0.38f, 0.18f), 0.1f, Mats.Glow(new Color(1f, 0.95f, 0.8f), 1.5f)); Kit.Ball(_neck, new Vector3(s * 0.14f, 0.38f, 0.21f), 0.04f, Mats.Flat(Color.black)); Kit.Box(_neck, new Vector3(s * 0.12f, 0.45f, 0.19f), new Vector3(0.14f, 0.035f, 0.05f), brown, new Vector3(0f, 0f, s * 24f)); }
            // O colete.
            Kit.Tube(_body, new Vector3(0f, 0f, 0.02f), 0.335f, 0.16f, Mats.Var("arma_couro", Color.white, 2f), new Vector3(90f, 0f, 0f), 1f, 12);
            for (int i = 0; i < 6; i++) { float a = -75f + i * 30f; Vector3 d = Quaternion.Euler(0f, 0f, -a) * Vector3.up; Kit.Tube(_body, d * 0.36f + Vector3.forward * 0.02f, 0.06f, 0.34f, red, new Vector3(90f, 0f, 0f), 1f, 8); }
            Fuse = Kit.Group(_body, "Pavio", new Vector3(0f, 0.44f, -0.12f)); Kit.Ball(Fuse, Vector3.zero, 0.08f, Mats.Glow(new Color(1f, 0.6f, 0.15f), 5f));
            Transform Leg(int s) { Transform l = Kit.Group(Root, "Perna", new Vector3(s * 0.13f, 0.4f, 0f)); Kit.Tube(l, Vector3.down * 0.18f, 0.03f, 0.36f, beak, default, 1f, 6); foreach (int k in new[] { -1, 0, 1 }) Kit.Box(l, new Vector3(k * 0.06f, -0.37f, 0.08f), new Vector3(0.035f, 0.035f, 0.2f), beak, new Vector3(0f, k * 28f, 0f)); return l; }
            _legL = Leg(-1); _legR = Leg(1);
            Ready();
            Zone(e.transform, Vector3.up * 0.7f, 0.5f, false);
        }

        protected override void Animate(float dt)
        {
            float run = Mathf.Sin(Phase * 4.2f), go = Mathf.Clamp01(Speed / 3f);
            _legL.localRotation = Quaternion.Euler(run * 55f * go, 0f, 0f); _legR.localRotation = Quaternion.Euler(-run * 55f * go, 0f, 0f);
            _wingL.localRotation = Quaternion.Euler(0f, 0f, -(20f + Mathf.Abs(Mathf.Sin(Time.time * 26f)) * 60f) * go); _wingR.localRotation = Quaternion.Euler(0f, 0f, (20f + Mathf.Abs(Mathf.Sin(Time.time * 26f)) * 60f) * go);
            _neck.localRotation = Quaternion.Euler(Mathf.Sin(Phase * 8.4f) * 20f * go + 6f, Mathf.Sin(Time.time * 2f) * 20f * (1f - go), 0f);
            _body.localPosition = Vector3.up * (0.62f + Mathf.Abs(run) * 0.09f * go);
            if (Random.value < dt * 14f) Fx.Sparks(Fuse.position, Vector3.up, Fx.Gold, 1, 0.5f);
            if (Random.value < dt * 0.35f) Som(ProceduralAudio.Cluck(), 0.5f, 30f, Random.Range(0.9f, 1.25f));
            Pisca(dt);
        }

        public override void Morrer(Vector3 push, float amount) { Fx.Chips(E.Centro, Vector3.up, new Color(0.96f, 0.92f, 0.84f), 34, 0.09f, 1.2f); base.Morrer(push, amount); }
    }

    /// <summary>Três carrancas empilhadas que não se falam. Protegem e apressam quem está perto.</summary>
    sealed class CorpoTotem : CorpoSuporte
    {
        readonly Transform[] _faces = new Transform[3];
        readonly Transform _wings;

        public CorpoTotem(Inimigo e) : base(e)
        {
            Tint = new Color(1f, 0.6f, 0.15f);
            Color[] paint = { new Color(1f, 0.5f, 0.35f), new Color(0.45f, 0.85f, 0.8f), new Color(1f, 0.85f, 0.45f) };
            Material dark = Mats.Flat(new Color(0.06f, 0.04f, 0.04f)), glow = Mats.Glow(Tint, 4f);
            for (int i = 0; i < 3; i++)
            {
                Transform f = _faces[i] = Kit.Group(Root, "Carranca", Vector3.up * (0.5f + i * 0.64f));
                Material wood = Mats.Var("castelo_madeira", paint[i], 1.3f);
                float w = 0.44f - i * 0.05f;
                Kit.Tube(f, Vector3.zero, w, 0.6f, wood, default, 0.92f, 10); Kit.Box(f, new Vector3(0f, 0.16f, w * 0.9f), new Vector3(w * 1.5f, 0.1f, 0.14f), wood);
                foreach (int s in new[] { -1, 1 }) { Kit.Ball(f, new Vector3(s * w * 0.42f, 0.05f, w * 0.88f), 0.15f, glow); Kit.Tube(f, new Vector3(s * (w + 0.06f), 0.1f, 0f), 0.1f, 0.3f, wood, new Vector3(0f, 0f, s * -60f), 0.1f, 6); }
                Kit.Tube(f, new Vector3(0f, -0.02f, w + 0.06f), 0.06f, 0.24f, wood, new Vector3(100f, 0f, 0f), 0.4f, 6);
                Kit.Box(f, new Vector3(0f, -0.18f, w * 0.9f), new Vector3(w * 1.1f, 0.13f, 0.08f), dark); for (int k = -2; k <= 2; k++) Kit.Box(f, new Vector3(k * w * 0.2f, -0.18f + (k % 2 == 0 ? 0.03f : -0.03f), w * 0.9f + 0.03f), new Vector3(0.05f, 0.07f, 0.05f), Mats.Flat(new Color(0.95f, 0.9f, 0.8f)));
            }
            _wings = Kit.Group(_faces[2], "Asas", new Vector3(0f, 0.1f, -0.1f));
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Kit.Box(_wings, new Vector3(s * (0.45f + i * 0.2f), 0.06f + i * 0.09f, 0f), new Vector3(0.24f, 0.5f - i * 0.07f, 0.05f), Mats.Var("castelo_madeira", paint[i % 3], 1.3f), new Vector3(0f, 0f, s * -(12f + i * 9f)));
            Core = Kit.Ball(_faces[2], Vector3.up * 0.55f, 0.28f, glow);
            Ready();
            Zone(e.transform, Vector3.up * 1f, 0.46f, false, 1.9f);
            Zone(_faces[2], new Vector3(0f, 0.05f, 0.1f), 0.42f, true);
        }

        protected override void Animate(float dt)
        {
            float t = Time.time + E.NetworkObjectId;
            for (int i = 0; i < 3; i++)
            {
                _faces[i].localPosition = new Vector3(Mathf.Sin(t * 3f + i) * 0.03f, 0.5f + i * 0.64f + Mathf.Abs(Mathf.Sin(Phase * 2.6f + i * 0.5f)) * 0.14f, 0f);
                _faces[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 1.1f + i * 2f) * 26f * (Aim > 0f ? 0f : 1f), Mathf.Sin(Phase * 2.6f + i) * 7f);
            }
            _wings.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 4f) * 6f);
            Core.localScale = Vector3.one * (Aim > 0f ? 0.46f : 0.26f + Mathf.Sin(t * 5f) * 0.04f);
            Fios(dt);
        }
    }

    /// <summary>Um escorpião do tamanho de um caminhão, montado com restos de caminhão.</summary>
    sealed class CorpoEscorpiao : CorpoMaquina
    {
        readonly Transform _hull, _clawL, _clawR, _jawL, _jawR;
        readonly Transform[] _legs = new Transform[8], _tail = new Transform[7];
        readonly Transform _tip;
        float _sting = -1f, _stingTime = 1f, _claw = -1f, _clawTime = 1f, _spit, _depth, _depthGoal, _depthSpeed = 1f, _dust;
        Vector3 _stingAt;

        public CorpoEscorpiao(Inimigo e) : base(e)
        {
            Material shell = Mats.Var("ermo_lata", new Color(1f, 0.7f, 0.45f), 0.6f), plate = Plate(new Color(0.85f, 0.4f, 0.22f)), bone = Mats.Var("arma_couro", new Color(1.4f, 1.2f, 0.95f), 1f, 0.4f), acid = Neon(new Color(0.7f, 1f, 0.2f), 3.4f);
            _hull = Kit.Group(Root, "Casco", Vector3.up * 1.5f);
            for (int i = 0; i < 5; i++) { float k = 1f - Mathf.Abs(i - 1.6f) * 0.2f; Kit.Tube(_hull, new Vector3(0f, 0.05f * i, 1.5f - i * 0.78f), 1.35f * k, 0.95f, i % 2 == 0 ? shell : plate, new Vector3(90f, 0f, 0f), 0.9f, 14, "Placa"); Kit.Tube(_hull, new Vector3(0f, 1.2f * k, 1.4f - i * 0.78f), 0.16f, 0.5f, bone, new Vector3(-24f, 0f, 0f), 0.05f, 6, "Espinho"); }
            // Cabeça baixa com quatro olhos ácidos e presas.
            Transform head = Kit.Group(_hull, "Cabeca", new Vector3(0f, -0.05f, 2.1f));
            Kit.Ball(head, Vector3.zero, new Vector3(1.9f, 1.1f, 1.5f), plate); Kit.Box(head, new Vector3(0f, 0.32f, 0.3f), new Vector3(1.6f, 0.2f, 1f), shell, new Vector3(16f, 0f, 0f));
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Ball(head, new Vector3(s * 0.38f, 0.16f, 0.66f), 0.36f, acid); Kit.Ball(head, new Vector3(s * 0.74f, 0.2f, 0.4f), 0.24f, acid);
                Kit.Tube(head, new Vector3(s * 0.3f, -0.42f, 0.8f), 0.13f, 0.6f, bone, new Vector3(130f, 0f, s * 20f), 0.05f, 6);
                Alvo eye = Zone(head, new Vector3(s * 0.45f, 0.16f, 0.55f), 0.42f, true); eye.Alcance = 0.42f;
            }
            Transform Claw(int s, out Transform jaw)
            {
                Transform c = Kit.Group(_hull, "Pinca", new Vector3(s * 1.2f, -0.1f, 1.7f));
                Kit.Tube(c, new Vector3(s * 0.5f, 0f, 0.4f), 0.3f, 1.3f, Dark, new Vector3(90f, s * 42f, 0f), 0.9f, 10); Kit.Ball(c, new Vector3(s * 0.95f, 0f, 0.95f), 0.75f, Steel);
                Kit.Ball(c, new Vector3(s * 0.85f, 0.05f, 1.9f), new Vector3(1.05f, 0.8f, 1.6f), shell);
                Kit.Blade(c, new Vector3(s * 1.15f, 0f, 2.45f), 0.55f, 0.4f, 1.7f, plate, new Vector3(0f, -s * 10f, 0f));
                jaw = Kit.Group(c, "Dedo", new Vector3(s * 0.55f, 0f, 2.35f)); Kit.Blade(jaw, Vector3.zero, 0.42f, 0.34f, 1.5f, bone, new Vector3(0f, s * 6f, 0f));
                Zone(c, new Vector3(s * 0.9f, 0f, 2.2f), 0.85f, false);
                return c;
            }
            _clawL = Claw(-1, out _jawL); _clawR = Claw(1, out _jawR);
            for (int i = 0; i < 8; i++)
            {
                int s = i % 2 == 0 ? -1 : 1;
                Transform l = _legs[i] = Kit.Group(_hull, "Perna", new Vector3(s * 1f, -0.15f, 0.9f - i / 2 * 0.75f), new Vector3(0f, s * (62f + i / 2 * 18f), 0f));
                Kit.Tube(l, new Vector3(0f, 0.3f, 0.8f), 0.17f, 1.7f, plate, new Vector3(68f, 0f, 0f), 0.75f, 8); Kit.Ball(l, new Vector3(0f, 0.6f, 1.55f), 0.42f, Steel); Kit.Tube(l, new Vector3(0f, -0.4f, 2.05f), 0.15f, 2.2f, shell, new Vector3(153f, 0f, 0f), 0.1f, 8);
            }
            Transform from = Kit.Group(_hull, "Cauda", new Vector3(0f, 0.3f, -2f));
            for (int i = 0; i < 7; i++)
            {
                _tail[i] = i == 0 ? from : Kit.Group(_tail[i - 1], "Gomo", new Vector3(0f, 0f, -0.95f));
                Kit.Tube(_tail[i], new Vector3(0f, 0f, -0.45f), 0.46f - i * 0.035f, 0.95f, i % 2 == 0 ? shell : plate, new Vector3(-90f, 0f, 0f), 0.86f, 10);
                Kit.Ball(_tail[i], Vector3.zero, 0.66f - i * 0.05f, Dark);
                if (i % 2 == 1) Zone(_tail[i], Vector3.back * 0.4f, 0.55f, false);
            }
            _tip = Kit.Group(_tail[6], "Ferrao", new Vector3(0f, 0f, -1f));
            Kit.Ball(_tip, Vector3.zero, 1.05f, acid); Kit.Tube(_tip, new Vector3(0f, -0.35f, -0.6f), 0.22f, 1.4f, bone, new Vector3(-125f, 0f, 0f), 0.02f, 8);
            Zone(_tip, Vector3.zero, 0.85f, true);
            var light = Kit.Group(_tip, "Luz").gameObject.AddComponent<Light>(); light.color = new Color(0.7f, 1f, 0.2f); light.range = 9f; light.intensity = 26f; light.shadows = LightShadows.None;
            Zone(_hull, new Vector3(0f, 0.1f, 1f), 1.35f, false); Zone(_hull, new Vector3(0f, 0.2f, -0.9f), 1.2f, false);
            Ready();
        }

        protected override void Animate(float dt)
        {
            _depth = Mathf.MoveTowards(_depth, _depthGoal, dt * _depthSpeed);
            bool fury = E.Tem(Mal.Furia);
            float t = Time.time, gait = Mathf.Clamp01(Speed / 1.5f);
            _hull.localPosition = Vector3.up * (1.5f + Mathf.Sin(t * 2f) * 0.06f - _depth * 6.5f);
            for (int i = 0; i < 8; i++)
            {
                int s = i % 2 == 0 ? -1 : 1;
                float step = Phase * 2.4f + (i % 4 < 2 ? 0f : Mathf.PI) + i / 2;
                _legs[i].localRotation = Quaternion.Euler(-Mathf.Max(0f, Mathf.Sin(step)) * 16f * gait, s * (62f + i / 2 * 18f) + Mathf.Cos(step) * 17f * gait, 0f);
            }
            if (_claw >= 0f) { _claw += dt / _clawTime; if (_claw > 1.3f) _claw = -1f; }
            float open = _claw < 0f ? 12f + Mathf.Sin(t * 2.2f) * 8f : _claw < 0.85f ? 40f : 0f, reach = _claw < 0f ? 0f : _claw < 0.85f ? -26f * _claw : 26f;
            _clawL.localRotation = Quaternion.Slerp(_clawL.localRotation, Quaternion.Euler(Mathf.Sin(t * 1.6f) * 5f - (_claw >= 0f && _claw < 0.85f ? 26f : 0f), reach * 1.2f, 0f), dt * 14f);
            _clawR.localRotation = Quaternion.Slerp(_clawR.localRotation, Quaternion.Euler(Mathf.Cos(t * 1.6f) * 5f - (_claw >= 0f && _claw < 0.85f ? 26f : 0f), -reach * 1.2f, 0f), dt * 14f);
            _jawL.localRotation = Quaternion.Euler(0f, open, 0f); _jawR.localRotation = Quaternion.Euler(0f, -open, 0f);
            Tail(dt, t);
            if (fury && Random.value < dt * 20f) Fx.Glow(_tip.position + Random.insideUnitSphere * 0.4f, Vector3.down * 2f, new Color(0.7f, 1f, 0.2f), 0.3f, 0.6f);
            if (_depth > 0.4f && Time.time > _dust) { _dust = Time.time + 0.05f; Fx.Dust(E.transform.position + Random.insideUnitSphere * 1.4f, Vector3.up, new Color(0.9f, 0.68f, 0.45f, 0.8f), 3, 2f, 2.5f); Fx.Chips(E.transform.position, Vector3.up, new Color(0.75f, 0.5f, 0.32f), 2, 0.2f, 1.4f); }
        }

        /// <summary>A cauda em arco por cima do corpo. No ataque, estica até a marca no chão e volta.</summary>
        void Tail(float dt, float t)
        {
            float curl = 27f, first = 38f;
            if (_sting >= 0f)
            {
                _sting += dt / _stingTime;
                float k = _sting < 0.8f ? _sting / 0.8f : 1f - Mathf.Clamp01((_sting - 1f) / 0.4f);
                if (_sting < 0.8f) { curl = Mathf.Lerp(27f, 36f, k); first = Mathf.Lerp(38f, 14f, k); } else { curl = Mathf.Lerp(27f, 17f, k); first = Mathf.Lerp(38f, 74f, k); }
                if (_sting > 1.4f) _sting = -1f;
                Vector3 local = E.transform.InverseTransformPoint(_stingAt);
                _tail[0].localRotation = Quaternion.Slerp(_tail[0].localRotation, Quaternion.Euler(first, Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z)) * Mathf.Rad2Deg, -50f, 50f), 0f), dt * 18f);
            }
            else _tail[0].localRotation = Quaternion.Slerp(_tail[0].localRotation, Quaternion.Euler(first, Mathf.Sin(t * 1.3f) * 14f, 0f), dt * 6f);
            for (int i = 1; i < 7; i++) _tail[i].localRotation = Quaternion.Slerp(_tail[i].localRotation, Quaternion.Euler(curl, Mathf.Sin(t * 1.3f - i * 0.4f) * 4f, 0f), dt * 16f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            Color acid = new Color(0.65f, 1f, 0.15f);
            switch (ato)
            {
                case Fenda.Ato.Ferrao:
                    _sting = 0f; _stingTime = seconds; _stingAt = a;
                    Fx.Warn(a, b.x, seconds, acid); Som(ProceduralAudio.WarnMelee(), 0.9f, 70f, 0.7f);
                    Partida.Atual.Depois(seconds, () => { if (_tip != null && E.Vivo) { Fx.Line(_tip.position, a, new Color(0.7f, 1f, 0.3f, 0.9f), 0.5f, 0.18f); Som(ProceduralAudio.Swing(2), 1f, 60f, 0.5f); } });
                    break;
                case Fenda.Ato.Pinca: _claw = 0f; _clawTime = seconds; Fx.Warn(a, b.x, seconds); Som(ProceduralAudio.WarnHeavy(), 0.9f, 70f); Partida.Atual.Depois(seconds, () => Som(ProceduralAudio.Clang(), 0.9f, 60f, 0.5f)); break;
                case Fenda.Ato.Cuspe: Fx.Warn(a, b.x, seconds, acid); QuedaDeBomba.Criar(_tip.position, a, seconds, acid, 0.5f, true); Som(ProceduralAudio.Bubble(), 0.8f, 60f, 0.8f); break;
                case Fenda.Ato.Enterra: _depthGoal = 1f; _depthSpeed = 1f / Mathf.Max(0.1f, seconds); Fx.ShakeAt(a, 0.7f, 40f); Fx.Dust(a, Vector3.up, new Color(0.9f, 0.68f, 0.45f, 0.8f), 40, 3f, 4f); Som(ProceduralAudio.Gate(), 1f, 90f, 0.6f); break;
                case Fenda.Ato.Emerge:
                    Fx.Warn(a, b.x, seconds); Fx.ShakeAt(a, 0.8f, 30f); Som(ProceduralAudio.WarnHeavy(), 1f, 90f, 0.6f);
                    Partida.Atual.Depois(seconds - 0.1f, () => { if (_hull == null) return; _depthGoal = 0f; _depthSpeed = 5f; Fx.Dust(a, Vector3.up, new Color(0.9f, 0.68f, 0.45f, 0.9f), 60, 4f, 7f); Som(ProceduralAudio.Roar(), 1f, 90f, 0.8f); });
                    break;
                case Fenda.Ato.Urro: Som(ProceduralAudio.Roar(), 1f, 100f, 0.65f); Fx.Ring(E.Centro, 0.5f, 16f, acid, 0.9f, 0.12f); Fx.ShakeAt(E.Centro, 1.1f, 45f); break;
            }
        }
    }
}
