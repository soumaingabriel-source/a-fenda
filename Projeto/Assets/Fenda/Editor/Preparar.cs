using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Fenda.EditorTools
{
    /// <summary>Monta materiais, prefabs e a cena; e gera a build. Pode rodar de novo quando quiser.</summary>
    public static class Preparar
    {
        const string Prefabs = "Assets/Fenda/Prefabs/", Scene = "Assets/Fenda/Fenda.unity";

        [MenuItem("Fenda/Preparar projeto")]
        public static void Tudo()
        {
            Directory.CreateDirectory(Texturas.Mat); Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();
            Materials();
            Texturas.Importar(Texturas.Originals, false);
            Humanoide.Provisorios();
            Personagens.Importar(Personagens.Originals, false);
            Network();
            AssetDatabase.SaveAssets();
            Debug.Log("[Fenda] projeto pronto");
        }

        /// <summary>Linha de comando: só materiais, prefabs e cena, sem refazer arte.</summary>
        public static void Rapido() { Directory.CreateDirectory(Texturas.Mat); Directory.CreateDirectory(Prefabs); Materials(); Network(); AssetDatabase.SaveAssets(); Debug.Log("[Fenda] projeto pronto"); }

        public static Material Asset(string name, string shader)
        {
            string path = Texturas.Mat + name + ".mat";
            var found = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader want = Shader.Find(shader);
            if (want == null) throw new Exception("Shader não encontrado: " + shader);
            if (found == null) { found = new Material(want) { name = name }; AssetDatabase.CreateAsset(found, path); }
            else if (found.shader != want) found.shader = want;
            return found;
        }

        static void Materials()
        {
            Material plain = Asset("base_liso", "Universal Render Pipeline/Lit");
            plain.SetFloat("_Smoothness", 0.25f);
            Material glow = Asset("base_luz", "Universal Render Pipeline/Lit");
            glow.EnableKeyword("_EMISSION");
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            glow.SetColor("_EmissionColor", Color.white * 3f);
            Texture2D dot = Dot();
            Transparent(Asset("fx_soma", "Universal Render Pipeline/Unlit"), true, null);
            Transparent(Asset("fx_alfa", "Universal Render Pipeline/Unlit"), false, null);
            Transparent(Asset("fx_particula", "Universal Render Pipeline/Particles/Unlit"), true, dot);
            Transparent(Asset("fx_fumaca", "Universal Render Pipeline/Particles/Unlit"), false, dot);
            Comic();
            Icon();
            Asset("base_liso_particula", "Universal Render Pipeline/Particles/Simple Lit");
            void Sky(string name, Color top, Color middle, Color low, Color band, float stars, float clouds)
            {
                Material m = Asset(name, "Fenda/Ceu");
                m.SetColor("_Topo", top); m.SetColor("_Meio", middle); m.SetColor("_Base", low); m.SetColor("_Brilho", band); m.SetFloat("_Estrelas", stars); m.SetFloat("_Nuvens", clouds);
                EditorUtility.SetDirty(m);
            }
            Sky("ceu_castelo", new Color(0.3f, 0.26f, 0.5f), new Color(1f, 0.52f, 0.24f), new Color(0.42f, 0.22f, 0.16f), new Color(1f, 0.62f, 0.25f), 0.1f, 0.75f);
            Sky("ceu_cidade", new Color(0.05f, 0.04f, 0.2f), new Color(0.42f, 0.14f, 0.55f), new Color(0.08f, 0.04f, 0.16f), new Color(1f, 0.25f, 0.6f), 0.9f, 0.5f);
            Sky("ceu_ermo", new Color(0.05f, 0.48f, 0.78f), new Color(0.72f, 0.88f, 0.86f), new Color(0.66f, 0.5f, 0.34f), new Color(1f, 0.82f, 0.45f), 0f, 0.6f);
            Sky("ceu_fenda", new Color(0.07f, 0.03f, 0.2f), new Color(0.32f, 0.12f, 0.5f), new Color(0.05f, 0.02f, 0.12f), new Color(0.45f, 0.3f, 1f), 1f, 0.8f);
        }

        /// <summary>Liga o passe de quadrinhos no desenhista da URP. O jogo liga e desliga pelas opções.</summary>
        static void Comic()
        {
            Material ink = Asset("tela_quadrinho", "Fenda/Quadrinho");
            ink.SetFloat("_Traco", 2.4f); ink.SetFloat("_Degraus", 0.8f); ink.SetFloat("_Hachura", 0.75f); ink.SetFloat("_Riscos", 0.6f); ink.SetFloat("_Cor", 1.12f);
            EditorUtility.SetDirty(ink);
            const string path = "Assets/Settings/PC_Renderer.asset";
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(path);
            var pass = data.rendererFeatures.Find(f => f is UnityEngine.Rendering.Universal.FullScreenPassRendererFeature) as UnityEngine.Rendering.Universal.FullScreenPassRendererFeature;
            bool made = pass == null;
            if (made) pass = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>();
            pass.name = "Quadrinho";
            pass.injectionPoint = UnityEngine.Rendering.Universal.FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            pass.fetchColorBuffer = true;
            pass.requirements = UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Depth;
            pass.passMaterial = ink;
            if (made)
            {
                AssetDatabase.AddObjectToAsset(pass, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(pass, out string _, out long id);
                var s = new SerializedObject(data);
                SerializedProperty list = s.FindProperty("m_RendererFeatures"), map = s.FindProperty("m_RendererFeatureMap");
                int at = list.arraySize;
                list.InsertArrayElementAtIndex(at); list.GetArrayElementAtIndex(at).objectReferenceValue = pass;
                map.InsertArrayElementAtIndex(at); map.GetArrayElementAtIndex(at).longValue = id;
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(pass); EditorUtility.SetDirty(data);
        }

        /// <summary>Ícone do jogo: a Fenda no meio, castelo de um lado e cidade do outro.</summary>
        static void Icon()
        {
            const string path = "Assets/Fenda/Texturas/icone.png";
            if (!File.Exists(path))
            {
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                        float corner = new Vector2(Mathf.Max(0f, Mathf.Abs(u) - 0.72f), Mathf.Max(0f, Mathf.Abs(v) - 0.72f)).magnitude;
                        float crack = (Mathf.PingPong(v * 2.6f + 0.35f, 1f) - 0.5f) * 0.3f + (Mathf.PingPong(v * 6.1f, 1f) - 0.5f) * 0.12f, off = Mathf.Abs(u - crack), wide = 0.17f * Mathf.Clamp01(1.05f - Mathf.Abs(v));
                        bool left = u < crack;
                        Color c = left ? Color.Lerp(new Color(0.55f, 0.2f, 0.08f), new Color(1f, 0.62f, 0.22f), v * 0.5f + 0.5f) : Color.Lerp(new Color(0.05f, 0.12f, 0.35f), new Color(0.15f, 0.7f, 0.95f), v * 0.5f + 0.5f);
                        // Silhuetas: ameias de um lado, prédios do outro.
                        float roof = left ? -0.18f + (Mathf.Repeat(u * 5f, 1f) < 0.5f ? 0.16f : 0f) + (u < -0.55f && u > -0.85f ? 0.42f : 0f) : -0.3f + Mathf.Floor(Mathf.PerlinNoise(Mathf.Floor(u * 7f) * 0.73f, 4f) * 5f) * 0.17f;
                        if (v < roof) c = left ? new Color(0.16f, 0.06f, 0.06f) : new Color(0.03f, 0.04f, 0.13f);
                        c = Color.Lerp(c, new Color(0.65f, 0.3f, 1f), Mathf.Clamp01(1f - (off - wide) * 5f) * 0.75f);
                        if (off < wide) c = Color.Lerp(new Color(0.75f, 0.5f, 1f), Color.white, 1f - off / Mathf.Max(0.001f, wide));
                        if (off > wide && off < wide + 0.035f) c = new Color(0.04f, 0.02f, 0.08f);
                        c.a = Mathf.Clamp01((0.24f - corner) * 60f);
                        if (corner > 0.18f) c = new Color(0.04f, 0.02f, 0.08f, c.a);
                        tex.SetPixel(x, y, c);
                    }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var target = UnityEditor.Build.NamedBuildTarget.Unknown;
            PlayerSettings.SetIcons(target, new[] { icon }, IconKind.Any);
        }

        static Texture2D Dot()
        {
            const string path = "Assets/Fenda/Texturas/fx_ponto.png";
            Directory.CreateDirectory("Assets/Fenda/Texturas");
            if (!File.Exists(path))
            {
                var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float r = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f, a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, a)); }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Transparent(Material m, bool add, Texture2D map)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", add ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            if (map != null) m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
        }

        // ---------- rede: prefabs e cena ----------

        static GameObject Prefab(string name, params Type[] parts)
        {
            string path = Prefabs + name + ".prefab";
            var host = new GameObject(name);
            foreach (Type part in parts) host.AddComponent(part);
            Configure(host);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(host, path);
            UnityEngine.Object.DestroyImmediate(host);
            return saved;
        }

        static void Configure(GameObject host)
        {
            if (host.TryGetComponent(out NetworkObject net)) { net.SynchronizeTransform = true; net.DontDestroyWithOwner = false; }
            if (host.TryGetComponent(out NetworkTransform t))
            {
                t.SyncPositionX = t.SyncPositionY = t.SyncPositionZ = true;
                t.SyncRotAngleX = t.SyncRotAngleZ = false; t.SyncRotAngleY = true;
                t.SyncScaleX = t.SyncScaleY = t.SyncScaleZ = false;
                t.PositionThreshold = 0.02f; t.RotAngleThreshold = 1.5f; t.UseHalfFloatPrecision = false; t.Interpolate = true;
            }
        }

        static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var s = new SerializedObject(target);
            SerializedProperty p = s.FindProperty(field);
            if (p == null) throw new Exception($"{target.GetType().Name} não tem o campo {field}");
            p.objectReferenceValue = value;
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Network()
        {
            GameObject player = Prefab("Jogador", typeof(NetworkObject), typeof(CharacterController), typeof(Movimento), typeof(Jogador));
            GameObject enemy = Prefab("Inimigo", typeof(NetworkObject), typeof(NetworkTransform), typeof(Inimigo));
            GameObject gadget = Prefab("Engenho", typeof(NetworkObject), typeof(Engenho));
            GameObject match = Prefab("Partida", typeof(NetworkObject), typeof(Partida));
            Set(match.GetComponent<Partida>(), "inimigoPrefab", enemy);
            Set(match.GetComponent<Partida>(), "engenhoPrefab", gadget);
            PrefabUtility.SavePrefabAsset(match);

            const string listPath = Prefabs + "Rede.asset";
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(listPath);
            if (list == null) { list = ScriptableObject.CreateInstance<NetworkPrefabsList>(); AssetDatabase.CreateAsset(list, listPath); }
            foreach (NetworkPrefab old in new List<NetworkPrefab>(list.PrefabList)) list.Remove(old);
            foreach (GameObject prefab in new[] { player, enemy, gadget, match }) list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var net = new GameObject("Rede");
            var manager = net.AddComponent<NetworkManager>();
            var transport = net.AddComponent<UnityTransport>();
            manager.NetworkConfig ??= new NetworkConfig();
            NetworkConfig config = manager.NetworkConfig;
            config.NetworkTransport = transport;
            config.EnableSceneManagement = false;
            config.ConnectionApproval = true;
            config.TickRate = 30;
            config.ProtocolVersion = 5; // aumente quando a rede mudar: versões diferentes não se conectam
            config.PlayerPrefab = null;
            config.ForceSamePrefabs = true;
            config.Prefabs ??= new NetworkPrefabs();
            config.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { list };
            transport.MaxPacketQueueSize = 512;
            transport.DisconnectTimeoutMS = 12000;
            var session = new GameObject("Sessao").AddComponent<Sessao>();
            Set(session, "network", manager); Set(session, "transport", transport); Set(session, "playerPrefab", player); Set(session, "matchPrefab", match);
            new GameObject("Menu").AddComponent<Menu>();
            EditorSceneManager.SaveScene(scene, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };

            var hashes = new HashSet<string>();
            foreach (GameObject prefab in new[] { player, enemy, gadget, match })
            {
                string hash = new SerializedObject(prefab.GetComponent<NetworkObject>()).FindProperty("GlobalObjectIdHash").longValue.ToString();
                if (hash == "0" || !hashes.Add(hash)) throw new Exception($"Prefab de rede {prefab.name} sem identificação própria ({hash})");
            }
        }

        // ---------- build ----------

        [MenuItem("Fenda/Gerar build")]
        public static void Build() => Build(Path.GetFullPath(Path.Combine(Application.dataPath, "../../Jogo/A Fenda Experimental.exe")), false);

        /// <summary>Linha de comando: -saida CAMINHO.</summary>
        public static void BuildTeste()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-saida");
            Build(args[i + 1], Array.IndexOf(args, "-dev") >= 0);
        }

        /// <summary>Linha de comando: refaz tudo, com as artes que já existirem, e gera o jogo em Jogo/.</summary>
        public static void TudoEBuild() { Tudo(); Build(); }

        /// <summary>Linha de comando: confere as armas e gera a build de teste.</summary>
        public static void ArmasEBuild() { TesteArmas.Rodar(); BuildTeste(); }

        /// <summary>Linha de comando: refaz materiais, prefabs e cena e já gera a build de teste.</summary>
        public static void RapidoEBuild() { Rapido(); BuildTeste(); }

        /// <summary>Linha de comando: refaz tudo, texturas também, e gera a build de teste.</summary>
        public static void TudoETeste() { Tudo(); BuildTeste(); }

        static void Build(string file, bool development)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // Só DirectX 11: metade dos shaders para compilar e menos engasgo na primeira vez que um efeito aparece.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = file, target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None
            });
            // Sobra da compilação que a própria Unity avisa para não distribuir.
            string spare = Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + "_BackUpThisFolder_ButDontShipItWithYourGame");
            if (Directory.Exists(spare)) Directory.Delete(spare, true);
            Debug.Log($"[Fenda] build {report.summary.result}, {report.summary.totalSize / 1048576} MB, {report.summary.totalErrors} erros, {report.summary.totalTime.TotalSeconds:0} s");
            if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
