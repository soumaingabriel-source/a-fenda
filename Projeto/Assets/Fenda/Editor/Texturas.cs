using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Fenda.EditorTools
{
    /// <summary>
    /// "Fenda > Importar texturas": pega as imagens de texturas_originais, trata e aplica nos materiais.
    /// O que faltar fica com a textura provisória. As originais nunca são alteradas.
    /// </summary>
    public static class Texturas
    {
        public const string Out = "Assets/Fenda/Texturas/", Mat = "Assets/Fenda/Resources/Materiais/";
        const string Register = Out + "origens.txt";
        const int N = 1024;

        /// <summary>Nome, força do relevo, metal, brilho.</summary>
        public static readonly (string Name, float Bump, float Metal, float Smooth)[] All =
        {
            ("castelo_parede", 3.2f, 0f, 0.12f), ("castelo_chao", 2.8f, 0f, 0.2f), ("castelo_madeira", 2.2f, 0f, 0.22f), ("castelo_ferro", 1.6f, 0.5f, 0.35f), ("castelo_tecido", 1.4f, 0f, 0.08f),
            ("cidade_asfalto", 1.8f, 0f, 0.35f), ("cidade_concreto", 1.8f, 0f, 0.18f), ("cidade_metal", 1.8f, 0.4f, 0.4f), ("cidade_neon", 1f, 0.2f, 0.55f), ("robo_chapa", 1.8f, 0.35f, 0.5f),
            ("arma_metal", 1.2f, 0.6f, 0.45f), ("arma_couro", 1.8f, 0f, 0.2f),
            ("ermo_rocha", 2.6f, 0f, 0.1f), ("ermo_areia", 1.6f, 0f, 0.06f), ("ermo_lata", 2.4f, 0.35f, 0.3f)
        };

        public static string Originals => Path.GetFullPath(Path.Combine(Application.dataPath, "../../texturas_originais"));

        [MenuItem("Fenda/Importar texturas")]
        public static void Importar() => Importar(Originals, false);

        public static string Importar(string folder, bool force)
        {
            Directory.CreateDirectory(Out); Directory.CreateDirectory(Mat); Directory.CreateDirectory(folder);
            Dictionary<string, string> before = ReadRegister(Register);
            var now = new Dictionary<string, string>();
            var log = new StringBuilder();
            int real = 0, changed = 0;
            var touched = new List<string>();
            try
            {
                for (int i = 0; i < All.Length; i++)
                {
                    var t = All[i];
                    EditorUtility.DisplayProgressBar("Importar texturas", t.Name, i / (float)All.Length);
                    string file = Find(folder, t.Name), stamp = file == null ? "provisoria3" : Hash(file);
                    now[t.Name] = stamp;
                    if (file != null) real++;
                    if (!force && before.TryGetValue(t.Name, out string old) && old == stamp && File.Exists(Out + t.Name + ".png")) continue;
                    Color[] px = null;
                    if (file != null)
                    {
                        px = Load(file, out string problem);
                        if (px == null) { log.AppendLine($"  {t.Name}: {problem}. Fica a provisória."); now[t.Name] = "falhou"; real--; }
                        else { px = Treat(px, out string seam); log.AppendLine($"  {t.Name}: tratada ({Path.GetFileName(file)}, {seam})"); }
                    }
                    px ??= Provisorias.Make(t.Name, N);
                    Save(t.Name, px, t.Bump);
                    touched.Add(t.Name);
                    changed++;
                }
                if (changed > 0) AssetDatabase.Refresh();
                foreach (var t in All) Apply(t.Name, t.Metal, t.Smooth);
            }
            finally { EditorUtility.ClearProgressBar(); }
            var lines = new List<string>();
            foreach (KeyValuePair<string, string> e in now) lines.Add(e.Key + "=" + e.Value);
            File.WriteAllLines(Register, lines);
            AssetDatabase.SaveAssets();
            string missing = string.Join(", ", Array.ConvertAll(Array.FindAll(All, t => now[t.Name].StartsWith("provisoria") || now[t.Name] == "falhou"), t => t.Name));
            string text = $"Texturas: {real} de {All.Length} suas, {changed} atualizada(s) agora." + (missing.Length > 0 ? $"\nProvisórias: {missing}" : "") + (log.Length > 0 ? "\n" + log : "");
            Debug.Log("[Fenda] " + text);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Importar texturas", text, "Ok");
            return text;
        }

        public static string Find(string folder, string name)
        {
            if (!Directory.Exists(folder)) return null;
            foreach (string file in Directory.GetFiles(folder))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (Path.GetFileNameWithoutExtension(file).Trim().Equals(name, StringComparison.OrdinalIgnoreCase) && ext is ".png" or ".jpg" or ".jpeg" && Path.GetFileNameWithoutExtension(file).Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) return file;
            }
            return null;
        }

        public static string Hash(string file)
        {
            using var md5 = MD5.Create();
            using FileStream stream = File.OpenRead(file);
            return BitConverter.ToString(md5.ComputeHash(stream)).Replace("-", "");
        }

        public static Dictionary<string, string> ReadRegister(string file)
        {
            var found = new Dictionary<string, string>();
            if (File.Exists(file)) foreach (string line in File.ReadAllLines(file)) { int cut = line.IndexOf('='); if (cut > 0) found[line.Substring(0, cut)] = line.Substring(cut + 1); }
            return found;
        }

        /// <summary>Corta um quadrado do centro e leva para 1024x1024.</summary>
        static Color[] Load(string file, out string problem)
        {
            problem = null;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(file)) || source.width < 32) { problem = "imagem não abriu"; return null; }
                int size = Mathf.Min(source.width, source.height), ox = (source.width - size) / 2, oy = (source.height - size) / 2;
                Color[] from = source.GetPixels(ox, oy, size, size), to = new Color[N * N];
                float step = size / (float)N;
                int taps = Mathf.Clamp(Mathf.CeilToInt(step), 1, 6);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        Color sum = default;
                        for (int j = 0; j < taps; j++) for (int i = 0; i < taps; i++) sum += Bilinear(from, size, (x + (i + 0.5f) / taps) * step - 0.5f, (y + (j + 0.5f) / taps) * step - 0.5f);
                        sum /= taps * taps; sum.a = 1f;
                        to[y * N + x] = sum;
                    }
                return to;
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        static Color Bilinear(Color[] px, int n, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, n - 1.001f); y = Mathf.Clamp(y, 0f, n - 1.001f);
            int ix = (int)x, iy = (int)y;
            float fx = x - ix, fy = y - iy;
            Color a = Color.LerpUnclamped(px[iy * n + ix], px[iy * n + ix + 1], fx), b = Color.LerpUnclamped(px[(iy + 1) * n + ix], px[(iy + 1) * n + ix + 1], fx);
            return Color.LerpUnclamped(a, b, fy);
        }

        static float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        /// <summary>Tira manchas grandes de luz (canto escuro, brilho no meio), que entregam a repetição.</summary>
        /// <param name="wrapX">A imagem já repete de lado: a luz da borda é medida dando a volta, para a correção não criar emenda.</param>
        /// <param name="wrapY">O mesmo para cima e para baixo.</param>
        static void Flatten(Color[] px, float amount, bool wrapX, bool wrapY)
        {
            const int cells = 8, size = N / cells, wide = cells + 2;
            var low = new Color[cells * cells];
            Color mean = default;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { low[y / size * cells + x / size] += px[y * N + x]; mean += px[y * N + x]; }
            for (int i = 0; i < low.Length; i++) low[i] /= size * size;
            mean /= N * N;
            // Uma moldura em volta: o lado oposto se a imagem dá a volta, ou a própria borda repetida.
            int Cell(int i, bool wrap) => wrap ? (i - 1 + cells) % cells : Mathf.Clamp(i - 1, 0, cells - 1);
            var framed = new Color[wide * wide];
            for (int y = 0; y < wide; y++) for (int x = 0; x < wide; x++) framed[y * wide + x] = low[Cell(y, wrapY) * cells + Cell(x, wrapX)];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Color c = px[y * N + x], shade = Bilinear(framed, wide, (x + 0.5f) / size + 0.5f, (y + 0.5f) / size + 0.5f);
                    float gain = Mathf.Lerp(1f, Lum(mean) / Mathf.Max(0.02f, Lum(shade)), amount);
                    gain = Mathf.Clamp(gain, 0.6f, 1.7f);
                    px[y * N + x] = new Color(Mathf.Clamp01(c.r * gain), Mathf.Clamp01(c.g * gain), Mathf.Clamp01(c.b * gain), 1f);
                }
        }

        /// <summary>
        /// Quanto a emenda aparece: diferença na borda dividida pela diferença normal entre vizinhos. Até perto de 1 = invisível.
        /// O normal é o maior entre a média da imagem e a média das linhas coladas na borda: um rejunte que passa bem
        /// na borda muda muito de cor, mas muda aos poucos, e isso não é emenda.
        /// </summary>
        public static float SeamScore(Color[] px, bool horizontal)
        {
            double edge = 0, inside = 0, near = 0;
            Color At(int along, int across) => horizontal ? px[along * N + across] : px[across * N + along];
            for (int i = 0; i < N; i++)
            {
                edge += Diff(At(i, N - 1), At(i, 0));
                for (int k = 0; k < 16; k++) { int c = 31 + k * 60; inside += Diff(At(i, c), At(i, c + 1)) / 16.0; }
                for (int k = 1; k <= 3; k++) near += (Diff(At(i, N - 1 - k), At(i, N - k)) + Diff(At(i, k - 1), At(i, k))) / 6.0;
            }
            return (float)(edge / Math.Max(1e-6, Math.Max(inside, near)));
        }

        static float Diff(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        /// <summary>Iguala a luz e fecha a emenda, só nas direções em que a imagem ainda não repete.</summary>
        static Color[] Treat(Color[] px, out string note)
        {
            // A nota sai da imagem como veio, antes de mexer na luz.
            float x = SeamScore(px, true), y = SeamScore(px, false);
            bool goodX = x < 1.35f, goodY = y < 1.35f;
            Flatten(px, 0.7f, goodX, goodY);
            if (goodX && goodY) { note = "já repetia bem"; return px; }
            if (!goodX) px = CloseX(px);
            if (!goodY) px = Transpose(CloseX(Transpose(px)));
            note = $"emenda {Mathf.Max(x, y):0.0} → {Mathf.Max(SeamScore(px, true), SeamScore(px, false)):0.0}";
            return px;
        }

        static Color[] Transpose(Color[] px)
        {
            var to = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) to[x * N + y] = px[y * N + x];
            return to;
        }

        /// <summary>
        /// Fecha a emenda esquerda/direita. A imagem deslocada meia volta é contínua na borda; ela cobre as laterais
        /// e o corte segue o caminho onde as duas mais se parecem (como costurar tecido), com uma leve mistura.
        /// </summary>
        static Color[] CloseX(Color[] px)
        {
            const int band = 300, feather = 7;
            var shifted = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) shifted[y * N + x] = px[y * N + (x + N / 2) % N];
            int[] left = Cut(px, shifted, 24, band), right = Cut(px, shifted, N - band, N - 24);
            var to = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float w = Mathf.Max(Mathf.SmoothStep(0f, 1f, (left[y] - x + feather) / (2f * feather)), Mathf.SmoothStep(0f, 1f, (x - right[y] + feather) / (2f * feather)));
                    to[y * N + x] = Color.LerpUnclamped(px[y * N + x], shifted[y * N + x], w);
                }
            return to;
        }

        /// <summary>Caminho de menor diferença entre as duas imagens, que começa e termina na mesma coluna para também fechar em cima.</summary>
        static int[] Cut(Color[] a, Color[] b, int x0, int x1)
        {
            int w = x1 - x0;
            var cost = new float[N * w];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * N + x0 + x;
                    cost[y * w + x] = Diff(a[i], b[i]) + 0.5f * Diff(a[Mathf.Min(i + 1, a.Length - 1)], b[Mathf.Min(i + 1, a.Length - 1)]) + 0.02f;
                }
            int[] Path(int start)
            {
                var sum = new float[N * w];
                for (int x = 0; x < w; x++) sum[x] = start < 0 ? cost[x] : x == start ? cost[x] : 1e9f;
                for (int y = 1; y < N; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float best = sum[(y - 1) * w + x];
                        if (x > 0) best = Mathf.Min(best, sum[(y - 1) * w + x - 1]);
                        if (x < w - 1) best = Mathf.Min(best, sum[(y - 1) * w + x + 1]);
                        sum[y * w + x] = best + cost[y * w + x];
                    }
                int at = start;
                if (start < 0) { at = 0; for (int x = 1; x < w; x++) if (sum[(N - 1) * w + x] < sum[(N - 1) * w + at]) at = x; }
                var path = new int[N];
                for (int y = N - 1; y >= 0; y--)
                {
                    path[y] = at + x0;
                    if (y == 0) break;
                    int pick = at;
                    for (int d = -1; d <= 1; d++) { int x = at + d; if (x >= 0 && x < w && sum[(y - 1) * w + x] < sum[(y - 1) * w + pick]) pick = x; }
                    at = pick;
                }
                return path;
            }
            return Path(Path(-1)[0] - x0);
        }

        static void Save(string name, Color[] px, float bump)
        {
            Write(Out + name + ".png", px);
            var height = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float sum = 0f;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) sum += Lum(px[(y + j + N) % N * N + (x + i + N) % N]) * (i == 0 && j == 0 ? 4f : i == 0 || j == 0 ? 2f : 1f);
                    height[y * N + x] = sum / 16f;
                }
            var normal = new Color[N * N];
            float H(int x, int y) => height[(y + N) % N * N + (x + N) % N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (H(x + 1, y) - H(x - 1, y)) * 2f + H(x + 1, y + 1) - H(x - 1, y + 1) + H(x + 1, y - 1) - H(x - 1, y - 1);
                    float dy = (H(x, y + 1) - H(x, y - 1)) * 2f + H(x + 1, y + 1) - H(x + 1, y - 1) + H(x - 1, y + 1) - H(x - 1, y - 1);
                    Vector3 n = new Vector3(-dx * bump, -dy * bump, 1f).normalized;
                    normal[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            Write(Out + name + "_relevo.png", normal);
            if (name != "cidade_neon") return;
            // As partes claras ou muito coloridas viram luz.
            var glow = new Color[N * N];
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out _, out float s, out float v);
                float on = Mathf.Clamp01(Mathf.InverseLerp(0.55f, 0.85f, v)) * Mathf.Lerp(0.55f, 1f, s);
                glow[i] = px[i] * on; glow[i].a = 1f;
            }
            Write(Out + name + "_luz.png", glow);
        }

        static void Write(string file, Color[] px)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static Texture2D Loaded(string file, bool normal)
        {
            if (AssetImporter.GetAtPath(file) is not TextureImporter importer) return null;
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.anisoLevel != 8 || importer.maxTextureSize != N)
            {
                importer.textureType = type; importer.anisoLevel = 8; importer.maxTextureSize = N; importer.mipmapEnabled = true; importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }

        static void Apply(string name, float metal, float smooth)
        {
            Material m = Preparar.Asset(name, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", Loaded(Out + name + ".png", false));
            m.SetTexture("_BumpMap", Loaded(Out + name + "_relevo.png", true));
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); m.SetFloat("_BumpScale", 1f);
            m.SetColor("_BaseColor", Color.white);
            if (name == "cidade_neon")
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                m.SetTexture("_EmissionMap", Loaded(Out + name + "_luz.png", false));
                m.SetColor("_EmissionColor", Color.white * 2.6f);
            }
            EditorUtility.SetDirty(m);
        }
    }

    /// <summary>Texturas provisórias desenhadas por código, já sem emenda.</summary>
    public static class Provisorias
    {
        static uint Mix(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ h >> 13) * 1274126177u; return h ^ h >> 16; } }
        static float Rnd(int x, int y, int s) => (Mix(x, y, s) & 0xffffff) / 16777215f;
        static int Wrap(int a, int n) => (a % n + n) % n;

        static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float G(int i, int j) => Rnd(Wrap(ix + i, cells), Wrap(iy + j, cells), seed);
            return Mathf.Lerp(Mathf.Lerp(G(0, 0), G(1, 0), fx), Mathf.Lerp(G(0, 1), G(1, 1), fx), fy);
        }

        static float Fbm(float u, float v, int cells, int seed, int octaves = 5)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++) { sum += Noise(u, v, cells << i, seed + i) * amp; total += amp; amp *= 0.55f; }
            return sum / total;
        }

        static float Line(float at, float center, float width) => Mathf.Clamp01(1f - Mathf.Abs(at - center) / width);

        /// <summary>Tijolos: devolve a sombra da junta (0 na junta, 1 no meio) e um número por tijolo.</summary>
        static float Bricks(float u, float v, int cols, int rows, float gap, float wobble, int seed, out float id)
        {
            v = Mathf.Repeat(v + (Fbm(u, v, 6, seed + 9, 3) - 0.5f) * wobble, 1f); u = Mathf.Repeat(u + (Fbm(u, v, 6, seed + 17, 3) - 0.5f) * wobble, 1f);
            int row = Mathf.Min(rows - 1, (int)(v * rows));
            float x = Mathf.Repeat(u * cols + (row % 2) * 0.5f, cols);
            int col = (int)x;
            float fx = x - col, fy = v * rows - row, d = Mathf.Min(Mathf.Min(fx, 1f - fx) * rows / cols * 1.6f, Mathf.Min(fy, 1f - fy));
            id = Rnd(col, row, seed);
            return Mathf.SmoothStep(0f, 1f, d / gap);
        }

        static float Stones(float u, float v, int cells, int seed, out float id)
        {
            float x = u * cells, y = v * cells, a = 9f, b = 9f;
            int ix = (int)x, iy = (int)y;
            id = 0f;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
            {
                int cx = Wrap(ix + i, cells), cy = Wrap(iy + j, cells);
                float px = ix + i + 0.15f + 0.7f * Rnd(cx, cy, seed) - x, py = iy + j + 0.15f + 0.7f * Rnd(cx, cy, seed + 5) - y, d = Mathf.Sqrt(px * px + py * py);
                if (d < a) { b = a; a = d; id = Rnd(cx, cy, seed + 11); } else if (d < b) b = d;
            }
            return Mathf.SmoothStep(0f, 1f, (b - a) / 0.14f);
        }

        public static Color[] Make(string name, int n)
        {
            var px = new Color[n * n];
            System.Threading.Tasks.Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++) { Color c = Paint(name, (x + 0.5f) / n, (y + 0.5f) / n); c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f; px[y * n + x] = c; }
            });
            return name == "cidade_neon" ? px : Nanquim(px, n);
        }

        /// <summary>Refaz a textura como se fosse pintada à mão: cor chapada em poucos tons, junta e rachadura no nanquim, um fio claro na beirada.</summary>
        static Color[] Nanquim(Color[] px, int n)
        {
            float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            Color[] Blur(Color[] from, int r)
            {
                Color[] a = from;
                for (int pass = 0; pass < 2; pass++)
                {
                    var to = new Color[n * n]; Color[] src = a; bool side = pass == 0;
                    System.Threading.Tasks.Parallel.For(0, n, i =>
                    {
                        Color sum = default;
                        int At(int k) => side ? i * n + (k + n) % n : (k + n) % n * n + i;
                        for (int k = -r; k <= r; k++) sum += src[At(k)];
                        for (int k = 0; k < n; k++) { to[At(k)] = sum / (2 * r + 1); sum += src[At(k + r + 1)] - src[At(k - r)]; }
                    });
                    a = to;
                }
                return a;
            }
            Color[] soft = Blur(Blur(px, 2), 2), wide = Blur(Blur(px, 14), 14);
            float mean = 0f;
            foreach (Color c in wide) mean += Lum(c) / (n * n);
            var made = new Color[n * n];
            System.Threading.Tasks.Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    Color c = soft[i];
                    float l = Mathf.Max(0.01f, Lum(c)), rel = l / Mathf.Max(0.01f, mean), u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float wave = (Noise(u, v, 40, 201) - 0.5f) * 0.12f;
                    float tone = Mathf.Round((rel + wave) * 4.5f) / 4.5f, gain = Mathf.Clamp(tone / rel, 0.6f, 1.6f);
                    Color.RGBToHSV(c * gain, out float h, out float s, out float b);
                    c = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.25f + 0.02f), Mathf.Clamp01(b * 1.12f));
                    float drop = (Lum(wide[i]) - l) / Mathf.Max(0.05f, mean), pen = 0.75f + Noise(u, v, 30, 202) * 0.6f;
                    float ink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, 0.3f, drop * pen));
                    // Fio claro do lado de cima de cada junta, como tinta que ficou na quina.
                    float under = (Lum(wide[i]) - Lum(soft[(y - 7 + n) % n * n + x])) / Mathf.Max(0.05f, mean);
                    float shine = Mathf.InverseLerp(0.2f, 0.34f, under) * (1f - ink) * (Noise(u, v, 22, 203) > 0.42f ? 1f : 0f);
                    // Trincas soltas: linhas finas onde o ruído troca de lado.
                    float vein = Mathf.Abs(Fbm(u, v, 7, 204, 4) - 0.5f), mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.66f, Noise(u, v, 6, 205)));
                    float crack = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0015f, 0.0075f, vein))) * mask;
                    c = Color.Lerp(c, c * 1.28f, shine * 0.8f);
                    c = Color.Lerp(c, new Color(c.r * 0.13f + 0.02f, c.g * 0.11f + 0.012f, c.b * 0.14f + 0.03f), Mathf.Max(ink, crack * 0.85f));
                    c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                    made[i] = c;
                }
            });
            return made;
        }

        static Color Rgb(float r, float g, float b) => new Color(r, g, b);

        static Color Paint(string name, float u, float v)
        {
            float big = Fbm(u, v, 4, 1), fine = Fbm(u, v, 32, 2, 4);
            switch (name)
            {
                case "castelo_parede":
                {
                    float gap = Bricks(u, v, 4, 8, 0.11f, 0.025f, 3, out float id);
                    Color stone = Color.Lerp(Rgb(0.46f, 0.4f, 0.36f), Rgb(0.7f, 0.6f, 0.5f), id) * (0.72f + fine * 0.42f + big * 0.16f);
                    return Color.Lerp(Rgb(0.2f, 0.17f, 0.15f) * (0.7f + fine * 0.6f), stone, gap);
                }
                case "castelo_chao":
                {
                    float gap = Stones(u, v, 6, 21, out float id);
                    Color stone = Color.Lerp(Rgb(0.4f, 0.36f, 0.34f), Rgb(0.6f, 0.53f, 0.46f), id) * (0.74f + fine * 0.42f + big * 0.12f);
                    return Color.Lerp(Rgb(0.16f, 0.14f, 0.12f), stone, gap);
                }
                case "castelo_madeira":
                {
                    int plank = (int)(u * 6f);
                    float f = u * 6f - plank, edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(f, 1f - f) / 0.05f), end = Mathf.Repeat(v + Rnd(plank, 0, 31), 1f), cut = Mathf.SmoothStep(0f, 1f, Mathf.Min(end, 1f - end) / 0.008f);
                    float grain = Fbm(u * 1f, v, 4, 40 + plank, 3), veins = 0.5f + 0.5f * Mathf.Sin((u * 60f + Noise(u, v, 6, 44) * 9f + grain * 4f) * 6.2831f * 0.33f);
                    Color wood = Color.Lerp(Rgb(0.42f, 0.27f, 0.16f), Rgb(0.66f, 0.45f, 0.27f), Rnd(plank, 3, 32) * 0.5f + grain * 0.5f) * (0.78f + veins * 0.14f + fine * 0.16f);
                    return wood * Mathf.Lerp(0.3f, 1f, edge * cut);
                }
                case "castelo_ferro":
                {
                    float rust = Mathf.SmoothStep(0.52f, 0.72f, Fbm(u, v, 5, 51)), dents = Noise(u, v, 18, 52);
                    return Color.Lerp(Rgb(0.44f, 0.45f, 0.49f) * (0.72f + dents * 0.3f + fine * 0.22f), Rgb(0.42f, 0.24f, 0.14f) * (0.7f + fine * 0.6f), rust * 0.6f);
                }
                case "castelo_tecido":
                {
                    float a = 0.5f + 0.5f * Mathf.Sin(u * 6.2831f * 90f), b = 0.5f + 0.5f * Mathf.Sin(v * 6.2831f * 90f);
                    bool over = ((int)(u * 180f) + (int)(v * 180f)) % 2 == 0;
                    return Rgb(0.86f, 0.8f, 0.72f) * (0.68f + (over ? a : b) * 0.2f + big * 0.22f);
                }
                case "cidade_asfalto":
                {
                    float grit = Rnd((int)(u * 512f), (int)(v * 512f), 61), crack = 1f - Mathf.SmoothStep(0f, 0.35f, Stones(u + (big - 0.5f) * 0f, v, 3, 62, out _));
                    Color c = Rgb(0.24f, 0.24f, 0.29f) * (0.75f + grit * 0.26f + big * 0.4f);
                    return Color.Lerp(c, Rgb(0.08f, 0.08f, 0.1f), crack * 0.8f * Mathf.SmoothStep(0.35f, 0.6f, Fbm(u, v, 3, 63)));
                }
                case "cidade_concreto":
                {
                    float fx = Mathf.Repeat(u * 2f, 1f), fy = Mathf.Repeat(v * 2f, 1f), edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy)) / 0.012f);
                    float hole = 0f;
                    foreach (float hx in new[] { 0.2f, 0.8f }) foreach (float hy in new[] { 0.2f, 0.8f }) hole = Mathf.Max(hole, 1f - Mathf.SmoothStep(0.016f, 0.024f, new Vector2(fx - hx, fy - hy).magnitude));
                    float stain = Fbm(u, v, 3, 71);
                    return Rgb(0.62f, 0.63f, 0.68f) * (0.6f + stain * 0.36f + fine * 0.22f) * Mathf.Lerp(0.42f, 1f, edge) * (1f - hole * 0.6f);
                }
                case "cidade_metal":
                {
                    float gap = Bricks(u, v, 2, 4, 0.03f, 0f, 81, out float id);
                    float fx = Mathf.Repeat(u * 8f, 1f) - 0.5f, fy = Mathf.Repeat(v * 16f, 1f) - 0.5f, rivet = 1f - Mathf.SmoothStep(0.09f, 0.14f, new Vector2(fx, fy * 0.5f).magnitude * 1.6f);
                    float near = Mathf.Abs(Mathf.Repeat(v * 4f, 1f) - 0.5f) > 0.36f ? 1f : 0f, scratch = Mathf.Pow(Noise(u, v * 1f, 128, 82) * Noise(u, v, 7, 83), 3f);
                    return Rgb(0.5f, 0.54f, 0.64f) * (0.66f + id * 0.2f + fine * 0.2f + scratch * 0.6f + rivet * near * 0.35f) * Mathf.Lerp(0.3f, 1f, gap);
                }
                case "cidade_neon":
                {
                    int cx = (int)(u * 4f), cy = (int)(v * 8f);
                    float fx = u * 4f - cx, fy = v * 8f - cy, r = Rnd(cx, cy, 91), r2 = Rnd(cx, cy, 92);
                    Color tone = r2 < 0.4f ? Rgb(1f, 0.18f, 0.62f) : r2 < 0.8f ? Rgb(0.12f, 0.75f, 1f) : Rgb(0.72f, 0.35f, 1f);
                    float on;
                    if (r < 0.35f) on = Mathf.Max(Line(fy, 0.35f, 0.07f), Line(fy, 0.65f, 0.07f)) * (fx > 0.1f && fx < 0.1f + 0.8f * r2 ? 1f : 0f);
                    else if (r < 0.6f) on = Line(new Vector2((fx - 0.5f) * 2f, fy - 0.5f).magnitude, 0.32f, 0.07f);
                    else if (r < 0.85f) on = ((int)(fx * 9f) + cx) % 2 == 0 && fy > 0.25f && fy < 0.25f + 0.5f * Rnd((int)(fx * 9f), cy, 93) + 0.1f ? 1f : 0f;
                    else on = Line(fx + fy - 1f, 0f, 0.09f);
                    return Color.Lerp(Rgb(0.07f, 0.07f, 0.13f) * (0.7f + fine * 0.6f), Color.Lerp(tone, Color.white, on * 0.25f), Mathf.Clamp01(on * 1.6f));
                }
                case "robo_chapa":
                {
                    float gap = Bricks(u, v, 3, 3, 0.02f, 0f, 101, out float id), chip = Mathf.SmoothStep(0.64f, 0.7f, Fbm(u, v, 9, 102));
                    return Color.Lerp(Rgb(0.86f, 0.87f, 0.9f) * (0.78f + id * 0.12f + fine * 0.14f), Rgb(0.32f, 0.32f, 0.36f), chip * 0.8f) * Mathf.Lerp(0.25f, 1f, gap);
                }
                case "ermo_rocha":
                {
                    // Camadas de cânion: faixas tortas, cada uma com a sua cor, e fendas em pé.
                    float bend = (Fbm(u, v, 3, 131, 3) - 0.5f) * 0.16f, at = Mathf.Repeat(v + bend, 1f) * 11f; int band = Mathf.Min(10, (int)at);
                    float f = at - band, seam = Mathf.SmoothStep(0f, 1f, Mathf.Min(f, 1f - f) / 0.09f), id = Rnd(band, 1, 132);
                    float split = Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.Repeat(u * 5f + Rnd(band, 2, 133) + (big - 0.5f) * 0.5f, 1f) - 0.5f) / 0.05f);
                    Color rock = Color.Lerp(Rgb(0.62f, 0.3f, 0.17f), Rgb(0.9f, 0.58f, 0.34f), id) * (0.76f + fine * 0.26f + big * 0.2f);
                    return rock * Mathf.Lerp(0.36f, 1f, seam) * (id > 0.4f ? Mathf.Lerp(0.5f, 1f, split) : 1f);
                }
                case "ermo_areia":
                {
                    float ripple = 0.5f + 0.5f * Mathf.Sin((v * 13f + (Fbm(u, v, 4, 141, 3) - 0.5f) * 5f) * 6.2831f);
                    float pebble = Stones(u, v, 13, 142, out float id), stone = id > 0.86f ? pebble : 0f, rim = id > 0.86f ? 1f - Mathf.Abs(pebble - 0.35f) * 2.6f : 0f;
                    Color sand = Rgb(0.88f, 0.64f, 0.39f) * (0.76f + Mathf.Pow(ripple, 3f) * 0.12f + fine * 0.14f + big * 0.12f);
                    sand = Color.Lerp(sand, Rgb(0.62f, 0.42f, 0.32f) * (0.8f + fine * 0.3f), Mathf.Clamp01(stone * 1.6f - 0.5f));
                    return sand * (1f - Mathf.Clamp01(rim) * 0.55f);
                }
                case "ermo_lata":
                {
                    // Chapa ondulada remendada, com ferrugem escorrendo.
                    float gap = Bricks(u, v, 2, 3, 0.022f, 0f, 151, out float id), wave = 0.5f + 0.5f * Mathf.Cos(u * 6.2831f * 24f);
                    float rust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.6f, Fbm(u, v * 0.5f + 0.25f, 5, 152) * 0.75f + Noise(u, v, 26, 153) * 0.25f));
                    Color paint = id < 0.3f ? Rgb(0.36f, 0.58f, 0.58f) : id < 0.55f ? Rgb(0.85f, 0.68f, 0.32f) : id < 0.75f ? Rgb(0.66f, 0.64f, 0.6f) : Rgb(0.76f, 0.34f, 0.22f);
                    Color c = Color.Lerp(paint, Rgb(0.5f, 0.24f, 0.11f), rust * 0.85f) * (0.62f + wave * 0.34f + fine * 0.18f);
                    return c * Mathf.Lerp(0.28f, 1f, gap);
                }
                case "arma_metal":
                    return Rgb(0.6f, 0.62f, 0.67f) * (0.74f + Noise(u, v, 200, 111) * 0.12f + Fbm(u, v, 6, 112) * 0.32f);
                default:
                {
                    float gap = Stones(u, v, 34, 121, out float id);
                    return Color.Lerp(Rgb(0.2f, 0.12f, 0.07f), Rgb(0.5f, 0.32f, 0.2f) * (0.8f + id * 0.25f + big * 0.25f), 0.35f + gap * 0.65f);
                }
            }
        }
    }
}
