using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Fenda.EditorTools
{
    /// <summary>Confere os dois importadores com arquivos falsos, fora das pastas do Gabriel. Linha de comando: -pasta CAMINHO.</summary>
    public static class TesteImportadores
    {
        static int s_bad;
        static void Check(bool ok, string what) { if (!ok) s_bad++; Debug.Log($"[TESTE] {(ok ? "ok" : "FALHOU")}: {what}"); }

        public static void Rodar()
        {
            string[] args = Environment.GetCommandLineArgs();
            string root = args[Array.IndexOf(args, "-pasta") + 1];
            if (Directory.Exists(root)) Directory.Delete(root, true);
            try { Images(Path.Combine(root, "tex")); Models(Path.Combine(root, "mod")); }
            finally
            {
                // Volta tudo ao que as pastas de verdade têm.
                Texturas.Importar(Texturas.Originals, false);
                Personagens.Importar(Personagens.Originals, false);
            }
            Debug.Log($"[TESTE] importadores: {(s_bad == 0 ? "TUDO CERTO" : s_bad + " FALHA(S)")}");
            if (s_bad > 0 && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void Images(string folder)
        {
            Directory.CreateDirectory(folder);
            Picture(Path.Combine(folder, "castelo_parede.jpg"), 1400, 900, 1); // retangular, com luz desigual e emenda feia
            Picture(Path.Combine(folder, "cidade_neon.png"), 700, 700, 2);
            File.WriteAllText(Path.Combine(folder, "arma_couro.png"), "isto não é uma imagem");
            string before = Texturas.Hash(Path.Combine(folder, "castelo_parede.jpg"));
            string text = Texturas.Importar(folder, false);
            Check(text.Contains("2 de 12 suas"), "pasta incompleta: 2 entram, 10 seguem provisórias, a corrompida é avisada");
            Check(Texturas.Hash(Path.Combine(folder, "castelo_parede.jpg")) == before, "original não foi alterada");
            foreach (string name in new[] { "castelo_parede", "cidade_neon", "castelo_madeira", "cidade_metal" })
            {
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes(Texturas.Out + name + ".png"));
                Color[] px = tex.GetPixels();
                float x = Texturas.SeamScore(px, true), y = Texturas.SeamScore(px, false);
                Check(tex.width == 1024 && tex.height == 1024 && x < 1.5f && y < 1.5f, $"{name}: 1024x1024, emenda {x:0.00} / {y:0.00} (1 = invisível)");
                Check(File.Exists(Texturas.Out + name + "_relevo.png"), $"{name}: tem mapa de relevo");
                UnityEngine.Object.DestroyImmediate(tex);
            }
            Check(File.Exists(Texturas.Out + "cidade_neon_luz.png"), "cidade_neon tem mapa de luz");
            var m = AssetDatabase.LoadAssetAtPath<Material>(Texturas.Mat + "castelo_parede.mat");
            Check(m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null, "material usa cor e relevo");
            Check(Texturas.Importar(folder, false).Contains(" 1 atualizada"), "rodar de novo sem mudar nada só repete a que falhou");
            Picture(Path.Combine(folder, "cidade_neon.png"), 640, 640, 5);
            Check(Texturas.Importar(folder, false).Contains(" 2 atualizada"), "trocar uma imagem atualiza só ela");

            // Tijolos que já repetem, com o rejunte bem na borda: o importador não pode "consertar".
            Bricks(Path.Combine(folder, "castelo_chao.png"));
            Check(Texturas.Importar(folder, false).Contains("castelo_chao: tratada (castelo_chao.png, já repetia bem)"), "tijolos que já repetem passam sem conserto");
            var wall = new Texture2D(2, 2);
            wall.LoadImage(File.ReadAllBytes(Texturas.Out + "castelo_chao.png"));
            Color[] bricks = wall.GetPixels();
            float side = Texturas.SeamScore(bricks, true), top = Texturas.SeamScore(bricks, false);
            Check(side < 1.35f && top < 1.35f, $"tijolos: igualar a luz não criou emenda, {side:0.00} / {top:0.00}");
            UnityEngine.Object.DestroyImmediate(wall);
        }

        /// <summary>Parede de tijolos de 1024x1024 que repete certinho, com um lado mais claro e o rejunte passando na borda.</summary>
        static void Bricks(string file)
        {
            const int n = 1024, w = 256, h = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int v = (y - 3 + n) % n, row = v / h, u = (x - 3 + row % 2 * w / 2 + n) % n;
                    int gap = Mathf.Min(Mathf.Min(u % w, w - u % w), Mathf.Min(v % h, h - v % h));
                    float light = 0.75f + 0.25f * Mathf.Sin(x * 2f * Mathf.PI / n) * Mathf.Cos(y * 2f * Mathf.PI / n);
                    px[y * n + x] = Color.Lerp(new Color(0.2f, 0.18f, 0.16f), new Color(0.7f, 0.66f, 0.6f) * light, Mathf.SmoothStep(0f, 1f, gap / 10f));
                }
            tex.SetPixels(px);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Picture(string file, int w, int h, int seed)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var random = new System.Random(seed);
            var spots = Enumerable.Range(0, 60).Select(_ => (X: random.Next(w), Y: random.Next(h), R: random.Next(20, 90), C: new Color((float)random.NextDouble(), (float)random.NextDouble() * 0.6f, (float)random.NextDouble()))).ToArray();
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { Color c = new Color(0.5f, 0.42f, 0.36f) * (0.5f + 0.7f * x / w) * (0.7f + 0.5f * y / h); px[y * w + x] = c + Color.white * ((float)random.NextDouble() - 0.5f) * 0.05f; }
            foreach (var s in spots) for (int y = Math.Max(0, s.Y - s.R); y < Math.Min(h, s.Y + s.R); y++) for (int x = Math.Max(0, s.X - s.R); x < Math.Min(w, s.X + s.R); x++) if ((x - s.X) * (x - s.X) + (y - s.Y) * (y - s.Y) < s.R * s.R) px[y * w + x] = Color.Lerp(px[y * w + x], s.C, 0.7f);
            tex.SetPixels(px);
            File.WriteAllBytes(file, file.EndsWith("jpg") ? tex.EncodeToJPG(92) : tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Models(string folder)
        {
            Directory.CreateDirectory(Path.Combine(folder, "esqueleto"));
            Glb(Path.Combine(folder, "pistoleiro.glb"), "pistoleiro", rig: true, texture: true, scale: 1f, turn: 0f, armsDown: 0f, dense: 0);
            Glb(Path.Combine(folder, "rei.glb"), "rei", rig: true, texture: true, scale: 95f, turn: 180f, armsDown: 45f, dense: 0);
            Glb(Path.Combine(folder, "cavaleiro.glb"), "cavaleiro", rig: false, texture: true, scale: 0.6f, turn: 0f, armsDown: 40f, dense: 2);
            Glb(Path.Combine(folder, "esqueleto.glb"), "esqueleto", rig: true, texture: false, scale: 1f, turn: 0f, armsDown: 0f, dense: 0);
            Picture(Path.Combine(folder, "esqueleto", "esqueleto_basecolor.png"), 256, 256, 9);
            Directory.CreateDirectory(Path.Combine(folder, "brutamontes"));
            Fbx(Path.Combine(folder, "brutamontes", "Meshy_AI_modelo.fbx"), "brutamontes");
            Picture(Path.Combine(folder, "brutamontes", "Meshy_texture_base_color.png"), 256, 256, 11);
            File.WriteAllText(Path.Combine(folder, "soldado.glb"), "quebrado");
            string text = Personagens.Importar(folder, false);
            Check(text.Contains("5 de 8 seus"), "pasta incompleta: 5 entram, 3 seguem provisórios");
            foreach (string key in new[] { "pistoleiro", "rei", "cavaleiro", "esqueleto", "brutamontes" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Humanoide.Characters + key + ".prefab");
                GameObject body = UnityEngine.Object.Instantiate(prefab);
                var animator = body.GetComponent<Animator>();
                Check(animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid, key + ": humanoide válido");
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                Check(skin != null && skin.sharedMaterial.GetTexture("_BaseMap") != null, key + ": textura entrou");
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), head = animator.GetBoneTransform(HumanBodyBones.Head), left = animator.GetBoneTransform(HumanBodyBones.LeftHand), foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot), toes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                Check(head.position.y > 1.2f && head.position.y < 1.8f && left.position.x < -0.2f, $"{key}: em pé e virado para a frente (cabeça {head.position.y:0.00} m, mão esquerda x {left.position.x:0.00})");
                if (toes != null) Check(toes.position.z > foot.position.z, key + ": pés apontam para +Z");
                // Anima de verdade: na corrida, os pés têm que sair do chão e a altura ficar razoável.
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Humanoide.Folder + "Correr.anim");
                float low = 9f, high = -9f, front = -9f, back = 9f;
                AnimationMode.StartAnimationMode();
                for (int i = 0; i < 12; i++) { AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(body, clip, clip.length * i / 12f); AnimationMode.EndSampling(); low = Mathf.Min(low, foot.position.y); high = Mathf.Max(high, foot.position.y); front = Mathf.Max(front, foot.position.z); back = Mathf.Min(back, foot.position.z); }
                float hip = hips.position.y;
                AnimationMode.StopAnimationMode();
                Check(high - low > 0.12f && front - back > 0.4f && hip > 0.6f && hip < 1.2f && low > -0.15f, $"{key}: corre (pé sobe {high - low:0.00} m, passada {front - back:0.00} m, quadril {hip:0.00} m)");
                UnityEngine.Object.DestroyImmediate(body);
            }
            var knight = AssetDatabase.LoadAssetAtPath<GameObject>(Humanoide.Characters + "cavaleiro.prefab").GetComponentInChildren<SkinnedMeshRenderer>();
            Check(knight.sharedMesh.triangles.Length / 3 < 40000 && knight.sharedMesh.boneWeights.Length > 0, $"modelo pesado sem ossos ficou com {knight.sharedMesh.triangles.Length / 3} triângulos");
            Check(AssetDatabase.LoadAssetAtPath<GameObject>(Humanoide.Characters + "soldado.prefab").GetComponent<CorpoProvisorio>() != null, "arquivo quebrado mantém o provisório");
            Check(Personagens.Importar(folder, false).Contains(" 0 atualizado"), "rodar de novo sem mudanças não refaz nada");
            // Cabeça do Rei: sai do corpo e vira peça solta.
            GameObject king = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Humanoide.Characters + "rei.prefab"));
            var doll = king.AddComponent<Boneco>();
            typeof(Boneco).GetMethod("Setup", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(doll, null);
            Transform loose = doll.TirarCabeca(king.transform);
            MeshFilter piece = loose.GetComponentInChildren<MeshFilter>();
            Check(piece != null && piece.sharedMesh.vertexCount > 20 && piece.sharedMesh.bounds.size.y < 0.6f, $"cabeça do Rei separada ({(piece != null ? piece.sharedMesh.bounds.size.ToString() : "nada")})");
            UnityEngine.Object.DestroyImmediate(king);
        }

        /// <summary>Escreve um .fbx de texto, em centímetros e com ossos, como os que o Meshy exporta.</summary>
        static void Fbx(string file, string key)
        {
            GameObject body = Humanoide.Skeleton(key, out Dictionary<string, Transform> bones);
            var maker = body.AddComponent<CorpoProvisorio>();
            maker.Quem = key;
            typeof(CorpoProvisorio).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(maker, null);
            string[] order = Humanoide.Rest.Select(r => r.Bone).ToArray();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var owner = new List<int>();
            foreach (MeshFilter f in body.GetComponentsInChildren<MeshFilter>())
            {
                int start = v.Count, bone = Array.IndexOf(order, f.GetComponentsInParent<Transform>(true).First(p => order.Contains(p.name)).name);
                foreach (Vector3 p in f.sharedMesh.vertices) { v.Add(f.transform.TransformPoint(p)); owner.Add(bone); }
                foreach (Vector3 p in f.sharedMesh.normals) n.Add(f.transform.TransformDirection(p).normalized);
                t.AddRange(f.sharedMesh.triangles.Select(i => i + start));
            }
            string F(float x) => x.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            string All(IEnumerable<float> x) { string[] s = x.Select(F).ToArray(); return Block(s); }
            string Ints(IEnumerable<int> x) => Block(x.Select(i => i.ToString()).ToArray());
            // O leitor de FBX em texto exige a lista na linha de baixo e linhas curtas.
            string Block(string[] s)
            {
                var b = new StringBuilder($"*{s.Length} {{\n   a: ");
                for (int i = 0; i < s.Length; i++) { if (i > 0) b.Append(i % 60 == 0 ? ",\n" : ","); b.Append(s[i]); }
                return b + "\n  }";
            }
            Vector3 P(Vector3 p) => new Vector3(-p.x, p.y, p.z) * 100f;
            string Meshy(string b) => b switch { "Chest" => "Spine01", "Neck" => "neck", _ => b.Replace("UpperArm", "Arm").Replace("LowerArm", "ForeArm").Replace("UpperLeg", "UpLeg").Replace("LowerLeg", "Leg").Replace("Toes", "ToeBase") };
            var o = new StringBuilder("; FBX 7.4.0 project file\nFBXHeaderExtension: {\n FBXHeaderVersion: 1003\n FBXVersion: 7400\n}\nGlobalSettings: {\n Version: 1000\n Properties70: {\n");
            foreach ((string name, int value) in new[] { ("UpAxis", 1), ("UpAxisSign", 1), ("FrontAxis", 2), ("FrontAxisSign", 1), ("CoordAxis", 0), ("CoordAxisSign", 1) }) o.Append($"  P: \"{name}\", \"int\", \"Integer\", \"\",{value}\n");
            o.Append("  P: \"UnitScaleFactor\", \"double\", \"Number\", \"\",1\n }\n}\n");
            o.Append($"Definitions: {{\n Version: 100\n Count: {5 + order.Length * 3}\n");
            foreach ((string name, int count) in new[] { ("GlobalSettings", 1), ("Geometry", 1), ("Material", 1), ("Model", 1 + order.Length), ("NodeAttribute", order.Length), ("Deformer", 1 + order.Length) }) o.Append($" ObjectType: \"{name}\" {{\n  Count: {count}\n }}\n");
            o.Append("}\nObjects: {\n");
            o.Append($" Geometry: 1000, \"Geometry::Corpo\", \"Mesh\" {{\n  Vertices: {All(v.Select(P).SelectMany(p => new[] { p.x, p.y, p.z }))}\n");
            var poly = new List<int>();
            for (int i = 0; i < t.Count; i += 3) { poly.Add(t[i]); poly.Add(t[i + 2]); poly.Add(-t[i + 1] - 1); }
            o.Append($"  PolygonVertexIndex: {Ints(poly)}\n  GeometryVersion: 124\n");
            o.Append($"  LayerElementNormal: 0 {{\n   Version: 101\n   Name: \"\"\n   MappingInformationType: \"ByVertice\"\n   ReferenceInformationType: \"Direct\"\n   Normals: {All(n.SelectMany(p => new[] { -p.x, p.y, p.z }))}\n  }}\n");
            o.Append($"  LayerElementUV: 0 {{\n   Version: 101\n   Name: \"UVMap\"\n   MappingInformationType: \"ByVertice\"\n   ReferenceInformationType: \"Direct\"\n   UV: {All(v.SelectMany(p => new[] { p.x, p.y }))}\n  }}\n");
            o.Append("  Layer: 0 {\n   Version: 100\n   LayerElement: {\n    Type: \"LayerElementNormal\"\n    TypedIndex: 0\n   }\n   LayerElement: {\n    Type: \"LayerElementUV\"\n    TypedIndex: 0\n   }\n  }\n }\n");
            o.Append(" Model: 2000, \"Model::Corpo\", \"Mesh\" {\n  Version: 232\n }\n Material: 6000, \"Material::Pele\", \"\" {\n  Version: 102\n  ShadingModel: \"phong\"\n }\n Deformer: 5000, \"Deformer::\", \"Skin\" {\n  Version: 101\n }\n");
            var links = new StringBuilder(" C: \"OO\",2000,0\n C: \"OO\",1000,2000\n C: \"OO\",6000,2000\n C: \"OO\",5000,1000\n");
            for (int i = 0; i < order.Length; i++)
            {
                int parent = Array.IndexOf(order, Humanoide.Rest[i].Parent);
                Vector3 world = P(bones[order[i]].position), at = world - (parent >= 0 ? P(bones[order[parent]].position) : Vector3.zero);
                o.Append($" Model: {3000 + i}, \"Model::{Meshy(order[i])}\", \"LimbNode\" {{\n  Version: 232\n  Properties70: {{\n   P: \"Lcl Translation\", \"Lcl Translation\", \"\", \"A\",{F(at.x)},{F(at.y)},{F(at.z)}\n  }}\n }}\n NodeAttribute: {4000 + i}, \"NodeAttribute::\", \"LimbNode\" {{\n  TypeFlags: \"Skeleton\"\n }}\n");
                links.Append($" C: \"OO\",{3000 + i},{(parent >= 0 ? 3000 + parent : 0)}\n C: \"OO\",{4000 + i},{3000 + i}\n");
                int[] mine = Enumerable.Range(0, v.Count).Where(k => owner[k] == i).ToArray();
                if (mine.Length == 0) continue;
                o.Append($" Deformer: {5100 + i}, \"SubDeformer::\", \"Cluster\" {{\n  Version: 100\n  Indexes: {Ints(mine)}\n  Weights: {All(mine.Select(_ => 1f))}\n  Transform: {All(new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, -world.x, -world.y, -world.z, 1f })}\n  TransformLink: {All(new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, world.x, world.y, world.z, 1f })}\n }}\n");
                links.Append($" C: \"OO\",{5100 + i},5000\n C: \"OO\",{3000 + i},{5100 + i}\n");
            }
            File.WriteAllText(file, o + "}\nConnections: {\n" + links + "}\n");
            UnityEngine.Object.DestroyImmediate(body);
        }

        /// <summary>Escreve um .glb pequeno a partir do boneco provisório.</summary>
        static void Glb(string file, string key, bool rig, bool texture, float scale, float turn, float armsDown, int dense)
        {
            GameObject body = Humanoide.Skeleton(key, out Dictionary<string, Transform> bones);
            var maker = body.AddComponent<CorpoProvisorio>();
            maker.Quem = key;
            typeof(CorpoProvisorio).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(maker, null);
            foreach (string s in new[] { "Left", "Right" }) bones[s + "UpperArm"].localRotation = Quaternion.Euler(0f, 0f, s == "Left" ? armsDown : -armsDown);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var j = new List<int>();
            string[] order = Humanoide.Rest.Select(r => r.Bone).ToArray();
            foreach (MeshFilter f in body.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = f.sharedMesh;
                int start = v.Count, bone = Array.IndexOf(order, f.GetComponentsInParent<Transform>(true).First(p => order.Contains(p.name)).name);
                Vector2[] mapped = mesh.uv;
                for (int i = 0; i < mesh.vertexCount; i++) { v.Add(f.transform.TransformPoint(mesh.vertices[i])); n.Add(f.transform.TransformDirection(mesh.normals[i]).normalized); uv.Add(mapped.Length > i ? mapped[i] : Vector2.zero); j.Add(bone); }
                t.AddRange(mesh.triangles.Select(i => i + start));
            }
            for (int d = 0; d < dense; d++)
            {
                var more = new List<int>();
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2], k = v.Count;
                    foreach ((int p, int q) in new[] { (a, b), (b, c), (c, a) }) { v.Add((v[p] + v[q]) * 0.5f); n.Add((n[p] + n[q]).normalized); uv.Add((uv[p] + uv[q]) * 0.5f); j.Add(j[p]); }
                    more.AddRange(new[] { a, k, k + 2, k, b, k + 1, k + 2, k + 1, c, k, k + 1, k + 2 });
                }
                t = more;
            }
            // glTF: mão direita, então o X inverte; mais giro e escala para simular arquivos variados.
            Quaternion q0 = Quaternion.Euler(0f, turn, 0f);
            Vector3 P(Vector3 p) { p = q0 * p * scale; return new Vector3(-p.x, p.y, p.z); }
            Vector3 N(Vector3 p) { p = q0 * p; return new Vector3(-p.x, p.y, p.z); }
            var bin = new MemoryStream(); var w = new BinaryWriter(bin);
            var views = new List<string>(); var accessors = new List<string>();
            void View(int from) => views.Add($"{{\"buffer\":0,\"byteOffset\":{from},\"byteLength\":{bin.Position - from}}}");
            string F(float x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            string V3(Vector3 x) => $"[{F(x.x)},{F(x.y)},{F(x.z)}]";
            Vector3[] pos = v.Select(P).ToArray();
            int o = 0;
            foreach (Vector3 p in pos) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } View(o);
            Vector3 min = pos.Aggregate(Vector3.Min), max = pos.Aggregate(Vector3.Max);
            accessors.Add($"{{\"bufferView\":0,\"componentType\":5126,\"count\":{v.Count},\"type\":\"VEC3\",\"min\":{V3(min)},\"max\":{V3(max)}}}");
            o = (int)bin.Position; foreach (Vector3 p in n.Select(N)) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } View(o); accessors.Add($"{{\"bufferView\":1,\"componentType\":5126,\"count\":{v.Count},\"type\":\"VEC3\"}}");
            o = (int)bin.Position; foreach (Vector2 p in uv) { w.Write(p.x); w.Write(1f - p.y); } View(o); accessors.Add($"{{\"bufferView\":2,\"componentType\":5126,\"count\":{v.Count},\"type\":\"VEC2\"}}");
            o = (int)bin.Position; for (int i = 0; i < t.Count; i += 3) { w.Write((uint)t[i]); w.Write((uint)t[i + 2]); w.Write((uint)t[i + 1]); } View(o); accessors.Add($"{{\"bufferView\":3,\"componentType\":5125,\"count\":{t.Count},\"type\":\"SCALAR\"}}");
            string attributes = "\"POSITION\":0,\"NORMAL\":1,\"TEXCOORD_0\":2", nodes = "{\"name\":\"Corpo\",\"mesh\":0" + (rig ? ",\"skin\":0}" : "}"), skins = "", scene = "0";
            if (rig)
            {
                o = (int)bin.Position; foreach (int b in j) { w.Write((ushort)b); w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0); } View(o); accessors.Add($"{{\"bufferView\":4,\"componentType\":5123,\"count\":{v.Count},\"type\":\"VEC4\"}}");
                o = (int)bin.Position; foreach (int _ in j) { w.Write(1f); w.Write(0f); w.Write(0f); w.Write(0f); } View(o); accessors.Add($"{{\"bufferView\":5,\"componentType\":5126,\"count\":{v.Count},\"type\":\"VEC4\"}}");
                Vector3[] places = order.Select(b => P(bones[b].position)).ToArray();
                o = (int)bin.Position; foreach (Vector3 p in places) foreach (float x in new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, -p.x, -p.y, -p.z, 1f }) w.Write(x); View(o); accessors.Add($"{{\"bufferView\":6,\"componentType\":5126,\"count\":{order.Length},\"type\":\"MAT4\"}}");
                attributes += ",\"JOINTS_0\":4,\"WEIGHTS_0\":5";
                string Mixamo(string b) => "mixamorig:" + b.Replace("UpperArm", "Arm").Replace("LowerArm", "ForeArm").Replace("UpperLeg", "UpLeg").Replace("LowerLeg", "Leg").Replace("Toes", "ToeBase").Replace("Chest", "Spine1");
                for (int i = 0; i < order.Length; i++)
                {
                    int parent = Array.IndexOf(order, Humanoide.Rest[i].Parent);
                    Vector3 at = places[i] - (parent >= 0 ? places[parent] : Vector3.zero);
                    string kids = string.Join(",", Enumerable.Range(0, order.Length).Where(k => Humanoide.Rest[k].Parent == order[i]).Select(k => k + 1));
                    nodes += $",{{\"name\":\"{Mixamo(order[i])}\",\"translation\":{V3(at)}" + (kids.Length > 0 ? $",\"children\":[{kids}]" : "") + "}";
                }
                skins = $",\"skins\":[{{\"inverseBindMatrices\":6,\"joints\":[{string.Join(",", Enumerable.Range(1, order.Length))}],\"skeleton\":1}}]";
                scene = "0,1";
            }
            string look = "\"materials\":[{\"name\":\"Pele\",\"pbrMetallicRoughness\":{" + (texture ? "\"baseColorTexture\":{\"index\":0}" : "\"baseColorFactor\":[0.8,0.8,0.8,1]") + ",\"metallicFactor\":0}}]";
            if (texture)
            {
                var tex = new Texture2D(64, 64); for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) tex.SetPixel(x, y, (x / 8 + y / 8) % 2 == 0 ? new Color(0.9f, 0.5f, 0.2f) : new Color(0.3f, 0.4f, 0.8f));
                o = (int)bin.Position; w.Write(tex.EncodeToPNG()); View(o);
                look += $",\"images\":[{{\"bufferView\":{views.Count - 1},\"mimeType\":\"image/png\"}}],\"samplers\":[{{}}],\"textures\":[{{\"source\":0,\"sampler\":0}}]";
                UnityEngine.Object.DestroyImmediate(tex);
            }
            while (bin.Position % 4 != 0) w.Write((byte)0);
            string json = $"{{\"asset\":{{\"version\":\"2.0\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[{scene}]}}],\"nodes\":[{nodes}],\"meshes\":[{{\"primitives\":[{{\"attributes\":{{{attributes}}},\"indices\":3,\"material\":0}}]}}]{skins},{look},\"accessors\":[{string.Join(",", accessors)}],\"bufferViews\":[{string.Join(",", views)}],\"buffers\":[{{\"byteLength\":{bin.Length}}}]}}";
            byte[] text = Encoding.UTF8.GetBytes(json);
            int pad = (4 - text.Length % 4) % 4;
            using var outFile = new BinaryWriter(File.Create(file));
            outFile.Write(0x46546C67u); outFile.Write(2u); outFile.Write((uint)(12 + 8 + text.Length + pad + 8 + bin.Length));
            outFile.Write((uint)(text.Length + pad)); outFile.Write(0x4E4F534Au); outFile.Write(text); for (int i = 0; i < pad; i++) outFile.Write((byte)32);
            outFile.Write((uint)bin.Length); outFile.Write(0x004E4942u); outFile.Write(bin.ToArray());
            UnityEngine.Object.DestroyImmediate(body);
        }
    }
}
