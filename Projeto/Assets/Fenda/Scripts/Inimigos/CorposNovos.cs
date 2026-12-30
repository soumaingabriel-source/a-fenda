using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Kamikazes: piscam cada vez mais rápido depois de acesos.</summary>
    abstract class CorpoBomba : CorpoMaquina
    {
        protected Transform Fuse;
        float _lit = -1f, _time = 1f, _beep;

        protected CorpoBomba(Inimigo e) : base(e) { }

        protected void Pisca(float dt)
        {
            if (_lit < 0f) return;
            _lit += dt;
            float k = Mathf.Clamp01(_lit / _time);
            Root.localScale = Vector3.one * (1f + k * 0.35f + Mathf.Sin(_lit * (18f + k * 60f)) * 0.07f);
            if (Fuse != null) Fx.Glow(Fuse.position, Random.insideUnitSphere + Vector3.up, Fx.Gold, 0.3f + k * 0.4f, 0.15f);
            _beep -= dt;
            if (_beep > 0f) return;
            _beep = Mathf.Lerp(0.2f, 0.06f, k);
            Som(ProceduralAudio.Beep(), 0.35f, 30f, 1f + k * 0.6f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Fenda.Ato.Acende) return;
            _lit = 0f; _time = seconds;
            Fx.Warn(a, b.x, seconds, new Color(1f, 0.5f, 0.1f));
            Som(ProceduralAudio.Hiss(), 0.6f, 35f, 1.3f);
        }
    }

    /// <summary>Um barril de pólvora que cansou de esperar na adega.</summary>
    sealed class CorpoBarril : CorpoBomba
    {
        readonly Transform _barrel, _legL, _legR;

        public CorpoBarril(Inimigo e) : base(e)
        {
            Material wood = Mats.Var("castelo_madeira", new Color(1f, 0.62f, 0.5f), 1.5f), iron = Mats.Var("castelo_ferro", Color.white, 2f, 0.5f), red = Mats.Glow(new Color(1f, 0.25f, 0.08f), 2.5f);
            _barrel = Kit.Group(Root, "Barril", Vector3.up * 0.82f);
            Kit.Tube(_barrel, Vector3.up * 0.2f, 0.4f, 0.42f, wood, default, 0.82f, 14);
            Kit.Tube(_barrel, Vector3.down * 0.2f, 0.4f, 0.42f, wood, new Vector3(180f, 0f, 0f), 0.82f, 14);
            foreach (float y in new[] { -0.28f, 0f, 0.28f }) Kit.Tube(_barrel, Vector3.up * y, y == 0f ? 0.42f : 0.385f, 0.07f, iron, default, 1f, 14);
            // Cara de poucos amigos.
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Ball(_barrel, new Vector3(s * 0.14f, 0.13f, 0.36f), 0.12f, Mats.Glow(new Color(1f, 0.9f, 0.5f), 3f));
                Kit.Box(_barrel, new Vector3(s * 0.14f, 0.22f, 0.39f), new Vector3(0.18f, 0.045f, 0.05f), iron, new Vector3(0f, 0f, s * 20f));
            }
            Kit.Box(_barrel, new Vector3(0f, -0.1f, 0.4f), new Vector3(0.26f, 0.05f, 0.04f), red);
            Fuse = Kit.Group(_barrel, "Pavio", new Vector3(0.05f, 0.62f, 0f));
            Kit.Tube(_barrel, new Vector3(0.03f, 0.5f, 0f), 0.02f, 0.22f, Mats.Flat(new Color(0.85f, 0.8f, 0.65f)), new Vector3(0f, 0f, -14f));
            Kit.Ball(Fuse, Vector3.zero, 0.09f, red);
            Transform Leg(int s)
            {
                Transform leg = Kit.Group(Root, "Perna", new Vector3(s * 0.16f, 0.46f, 0f));
                Kit.Box(leg, Vector3.down * 0.19f, new Vector3(0.09f, 0.4f, 0.09f), iron);
                Kit.Box(leg, new Vector3(0f, -0.4f, 0.07f), new Vector3(0.14f, 0.09f, 0.28f), Mats.Var("arma_couro", new Color(0.6f, 0.4f, 0.25f), 2f));
                return leg;
            }
            _legL = Leg(-1); _legR = Leg(1);
            Ready();
            Zone(e.transform, Vector3.up * 0.8f, 0.52f, false);
        }

        protected override void Animate(float dt)
        {
            float run = Mathf.Sin(Phase * 3.4f), go = Mathf.Clamp01(Speed / 3f);
            _legL.localRotation = Quaternion.Euler(run * 62f * go, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(-run * 62f * go, 0f, 0f);
            _barrel.localPosition = Vector3.up * (0.82f + Mathf.Abs(run) * 0.1f * go);
            _barrel.localRotation = Quaternion.Euler(12f * go, 0f, run * 11f * go);
            if (Random.value < dt * 14f) Fx.Sparks(Fuse.position, Vector3.up, Fx.Gold, 1, 0.5f);
            Pisca(dt);
        }
    }

    sealed class CorpoMina : CorpoBomba
    {
        readonly Transform _ball;

        public CorpoMina(Inimigo e) : base(e)
        {
            Material plate = Plate(new Color(0.95f, 0.75f, 0.35f)), hot = Neon(new Color(1f, 0.2f, 0.15f), 4f);
            _ball = Kit.Group(Root, "Bola", Vector3.up * 0.5f);
            Kit.Ball(_ball, Vector3.zero, 0.8f, plate);
            Kit.Tube(_ball, Vector3.zero, 0.42f, 0.12f, Dark, new Vector3(0f, 0f, 90f), 1f, 16);
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.Euler(i * 62f, i * 101f, 0f) * Vector3.forward;
                Kit.Tube(_ball, way * 0.44f, 0.05f, 0.16f, Steel, Quaternion.FromToRotation(Vector3.up, way).eulerAngles, 0.3f, 6);
                if (i % 3 == 0) Kit.Ball(_ball, way * 0.52f, 0.1f, hot);
            }
            Fuse = Kit.Ball(Root, Vector3.up * 0.5f, 0.1f, hot);
            Ready();
            Zone(e.transform, Vector3.up * 0.5f, 0.55f, false);
        }

        protected override void Animate(float dt)
        {
            _ball.Rotate(Vector3.right, Speed * dt / 0.4f * Mathf.Rad2Deg, Space.Self);
            Pisca(dt);
        }
    }

    /// <summary>Quem protege os outros puxa um fio de luz até cada protegido: seguindo o fio dá para achar o culpado.</summary>
    abstract class CorpoSuporte : CorpoMaquina
    {
        float _next;
        protected Transform Core;
        protected Color Tint;
        protected float Aim;

        protected CorpoSuporte(Inimigo e) : base(e) { }

        protected void Fios(float dt)
        {
            Aim = Mathf.MoveTowards(Aim, 0f, dt);
            if (Time.time < _next) return;
            _next = Time.time + 0.1f;
            foreach (Inimigo e in Inimigo.Todos)
                if (e != E && e.Vivo && e.Tem(Mal.Escudo) && !e.Suporte && Vector3.Distance(e.transform.position, E.transform.position) < Suporte.Alcance + 1f)
                    Fx.Zigzag(Core.position, e.Centro, new Color(Tint.r, Tint.g, Tint.b, 0.75f), 0.045f, 0.14f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Fenda.Ato.Mira) return;
            Aim = seconds;
            Fx.Glow(Core.position, Vector3.zero, Tint, 1.2f, seconds);
            Som(ProceduralAudio.WarnShot(), 0.5f, 35f, 0.8f);
        }
    }

    sealed class CorpoEspectro : CorpoSuporte
    {
        readonly Transform _robe, _head, _handL, _handR;
        readonly List<Transform> _rags = new List<Transform>();

        public CorpoEspectro(Inimigo e) : base(e)
        {
            Tint = new Color(0.65f, 0.35f, 1f);
            Material cloth = Mats.Var("castelo_tecido", new Color(0.3f, 0.22f, 0.5f), 1.5f), bone = Mats.Flat(new Color(0.88f, 0.84f, 0.72f)), glow = Mats.Glow(Tint, 4f);
            _robe = Kit.Group(Root, "Manto", Vector3.up * 1.15f);
            Kit.Tube(_robe, Vector3.zero, 0.42f, 1.15f, cloth, default, 0.45f, 10);
            for (int i = 0; i < 7; i++)
            {
                Transform rag = Kit.Group(_robe, "Trapo", Quaternion.Euler(0f, i * 51.4f, 0f) * Vector3.forward * 0.36f + Vector3.down * 0.55f, new Vector3(0f, i * 51.4f, 0f));
                Kit.Box(rag, Vector3.down * 0.18f, new Vector3(0.26f, 0.42f, 0.03f), cloth);
                _rags.Add(rag);
            }
            _head = Kit.Group(_robe, "Cabeca", Vector3.up * 0.76f);
            Kit.Tube(_head, new Vector3(0f, 0.08f, -0.04f), 0.26f, 0.5f, cloth, new Vector3(-14f, 0f, 0f), 0.25f, 10);
            Kit.Ball(_head, new Vector3(0f, -0.02f, 0.1f), new Vector3(0.28f, 0.34f, 0.26f), bone);
            foreach (int s in new[] { -1, 1 }) Kit.Ball(_head, new Vector3(s * 0.065f, 0.02f, 0.22f), 0.08f, glow);
            Transform Hand(int s) { Transform hand = Kit.Group(_robe, "Mao", new Vector3(s * 0.5f, 0.2f, 0.3f)); Kit.Ball(hand, Vector3.zero, 0.13f, bone); for (int i = -1; i <= 1; i++) Kit.Box(hand, new Vector3(i * 0.045f, 0.09f, 0.02f), new Vector3(0.025f, 0.14f, 0.025f), bone, new Vector3(14f, 0f, -i * 12f)); return hand; }
            _handL = Hand(-1); _handR = Hand(1);
            Core = Kit.Ball(_robe, new Vector3(0f, 0.62f, 0.62f), 0.24f, glow);
            Ready();
            Zone(e.transform, Vector3.up * 1.1f, 0.48f, false, 1.9f);
            Zone(_head, new Vector3(0f, 0f, 0.08f), 0.28f, true);
        }

        protected override void Animate(float dt)
        {
            float t = Time.time + E.NetworkObjectId;
            _robe.localPosition = Vector3.up * (1.25f + Mathf.Sin(t * 1.9f) * 0.14f);
            _robe.localRotation = Quaternion.Euler(Mathf.Clamp(Speed * 5f, 0f, 20f), 0f, Mathf.Sin(t * 1.3f) * 4f);
            for (int i = 0; i < _rags.Count; i++) _rags[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 3f + i) * 16f + Speed * 4f, i * 51.4f, 0f);
            float up = Aim > 0f ? 0.5f : 0f;
            _handL.localPosition = Vector3.Lerp(_handL.localPosition, new Vector3(-0.5f, 0.2f + up + Mathf.Sin(t * 2.2f) * 0.07f, 0.35f), dt * 9f);
            _handR.localPosition = Vector3.Lerp(_handR.localPosition, new Vector3(0.5f, 0.2f + up + Mathf.Cos(t * 2.2f) * 0.07f, 0.35f), dt * 9f);
            Core.localScale = Vector3.one * (Aim > 0f ? 0.42f : 0.22f + Mathf.Sin(t * 5f) * 0.03f);
            Fios(dt);
        }

        public override void Morrer(Vector3 push, float amount)
        {
            Fx.Dust(E.Centro, Vector3.up, new Color(0.4f, 0.2f, 0.7f, 0.6f), 18, 0.9f, 1.6f);
            Fx.Burst(E.Centro, Tint, 34, 5f, 0.3f, 0.8f);
            base.Morrer(push, amount);
        }
    }

    sealed class CorpoAntena : CorpoSuporte
    {
        readonly Transform _mast, _dish;
        readonly Transform[] _legs = new Transform[3];

        public CorpoAntena(Inimigo e) : base(e)
        {
            Tint = new Color(0.2f, 1f, 0.75f);
            Material body = Plate(new Color(0.6f, 0.95f, 0.8f)), glow = Neon(Tint, 4f);
            _mast = Kit.Group(Root, "Mastro", Vector3.up * 0.95f);
            Kit.Ball(_mast, Vector3.zero, new Vector3(0.6f, 0.45f, 0.6f), body);
            Kit.Tube(_mast, Vector3.up * 0.55f, 0.05f, 0.9f, Steel);
            for (int i = 0; i < 3; i++) Kit.Ring(_mast, Vector3.up * (0.4f + i * 0.2f), 0.2f - i * 0.04f, glow, 0.2f);
            Kit.Box(_mast, new Vector3(0f, 0.02f, 0.27f), new Vector3(0.3f, 0.09f, 0.08f), glow);
            _dish = Kit.Group(_mast, "Prato", Vector3.up * 1.08f);
            Kit.Tube(_dish, new Vector3(0f, 0.1f, 0.05f), 0.16f, 0.2f, body, new Vector3(70f, 0f, 0f), 2.6f, 14);
            Core = Kit.Ball(_dish, new Vector3(0f, 0.22f, 0.3f), 0.18f, glow);
            for (int i = 0; i < 3; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 120f + 60f, 0f);
                _legs[i] = Kit.Group(Root, "Perna", turn * Vector3.forward * 0.22f + Vector3.up * 0.88f, turn.eulerAngles);
                Kit.Box(_legs[i], new Vector3(0f, -0.38f, 0.2f), new Vector3(0.07f, 0.95f, 0.07f), Dark, new Vector3(-24f, 0f, 0f));
                Kit.Ball(_legs[i], new Vector3(0f, -0.82f, 0.4f), 0.14f, Steel);
            }
            Ready();
            Zone(e.transform, Vector3.up * 1f, 0.45f, false, 1.7f);
            Zone(_dish, new Vector3(0f, 0.12f, 0.12f), 0.36f, true);
        }

        protected override void Animate(float dt)
        {
            for (int i = 0; i < 3; i++) _legs[i].localRotation = Quaternion.Euler(Mathf.Sin(Phase * 3f + i * 2.1f) * 20f * Mathf.Clamp01(Speed / 2f), i * 120f + 60f, 0f);
            _mast.localPosition = Vector3.up * (0.95f + Mathf.Abs(Mathf.Sin(Phase * 3f)) * 0.06f);
            if (Aim > 0f) _dish.localRotation = Quaternion.Slerp(_dish.localRotation, Quaternion.identity, dt * 10f); else _dish.Rotate(0f, 130f * dt, 0f);
            Fios(dt);
        }
    }

    /// <summary>Caminhão de lixo com braços de prensa. Tudo que ele vê é lixo.</summary>
    sealed class CorpoCompactador : CorpoMaquina
    {
        readonly Transform _hull, _jaw, _stack, _pressL, _pressR;
        readonly List<Transform> _wheels = new List<Transform>();
        float _rev, _bite;

        public CorpoCompactador(Inimigo e) : base(e)
        {
            Material body = Plate(new Color(0.95f, 0.72f, 0.25f)), rust = Mats.Var("cidade_metal", new Color(0.62f, 0.42f, 0.32f), 1.2f), red = Neon(new Color(1f, 0.2f, 0.15f), 4f), hot = Neon(new Color(1f, 0.55f, 0.1f), 3.5f);
            _hull = Kit.Group(Root, "Casco", Vector3.up * 1.2f);
            Kit.Box(_hull, new Vector3(0f, 0.1f, 0.2f), new Vector3(2.1f, 1.3f, 2.4f), body);
            Kit.Box(_hull, new Vector3(0f, 0.95f, -0.2f), new Vector3(1.7f, 0.6f, 1.5f), rust);
            Kit.Box(_hull, new Vector3(0f, -0.5f, 0f), new Vector3(1.6f, 0.35f, 2.9f), Dark);
            for (int i = -2; i <= 2; i++) Kit.Box(_hull, new Vector3(i * 0.42f, -0.35f, 1.42f), new Vector3(0.2f, 0.28f, 0.05f), i % 2 == 0 ? Neon(new Color(1f, 0.8f, 0.1f), 1.2f) : Dark, new Vector3(0f, 0f, 30f));
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Box(_hull, new Vector3(s * 0.55f, 0.48f, 1.42f), new Vector3(0.44f, 0.16f, 0.06f), red, new Vector3(0f, 0f, s * 16f));
                Kit.Tube(_hull, new Vector3(s * 0.8f, 1.5f, -0.8f), 0.12f, 0.9f, Steel, new Vector3(-10f, 0f, 0f));
                for (int i = 0; i < 3; i++)
                {
                    Transform wheel = Kit.Group(Root, "Roda", new Vector3(s * 1.05f, 0.45f, -1f + i));
                    Kit.Tube(wheel, Vector3.zero, 0.45f, 0.34f, Dark, new Vector3(0f, 0f, 90f), 1f, 14);
                    for (int k = 0; k < 4; k++) Kit.Box(wheel, new Vector3(s * 0.18f, 0f, 0f), new Vector3(0.04f, 0.62f, 0.1f), Steel, new Vector3(k * 45f, 0f, 0f));
                    _wheels.Add(wheel);
                }
            }
            // A boca: duas prensas com dentes.
            _jaw = Kit.Group(_hull, "Boca", new Vector3(0f, -0.1f, 1.45f));
            Transform Press(int s)
            {
                Transform press = Kit.Group(_jaw, "Prensa", new Vector3(s * 0.95f, 0f, 0f));
                Kit.Box(press, new Vector3(0f, 0f, 0.5f), new Vector3(0.24f, 1f, 1.1f), rust);
                for (int i = 0; i < 4; i++) Kit.Tube(press, new Vector3(-s * 0.2f, -0.36f + i * 0.24f, 0.85f), 0.08f, 0.24f, Steel, new Vector3(0f, 0f, s * 90f), 0.05f, 5);
                return press;
            }
            _pressL = Press(-1); _pressR = Press(1);
            _stack = Kit.Group(_hull, "Caldeira", new Vector3(0f, 0.35f, -1.25f));
            Kit.Tube(_stack, Vector3.zero, 0.5f, 0.5f, Steel, new Vector3(90f, 0f, 0f), 1f, 14);
            Kit.Ball(_stack, Vector3.back * 0.22f, new Vector3(0.8f, 0.8f, 0.3f), hot);
            Ready();
            Zone(_hull, new Vector3(0f, 0.2f, 0.3f), 1.35f, false);
            Zone(_hull, new Vector3(0f, 0.1f, -0.7f), 1.1f, false);
            Zone(_stack, Vector3.back * 0.25f, 0.6f, true);
        }

        protected override void Animate(float dt)
        {
            _rev = Mathf.MoveTowards(_rev, 0f, dt);
            _bite = Mathf.MoveTowards(_bite, 0f, dt);
            foreach (Transform w in _wheels) w.Rotate(Vector3.right, (Speed / 0.45f * Mathf.Rad2Deg + (_rev > 0f ? 900f : 0f)) * dt, Space.Self);
            float shake = _rev > 0f ? 0.05f : 0.015f;
            _hull.localPosition = Vector3.up * (1.2f + Mathf.Sin(Time.time * 31f) * shake);
            _hull.localRotation = Quaternion.Euler(_rev > 0f ? -6f : 0f, 0f, Mathf.Sin(Time.time * 3f) * 1f);
            float open = _bite > 0f ? 38f : 10f + Mathf.Sin(Time.time * 2f) * 8f;
            _pressL.localRotation = Quaternion.Euler(0f, -open, 0f);
            _pressR.localRotation = Quaternion.Euler(0f, open, 0f);
            if (Random.value < dt * (E.Tem(Mal.Furia) ? 30f : 12f)) foreach (int s in new[] { -1, 1 }) Fx.Dust(_hull.TransformPoint(new Vector3(s * 0.8f, 2f, -0.9f)), Vector3.up, new Color(0.2f, 0.18f, 0.2f, 0.6f), 1, 0.7f, 1.6f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            switch (ato)
            {
                case Fenda.Ato.Investida:
                    _rev = seconds; _bite = seconds + 1f;
                    Fx.WarnLane(a, b, 3.8f, 19f, seconds);
                    Som(ProceduralAudio.Roar(), 0.9f, 70f, 0.7f);
                    break;
                case Fenda.Ato.Misseis:
                    Fx.Warn(a, b.x, seconds, new Color(1f, 0.35f, 0.1f));
                    QuedaDeBomba.Criar(_hull.TransformPoint(new Vector3(0f, 1.6f, -0.6f)), a, seconds, new Color(1f, 0.5f, 0.15f), 0.3f, true);
                    Som(ProceduralAudio.Whistle(), 0.5f, 60f);
                    break;
                case Fenda.Ato.Pisao:
                    _bite = seconds;
                    Fx.Warn(a, b.x, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 0.8f, 60f);
                    break;
            }
        }
    }
}
