#if UNITY_EDITOR
using UnityEditor;

namespace Oyun.EditorTools
{
    /// <summary>Assets/Resources/Oyun/Textures içine konan dokuları doğru ayarlar (_nor = normal map, mobil için en fazla 1024).</summary>
    class OyunTexturePostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("Resources/Oyun/")) return;
            var ti = (TextureImporter)assetImporter;
            string lower = assetPath.ToLowerInvariant();
            if (lower.Contains("_nor")) ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
        }
    }
}
#endif
