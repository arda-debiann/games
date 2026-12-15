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
            bool high = PlayerPrefs.GetInt("oyun_quality_high", SystemInfo.graphicsMemorySize >= 2048 ? 1 : 0) == 1;
            qm.Apply(high);
            return qm;
        }

        public void Toggle() => Apply(!High);

        public void Apply(bool high)
        {
            High = high;
            PlayerPrefs.SetInt("oyun_quality_high", high ? 1 : 0);
            VfxFactory.Density = high ? 1f : 0.5f;
            GrassField.Density = high ? 1f : 0.4f;

            var camData = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
            if (camData != null)
            {
                camData.renderPostProcessing = high;
                camData.renderShadows = high;
                camData.antialiasing = high ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            }
            if (volume != null) volume.enabled = high;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = high ? 1f : 0.75f;
                urp.shadowDistance = high ? 70f : 35f;   // yakın gölgeler net olsun
            }
        }
    }
}
