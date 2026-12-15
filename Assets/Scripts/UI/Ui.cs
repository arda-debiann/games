using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Oyun
{
    /// <summary>Arayüz öğelerini kodla oluşturmak için küçük yardımcılar (sahne/prefab gerektirmez).</summary>
    public static class Ui
    {
        static Font font;
        static Sprite circle;

        public static Font DefaultFont
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        static Sprite white;
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tex.SetPixels(px); tex.Apply();
                white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
                return white;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = x - s / 2f + 0.5f, dy = y - s / 2f + 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        px[y * s + x] = new Color(1, 1, 1, Mathf.Clamp01(s / 2f - d));
                    }
                tex.SetPixels(px); tex.Apply();
                circle = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return circle;
            }
        }

        static Sprite vignette;
        /// <summary>Ortası saydam, kenarları dolu yumuşak çerçeve (hasar alınca kırmızı kenar için).</summary>
        public static Sprite Vignette
        {
            get
            {
                if (vignette != null) return vignette;
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41f;
                        px[y * s + x] = new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d)));
                    }
                tex.SetPixels(px); tex.Apply();
                vignette = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return vignette;
            }
        }

        public static Canvas CreateCanvas()
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            return img;
        }

        public static Text Text(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string value, int fontSize, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Rect(name, parent, anchor, pos, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = Color.white;
            t.text = value;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectDistance = new Vector2(2, -2);
            sh.effectColor = new Color(0, 0, 0, 0.7f);
            return t;
        }

        public static Button Button(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color color, System.Action onClick, int fontSize = 40)
        {
            var img = Image(name, parent, anchor, pos, size, color);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { Sfx.Play2D("ui_click", 0.6f); onClick(); });
            Text("Label", img.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, label, fontSize);
            return b;
        }
    }
}
