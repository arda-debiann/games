using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Açık arazi arenası: ortası düz çimenlik, etrafı tepeler, siper olarak kaya kümeleri, element sunakları, gökyüzü.
    /// Assets/Resources/Oyun/Textures içinde dokular varsa (Poly Haven: grass, dirt, rock) onları kullanır, yoksa üretilmiş doku.
    /// Assets/Resources/Oyun/Props/Rock modeli varsa kayalar için onu kullanır.
    /// </summary>
    public static class ArenaBuilder
    {
        public const float Radius = 30f;      // oynanabilir alanın yarıçapı
        const float TerrainSize = 200f;
        const float HillHeight = 22f;
        static Transform root;

        public static Transform Build()
        {
            root = new GameObject("Arena").transform;
            var rockMat = Mats.Textured("rock", new Color(0.42f, 0.4f, 0.38f), 1f, 0.15f);

            BuildTerrain();

            // Görünmez sınır (tepelere tırmanıp kaçılmasın)
            int segments = 40;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var w = new GameObject("Boundary");
                w.transform.SetParent(root);
                w.transform.position = dir * (Radius + 4f) + Vector3.up * 10f;
                w.transform.rotation = Quaternion.LookRotation(dir);
                var bc = w.AddComponent<BoxCollider>();
                bc.size = new Vector3((Radius + 4f) * 2f * Mathf.PI / segments + 0.5f, 40f, 1f);
            }

            // Siper kayaları: iki tarafa simetrik dağıtılmış kaya kümeleri
            var rnd = new System.Random(7);
            Vector3[] clusters =
            {
                new Vector3(9, 0, -8), new Vector3(-10, 0, -5), new Vector3(3, 0, -14), new Vector3(-4, 0, -21),
                new Vector3(18, 0, -3), new Vector3(-19, 0, 2), new Vector3(12, 0, -19), new Vector3(0, 0, 0),
            };
            int v = 0;
            foreach (var c in clusters)
            {
                var positions = c == Vector3.zero ? new[] { c } : new[] { c, new Vector3(-c.x, 0, -c.z) };
                foreach (var pos in positions)
                {
                    int count = rnd.Next(1, 4);
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 off = new Vector3((float)rnd.NextDouble() * 3f - 1.5f, 0, (float)rnd.NextDouble() * 3f - 1.5f);
                        float sz = k == 0 ? 2.4f + (float)rnd.NextDouble() * 1.4f : 1.0f + (float)rnd.NextDouble() * 1.2f;
                        Vector3 p = pos + off;
                        p.y = HeightAt(p) - 0.1f;
                        if (!TryProp("Rock", p, sz))
                            RockMesh.Spawn(root, p, new Vector3(sz * 1.3f, sz * 1.1f, sz), rockMat, v++);
                    }
                }
            }

            // Zeminde küçük taş döküntüleri (dekor, çarpışmasız)
            for (int i = 0; i < 70; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = (float)rnd.NextDouble() * Radius;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = HeightAt(p);
                float sz = 0.15f + (float)rnd.NextDouble() * 0.35f;
                RockMesh.Spawn(root, p, Vector3.one * sz, rockMat, i, collider: false).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Uzak tepelerde büyük kayalar (manzara)
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + 0.2f;
                float d = Radius + 18f + (float)rnd.NextDouble() * 25f;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = HeightAt(p) - 1f;
                float sz = 5f + (float)rnd.NextDouble() * 7f;
                RockMesh.Spawn(root, p, new Vector3(sz, sz * 0.8f, sz * 1.1f), rockMat, i + 3, collider: false);
            }

            // Element sunakları (dört yönde, parlayan küreler)
            var els = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air };
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Radius - 3f);
                pos.y = HeightAt(pos);
                RockMesh.Spawn(root, pos, new Vector3(1.6f, 2.6f, 1.6f), rockMat, i + 9);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(root);
                orb.transform.position = pos + Vector3.up * 2.6f;
                orb.transform.localScale = Vector3.one * 0.7f;
                orb.GetComponent<Renderer>().sharedMaterial = Mats.Lit(ElementInfo.MainColor(els[i]), 0.9f, ElementInfo.GlowColor(els[i]));
                VfxFactory.Aura(els[i], orb.transform, float.PositiveInfinity, 0.35f);
            }

            SetupLighting();
            return root;
        }

        // ---------------- Arazi ----------------

        static Terrain terrain;

        /// <summary>Ortası düz, kenarlara doğru yükselen tepeli arazi.</summary>
        static void BuildTerrain()
        {
            const int res = 129;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(TerrainSize, HillHeight * 2.5f, TerrainSize);
            var h = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = (x / (float)(res - 1) - 0.5f) * TerrainSize;
                    float wz = (z / (float)(res - 1) - 0.5f) * TerrainSize;
                    float d = Mathf.Sqrt(wx * wx + wz * wz);
                    // Oyun alanında hafif dalgalanma, dışarıda tepeler
                    float bumps = (Mathf.PerlinNoise(wx * 0.05f + 10f, wz * 0.05f + 10f) - 0.5f) * 0.6f;
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius + 2f, Radius + 45f, d));
                    float hills = rise * (0.45f + Mathf.PerlinNoise(wx * 0.025f, wz * 0.025f) * 0.75f) * HillHeight;
                    float height = HillHeight + bumps * (1f - rise) + hills; // dünya y=0 burada (arazi HillHeight kadar aşağıda başlar)
                    h[z, x] = Mathf.Clamp01(height / (HillHeight * 2.5f));
                }
            data.SetHeights(0, 0, h);

            // Doku katmanları: çimen + toprak/kaya (yamaçlar)
            var grass = new TerrainLayer { diffuseTexture = LoadOr("grass", new Color(0.32f, 0.42f, 0.18f), new Color(0.24f, 0.34f, 0.12f)), tileSize = new Vector2(6, 6) };
            var dirt = new TerrainLayer { diffuseTexture = LoadOr("dirt", new Color(0.45f, 0.4f, 0.3f), new Color(0.36f, 0.31f, 0.23f)), tileSize = new Vector2(8, 8) };
            var gn = Resources.Load<Texture2D>("Oyun/Textures/grass_nor"); if (gn != null) grass.normalMapTexture = gn;
            var dn = Resources.Load<Texture2D>("Oyun/Textures/dirt_nor"); if (dn != null) dirt.normalMapTexture = dn;
            data.terrainLayers = new[] { grass, dirt };

            int ares = 128;
            data.alphamapResolution = ares;
            var alpha = new float[ares, ares, 2];
            for (int z = 0; z < ares; z++)
                for (int x = 0; x < ares; x++)
                {
                    float nx = x / (float)(ares - 1), nz = z / (float)(ares - 1);
                    float steep = data.GetSteepness(nx, nz) / 40f;
                    float wx = (nx - 0.5f) * TerrainSize, wz = (nz - 0.5f) * TerrainSize;
                    float patch = Mathf.PerlinNoise(wx * 0.08f + 3f, wz * 0.08f + 7f);
                    float d = Mathf.Clamp01(Mathf.Max(steep, (patch - 0.62f) * 2.5f));
                    alpha[z, x, 0] = 1f - d;
                    alpha[z, x, 1] = d;
                }
            data.SetAlphamaps(0, 0, alpha);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(root);
            go.transform.position = new Vector3(-TerrainSize / 2f, -HillHeight, -TerrainSize / 2f);
            terrain = go.GetComponent<Terrain>();
            terrain.heightmapPixelError = 8f;       // mobil performans
            terrain.basemapDistance = 60f;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tmat = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (tmat != null) terrain.materialTemplate = new Material(tmat);
        }

        /// <summary>Arazinin o noktadaki yüksekliği.</summary>
        public static float HeightAt(Vector3 p) => terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;

        /// <summary>Doku varsa yükle, yoksa iki renkli gürültü dokusu üret.</summary>
        static Texture2D LoadOr(string name, Color a, Color b)
        {
            var t = Resources.Load<Texture2D>("Oyun/Textures/" + name + "_diff");
            if (t != null) return t;
            const int s = 128;
            t = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = name + "_gen", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.6f + Mathf.PerlinNoise(x * 0.35f + 50, y * 0.35f + 50) * 0.4f;
                    px[y * s + x] = Color.Lerp(a, b, n);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static bool TryProp(string name, Vector3 p, float size)
        {
            var prefab = Resources.Load<GameObject>("Oyun/Props/" + name);
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab, p, Quaternion.Euler(0, Random.Range(0, 360f), 0), root);
            go.transform.localScale *= size;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return true;
        }

        static void SetupLighting()
        {
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            sun.color = new Color(1f, 0.9f, 0.78f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            // Gökyüzü: Resources/Oyun/Sky içinde HDRI (Poly Haven) varsa onu, yoksa prosedürel gökyüzü
            var hdri = Resources.Load<Texture>("Oyun/Sky");
            Material sky = null;
            if (hdri is Cubemap cube && Shader.Find("Skybox/Cubemap") != null)
            {
                sky = new Material(Shader.Find("Skybox/Cubemap"));
                sky.SetTexture("_Tex", cube);
                sky.SetFloat("_Exposure", 1.0f);
            }
            else if (hdri != null && Shader.Find("Skybox/Panoramic") != null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic"));
                sky.SetTexture("_MainTex", hdri);
                sky.SetFloat("_Exposure", 1.0f);
            }
            else if (Shader.Find("Skybox/Procedural") != null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_AtmosphereThickness", 1.1f);
                sky.SetColor("_SkyTint", new Color(0.55f, 0.6f, 0.75f));
                sky.SetColor("_GroundColor", new Color(0.25f, 0.23f, 0.22f));
                sky.SetFloat("_Exposure", 1.2f);
            }
            if (sky != null)
            {
                RenderSettings.skybox = sky;
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.38f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.74f);
            RenderSettings.fogStartDistance = 50f;
            RenderSettings.fogEndDistance = 220f;
        }

        public static Vector3 SpawnPoint(int team) => SpawnPoint(team, 0, 1);

        /// <summary>Takım modlarında oyuncular yan yana dizilir (4 m arayla).</summary>
        public static Vector3 SpawnPoint(int team, int index, int count)
        {
            float x = (index - (count - 1) * 0.5f) * 4f;
            var p = team == 0 ? new Vector3(x, 0, -22) : new Vector3(-x, 0, 22);
            p.y = HeightAt(p) + 0.1f;
            return p;
        }
    }
}
