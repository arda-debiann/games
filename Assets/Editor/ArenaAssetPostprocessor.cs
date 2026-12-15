#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Poly Haven arena modelleri (Assets/Resources/Oyun/Arena/...) icin otomatik import ayari:
//  - Tum materyaller "Universal Render Pipeline/Lit" + base map + normal map (pembe materyal yok)
//  - *_diffa_* (alfa birlestirilmis) dokular -> Alpha Clipping (0.5) + iki yuzlu (Render Face Both)
//  - GPU instancing acik
//  - Model boyu kategoriye gore sinirlanir: Rocks 1-3 m (rock_face 2-6 m), Trees 6-12 m, Grass 0.3-0.8 m
// Batchmode: Unity.exe -batchmode -quit -projectPath ... -executeMethod ArenaAssetPostprocessor.ReimportAndReport
// Menu: Tools > Oyun > Arena Asset'lerini Yeniden Import Et
public class ArenaAssetPostprocessor : AssetPostprocessor
{
    public const string Root = "Assets/Resources/Oyun/Arena/";
    const string GroundTexDir = "Assets/Resources/Oyun/Textures/";
    const string LitShader = "Universal Render Pipeline/Lit";
    static readonly Regex DiffRx = new Regex(@"^(.*)_(diffa|diff)_1k\.(png|jpg|jpeg|exr)$", RegexOptions.IgnoreCase);

    static string Norm(string p) => p.Replace('\\', '/');
    static bool InArena(string p) => Norm(p).StartsWith(Root);

    static string Category(string p)
    {
        p = Norm(p);
        if (p.StartsWith(Root + "Rocks/")) return "Rocks";
        if (p.StartsWith(Root + "Trees/")) return "Trees";
        if (p.StartsWith(Root + "Grass/")) return "Grass";
        return null;
    }

    public override uint GetVersion() => 6;

    // ---------- Dokular ----------
    void OnPreprocessTexture()
    {
        string p = Norm(assetPath);
        string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
        bool arena = InArena(p);
        bool ground = p.StartsWith(GroundTexDir) &&
                      (n.StartsWith("grass2_") || n.StartsWith("path_") || n.StartsWith("cliff_"));
        if (!arena && !ground) return;
        if (!assetImporter.importSettingsMissing) return; // elle yapilan ayarlari ezme

        var ti = (TextureImporter)assetImporter;
        if (n.Contains("_nor"))
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.sRGBTexture = false;
        }
        else
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
        }
        if (n.Contains("_diffa"))
        {
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.5f;
        }
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.maxTextureSize = arena ? 1024 : 2048;
    }

    // ---------- Modeller ----------
    void OnPreprocessModel()
    {
        if (!InArena(assetPath)) return;
        // Agac/kaya modelleri sadece LOD0 iceriyor (agac basi milyonlarca ucgen). Unity 6.2+ "Mesh LOD" ile
        // otomatik detay seviyeleri uret: uzaktaki agaclar az ucgenle cizilir. Eski surumlerde ozellik yoksa atlanir.
        string cat = Category(assetPath);
        if (cat == "Trees" || cat == "Rocks")
        {
            var prop = typeof(ModelImporter).GetProperty("generateMeshLods");
            if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool)) prop.SetValue(assetImporter, true);
        }
        // Kayalar oyunda carpisma (MeshCollider) aliyor: derlenmis oyunda mesh okunabilir olmali, yoksa
        // "CollisionMeshData couldn't be created" olur ve karakterler kayalarin icinden gecer.
        if (cat == "Rocks") ((ModelImporter)assetImporter).isReadable = true;
        if (!assetImporter.importSettingsMissing) return;
        var mi = (ModelImporter)assetImporter;
        mi.useFileScale = true;
        mi.globalScale = 1f;
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false;
        mi.importLights = false;
        mi.addCollider = false;
        mi.isReadable = cat == "Rocks";
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    public override int GetPostprocessOrder() => 1000; // URP'nin kendi isleminden sonra

    void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription d, Material m, AnimationClip[] clips)
    {
        if (!InArena(assetPath)) return;
        ApplyArenaMaterial(m, string.IsNullOrEmpty(d.materialName) ? m.name : d.materialName);
    }

    void OnPostprocessMaterial(Material m)
    {
        if (!InArena(assetPath)) return;
        ApplyArenaMaterial(m, m.name);
    }

    void ApplyArenaMaterial(Material m, string matName)
    {

        string modelDir = Norm(Path.GetDirectoryName(assetPath));
        string texDir = modelDir + "/textures";
        var diffByPrefix = new Dictionary<string, string>();
        if (Directory.Exists(texDir))
        {
            foreach (var f in Directory.GetFiles(texDir))
            {
                if (f.EndsWith(".meta")) continue;
                var mm = DiffRx.Match(Path.GetFileName(f));
                if (!mm.Success) continue;
                string prefix = mm.Groups[1].Value;
                string path = texDir + "/" + Path.GetFileName(f);
                // _diffa (alfa'li) olani tercih et
                if (!diffByPrefix.ContainsKey(prefix) || mm.Groups[2].Value.ToLower() == "diffa")
                    diffByPrefix[prefix] = path;
            }
        }

        string mname = (matName ?? m.name).ToLowerInvariant();
        string best = diffByPrefix.Keys
            .Where(k => mname == k.ToLowerInvariant() || mname.StartsWith(k.ToLowerInvariant() + "_"))
            .OrderByDescending(k => k.Length).FirstOrDefault();
        if (best == null)
        {
            string modelName = Path.GetFileNameWithoutExtension(assetPath);
            best = diffByPrefix.Keys.FirstOrDefault(k => k == modelName) ?? diffByPrefix.Keys.OrderBy(k => k.Length).FirstOrDefault();
        }

        Texture2D baseTex = null, norTex = null;
        bool alpha = false;
        if (best != null)
        {
            string dpath = diffByPrefix[best];
            alpha = dpath.ToLowerInvariant().Contains("_diffa_");
            context.DependsOnArtifact(dpath);
            baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(dpath);
            string npath = Directory.GetFiles(texDir)
                .Where(f => !f.EndsWith(".meta"))
                .Select(f => texDir + "/" + Path.GetFileName(f))
                .FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f), "^" + Regex.Escape(best) + @"_nor(_gl)?_1k\.", RegexOptions.IgnoreCase));
            if (npath != null)
            {
                context.DependsOnArtifact(npath);
                norTex = AssetDatabase.LoadAssetAtPath<Texture2D>(npath);
            }
        }

        var sh = Shader.Find(LitShader);
        if (sh == null) { Debug.LogError("[Arena] URP Lit shader bulunamadi"); return; }
        m.shader = sh;

        m.SetColor("_BaseColor", Color.white);
        m.SetColor("_Color", Color.white);
        if (baseTex != null) { m.SetTexture("_BaseMap", baseTex); m.SetTexture("_MainTex", baseTex); }
        if (norTex != null)
        {
            m.SetTexture("_BumpMap", norTex);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
        }
        else m.DisableKeyword("_NORMALMAP");

        m.SetFloat("_WorkflowMode", 1f); // metallic
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", alpha ? 0.25f : 0.12f);
        m.SetFloat("_Surface", 0f);      // opaque
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", 1f);
        m.SetFloat("_DstBlend", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.SetColor("_EmissionColor", Color.black);
        m.DisableKeyword("_EMISSION");
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

        if (alpha)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); // Render Face: Both
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.doubleSidedGI = true;
        }
        else
        {
            m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 2f); // Back
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            m.doubleSidedGI = false;
        }
        m.enableInstancing = true;
        Debug.Log($"[Arena] materyal {matName} -> base={(baseTex ? baseTex.name : "YOK")} normal={(norTex ? norTex.name : "YOK")} alpha={alpha}");
    }

    void OnPostprocessModel(GameObject g)
    {
        string cat = Category(assetPath);
        if (cat == null) return;
        var done = new HashSet<Material>();
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            foreach (var mat in r.sharedMaterials)
                if (mat != null && done.Add(mat)) ApplyArenaMaterial(mat, mat.name);

        float h = MeasureHeight(g);
        if (h <= 0.0001f) return;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        float min, max;
        if (cat == "Rocks") { if (name.StartsWith("rock_face")) { min = 2f; max = 6f; } else { min = 1f; max = 3f; } }
        else if (cat == "Trees") { min = 6f; max = 12f; }
        else { min = 0.3f; max = 0.8f; }
        float target = Mathf.Clamp(h, min, max);
        float s = target / h;
        if (Mathf.Abs(s - 1f) > 0.01f) g.transform.localScale = g.transform.localScale * s;
        Debug.Log($"[Arena] {name}: dosya boyu {h:0.00} m -> {target:0.00} m (olcek x{s:0.###})");
    }

    static float MeasureHeight(GameObject g)
    {
        bool any = false;
        Bounds b = default;
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var w = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
            }
        }
        foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            var mb = smr.sharedMesh.bounds;
            var m = smr.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var w = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
            }
        }
        return any ? b.size.y : 0f;
    }

    // ---------- Elle / batchmode calistirma + rapor ----------
    [MenuItem("Tools/Oyun/Arena Asset'lerini Yeniden Import Et")]
    public static void ReimportAndReport()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root.TrimEnd('/') });
        foreach (var gd in guids) AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(gd), ImportAssetOptions.ForceUpdate);
        foreach (var gd in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(gd), ImportAssetOptions.ForceUpdate);
        AssetDatabase.SaveAssets();
        WriteReport();
    }

    public static void WriteReport()
    {
        var sb = new StringBuilder();
        int pink = 0;
        foreach (var gd in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }))
        {
            string p = AssetDatabase.GUIDToAssetPath(gd);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) { sb.AppendLine("YUKLENEMEDI " + p); continue; }
            float h = MeasureHeight(go);
            sb.AppendLine($"MODEL {p} height={h:0.00}m scale={go.transform.localScale.y:0.###} renderers={go.GetComponentsInChildren<Renderer>(true).Length}");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) { sb.AppendLine("   NULL MATERIAL on " + r.name); pink++; continue; }
                    bool ok = mat.shader != null && mat.shader.name == LitShader && mat.shader.isSupported;
                    var bm = mat.GetTexture("_BaseMap"); var nm = mat.GetTexture("_BumpMap");
                    if (!ok || bm == null) pink++;
                    sb.AppendLine($"   mat={mat.name} shader={mat.shader?.name} supported={mat.shader?.isSupported} base={(bm ? bm.name : "YOK")} normal={(nm ? nm.name : "YOK")} alphaClip={mat.GetFloat("_AlphaClip")} cull={mat.GetFloat("_Cull")} instancing={mat.enableInstancing} queue={mat.renderQueue}");
                }
        }
        sb.AppendLine("PROBLEM_COUNT=" + pink);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/ArenaImport_report.txt", sb.ToString());
        Debug.Log("[Arena] rapor: Logs/ArenaImport_report.txt  problem=" + pink);
    }
}
#endif



