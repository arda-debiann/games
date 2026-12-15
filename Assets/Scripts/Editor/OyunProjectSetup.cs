#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Oyun.EditorTools
{
    /// <summary>
    /// Proje ilk açıldığında otomatik kurulum:
    ///  1) URP ayar dosyası yoksa oluşturur ve etkinleştirir (mobil dostu ayarlarla).
    ///  2) Arena sahnesini oluşturur, açar ve Build listesine ekler.
    ///  3) Kodla kullanılan shader'ları "her zaman dahil et" listesine ekler (yoksa telefonda pembe görünür).
    /// Elle çalıştırmak için menü: OYUN > Projeyi Kur
    /// </summary>
    [InitializeOnLoad]
    public static class OyunProjectSetup
    {
        const string SettingsDir = "Assets/Settings";
        const string ScenePath = "Assets/Scenes/Arena.unity";
        const string DoneKey = "oyun_setup_done_v1";

        static OyunProjectSetup()
        {
            // Oyun kodla ürettiği malzeme/mesh'leri statik önbellekte tutuyor. "Domain reload" kapalıysa
            // ikinci Play'de önbellekte silinmiş malzemeler kalır ve kayalar PEMBE görünür. Bu yüzden her zaman açık tut.
            if (EditorSettings.enterPlayModeOptionsEnabled) EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorApplication.delayCall += UpgradeOldVfxMeshes;
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(DoneKey, false)) return;
                SessionState.SetBool(DoneKey, true);
                if (GraphicsSettings.defaultRenderPipeline == null || !System.IO.File.Exists(ScenePath))
                    Run();
            };
        }

        [MenuItem("OYUN/Projeyi Kur")]
        public static void Run()
        {
            EnsureUrp();
            EnsureScene();
            EnsureAlwaysIncludedShaders();
            EnsurePlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[OYUN] Kurulum tamam. Arena sahnesinde Play'e bas.");
        }

        static void EnsureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset) return;
            if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");

            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppd != null) rendererData.postProcessData = ppd;
            AssetDatabase.CreateAsset(rendererData, SettingsDir + "/OyunRenderer.asset");

            var asset = UniversalRenderPipelineAsset.Create(rendererData);
            // Mobil dostu ayarlar
            asset.supportsHDR = true;               // bloom için gerekli
            asset.msaaSampleCount = 1;              // MSAA yerine FXAA kullanıyoruz
            asset.renderScale = 1f;
            asset.shadowDistance = 35f;
            asset.shadowCascadeCount = 1;
            asset.maxAdditionalLightsCount = 4;
            AssetDatabase.CreateAsset(asset, SettingsDir + "/OyunURP.asset");

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            Debug.Log("[OYUN] URP etkinleştirildi: " + SettingsDir + "/OyunURP.asset");
        }

        static void EnsureScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                // Arena, kamera ışığı vb. oyun başlayınca GameBootstrap tarafından kodla kurulur.
                new GameObject("MatchManager").AddComponent<MatchManager>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (EditorSceneManager.GetActiveScene().path != ScenePath && !EditorSceneManager.GetActiveScene().isDirty)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        /// <summary>
        /// Windows sürümü DirectX 11 kullanır: editör de DX11 ile çalıştığı için oyun editördeki gibi görünür.
        /// (Radeon 610M gibi dahili kartlarda DX12 ile arazi/zemin çizilmeyebiliyor.)
        /// </summary>
        static void EnsurePlayerSettings()
        {
            var t = UnityEditor.BuildTarget.StandaloneWindows64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(t, false);
            PlayerSettings.SetGraphicsAPIs(t, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });

            // Arazi "instanced" çiziliyor: bu shader varyantları derlemeden atılırsa .exe'de ZEMİN GÖRÜNMEZ.
            // Instancing Variants = Keep All (2)
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs != null && gs.Length > 0)
            {
                var so = new SerializedObject(gs[0]);
                var prop = so.FindProperty("m_InstancingStripping");
                if (prop != null && prop.intValue != 2) { prop.intValue = 2; so.ApplyModifiedProperties(); }
            }
        }

        static void EnsureAlwaysIncludedShaders()
        {
            string[] names =
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
                "Universal Render Pipeline/Particles/Unlit",
                "Sprites/Default",
                "Skybox/Procedural",
                "Universal Render Pipeline/Terrain/Lit",
                "Skybox/Panoramic",
                "Skybox/Cubemap",
                // Arazinin uzak kısmı ve doku birleştirme için gizli shader'lar (derlemede atılırsa zemin koyu/düz görünür)
                "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)",
                "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)",
                "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Rendering)",
            };
            var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            if (gs == null) return;
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;

            var existing = new HashSet<Object>();
            for (int i = 0; i < arr.arraySize; i++) existing.Add(arr.GetArrayElementAtIndex(i).objectReferenceValue);
            foreach (var n in names)
            {
                var sh = Shader.Find(n);
                if (sh == null || existing.Contains(sh)) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedProperties();
        }

        /// <summary>
        /// Cartoon FX paketindeki bazı mesh dosyaları eski biçimde (sürüm 9) kaydedilmiş; Unity 6 bunları çizmeyebilir.
        /// Bir kereliğine yeniden kaydederek yeni biçime çevir.
        /// </summary>
        public static void UpgradeOldVfxMeshes()
        {
            // Play modunda yeniden kaydetme yapılamaz; bir sonraki editör açılışında denenir
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // İşaret dosyası projeye özel (Library içinde), makineye değil
            const string marker = "Library/oyun_vfx_mesh_upgrade_v1";
            if (System.IO.File.Exists(marker)) return;
            if (!AssetDatabase.IsValidFolder("Assets/JMO Assets")) { System.IO.File.WriteAllText(marker, "no-pack"); return; }
            var paths = new System.Collections.Generic.List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/JMO Assets" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(".asset")) paths.Add(p);
            }
            try
            {
                if (paths.Count > 0) AssetDatabase.ForceReserializeAssets(paths);
            }
            catch (System.Exception e) { Debug.LogWarning("[OYUN] Efekt mesh'leri çevrilemedi: " + e.Message); return; }
            System.IO.File.WriteAllText(marker, paths.Count.ToString());
            Debug.Log($"[OYUN] {paths.Count} efekt mesh'i yeni biçime çevrildi.");
        }
    }
}
#endif
