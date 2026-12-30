using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>A aparência de um inimigo e o jeito como ele avisa e reage. Roda em todos os computadores.</summary>
    public abstract class CorpoInimigo
    {
        protected readonly Inimigo E;
        protected readonly Transform Root;
        float _nextFx;
        Transform _net;

        protected CorpoInimigo(Inimigo e)
        {
            E = e;
            Root = Kit.Group(e.transform, "Corpo");
        }

        public static CorpoInimigo Criar(Inimigo e) => e.Kind switch
        {
            Bicho.Robo => new CorpoRobo(e), Bicho.Drone => new CorpoDrone(e), Bicho.Cao => new CorpoCao(e), Bicho.Guindaste => new CorpoGuindaste(e),
            Bicho.Barril => new CorpoBarril(e), Bicho.Mina => new CorpoMina(e), Bicho.Espectro => new CorpoEspectro(e), Bicho.Antena => new CorpoAntena(e), Bicho.Compactador => new CorpoCompactador(e),
            Bicho.Tatu => new CorpoTatu(e), Bicho.Dinamiteiro => new CorpoGalinha(e), Bicho.Totem => new CorpoTotem(e), Bicho.Escorpiao => new CorpoEscorpiao(e), _ => new CorpoHumano(e)
        };

        Elite _elite;
        Transform _bubble;

        /// <summary>Elite: anel e luz da cor do tipo, para reconhecer de longe.</summary>
        public void Vestir(Elite elite)
        {
            _elite = elite;
            if (elite == Elite.Nenhum) return;
            Color c = Elites.Cor[(int)elite];
            Transform aura = Kit.Group(E.transform, "Elite", Vector3.up * (E.Kind == Bicho.Drone ? -0.5f : 0.06f));
            Kit.Ring(aura, Vector3.zero, E.Dados.Radius * 2.3f, Mats.Add(new Color(c.r, c.g, c.b, 0.95f)), 0.16f);
            Kit.Ring(aura, Vector3.zero, E.Dados.Radius * 1.7f, Mats.Add(new Color(c.r, c.g, c.b, 0.5f)), 0.1f);
            var light = Kit.Group(aura, "Luz", Vector3.up * 1f).gameObject.AddComponent<Light>();
            light.color = c; light.range = 6f; light.intensity = 9f; light.shadows = LightShadows.None;
            if (elite == Elite.Blindado)
                for (int i = 0; i < 5; i++) Kit.Box(aura, Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * (E.Dados.Radius + 0.35f) + Vector3.up * E.Dados.Height * 0.55f, new Vector3(0.4f, 0.55f, 0.06f), Mats.Var("arma_metal", c, 1.5f, 0.2f), new Vector3(0f, i * 72f, 0f), "Placa");
        }

        protected Alvo Zone(Transform parent, Vector3 at, float radius, bool weak, float height = 0f)
        {
            var host = new GameObject(weak ? "PontoFraco" : "Zona") { layer = Camadas.Inimigo };
            host.transform.SetParent(parent, false);
            host.transform.localPosition = at;
            float scale = 1f / Mathf.Max(0.001f, host.transform.lossyScale.y);
            if (height > radius * 2f) { var c = host.AddComponent<CapsuleCollider>(); c.radius = radius * scale; c.height = height * scale; c.isTrigger = true; }
            else { var c = host.AddComponent<SphereCollider>(); c.radius = radius * scale; c.isTrigger = true; }
            var zone = host.AddComponent<Alvo>();
            zone.Dono = E; zone.Fraco = weak; zone.Alcance = radius;
            E.Zonas.Add(zone);
            return zone;
        }

        public virtual void Tick(float speed, float dt)
        {
            Move(speed, dt);
            bool trapped = E.Preso;
            if (trapped && _net == null)
            {
                _net = Kit.Group(E.transform, "Rede");
                for (int i = 0; i < 3; i++) Kit.Ring(_net, Vector3.up * (0.15f + i * 0.45f), E.Raio * (1.7f - i * 0.25f), Mats.Add(new Color(1f, 0.75f, 0.25f, 0.8f)), 0.1f, new Vector3(i * 9f, i * 40f, 0f));
            }
            else if (!trapped && _net != null) { Object.Destroy(_net.gameObject); _net = null; }
            bool guarded = E.Tem(Mal.Escudo) && !E.Suporte;
            if (guarded && _bubble == null)
            {
                _bubble = Kit.Ball(E.transform, Vector3.up * (E.Kind == Bicho.Drone ? 0f : E.Dados.Height * 0.5f), new Vector3(E.Dados.Radius * 3.4f, Mathf.Max(1.2f, E.Dados.Height * 1.25f), E.Dados.Radius * 3.4f), Mats.Add(new Color(0.55f, 0.35f, 1f, 0.12f)));
                Kit.NoShadow(_bubble);
            }
            else if (!guarded && _bubble != null) { Object.Destroy(_bubble.gameObject); _bubble = null; }
            if (Time.time < _nextFx) return;
            _nextFx = Time.time + 0.11f;
            Vector3 at = E.Centro + Random.insideUnitSphere * E.Raio;
            if (_elite != Elite.Nenhum) Fx.Glow(E.transform.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * E.Raio * 2f, Vector3.up * 1.5f, Elites.Cor[(int)_elite], 0.16f, 0.8f);
            if (E.Tem(Mal.Sangue)) Fx.Chips(at, Vector3.down, Fx.Blood, 1, 0.05f, 0.3f);
            if (E.Tem(Mal.Veneno)) Fx.Glow(at, Vector3.up * 0.8f, Fx.Venom, 0.2f, 0.7f);
            if (E.Tem(Mal.Fogo)) { Fx.Glow(at, Vector3.up * 1.6f, Fx.Fire, 0.35f, 0.5f); Fx.Glow(at, Vector3.up * 1.2f, new Color(1f, 0.8f, 0.3f), 0.18f, 0.4f); }
            if (E.Tem(Mal.Marca)) Fx.Glow(E.Topo, Vector3.zero, new Color(1f, 0.75f, 0.2f), 0.3f, 0.14f);
            if (E.Tem(Mal.Tonto)) Fx.Glow(E.Topo + Quaternion.Euler(0f, Time.time * 500f, 0f) * Vector3.forward * 0.35f, Vector3.zero, new Color(1f, 1f, 0.5f), 0.14f, 0.3f);
        }

        protected abstract void Move(float speed, float dt);
        public abstract void Ato(Ato ato, Vector3 a, Vector3 b, float seconds);
        public abstract void Impacto(float freeze, bool hard);
        public abstract void Morrer(Vector3 push, float amount);

        protected void Som(AudioClip clip, float volume, float reach = 40f, float pitch = 0f) => Sfx.At(E.Centro, clip, volume, reach, pitch);
    }

    /// <summary>Esqueleto, besteiro, brutamontes e o Rei: o mesmo esqueleto humanoide dos jogadores.</summary>
    sealed class CorpoHumano : CorpoInimigo
    {
        readonly Boneco _body;
        readonly Transform _weapon, _eyes, _head;
        Transform _aim;
        float _aimUntil, _headFly = -1f, _headTime;
        Vector3 _headFrom, _headTo;
        bool _twoHands, _gone;
        Renderer[] _all;

        public CorpoHumano(Inimigo e) : base(e)
        {
            float scale = e.Kind switch { Bicho.Brutamontes => 1.38f, Bicho.Rei => 1.85f, Bicho.Carcereiro => 1.72f, Bicho.Xerife => 1.6f, _ => 1f };
            _body = Boneco.Criar(Root, e.Kind == Bicho.Carcereiro ? "brutamontes" : e.Dados.Fala, scale);
            _weapon = Kit.Group(Root, "Arma");
            Material iron = Mats.Var("castelo_ferro", new Color(1.2f, 1.2f, 1.25f), 2f, 0.4f), wood = Mats.Var("castelo_madeira", Color.white, 2f), gold = Mats.Var("arma_metal", new Color(1.2f, 0.85f, 0.35f), 2f, 0.2f);
            Zone(e.transform, Vector3.up * e.Dados.Height * 0.5f, e.Raio, false, e.Dados.Height * 0.95f);
            switch (e.Kind)
            {
                case Bicho.Esqueleto:
                    Kit.Blade(_weapon, Vector3.forward * 0.08f, 0.075f, 0.025f, 0.85f, iron);
                    Kit.Box(_weapon, Vector3.forward * 0.07f, new Vector3(0.2f, 0.04f, 0.04f), iron);
                    Kit.Tube(_weapon, Vector3.back * 0.02f, 0.017f, 0.18f, wood, new Vector3(90f, 0f, 0f));
                    _body.Hold("SegurarEspada");
                    break;
                case Bicho.Besteiro:
                    Kit.Box(_weapon, new Vector3(0f, 0f, 0.1f), new Vector3(0.05f, 0.07f, 0.6f), wood);
                    foreach (int s in new[] { -1, 1 }) Kit.Box(_weapon, new Vector3(s * 0.17f, 0.02f, 0.34f), new Vector3(0.34f, 0.03f, 0.035f), iron, new Vector3(0f, s * 24f, 0f));
                    Kit.Tube(_weapon, new Vector3(0f, 0.045f, 0.2f), 0.009f, 0.5f, Mats.Glow(new Color(1f, 0.3f, 0.1f), 2f), new Vector3(90f, 0f, 0f), 1f, 6);
                    _body.Hold("SegurarArma");
                    break;
                case Bicho.Brutamontes:
                    Kit.Tube(_weapon, new Vector3(0f, 0f, 0.35f), 0.035f, 1.5f, wood, new Vector3(90f, 0f, 0f));
                    Kit.Box(_weapon, new Vector3(0f, 0f, 1.05f), new Vector3(0.36f, 0.62f, 0.36f), iron);
                    foreach (int s in new[] { -1, 1 }) Kit.Tube(_weapon, new Vector3(0f, s * 0.37f, 1.05f), 0.1f, 0.16f, iron, new Vector3(s > 0 ? 0f : 180f, 0f, 0f), 0.1f, 6);
                    _body.Hold("SegurarEspada");
                    // O ponto brilhante nas costas entrega a fraqueza.
                    Kit.Ball(e.transform, new Vector3(0f, 1.55f, -0.62f), new Vector3(0.34f, 0.42f, 0.16f), Mats.Glow(new Color(1f, 0.45f, 0.1f), 3f));
                    break;
                case Bicho.Carcereiro:
                {
                    // Bola de ferro na ponta da corrente, capuz e um molho de chaves que não abre nada.
                    Kit.Tube(_weapon, new Vector3(0f, 0f, 0.1f), 0.045f, 0.8f, wood, new Vector3(90f, 0f, 0f));
                    for (int i = 0; i < 6; i++) Kit.Ring(_weapon, new Vector3(0f, 0f, 0.55f + i * 0.14f), 0.08f, iron, 0.35f, new Vector3(0f, 0f, i * 90f));
                    Transform ball = Kit.Ball(_weapon, new Vector3(0f, 0f, 1.6f), 0.62f, iron);
                    for (int i = 0; i < 10; i++) Kit.Tube(_weapon, ball.localPosition + Quaternion.Euler(i * 47f, i * 83f, 0f) * Vector3.forward * 0.34f, 0.06f, 0.2f, iron, Quaternion.FromToRotation(Vector3.up, Quaternion.Euler(i * 47f, i * 83f, 0f) * Vector3.forward).eulerAngles, 0.05f, 5);
                    Kit.Ball(_weapon, ball.localPosition, 0.66f, Mats.Add(new Color(1f, 0.45f, 0.1f, 0.35f)));
                    _body.Hold("SegurarEspada");
                    Transform top = _body.Cabeca != null ? _body.Cabeca : e.transform;
                    Transform hood = Kit.Tube(top, Vector3.zero, 0.24f, 0.55f, Mats.Var("castelo_tecido", new Color(0.35f, 0.06f, 0.07f), 2f), default, 0.12f, 10);
                    hood.position = top.position + Vector3.up * 0.32f * scale; hood.rotation = Quaternion.identity;
                    foreach (int s in new[] { -1, 1 }) { Transform eye = Kit.Ball(top, Vector3.zero, 0.07f, Mats.Glow(new Color(1f, 0.6f, 0.15f), 5f)); eye.position = top.position + new Vector3(s * 0.1f, 0.12f, 0f) * scale - Vector3.forward * 0.22f * scale; }
                    Kit.Ring(e.transform, new Vector3(0.55f, 1.35f, 0.3f), 0.16f, gold, 0.2f, new Vector3(90f, 0f, 0f));
                    break;
                }
                case Bicho.Saqueador:
                    Kit.Tube(_weapon, new Vector3(0f, 0f, 0.25f), 0.03f, 0.95f, wood, new Vector3(90f, 0f, 0f));
                    Kit.Box(_weapon, new Vector3(0f, 0.15f, 0.62f), new Vector3(0.05f, 0.34f, 0.3f), Mats.Var("ermo_lata", Color.white, 1.5f)); Kit.Box(_weapon, new Vector3(0f, 0.33f, 0.62f), new Vector3(0.025f, 0.06f, 0.4f), iron);
                    for (int i = 0; i < 3; i++) Kit.Tube(_weapon, new Vector3(0f, -0.08f, 0.52f + i * 0.09f), 0.025f, 0.14f, iron, new Vector3(180f, 0f, 0f), 0.05f, 5);
                    _body.Hold("SegurarEspada");
                    break;
                case Bicho.Bandoleiro: case Bicho.Xerife:
                {
                    // Carabina de alavanca; a do Xerife tem dois canos e brilha.
                    bool boss = e.Kind == Bicho.Xerife;
                    float g = boss ? 1.5f : 1f;
                    Kit.Box(_weapon, new Vector3(0f, -0.02f, -0.12f) * g, new Vector3(0.06f, 0.12f, 0.34f) * g, wood, new Vector3(-10f, 0f, 0f)); Kit.Box(_weapon, new Vector3(0f, 0.02f, 0.14f) * g, new Vector3(0.065f, 0.1f, 0.26f) * g, boss ? gold : iron);
                    foreach (int s in boss ? new[] { -1, 1 } : new[] { 0 }) Kit.Tube(_weapon, new Vector3(s * 0.035f, 0.045f, 0.52f) * g, 0.024f * g, 0.62f * g, iron, new Vector3(90f, 0f, 0f), 1f, 8);
                    Kit.Box(_weapon, new Vector3(0f, 0f, 0.42f) * g, new Vector3(0.055f, 0.05f, 0.34f) * g, wood); Kit.Ring(_weapon, new Vector3(0f, -0.07f, 0.1f) * g, 0.06f * g, iron, 0.3f, new Vector3(0f, 0f, 90f));
                    if (boss) Kit.Box(_weapon, new Vector3(0f, 0.09f, 0.16f) * g, new Vector3(0.03f, 0.03f, 0.3f), Mats.Glow(new Color(1f, 0.55f, 0.1f), 4f));
                    _body.Hold("SegurarArma");
                    break;
                }
                case Bicho.Rei:
                    Kit.Blade(_weapon, Vector3.forward * 0.15f, 0.3f, 0.07f, 2.3f, Mats.Var("arma_metal", new Color(0.75f, 0.7f, 0.95f), 1.5f, 0.2f));
                    Kit.Box(_weapon, Vector3.forward * 0.8f, new Vector3(0.05f, 0.09f, 1.3f), Mats.Glow(new Color(0.65f, 0.25f, 1f), 3f));
                    Kit.Box(_weapon, Vector3.forward * 0.13f, new Vector3(0.75f, 0.12f, 0.12f), gold);
                    Kit.Tube(_weapon, Vector3.back * 0.12f, 0.045f, 0.5f, wood, new Vector3(90f, 0f, 0f));
                    _body.Hold("SegurarEspada");
                    _head = _body.TirarCabeca(Root);
                    _head.localScale = Vector3.one * scale;
                    if (_body.Cabeca != null)
                    {
                        // Chama roxa no lugar da cabeça.
                        var light = Kit.Group(Root, "Chama", Vector3.up * 3f).gameObject.AddComponent<Light>();
                        light.color = new Color(0.65f, 0.3f, 1f); light.range = 9f; light.intensity = 12f; light.shadows = LightShadows.None;
                    }
                    break;
            }
            if (e.Kind != Bicho.Rei)
            {
                float size = e.Kind == Bicho.Brutamontes ? 0.42f : e.Kind is Bicho.Carcereiro or Bicho.Xerife ? 0.62f : 0.3f;
                Alvo head = Zone(_body.Cabeca != null ? _body.Cabeca : e.transform, _body.Cabeca != null ? Vector3.zero : Vector3.up * 1.6f, size * 0.62f, e.Kind != Bicho.Brutamontes);
                head.transform.position += Vector3.up * 0.1f * scale;
            }
        }

        protected override void Move(float speed, float dt)
        {
            _body.Walk(speed / _body.transform.localScale.y, true);
            Vector3 fore = _body.DirecaoDaMao, hand = _body.MaoDireita;
            Quaternion face = E.transform.rotation;
            if (_gone)
            {
                // Dentro da Fenda: só um rastro roxo entrega por onde ele anda.
                Vector3 foot = E.transform.position + Random.insideUnitSphere * 0.7f; foot.y = E.transform.position.y + 0.1f;
                Fx.Glow(foot, Vector3.up * Random.Range(0.6f, 2.2f), new Color(0.65f, 0.25f, 1f), 0.34f, 0.5f);
            }
            _weapon.SetPositionAndRotation(hand, E.Kind is Bicho.Besteiro or Bicho.Bandoleiro or Bicho.Xerife ? face : Quaternion.LookRotation((fore * 0.75f + Vector3.up * 0.5f).normalized, face * Vector3.right));
            if (_aim != null && Time.time > _aimUntil) { Object.Destroy(_aim.gameObject); _aim = null; }
            if (E.Kind != Bicho.Rei) return;
            Vector3 neck = _body.Cabeca != null ? _body.Cabeca.position : E.Topo;
            bool fury = E.Tem(Mal.Furia);
            if (!_gone) for (int i = 0; i < (fury ? 3 : 1); i++) Fx.Glow(neck + Random.insideUnitSphere * 0.12f, Vector3.up * Random.Range(1f, 2.6f), fury ? new Color(1f, 0.2f, 0.35f) : new Color(0.6f, 0.25f, 1f), fury ? 0.55f : 0.4f, 0.45f);
            HeadStep(dt);
        }

        void Sumir(bool gone)
        {
            if (_gone == gone || Root == null) return;
            _gone = gone;
            _all ??= Root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in _all) if (r != null) r.forceRenderingOff = gone;
            foreach (Light l in Root.GetComponentsInChildren<Light>(true)) l.enabled = !gone;
            foreach (Alvo zone in E.Zonas) if (zone != null) zone.GetComponent<Collider>().enabled = !gone;
        }

        void HeadStep(float dt)
        {
            if (_head == null) return;
            if (_headFly < 0f)
            {
                _head.gameObject.SetActive(true);
                _head.SetPositionAndRotation(_body.MaoEsquerda + Vector3.down * 0.12f, E.transform.rotation);
                return;
            }
            _headFly += dt / _headTime;
            if (_headFly >= 1f)
            {
                _head.gameObject.SetActive(false);
                if (_headFly > 2f) _headFly = -1f;
                return;
            }
            Vector3 at = Vector3.Lerp(_headFrom, _headTo, _headFly) + Vector3.up * Mathf.Sin(_headFly * Mathf.PI) * 6f;
            _head.position = at;
            _head.Rotate(700f * dt, 260f * dt, 0f, Space.World);
            Fx.Glow(at, Random.insideUnitSphere, new Color(0.7f, 0.3f, 1f), 0.45f, 0.4f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            switch (ato)
            {
                case Fenda.Ato.Golpe:
                    _body.Play("Preparar");
                    Fx.Glow(_weapon.position + _weapon.forward * 0.7f, Vector3.zero, new Color(1f, 0.25f, 0.1f), 0.7f, seconds);
                    Som(ProceduralAudio.WarnMelee(), 0.45f, 22f);
                    Partida.Atual.Depois(seconds - 0.08f, () => { if (_body != null && E.Vivo) { _body.Play("Golpe1", 1.3f); Som(ProceduralAudio.Swing(1), 0.45f, 20f); } });
                    break;
                case Fenda.Ato.Mira:
                    _body.Play("Mirar");
                    if (_aim != null) Object.Destroy(_aim.gameObject);
                    _aim = Kit.Box(E.transform, new Vector3(0f, 1.25f, 9f), new Vector3(0.025f, 0.025f, 17f), Mats.Add(new Color(1f, 0.15f, 0.05f, 0.55f)));
                    _aimUntil = Time.time + seconds;
                    Som(ProceduralAudio.WarnShot(), 0.5f, 35f);
                    break;
                case Fenda.Ato.Arremesso:
                    _body.Play("Preparar");
                    Fx.Glow(_weapon.position + Vector3.up * 0.4f, Vector3.zero, new Color(1f, 0.75f, 0.3f), 0.8f, seconds);
                    Som(ProceduralAudio.WarnShot(), 0.55f, 35f, 0.75f);
                    Partida.Atual.Depois(seconds - 0.08f, () => { if (_body != null && E.Vivo) _body.Play("Golpe1", 1.4f); });
                    break;
                case Fenda.Ato.Duelo:
                    _body.Play("Mirar");
                    if (_aim != null) Object.Destroy(_aim.gameObject);
                    _aim = Kit.Box(E.transform, new Vector3(0f, E.Dados.Height * 0.62f, 16f), new Vector3(0.07f, 0.07f, 31f), Mats.Add(new Color(1f, 0.1f, 0.05f, 0.85f)));
                    _aimUntil = Time.time + seconds;
                    Som(ProceduralAudio.Bell(), 1f, 90f, 0.6f);
                    Partida.Atual.Depois(seconds * 0.75f, () => { if (_weapon != null && E.Vivo) { Fx.Glow(_weapon.position + E.transform.forward * 0.8f, Vector3.zero, Fx.Gold, 1.8f, 0.3f); Som(ProceduralAudio.Ready(), 0.9f, 70f, 0.8f); } });
                    break;
                case Fenda.Ato.Misseis:
                    Fx.Warn(a, b.x, seconds, new Color(1f, 0.35f, 0.1f));
                    QuedaDeBomba.Criar(E.Topo, a, seconds, new Color(1f, 0.45f, 0.1f), 0.26f, true);
                    Som(ProceduralAudio.Hiss(), 0.5f, 50f, 1.6f);
                    break;
                case Fenda.Ato.Pancada:
                    _body.Play("Erguer");
                    Fx.Warn(a, b.x, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 0.7f);
                    Partida.Atual.Depois(seconds - 0.14f, () => { if (_body != null && E.Vivo) _body.Play("Golpe3", 1.5f); });
                    break;
                case Fenda.Ato.Corrente:
                    _body.Play("Preparar");
                    Fx.WarnLane(a, b, 2f, 18f, seconds);
                    Som(ProceduralAudio.Chain(), 0.9f, 60f);
                    Partida.Atual.Depois(seconds, () =>
                    {
                        if (_body == null || !E.Vivo) return;
                        _body.Play("Golpe1");
                        Vector3 from = _body.MaoDireita, to = a + b * 18f + Vector3.up * 1.1f;
                        for (int i = 0; i < 24; i++) Fx.Sparks(Vector3.Lerp(from, to, i / 24f), Vector3.up, Fx.Gold, 2, 0.5f);
                        Fx.Line(from, to, new Color(0.9f, 0.75f, 0.55f, 1f), 0.16f, 0.45f);
                        Som(ProceduralAudio.Clang(), 0.9f, 60f, 0.7f);
                    });
                    break;
                case Fenda.Ato.Giro:
                    _body.Play("Erguer");
                    Fx.Warn(a, b.x, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 0.8f, 60f);
                    for (int i = 0; i < 3; i++)
                    {
                        float late = seconds + i * 0.62f;
                        Partida.Atual.Depois(late - 0.1f, () => { if (_body != null && E.Vivo) { _body.Play("Golpe3", 1.5f); Som(ProceduralAudio.Swing(2), 0.9f, 50f, 0.6f); } });
                        if (i > 0) Fx.Warn(a, b.x, late);
                    }
                    break;
                case Fenda.Ato.Espadada:
                    _body.Play("Erguer");
                    Fx.Warn(a, b.x, seconds, new Color(1f, 0.15f, 0.3f));
                    Som(ProceduralAudio.WarnHeavy(), 0.8f, 60f);
                    Partida.Atual.Depois(seconds - 0.14f, () => { if (_body != null && E.Vivo) _body.Play("Golpe3", 1.3f); });
                    break;
                case Fenda.Ato.Investida:
                    _body.Play("Preparar");
                    Fx.WarnLane(a, b, 3.4f, 20f, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 0.8f, 60f, 1.3f);
                    Partida.Atual.Depois(seconds, () => { if (_body != null && E.Vivo) Som(ProceduralAudio.Dash(), 1f, 60f, 0.55f); });
                    break;
                case Fenda.Ato.Corte:
                    _body.Play("Erguer");
                    Fx.WarnLane(a, b, 2.6f, 26f, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 0.8f, 70f, 0.8f);
                    Partida.Atual.Depois(seconds - 0.14f, () => { if (_body != null && E.Vivo) _body.Play("Golpe3", 1.4f); });
                    // O corte corre pelo chão a partir da espada.
                    for (int i = 0; i < 13; i++)
                    {
                        Vector3 spot = a + b * (1.5f + i * 2f);
                        int step = i;
                        Partida.Atual.Depois(seconds + i * 0.012f, () =>
                        {
                            Fx.Line(spot - b, spot + b + Vector3.up * 0.1f, new Color(0.75f, 0.35f, 1f, 1f), 0.5f, 0.3f);
                            Fx.Line(spot, spot + Vector3.up * 2.2f - b * 0.6f, new Color(0.9f, 0.6f, 1f, 0.9f), 0.35f, 0.22f);
                            if (step % 2 == 0) Fx.Chips(spot, Vector3.up, new Color(0.5f, 0.45f, 0.5f), 4, 0.14f, 1.5f);
                        });
                    }
                    Partida.Atual.Depois(seconds, () => { Som(ProceduralAudio.Smash(), 0.8f, 70f, 1.2f); Fx.ShakeAt(a, 0.6f, 40f); });
                    break;
                case Fenda.Ato.Some:
                    if (!_gone) _body.Play("Invocar");
                    Fx.Ring(a + Vector3.up * 0.1f, 4f, 0.3f, new Color(0.7f, 0.3f, 1f, 1f), seconds, 0.18f);
                    Som(ProceduralAudio.Roar(), 0.6f, 80f, 1.3f);
                    Partida.Atual.Depois(seconds, () => { if (_body == null || !E.Vivo) return; Fx.Play(FxKind.Rift, E.Centro, Vector3.up, 2f); Sumir(true); });
                    break;
                case Fenda.Ato.Surge:
                    Fx.Warn(a, b.x, seconds, new Color(0.7f, 0.2f, 1f));
                    Fx.Play(FxKind.Rift, a + Vector3.up * 1.5f, Vector3.up, 2f);
                    Som(ProceduralAudio.WarnHeavy(), 0.9f, 80f, 1.2f);
                    Partida.Atual.Depois(seconds - 0.18f, () => { if (_body == null || !E.Vivo) return; Sumir(false); _body.Play("Golpe3", 1.4f); Som(ProceduralAudio.Swing(2), 1f, 60f, 0.6f); });
                    break;
                case Fenda.Ato.Invocar:
                    _body.Play("Invocar");
                    Fx.Ring(a + Vector3.up * 0.1f, 5.5f, 0.5f, new Color(0.7f, 0.3f, 1f, 1f), seconds, 0.15f);
                    Som(ProceduralAudio.Roar(), 0.7f, 80f, 0.85f);
                    break;
                case Fenda.Ato.Cabeca:
                    _body.Play("Golpe1");
                    Fx.Warn(a, b.x, seconds, new Color(0.7f, 0.2f, 1f));
                    _headFrom = _body.MaoEsquerda; _headTo = a + Vector3.up * 0.3f; _headTime = seconds; _headFly = 0f;
                    Som(ProceduralAudio.Whistle(), 0.8f, 70f);
                    break;
                case Fenda.Ato.Urro:
                    _body.Play("Invocar");
                    Som(ProceduralAudio.Roar(), 1f, 100f);
                    Fx.Ring(E.Centro, 0.5f, 14f, new Color(1f, 0.15f, 0.35f, 1f), 0.9f, 0.12f);
                    Fx.ShakeAt(E.Centro, 1f, 40f);
                    break;
            }
        }

        public override void Impacto(float freeze, bool hard)
        {
            _body.Impact(E.Grande ? 0f : freeze + 0.03f);
            if (hard && !E.Grande) _body.Play("Dano");
        }

        public override void Morrer(Vector3 push, float amount)
        {
            Color c = E.Kind == Bicho.Esqueleto ? new Color(0.9f, 0.87f, 0.75f) : new Color(0.45f, 0.42f, 0.4f);
            Fx.Chips(E.Centro, push.normalized + Vector3.up * 0.5f, c, E.Chefe ? 90 : 16, E.Chefe ? 0.25f : 0.1f, 1.6f);
            Som(E.Kind == Bicho.Esqueleto ? ProceduralAudio.Bones() : ProceduralAudio.Scrap(), 0.75f);
            if (_aim != null) Object.Destroy(_aim.gameObject);
            if (E.Chefe)
            {
                Fx.Boom(E.Centro, 6f, new Color(0.7f, 0.3f, 1f), true);
                Som(ProceduralAudio.Roar(), 1f, 120f, 0.6f);
            }
            _weapon.SetParent(null, true);
            var fall = _weapon.gameObject.AddComponent<Rigidbody>();
            _weapon.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.1f, 0.1f, 0.8f);
            _weapon.gameObject.layer = Camadas.Solto;
            fall.linearVelocity = push * 0.5f + Vector3.up * 3f;
            fall.angularVelocity = Random.insideUnitSphere * 9f;
            Object.Destroy(_weapon.gameObject, 2.6f);
            _body.Corpse(push);
        }
    }

    /// <summary>Base das máquinas: peças soltas que se mexem uma a uma e voam quando quebram.</summary>
    abstract class CorpoMaquina : CorpoInimigo
    {
        protected Renderer[] Parts;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _flash;
        protected float Shake, Phase;
        protected float Speed;

        protected static Material Plate(Color c) => Mats.Var("robo_chapa", c, 1.2f);
        protected static Material Steel => Mats.Var("cidade_metal", new Color(0.55f, 0.58f, 0.68f), 1.2f);
        protected static Material Dark => Mats.Var("cidade_metal", new Color(0.25f, 0.26f, 0.32f), 1.5f);
        protected static Material Neon(Color c, float power = 3f) => Mats.Glow(c, power);

        protected CorpoMaquina(Inimigo e) : base(e) { }
        protected void Ready() => Parts = Root.GetComponentsInChildren<Renderer>(true);

        protected override void Move(float speed, float dt)
        {
            Speed = Mathf.Lerp(Speed, speed, 1f - Mathf.Exp(-8f * dt));
            Phase += Speed * dt;
            Shake = Mathf.MoveTowards(Shake, 0f, dt * 5f);
            Root.localPosition = Random.insideUnitSphere * Shake * 0.09f;
            Animate(dt);
            if (_flash <= 0f) return;
            _flash -= dt;
            Boneco.Paint(Parts, _block, _flash > 0f);
        }

        protected abstract void Animate(float dt);

        public override void Impacto(float freeze, bool hard)
        {
            _flash = 0.07f;
            if (!E.Chefe) Shake = hard ? 1.4f : 0.7f;
        }

        public override void Morrer(Vector3 push, float amount)
        {
            Fx.Boom(E.Centro, E.Chefe ? 9f : 1.6f, new Color(1f, 0.55f, 0.2f), E.Chefe);
            Som(ProceduralAudio.Scrap(), E.Chefe ? 1f : 0.7f, 60f, E.Chefe ? 0.6f : 0f);
            int made = 0;
            foreach (Renderer part in Parts)
            {
                if (part == null || !part.enabled || part.bounds.size.magnitude < 0.12f * E.Raio * 2f || made++ > (E.Chefe ? 60 : 12)) continue;
                Transform t = part.transform;
                t.SetParent(null, true);
                t.gameObject.layer = Camadas.Solto;
                part.SetPropertyBlock(null);
                t.gameObject.AddComponent<BoxCollider>();
                var body = t.gameObject.AddComponent<Rigidbody>();
                body.mass = 2f;
                body.linearVelocity = push * 0.6f + (t.position - E.Centro).normalized * Random.Range(1f, 5f) + Vector3.up * Random.Range(2f, 6f);
                body.angularVelocity = Random.insideUnitSphere * 10f;
                Object.Destroy(t.gameObject, Random.Range(1.8f, E.Chefe ? 6f : 3f));
            }
        }
    }

    sealed class CorpoRobo : CorpoMaquina
    {
        readonly Transform _torso, _head, _armL, _armR, _legL, _legR, _barrel;
        readonly Material _eye;
        float _aim;

        public CorpoRobo(Inimigo e) : base(e)
        {
            Material body = Plate(new Color(0.55f, 0.72f, 1f)), pink = Neon(new Color(1f, 0.2f, 0.6f));
            _torso = Kit.Group(Root, "Tronco", Vector3.up * 1.15f);
            Kit.Box(_torso, Vector3.zero, new Vector3(0.62f, 0.55f, 0.42f), body);
            Kit.Box(_torso, new Vector3(0f, 0.05f, 0.215f), new Vector3(0.36f, 0.08f, 0.02f), pink);
            Kit.Box(_torso, new Vector3(0f, -0.36f, 0f), new Vector3(0.3f, 0.18f, 0.25f), Dark);
            _head = Kit.Group(_torso, "Cabeca", Vector3.up * 0.45f);
            Kit.Box(_head, Vector3.zero, new Vector3(0.36f, 0.27f, 0.32f), body);
            _eye = new Material(Mats.Glow(new Color(0.2f, 0.9f, 1f), 4f));
            Kit.Box(_head, new Vector3(0f, 0.02f, 0.165f), new Vector3(0.26f, 0.07f, 0.02f), _eye);
            Kit.Tube(_head, new Vector3(0.12f, 0.22f, 0f), 0.01f, 0.2f, Steel);
            Kit.Ball(_head, new Vector3(0.12f, 0.33f, 0f), 0.045f, pink);
            Transform Arm(int s)
            {
                Transform arm = Kit.Group(_torso, "Braco", new Vector3(s * 0.4f, 0.14f, 0f));
                Kit.Ball(arm, Vector3.zero, 0.2f, Dark);
                Kit.Box(arm, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.36f, 0.14f), body);
                return arm;
            }
            _armL = Arm(-1); _armR = Arm(1);
            _barrel = Kit.Group(_armR, "Arma", new Vector3(0f, -0.42f, 0f));
            Kit.Box(_barrel, Vector3.zero, new Vector3(0.14f, 0.34f, 0.16f), Steel);
            Kit.Tube(_barrel, Vector3.down * 0.26f, 0.045f, 0.22f, Neon(new Color(0.2f, 0.8f, 1f), 2f));
            Transform Leg(int s)
            {
                Transform leg = Kit.Group(Root, "Perna", new Vector3(s * 0.18f, 0.72f, 0f));
                Kit.Box(leg, Vector3.down * 0.2f, new Vector3(0.14f, 0.38f, 0.16f), Dark);
                Kit.Box(leg, Vector3.down * 0.52f, new Vector3(0.17f, 0.3f, 0.19f), body);
                Kit.Box(leg, new Vector3(0f, -0.68f, 0.05f), new Vector3(0.2f, 0.08f, 0.32f), Dark);
                return leg;
            }
            _legL = Leg(-1); _legR = Leg(1);
            Ready();
            Zone(e.transform, Vector3.up * 0.9f, 0.45f, false, 1.7f);
            Zone(_head, Vector3.zero, 0.27f, true);
        }

        protected override void Animate(float dt)
        {
            float swing = Mathf.Sin(Phase * 2.3f) * Mathf.Clamp01(Speed / 2f) * 34f;
            _legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            _aim = Mathf.MoveTowards(_aim, 0.35f, dt * 0.7f);
            _armR.localRotation = Quaternion.Euler(-90f * Mathf.Clamp01(_aim), 0f, 0f);
            _armL.localRotation = Quaternion.Euler(swing * 0.7f - 18f, 0f, 0f);
            _torso.localPosition = Vector3.up * (1.15f + Mathf.Abs(Mathf.Sin(Phase * 2.3f)) * 0.04f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Fenda.Ato.Rajada) return;
            _aim = 1.7f;
            Fx.Glow(_barrel.position, Vector3.zero, new Color(1f, 0.2f, 0.3f), 0.8f, seconds);
            Fx.Line(E.Centro, b, new Color(1f, 0.1f, 0.3f, 0.6f), 0.025f, seconds);
            Som(ProceduralAudio.WarnShot(), 0.45f, 35f, 1.35f);
        }
    }

    sealed class CorpoDrone : CorpoMaquina
    {
        readonly Transform _hull;
        readonly List<Transform> _rotors = new List<Transform>();
        readonly Transform _bay;
        float _bob = Random.value * 6f;

        public CorpoDrone(Inimigo e) : base(e)
        {
            _hull = Kit.Group(Root, "Casco");
            Kit.Ball(_hull, Vector3.zero, new Vector3(0.72f, 0.4f, 0.72f), Plate(new Color(1f, 0.62f, 0.8f)));
            Kit.Tube(_hull, Vector3.zero, 0.39f, 0.07f, Neon(new Color(1f, 0.2f, 0.65f), 2.4f));
            Kit.Ball(_hull, new Vector3(0f, -0.04f, 0.3f), 0.2f, Neon(new Color(0.2f, 0.9f, 1f), 4f));
            _bay = Kit.Ball(_hull, Vector3.down * 0.24f, 0.24f, Neon(new Color(1f, 0.3f, 0.2f), 2f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 0.62f;
                Transform arm = Kit.Box(_hull, at * 0.6f, new Vector3(0.05f, 0.05f, 0.5f), Steel);
                arm.localRotation = Quaternion.LookRotation(at);
                Transform rotor = Kit.Group(_hull, "Helice", at + Vector3.up * 0.07f);
                Kit.Box(rotor, Vector3.zero, new Vector3(0.5f, 0.012f, 0.05f), Dark);
                Kit.Ring(rotor, Vector3.zero, 0.27f, Dark, 0.1f);
                _rotors.Add(rotor);
            }
            Ready();
            Zone(e.transform, Vector3.zero, 0.62f, false);
        }

        protected override void Animate(float dt)
        {
            _bob += dt;
            foreach (Transform r in _rotors) r.Rotate(0f, 1500f * dt, 0f);
            _hull.localPosition = Vector3.up * Mathf.Sin(_bob * 2.4f) * 0.16f;
            _hull.localRotation = Quaternion.Euler(Mathf.Clamp(Speed * 4f, 0f, 24f), 0f, Mathf.Sin(_bob * 1.7f) * 5f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Fenda.Ato.Bomba) return;
            Fx.Warn(a, b.x, seconds, new Color(1f, 0.15f, 0.5f));
            Som(ProceduralAudio.Whistle(), 0.6f, 40f, 1.2f);
            QuedaDeBomba.Criar(_bay.position, a, seconds, new Color(1f, 0.3f, 0.6f), 0.28f, false);
        }
    }

    /// <summary>Bomba ou míssil caindo até a marca. Só visual: o host cuida do dano.</summary>
    sealed class QuedaDeBomba : MonoBehaviour
    {
        Vector3 _from, _to;
        float _t, _time;
        Color _color;
        bool _arc;

        public static void Criar(Vector3 from, Vector3 to, float seconds, Color color, float size, bool arc)
        {
            var b = new GameObject("Bomba").AddComponent<QuedaDeBomba>();
            b._from = from; b._to = to; b._time = seconds; b._color = color; b._arc = arc;
            b.transform.position = from;
            Kit.Tube(b.transform, Vector3.zero, size * 0.4f, size * 1.6f, Mats.Var("robo_chapa", new Color(0.8f, 0.8f, 0.9f), 1.5f), new Vector3(90f, 0f, 0f), 0.5f);
            Kit.Ball(b.transform, Vector3.back * size * 0.8f, size * 0.7f, Mats.Glow(color, 4f));
        }

        void Update()
        {
            _t += Time.deltaTime / _time;
            if (_t >= 1f) { Destroy(gameObject); return; }
            Vector3 next = Vector3.Lerp(_from, _to, _arc ? _t : Mathf.Lerp(_t, _t * _t, 0.6f)) + (_arc ? Vector3.up * Mathf.Sin(_t * Mathf.PI) * 15f : Vector3.zero);
            Vector3 way = next - transform.position;
            if (way.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(way);
            transform.position = next;
            Fx.Glow(next, Vector3.zero, _color, _arc ? 0.4f : 0.22f, 0.35f);
        }
    }

    sealed class CorpoCao : CorpoMaquina
    {
        readonly Transform _spine, _head, _jaw;
        readonly Transform[] _legs = new Transform[4], _shins = new Transform[4];
        float _crouch, _leap;

        public CorpoCao(Inimigo e) : base(e)
        {
            Material body = Plate(new Color(0.75f, 0.68f, 0.95f)), red = Neon(new Color(1f, 0.15f, 0.25f), 4f);
            _spine = Kit.Group(Root, "Corpo", Vector3.up * 0.68f);
            Kit.Box(_spine, new Vector3(0f, 0f, 0.22f), new Vector3(0.4f, 0.36f, 0.46f), body);
            Kit.Box(_spine, new Vector3(0f, 0.02f, -0.26f), new Vector3(0.3f, 0.28f, 0.5f), Dark);
            Kit.Box(_spine, new Vector3(0f, 0.2f, 0f), new Vector3(0.07f, 0.05f, 0.9f), Neon(new Color(1f, 0.25f, 0.6f), 2.5f));
            _head = Kit.Group(_spine, "Cabeca", new Vector3(0f, 0.18f, 0.52f));
            Kit.Box(_head, new Vector3(0f, 0.03f, 0.1f), new Vector3(0.26f, 0.2f, 0.32f), body);
            Kit.Box(_head, new Vector3(0f, 0.02f, 0.32f), new Vector3(0.15f, 0.1f, 0.22f), Steel);
            foreach (int s in new[] { -1, 1 }) { Kit.Ball(_head, new Vector3(s * 0.08f, 0.07f, 0.265f), 0.06f, red); Kit.Tube(_head, new Vector3(s * 0.1f, 0.19f, 0f), 0.045f, 0.18f, Dark, new Vector3(-16f, 0f, 0f), 0.1f, 4); }
            _jaw = Kit.Group(_head, "Mandibula", new Vector3(0f, -0.05f, 0.2f));
            Kit.Box(_jaw, new Vector3(0f, -0.02f, 0.1f), new Vector3(0.13f, 0.05f, 0.24f), Steel);
            Kit.Tube(_spine, new Vector3(0f, 0.17f, -0.6f), 0.02f, 0.36f, Steel, new Vector3(-50f, 0f, 0f), 0.3f, 6);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.2f : 0.2f, z = i < 2 ? 0.32f : -0.4f;
                _legs[i] = Kit.Group(_spine, "Coxa", new Vector3(x, -0.06f, z));
                Kit.Box(_legs[i], Vector3.down * 0.14f, new Vector3(0.1f, 0.32f, 0.14f), body);
                _shins[i] = Kit.Group(_legs[i], "Canela", Vector3.down * 0.29f);
                Kit.Box(_shins[i], Vector3.down * 0.14f, new Vector3(0.07f, 0.3f, 0.08f), Steel);
            }
            Ready();
            Zone(_spine, Vector3.zero, 0.5f, false);
            Zone(_head, new Vector3(0f, 0.03f, 0.15f), 0.24f, true);
        }

        protected override void Animate(float dt)
        {
            _crouch -= dt; _leap -= dt;
            float gait = Mathf.Clamp01(Speed / 4f);
            _spine.localPosition = Vector3.up * (_crouch > 0f ? 0.42f : 0.68f + Mathf.Abs(Mathf.Sin(Phase * 1.5f)) * 0.1f * gait + (_leap > 0f ? 0.45f : 0f));
            _spine.localRotation = Quaternion.Euler(_leap > 0f ? -14f : Mathf.Sin(Phase * 1.5f) * 7f * gait, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = _leap > 0f ? (i < 2 ? -62f : 58f) : _crouch > 0f ? (i < 2 ? -46f : 30f) : Mathf.Sin(Phase * 1.5f + (i < 2 ? 0f : 2.4f) + (i % 2) * 0.5f) * 44f * gait;
                _legs[i].localRotation = Quaternion.Euler(a, 0f, 0f);
                _shins[i].localRotation = Quaternion.Euler(_crouch > 0f ? 62f : 16f + Mathf.Max(0f, -a) * 0.5f, 0f, 0f);
            }
            _jaw.localRotation = Quaternion.Euler(_crouch > 0f || _leap > 0f ? 34f : 8f + Mathf.Sin(Time.time * 9f) * 6f, 0f, 0f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            if (ato != Fenda.Ato.Bote) return;
            _crouch = seconds;
            Fx.Glow(E.Centro + E.transform.forward * 0.8f, Vector3.zero, new Color(1f, 0.1f, 0.15f), 0.9f, seconds);
            Som(ProceduralAudio.Bark(), 0.6f, 35f);
            Partida.Atual.Depois(seconds, () => { if (E != null && E.Vivo && !E.Tem(Mal.Tonto)) { _leap = 0.42f; Som(ProceduralAudio.Dash(), 0.4f, 20f, 1.4f); } });
        }
    }

    sealed class CorpoGuindaste : CorpoMaquina
    {
        readonly Transform _hips, _torso, _head, _armL, _armR, _hook, _legL, _legR;
        readonly List<Alvo> _leftZones = new List<Alvo>();
        readonly Transform _beamA, _beamB;
        float _stomp = -1f, _stompTime, _laserFrom, _laserTo, _laserT = -1f, _laserTime, _raise;
        bool _double, _oneArm;
        float _high, _highGoal, _highSpeed = 1f, _cast = -1f, _castTime = 1f, _squat;

        public CorpoGuindaste(Inimigo e) : base(e)
        {
            Material yellow = Plate(new Color(1f, 0.72f, 0.15f)), pink = Neon(new Color(1f, 0.2f, 0.6f), 3f), blue = Neon(new Color(0.2f, 0.85f, 1f), 3.5f), weak = Neon(new Color(1f, 0.35f, 0.1f), 4f);
            _hips = Kit.Group(Root, "Quadril", Vector3.up * 3.3f);
            Kit.Box(_hips, Vector3.zero, new Vector3(2.4f, 0.8f, 1.6f), Dark);
            _torso = Kit.Group(_hips, "Tronco", Vector3.up * 0.6f);
            Kit.Tube(_torso, Vector3.up * 0.1f, 0.8f, 0.5f, Steel);
            Kit.Box(_torso, Vector3.up * 1.5f, new Vector3(3.6f, 2.3f, 2.3f), yellow);
            Kit.Box(_torso, new Vector3(0f, 1.2f, 1.18f), new Vector3(2.2f, 0.16f, 0.06f), pink);
            for (int i = -2; i <= 2; i++) Kit.Box(_torso, new Vector3(i * 0.6f, 2f, 1.17f), new Vector3(0.3f, 0.5f, 0.05f), i % 2 == 0 ? Mats.Flat(new Color(0.08f, 0.08f, 0.1f)) : yellow, new Vector3(0f, 0f, 28f));
            foreach (int s in new[] { -1, 1 }) { Kit.Tube(_torso, new Vector3(s * 1.1f, 3.1f, -0.9f), 0.2f, 1.2f, Dark); Kit.Tube(_torso, new Vector3(s * 1.1f, 3.72f, -0.9f), 0.16f, 0.06f, weak); }
            _head = Kit.Group(_torso, "Cabine", new Vector3(0f, 3.1f, 0.5f));
            Kit.Box(_head, Vector3.zero, new Vector3(1.3f, 0.95f, 1.2f), yellow);
            Kit.Box(_head, new Vector3(0f, 0.08f, 0.61f), new Vector3(1f, 0.42f, 0.05f), blue);
            // A lança do guindaste sai das costas.
            Transform boom = Kit.Group(_torso, "Lanca", new Vector3(0f, 2.6f, -1.1f), new Vector3(-52f, 0f, 0f));
            foreach (int s in new[] { -1, 1 }) Kit.Box(boom, new Vector3(s * 0.32f, 0f, 2.6f), new Vector3(0.12f, 0.12f, 5.4f), yellow);
            for (int i = 0; i < 8; i++) Kit.Box(boom, new Vector3(0f, 0f, 0.4f + i * 0.62f), new Vector3(0.75f, 0.07f, 0.08f), Steel, new Vector3(0f, i % 2 == 0 ? 38f : -38f, 0f));
            Kit.Ball(boom, Vector3.forward * 5.4f, 0.35f, pink);
            Transform Arm(int s)
            {
                Transform arm = Kit.Group(_torso, "Braco", new Vector3(s * 2.2f, 2.1f, 0f));
                Kit.Ball(arm, Vector3.zero, 1.15f, Steel);
                Kit.Ball(arm, new Vector3(s * 0.35f, 0f, 0.2f), 0.8f, weak);
                Kit.Box(arm, new Vector3(s * 0.2f, -1.15f, 0f), new Vector3(0.62f, 1.6f, 0.7f), yellow);
                Kit.Ball(arm, new Vector3(s * 0.2f, -2.1f, 0f), 0.75f, Dark);
                Kit.Box(arm, new Vector3(s * 0.2f, -2.9f, 0.3f), new Vector3(0.7f, 1.4f, 0.9f), yellow, new Vector3(-22f, 0f, 0f));
                Alvo joint = Zone(arm, Vector3.zero, 0.85f, true);
                Alvo fore = Zone(arm, new Vector3(s * 0.2f, -2f, 0.1f), 0.8f, false, 3f);
                if (s < 0) { _leftZones.Add(joint); _leftZones.Add(fore); }
                return arm;
            }
            _armL = Arm(-1); _armR = Arm(1);
            _hook = Kit.Group(_armL, "Gancho", new Vector3(-0.2f, -3.7f, 0.5f));
            Kit.Ring(_hook, Vector3.down * 0.35f, 0.6f, Steel, 0.35f, new Vector3(90f, 0f, 0f));
            Kit.Tube(_armR, new Vector3(0.2f, -3.8f, 0.6f), 0.42f, 0.6f, Dark, new Vector3(0f, 0f, 0f), 0.8f);
            Kit.Ball(_armR, new Vector3(0.2f, -4.1f, 0.6f), 0.5f, pink);
            Transform Leg(int s)
            {
                Transform leg = Kit.Group(_hips, "Perna", new Vector3(s * 1f, -0.1f, 0f));
                Kit.Ball(leg, Vector3.zero, 1f, Steel);
                Kit.Box(leg, Vector3.down * 0.85f, new Vector3(0.75f, 1.3f, 0.85f), yellow);
                Kit.Ball(leg, Vector3.down * 1.6f, 0.85f, Dark);
                Kit.Ball(leg, new Vector3(0f, -1.6f, 0.32f), 0.55f, weak);
                Kit.Box(leg, Vector3.down * 2.3f, new Vector3(0.85f, 1.1f, 0.95f), yellow);
                Kit.Box(leg, new Vector3(0f, -3f, 0.25f), new Vector3(1.25f, 0.42f, 2f), Dark);
                Zone(leg, new Vector3(0f, -1.6f, 0.1f), 0.68f, true);
                Zone(leg, Vector3.down * 1.6f, 0.6f, false, 3f);
                return leg;
            }
            _legL = Leg(-1); _legR = Leg(1);
            Zone(_torso, Vector3.up * 1.5f, 1.75f, false);
            Zone(_head, Vector3.zero, 0.8f, true);
            Ready();
            _beamA = Beam(); _beamB = Beam();
        }

        Transform Beam()
        {
            Transform beam = Kit.Group(E.transform, "Feixe", Vector3.up * Guindaste.BeamHeight);
            Kit.Box(beam, Vector3.forward * 0.5f, new Vector3(0.7f, 0.7f, 1f), Mats.Add(new Color(1f, 0.1f, 0.45f, 0.45f)));
            Kit.Box(beam, Vector3.forward * 0.5f, new Vector3(0.24f, 0.24f, 1f), Mats.Add(new Color(1f, 0.85f, 0.95f, 1f)));
            beam.gameObject.SetActive(false);
            return beam;
        }

        protected override void Animate(float dt)
        {
            float gait = Mathf.Clamp01(Speed / 1f), walk = Mathf.Sin(Phase * 0.9f) * 16f * gait;
            float lift = 0f;
            if (_stomp >= 0f)
            {
                _stomp += dt / _stompTime;
                lift = _stomp < 0.88f ? Mathf.SmoothStep(0f, 1f, _stomp / 0.7f) : Mathf.Lerp(1f, 0f, (_stomp - 0.88f) / 0.12f);
                if (_stomp >= 1f) _stomp = -1f;
            }
            _legL.localRotation = Quaternion.Euler(walk, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(-walk - lift * 58f, 0f, 0f);
            _hips.localPosition = Vector3.up * (3.3f + Mathf.Abs(Mathf.Sin(Phase * 0.9f)) * 0.12f * gait + lift * 0.25f + Mathf.Sin(Time.time * 1.3f) * 0.04f);
            _high = Mathf.MoveTowards(_high, _highGoal, dt * _highSpeed);
            _squat = Mathf.MoveTowards(_squat, 0f, dt * 1.6f);
            _hips.localPosition += Vector3.up * (_high * _high * 46f - Mathf.Clamp01(_squat) * 1.1f);
            if (_high > 0.02f) foreach (Transform leg in new[] { _legL, _legR }) { leg.localRotation = Quaternion.Euler(28f, 0f, 0f); if (_high < 0.95f) Fx.Glow(leg.position + Vector3.down * 3f, Vector3.down * 9f, new Color(1f, 0.6f, 0.2f), 1.1f, 0.35f); }
            _raise = Mathf.MoveTowards(_raise, 0f, dt * 0.7f);
            _armR.localRotation = Quaternion.Euler(-walk * 0.6f - Mathf.Clamp01(_raise) * 80f, 0f, 6f);
            if (_cast >= 0f) { _cast += dt / _castTime; if (_cast > 1.5f) _cast = -1f; }
            if (!_oneArm) _armL.localRotation = Quaternion.Slerp(_armL.localRotation, Quaternion.Euler(_cast < 0f ? walk * 0.6f : _cast < 0.9f ? 55f * _cast : -85f, 0f, -6f), dt * (_cast < 0f ? 7f : 16f));
            else
            {
                Vector3 socket = _torso.TransformPoint(-2.2f, 2.1f, 0f);
                if (Random.value < dt * 14f) Fx.Sparks(socket, -_torso.right, new Color(1f, 0.7f, 0.3f), 6, 1.4f, 1.5f);
                if (Random.value < dt * 8f) Fx.Dust(socket, Vector3.up, new Color(0.15f, 0.14f, 0.16f, 0.7f), 1, 1.1f, 1.6f);
            }
            Laser(dt);
        }

        void Laser(float dt)
        {
            if (_laserT < 0f) { if (_beamA.gameObject.activeSelf) { _beamA.gameObject.SetActive(false); _beamB.gameObject.SetActive(false); } return; }
            _laserT += dt;
            float sweep = (_laserT - Guindaste.AimSeconds) / _laserTime;
            if (sweep >= 1f) { _laserT = -1f; return; }
            bool live = sweep >= 0f;
            float yaw = Mathf.Lerp(_laserFrom, _laserTo, Mathf.Clamp01(sweep));
            Place(_beamA, yaw, live);
            Place(_beamB, yaw + 180f, live);
            _beamB.gameObject.SetActive(_double);
            _torso.rotation = Quaternion.Slerp(_torso.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-7f * dt));
            if (live && Mathf.Repeat(_laserT, 0.95f) < dt) Som(ProceduralAudio.Beam(), 0.8f, 80f, 1f);
        }

        void Place(Transform beam, float yaw, bool live)
        {
            beam.gameObject.SetActive(true);
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, from = E.transform.position + Vector3.up * Guindaste.BeamHeight;
            float reach = Physics.Raycast(from + way * 2.5f, way, out RaycastHit wall, Guindaste.BeamLength, Camadas.Solido) ? wall.distance + 2.5f : Guindaste.BeamLength;
            float w = live ? 1f + Mathf.Sin(Time.time * 60f) * 0.15f : 0.12f;
            beam.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            beam.localScale = new Vector3(w, w, reach);
            if (live) Fx.Sparks(from + way * reach, -way, new Color(1f, 0.3f, 0.6f), 3, 1.6f, 1.5f);
        }

        public override void Ato(Ato ato, Vector3 a, Vector3 b, float seconds)
        {
            switch (ato)
            {
                case Fenda.Ato.Pisao:
                    _stomp = 0f; _stompTime = seconds;
                    Fx.Warn(a, b.x, seconds);
                    Som(ProceduralAudio.WarnHeavy(), 1f, 80f, 0.7f);
                    break;
                case Fenda.Ato.Misseis:
                    Fx.Warn(a, b.x, seconds, new Color(1f, 0.25f, 0.1f));
                    Som(ProceduralAudio.Whistle(), 0.7f, 80f);
                    QuedaDeBomba.Criar(_torso.TransformPoint(Random.value < 0.5f ? 1.1f : -1.1f, 3.8f, -0.9f), a, seconds, new Color(1f, 0.5f, 0.15f), 0.5f, true);
                    break;
                case Fenda.Ato.Laser:
                    _laserFrom = a.x; _laserTo = a.y; _double = a.z > 0.5f; _laserTime = seconds; _laserT = 0f; _raise = 2f;
                    Som(ProceduralAudio.WarnHeavy(), 0.9f, 80f, 1.5f);
                    break;
                case Fenda.Ato.Salto:
                    _squat = 1f + seconds; _laserT = _stomp = -1f;
                    Fx.Ring(a + Vector3.up * 0.1f, 7f, 1f, new Color(1f, 0.6f, 0.2f, 1f), seconds, 0.15f);
                    Som(ProceduralAudio.WarnHeavy(), 1f, 90f, 0.8f);
                    Partida.Atual.Depois(seconds, () => { if (_hips == null || !E.Vivo) return; _squat = 0f; _highGoal = 1f; _highSpeed = 2.6f; Fx.Dust(a, Vector3.up, new Color(0.5f, 0.48f, 0.55f, 0.8f), 50, 3f, 6f); Fx.ShakeAt(a, 1f, 45f); Som(ProceduralAudio.Dash(), 1f, 90f, 0.45f); });
                    break;
                case Fenda.Ato.Queda:
                    Fx.Warn(a, b.x, seconds);
                    Som(ProceduralAudio.Whistle(), 1f, 90f, 0.6f);
                    Partida.Atual.Depois(seconds - 0.24f, () => { if (_hips == null || !E.Vivo) return; _highGoal = 0f; _highSpeed = 4.2f; });
                    Partida.Atual.Depois(seconds, () => { if (_hips == null || !E.Vivo) return; _squat = 0.8f; Fx.Dust(a, Vector3.up, new Color(0.5f, 0.48f, 0.55f, 0.9f), 60, 4f, 7f); Fx.ShakeAt(a, 1.4f, 50f); Som(ProceduralAudio.Scrap(), 1f, 90f, 0.5f); });
                    break;
                case Fenda.Ato.Gancho:
                    _cast = 0f; _castTime = seconds;
                    Fx.WarnLane(a, b, 2.8f, 28f, seconds);
                    Som(ProceduralAudio.Chain(), 1f, 70f, 0.8f);
                    Partida.Atual.Depois(seconds, () =>
                    {
                        if (_hook == null || !E.Vivo) return;
                        Vector3 from = _hook.position, to = a + b * 28f + Vector3.up * 0.8f;
                        Fx.Line(from, to, new Color(1f, 0.75f, 0.3f, 1f), 0.3f, 0.5f);
                        for (int i = 0; i < 22; i++) Fx.Sparks(Vector3.Lerp(from, to, i / 22f), Vector3.up, Fx.Gold, 2, 0.6f);
                        Som(ProceduralAudio.Clang(), 1f, 80f, 0.5f);
                    });
                    break;
                case Fenda.Ato.PerdeBraco: LoseArm(); break;
            }
        }

        void LoseArm()
        {
            _oneArm = true;
            _laserT = _stomp = -1f;
            foreach (Alvo zone in _leftZones) { E.Zonas.Remove(zone); Object.Destroy(zone.gameObject); }
            _armL.SetParent(null, true);
            _armL.gameObject.layer = Camadas.Solto;
            var body = _armL.gameObject.AddComponent<Rigidbody>();
            body.mass = 60f;
            var box = _armL.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.down * 1.8f; box.size = new Vector3(1f, 4f, 1.2f);
            body.linearVelocity = -E.transform.right * 6f + Vector3.up * 7f;
            body.angularVelocity = Random.insideUnitSphere * 3f;
            Object.Destroy(_armL.gameObject, 12f);
            Parts = Root.GetComponentsInChildren<Renderer>(true);
            Fx.Boom(_torso.TransformPoint(-2.2f, 2.1f, 0f), 5f, new Color(1f, 0.6f, 0.2f), true);
            Som(ProceduralAudio.Scrap(), 1f, 100f, 0.5f);
            Som(ProceduralAudio.Roar(), 0.9f, 100f, 0.6f);
            Fx.ShakeAt(E.Centro, 1.2f, 50f);
        }
    }
}
