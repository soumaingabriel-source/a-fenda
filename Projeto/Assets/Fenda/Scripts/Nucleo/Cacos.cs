using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Os caquinhos que voam do inimigo até você. Só visual: quem conta é o host.</summary>
    public static class Cacos
    {
        sealed class Caco { public Transform Root; public Vector3 Speed, Spin; public float Age, Wait; }
        static readonly List<Caco> s_live = new List<Caco>();
        static float s_nextSound, s_pitch = 1f, s_lastSound;

        public static void Soltar(Vector3 at, float amount)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(1f + amount * 0.45f), 1, 14);
            for (int i = 0; i < count && s_live.Count < 70; i++)
            {
                Color c = i % 2 == 0 ? new Color(0.75f, 0.35f, 1f) : new Color(0.25f, 0.85f, 1f);
                Transform t = Kit.Blade(null, at, 0.08f, 0.05f, 0.2f, Mats.Glow(c, 3f), Random.insideUnitSphere * 180f);
                Kit.NoShadow(t);
                s_live.Add(new Caco { Root = t, Speed = Random.insideUnitSphere * 3.4f + Vector3.up * 3.6f, Spin = Random.insideUnitSphere * 700f, Wait = Random.Range(0.35f, 0.7f) });
            }
        }

        public static void Tick(float dt)
        {
            Jogador me = Jogador.Local;
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                Caco c = s_live[i];
                c.Age += dt;
                if (c.Root == null) { s_live.RemoveAt(i); continue; }
                bool home = c.Age > c.Wait && me != null;
                if (home)
                {
                    Vector3 to = me.Peito - Vector3.up * 0.25f - c.Root.position;
                    float pull = 9f + (c.Age - c.Wait) * 42f;
                    c.Speed = Vector3.Lerp(c.Speed, to.normalized * pull, 1f - Mathf.Exp(-11f * dt));
                    if (to.magnitude < 0.55f + pull * dt || c.Age > 4f) { Pegar(); Object.Destroy(c.Root.gameObject); s_live.RemoveAt(i); continue; }
                }
                else
                {
                    c.Speed += Vector3.down * 13f * dt;
                    if (c.Speed.y < 0f && Physics.Raycast(c.Root.position, Vector3.down, 0.15f, Camadas.Solido)) c.Speed = new Vector3(c.Speed.x * 0.5f, 1.6f, c.Speed.z * 0.5f);
                }
                c.Root.position += c.Speed * dt;
                c.Root.Rotate(c.Spin * dt, Space.World);
            }
        }

        static void Pegar()
        {
            if (Time.time < s_nextSound) return;
            s_pitch = Time.time - s_lastSound < 0.4f ? Mathf.Min(2f, s_pitch * 1.06f) : 1f;
            s_nextSound = Time.time + 0.045f; s_lastSound = Time.time;
            Sfx.Flat(ProceduralAudio.Coin(), 0.16f, s_pitch);
        }
    }

    /// <summary>Um altar que oferece um mau negócio: a próxima sala piora, a recompensa também cresce.</summary>
    public sealed class AltarMaldito : MonoBehaviour
    {
        static AltarMaldito s_me;
        Transform _eye;
        Light _light;
        float _born;

        public static void Mostrar(Vector3 at)
        {
            if (s_me != null) { Destroy(s_me.gameObject); s_me = null; }
            if (at == Vector3.zero) return;
            var host = new GameObject("Altar maldito");
            host.transform.position = at;
            s_me = host.AddComponent<AltarMaldito>();
            s_me.Fazer();
            Sfx.At(at, ProceduralAudio.Rift(), 0.5f, 40f, 0.8f);
        }

        void Fazer()
        {
            _born = Time.time;
            Color red = new Color(1f, 0.12f, 0.25f);
            Material stone = Mats.Var("castelo_parede", new Color(0.35f, 0.28f, 0.36f), 0.8f), glow = Mats.Glow(red, 4f);
            Kit.Tube(transform, Vector3.up * 0.12f, 1.05f, 0.24f, stone, default, 0.92f, 8);
            Kit.Tube(transform, Vector3.up * 0.6f, 0.45f, 0.8f, stone, default, 0.75f, 8);
            Kit.Tube(transform, Vector3.up * 1.05f, 0.62f, 0.16f, stone, default, 1.1f, 8);
            for (int i = 0; i < 5; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
                Kit.Blade(transform, way * 0.95f + Vector3.up * 0.2f, 0.16f, 0.12f, 1.15f, stone, Quaternion.LookRotation(Vector3.up - way * 0.35f, way).eulerAngles);
                Kit.Tube(transform, way * 0.52f + Vector3.up * 1.2f, 0.045f, 0.14f, Mats.Flat(new Color(0.85f, 0.8f, 0.7f)));
                Kit.Ball(transform, way * 0.52f + Vector3.up * 1.32f, new Vector3(0.06f, 0.12f, 0.06f), Mats.Glow(new Color(1f, 0.6f, 0.2f), 4f));
            }
            _eye = Kit.Group(transform, "Olho", Vector3.up * 1.75f);
            Kit.Ball(_eye, Vector3.zero, 0.5f, Mats.Flat(new Color(0.9f, 0.85f, 0.8f), 0f, 0.7f));
            Kit.Ball(_eye, Vector3.forward * 0.15f, new Vector3(0.28f, 0.28f, 0.26f), glow);
            Kit.Ball(_eye, Vector3.forward * 0.26f, new Vector3(0.08f, 0.2f, 0.08f), Mats.Flat(Color.black));
            Kit.Ring(transform, Vector3.up * 0.06f, 3.1f, Mats.Add(new Color(red.r, red.g, red.b, 0.5f)), 0.03f);
            foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);
            _light = Kit.Group(transform, "Luz", Vector3.up * 2.2f).gameObject.AddComponent<Light>();
            _light.color = red; _light.range = 9f; _light.shadows = LightShadows.None;
        }

        void Update()
        {
            float charge = Partida.Atual != null ? Partida.Atual.AltarCarga.Value : 0f, t = Time.time;
            transform.localScale = Vector3.one * Mathf.SmoothStep(0.05f, 1f, (t - _born) * 1.6f);
            _eye.localPosition = Vector3.up * (1.75f + Mathf.Sin(t * 2f) * 0.08f) + Random.insideUnitSphere * charge * 0.05f;
            if (Jogador.Local != null) _eye.rotation = Quaternion.Slerp(_eye.rotation, Quaternion.LookRotation(Jogador.Local.Olho - _eye.position), Time.deltaTime * 6f);
            _light.intensity = 16f + Mathf.Sin(t * 5f) * 4f + charge * 60f;
            if (charge > 0f) Fx.Glow(transform.position + Quaternion.Euler(0f, t * 720f, 0f) * Vector3.forward * (3f * (1f - charge) + 0.4f), Vector3.up * 3f, new Color(1f, 0.15f, 0.3f), 0.3f, 0.5f);
        }
    }

    /// <summary>O mercador da Fenda e a barraca dele. Aparece na frente de cada um; quem vende de verdade é o host.</summary>
    public sealed class Mercador : MonoBehaviour
    {
        static Mercador s_me;
        Transform _body, _head;

        public static void Montar(Sala room)
        {
            Sair();
            Jogador me = Jogador.Local;
            if (me == null) return;
            Vector3 way = me.Frente; way.y = 0f; way = way.sqrMagnitude < 0.01f ? Vector3.forward : way.normalized;
            float far = 0f;
            foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f, 65f, -65f, 100f, -100f, 140f, -140f, 180f })
            {
                Vector3 look = Quaternion.Euler(0f, turn, 0f) * way;
                if (Physics.SphereCast(me.Peito, 1f, look, out RaycastHit _, 5.6f, Camadas.Solido)) continue;
                way = look; far = 5.4f;
                break;
            }
            if (far == 0f) return; // canto apertado demais: a loja abre sem a barraca
            var host = new GameObject("Mercador");
            host.transform.SetPositionAndRotation(Mundo.NoChao(me.transform.position + way * far + Vector3.up * 0.5f), Quaternion.LookRotation(-way));
            s_me = host.AddComponent<Mercador>();
            s_me.Fazer();
            Fx.Play(FxKind.Rift, host.transform.position + Vector3.up, Vector3.up, 1.6f);
            Sfx.Flat(ProceduralAudio.Bell(), 0.5f);
        }

        public static void Sair()
        {
            if (s_me == null) return;
            Fx.Burst(s_me.transform.position + Vector3.up, new Color(0.7f, 0.35f, 1f), 30, 4f, 0.3f, 0.7f);
            Destroy(s_me.gameObject);
            s_me = null;
        }

        void Fazer()
        {
            Color violet = new Color(0.7f, 0.35f, 1f), cyan = new Color(0.2f, 0.85f, 1f);
            Material wood = Mats.Var("castelo_madeira", Color.white, 1f), cloth = Mats.Var("castelo_tecido", new Color(0.35f, 0.2f, 0.55f), 1.2f), gold = Mats.Var("arma_metal", new Color(1f, 0.75f, 0.3f), 2f);
            Kit.Box(transform, new Vector3(0f, 0.5f, 0.5f), new Vector3(2.6f, 1f, 0.7f), wood);
            Kit.Box(transform, new Vector3(0f, 1.02f, 0.5f), new Vector3(2.8f, 0.08f, 0.9f), cloth);
            foreach (int s in new[] { -1, 1 }) Kit.Box(transform, new Vector3(s * 1.3f, 1.4f, 0.5f), new Vector3(0.1f, 2.8f, 0.1f), wood);
            for (int i = 0; i < 6; i++) Kit.Box(transform, new Vector3(-1.25f + i * 0.5f, 2.75f, 0.45f), new Vector3(0.5f, 0.06f, 1.5f), i % 2 == 0 ? cloth : Mats.Var("castelo_tecido", new Color(0.9f, 0.7f, 0.3f), 1.2f), new Vector3(16f, 0f, 0f));
            // Mercadoria: frascos, um caco grande e uma pilha de moedas.
            for (int i = 0; i < 3; i++) { Kit.Tube(transform, new Vector3(-0.9f + i * 0.26f, 1.2f, 0.55f), 0.08f, 0.26f, Mats.Glow(i == 1 ? cyan : new Color(1f, 0.3f, 0.4f), 1.6f), default, 0.6f, 8); }
            Kit.Blade(transform, new Vector3(0.15f, 1.1f, 0.6f), 0.2f, 0.12f, 0.5f, Mats.Glow(violet, 2.6f), new Vector3(-90f, 25f, 0f));
            for (int i = 0; i < 7; i++) Kit.Tube(transform, new Vector3(0.7f + (i % 3) * 0.13f, 1.08f + i / 3 * 0.045f, 0.5f + (i % 2) * 0.1f), 0.075f, 0.035f, gold, default, 1f, 10);
            // O visitante: capuz fundo e dois olhos que não piscam juntos.
            _body = Kit.Group(transform, "Corpo", new Vector3(0f, 1.05f, -0.35f));
            Kit.Tube(_body, Vector3.zero, 0.5f, 1.5f, cloth, default, 0.55f, 10);
            Kit.Ball(_body, new Vector3(0f, 0.62f, 0f), new Vector3(0.95f, 0.4f, 0.6f), cloth);
            _head = Kit.Group(_body, "Cabeca", new Vector3(0f, 0.95f, 0.05f));
            Kit.Tube(_head, new Vector3(0f, 0.1f, -0.06f), 0.34f, 0.62f, cloth, new Vector3(-12f, 0f, 0f), 0.2f, 10);
            Kit.Ball(_head, new Vector3(0f, -0.02f, 0.1f), new Vector3(0.44f, 0.44f, 0.34f), Mats.Flat(new Color(0.02f, 0.01f, 0.03f)));
            Kit.Ball(_head, new Vector3(-0.09f, 0.02f, 0.25f), 0.09f, Mats.Glow(violet, 5f));
            Kit.Ball(_head, new Vector3(0.09f, 0.02f, 0.25f), 0.09f, Mats.Glow(cyan, 5f));
            foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);
            var lamp = Kit.Group(transform, "Lampada", new Vector3(0f, 2.3f, 0.8f)).gameObject.AddComponent<Light>();
            lamp.color = new Color(1f, 0.75f, 0.45f); lamp.range = 8f; lamp.intensity = 26f; lamp.shadows = LightShadows.None;
        }

        void Update()
        {
            float t = Time.time;
            _body.localPosition = new Vector3(Mathf.Sin(t * 0.7f) * 0.08f, 1.05f + Mathf.Sin(t * 1.6f) * 0.04f, -0.35f);
            _head.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 5f, Mathf.Sin(t * 0.6f) * 16f, Mathf.Sin(t * 0.9f) * 7f);
        }
    }
}
