using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    /// <summary>Small IMGUI helpers and procedurally generated UI textures.</summary>
    public static class UiDraw
    {
        static Texture2D white, circle, ring, scope;
        static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();

        public static Texture2D WhiteTex
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1);
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                }
                return white;
            }
        }

        public static Texture2D CircleTex => circle != null ? circle : (circle = MakeCircle(128, 0f));
        public static Texture2D RingTex => ring != null ? ring : (ring = MakeCircle(128, 0.88f));
        public static Texture2D ScopeTex => scope != null ? scope : (scope = MakeScope(512));

        static Texture2D MakeCircle(int size, float inner)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * r);
                if (inner > 0f) a *= Mathf.Clamp01((d - inner) * r);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeScope(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01((d - 0.97f) * r); // black outside the lens
                bool line = (Mathf.Abs(dx) < 1.2f || Mathf.Abs(dy) < 1.2f) && d > 0.04f;
                if (line) a = 1f;
                t.SetPixel(x, y, new Color(0, 0, 0, a));
            }
            t.Apply();
            return t;
        }

        public static void Rect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, WhiteTex);
            GUI.color = old;
        }

        public static void Circle(Vector2 center, float radius, Color c, Texture2D tex = null)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2),
                tex != null ? tex : CircleTex);
            GUI.color = old;
        }

        /// <summary>Label style cache. Only call inside OnGUI.</summary>
        public static GUIStyle Style(int size, TextAnchor anchor, bool bold = false)
        {
            int key = size * 100 + (int)anchor * 2 + (bold ? 1 : 0);
            if (!styles.TryGetValue(key, out var s) || s == null)
            {
                s = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    alignment = anchor,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    wordWrap = false,
                    clipping = TextClipping.Overflow
                };
                styles[key] = s;
            }
            return s;
        }

        /// <summary>Text with a drop shadow for readability over the 3D scene.</summary>
        public static void Text(Rect r, string text, GUIStyle style, Color color)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }
    }
}
