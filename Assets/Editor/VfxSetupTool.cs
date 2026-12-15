#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Asset Store VFX paketlerinden oyunun beklediği isimlerde prefab kopyaları üretir.
// Batchmode: Unity.exe -batchmode -quit -projectPath ... -executeMethod VfxSetupTool.Build
// Menü: Tools > Oyun > VFX Kur
public static class VfxSetupTool
{
    const string H = "Assets/Hovl Studio/Magic effects pack/Prefabs/";
    const string C = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    const string U = "Assets/UnityTechnologies/ParticlePack/EffectExamples/";
    const string Out = "Assets/Resources/Oyun/VFX";
    static readonly string[] PackFolders = { "Assets/Hovl Studio", "Assets/JMO Assets", "Assets/UnityTechnologies" };

    // isim -> kaynak prefab
    public static readonly Dictionary<string, string> Map = new Dictionary<string, string>
    {
        { "Fire_Projectile",  U + "Fire & Explosion Effects/Prefabs/FireBall.prefab" },
        { "Fire_Impact",      C + "Fire/CFXR3 Hit Fire B (Air).prefab" },
        { "Fire_Explosion",   C + "Explosions/CFXR3 Fire Explosion B.prefab" },
        { "Fire_Aura",        C + "Fire/CFXR Fire.prefab" },
        { "Fire_Shield",      H + "Magic shields/Magic shield yellow.prefab" }, // turuncuya boyanır
        { "Water_Projectile", C + "Magic Misc/CFXR4 Bouncing Glows Bubble (Blue Purple).prefab" },
        { "Water_Impact",     C + "Liquids/CFXR Water Splash (Smaller).prefab" },
        { "Water_Explosion",  U + "Water Effects/Prefabs/BigSplash.prefab" },
        { "Water_Aura",       C + "Liquids/CFXR Water Ripples.prefab" },
        { "Water_Shield",     H + "Magic shields/Magic shield blue.prefab" },
        { "Earth_Impact",     H + "Hits and explosions/Stones hit.prefab" },
        { "Earth_Explosion",  U + "Magic Effects/Prefabs/EarthShatter.prefab" },
        { "Earth_Aura",       H + "Smoke effects/Dust hemisphere loop.prefab" },
        { "Earth_Shield",     C + "Nature/CFXR3 Shield Leaves A (Lit).prefab" },
        { "Air_Impact",       C + "Light/CFXR3 Hit Light B (Air).prefab" },
        { "Air_Explosion",    C + "Explosions/CFXR2 WW Explosion.prefab" },
        { "Air_Aura",         C + "Nature/CFXR4 Wind Trails.prefab" },
        { "Air_Tornado",      H + "Smoke effects/Smoke vortex.prefab" },
        { "MagicCircle",      H + "Magic circles/Magic circle.prefab" },
        { "Heal",             H + "Character auras/Healing.prefab" },
    };

    static readonly Dictionary<string, Color> Tint = new Dictionary<string, Color>
    {
        { "Fire_Shield", new Color(1f, 0.5f, 0.2f, 1f) },
    };

    static bool OneShot(string name) => name.EndsWith("_Impact") || name.EndsWith("_Explosion");

    static string LogPath => Path.Combine(Directory.GetCurrentDirectory(), "Logs/VfxSetup_build.txt");

    static bool PinkRisk(Shader s)
    {
        if (s == null) return true;
        if (!s.isSupported || s.name == "Hidden/InternalErrorShader") return true;
        string n = s.name;
        return n == "Standard" || n.StartsWith("Legacy Shaders/Particles") || n.StartsWith("Particles/Standard") || n.StartsWith("Mobile/Particles");
    }

    [MenuItem("Tools/Oyun/VFX Kur")]
    public static void Build()
    {
        var sb = new StringBuilder();
        try
        {
            ConvertPackMaterials(sb);
            BuildPrefabs(sb);
        }
        catch (Exception e) { sb.AppendLine("EXCEPTION " + e); Debug.LogException(e); }
        File.WriteAllText(LogPath, sb.ToString());
        Debug.Log("[VfxSetupTool]\n" + sb);
    }

    // ---------- URP dönüşümü ----------

    static void ConvertPackMaterials(StringBuilder sb)
    {
        var pUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var pLit = Shader.Find("Universal Render Pipeline/Particles/Lit");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", PackFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || !PinkRisk(m.shader)) continue;
            string old = m.shader != null ? m.shader.name : "null";

            Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Vector2 st = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 off = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
            Color col = Color.white;
            if (m.HasProperty("_TintColor")) col = m.GetColor("_TintColor") * 2f;
            else if (m.HasProperty("_Color")) col = m.GetColor("_Color");
            float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : -1f;
            float colorMode = m.HasProperty("_ColorMode") ? m.GetFloat("_ColorMode") : 0f;
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            float flip = m.HasProperty("_FlipbookMode") ? m.GetFloat("_FlipbookMode") : 0f;
            float soft = m.HasProperty("_SoftParticlesEnabled") ? m.GetFloat("_SoftParticlesEnabled") : 0f;
            float softNear = m.HasProperty("_SoftParticlesNearFadeDistance") ? m.GetFloat("_SoftParticlesNearFadeDistance") : 0f;
            float softFar = m.HasProperty("_SoftParticlesFarFadeDistance") ? m.GetFloat("_SoftParticlesFarFadeDistance") : 1f;
            int queue = m.renderQueue;

            // Hedef yüzey/karışım (URP: _Surface 0=Opak 1=Saydam, _Blend 0=Alpha 1=Premultiply 2=Additive 3=Multiply)
            float surface = 1f, blend = 0f, clip = 0f;
            if (old.StartsWith("Legacy Shaders/Particles"))
                blend = old.Contains("Additive") ? 2f : old.Contains("Multiply") ? 3f : 0f;
            else if (mode >= 0f)
            {
                switch ((int)mode)
                {
                    case 0: surface = 0f; break;
                    case 1: surface = 0f; clip = 1f; break;
                    case 2: blend = 0f; break;
                    case 3: blend = 1f; break;
                    case 4: blend = 2f; break;
                    case 6: blend = 3f; break;
                    default: blend = 0f; break;
                }
            }

            Shader target = old == "Standard" ? lit : old == "Particles/Standard Surface" ? pLit : pUnlit;
            if (old == "Standard") { surface = mode >= 2f ? 1f : 0f; clip = mode == 1f ? 1f : 0f; }

            m.shader = target;
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", st); m.SetTextureOffset("_BaseMap", off); }
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", surface);
            m.SetFloat("_Blend", blend);
            m.SetFloat("_AlphaClip", clip);
            m.SetFloat("_Cutoff", cutoff);
            if (m.HasProperty("_ColorMode")) m.SetFloat("_ColorMode", colorMode);
            if (m.HasProperty("_FlipbookBlending")) m.SetFloat("_FlipbookBlending", flip);
            if (m.HasProperty("_SoftParticlesEnabled"))
            {
                m.SetFloat("_SoftParticlesEnabled", soft);
                m.SetFloat("_SoftParticlesNearFadeDistance", softNear);
                m.SetFloat("_SoftParticlesFarFadeDistance", softFar);
            }
            ValidateWithShaderGui(m);
            if (surface > 0f && queue >= 2501) m.renderQueue = queue; // orijinal sıralama korunur
            EditorUtility.SetDirty(m);
            n++;
            sb.AppendLine($"CONVERT {path}: {old} -> {target?.name} (mode {mode}, blend {blend})");
        }
        AssetDatabase.SaveAssets();
        sb.AppendLine($"converted {n} materials");
    }

    // URP'nin kendi ShaderGUI'si ile anahtar kelimeleri ve blend durumlarını ayarla
    static void ValidateWithShaderGui(Material m)
    {
        string guiName = m.shader.name switch
        {
            "Universal Render Pipeline/Particles/Unlit" => "ParticlesUnlitShader",
            "Universal Render Pipeline/Particles/Lit" => "ParticlesLitShader",
            "Universal Render Pipeline/Lit" => "LitShader",
            _ => null
        };
        if (guiName == null) return;
        var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>().FirstOrDefault(t => t.Name == guiName);
        if (type == null) { Debug.LogWarning("ShaderGUI bulunamadı: " + guiName); return; }
        var gui = (ShaderGUI)Activator.CreateInstance(type, true);
        gui.ValidateMaterial(m);
    }

    // ---------- Prefab kopyaları ----------

    static void BuildPrefabs(StringBuilder sb)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Oyun")) AssetDatabase.CreateFolder("Assets/Resources", "Oyun");
        if (!AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder("Assets/Resources/Oyun", "VFX");

        foreach (var kv in Map)
        {
            string dst = $"{Out}/{kv.Key}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(kv.Value) == null) { sb.AppendLine($"SKIP {kv.Key}: kaynak yok {kv.Value}"); continue; }
            AssetDatabase.DeleteAsset(dst);
            if (!AssetDatabase.CopyAsset(kv.Value, dst)) { sb.AppendLine($"FAIL kopya {kv.Key}"); continue; }

            var root = PrefabUtility.LoadPrefabContents(dst);
            int removed = 0;
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true)) { Object.DestroyImmediate(rb, true); removed++; }
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) { Object.DestroyImmediate(c, true); removed++; }

            bool oneShot = OneShot(kv.Key);
            Tint.TryGetValue(kv.Key, out var tint);
            bool hasTint = Tint.ContainsKey(kv.Key);
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.loop = !oneShot;
                main.playOnAwake = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                if (oneShot) main.stopAction = ParticleSystemStopAction.None;
                if (hasTint)
                {
                    var sc = main.startColor;
                    if (sc.mode == ParticleSystemGradientMode.Color) { sc.color = sc.color * tint; main.startColor = sc; }
                    else if (sc.mode == ParticleSystemGradientMode.TwoColors) { sc.colorMin *= tint; sc.colorMax *= tint; main.startColor = sc; }
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
            PrefabUtility.UnloadPrefabContents(root);
            sb.AppendLine($"OK {kv.Key} <- {kv.Value} (loop={!oneShot}, removed {removed}{(hasTint ? ", tinted" : "")})");
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
}
#endif
