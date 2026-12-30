using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Fenda.EditorTools
{
    /// <summary>
    /// "Fenda > Importar personagens": pega .fbx ou .glb de modelos_originais, acerta altura e direção, monta o humanoide,
    /// alivia modelos pesados e troca o boneco provisório. O que faltar ou der errado continua provisório.
    /// </summary>
    public static class Personagens
    {
        public static string Originals => Path.GetFullPath(Path.Combine(Application.dataPath, "../../modelos_originais"));
        const string Work = "Assets/Fenda/Personagens/", Register = Work + "origens.txt";
        const int MaxTriangles = 28000;
        static readonly string[] Ours = { "pistoleiro", "cavaleiro", "soldado", "cacadora", "esqueleto", "besteiro", "brutamontes", "rei", "saqueador", "bandoleiro", "xerife" };

        [MenuItem("Fenda/Importar personagens")]
        public static void Importar() => Importar(Originals, false);

        public static string Importar(string folder, bool force)
        {
            Directory.CreateDirectory(folder); Directory.CreateDirectory(Work);
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Humanoide.ControllerPath) == null) Humanoide.Provisorios();
            Dictionary<string, string> before = Texturas.ReadRegister(Register);
            var now = new Dictionary<string, string>();
            var log = new StringBuilder();
            var missing = new List<string>();
            int real = 0, changed = 0;
            try
            {
                for (int i = 0; i < Ours.Length; i++)
                {
                    string key = Ours[i], file = Find(folder, key), stamp = file == null ? "provisorio" : Stamp(folder, key, file);
                    EditorUtility.DisplayProgressBar("Importar personagens", key, i / (float)Ours.Length);
                    before.TryGetValue(key, out string old);
                    if (file == null)
                    {
                        missing.Add(key);
                        now[key] = stamp;
                        if (old != null && old != stamp) Humanoide.Provisorio(key);
                        Limpar(key);
                        continue;
                    }
                    if (!force && old == stamp) { now[key] = stamp; real++; continue; }
                    try
                    {
                        string note = Treat(folder, key, file);
                        now[key] = stamp; real++; changed++;
                        log.AppendLine($"  {key}: pronto, {note}");
                    }
                    catch (Exception error)
                    {
                        now[key] = "falhou";
                        missing.Add(key);
                        Humanoide.Provisorio(key);
                        Limpar(key);
                        log.AppendLine($"  {key}: NÃO entrou ({error.Message}). Fica o provisório.");
                        if (error is not Problema) Debug.LogWarning(error.ToString());
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            File.WriteAllLines(Register, now.Select(e => e.Key + "=" + e.Value));
            AssetDatabase.SaveAssets();
            string text = $"Personagens: {real} de {Ours.Length} seus, {changed} atualizado(s) agora." + (missing.Count > 0 ? "\nProvisórios: " + string.Join(", ", missing) : "") + (log.Length > 0 ? "\n" + log : "");
            Debug.Log("[Fenda] " + text);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Importar personagens", text, "Ok");
            return text;
        }

        /// <summary>Apaga a cópia tratada de um personagem que voltou a ser provisório. O original do Gabriel não é tocado.</summary>
        static void Limpar(string key) { if (AssetDatabase.IsValidFolder(Work + key)) AssetDatabase.DeleteAsset(Work + key); }

        sealed class Problema : Exception { public Problema(string text) : base(text) { } }

        static string Find(string folder, string key)
        {
            foreach (string place in new[] { folder, Path.Combine(folder, key) })
            {
                if (!Directory.Exists(place)) continue;
                foreach (string ext in new[] { ".glb", ".fbx" })
                    foreach (string file in Directory.GetFiles(place))
                        if (Path.GetExtension(file).Equals(ext, StringComparison.OrdinalIgnoreCase) && (place != folder || Path.GetFileNameWithoutExtension(file).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))) return file;
            }
            return null;
        }

        static readonly string[] Images = { ".png", ".jpg", ".jpeg", ".tga" };

        static IEnumerable<string> LooseImages(string folder, string key)
        {
            string side = Path.Combine(folder, key);
            return Directory.Exists(side) ? Directory.GetFiles(side, "*", SearchOption.AllDirectories).Where(f => Images.Contains(Path.GetExtension(f).ToLowerInvariant())) : Enumerable.Empty<string>();
        }

        static string Stamp(string folder, string key, string file) => string.Join("+", LooseImages(folder, key).Prepend(file).Select(f => Texturas.Hash(f).Substring(0, 10)));

        static string Treat(string folder, string key, string file)
        {
            string home = Work + key + "/";
            if (AssetDatabase.IsValidFolder(home.TrimEnd('/'))) AssetDatabase.DeleteAsset(home.TrimEnd('/'));
            Directory.CreateDirectory(home);
            string copy = home + "original" + Path.GetExtension(file).ToLowerInvariant();
            File.Copy(file, copy, true);
            var images = new List<string>();
            foreach (string image in LooseImages(folder, key)) { string to = home + Path.GetFileName(image); File.Copy(image, to, true); images.Add(to); }
            AssetDatabase.Refresh();
            if (AssetImporter.GetAtPath(copy) is ModelImporter fbx)
            {
                fbx.isReadable = true; fbx.importAnimation = false; fbx.importCameras = fbx.importLights = false; fbx.importBlendShapes = false;
                fbx.animationType = ModelImporterAnimationType.Generic; fbx.optimizeGameObjects = false; fbx.importNormals = ModelImporterNormals.Import;
                fbx.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                fbx.SaveAndReimport();
                if (fbx.ExtractTextures(home.TrimEnd('/'))) AssetDatabase.Refresh();
                images.AddRange(Directory.GetFiles(home).Where(f => Images.Contains(Path.GetExtension(f).ToLowerInvariant()) && !images.Contains(f.Replace('\\', '/'))).Select(f => f.Replace('\\', '/')));
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(copy);
            if (source == null) throw new Problema("o arquivo não abriu");
            GameObject body = UnityEngine.Object.Instantiate(source);
            var holder = new GameObject(key);
            try
            {
                body.name = "Modelo";
                foreach (Animator a in body.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
                foreach (Animation a in body.GetComponentsInChildren<Animation>(true)) UnityEngine.Object.DestroyImmediate(a);
                body.transform.SetParent(holder.transform, false);
                Unique(holder.transform);
                Renderer[] looks = body.GetComponentsInChildren<Renderer>(true);
                if (looks.Length == 0) throw new Problema("não tem malha");

                Dictionary<string, Transform> map = MapBones(body.transform);
                bool rigged = body.GetComponentInChildren<SkinnedMeshRenderer>(true) != null && Missing(map).Count == 0;
                string note;
                if (rigged) { Fit(body.transform, map); note = "ossos do arquivo"; }
                else
                {
                    string why = body.GetComponentInChildren<SkinnedMeshRenderer>(true) == null ? "veio sem ossos" : "ossos não reconhecidos: " + string.Join(", ", Missing(map));
                    body = AutoRig(holder.transform, body, home, out map);
                    note = $"{why}, esqueleto criado aqui";
                }
                Straighten(body.transform, map);
                if (holder.GetComponentsInChildren<Transform>().Any(t => t.name == key && t != holder.transform)) throw new Problema("nome de osso repetido");
                Avatar avatar = Humanoide.MakeAvatar(holder, map);
                if (!avatar.isValid || !avatar.isHuman) throw new Problema("o esqueleto não encaixa no Humanoid");
                AssetDatabase.CreateAsset(avatar, home + "avatar.asset");

                int heavy = Triangles(holder), light = Lighten(holder, home);
                if (light < heavy) note += $", {heavy:N0} → {light:N0} triângulos"; else note += $", {heavy:N0} triângulos";
                note += Paint(holder, home, images) ? ", com textura" : ", SEM TEXTURA (ponha a imagem numa pasta com o nome do personagem)";

                var animator = holder.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Humanoide.ControllerPath);
                animator.applyRootMotion = false;
                foreach (SkinnedMeshRenderer skin in holder.GetComponentsInChildren<SkinnedMeshRenderer>()) { skin.updateWhenOffscreen = false; Bounds b = skin.localBounds; b.Expand(b.size.magnitude * 0.6f); skin.localBounds = b; }
                PrefabUtility.SaveAsPrefabAsset(holder, Humanoide.Characters + key + ".prefab");
                return note;
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        static void Unique(Transform root)
        {
            var used = new HashSet<string>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) { string name = t.name; int i = 1; while (!used.Add(t.name)) t.name = name + "_" + ++i; }
        }

        // ---------- ossos ----------

        static readonly string[] Needed = { "Hips", "Spine", "Head", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot" };
        static List<string> Missing(Dictionary<string, Transform> map) => Needed.Where(n => !map.ContainsKey(n)).ToList();

        /// <summary>Reconhece nomes do Meshy, Mixamo, Blender e parecidos.</summary>
        static Dictionary<string, Transform> MapBones(Transform root)
        {
            var map = new Dictionary<string, Transform>();
            var spine = new List<Transform>();
            var bones = new HashSet<Transform>(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(b => b != null));
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (bones.Count > 0 && !bones.Contains(t) && !bones.Any(b => b.IsChildOf(t) && b != t && t != root)) continue;
                if (t.GetComponent<Renderer>() != null) continue;
                string raw = t.name.ToLowerInvariant();
                int colon = raw.LastIndexOf(':');
                if (colon >= 0) raw = raw.Substring(colon + 1);
                if (raw.StartsWith("mixamorig")) raw = raw.Substring(9).TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_');
                if (raw.Contains("twist") || raw.Contains("end") || raw.Contains("ik") && !raw.Contains("spike")) continue;
                bool left = raw.Contains("left") || raw.EndsWith(".l") || raw.EndsWith("_l") || raw.StartsWith("l_") || raw.Contains("_l_");
                bool right = raw.Contains("right") || raw.EndsWith(".r") || raw.EndsWith("_r") || raw.StartsWith("r_") || raw.Contains("_r_");
                string n = raw.Replace("left", "").Replace("right", "").Replace("_", "").Replace(".", "").Replace(" ", "").Replace("-", "").Replace("bip001", "").Replace("def", "");
                string side = left ? "Left" : right ? "Right" : null;
                void Put(string key) { if (!map.ContainsKey(key)) map[key] = t; }
                if (side == null)
                {
                    if (n.Contains("hip") || n.Contains("pelvis")) Put("Hips");
                    else if (n.Contains("spine") || n.Contains("chest") || n.Contains("torso") || n.Contains("abdomen")) spine.Add(t);
                    else if (n.StartsWith("neck")) Put("Neck");
                    else if (n.StartsWith("head") && !n.Contains("front") && !n.Contains("top")) Put("Head");
                    continue;
                }
                if (n.Contains("thumb") || n.Contains("index") || n.Contains("middle") || n.Contains("ring") || n.Contains("pinky") || n.Contains("finger") || n.Contains("eye")) continue;
                if (n.Contains("shoulder") || n.Contains("clavicle") || n.Contains("collar")) Put(side + "Shoulder");
                else if (n.Contains("forearm") || n.Contains("lowerarm") || n.Contains("elbow")) Put(side + "LowerArm");
                else if (n.Contains("arm")) Put(side + "UpperArm");
                else if (n.Contains("hand") || n.Contains("wrist")) Put(side + "Hand");
                else if (n.Contains("upleg") || n.Contains("upperleg") || n.Contains("thigh")) Put(side + "UpperLeg");
                else if (n.Contains("lowerleg") || n.Contains("calf") || n.Contains("shin") || n.Contains("knee") || n == "leg") Put(side + "LowerLeg");
                else if (n.Contains("toe") || n.Contains("ball")) Put(side + "Toes");
                else if (n.Contains("foot") || n.Contains("ankle")) Put(side + "Foot");
            }
            spine = spine.OrderBy(t => { int d = 0; for (Transform p = t; p != null; p = p.parent) d++; return d; }).ToList();
            if (spine.Count > 0) map["Spine"] = spine[0];
            if (spine.Count > 1) map["Chest"] = spine[1];
            if (spine.Count > 2) map["UpperChest"] = spine[spine.Count - 1];
            return map;
        }

        /// <summary>De pé, olhando para +Z, com 1,80 m e os pés no chão.</summary>
        static void Fit(Transform body, Dictionary<string, Transform> map)
        {
            Vector3 up = map["Head"].position - (map["LeftFoot"].position + map["RightFoot"].position) * 0.5f, side = map["RightUpperLeg"].position - map["LeftUpperLeg"].position;
            Vector3 forward = Vector3.Cross(side, up);
            if (forward.sqrMagnitude < 1e-10f) throw new Problema("pose estranha: não dá para saber a frente");
            // "side" aponta para a direita do personagem; direita × cima = frente (mão esquerda da Unity).
            body.rotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up)) * body.rotation;
            Ground(body);
        }

        static void Ground(Transform body)
        {
            Bounds b = Extent(body);
            if (b.size.y < 1e-6f) throw new Problema("tamanho zero");
            body.localScale *= 1.8f / b.size.y;
            b = Extent(body);
            body.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        static Bounds Extent(Transform body)
        {
            bool any = false;
            Bounds total = default;
            foreach (Vector3 p in Points(body)) { if (any) total.Encapsulate(p); else { total = new Bounds(p, Vector3.zero); any = true; } }
            return total;
        }

        static IEnumerable<Vector3> Points(Transform body)
        {
            foreach (SkinnedMeshRenderer s in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                s.BakeMesh(baked, true);
                Matrix4x4 m = s.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices) yield return m.MultiplyPoint3x4(v);
                UnityEngine.Object.DestroyImmediate(baked);
            }
            foreach (MeshFilter f in body.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null) { Matrix4x4 m = f.transform.localToWorldMatrix; foreach (Vector3 v in f.sharedMesh.vertices) yield return m.MultiplyPoint3x4(v); }
        }

        /// <summary>Abre os braços e estica as pernas na pose T, que é a referência do Humanoid.</summary>
        static void Straighten(Transform body, Dictionary<string, Transform> map)
        {
            void Aim(string bone, string next, Vector3 way)
            {
                if (!map.TryGetValue(bone, out Transform a) || !map.TryGetValue(next, out Transform b)) return;
                a.rotation = Quaternion.FromToRotation(b.position - a.position, way) * a.rotation;
            }
            foreach (string side in new[] { "Left", "Right" })
            {
                Vector3 outward = side == "Left" ? Vector3.left : Vector3.right;
                Aim(side + "UpperArm", side + "LowerArm", outward); Aim(side + "LowerArm", side + "Hand", outward);
                Aim(side + "UpperLeg", side + "LowerLeg", Vector3.down); Aim(side + "LowerLeg", side + "Foot", Vector3.down);
                if (!map.TryGetValue(side + "Hand", out Transform hand)) continue;
                Transform finger = hand.Cast<Transform>().FirstOrDefault(c => c.GetComponent<Renderer>() == null);
                if (finger != null && (finger.position - hand.position).sqrMagnitude > 1e-6f) hand.rotation = Quaternion.FromToRotation(finger.position - hand.position, outward) * hand.rotation;
            }
        }

        /// <summary>Modelo sem ossos: encaixa o nosso esqueleto nas proporções da malha e reparte os pesos por distância.</summary>
        static GameObject AutoRig(Transform holder, GameObject body, string home, out Dictionary<string, Transform> map)
        {
            // Junta tudo numa malha só, já em pé.
            var parts = new List<CombineInstance>();
            var materials = new List<Material>();
            var temporary = new List<Mesh>();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer s) { mesh = new Mesh(); s.BakeMesh(mesh, true); temporary.Add(mesh); } else if (r.TryGetComponent(out MeshFilter f)) mesh = f.sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) { parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = r.transform.localToWorldMatrix }); materials.Add(r.sharedMaterials[Mathf.Min(i, r.sharedMaterials.Length - 1)]); }
            }
            var whole = new Mesh { name = "Corpo", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            whole.CombineMeshes(parts.ToArray(), false, true);
            foreach (Mesh m in temporary) UnityEngine.Object.DestroyImmediate(m);
            UnityEngine.Object.DestroyImmediate(body);

            Vector3[] v = whole.vertices, n = whole.normals;
            Bounds box = whole.bounds;
            // Alguns arquivos vêm deitados: a altura tem que ser o maior lado, fora a envergadura dos braços.
            if (box.size.z > box.size.y * 1.4f) { Quaternion stand = Quaternion.Euler(-90f, 0f, 0f); for (int i = 0; i < v.Length; i++) { v[i] = stand * v[i]; if (n.Length > i) n[i] = stand * n[i]; } }
            whole.vertices = v; whole.RecalculateBounds(); box = whole.bounds;
            if (box.size.z > box.size.x * 1.25f) { Quaternion turn = Quaternion.Euler(0f, 90f, 0f); for (int i = 0; i < v.Length; i++) { v[i] = turn * v[i]; if (n.Length > i) n[i] = turn * n[i]; } whole.vertices = v; whole.RecalculateBounds(); box = whole.bounds; }
            float scale = 1.8f / box.size.y;
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - new Vector3(box.center.x, box.min.y, box.center.z)) * scale;

            // Os pés apontam para a frente: se estiverem para trás, gira meia volta.
            float toes = 0f, ankles = 0f; int a1 = 0, a2 = 0;
            foreach (Vector3 p in v) { if (p.y < 0.06f) { toes += p.z; a1++; } else if (p.y > 0.12f && p.y < 0.24f) { ankles += p.z; a2++; } }
            if (a1 > 0 && a2 > 0 && toes / a1 < ankles / a2 - 0.012f) for (int i = 0; i < v.Length; i++) { v[i] = new Vector3(-v[i].x, v[i].y, -v[i].z); if (n.Length > i) n[i] = new Vector3(-n[i].x, n[i].y, -n[i].z); }
            whole.vertices = v; whole.normals = n; whole.RecalculateBounds();

            float Mid(IEnumerable<Vector3> set, Func<Vector3, float> of, float other) { float sum = 0f; int c = 0; foreach (Vector3 p in set) { sum += of(p); c++; } return c > 0 ? sum / c : other; }
            Vector3 Center(IEnumerable<Vector3> set, Vector3 other) { Vector3 sum = default; int c = 0; foreach (Vector3 p in set) { sum += p; c++; } return c > 0 ? sum / c : other; }
            float half = v.Max(p => Mathf.Abs(p.x));
            if (half < 0.28f) throw new Problema("sem ossos e com os braços colados no corpo; exporte do Meshy com o rig ou em pose T/A");
            var at = Humanoide.Rest.ToDictionary(r => r.Bone, r => r.At);
            foreach (int s in new[] { -1, 1 })
            {
                string side = s < 0 ? "Left" : "Right";
                Vector3 hand = Center(v.Where(p => p.x * s > half * 0.9f), new Vector3(s * half, 1.42f, 0f));
                // Ombro: largura do tronco na altura do peito.
                float chest = v.Where(p => p.y > 1.1f && p.y < 1.25f && p.x * s > 0f && p.x * s < 0.34f).Select(p => p.x * s).DefaultIfEmpty(0.18f).Max();
                bool open = hand.y > 1.2f;
                Vector3 shoulder = new Vector3(s * Mathf.Clamp(open ? 0.19f : chest * 0.95f, 0.13f, 0.26f), 1.42f, Mid(v.Where(p => p.y > 1.36f && p.y < 1.48f && p.x * s > 0.1f && p.x * s < 0.25f), p => p.z, 0f));
                Vector3 wrist = Vector3.Lerp(shoulder, hand, 0.9f), elbow = Vector3.Lerp(shoulder, wrist, 0.52f);
                at[side + "Shoulder"] = new Vector3(s * 0.06f, 1.42f, shoulder.z); at[side + "UpperArm"] = shoulder; at[side + "LowerArm"] = elbow; at[side + "Hand"] = wrist;
                Vector3 foot = Center(v.Where(p => p.y > 0.05f && p.y < 0.16f && p.x * s > 0f && p.x * s < 0.4f), new Vector3(s * 0.1f, 0.09f, 0f)), knee = Center(v.Where(p => p.y > 0.44f && p.y < 0.54f && p.x * s > 0.01f && p.x * s < 0.35f), new Vector3(s * 0.1f, 0.49f, 0f));
                at[side + "Foot"] = new Vector3(foot.x, 0.09f, foot.z); at[side + "LowerLeg"] = new Vector3(knee.x, 0.49f, knee.z); at[side + "UpperLeg"] = new Vector3(Mathf.Lerp(knee.x, s * 0.09f, 0.6f), 0.91f, knee.z * 0.5f); at[side + "Toes"] = new Vector3(foot.x, 0.02f, foot.z + 0.13f);
            }
            var root = new GameObject("Modelo");
            root.transform.SetParent(holder, false);
            map = new Dictionary<string, Transform>();
            foreach (var r in Humanoide.Rest) { Transform t = new GameObject(r.Bone).transform; t.SetParent(r.Parent == null ? root.transform : map[r.Parent], false); t.position = at[r.Bone]; map[r.Bone] = t; }

            // Pesos: os segmentos mais próximos mandam mais; braço não puxa perna e um lado não puxa o outro.
            string[] order = Humanoide.Rest.Select(r => r.Bone).ToArray();
            var segments = new List<(int Bone, Vector3 A, Vector3 B, float Fat, int Side, bool Arm, bool Leg)>();
            void Segment(string bone, Vector3 end, float fat) { segments.Add((Array.IndexOf(order, bone), at[bone], end, fat, bone.StartsWith("Left") ? -1 : bone.StartsWith("Right") ? 1 : 0, bone.Contains("Arm") || bone.Contains("Hand"), bone.Contains("Leg") || bone.Contains("Foot") || bone.Contains("Toes"))); }
            Segment("Hips", at["Spine"], 0.13f); Segment("Spine", at["Chest"], 0.14f); Segment("Chest", at["Neck"], 0.17f); Segment("Neck", at["Head"], 0.06f); Segment("Head", at["Head"] + Vector3.up * 0.22f, 0.12f);
            foreach (string side in new[] { "Left", "Right" })
            {
                Segment(side + "UpperArm", at[side + "LowerArm"], 0.06f); Segment(side + "LowerArm", at[side + "Hand"], 0.05f); Segment(side + "Hand", at[side + "Hand"] + (at[side + "Hand"] - at[side + "LowerArm"]).normalized * 0.16f, 0.05f);
                Segment(side + "UpperLeg", at[side + "LowerLeg"], 0.085f); Segment(side + "LowerLeg", at[side + "Foot"], 0.06f); Segment(side + "Foot", at[side + "Toes"], 0.05f);
            }
            var weights = new BoneWeight[v.Length];
            System.Threading.Tasks.Parallel.For(0, v.Length, i =>
            {
                Vector3 p = v[i];
                var near = new (int Bone, float W)[4];
                foreach (var g in segments)
                {
                    if (g.Side != 0 && p.x * g.Side < -0.03f) continue;
                    if (g.Leg && p.y > 1.02f || g.Arm && p.y < 0.5f && Mathf.Abs(p.x) < 0.2f) continue;
                    Vector3 ab = g.B - g.A;
                    float k = Mathf.Clamp01(Vector3.Dot(p - g.A, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)), d = Mathf.Max(0.006f, Vector3.Distance(p, g.A + ab * k) / g.Fat);
                    float w = 1f / (d * d * d * d);
                    for (int s = 0; s < 4; s++) if (w > near[s].W) { for (int m = 3; m > s; m--) near[m] = near[m - 1]; near[s] = (g.Bone, w); break; }
                }
                float sum = near[0].W + near[1].W + near[2].W + near[3].W;
                weights[i] = new BoneWeight { boneIndex0 = near[0].Bone, weight0 = near[0].W / sum, boneIndex1 = near[1].Bone, weight1 = near[1].W / sum, boneIndex2 = near[2].Bone, weight2 = near[2].W / sum, boneIndex3 = near[3].Bone, weight3 = near[3].W / sum };
            });
            whole.boneWeights = weights;
            var bones = new Transform[order.Length]; var poses = new Matrix4x4[order.Length];
            for (int i = 0; i < order.Length; i++) { bones[i] = map[order[i]]; poses[i] = bones[i].worldToLocalMatrix; }
            whole.bindposes = poses;
            var skin = new GameObject("Pele").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform, false);
            skin.sharedMesh = whole; skin.bones = bones; skin.rootBone = map["Hips"]; skin.sharedMaterials = materials.ToArray();
            skin.localBounds = whole.bounds;
            AssetDatabase.CreateAsset(whole, home + "corpo.asset");
            return root;
        }

        // ---------- peso e textura ----------

        static int Triangles(GameObject body)
        {
            long sum = 0;
            foreach (SkinnedMeshRenderer s in body.GetComponentsInChildren<SkinnedMeshRenderer>()) for (int i = 0; i < s.sharedMesh.subMeshCount; i++) sum += s.sharedMesh.GetIndexCount(i) / 3;
            foreach (MeshFilter f in body.GetComponentsInChildren<MeshFilter>()) for (int i = 0; i < f.sharedMesh.subMeshCount; i++) sum += f.sharedMesh.GetIndexCount(i) / 3;
            return (int)sum;
        }

        /// <summary>Guarda a malha legível (o jogo solta a cabeça do Rei) e, se for pesada, usa a simplificação da própria Unity.</summary>
        static int Lighten(GameObject body, string home)
        {
            int total = Triangles(body), after = 0, index = 0;
            foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = UnityEngine.Object.Instantiate(skin.sharedMesh);
                mesh.name = "Malha" + index;
                if (total > MaxTriangles) mesh = Simplify(mesh, MaxTriangles / (float)total);
                for (int i = 0; i < mesh.subMeshCount; i++) after += (int)mesh.GetIndexCount(i) / 3;
                AssetDatabase.CreateAsset(mesh, $"{home}malha{index++}.asset");
                skin.sharedMesh = mesh;
            }
            foreach (MeshFilter f in body.GetComponentsInChildren<MeshFilter>()) for (int i = 0; i < f.sharedMesh.subMeshCount; i++) after += (int)f.sharedMesh.GetIndexCount(i) / 3;
            return after;
        }

        static Mesh Simplify(Mesh source, float keep)
        {
            Mesh work = UnityEngine.Object.Instantiate(source);
            MeshLodUtility.GenerateMeshLods(work, -1);
            int want = 0, goal = 0;
            for (int i = 0; i < source.subMeshCount; i++) goal += (int)(source.GetIndexCount(i) / 3 * keep);
            for (int lod = 0; lod < work.lodCount; lod++)
            {
                int count = 0;
                for (int i = 0; i < work.subMeshCount; i++) count += (int)work.GetLod(i, lod).indexCount / 3;
                want = lod;
                if (count <= goal * 1.15f) break;
            }
            if (want == 0) return source;
            // Refaz a malha só com os vértices que sobraram.
            var keepIndex = new int[work.vertexCount];
            Array.Fill(keepIndex, -1);
            var order = new List<int>();
            var subs = new List<int[]>();
            for (int s = 0; s < work.subMeshCount; s++)
            {
                MeshLodRange range = work.GetLod(s, want);
                int[] triangles = work.GetIndices(s, want);
                if (triangles.Length != range.indexCount) triangles = triangles.Take((int)range.indexCount).ToArray();
                for (int i = 0; i < triangles.Length; i++) { int old = triangles[i]; if (keepIndex[old] < 0) { keepIndex[old] = order.Count; order.Add(old); } triangles[i] = keepIndex[old]; }
                subs.Add(triangles);
            }
            T[] Pick<T>(T[] all) => all == null || all.Length == 0 ? null : order.Select(i => all[i]).ToArray();
            var made = new Mesh { name = source.name, indexFormat = order.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            made.vertices = Pick(source.vertices);
            if (Pick(source.normals) is Vector3[] normals) made.normals = normals;
            if (Pick(source.tangents) is Vector4[] tangents) made.tangents = tangents;
            if (Pick(source.uv) is Vector2[] uv) made.uv = uv;
            if (Pick(source.boneWeights) is BoneWeight[] weights) { made.boneWeights = weights; made.bindposes = source.bindposes; }
            made.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) made.SetTriangles(subs[s], s);
            made.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(work);
            return made;
        }

        /// <summary>Materiais próprios do jogo com a textura do modelo. Devolve falso se nenhuma imagem entrou.</summary>
        static bool Paint(GameObject body, string home, List<string> images)
        {
            string Loose(params string[] words) => images.FirstOrDefault(f => words.Any(w => Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Contains(w)));
            string normalFile = Loose("normal"), glowFile = Loose("emiss", "emit"), colorFile = Loose("basecolor", "base_color", "albedo", "diffuse", "color") ?? images.FirstOrDefault(f => f != normalFile && f != glowFile && !f.ToLowerInvariant().Contains("metal") && !f.ToLowerInvariant().Contains("rough") && !f.ToLowerInvariant().Contains("occlusion") && !f.ToLowerInvariant().Contains("_ao"));
            if (normalFile != null && AssetImporter.GetAtPath(normalFile) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; importer.SaveAndReimport(); }
            bool all = true;
            int index = 0;
            var made = new Dictionary<Material, Material>();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                Material[] set = r.sharedMaterials;
                for (int i = 0; i < set.Length; i++)
                {
                    Material old = set[i];
                    if (old != null && made.TryGetValue(old, out Material ready)) { set[i] = ready; continue; }
                    Texture Read(params string[] names) { if (old != null) foreach (string name in names) if (old.HasProperty(name) && old.GetTexture(name) is Texture found) return found; return null; }
                    var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Material" + index };
                    Texture color = Read("baseColorTexture", "_BaseMap", "_MainTex", "diffuseTexture"), normal = Read("normalTexture", "_BumpMap"), glow = Read("emissiveTexture", "_EmissionMap");
                    if (color == null && colorFile != null) color = AssetDatabase.LoadAssetAtPath<Texture2D>(colorFile);
                    if (normal == null && normalFile != null) normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalFile);
                    if (glow == null && glowFile != null) glow = AssetDatabase.LoadAssetAtPath<Texture2D>(glowFile);
                    m.SetTexture("_BaseMap", color);
                    m.SetColor("_BaseColor", color != null ? Color.white : old != null && old.HasProperty("baseColorFactor") ? old.GetColor("baseColorFactor") : old != null && old.HasProperty("_BaseColor") ? old.GetColor("_BaseColor") : Color.gray);
                    if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                    if (glow != null) { m.SetTexture("_EmissionMap", glow); m.SetColor("_EmissionColor", Color.white * 1.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
                    m.SetFloat("_Smoothness", 0.25f);
                    all &= color != null;
                    AssetDatabase.CreateAsset(m, $"{home}material{index++}.mat");
                    if (old != null) made[old] = m;
                    set[i] = m;
                }
                r.sharedMaterials = set;
            }
            return all;
        }
    }
}
