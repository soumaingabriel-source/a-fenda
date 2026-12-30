using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Pistoleiro com escopeta: um leque de chumbo de perto.</summary>
    public sealed class Escopeta : Arma
    {
        int _ammo, _burst;
        float _next, _reload, _burstNext;

        public Escopeta(Jogador p) : base(p) => _ammo = Pente;

        int Pente => F.Level switch { 1 => 4, 4 => 8, _ => 6 };
        static int Chumbos(Ficha f) => f.Level switch { 1 => 8, 2 => 12, 3 => 14, _ => 24 };
        static float Abertura(Ficha f) => f.Level >= 4 ? 8f : 5.5f;
        float ReloadSeconds => 1.35f * F.Cooldown;
        public override string Municao => $"{_ammo}/{Pente}";
        public override float Recarregando => _reload > 0f ? 1f - _reload / ReloadSeconds : 0f;
        public override void OnBuild() { _ammo = Pente; _reload = 0f; }

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            if (_reload > 0f)
            {
                _reload -= dt;
                if (_reload <= 0f) { _ammo = Pente; Sfx.Flat(ProceduralAudio.Bolt(), 0.6f, 0.8f); }
            }
            V.ReloadT = Recarregando;
            if (_burst > 0)
            {
                _burstNext -= dt;
                if (_burstNext > 0f) return;
                _burstNext = 0.13f;
                Atira();
                if (--_burst == 0) { _ammo = Pente; _next = 0.3f; }
                return;
            }
            if (cmd.FireHeld && _next <= 0f && _reload <= 0f && _ammo > 0)
            {
                _ammo--;
                _next = F.Level >= 4 ? 0.62f : 0.7f;
                Atira();
            }
            if (_reload <= 0f && _next < 0.2f && (_ammo == 0 || cmd.Reload && _ammo < Pente))
            {
                _reload = ReloadSeconds;
                Sfx.Flat(ProceduralAudio.MagazineOut(), 0.5f, 0.8f);
            }
        }

        void Atira()
        {
            Vector3 muzzle = V.M.Muzzle.position;
            var count = new Dictionary<ulong, Acerto>();
            var pellets = new Dictionary<ulong, int>();
            int total = Chumbos(F), pierce = F.Level >= 4 ? 5 : 1;
            for (int i = 0; i < total; i++)
            {
                Vector3 direction = Spread(Abertura(F));
                List<Acerto> found = Raio(Cam.position, direction, 34f, pierce, false, out Vector3 end, out RaycastHit wall);
                foreach (Acerto a in found)
                {
                    pellets[a.Alvo] = pellets.TryGetValue(a.Alvo, out int n) ? n + 1 : 1;
                    if (!count.TryGetValue(a.Alvo, out Acerto had) || (a.Marcas & Acerto.Fraco) != 0 && (had.Marcas & Acerto.Fraco) == 0) count[a.Alvo] = a;
                }
                Risca(F, muzzle, end);
                if (i < 6) Marca(wall, end);
            }
            var hits = new List<Acerto>();
            foreach (KeyValuePair<ulong, Acerto> e in count)
            {
                Acerto a = e.Value;
                a.Marcas = (byte)(a.Marcas & Acerto.Fraco | Mathf.Min(63, pellets[e.Key]) << 2);
                hits.Add(a);
            }
            Vector3 far = Cam.position + Cam.forward * 12f;
            P.AtacarRpc(new Golpe { Tipo = Ataque.Escopeta, Origem = Cam.position, Direcao = Cam.forward, Fim = far, Acertos = hits.ToArray() });
            P.MostrarRpc(Ataque.Escopeta, muzzle, far, 0f);
            Clarao(F, muzzle);
            Sfx.Shot("FuzilDePrecisao", muzzle, true, F.Level >= 4 ? 1.2f : 0.95f, F.Level >= 4 ? 0.5f : 0.62f);
            V.Kick(1.2f);
            Recoil(2f + F.Level * 0.35f, 0.4f);
            Fx.Shake(0.35f + F.Level * 0.08f);
            if (F.Level >= 4) P.Move.Push(-Cam.forward * 4.5f);
        }

        static void Risca(Ficha f, Vector3 from, Vector3 to) =>
            Fx.Line(from, to, f.Level >= 3 ? new Color(1f, 0.4f, 0.08f, 0.9f) : new Color(1f, 0.85f, 0.5f, 0.75f), f.Level >= 3 ? 0.035f : 0.02f, 0.08f);

        static void Clarao(Ficha f, Vector3 muzzle)
        {
            Fx.Glow(muzzle, Vector3.zero, new Color(1f, 0.7f, 0.3f), 0.5f + f.Level * 0.12f, 0.06f);
            Fx.Flash(muzzle, new Color(1f, 0.65f, 0.3f), 9f, 9f, 0.06f);
        }

        /// <summary>O mesmo disparo na tela dos outros.</summary>
        public static void Leque(Ficha f, Vector3 muzzle, Vector3 aim)
        {
            Quaternion look = Quaternion.LookRotation(aim - muzzle);
            for (int i = 0; i < Chumbos(f) * 2 / 3; i++)
            {
                Vector2 r = Random.insideUnitCircle * Abertura(f);
                Vector3 way = look * Quaternion.Euler(r.y, r.x, 0f) * Vector3.forward;
                Risca(f, muzzle, muzzle + way * (Physics.Raycast(muzzle, way, out RaycastHit hit, 30f, Camadas.Solido) ? hit.distance : 22f));
            }
            Clarao(f, muzzle);
        }

        protected override bool Habilidade()
        {
            _burst = 4;
            _burstNext = _reload = 0f;
            return true;
        }
    }

    /// <summary>Cavaleiro com lança: um toque estoca longe, segurar e soltar arremessa, e ela volta sozinha.</summary>
    public sealed class Lanca : ComEscudo
    {
        const float ChargeSeconds = 0.55f;
        int _stabs;
        float _t = 1f, _held, _charge, _away;
        bool _hitDone, _queued, _ready;

        public Lanca(Jogador p) : base(p) { }

        public override Pose Flags => (Blocking ? Pose.Bloqueando : 0) | (Bash > 0f ? Pose.Investindo : 0) | (_charge > 0f ? Pose.Carregando : 0);
        public override float MoveScale => Blocking ? 0.55f : _charge > 0f ? 0.8f : 1f;
        public override float Carga => _charge;
        float Seconds => (F.Level >= 3 ? 0.19f : 0.42f) * Mathf.Lerp(1f, F.Cooldown, 0.4f);
        float Alcance => 4.9f * Mathf.Lerp(1f, F.Area, 0.6f);

        public override void OnBuild() => Voltou();
        /// <summary>A lança arremessada chegou de volta na mão.</summary>
        public void Voltou() => _away = 0f;

        protected override void Larga() { _stabs = 0; _charge = _held = 0f; _queued = false; }

        protected override void Step(in Comando cmd, float dt)
        {
            V.HasArrow = _away <= 0f;
            if (V.Frozen) return;
            if (Bash > 0f) { Bate(dt); return; }
            if (_away > 0f && (_away -= dt) <= 0f) Voltou();
            Bloqueia(cmd.AltHeld && _stabs == 0 && _charge <= 0f, dt);
            if (_stabs > 0)
            {
                if (cmd.FireDown) _queued = true;
                _t += dt / Seconds;
                if (!_hitDone && _t >= 0.3f) Acerta();
                if (_t >= 1f)
                {
                    _stabs--;
                    if (_stabs > 0) Estoca();
                    else if (_queued) Comeca();
                }
                V.Swing = _stabs > 0 ? 0 : -1;
                V.SwingT = _t;
                return;
            }
            V.Swing = -1;
            if (Blocking || _away > 0f) { _charge = _held = 0f; V.ChargeT = 0f; return; }
            if (cmd.FireDown) { _held = 0f; Comeca(); return; }
            if (cmd.FireHeld)
            {
                _held += dt;
                if (_held > 0.08f)
                {
                    if (_charge <= 0f) { Sfx.Flat(ProceduralAudio.Charge(), 0.3f, 1.2f); _ready = false; }
                    _charge = Mathf.Min(1f, _charge + dt / (ChargeSeconds * F.Cooldown));
                    if (_charge >= 1f && !_ready) { _ready = true; Sfx.Flat(ProceduralAudio.Ready(), 0.45f); }
                }
            }
            else
            {
                if (_charge > 0.35f) Arremessa();
                _charge = _held = 0f;
            }
            V.ChargeT = _charge;
        }

        void Comeca()
        {
            _stabs = F.Level >= 3 ? 3 : 1;
            _queued = false;
            _charge = 0f;
            V.ChargeT = 0f;
            Estoca();
        }

        void Estoca()
        {
            _t = 0f;
            _hitDone = false;
            Sfx.Flat(ProceduralAudio.Swing(0), 0.5f, Random.Range(1.15f, 1.3f));
        }

        void Acerta()
        {
            _hitDone = true;
            Vector3 eye = Cam.position, forward = Cam.forward;
            var hits = new List<Acerto>();
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo) continue;
                Vector3 to = e.Centro - eye;
                float along = Mathf.Clamp(Vector3.Dot(to, forward), 0f, Alcance + e.Raio);
                Vector3 off = to - forward * along;
                off.y *= 0.5f; // mirar na cabeça ou no pé também vale
                if (along <= 0f && to.magnitude > e.Raio + 0.8f || off.magnitude > e.Raio + 0.6f || Physics.Linecast(eye, e.Centro, Camadas.Solido)) continue;
                Vector3 point = e.Centro - to.normalized * e.Raio * 0.8f;
                byte marks = 0;
                foreach (Alvo zone in e.Zonas)
                {
                    if (!zone.Fraco) continue;
                    Vector3 z = zone.transform.position - eye;
                    if (Vector3.Distance(z, forward * Mathf.Clamp(Vector3.Dot(z, forward), 0f, Alcance + e.Raio)) < zone.Alcance + 0.3f) { marks = Acerto.Fraco; point = zone.transform.position; }
                }
                hits.Add(new Acerto { Alvo = e.NetworkObjectId, Ponto = point, Marcas = marks });
                Fx.Sparks(point, -forward, F.Level >= 4 ? Fx.Energy : new Color(1f, 0.9f, 0.6f), 14, 1.2f);
            }
            Risco(F, eye + Cam.right * 0.12f + Cam.up * -0.14f, forward);
            P.AtacarRpc(new Golpe { Tipo = Ataque.Estocada, Origem = eye, Direcao = P.Frente, Fim = eye + forward * Alcance, Acertos = hits.ToArray() });
            P.MostrarRpc(Ataque.Estocada, eye, eye + forward * Alcance, 0f);
            if (hits.Count == 0) return;
            V.Freeze(F.Level >= 3 ? 0.025f : 0.055f);
            Fx.Shake(0.32f);
            Sfx.Flat(ProceduralAudio.Slash(), 0.6f, Random.Range(1.05f, 1.2f));
        }

        /// <summary>O risco de luz da estocada.</summary>
        public static void Risco(Ficha f, Vector3 from, Vector3 way)
        {
            Color c = f.Level >= 4 ? new Color(0.4f, 0.8f, 1f, 0.9f) : new Color(1f, 0.92f, 0.7f, 0.6f);
            Fx.Line(from + way * 1.2f, from + way * 4.9f * Mathf.Lerp(1f, f.Area, 0.6f), c, 0.05f + f.Level * 0.02f, 0.13f);
            if (f.Level >= 4) Fx.Zigzag(from + way * 1.2f, from + way * 5f, new Color(0.6f, 0.85f, 1f, 0.8f), 0.04f, 0.12f);
        }

        void Arremessa()
        {
            Vector3 from = Cam.position + Cam.right * 0.2f + Cam.forward * 0.6f;
            Vector3 aim = Physics.Raycast(Cam.position, Cam.forward, out RaycastHit hit, 60f, Camadas.Tiro, QueryTriggerInteraction.Collide) && hit.distance > 2f ? hit.point : Cam.position + Cam.forward * 30f;
            Vector3 direction = (aim - from).normalized;
            Projetil.Lanca(P, from, direction, _charge, true);
            P.MostrarRpc(Ataque.LancaVoa, from, direction, _charge);
            _away = 3.2f; // só por garantia: quem devolve a lança é ela mesma, ao chegar
            Sfx.Flat(ProceduralAudio.Swing(2), 0.7f, 1.1f);
            V.Kick(0.8f);
            Fx.Shake(0.25f);
        }
    }

    /// <summary>Soldado com lança-chamas: pouco alcance, pega todo mundo na frente.</summary>
    public sealed class LancaChamas : Arma
    {
        const float Tick = 0.15f, FuelPerSecond = 18f;
        float _fuel = 100f, _next, _reload, _glow, _sound, _floor;

        public LancaChamas(Jogador p) : base(p) { }

        bool Endless => F.Level >= 4;
        static float Alcance(Ficha f) => (f.Level switch { 1 => 7.5f, 2 => 9.5f, 3 => 10.5f, _ => 15f }) * Mathf.Lerp(1f, f.Area, 0.6f);
        static float Abertura(Ficha f) => f.Level switch { 1 => 13f, 2 => 15f, 3 => 17f, _ => 24f };
        float ReloadSeconds => 1.7f * F.Cooldown;
        public override string Municao => Endless ? "∞" : $"{Mathf.CeilToInt(_fuel)}%";
        public override float Recarregando => _reload > 0f ? 1f - _reload / ReloadSeconds : 0f;
        public override void OnBuild() { _fuel = 100f; _reload = 0f; }

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            _floor -= dt;
            _sound -= dt;
            if (_reload > 0f)
            {
                _reload -= dt;
                if (_reload <= 0f) { _fuel = 100f; Sfx.Flat(ProceduralAudio.MagazineIn(), 0.5f, 0.8f); }
            }
            V.ReloadT = Recarregando;
            if (cmd.FireHeld && _reload <= 0f && (_fuel > 0f || Endless))
            {
                if (!Endless) _fuel -= FuelPerSecond * dt;
                Vector3 muzzle = V.M.Muzzle.position;
                _glow += dt * 190f;
                Jato(F, muzzle, Cam.forward, Alcance(F), (int)_glow);
                _glow -= (int)_glow;
                if (_sound <= 0f) { _sound = 0.24f; Sfx.Flat(ProceduralAudio.Flame(), 0.42f, Random.Range(0.92f, 1.08f) * (F.Level >= 3 ? 0.8f : 1f)); }
                if (_next <= 0f) { _next = Tick; Queima(muzzle); }
            }
            if (_reload <= 0f && !Endless && (_fuel <= 0f || cmd.Reload && _fuel < 99f))
            {
                _reload = ReloadSeconds;
                Sfx.Flat(ProceduralAudio.MagazineOut(), 0.5f, 0.8f);
            }
        }

        void Queima(Vector3 muzzle)
        {
            Vector3 eye = Cam.position, forward = Cam.forward;
            float reach = Alcance(F);
            Vector3 end = Physics.SphereCast(eye, 0.2f, forward, out RaycastHit wall, reach, Camadas.Solido, QueryTriggerInteraction.Ignore) ? wall.point : eye + forward * reach;
            var hits = new List<Acerto>();
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo || hits.Count >= 24) continue;
                Vector3 to = e.Centro - eye;
                float d = to.magnitude;
                if (d > reach + e.Raio || Vector3.Angle(forward, to) > Abertura(F) + Mathf.Atan2(e.Raio + 0.2f, Mathf.Max(0.5f, d)) * Mathf.Rad2Deg || Physics.Linecast(eye, e.Centro, Camadas.Solido)) continue;
                hits.Add(new Acerto { Alvo = e.NetworkObjectId, Ponto = e.Centro - to.normalized * e.Raio * 0.6f });
            }
            bool floor = F.Level >= 2 && _floor <= 0f;
            if (floor) _floor = 0.6f;
            if (hits.Count > 0 || floor) P.AtacarRpc(new Golpe { Tipo = Ataque.Chama, Origem = eye, Direcao = forward, Fim = Mundo.NoChao(end - forward * 0.4f), Carga = floor ? 1f : 0f, Acertos = hits.ToArray() });
            P.MostrarRpc(Ataque.Chama, muzzle, muzzle + (end - muzzle).normalized * reach, reach);
            V.Kick(0.12f);
            Fx.Shake(F.Level >= 4 ? 0.22f : 0.1f);
        }

        public static void Jato(Ficha f, Vector3 from, Vector3 way, float reach, int count)
        {
            bool blue = f.Level >= 3;
            float open = Mathf.Tan(Abertura(f) * Mathf.Deg2Rad) * 0.75f;
            for (int i = 0; i < count; i++)
            {
                float life = Random.Range(0.3f, 0.5f);
                Color c = blue ? Color.Lerp(new Color(0.06f, 0.2f, 1f, 0.5f), new Color(0.25f, 0.6f, 1f, 0.6f), Random.value) : Color.Lerp(new Color(1f, 0.16f, 0.02f, 0.6f), new Color(1f, 0.45f, 0.08f, 0.7f), Random.value);
                Fx.Glow(from + way * Random.Range(0f, 0.6f), (way + Random.insideUnitSphere * open).normalized * (reach / life * Random.Range(0.75f, 1f)), c, Random.Range(0.35f, 1f) * (f.Level >= 4 ? 1.35f : 1f), life);
            }
            if (count > 0) Fx.Flash(from + way, blue ? new Color(0.35f, 0.6f, 1f) : new Color(1f, 0.5f, 0.15f), 12f, 9f, 0.08f);
        }

        protected override bool Habilidade() => Cargas();
    }

    /// <summary>Caçadora com facas: segurar arremessa sem parar, o botão direito abre um leque.</summary>
    public sealed class Facas : Arma
    {
        float _next, _fan;
        bool _left;

        public Facas(Jogador p) : base(p) { }

        const float FanSeconds = 1.7f;
        public override string Municao => _fan > 0f ? $"leque {_fan:0.0}" : "∞";
        public override float MoveScale => 1.05f;

        protected override void Step(in Comando cmd, float dt)
        {
            _next -= dt;
            _fan -= dt;
            if (cmd.AltDown && _fan <= 0f)
            {
                _fan = FanSeconds * F.Cooldown;
                _next = 0.2f;
                Joga(9 + F.Level * 2, 48f);
                V.Kick(1f, true);
                Fx.Shake(0.2f);
            }
            if (!cmd.FireHeld || _next > 0f) return;
            _next = (F.Level >= 4 ? 0.105f : 0.135f) * Mathf.Lerp(1f, F.Cooldown, 0.6f);
            Joga(F.Level switch { 1 => 1, 2 => 2, 3 => 3, _ => 5 }, F.Level switch { 1 => 0f, 2 => 2.4f, 3 => 6f, _ => 13f });
        }

        void Joga(int count, float fan)
        {
            _left = !_left;
            Vector3 from = Cam.position + Cam.right * (_left ? -0.22f : 0.22f) + Cam.up * -0.12f + Cam.forward * 0.4f;
            Vector3 aim = Physics.Raycast(Cam.position, Cam.forward, out RaycastHit hit, 70f, Camadas.Tiro, QueryTriggerInteraction.Collide) && hit.distance > 2.5f ? hit.point : Cam.position + Cam.forward * 35f;
            Vector3 direction = (aim - from).normalized;
            Projetil.Leque(P, from, direction, count, fan, true);
            P.MostrarRpc(Ataque.Faca, from, direction, count * 100f + fan);
            V.Kick(0.7f, _left);
            Sfx.Flat(ProceduralAudio.Swing(0), 0.32f, Random.Range(1.5f, 1.75f));
        }

        protected override bool Habilidade() => PoeArmadilha();
    }
}
