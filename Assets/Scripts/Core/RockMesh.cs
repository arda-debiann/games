using UnityEngine;

namespace Oyun
{
    /// <summary>Kodla doğal görünümlü kaya üretir (bozulmuş küre). Hazır kaya modeli yoksa kullanılır.</summary>
    public static class RockMesh
    {
        static Mesh[] cache;

        public static Mesh Get(int variant)
        {
            if (cache == null || cache.Length != 6) cache = new Mesh[6];
            variant = Mathf.Abs(variant) % cache.Length;
            if (cache[variant] == null) cache[variant] = Build(variant * 17 + 3);
            return cache[variant];
        }

        static Mesh Build(int seed)
        {
            var src = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            var verts = src.vertices;
            var rnd = new System.Random(seed);
            float ox = (float)rnd.NextDouble() * 100f, oy = (float)rnd.NextDouble() * 100f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i].normalized;
                float n = Mathf.PerlinNoise(v.x * 1.7f + ox, v.z * 1.7f + oy) * 0.55f
                        + Mathf.PerlinNoise(v.y * 3.1f + oy, v.x * 3.1f + ox) * 0.25f;
                // alt kısım düz olsun (yere otursun), üst kısım köşeli
                float r = 0.5f * (0.75f + n);
                Vector3 p = v * r;
                if (p.y < -0.12f) p.y = -0.12f - (p.y + 0.12f) * 0.15f;
                // köşeli görünüm için hafif kuantalama
                p = new Vector3(Mathf.Round(p.x * 14f) / 14f, Mathf.Round(p.y * 14f) / 14f, Mathf.Round(p.z * 14f) / 14f);
                verts[i] = p;
            }
            // Düz gölgeleme (low-poly taş görünümü) için üçgenleri ayır
            var tris = src.triangles;
            var fv = new Vector3[tris.Length];
            var ft = new int[tris.Length];
            for (int i = 0; i < tris.Length; i++) { fv[i] = verts[tris[i]]; ft[i] = i; }
            var m = new Mesh { name = "Rock" + seed };
            m.vertices = fv;
            m.triangles = ft;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Sahneye çarpışmalı bir kaya koyar.</summary>
        public static GameObject Spawn(Transform parent, Vector3 pos, Vector3 scale, Material mat, int variant, bool collider = true)
        {
            var go = new GameObject("Rock");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, variant * 57f % 360f, 0);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Get(variant);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = Get(variant);
            return go;
        }
    }
}
