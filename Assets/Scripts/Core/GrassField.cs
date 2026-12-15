using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oyun
{
    /// <summary>
    /// Yerdeki çimen ve bitki öbekleri. Binlerce GameObject yerine GPU instancing ile tek seferde çizer (telefon dostu).
    /// Resources/Oyun/Arena/Grass içinde model varsa (Poly Haven çimen/bitki) onları, yoksa kodla üretilen çimen öbeğini kullanır.
    /// Rüzgar: her öbek hafifçe sallanır.
    /// </summary>
    public class GrassField : MonoBehaviour
    {
        /// <summary>Kalite ayarı: 1 = tam, 0.4 = düşük. QualityManager değiştirir.</summary>
        public static float Density = 1f;

        class Batch
        {
            public Mesh Mesh;
            public int SubMesh;
            public RenderParams Params;
            public Matrix4x4 Local;
            public int Owner;               // hangi model türüne ait
        }

        readonly List<Batch> batches = new List<Batch>();
        readonly List<List<Matrix4x4>> placements = new List<List<Matrix4x4>>(); // model türü başına
        readonly List<float> phases = new List<float>();
        Matrix4x4[] buffer = new Matrix4x4[1023];

        public static GrassField Create(Transform parent, Terrain terrain, float radius)
        {
            var go = new GameObject("Grass");
            go.transform.SetParent(parent, false);
            var gf = go.AddComponent<GrassField>();
            gf.Build(terrain, radius);
            return gf;
        }

        void Build(Terrain terrain, float radius)
        {
            var models = Resources.LoadAll<GameObject>("Oyun/Arena/Grass");
            var kinds = new List<(List<(Mesh mesh, Material[] mats, Matrix4x4 local)> parts, float height, int tris)>();

            if (models.Length > 0)
            {
                foreach (var m in models)
                {
                    var parts = new List<(Mesh, Material[], Matrix4x4)>();
                    int tris = 0;
                    var rootInv = m.transform.worldToLocalMatrix;
                    float minY = float.MaxValue, maxY = float.MinValue;
                    foreach (var mf in m.GetComponentsInChildren<MeshFilter>())
                    {
                        var mr = mf.GetComponent<MeshRenderer>();
                        if (mf.sharedMesh == null || mr == null) continue;
                        var mats = mr.sharedMaterials;
                        foreach (var mat in mats) if (mat != null) mat.enableInstancing = true;
                        var local = rootInv * mf.transform.localToWorldMatrix;
                        parts.Add((mf.sharedMesh, mats, local));
                        for (int sm = 0; sm < mf.sharedMesh.subMeshCount; sm++) tris += (int)mf.sharedMesh.GetIndexCount(sm) / 3;
                        var b = mf.sharedMesh.bounds;
                        minY = Mathf.Min(minY, local.MultiplyPoint3x4(b.min).y);
                        maxY = Mathf.Max(maxY, local.MultiplyPoint3x4(b.max).y);
                    }
                    if (parts.Count > 0) kinds.Add((parts, Mathf.Max(0.05f, maxY - minY), Mathf.Max(1, tris)));
                }
            }
            if (kinds.Count == 0)
            {
                var mesh = ProceduralClump();
                kinds.Add((new List<(Mesh, Material[], Matrix4x4)> { (mesh, new[] { ProceduralMaterial() }, Matrix4x4.identity) }, 0.55f, 6));
            }

            // Bütçe: toplam üçgen sayısı sınırı (zayıf ekran kartı / telefon için)
            int triBudget = Mathf.RoundToInt(1_200_000 * Density);
            int avgTris = 0;
            foreach (var k in kinds) avgTris += k.tris;
            avgTris = Mathf.Max(1, avgTris / kinds.Count);
            int count = Mathf.Clamp(triBudget / avgTris, 300, Mathf.RoundToInt(9000 * Density));

            for (int k = 0; k < kinds.Count; k++)
            {
                placements.Add(new List<Matrix4x4>());
                foreach (var part in kinds[k].parts)
                    for (int s = 0; s < part.mesh.subMeshCount && s < part.mats.Length; s++)
                    {
                        if (part.mats[s] == null) continue;
                        batches.Add(new Batch
                        {
                            Mesh = part.mesh, SubMesh = s, Local = part.local, Owner = k,
                            Params = new RenderParams(part.mats[s]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 300f) },
                        });
                    }
            }

            var rnd = new System.Random(11);
            var data = terrain != null ? terrain.terrainData : null;
            int placed = 0, tries = 0;
            while (placed < count && tries++ < count * 4)
            {
                // Kenarlara doğru biraz daha sık (ortada savaş alanı temiz görünsün)
                float r = Mathf.Sqrt((float)rnd.NextDouble()) * radius;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (r < 12f && rnd.NextDouble() < 0.45) continue;
                // Toprak patikanın üstüne çimen koyma
                float curve = p.x + Mathf.Sin(p.z * 0.09f) * 3.5f;
                if (Mathf.Abs(curve) < 2.4f && Mathf.Abs(p.z) < ArenaBuilder.Radius + 4f) continue;
                if (data != null)
                {
                    var tp = terrain.transform.position;
                    float nx = (p.x - tp.x) / data.size.x, nz = (p.z - tp.z) / data.size.z;
                    if (data.GetSteepness(nx, nz) > 30f) continue;
                }
                p.y = ArenaBuilder.HeightAt(p) - 0.03f;
                int kind = rnd.Next(0, kinds.Count);
                float targetH = models.Length > 0 ? 0.35f + (float)rnd.NextDouble() * 0.45f : 0.4f + (float)rnd.NextDouble() * 0.35f;
                float s = targetH / kinds[kind].height;
                var rot = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                placements[kind].Add(Matrix4x4.TRS(p, rot, new Vector3(s, s * (0.85f + (float)rnd.NextDouble() * 0.3f), s)));
                phases.Add((float)rnd.NextDouble() * 6.28f);
                placed++;
            }
        }

        void Update()
        {
            // Rüzgar: öbekleri tepe noktası etrafında çok hafif eğ (shear) — ek shader gerektirmez
            float t = Time.time;
            float windX = Mathf.Sin(t * 1.3f) * 0.06f, windZ = Mathf.Cos(t * 0.9f) * 0.04f;
            foreach (var b in batches)
            {
                var list = placements[b.Owner];
                int i = 0;
                while (i < list.Count)
                {
                    int n = Mathf.Min(1023, list.Count - i);
                    if (buffer.Length < n) buffer = new Matrix4x4[1023];
                    for (int j = 0; j < n; j++)
                    {
                        var m = list[i + j];
                        float gust = 1f + Mathf.Sin(t * 2.1f + m.m03 * 0.35f + m.m23 * 0.27f) * 0.6f;
                        var shear = Matrix4x4.identity;
                        shear.m01 = windX * gust;    // y yükseldikçe x'e kay
                        shear.m21 = windZ * gust;    // y yükseldikçe z'ye kay
                        buffer[j] = m * shear * b.Local;
                    }
                    Graphics.RenderMeshInstanced(b.Params, b.Mesh, b.SubMesh, buffer, n, 0);
                    i += n;
                }
            }
        }

        // ---------- Model yoksa: kodla çimen öbeği ----------

        /// <summary>Üç çapraz düzlemden oluşan çimen öbeği (yükseklik 1, taban merkezde).</summary>
        static Mesh ProceduralClump()
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var norms = new List<Vector3>(); var tris = new List<int>();
            for (int q = 0; q < 3; q++)
            {
                float a = q * Mathf.PI / 3f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.55f;
                int v = verts.Count;
                verts.Add(-dir); verts.Add(dir); verts.Add(dir + Vector3.up); verts.Add(-dir + Vector3.up);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) norms.Add(Vector3.up); // yukarı bakan normal: çimen yumuşak ve tutarlı ışık alır
                tris.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
            }
            var m = new Mesh { name = "GrassClump" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetNormals(norms); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static Material ProceduralMaterial()
        {
            // Saydam zeminli, ince uçlu çimen yaprakları dokusu
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "GrassBlades", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            var rnd = new System.Random(3);
            for (int b = 0; b < 14; b++)
            {
                float x0 = 4 + (float)rnd.NextDouble() * (w - 8);
                float lean = ((float)rnd.NextDouble() - 0.5f) * 18f;
                float height = h * (0.55f + (float)rnd.NextDouble() * 0.45f);
                float width = 2.2f + (float)rnd.NextDouble() * 1.8f;
                for (int y = 0; y < height; y++)
                {
                    float k = y / height;
                    float cx = x0 + lean * k * k;
                    float hw = width * (1f - k);
                    for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                    {
                        if (x < 0 || x >= w) continue;
                        var c = Color.Lerp(new Color(0.12f, 0.24f, 0.06f), new Color(0.55f, 0.68f, 0.28f), k);
                        px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                    }
                }
            }
            tex.SetPixels(px); tex.Apply(true);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "Grass", enableInstancing = true };
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);                 // iki yüzü de çiz
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            return mat;
        }
    }
}
