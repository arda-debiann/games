using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Yetenek düğmeleri için kodla çizilen beyaz ikonlar (yetenek türüne göre şekil).
    /// Resources/Oyun/Icons/{YetenekAdı} varsa (ör. "Meteor") o resim kullanılır.
    /// </summary>
    public static class SkillIcons
    {
        const int S = 128;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite For(SkillDef s)
        {
            string key = s.Kind + (s.IsUltimate ? "_U" : "") + s.Status;
            var custom = Resources.Load<Sprite>("Oyun/Icons/" + s.Name);
            if (custom != null) return custom;
            if (cache.TryGetValue(key, out var sp) && sp != null) return sp;
            var px = new float[S * S];
            Draw(s, px);
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Icon_" + key };
            var cols = new Color[S * S];
            for (int i = 0; i < px.Length; i++) cols[i] = new Color(1, 1, 1, Mathf.Clamp01(px[i]));
            tex.SetPixels(cols); tex.Apply(true);
            sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            cache[key] = sp;
            return sp;
        }

        // ---- Çizim yardımcıları (koordinatlar -1..1, y yukarı) ----

        delegate float Shape(float x, float y); // işaretli uzaklık: <0 içeride

        static void Fill(float[] px, Shape f, float strength = 1f)
        {
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float d = f(x, y);
                    float a = Mathf.Clamp01(0.5f - d * S * 0.5f) * strength; // ~1 piksel yumuşak kenar
                    int k = j * S + i;
                    px[k] = Mathf.Max(px[k], a);
                }
        }

        static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        static float Ring(float x, float y, float cx, float cy, float r, float w) => Mathf.Abs(Circle(x, y, cx, cy, r)) - w;

        static float Segment(float x, float y, float ax, float ay, float bx, float by, float w)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            float h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            float ex = px - dx * h, ey = py - dy * h;
            return Mathf.Sqrt(ex * ex + ey * ey) - w;
        }

        static float Box(float x, float y, float cx, float cy, float hw, float hh)
        {
            float dx = Mathf.Abs(x - cx) - hw, dy = Mathf.Abs(y - cy) - hh;
            return Mathf.Max(dx, dy);
        }

        static void Arrow(float[] px, float ax, float ay, float bx, float by, float w)
        {
            Fill(px, (x, y) => Segment(x, y, ax, ay, bx, by, w));
            float dx = bx - ax, dy = by - ay, l = Mathf.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l;
            float hx = -dy, hy = dx, s = w * 3.2f;
            Fill(px, (x, y) => Segment(x, y, bx, by, bx - dx * s + hx * s, by - dy * s + hy * s, w));
            Fill(px, (x, y) => Segment(x, y, bx, by, bx - dx * s - hx * s, by - dy * s - hy * s, w));
        }

        static void Draw(SkillDef s, float[] px)
        {
            switch (s.Kind)
            {
                case SkillKind.Projectile:
                    // Mermi + arkasında iz
                    Fill(px, (x, y) => Circle(x, y, 0.3f, 0.3f, 0.26f));
                    Fill(px, (x, y) => Segment(x, y, -0.6f, -0.6f, 0.15f, 0.15f, 0.07f), 0.8f);
                    Fill(px, (x, y) => Segment(x, y, -0.6f, -0.25f, 0.0f, 0.3f, 0.04f), 0.6f);
                    Fill(px, (x, y) => Segment(x, y, -0.25f, -0.6f, 0.3f, 0.0f, 0.04f), 0.6f);
                    break;
                case SkillKind.MultiShot:
                    // Yelpaze şeklinde hançerler
                    for (int i = -2; i <= 2; i++)
                    {
                        float a = Mathf.PI / 2f + i * 0.32f;
                        float ex = Mathf.Cos(a) * 0.8f, ey = Mathf.Sin(a) * 0.8f - 0.55f;
                        Arrow(px, 0f, -0.6f, ex, ey, 0.05f);
                    }
                    break;
                case SkillKind.SelfBurst:
                    Fill(px, (x, y) => Circle(x, y, 0, 0, 0.18f));
                    Fill(px, (x, y) => Ring(x, y, 0, 0, 0.5f, 0.06f));
                    Fill(px, (x, y) => Ring(x, y, 0, 0, 0.78f, 0.04f), 0.6f);
                    break;
                case SkillKind.TargetArea:
                    if (s.Status == StatusKind.Pull)
                    {
                        // Kasırga: spiral
                        for (float t = 0; t < 1f; t += 0.01f)
                        {
                            float a = t * 12f, r = 0.1f + t * 0.7f;
                            float cx = Mathf.Cos(a) * r, cy = Mathf.Sin(a) * r * 0.8f;
                            Fill(px, (x, y) => Circle(x, y, cx, cy, 0.045f));
                        }
                    }
                    else if (s.Status == StatusKind.Knockup)
                    {
                        // Yerden fışkıran sütun
                        Fill(px, (x, y) => Box(x, y, 0, 0.0f, 0.2f, 0.6f));
                        Fill(px, (x, y) => Circle(x, y, 0, 0.62f, 0.32f));
                        Fill(px, (x, y) => Box(x, y, 0, -0.7f, 0.75f, 0.06f), 0.7f);
                    }
                    else
                    {
                        // Gökten düşen + hedef halkası
                        Fill(px, (x, y) => Ring(x, y, 0, -0.45f, 0.42f, 0.05f));
                        Fill(px, (x, y) => Circle(x, y, 0.35f, 0.45f, 0.24f));
                        Fill(px, (x, y) => Segment(x, y, 0.35f, 0.45f, 0.9f, 1.0f, 0.08f), 0.7f);
                        Fill(px, (x, y) => Segment(x, y, 0.1f, 0.55f, 0.6f, 1.05f, 0.04f), 0.5f);
                    }
                    break;
                case SkillKind.Cone:
                    for (int i = 0; i < 3; i++)
                    {
                        float r = 0.35f + i * 0.25f;
                        Fill(px, (x, y) =>
                        {
                            float a = Mathf.Atan2(y + 0.6f, x);
                            float d = Ring(x, y, 0, -0.6f, r, 0.05f);
                            return Mathf.Abs(a - Mathf.PI / 2f) < 0.7f ? d : 1f;
                        }, 1f - i * 0.2f);
                    }
                    break;
                case SkillKind.Heal:
                    Fill(px, (x, y) => Box(x, y, 0, 0, 0.18f, 0.6f));
                    Fill(px, (x, y) => Box(x, y, 0, 0, 0.6f, 0.18f));
                    Fill(px, (x, y) => Ring(x, y, 0, 0, 0.85f, 0.04f), 0.5f);
                    break;
                case SkillKind.Shield:
                    Fill(px, (x, y) => Mathf.Max(Circle(x, y * 0.8f + 0.1f, 0, 0.1f, 0.7f), -(y + 0.75f) + Mathf.Abs(x) * 0.0f) );
                    break;
                case SkillKind.Dash:
                    Arrow(px, -0.7f, 0.25f, 0.7f, 0.25f, 0.07f);
                    Arrow(px, -0.4f, -0.3f, 0.5f, -0.3f, 0.05f);
                    Fill(px, (x, y) => Segment(x, y, -0.8f, -0.05f, -0.2f, -0.05f, 0.03f), 0.6f);
                    break;
                case SkillKind.Wall:
                    for (int row = 0; row < 3; row++)
                        for (int col = -1; col <= 1; col++)
                        {
                            float off = row % 2 == 0 ? 0f : 0.25f;
                            float cx = col * 0.5f + off, cy = -0.45f + row * 0.42f;
                            if (Mathf.Abs(cx) > 0.8f) continue;
                            Fill(px, (x, y) => Box(x, y, cx, cy, 0.21f, 0.17f));
                        }
                    break;
                case SkillKind.Leap:
                    for (float t = 0; t <= 1f; t += 0.02f)
                    {
                        float cx = Mathf.Lerp(-0.7f, 0.55f, t), cy = -0.45f + Mathf.Sin(t * Mathf.PI) * 0.9f;
                        Fill(px, (x, y) => Circle(x, y, cx, cy, 0.06f));
                    }
                    Arrow(px, 0.45f, -0.1f, 0.6f, -0.5f, 0.06f);
                    Fill(px, (x, y) => Box(x, y, 0.55f, -0.72f, 0.35f, 0.05f), 0.8f);
                    break;
                case SkillKind.Hover:
                    Arrow(px, 0f, -0.7f, 0f, 0.7f, 0.08f);
                    Arrow(px, -0.45f, -0.5f, -0.45f, 0.35f, 0.05f);
                    Arrow(px, 0.45f, -0.5f, 0.45f, 0.35f, 0.05f);
                    break;
            }
            if (s.IsUltimate) Fill(px, (x, y) => Ring(x, y, 0, 0, 0.94f, 0.035f), 0.9f); // ulti: dış halka
        }
    }
}
