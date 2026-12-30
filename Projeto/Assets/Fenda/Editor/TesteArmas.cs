using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fenda.EditorTools
{
    /// <summary>Desenha as armas de todas as classes, caminhos e níveis e acusa pixel inválido ou claro demais.</summary>
    public static class TesteArmas
    {
        public static void Rodar()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.nearClipPlane = 0.01f; cam.fieldOfView = 70f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray; cam.allowHDR = true;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGBFloat);
            cam.targetTexture = rt;
            var read = new Texture2D(640, 360, TextureFormat.RGBAFloat, false);
            (float Max, int Bad) Shot()
            {
                cam.Render();
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); RenderTexture.active = null;
                float max = 0f; int bad = 0;
                foreach (Color c in read.GetPixels()) { float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); if (float.IsNaN(m) || float.IsInfinity(m) || float.IsNaN(c.r) || float.IsNaN(c.g) || float.IsNaN(c.b)) bad++; else max = Mathf.Max(max, m); }
                return (max, bad);
            }
            int wrong = 0;
            for (int c = 0; c < 4; c++) for (int p = 0; p < Dados.Caminhos; p++) for (int l = 1; l <= 4; l++)
            {
                ModeloArma gun = Make(c, p, l, cam.transform);
                gun.Root.localPosition = new Vector3(0f, -0.1f, 0.3f);
                (float max, int bad) = Shot();
                if (bad > 0 || max > 500f)
                {
                    wrong++;
                    Debug.Log($"[TESTE] FALHOU: {(Classe)c} caminho {p} nível {l}: máximo {max:0}, {bad} pixels inválidos");
                    foreach (Renderer r in gun.Root.GetComponentsInChildren<Renderer>())
                    {
                        r.enabled = false;
                        (float without, int left) = Shot();
                        if (left < bad || without < max * 0.7f) Debug.Log($"[TESTE]    peça {r.name} em {r.transform.parent.name}, material {r.sharedMaterial.name}, escala {r.transform.lossyScale}: sem ela {without:0} / {left}");
                        r.enabled = true;
                    }
                }
                UnityEngine.Object.DestroyImmediate(gun.Root.gameObject);
            }
            Debug.Log($"[TESTE] armas: {(wrong == 0 ? "TUDO CERTO" : wrong + " FALHA(S)")}");
        }

        /// <summary>Retrato de todos os personagens numa foto só. -saida ARQUIVO.</summary>
        public static void Retrato()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(35f, 200f, 0f); sun.intensity = 1.6f; sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.62f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 2.3f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.24f, 0.32f);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2f, 12f), Quaternion.Euler(0f, 180f, 0f));
            string[] clips = { "Parado", "SegurarArma", "SegurarEspada", "SegurarArma", "SegurarArco", "Correr", "Golpe1", "Erguer", "Levantar", "Pular", "Cair", "Morrer", "Andar", "Golpe3", "Invocar", "Dano", "Mirar", "GolpeForte" };
            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            for (int i = 0; i < 18; i++)
            {
                GameObject body = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Humanoide.Characters + Humanoide.Keys[i % 9] + ".prefab"), new Vector3(4.4f - (i % 9) * 1.1f, i < 9 ? 2.15f : 0f, 0f), Quaternion.Euler(0f, i < 9 ? 20f : 55f, 0f));
                if (body.TryGetComponent(out CorpoProvisorio look)) typeof(CorpoProvisorio).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(look, null);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Humanoide.Folder + clips[i] + ".anim");
                Vector3 at = body.transform.position; Quaternion turn = body.transform.rotation;
                AnimationMode.SampleAnimationClip(body, clip, clip.length * 0.5f);
                body.transform.SetPositionAndRotation(at, turn);
            }
            AnimationMode.EndSampling();
            var rt = new RenderTexture(1400, 620, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            var read = new Texture2D(1400, 620, TextureFormat.RGB24, false);
            RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, 1400, 620), 0, 0); RenderTexture.active = null;
            string[] args = Environment.GetCommandLineArgs();
            System.IO.File.WriteAllBytes(args[Array.IndexOf(args, "-saida") + 1], read.EncodeToJPG(85));
            AnimationMode.StopAnimationMode();
        }

        static ModeloArma Make(int c, int p, int l, Transform parent) => ModeloArma.Montar(parent, (Classe)c, p, l, true);
    }
}
