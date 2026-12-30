using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>O que cada computador desenha quando o host manda um efeito.</summary>
    public enum FxKind : byte
    {
        Ricochet, Explosion, Nuke, Shockwave, EnergyShock, Blood, BloodBoom, PoisonBoom, Lightning, Pierce, Rail, Heal, Revive, Spawn, MachineSpawn,
        Smash, HeadBoom, Mark, Fire, Block, Parry, Missile, Turret, Bomb, Rift, Smoke, Shout, Cacos,
        Laco, Parceiro, TiroFantasma, Espadona, Pirueta, Satelite, Gravidade, Falcao, Raizes
    }

    /// <summary>Partículas, rastros, clarões, ondas e avisos no chão. Tudo só visual. Partículas adaptadas do Exile.</summary>
    public sealed class Fx : MonoBehaviour
    {
        public struct Number { public Vector3 At; public string Text; public Color Color; public float Born, Size; public Vector2 Drift; }

        sealed class Beam { public LineRenderer Line; public float Born, Life, Width; public Color Color; }
        sealed class Wave { public Transform Root; public Material Material; public float Born, Life, From, To; public Color Color; }
        sealed class Spark { public Light Light; public float Born, Life, Power; }
        sealed class Warning { public Transform Root, Fill; public float Born, Life, Radius, Width, Length; }

        static Fx s_me;
        static ParticleSystem s_dust, s_chips, s_sparks, s_casings, s_glow;

        readonly List<Beam> _beams = new List<Beam>();
        readonly List<Wave> _waves = new List<Wave>();
        readonly List<Spark> _lights = new List<Spark>();
        readonly List<Warning> _warnings = new List<Warning>();
        public static readonly List<Number> Numbers = new List<Number>();

        static float s_shake;
        /// <summary>Tremor da câmera, em graus, já com o ajuste das opções.</summary>
        public static Vector3 ShakeAngles { get; private set; }

        static Fx Me
        {
            get
            {
                if (s_me != null) return s_me;
                var host = new GameObject("Efeitos");
                DontDestroyOnLoad(host);
                return s_me = host.AddComponent<Fx>();
            }
        }

        public static void Shake(float amount) => s_shake = Mathf.Min(1.4f, Mathf.Max(s_shake, amount));

        public static void ShakeAt(Vector3 at, float amount, float reach)
        {
            Camera cam = Camera.main;
            if (cam != null) Shake(amount * Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / reach));
            _ = Me;
        }

        void Update()
        {
            float now = Time.time;
            s_shake = Mathf.MoveTowards(s_shake, 0f, Time.deltaTime * (1.2f + s_shake * 3f));
            float power = s_shake * s_shake * 3.2f * Config.Current.shake, k = Time.unscaledTime * 26f;
            ShakeAngles = new Vector3(Mathf.PerlinNoise(k, 0.1f) - 0.5f, Mathf.PerlinNoise(0.4f, k) - 0.5f, Mathf.PerlinNoise(k, k) - 0.5f) * (2f * power);

            foreach (Beam b in _beams)
            {
                if (!b.Line.enabled) continue;
                float t = (now - b.Born) / b.Life;
                if (t >= 1f) { b.Line.enabled = false; continue; }
                Color c = b.Color; c.a *= 1f - t;
                b.Line.startColor = b.Line.endColor = c;
                b.Line.widthMultiplier = b.Width * (1f - t * 0.7f);
            }
            foreach (Wave w in _waves)
            {
                if (!w.Root.gameObject.activeSelf) continue;
                float t = (now - w.Born) / w.Life;
                if (t >= 1f) { w.Root.gameObject.SetActive(false); continue; }
                w.Root.localScale = Vector3.one * Mathf.Lerp(w.From, w.To, 1f - (1f - t) * (1f - t));
                Color c = w.Color; c.a *= 1f - t;
                w.Material.SetColor("_BaseColor", c);
            }
            foreach (Spark s in _lights)
            {
                if (!s.Light.enabled) continue;
                float t = (now - s.Born) / s.Life;
                if (t >= 1f) s.Light.enabled = false; else s.Light.intensity = s.Power * (1f - t);
            }
            for (int i = _warnings.Count - 1; i >= 0; i--)
            {
                Warning w = _warnings[i];
                float t = (now - w.Born) / w.Life;
                if (w.Root == null || t >= 1f) { if (w.Root != null) Destroy(w.Root.gameObject); _warnings.RemoveAt(i); continue; }
                if (w.Fill != null) w.Fill.localScale = Vector3.one * Mathf.Max(0.01f, w.Radius * t);
            }
            Numbers.RemoveAll(n => now - n.Born > 0.9f);
        }

        /// <summary>Some com tudo que ficou de um mundo para o outro.</summary>
        public static void Clear()
        {
            foreach (Warning w in Me._warnings) if (w.Root != null) Destroy(w.Root.gameObject);
            Me._warnings.Clear();
            Numbers.Clear();
        }

        public static void Line(Vector3 from, Vector3 to, Color color, float width, float life)
        {
            Beam beam = Me._beams.Find(b => !b.Line.enabled);
            if (beam == null)
            {
                if (Me._beams.Count > 220) beam = Me._beams[Random.Range(0, 220)];
                else
                {
                    var host = new GameObject("Rastro");
                    host.transform.SetParent(Me.transform, false);
                    beam = new Beam { Line = host.AddComponent<LineRenderer>() };
                    beam.Line.sharedMaterial = Mats.Get("fx_particula");
                    beam.Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    beam.Line.positionCount = 2;
                    beam.Line.numCapVertices = 2;
                    Me._beams.Add(beam);
                }
            }
            beam.Line.enabled = true;
            beam.Line.positionCount = 2;
            beam.Line.SetPosition(0, from);
            beam.Line.SetPosition(1, to);
            beam.Born = Time.time; beam.Life = life; beam.Width = width; beam.Color = color;
            beam.Line.startColor = beam.Line.endColor = color;
            beam.Line.widthMultiplier = width;
        }

        public static void Zigzag(Vector3 from, Vector3 to, Color color, float width, float life)
        {
            Vector3 last = from;
            int steps = Mathf.Clamp((int)(Vector3.Distance(from, to) / 0.8f), 2, 9);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = Vector3.Lerp(from, to, (float)i / steps) + (i < steps ? Random.insideUnitSphere * 0.35f : Vector3.zero);
                Line(last, next, color, width, life);
                last = next;
            }
        }

        public static void Ring(Vector3 at, float from, float to, Color color, float life, float thickness = 0.16f, Vector3 up = default)
        {
            Wave wave = Me._waves.Find(w => !w.Root.gameObject.activeSelf);
            if (wave == null)
            {
                if (Me._waves.Count > 60) return;
                wave = new Wave { Material = new Material(Mats.Get("fx_soma")) };
                wave.Root = Kit.Ring(Me.transform, at, 1f, wave.Material, thickness);
                Me._waves.Add(wave);
            }
            wave.Root.gameObject.SetActive(true);
            wave.Root.position = at;
            wave.Root.rotation = up == default ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, up);
            wave.Born = Time.time; wave.Life = life; wave.From = from; wave.To = to; wave.Color = color;
        }

        public static void Flash(Vector3 at, Color color, float power, float range, float life)
        {
            Spark spark = Me._lights.Find(s => !s.Light.enabled);
            if (spark == null)
            {
                if (Me._lights.Count >= 10) return;
                var host = new GameObject("Clarao");
                host.transform.SetParent(Me.transform, false);
                spark = new Spark { Light = host.AddComponent<Light>() };
                spark.Light.shadows = LightShadows.None;
                Me._lights.Add(spark);
            }
            spark.Light.enabled = true;
            spark.Light.transform.position = at;
            spark.Light.color = color;
            spark.Light.range = range;
            spark.Light.intensity = power;
            spark.Born = Time.time; spark.Life = life; spark.Power = power;
        }

        /// <summary>Círculo vermelho no chão que enche até a hora do golpe.</summary>
        public static void Warn(Vector3 at, float radius, float seconds, Color? color = null)
        {
            Color c = color ?? new Color(1f, 0.12f, 0.05f);
            Transform root = Kit.Group(Me.transform, "Aviso");
            root.position = at + Vector3.up * 0.06f;
            Kit.Ring(root, Vector3.zero, radius, Mats.Add(new Color(c.r, c.g, c.b, 0.95f)), 0.07f);
            Kit.Disc(root, Vector3.zero, radius, Mats.Add(new Color(c.r, c.g, c.b, 0.12f)));
            Transform fill = Kit.Disc(root, Vector3.up * 0.01f, 0.01f, Mats.Add(new Color(c.r, c.g, c.b, 0.3f)));
            Me._warnings.Add(new Warning { Root = root, Fill = fill, Born = Time.time, Life = seconds, Radius = radius });
        }

        /// <summary>O ponto está dentro de um aviso de ataque? Usado pelo piloto automático dos testes.</summary>
        public static bool PerigoEm(Vector3 at, out Vector3 away)
        {
            away = default;
            foreach (Warning w in Me._warnings)
            {
                if (w.Root == null) continue;
                Vector3 local = w.Root.InverseTransformPoint(at);
                if (w.Radius > 0f) { if (new Vector2(local.x, local.z).magnitude > w.Radius + 0.6f) continue; away = at - w.Root.position; away.y = 0f; away = away.sqrMagnitude < 0.01f ? Vector3.right : away.normalized; return true; }
                if (Mathf.Abs(local.x) > w.Width * 0.5f + 0.7f || local.z < -1f || local.z > w.Length + 1f) continue;
                away = w.Root.right * (local.x >= 0f ? 1f : -1f);
                return true;
            }
            return false;
        }

        /// <summary>Faixa no chão por onde vem uma investida.</summary>
        public static void WarnLane(Vector3 from, Vector3 direction, float width, float length, float seconds)
        {
            Transform root = Kit.Group(Me.transform, "AvisoFaixa");
            direction.y = 0f;
            root.SetPositionAndRotation(from + Vector3.up * 0.06f, Quaternion.LookRotation(direction));
            Transform lane = Kit.Box(root, new Vector3(0f, 0f, length * 0.5f), new Vector3(width, 0.02f, length), Mats.Add(new Color(1f, 0.12f, 0.05f, 0.28f)));
            lane.name = "Faixa";
            Me._warnings.Add(new Warning { Root = root, Born = Time.time, Life = seconds, Width = width, Length = length });
        }

        static readonly string[] Explode = { "BUM!", "CABUM!", "BLAM!" }, Pisa = { "CRÁS!", "TUM!", "PAF!" };
        static float s_nextWord;

        /// <summary>Onomatopeia de quadrinhos, com um intervalo para não encher a tela.</summary>
        static void Palavra(string[] words, Vector3 at, Color color, float size)
        {
            if (Time.time < s_nextWord || !Config.Current.comic) return;
            s_nextWord = Time.time + 0.5f;
            Numbers.Add(new Number { At = at + Vector3.up * 0.8f, Text = words[Random.Range(0, words.Length)], Color = color, Born = Time.time, Size = size, Drift = new Vector2(Random.Range(-40f, 40f), 90f) });
        }

        public static void Damage(Vector3 at, float amount, bool crit, bool weak)
        {
            if (amount < 0.5f) return;
            Numbers.Add(new Number
            {
                At = at, Text = Mathf.RoundToInt(amount).ToString() + (crit ? "!" : ""), Born = Time.time, Size = crit ? 40f : weak ? 34f : 27f,
                Color = crit ? new Color(1f, 0.45f, 0.1f) : weak ? new Color(1f, 0.85f, 0.2f) : Color.white,
                Drift = new Vector2(Random.Range(-55f, 55f), Random.Range(70f, 120f))
            });
            if (Numbers.Count > 60) Numbers.RemoveAt(0);
        }

        // ---------- partículas ----------

        static ParticleSystem System(ref ParticleSystem system, string name, Material material, float gravity, int max)
        {
            if (system != null) return system;
            var host = new GameObject(name);
            host.transform.SetParent(Me.transform, false);
            system = host.AddComponent<ParticleSystem>();
            system.Stop();
            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var main = system.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, gravity > 0f ? 0.2f : 0f));
            return system;
        }

        public static void Dust(Vector3 point, Vector3 normal, Color color, int count, float size, float speed = 1f)
        {
            System(ref s_dust, "Poeira", Mats.Get("fx_fumaca"), 0f, 500);
            for (int i = 0; i < count; i++)
                s_dust.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.03f, velocity = (normal * Random.Range(0.4f, 1.9f) + Random.insideUnitSphere * 0.8f) * speed,
                    startSize = Random.Range(0.5f, 1.2f) * size, startLifetime = Random.Range(0.35f, 0.9f), startColor = color, rotation = Random.Range(0f, 360f)
                }, 1);
        }

        public static void Chips(Vector3 point, Vector3 normal, Color color, int count, float size = 0.05f, float speed = 1f)
        {
            if (s_chips == null)
            {
                System(ref s_chips, "Lascas", Mats.Get("base_liso_particula"), 1.6f, 500);
                var renderer = s_chips.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Kit.BoxMesh(Vector3.one);
            }
            for (int i = 0; i < count; i++)
                s_chips.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.02f, velocity = (normal * Random.Range(1.5f, 4.5f) + Random.insideUnitSphere * 2.2f) * speed,
                    startSize = Random.Range(0.4f, 1f) * size, startLifetime = Random.Range(0.35f, 0.8f), startColor = color,
                    rotation3D = Random.insideUnitSphere * 180f, angularVelocity3D = Random.insideUnitSphere * 700f
                }, 1);
        }

        public static void Sparks(Vector3 point, Vector3 normal, Color color, int count = 10, float speed = 1f, float size = 1f)
        {
            if (s_sparks == null)
            {
                System(ref s_sparks, "Faiscas", Mats.Get("fx_particula"), 1f, 900);
                var renderer = s_sparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.035f;
                renderer.lengthScale = 1f;
            }
            for (int i = 0; i < count; i++)
                s_sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.02f, velocity = (normal * Random.Range(1.5f, 7f) + Random.insideUnitSphere * 4f) * speed,
                    startSize = Random.Range(0.02f, 0.055f) * size, startLifetime = Random.Range(0.15f, 0.5f), startColor = color
                }, 1);
        }

        public static void Glow(Vector3 point, Vector3 velocity, Color color, float size, float life)
        {
            System(ref s_glow, "Brilho", Mats.Get("fx_particula"), 0f, 1200);
            s_glow.Emit(new ParticleSystem.EmitParams { position = point, velocity = velocity, startSize = size, startLifetime = life, startColor = color }, 1);
        }

        public static void Burst(Vector3 point, Color color, int count, float speed, float size, float life = 0.5f)
        {
            for (int i = 0; i < count; i++) Glow(point, Random.onUnitSphere * (speed * Random.Range(0.4f, 1f)), color, size * Random.Range(0.5f, 1f), life * Random.Range(0.5f, 1f));
        }

        public static void Casing(Vector3 position, Quaternion gun)
        {
            if (s_casings == null)
            {
                System(ref s_casings, "Estojos", Mats.Flat(new Color(0.85f, 0.62f, 0.25f), 0.8f, 0.6f), 1f, 60);
                var renderer = s_casings.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Kit.BoxMesh(Vector3.one);
            }
            s_casings.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = gun * new Vector3(Random.Range(1.6f, 2.6f), Random.Range(1.2f, 2f), Random.Range(-0.4f, 0.2f)),
                startSize3D = new Vector3(0.012f, 0.012f, 0.032f), rotation3D = gun.eulerAngles, angularVelocity3D = Random.insideUnitSphere * 700f, startLifetime = 1.2f, startColor = Color.white
            }, 1);
        }

        public static void Impact(Vector3 point, Vector3 normal, Surface surface)
        {
            Sfx.At(point, ProceduralAudio.Impact(surface), 0.4f, 25f);
            if (surface == Surface.Metal) { Sparks(point, normal, new Color(1f, 0.75f, 0.35f)); return; }
            Dust(point, normal, new Color(0.62f, 0.58f, 0.52f, 0.5f), 4, 0.25f);
            Chips(point, normal, new Color(0.5f, 0.46f, 0.42f), 4);
            Sparks(point, normal, new Color(1f, 0.8f, 0.5f), 3);
        }

        public static void Boom(Vector3 at, float radius, Color hot, bool big = false)
        {
            Flash(at + Vector3.up * 0.5f, hot, big ? 160f : 60f, radius * 4f, big ? 0.35f : 0.18f);
            Burst(at, Color.Lerp(hot, Color.white, 0.4f), big ? 60 : 24, radius * 3.2f, radius * 0.45f, big ? 0.8f : 0.4f);
            Sparks(at, Vector3.up, Color.Lerp(hot, Color.yellow, 0.5f), big ? 60 : 20, 1.8f, 1.6f);
            Dust(at, Vector3.up, new Color(0.25f, 0.22f, 0.2f, 0.65f), big ? 26 : 9, radius * 0.7f, radius);
            Ring(at + Vector3.up * 0.1f, 0.2f, radius * 1.15f, new Color(hot.r, hot.g, hot.b, 0.9f), big ? 0.5f : 0.3f);
            ShakeAt(at, big ? 1.1f : 0.5f, radius * 6f);
            Sfx.At(at, ProceduralAudio.Explosion(), big ? 1f : 0.65f, 90f, big ? 0.7f : Random.Range(1.1f, 1.35f));
        }

        public static readonly Color Blood = new Color(0.75f, 0.02f, 0.05f), Venom = new Color(0.35f, 1f, 0.15f), Energy = new Color(0.25f, 0.85f, 1f), Fire = new Color(1f, 0.45f, 0.08f), Gold = new Color(1f, 0.8f, 0.3f);

        public static void Play(FxKind kind, Vector3 a, Vector3 b, float s)
        {
            if (kind is FxKind.Explosion or FxKind.Missile or FxKind.HeadBoom or FxKind.Nuke) Palavra(Explode, a, new Color(1f, 0.75f, 0.2f), 62f);
            else if (kind == FxKind.Smash) Palavra(Pisa, a, new Color(1f, 0.95f, 0.75f), 54f);
            if (kind >= FxKind.Laco) { Dons.Mostrar(kind, a, b, s); return; }
            switch (kind)
            {
                case FxKind.Ricochet:
                    Line(a, b, new Color(0.3f, 0.9f, 1f, 1f), 0.05f + s * 0.035f, 0.22f + s * 0.06f);
                    Sparks(b, (a - b).normalized, Energy, 8, 1f, 1f + s * 0.4f);
                    Sfx.At(b, ProceduralAudio.Impact(Surface.Metal), 0.5f, 35f, 1.2f + s * 0.12f);
                    break;
                case FxKind.Explosion: Boom(a, s, Fire); break;
                case FxKind.Nuke:
                    Boom(a, s, new Color(1f, 0.6f, 0.15f), true);
                    for (int i = 0; i < 26; i++) Dust(a + Vector3.up * i * s * 0.05f, Vector3.up, new Color(0.9f, 0.4f, 0.15f, 0.7f), 1, s * (i > 18 ? 0.9f : 0.4f), 1.5f);
                    break;
                case FxKind.Smoke:
                    for (int i = 0; i < 34; i++) Dust(a + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0f, 1.2f), Random.Range(-0.6f, 0.6f)) * s, Vector3.up, new Color(0.75f, 0.75f, 0.82f, 0.7f), 2, s * 0.45f, 0.8f);
                    Ring(a + Vector3.up * 0.15f, 0.3f, s, new Color(0.8f, 0.8f, 0.9f, 0.7f), 0.4f, 0.15f);
                    Sfx.At(a, ProceduralAudio.Hiss(), 0.7f, 45f, 1.4f);
                    break;
                case FxKind.Shout:
                    for (int i = 0; i < 3; i++) Ring(a + Vector3.up * (0.2f + i * 0.7f), 0.3f, s * (1f - i * 0.2f), new Color(1f, 0.8f, 0.3f, 0.9f), 0.45f + i * 0.1f, 0.16f);
                    Flash(a + Vector3.up, Gold, 40f, s * 2f, 0.25f);
                    ShakeAt(a, 0.5f, s * 3f);
                    Sfx.At(a, ProceduralAudio.Roar(), 0.7f, 60f, 1.5f);
                    break;
                case FxKind.Cacos: Cacos.Soltar(a, s); break;
                case FxKind.Bomb: Boom(a, s, new Color(1f, 0.35f, 0.6f)); break;
                case FxKind.Missile: Boom(a, s, new Color(1f, 0.3f, 0.15f)); break;
                case FxKind.HeadBoom: Boom(a, s, new Color(0.7f, 0.25f, 1f), true); break;
                case FxKind.Shockwave:
                    Ring(a + Vector3.up * 0.15f, 0.4f, s, new Color(1f, 0.85f, 0.5f, 0.9f), 0.4f, 0.2f);
                    Dust(a, Vector3.up, new Color(0.6f, 0.55f, 0.5f, 0.5f), 14, 0.7f, s * 0.6f);
                    ShakeAt(a, 0.45f, s * 4f);
                    Sfx.At(a, ProceduralAudio.Smash(), 0.6f, 50f, 1.2f);
                    break;
                case FxKind.EnergyShock:
                    Ring(a + Vector3.up * 0.2f, 0.4f, s, new Color(0.25f, 0.8f, 1f, 1f), 0.5f, 0.22f);
                    Ring(a + Vector3.up * 0.9f, 0.2f, s * 0.8f, new Color(1f, 0.85f, 0.35f, 0.8f), 0.45f, 0.12f);
                    Burst(a + Vector3.up, Energy, 22, s * 1.6f, 0.35f);
                    Flash(a + Vector3.up, Energy, 50f, s * 2.5f, 0.25f);
                    ShakeAt(a, 0.7f, s * 4f);
                    Sfx.At(a, ProceduralAudio.Smash(), 0.8f, 60f, 0.9f);
                    break;
                case FxKind.Blood:
                    Chips(a, Vector3.up, Blood, 7, 0.07f);
                    Dust(a, Vector3.up, new Color(0.5f, 0f, 0.02f, 0.6f), 3, 0.3f);
                    break;
                case FxKind.BloodBoom:
                    Chips(a, Vector3.up, Blood, 40, 0.14f, 1.8f);
                    Dust(a, Vector3.up, new Color(0.6f, 0f, 0.03f, 0.75f), 16, s * 0.5f, s);
                    Ring(a + Vector3.up * 0.2f, 0.3f, s, new Color(1f, 0.05f, 0.1f, 0.95f), 0.4f, 0.25f);
                    Flash(a + Vector3.up, Color.red, 40f, s * 2.5f, 0.25f);
                    ShakeAt(a, 0.4f, s * 4f);
                    Sfx.At(a, ProceduralAudio.Splat(), 0.9f, 45f, 0.75f);
                    break;
                case FxKind.PoisonBoom:
                    Dust(a, Vector3.up, new Color(0.3f, 0.9f, 0.12f, 0.55f), 12 + (int)(s * 3f), s * 0.55f, s * 0.7f);
                    Burst(a, Venom, 16, s * 1.4f, 0.22f, 0.8f);
                    Ring(a + Vector3.up * 0.1f, 0.3f, s, new Color(0.35f, 1f, 0.15f, 0.7f), 0.6f, 0.15f);
                    Sfx.At(a, ProceduralAudio.Bubble(), 0.6f, 35f);
                    break;
                case FxKind.Lightning: Zigzag(a, b, new Color(0.55f, 0.85f, 1f, 1f), 0.08f, 0.2f); Sfx.At(b, ProceduralAudio.Zap(), 0.5f); break;
                case FxKind.Pierce: Line(a, b, new Color(1f, 0.85f, 0.3f, 0.9f), 0.05f + s * 0.03f, 0.2f + s * 0.05f); break;
                case FxKind.Rail:
                    Line(a, b, new Color(0.55f, 0.75f, 1f, 1f), 0.3f, 0.55f);
                    Line(a, b, Color.white, 0.12f, 0.35f);
                    Vector3 step = (b - a) / 22f;
                    for (int i = 0; i < 22; i++) Burst(a + step * i, new Color(0.5f, 0.6f, 1f), 3, 2.2f, 0.18f, 0.6f);
                    Flash(b, Energy, 60f, 9f, 0.2f);
                    break;
                case FxKind.Heal:
                    for (int i = 0; i < 12; i++) Glow(a + Random.insideUnitSphere * 0.6f, Vector3.up * Random.Range(0.8f, 2f), new Color(0.3f, 1f, 0.45f), 0.16f, 0.8f);
                    break;
                case FxKind.Revive:
                    Ring(a + Vector3.up * 0.1f, 0.2f, 3f, new Color(0.4f, 1f, 0.6f, 1f), 0.6f, 0.2f);
                    for (int i = 0; i < 30; i++) Glow(a + Random.insideUnitSphere, Vector3.up * Random.Range(1f, 4f), new Color(0.4f, 1f, 0.6f), 0.22f, 1f);
                    Sfx.At(a, ProceduralAudio.Heal(), 0.9f);
                    break;
                case FxKind.Spawn:
                case FxKind.MachineSpawn:
                {
                    Color c = kind == FxKind.Spawn ? new Color(0.75f, 0.3f, 1f) : new Color(1f, 0.25f, 0.65f);
                    Ring(a + Vector3.up * 0.08f, 1.4f, 0.2f, new Color(c.r, c.g, c.b, 1f), 0.5f, 0.3f);
                    for (int i = 0; i < 16; i++) Glow(a + new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f)), Vector3.up * Random.Range(1f, 5f), c, 0.24f, 0.7f);
                    Sfx.At(a, kind == FxKind.Spawn ? ProceduralAudio.Bones() : ProceduralAudio.Zap(), 0.5f);
                    break;
                }
                case FxKind.Smash:
                    Ring(a + Vector3.up * 0.1f, 0.4f, s, new Color(1f, 0.4f, 0.12f, 1f), 0.35f, 0.22f);
                    Dust(a, Vector3.up, new Color(0.55f, 0.5f, 0.45f, 0.6f), 18, 0.9f, s * 0.6f);
                    Chips(a, Vector3.up, new Color(0.45f, 0.42f, 0.4f), 22, 0.16f, 1.5f);
                    ShakeAt(a, 0.8f, s * 5f);
                    Sfx.At(a, ProceduralAudio.Smash(), 0.95f, 70f);
                    break;
                case FxKind.Mark:
                    Ring(a, 0.9f, 0.35f, new Color(1f, 0.8f, 0.2f, 1f), 0.35f, 0.2f, (b - a).normalized);
                    break;
                case FxKind.Fire: Burst(a, Fire, 7, 1.5f, 0.25f, 0.5f); break;
                case FxKind.Block:
                    Sparks(a, b, Gold, 16, 1.3f);
                    Sfx.At(a, ProceduralAudio.Clang(), 0.7f);
                    break;
                case FxKind.Parry:
                    Sparks(a, b, Color.white, 34, 1.9f, 1.4f);
                    Ring(a, 0.1f, 1.6f, new Color(1f, 0.95f, 0.6f, 1f), 0.3f, 0.2f, b);
                    Flash(a, Gold, 40f, 8f, 0.15f);
                    Sfx.At(a, ProceduralAudio.Parry(), 0.9f);
                    break;
                case FxKind.Turret: Line(a, b, new Color(1f, 0.85f, 0.4f, 1f), 0.05f, 0.09f); Sparks(b, (a - b).normalized, Gold, 4); Sfx.Shot("Submetralhadora", a, false, 0.35f, 1.2f); break;
                case FxKind.Rift:
                    Ring(a, 0.2f, s, new Color(0.6f, 0.3f, 1f, 1f), 1.2f, 0.2f, b);
                    Burst(a, new Color(0.7f, 0.4f, 1f), 50, 8f, 0.3f, 1.2f);
                    Sfx.At(a, ProceduralAudio.Rift(), 0.9f, 80f);
                    break;
            }
        }
    }
}
