#if UNITY_EDITOR
using UnityEditor;

namespace Oyun.EditorTools
{
    /// <summary>Assets/Resources/Oyun/Textures içine konan dokuları doğru ayarlar (_nor = normal map, mobil için en fazla 1024).</summary>
    class OyunTexturePostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            var ti = (TextureImporter)assetImporter;
            string lower = assetPath.ToLowerInvariant();
            // Karakter dokuları (Tripo vb.): en fazla 1024, normal haritayı adından tanı, kenarlar tekrarlanmasın
            if (path.Contains("ThirdParty/Characters/"))
            {
                if (lower.Contains("normal") || lower.Contains("_nor") || lower.Contains("_n.")) ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            if (!path.Contains("Resources/Oyun/")) return;
            if (lower.Contains("_nor")) ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
        }
    }
}
#endif
