using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Navegação dos menus pelo controle: cada botão desenhado se registra e o direcional pula para o mais perto.</summary>
    public static partial class Ui
    {
        static readonly List<Rect> s_now = new List<Rect>(), s_shown = new List<Rect>(), s_nowSlides = new List<Rect>(), s_slides = new List<Rect>();
        static Rect s_focus;
        static bool s_press;
        static int s_pressFrame, s_adjust;
        static Font s_comic;
        static bool s_fontTried;

        /// <summary>Letra gorda de quadrinhos para os títulos. Vem do Windows; sem ela, fica a normal.</summary>
        static Font Gorda
        {
            get
            {
                if (s_fontTried) return s_comic;
                s_fontTried = true;
                foreach (string name in Font.GetOSInstalledFontNames()) if (name == "Impact") { s_comic = Font.CreateDynamicFontFromOSFont("Impact", 48); break; }
                return s_comic;
            }
        }

        public static void NovoQuadro()
        {
            if (Event.current.type != EventType.Repaint) return;
            s_shown.Clear(); s_shown.AddRange(s_now); s_now.Clear();
            s_slides.Clear(); s_slides.AddRange(s_nowSlides); s_nowSlides.Clear();
            if (s_shown.Count > 0 && !s_shown.Contains(s_focus)) s_focus = s_shown[0];
            if (Time.frameCount > s_pressFrame + 1) { s_press = false; s_adjust = 0; }
        }

        /// <summary>Registra um retângulo clicável. Verdadeiro se o controle está em cima dele.</summary>
        public static bool Foco(Rect r, bool slide = false)
        {
            if (!GUI.enabled) return false;
            if (Event.current.type == EventType.Repaint) { s_now.Add(r); if (slide) s_nowSlides.Add(r); }
            return Entrada.NoControle && s_focus.Equals(r);
        }

        public static bool Apertou(bool focus)
        {
            if (!focus || !s_press || Event.current.type != EventType.Repaint) return false;
            s_press = false;
            GUI.changed = true;
            return true;
        }

        static void Borda(Rect r) => Fill(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), Color.white, 9f);

        public static void Apertar() { s_press = true; s_pressFrame = Time.frameCount; }

        /// <param name="way">Direção na tela: y positivo é para cima.</param>
        public static void Andar(Vector2 way)
        {
            if (Mathf.Abs(way.x) > 0.5f && s_slides.Contains(s_focus)) { s_adjust = way.x > 0f ? 1 : -1; s_pressFrame = Time.frameCount; return; }
            way.y = -way.y;
            Rect best = s_focus;
            float score = float.MaxValue;
            foreach (Rect r in s_shown)
            {
                Vector2 d = r.center - s_focus.center;
                float along = Vector2.Dot(d, way), side = Mathf.Abs(d.x * way.y - d.y * way.x);
                if (r.Equals(s_focus) || along < 4f || along + side * 2.2f >= score) continue;
                score = along + side * 2.2f;
                best = r;
            }
            if (!best.Equals(s_focus)) Sfx.Flat(ProceduralAudio.Click(), 0.25f, 1.5f);
            s_focus = best;
        }
    }
}
