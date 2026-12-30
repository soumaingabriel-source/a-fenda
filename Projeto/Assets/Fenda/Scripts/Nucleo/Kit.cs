using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenda
{
    /// <summary>
    /// Materiais do jogo. As 12 texturas do Gabriel entram nos materiais-base de Resources/Materiais;
    /// aqui saem as variações de cor, escala, desgaste e luz.
    /// </summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static Material Get(string name)
        {
            if (Cache.TryGetValue(name, out Material found) && found != null) return found;
            found = Resources.Load<Material>("Materiais/" + name);
            if (found == null) Debug.LogError("Falta o material " + name);
            return Cache[name] = found;
        }

        /// <param name="tile">Repetições da textura por metro.</param>
        /// <param name="wear">0 polido, 1 gasto e fosco.</param>
        public static Material Var(string name, Color tint, float tile = 0.5f, float wear = -1f, float glow = -1f)
        {
            string key = $"{name}|{ColorUtility.ToHtmlStringRGB(tint)}|{tile:0.00}|{wear:0.00}|{glow:0.0}";
            if (Cache.TryGetValue(key, out Material found) && found != null) return found;
            Material source = Get(name);
            if (source == null) return Flat(tint);
            var made = new Material(source) { name = key };
            made.SetColor("_BaseColor", made.GetColor("_BaseColor") * tint);
            made.SetTextureScale("_BaseMap", Vector2.one * tile);
            if (wear >= 0f)
            {
                made.SetFloat("_Smoothness", Mathf.Lerp(0.75f, 0.04f, wear));
                made.SetFloat("_Metallic", made.GetFloat("_Metallic") * (1f - wear * 0.6f));
                made.SetFloat("_BumpScale", Mathf.Lerp(0.6f, 1.5f, wear));
            }
            if (glow >= 0f) made.SetColor("_EmissionColor", tint * glow);
            return Cache[key] = made;
        }

        public static Material Flat(Color color, float metal = 0f, float smooth = 0.25f)
        {
            string key = $"liso|{ColorUtility.ToHtmlStringRGB(color)}|{metal:0.0}|{smooth:0.0}";
            if (Cache.TryGetValue(key, out Material found) && found != null) return found;
            var made = new Material(Get("base_liso")) { name = key };
            made.SetColor("_BaseColor", color);
            made.SetFloat("_Metallic", metal);
            made.SetFloat("_Smoothness", smooth);
            return Cache[key] = made;
        }

        public static Material Glow(Color color, float power = 3f)
        {
            string key = $"luz|{ColorUtility.ToHtmlStringRGB(color)}|{power:0.0}";
            if (Cache.TryGetValue(key, out Material found) && found != null) return found;
            var made = new Material(Get("base_luz")) { name = key };
            made.SetColor("_BaseColor", color);
            made.SetColor("_EmissionColor", color * power);
            return Cache[key] = made;
        }

        /// <summary>Transparente que soma luz: rastros, marcas no chão, escudos.</summary>
        public static Material Add(Color color) => See("fx_soma", color);
        public static Material Alpha(Color color) => See("fx_alfa", color);

        static Material See(string source, Color color)
        {
            string key = $"{source}|{ColorUtility.ToHtmlStringRGBA(color)}";
            if (Cache.TryGetValue(key, out Material found) && found != null) return found;
            var made = new Material(Get(source)) { name = key };
            made.SetColor("_BaseColor", color);
            return Cache[key] = made;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Cache.Clear();
    }

    /// <summary>Formas simples montadas por código, com quinas chanfradas para pegarem luz.</summary>
    public static class Kit
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static bool s_flatBox;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Meshes.Clear();

        public static Transform Group(Transform parent, string name, Vector3 at = default, Vector3 turn = default)
        {
            var group = new GameObject(name);
            if (parent != null) group.layer = parent.gameObject.layer;
            group.transform.SetParent(parent, false);
            group.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(turn));
            return group.transform;
        }

        static Transform Part(Transform parent, string name, Mesh mesh, Vector3 at, Vector3 scale, Material material, Vector3 turn)
        {
            Transform part = Group(parent, name, at, turn);
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material != null && material.renderQueue >= 2900) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        public static Transform Box(Transform parent, Vector3 at, Vector3 size, Material material, Vector3 turn = default, string name = "Caixa")
            => Part(parent, name, BoxMesh(size), at, Vector3.one, material, turn);

        /// <summary>Cilindro em pé (eixo Y). "taper" afina o topo.</summary>
        public static Transform Tube(Transform parent, Vector3 at, float radius, float height, Material material, Vector3 turn = default, float taper = 1f, int sides = 12, string name = "Cilindro")
            => Part(parent, name, TubeMesh(sides, taper), at, new Vector3(radius, height, radius), material, turn);

        public static Transform Ball(Transform parent, Vector3 at, Vector3 size, Material material, Vector3 turn = default, string name = "Bola")
            => Part(parent, name, BallMesh(), at, size, material, turn);

        public static Transform Ball(Transform parent, Vector3 at, float diameter, Material material) => Ball(parent, at, Vector3.one * diameter, material);

        /// <summary>Anel deitado no plano XZ, de raio 1.</summary>
        public static Transform Ring(Transform parent, Vector3 at, float radius, Material material, float thickness = 0.12f, Vector3 turn = default, string name = "Anel")
            => Part(parent, name, RingMesh(1f - Mathf.Clamp01(thickness)), at, Vector3.one * radius, material, turn);

        public static Transform Disc(Transform parent, Vector3 at, float radius, Material material, Vector3 turn = default) => Ring(parent, at, radius, material, 1f, turn, "Disco");

        /// <summary>Lâmina: losango comprido no eixo Z com ponta.</summary>
        public static Transform Blade(Transform parent, Vector3 at, float width, float thick, float length, Material material, Vector3 turn = default)
            => Part(parent, "Lamina", BladeMesh(), at, new Vector3(width, thick, length), material, turn);

        /// <summary>Lua crescente deitada (golpe de energia).</summary>
        public static Transform Moon(Transform parent, Vector3 at, float radius, Material material, Vector3 turn = default)
            => Part(parent, "Lua", MoonMesh(), at, Vector3.one * radius, material, turn);

        public static void NoShadow(Transform root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static void SetLayer(Transform root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static Mesh Store(string key, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var mesh = new Mesh { name = key, hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(v);
            if (n != null) mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            if (n == null) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return Meshes[key] = mesh;
        }

        public static Mesh BoxMesh(Vector3 size)
        {
            string key = $"cx{size.x:0.000},{size.y:0.000},{size.z:0.000}";
            if (Meshes.TryGetValue(key, out Mesh found) && found != null) return found;
            float bevel = Mathf.Min(size.x, size.y, size.z) * 0.14f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = size * 0.5f;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = v.Count;
                Vector3 along = (b - a).normalized, up = Vector3.Cross(normal, along);
                foreach (Vector3 p in new[] { a, b, c, d }) { v.Add(p); n.Add(normal); uv.Add(new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, up))); }
                bool right = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
                t.AddRange(right ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            for (int axis = 0; axis < 3; axis++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                    Vector3 P(float x, float y) { Vector3 p = default; p[axis] = h[axis] * s; p[a1] = x; p[a2] = y; return p; }
                    float x1 = h[a1] - bevel, y1 = h[a2] - bevel;
                    Vector3 normal = default; normal[axis] = s;
                    Quad(P(-x1, -y1), P(x1, -y1), P(x1, y1), P(-x1, y1), normal);
                    // Chanfro da aresta com o próximo eixo.
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        Vector3 E(bool first, float along) { Vector3 p = default; p[axis] = (first ? h[axis] : h[axis] - bevel) * s; p[a1] = (first ? h[a1] - bevel : h[a1]) * s2; p[a2] = along; return p; }
                        Vector3 edge = default; edge[axis] = s; edge[a1] = s2;
                        Quad(E(true, -y1), E(false, -y1), E(false, y1), E(true, y1), edge.normalized);
                    }
                }
            for (int c = 0; c < 8; c++)
            {
                var sign = new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1);
                Vector3 corner = Vector3.Scale(h, sign), nrm = sign.normalized;
                int i = v.Count;
                Vector3 inX = corner - new Vector3(0, bevel * sign.y, bevel * sign.z), inY = corner - new Vector3(bevel * sign.x, 0, bevel * sign.z), inZ = corner - new Vector3(bevel * sign.x, bevel * sign.y, 0);
                foreach (Vector3 p in new[] { inX, inY, inZ }) { v.Add(p); n.Add(nrm); uv.Add(new Vector2(p.x, p.y)); }
                bool ok = Vector3.Dot(Vector3.Cross(inY - inX, inZ - inX), nrm) > 0f;
                t.AddRange(ok ? new[] { i, i + 1, i + 2 } : new[] { i, i + 2, i + 1 });
            }
            return Store(key, v, n, uv, t);
        }

        static Mesh TubeMesh(int sides, float taper)
        {
            string key = $"tb{sides},{taper:0.00}";
            if (Meshes.TryGetValue(key, out Mesh found) && found != null) return found;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 normal = (dir + Vector3.up * (1f - taper)).normalized;
                v.Add(dir - Vector3.up * 0.5f); v.Add(dir * taper + Vector3.up * 0.5f);
                n.Add(normal); n.Add(normal);
                uv.Add(new Vector2((float)i / sides * 2f, 0f)); uv.Add(new Vector2((float)i / sides * 2f, 1f));
                if (i == sides) break;
                int b = i * 2;
                t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 });
            }
            foreach (int s in new[] { -1, 1 })
            {
                float r = s > 0 ? taper : 1f;
                if (r < 0.01f) continue;
                int c = v.Count;
                v.Add(Vector3.up * 0.5f * s); n.Add(Vector3.up * s); uv.Add(Vector2.one * 0.5f);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * r, 0.5f * s, Mathf.Sin(a) * r)); n.Add(Vector3.up * s); uv.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + Vector2.one * 0.5f);
                    if (i == sides) break;
                    t.AddRange(s > 0 ? new[] { c, c + i + 2, c + i + 1 } : new[] { c, c + i + 1, c + i + 2 });
                }
            }
            return Store(key, v, n, uv, t);
        }

        static Mesh BallMesh()
        {
            if (Meshes.TryGetValue("bola", out Mesh found) && found != null) return found;
            const int rings = 10, sides = 16;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int y = 0; y <= rings; y++)
                for (int x = 0; x <= sides; x++)
                {
                    float a = x * Mathf.PI * 2f / sides, b = y * Mathf.PI / rings;
                    var p = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                    v.Add(p * 0.5f); n.Add(p); uv.Add(new Vector2((float)x / sides * 2f, (float)y / rings));
                    if (x == sides || y == rings) continue;
                    int i = y * (sides + 1) + x, j = i + sides + 1;
                    t.AddRange(new[] { i, i + 1, j, j, i + 1, j + 1 });
                }
            return Store("bola", v, n, uv, t);
        }

        static Mesh RingMesh(float inner)
        {
            string key = $"an{inner:0.00}";
            if (Meshes.TryGetValue(key, out Mesh found) && found != null) return found;
            const int sides = 48;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            // Cada lado com os seus vértices: dividindo, a normal daria zero e o pixel sairia inválido.
            foreach (int s in new[] { 1, -1 })
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    int b = v.Count;
                    v.Add(d * inner); v.Add(d); n.Add(Vector3.up * s); n.Add(Vector3.up * s); uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(new Vector2(0.5f, 0.5f));
                    if (i < sides) t.AddRange(s > 0 ? new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 } : new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            return Store(key, v, n, uv, t);
        }

        static Mesh BladeMesh()
        {
            if (Meshes.TryGetValue("lamina", out Mesh found) && found != null) return found;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3[] low = { new Vector3(-0.5f, 0, 0), new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0, 0), new Vector3(0, -0.5f, 0) };
            var tip = new Vector3(0, 0, 1f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = low[i], b = low[(i + 1) % 4], a2 = a + Vector3.forward * 0.82f, b2 = b + Vector3.forward * 0.82f;
                int k = v.Count;
                v.AddRange(new[] { a, b, b2, a2, a2, b2, tip });
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(0.2f, 0), new Vector2(0.2f, 0.8f), new Vector2(0, 0.8f), new Vector2(0, 0.8f), new Vector2(0.2f, 0.8f), new Vector2(0.1f, 1f) });
                t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2, k + 4, k + 6, k + 5 });
            }
            return Store("lamina", v, null, uv, t);
        }

        static Mesh MoonMesh()
        {
            if (Meshes.TryGetValue("lua", out Mesh found) && found != null) return found;
            const int steps = 20;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float k = (float)i / steps, a = Mathf.Lerp(-78f, 78f, k) * Mathf.Deg2Rad, thick = Mathf.Sin(k * Mathf.PI) * 0.34f;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * (1f - thick) - Vector3.forward * 0.4f); v.Add(d - Vector3.forward * 0.4f); n.Add(Vector3.up); n.Add(Vector3.up);
                uv.Add(Vector2.one * 0.5f); uv.Add(Vector2.one * 0.5f);
                if (i == steps) break;
                int b = i * 2;
                t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3, b, b + 2, b + 1, b + 2, b + 3, b + 1 });
            }
            return Store("lua", v, n, uv, t);
        }
    }

    /// <summary>Junta as peças fixas de uma sala em uma malha por material, com a textura medida em metros.</summary>
    public sealed class Malha
    {
        sealed class Lote { public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<int> T = new List<int>(); }

        readonly Dictionary<Material, Lote> _lots = new Dictionary<Material, Lote>();
        readonly Lote _solid = new Lote();
        /// <summary>Quanto a sala vai ser esticada depois de pronta: a textura já nasce compensada, para a pedra não esticar junto.</summary>
        public float Estica = 1f;
        public Vector2 Desvio;
        /// <summary>O lugar que cada caixa ocupa, para saber onde ainda cabe uma porta.</summary>
        public readonly List<Bounds> Ocupado = new List<Bounds>();

        public void Box(Vector3 center, Vector3 size, Material material, bool solid = true, Vector3 turn = default)
        {
            Quaternion q = Quaternion.Euler(turn);
            Vector3 h = size * 0.5f;
            if (solid)
            {
                Vector3 x = q * Vector3.right * h.x, y = q * Vector3.up * h.y, z = q * Vector3.forward * h.z;
                Ocupado.Add(new Bounds(center, 2f * new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z))));
            }
            for (int axis = 0; axis < 3; axis++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 normal = default; normal[axis] = s;
                    Vector3 u = axis == 1 ? Vector3.right : Vector3.Cross(Vector3.up, normal), w = axis == 1 ? Vector3.forward : Vector3.up;
                    Vector3 mid = normal * h[axis];
                    float hu = Mathf.Abs(Vector3.Dot(u, h)), hw = Mathf.Abs(Vector3.Dot(w, h));
                    Quad(q, center, mid, u * hu, w * hw, q * normal, material, solid);
                }
        }

        void Quad(Quaternion q, Vector3 center, Vector3 mid, Vector3 u, Vector3 w, Vector3 normal, Material material, bool solid)
        {
            Vector3 a = center + q * (mid - u - w), b = center + q * (mid + u - w), c = center + q * (mid + u + w), d = center + q * (mid - u + w);
            // A textura segue a posição no mundo: paredes vizinhas emendam sozinhas.
            Vector3 un = (q * u).normalized, wn = (q * w).normalized;
            void Put(Lote lot)
            {
                int i = lot.V.Count;
                foreach (Vector3 p in new[] { a, b, c, d })
                {
                    lot.V.Add(p); lot.N.Add(normal);
                    var real = new Vector3(p.x * Estica + Desvio.x, p.y, p.z * Estica + Desvio.y);
                    lot.Uv.Add(new Vector2(Vector3.Dot(real, un), Vector3.Dot(real, wn)));
                }
                bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
                lot.T.AddRange(ok ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            if (material != null)
            {
                if (!_lots.TryGetValue(material, out Lote lot)) _lots[material] = lot = new Lote();
                Put(lot);
            }
            if (solid) Put(_solid);
        }

        public void Column(Vector3 foot, float radius, float height, Material material, int sides = 10, bool solid = true)
        {
            if (solid) Ocupado.Add(new Bounds(foot + Vector3.up * height * 0.5f, new Vector3(radius * 2.4f, height, radius * 2.4f)));
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * 360f / sides, half = radius * Mathf.Tan(Mathf.PI / sides);
                Quaternion q = Quaternion.Euler(0f, a, 0f);
                Quad(q, foot + Vector3.up * height * 0.5f, Vector3.forward * radius, Vector3.right * half, Vector3.up * height * 0.5f, q * Vector3.forward, material, solid);
            }
            Box(foot + Vector3.up * 0.12f, new Vector3(radius * 2.5f, 0.24f, radius * 2.5f), material, false);
            Box(foot + Vector3.up * (height - 0.15f), new Vector3(radius * 2.6f, 0.3f, radius * 2.6f), material, false);
        }

        public GameObject Finish(string name, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            foreach (KeyValuePair<Material, Lote> lot in _lots)
            {
                var piece = new GameObject(lot.Key.name);
                piece.transform.SetParent(root.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = Make(lot.Value, true);
                piece.AddComponent<MeshRenderer>().sharedMaterial = lot.Key;
            }
            if (_solid.V.Count > 0) root.AddComponent<MeshCollider>().sharedMesh = Make(_solid, false);
            return root;
        }

        static Mesh Make(Lote lot, bool look)
        {
            var mesh = new Mesh { name = "Sala", indexFormat = lot.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(lot.V);
            mesh.SetNormals(lot.N);
            mesh.SetUVs(0, lot.Uv);
            mesh.SetTriangles(lot.T, 0);
            if (look) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
