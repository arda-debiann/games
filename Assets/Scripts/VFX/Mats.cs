using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>URP malzemelerini kodla üretir (URP yoksa Standard shader'a düşer). Aynı renk tekrar istenirse önbellekten verir.</summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        public static Material Lit(Color color, float smoothness = 0.3f, Color? emission = null, float metallic = 0f)
        {
            string key = $"L{color}{smoothness}{emission}{metallic}";
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(LitShader) { name = "Lit_" + cache.Count };
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            cache[key] = m;
            return m;
        }

        public static Material Transparent(Color color)
        {
            string key = $"T{color}";
            if (cache.TryGetValue(key, out var m)) return m;
            var urp = Shader.Find("Universal Render Pipeline/Unlit");
            if (urp != null)
            {
                m = new Material(urp);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetColor("_BaseColor", color);
            }
            else
            {
                m = new Material(Shader.Find("Sprites/Default")) { color = color };
            }
            cache[key] = m;
            return m;
        }
    }
}
