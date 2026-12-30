using System;
using UnityEngine;

namespace Fenda
{
    /// <summary>Peças da interface. Tudo é medido numa tela de 1080 de altura e escala sozinho.</summary>
    public static partial class Ui
    {
        public static readonly Color Accent = new Color(0.93f, 0.66f, 0.24f);
        public static readonly Color Panel = new Color(0.055f, 0.065f, 0.075f, 0.94f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color Dim = new Color(0.72f, 0.75f, 0.78f);
        public static readonly Color Bad = new Color(0.92f, 0.28f, 0.22f);
        public static readonly Color Good = new Color(0.45f, 0.85f, 0.5f);

        static GUIStyle s_label, s_field;
        

        public static float S => Screen.height / 1080f;
        public static float W => Screen.width / S;
        public const float H = 1080f;

        public static Rect Px(Rect r) => new Rect(r.x * S, r.y * S, r.width * S, r.height * S);

        public static void Fill(Rect r, Color color, float radius = 0f)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(Px(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius * S);
        }

        public static void Text(Rect r, string text, float size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, bool shadow = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            s_label ??= new GUIStyle(GUI.skin.label) { wordWrap = true, padding = new RectOffset(), margin = new RectOffset(), richText = false };
            s_label.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * S));
            s_label.alignment = anchor;
            Font fat = bold && size >= 26f && text[0] != '▼' ? Gorda : null;
            s_label.font = fat;
            s_label.fontStyle = bold && fat == null ? FontStyle.Bold : FontStyle.Normal;
            if (shadow && fat != null)
            {
                // Contorno preto em volta, como letreiro de gibi.
                float o = Mathf.Clamp(size * 0.055f, 1.5f, 5f);
                s_label.normal.textColor = s_label.hover.textColor = new Color(0f, 0f, 0f, color.a * color.a);
                for (int i = 0; i < 8; i++) GUI.Label(Px(new Rect(r.x + Mathf.Cos(i * 0.7854f) * o, r.y + Mathf.Sin(i * 0.7854f) * o + (i == 2 ? o : 0f), r.width, r.height)), text, s_label);
            }
            else if (shadow)
            {
                s_label.normal.textColor = s_label.hover.textColor = new Color(0f, 0f, 0f, color.a * 0.75f);
                GUI.Label(Px(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height)), text, s_label);
            }
            Color ink = color.gamma; // o IMGUI escurece a cor do texto em espaço linear
            ink.a = color.a;
            s_label.normal.textColor = s_label.hover.textColor = ink;
            GUI.Label(Px(r), text, s_label);
        }

        static bool Hover(Rect r) => GUI.enabled && Px(r).Contains(Event.current.mousePosition);

        public static bool Button(Rect r, string text, bool strong = false, bool selected = false, float size = 24f, bool enabled = true, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            bool old = GUI.enabled;
            GUI.enabled = old && enabled;
            bool focus = Foco(r), over = Hover(r) && !Entrada.NoControle || focus;
            if (focus) Borda(r);
            Color back = strong ? (over ? new Color(1f, 0.76f, 0.36f) : Accent) : selected ? new Color(Accent.r, Accent.g, Accent.b, 0.22f) : new Color(1f, 1f, 1f, over ? 0.13f : 0.06f);
            if (!enabled) back = new Color(1f, 1f, 1f, 0.03f);
            Fill(r, back, 5f);
            if (selected) Fill(new Rect(r.x, r.y + 4f, 4f, r.height - 8f), Accent, 2f);
            Color ink = !enabled ? new Color(1f, 1f, 1f, 0.3f) : strong ? new Color(0.08f, 0.07f, 0.05f) : Color.white;
            float pad = Mathf.Min(16f, r.width * 0.08f);
            Text(new Rect(r.x + pad, r.y, r.width - pad * 2f, r.height), text, size, ink, anchor, strong);
            bool clicked = GUI.Button(Px(r), GUIContent.none, GUIStyle.none) || Apertou(focus);
            GUI.enabled = old;
            if (clicked) Sfx.Flat(ProceduralAudio.Click(), 0.5f);
            return clicked;
        }

        public static string Field(Rect r, string value, int max)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.5f), 5f);
            s_field ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            s_field.fontSize = Mathf.RoundToInt(26f * S);
            s_field.normal.textColor = s_field.focused.textColor = s_field.hover.textColor = s_field.active.textColor = Color.white;
            return GUI.TextField(Px(r), value, max, s_field);
        }

        static void RowBack(Rect r, string label, string hint)
        {
            Fill(r, new Color(1f, 1f, 1f, Hover(r) ? 0.055f : 0.025f), 4f);
            bool two = !string.IsNullOrEmpty(hint);
            Text(new Rect(r.x + 18f, r.y + (two ? 5f : 0f), r.width * 0.5f, two ? 28f : r.height), label, 22f, Color.white);
            if (two) Text(new Rect(r.x + 18f, r.y + 30f, r.width * 0.52f, 22f), hint, 16f, Dim);
        }

        public static float Slider(Rect r, string label, float value, float min, float max, string shown, string hint = null)
        {
            bool focus = Foco(r, true);
            if (focus) Borda(r);
            if (focus) Fill(r, new Color(0.055f, 0.065f, 0.075f), 5f);
            RowBack(r, label, hint);
            if (focus && s_adjust != 0 && Event.current.type == EventType.Repaint) { value = Mathf.Clamp(value + s_adjust * (max - min) * 0.05f, min, max); s_adjust = 0; GUI.changed = true; }
            var bar = new Rect(r.x + r.width * 0.55f, r.y + r.height * 0.5f - 14f, r.width * 0.33f, 28f);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && Px(bar).Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); value = At(bar, min, max); GUI.changed = true; }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id) { value = At(bar, min, max); e.Use(); GUI.changed = true; }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
            float t = Mathf.InverseLerp(min, max, value);
            Fill(new Rect(bar.x, bar.y + 11f, bar.width, 6f), new Color(1f, 1f, 1f, 0.15f), 3f);
            Fill(new Rect(bar.x, bar.y + 11f, bar.width * t, 6f), Accent, 3f);
            Fill(new Rect(bar.x + bar.width * t - 8f, bar.y + 6f, 16f, 16f), Color.white, 8f);
            Text(new Rect(r.xMax - r.width * 0.11f, r.y, r.width * 0.1f, r.height), shown, 21f, Color.white, TextAnchor.MiddleRight);
            return value;
        }

        static float At(Rect bar, float min, float max) => Mathf.Lerp(min, max, Mathf.Clamp01((Event.current.mousePosition.x / S - bar.x) / bar.width));

        public static bool Toggle(Rect r, string label, bool value, string hint = null)
        {
            bool focus = Foco(r);
            if (focus) { Borda(r); Fill(r, new Color(0.055f, 0.065f, 0.075f), 5f); }
            RowBack(r, label, hint);
            var box = new Rect(r.xMax - 82f, r.y + r.height * 0.5f - 15f, 60f, 30f);
            Fill(box, value ? Accent : new Color(1f, 1f, 1f, 0.16f), 15f);
            Fill(new Rect(value ? box.xMax - 26f : box.x + 4f, box.y + 4f, 22f, 22f), Color.white, 11f);
            if (!(GUI.Button(Px(r), GUIContent.none, GUIStyle.none) || Apertou(focus))) return value;
            Sfx.Flat(ProceduralAudio.Click(), 0.5f);
            return !value;
        }

        public static int Choice(Rect r, string label, int value, string[] options, string hint = null)
        {
            RowBack(r, label, hint);
            float x = r.x + r.width * 0.55f, w = r.width * 0.43f, h = r.height - 12f;
            if (Button(new Rect(x, r.y + 6f, 44f, h), "<")) value = (value - 1 + options.Length) % options.Length;
            if (Button(new Rect(x + w - 44f, r.y + 6f, 44f, h), ">")) value = (value + 1) % options.Length;
            value = Mathf.Clamp(value, 0, options.Length - 1);
            Text(new Rect(x + 48f, r.y, w - 96f, r.height), options[value], 21f, Color.white, TextAnchor.MiddleCenter);
            return value;
        }

        public static void Bar(Rect r, float value, Color color)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.55f), 2f);
            if (value > 0.004f) Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), color, 2f);
        }

    }
}
