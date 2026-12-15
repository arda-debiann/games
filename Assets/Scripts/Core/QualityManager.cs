using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Oyun
{
    /// <summary>
    /// Yüksek / Düşük kalite. Düşükte: bloom kapalı, gölge kapalı, parçacık yarıya, çözünürlük %75.
    /// Zayıf ekran kartlı bilgisayarlar (ör. Radeon 610M) ve eski telefonlar için.
    /// </summary>
    public class QualityManager : MonoBehaviour
    {
        public bool High { get; private set; } = true;
        Volume volume;
        Camera cam;

        public static QualityManager Create(Camera cam)
        {
            var qm = new GameObject("Quality").AddComponent<QualityManager>();
            qm.cam = cam;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            // Bloom: parlak efektlerin etrafına ışık yayılması
            qm.volume = qm.gameObject.AddComponent<Volume>();
            qm.volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.contrast.Override(8f);
            color.postExposure.Override(0.15f);
            // Sıcak güneş, serin gölgeler (sinematik renk)
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.97f, 1.08f, 0f));
            smh.highlights.Override(new Vector4(1.06f, 1.02f, 0.94f, 0f));
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(6f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.25f);
            qm.volume.profile = profile;

            // Ayarı hatırla
            qm.Apply(SavedHigh);
            return qm;
        }

        /// <summary>Kayıtlı kalite; kayıt yoksa ekran kartına göre tahmin (paylaşımlı belleği olan dahili kartlar düşük başlar).</summary>
        public static bool SavedHigh =>
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oyunHigh") >= 0 ? true :
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oyunLow") >= 0 ? false :
            PlayerPrefs.HasKey("oyun_quality_user")
            ? PlayerPrefs.GetInt("oyun_quality_high", 1) == 1
            : GuessHigh();

        static bool GuessHigh()
        {
            if (Application.isMobilePlatform) return SystemInfo.graphicsMemorySize >= 4096;
            string n = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            bool integrated = n.Contains("intel") || n.Contains("610m") || n.Contains("vega") || n.Contains("radeon(tm) graphics") || n.Contains("radeon graphics");
            return !integrated && SystemInfo.graphicsMemorySize >= 3072;
        }

        // Kullanıcı kaliteyi kendisi seçmediyse: ilk savaşta FPS düşükse otomatik düşük kaliteye geç
        float sampleTime, sampleSum; int sampleCount; bool autoChecked;

        void Update()
        {
            if (autoChecked || !High || PlayerPrefs.HasKey("oyun_quality_user") || Time.timeScale < 0.5f) return;
            if (Time.realtimeSinceStartup < 8f) return; // açılış yükü geçsin
            sampleTime += Time.unscaledDeltaTime;
            sampleSum += Time.unscaledDeltaTime; sampleCount++;
            if (sampleTime < 4f) return;
            autoChecked = true;
            float avg = sampleSum / Mathf.Max(1, sampleCount);
            if (avg > 1f / 28f)
            {
                Debug.Log($"[OYUN] Ortalama {1f / avg:0} FPS: otomatik olarak düşük kaliteye geçildi.");
                Apply(false);
            }
        }

        public void Toggle()
        {
            PlayerPrefs.SetInt("oyun_quality_user", 1); // kullanıcı seçti, otomatik değiştirme
            PlayerPrefs.SetInt("oyun_quality_high", High ? 0 : 1);
            Apply(!High);
        }

        public void Apply(bool high)
        {
            High = high; // kaydetme sadece kullanıcı seçince (Toggle)
            VfxFactory.Density = high ? 1f : 0.35f;
            GrassField.Density = high ? 1f : 0.4f;

            var camData = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
            if (camData != null)
            {
                camData.renderPostProcessing = high;
                camData.renderShadows = high;
                camData.antialiasing = high ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            }
            if (volume != null) volume.enabled = high;
            Debug.Log($"[OYUN] Kalite: {(high ? "Yüksek" : "Düşük")} ({SystemInfo.graphicsDeviceName})");

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = high ? 1f : 0.75f;
                urp.supportsHDR = high; // düşükte HDR kapalı (bloom zaten kapalı)
                urp.shadowDistance = high ? 50f : 30f;   // yakın gölgeler net olsun
            }
        }
    }
}
