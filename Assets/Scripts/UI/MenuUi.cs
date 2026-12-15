using System;
using UnityEngine;
using UnityEngine.UI;

namespace Oyun
{
    /// <summary>Oyuncu ayarları (cihazda saklanır).</summary>
    public static class GameSettings
    {
        /// <summary>Bakış hassasiyeti çarpanı (0.3 .. 2.5).</summary>
        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("oyun_sens", 1f);
            set => PlayerPrefs.SetFloat("oyun_sens", Mathf.Clamp(value, 0.3f, 2.5f));
        }

        /// <summary>Bot zorluğu: 0 kolay, 1 orta, 2 zor.</summary>
        public static int Difficulty
        {
            get => PlayerPrefs.GetInt("oyun_diff", 1);
            set => PlayerPrefs.SetInt("oyun_diff", Mathf.Clamp(value, 0, 2));
        }

        public static float BotSkill => Difficulty switch { 0 => 0.25f, 2 => 0.85f, _ => 0.55f };
        public static string DifficultyName => Difficulty switch { 0 => "Kolay", 2 => "Zor", _ => "Orta" };

        /// <summary>Oyuncu adı (kafanın üstünde ve sonuç ekranında).</summary>
        public static string PlayerName
        {
            get => PlayerPrefs.GetString("oyun_name", "SEN");
            set => PlayerPrefs.SetString("oyun_name", string.IsNullOrWhiteSpace(value) ? "SEN" : value.Trim());
        }
    }

    /// <summary>
    /// Ana menü, ayarlar, nasıl oynanır ve duraklatma ekranları. Hepsi kodla kurulur.
    /// Ana menüde arkada kamera arenanın etrafında yavaşça döner (MatchManager yönetir).
    /// </summary>
    public class MenuUi : MonoBehaviour
    {
        public Action PlayPressed, ResumePressed, QuitToMenuPressed, QualityToggled;
        public Func<bool> QualityIsHigh;

        RectTransform mainRoot, settingsRoot, howRoot, pauseRoot;
        Text volText, sensText, diffText, qualText, titleGlow;
        Action settingsBack;
        float t;

        public bool IsPaused => pauseRoot != null && pauseRoot.gameObject.activeSelf;
        public bool IsOpen => mainRoot.gameObject.activeSelf || settingsRoot.gameObject.activeSelf || howRoot.gameObject.activeSelf || IsPaused;

        public static MenuUi Create(Canvas canvas)
        {
            var m = canvas.gameObject.AddComponent<MenuUi>();
            m.Build(canvas.transform);
            return m;
        }

        static Color Panel => new Color(0.02f, 0.03f, 0.06f, 0.78f);
        static Color Btn => new Color(0.12f, 0.14f, 0.22f, 0.92f);
        static Color Accent => new Color(0.95f, 0.55f, 0.12f, 0.95f);

        void Build(Transform root)
        {
            // ---------- Ana menü ----------
            mainRoot = Ui.Stretch("MainMenu", root);
            // Alt kısım koyu geçiş (yazılar okunur olsun, arkada arena görünsün)
            var shade = Ui.Image("Shade", mainRoot, new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(4000, 800), new Color(0, 0, 0, 0.45f));
            shade.raycastTarget = false;
            titleGlow = Ui.Text("TitleGlow", mainRoot, new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(1800, 220), "ELEMENT ARENASI", 150);
            titleGlow.color = new Color(1f, 0.55f, 0.15f, 0.35f);
            var title = Ui.Text("Title", mainRoot, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1800, 220), "ELEMENT ARENASI", 140);
            title.fontStyle = FontStyle.Bold;
            Ui.Text("Sub", mainRoot, new Vector2(0.5f, 1f), new Vector2(0, -320), new Vector2(1600, 60), "Ateş  •  Su  •  Toprak  •  Hava", 44).color = new Color(1, 1, 1, 0.8f);

            BigButton(mainRoot, new Vector2(0, -40), "OYNA", Accent, () => PlayPressed?.Invoke());
            BigButton(mainRoot, new Vector2(0, -170), "AYARLAR", Btn, () => ShowSettings(ShowMain));
            BigButton(mainRoot, new Vector2(0, -300), "NASIL OYNANIR", Btn, ShowHow);
            Ui.Text("Ver", mainRoot, new Vector2(1f, 0f), new Vector2(-170, 40), new Vector2(320, 40), "Çevrimdışı • botlara karşı", 26).color = new Color(1, 1, 1, 0.55f);

            // ---------- Ayarlar ----------
            settingsRoot = FullPanel("Settings", root, "AYARLAR");
            volText = Row(settingsRoot, 170, "Ses", () => { Sfx.Volume -= 0.1f; Refresh(); }, () => { Sfx.Volume += 0.1f; Refresh(); });
            sensText = Row(settingsRoot, 50, "Bakış hassasiyeti", () => { GameSettings.Sensitivity -= 0.1f; Refresh(); }, () => { GameSettings.Sensitivity += 0.1f; Refresh(); });
            diffText = Row(settingsRoot, -70, "Bot zorluğu", () => { GameSettings.Difficulty -= 1; Refresh(); }, () => { GameSettings.Difficulty += 1; Refresh(); });
            qualText = Row(settingsRoot, -190, "Grafik kalitesi", () => { QualityToggled?.Invoke(); Refresh(); }, () => { QualityToggled?.Invoke(); Refresh(); });
            Ui.Button("Back", settingsRoot, new Vector2(0.5f, 0.5f), new Vector2(0, -350), new Vector2(420, 110), "GERİ", Btn, () => settingsBack?.Invoke(), 46);

            // ---------- Nasıl oynanır ----------
            howRoot = FullPanel("How", root, "NASIL OYNANIR");
            string how =
                "Amaç: rakip takımın hepsini yen. 3 rauntun 2'sini alan kazanır.\n\n" +
                "BİLGİSAYAR\n" +
                "WASD yürü  •  Fare nişan  •  Sol tık temel saldırı (basılı tut)\n" +
                "E ve R özel yetenekler  •  Shift kaçış  •  Q ulti  •  Space zıpla  •  P duraklat\n\n" +
                "TELEFON\n" +
                "Sol taraf joystick  •  Sağ tarafı kaydırarak nişan al  •  Sağdaki düğmeler yetenekler\n\n" +
                "ELEMENTLER\n" +
                "Su > Ateş > Hava > Toprak > Su   (güçlü olduğun elemente %25 fazla hasar)\n\n" +
                "GÜÇ KÜRELERİ: yeşil can verir, kırmızı 8 sn fazla hasar, mavi 8 sn hız. Üstünden geç, al!\n\n" +
                "ARENALAR\n" +
                "Karakter seçim ekranında sağ üstten arena değiştir: Rüzgarlı Vadi veya Volkan Kalderası (lav göllerine girme, yakar!)";
            var ht = Ui.Text("Body", howRoot, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1500, 640), how, 31);
            ht.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Button("Back", howRoot, new Vector2(0.5f, 0.5f), new Vector2(0, -350), new Vector2(420, 110), "GERİ", Btn, ShowMain, 46);

            // ---------- Duraklatma ----------
            pauseRoot = FullPanel("Pause", root, "DURAKLATILDI");
            BigButton(pauseRoot, new Vector2(0, 90), "DEVAM ET", Accent, () => ResumePressed?.Invoke());
            BigButton(pauseRoot, new Vector2(0, -40), "AYARLAR", Btn, () => ShowSettings(ShowPause));
            BigButton(pauseRoot, new Vector2(0, -170), "ANA MENÜ", Btn, () => QuitToMenuPressed?.Invoke());

            HideAll();
        }

        void BigButton(Transform parent, Vector2 pos, string label, Color color, Action onClick)
        {
            var b = Ui.Button("Btn_" + label, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(560, 110), label, color, onClick, 50);
            b.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
            b.gameObject.AddComponent<Outline>().effectColor = new Color(1, 1, 1, 0.18f);
        }

        static RectTransform FullPanel(string name, Transform root, string title)
        {
            var bg = Ui.Image(name, root, Vector2.zero, Vector2.zero, Vector2.zero, Panel);
            var rt = bg.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            Ui.Text("Title", rt, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1600, 120), title, 90).fontStyle = FontStyle.Bold;
            return rt;
        }

        Text Row(Transform parent, float y, string label, Action minus, Action plus)
        {
            Ui.Text("L_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(-330, y), new Vector2(600, 80), label, 44, TextAnchor.MiddleLeft);
            Ui.Button("M_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(170, y), new Vector2(100, 90), "−", Btn, minus, 56);
            var v = Ui.Text("V_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(350, y), new Vector2(240, 80), "", 44);
            Ui.Button("P_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(530, y), new Vector2(100, 90), "+", Btn, plus, 56);
            return v;
        }

        void Refresh()
        {
            volText.text = Mathf.RoundToInt(Sfx.Volume * 100f) + "%";
            sensText.text = GameSettings.Sensitivity.ToString("0.0") + "x";
            diffText.text = GameSettings.DifficultyName;
            qualText.text = QualityIsHigh != null && QualityIsHigh() ? "Yüksek" : "Düşük";
        }

        void HideAll()
        {
            mainRoot.gameObject.SetActive(false);
            settingsRoot.gameObject.SetActive(false);
            howRoot.gameObject.SetActive(false);
            pauseRoot.gameObject.SetActive(false);
        }

        public void ShowMain() { HideAll(); mainRoot.gameObject.SetActive(true); }
        public void ShowHow() { HideAll(); howRoot.gameObject.SetActive(true); }
        public void ShowPause() { HideAll(); pauseRoot.gameObject.SetActive(true); }
        public void Hide() => HideAll();

        void ShowSettings(Action back)
        {
            HideAll();
            settingsBack = back;
            Refresh();
            settingsRoot.gameObject.SetActive(true);
        }

        void Update()
        {
            // Başlık hafifçe nabız gibi parlar
            t += Time.unscaledDeltaTime;
            if (titleGlow != null && mainRoot.gameObject.activeSelf)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(t * 2f);
                titleGlow.transform.localScale = Vector3.one * (1.02f + k * 0.03f);
                titleGlow.color = new Color(1f, 0.5f + k * 0.2f, 0.15f, 0.25f + k * 0.2f);
            }
        }
    }
}
