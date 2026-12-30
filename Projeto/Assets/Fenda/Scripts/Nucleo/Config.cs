using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fenda
{
    public static class Camadas
    {
        public const int Mundo = 0, Jogador = 8, Inimigo = 9, Solto = 10, Porta = 11;
        public const int Solido = 1 << Mundo | 1 << Porta;
        public const int Tiro = Solido | 1 << Inimigo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Physics.IgnoreLayerCollision(Jogador, Jogador);
            Physics.IgnoreLayerCollision(Jogador, Inimigo);
            Physics.IgnoreLayerCollision(Jogador, Solto);
            Physics.IgnoreLayerCollision(Inimigo, Inimigo);
            Physics.IgnoreLayerCollision(Inimigo, Solto);
            Physics.IgnoreLayerCollision(Inimigo, Mundo);
            Physics.IgnoreLayerCollision(Inimigo, Porta);
        }
    }

    /// <summary>O que o jogador ajusta nas opções. Adaptado do GameSettings do Exile.</summary>
    [Serializable]
    public sealed class Config
    {
        public string nickname = "Jogador";
        public string lastIp = "";
        public float sensitivity = 1f, master = 0.8f, fov = 96f, shake = 1f;
        public float music = 0.8f, effects = 1f, padSpeed = 1f;
        public int quality = 2;
        public bool invertY, fullscreen = true, showFps, comic = true;
        /// <summary>Teclas na ordem de <see cref="Acao"/>. Vazio usa as de fábrica.</summary>
        public int[] keys = new int[0];
        /// <summary>Dicas que já apareceram uma vez (um bit por dica).</summary>
        public int hints;
        /// <summary>Dificuldade escolhida por último na sala de espera.</summary>
        public int danger;

        static Config s_current;
        static UniversalRenderPipelineAsset s_pipeline;
        static Volume s_volume;
        static ColorAdjustments s_color;
        static Bloom s_bloom;
        static Vignette s_vignette;

        public static readonly string[] Qualities = { "Baixa", "Média", "Alta" };
        public static Config Current => s_current ??= Load();
        static string FilePath => Argument("-config") ?? Path.Combine(Application.persistentDataPath, "config.json");

        public static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        public static bool Flag(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            s_current = Load();
            s_current.Apply();
            if (!Flag("-screen-width") && !Application.isEditor) s_current.ApplyWindow();
        }

        static Config Load()
        {
            var config = new Config();
            // Primeira vez nesta versão: aproveita nome e ajustes da outra, só lendo o arquivo dela.
            string mine = FilePath, other = Path.Combine(Application.persistentDataPath, "..", "A Fenda", "config.json");
            try { if (File.Exists(mine) || Argument("-config") == null && File.Exists(mine = other)) JsonUtility.FromJsonOverwrite(File.ReadAllText(mine), config); }
            catch (Exception e) { Debug.LogWarning($"Configurações ilegíveis, usando o padrão: {e.Message}"); config = new Config(); }
            config.nickname = CleanName(config.nickname);
            config.quality = Mathf.Clamp(config.quality, 0, 2);
            config.sensitivity = Mathf.Clamp(config.sensitivity, 0.05f, 6f);
            config.fov = Mathf.Clamp(config.fov, 75f, 120f);
            config.music = Mathf.Clamp01(config.music);
            config.effects = Mathf.Clamp01(config.effects);
            config.padSpeed = Mathf.Clamp(config.padSpeed, 0.2f, 3f);
            config.keys ??= new int[0];
            return config;
        }

        public static string CleanName(string name)
        {
            name = (name ?? "").Replace("<", "").Replace(">", "").Trim();
            if (name.Length > 14) name = name.Substring(0, 14);
            return name.Length == 0 ? "Jogador" : name;
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Debug.LogWarning($"Não deu para salvar as configurações: {e.Message}"); }
        }

        public float VerticalFov => 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 9f / 16f) * Mathf.Rad2Deg;

        public void ApplyWindow()
        {
            Resolution screen = Screen.currentResolution;
            if (fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Mathf.Min(1280, screen.width), Mathf.Min(720, screen.height), FullScreenMode.Windowed);
        }

        public void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value), 60, 240);
            AudioListener.volume = master;
            if (s_pipeline == null)
            {
                // Trabalha numa cópia: mexer no original alteraria o arquivo do projeto.
                var source = (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
                if (source != null) QualitySettings.renderPipeline = s_pipeline = UnityEngine.Object.Instantiate(source);
            }
            if (s_pipeline != null)
            {
                s_pipeline.renderScale = quality switch { 0 => 0.7f, 1 => 0.88f, _ => 1f };
                s_pipeline.shadowDistance = quality switch { 0 => 18f, 1 => 32f, _ => 50f };
                s_pipeline.mainLightShadowmapResolution = quality == 0 ? 1024 : 2048;
                s_pipeline.shadowCascadeCount = quality == 0 ? 1 : 2;
            }
            EnsureVolume();
            s_bloom.active = quality > 0;
            foreach (FullScreenPassRendererFeature pass in Resources.FindObjectsOfTypeAll<FullScreenPassRendererFeature>()) if (pass.name == "Quadrinho") pass.SetActive(comic);
        }

        static void EnsureVolume()
        {
            if (s_volume != null) return;
            var host = new GameObject("Imagem");
            UnityEngine.Object.DontDestroyOnLoad(host);
            s_volume = host.AddComponent<Volume>();
            s_volume.isGlobal = true;
            s_volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            s_color = profile.Add<ColorAdjustments>();
            s_color.contrast.Override(12f);
            s_color.saturation.Override(14f);
            s_bloom = profile.Add<Bloom>();
            s_bloom.intensity.Override(0.75f);
            s_bloom.threshold.Override(1.05f);
            s_bloom.clamp.Override(10f); // um ponto muito claro não pode cegar a tela toda
            s_vignette = profile.Add<Vignette>();
            s_vignette.intensity.Override(0.2f);
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            s_volume.sharedProfile = profile;
        }

        /// <summary>Tom de cada mundo, e o vermelho de quem está mal.</summary>
        public static void Mood(Color filter, float exposure, float hurt)
        {
            EnsureVolume();
            s_color.colorFilter.Override(filter);
            s_color.postExposure.Override(exposure);
            s_color.saturation.Override(Mathf.Lerp(14f, -55f, hurt));
            s_vignette.intensity.Override(Mathf.Lerp(0.2f, 0.42f, hurt));
            s_vignette.color.Override(Color.Lerp(Color.black, new Color(0.5f, 0f, 0f), hurt));
        }

        public void ApplyTo(Camera camera)
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = quality == 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }
    }
}
