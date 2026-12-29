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
            for (int c = 0; c < 4; c++) for (int p = 0; p < 3; p++) for (int l = 1; l <= 4; l++)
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

        static ModeloArma Make(int c, int p, int l, Transform parent) => ModeloArma.Montar(parent, (Classe)c, p, l, true);
    }
}
