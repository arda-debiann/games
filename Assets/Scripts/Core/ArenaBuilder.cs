using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// "Rüzgarlı Vadi" arenası: ortası çimenli düz bir vadi, çevresinde tepeler, uzakta gerçek ölçekli dağlar,
    /// ağaçlar, çimen öbekleri, siper kayaları, toprak patika, sis ve gün ışığı.
    ///
    /// Hazır modeller varsa kullanır (Poly Haven CC0):
    ///   Resources/Oyun/Arena/Rocks/*   kayalar (siper + dağ eteklerindeki dev kayalar)
    ///   Resources/Oyun/Arena/Trees/*   ağaçlar (oyun alanının dışında)
    ///   Resources/Oyun/Arena/Grass/*   çimen / bitki öbekleri (GrassField çizer)
    ///   Resources/Oyun/Textures/{grass2|grass, path|dirt, cliff|rock}_diff/_nor   zemin dokuları
    ///   Resources/Oyun/Sky             HDRI gökyüzü
    /// Hiçbiri yoksa kodla üretilen kaya ve dokulara düşer; oyun yine çalışır.
    /// </summary>
    public enum ArenaTheme { Valley, Volcano }

    public static partial class ArenaBuilder
    {
        /// <summary>Seçili arena (kayıtlı). Değişince Build() yeniden çağrılır.</summary>
        public static ArenaTheme Theme
        {
            get => (ArenaTheme)PlayerPrefs.GetInt("oyun_arena", 0);
            set { PlayerPrefs.SetInt("oyun_arena", (int)value); PlayerPrefs.Save(); }
        }
        public static ArenaTheme BuiltTheme { get; private set; }
        public static string ThemeName(ArenaTheme t) => t == ArenaTheme.Volcano ? "Volkan Kalderası" : "Rüzgarlı Vadi";

        public const float Radius = 30f;        // oynanabilir alanın yarıçapı
        const float TerrainSize = 600f;         // uzaktaki dağlar da görünsün
        const float MaxHeight = 170f;
        const float Base = 20f;                 // oyun alanı y=0, arazinin dibi y=-Base
        static Transform root;
        static Terrain terrain;
        static GameObject[] rockModels, treeModels;

        public static Transform Build()
        {
            if (root != null) Object.Destroy(root.gameObject);
            LavaPool.All.Clear();
            root = new GameObject("Arena").transform;
            BuiltTheme = Theme;
            rockModels = Resources.LoadAll<GameObject>("Oyun/Arena/Rocks");
            treeModels = Resources.LoadAll<GameObject>("Oyun/Arena/Trees");
            var rockMat = Mats.Textured(TexName("cliff", "rock"), new Color(0.42f, 0.4f, 0.38f), 1f, 0.15f);

            BuildTerrain();
            BuildBoundary();
            if (BuiltTheme == ArenaTheme.Volcano) return BuildVolcano(rockMat);

            var rnd = new System.Random(7);

            PlaceRocks(rnd, rockMat);
            PlantTrees(rnd);

            // Çimen öbekleri (oyun alanı + yakın tepeler)
            GrassField.Density = QualityManager.SavedHigh ? 1f : 0.4f;
            GrassField.Create(root, terrain, Radius + 22f);

            BuildAltars(rockMat);
            SetupLighting();
            return root;
        }

        static void PlaceRocks(System.Random rnd, Material rockMat)
        {
            // Siper kayaları: iki tarafa simetrik kaya kümeleri
            Vector3[] clusters =
            {
                new Vector3(9, 0, -8), new Vector3(-10, 0, -5), new Vector3(3, 0, -14), new Vector3(-4, 0, -21),
                new Vector3(18, 0, -3), new Vector3(-19, 0, 2), new Vector3(12, 0, -19), new Vector3(0, 0, 0),
            };
            int v = 0;
            foreach (var c in clusters)
            {
                var positions = c == Vector3.zero ? new[] { c } : new[] { c, new Vector3(-c.x, 0, -c.z) };
                int count = rnd.Next(1, 4);
                var offsets = new Vector3[count];
                var sizes = new float[count];
                for (int k = 0; k < count; k++)
                {
                    offsets[k] = new Vector3((float)rnd.NextDouble() * 3f - 1.5f, 0, (float)rnd.NextDouble() * 3f - 1.5f);
                    sizes[k] = k == 0 ? 2.4f + (float)rnd.NextDouble() * 1.4f : 1.0f + (float)rnd.NextDouble() * 1.2f;
                }
                int model = rnd.Next(0, 1000);
                foreach (var pos in positions)
                {
                    // Karşı taraf aynı kayaları ayna gibi alır: iki takım için adil siper
                    float mirror = pos == c ? 1f : -1f;
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 p = pos + offsets[k] * mirror;
                        p.y = HeightAt(p) - 0.15f;
                        if (SpawnModel(rockModels, model + k, p, sizes[k], true, 35f * k + (mirror < 0 ? 180f : 0f), lod: 1) == null)
                            RockMesh.Spawn(root, p, new Vector3(sizes[k] * 1.3f, sizes[k] * 1.1f, sizes[k]), rockMat, v++);
                    }
                }
            }

            // Zeminde küçük taşlar (dekor, çarpışmasız)
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = (float)rnd.NextDouble() * (Radius + 10f);
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = HeightAt(p) - 0.05f;
                float sz = 0.2f + (float)rnd.NextDouble() * 0.4f;
                var go = SpawnModel(rockModels, i, p, sz, false, (float)rnd.NextDouble() * 360f, lod: 3);
                if (go == null) go = RockMesh.Spawn(root, p, Vector3.one * sz, rockMat, i, collider: false);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Tepelerde ve dağ eteklerinde dev kayalar (manzara)
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.2f;
                float d = Radius + 14f + (float)rnd.NextDouble() * 90f;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = HeightAt(p) - 1.5f;
                float sz = 5f + (float)rnd.NextDouble() * 9f;
                if (SpawnModel(rockModels, i + 3, p, sz, false, (float)rnd.NextDouble() * 360f, lod: 1) == null)
                    RockMesh.Spawn(root, p, new Vector3(sz, sz * 0.8f, sz * 1.1f), rockMat, i + 3, collider: false);
            }

        }

        static void BuildAltars(Material rockMat)
        {
            // Element sunakları (dört köşede parlayan küreler)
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

        }

        static string TexName(string preferred, string fallback) =>
            Resources.Load<Texture2D>("Oyun/Textures/" + preferred + "_diff") != null ? preferred : fallback;

        // ---------------- Arazi ----------------

        /// <summary>Dünya noktasındaki arazi yüksekliği (oyun alanı y=0 kabul edilir).</summary>
        static float HeightFunc(float wx, float wz) =>
            BuiltTheme == ArenaTheme.Volcano ? VolcanoHeight(wx, wz) : ValleyHeight(wx, wz);

        static float ValleyHeight(float wx, float wz)
        {
            float d = Mathf.Sqrt(wx * wx + wz * wz);
            // Oyun alanı: çok hafif dalgalı
            float bumps = (Mathf.PerlinNoise(wx * 0.05f + 10f, wz * 0.05f + 10f) - 0.5f) * 0.6f;
            // Arenayı saran yumuşak tepeler (vadi duvarları)
            float hillMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius + 2f, Radius + 40f, d));
            float hills = hillMask * (3f + Mathf.PerlinNoise(wx * 0.02f + 5f, wz * 0.02f) * 14f);
            // Uzak dağlar: sırt şeklinde (ridged) gürültü, yüksek ve sivri
            float mountMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(110f, 270f, d));
            float ridge = 0f, amp = 1f, freq = 0.006f, norm = 0f;
            for (int o = 0; o < 4; o++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * freq + 31f * o, wz * freq + 17f * o) * 2f - 1f);
                ridge += n * n * amp; norm += amp;
                amp *= 0.5f; freq *= 2.1f;
            }
            ridge /= norm;
            float mountains = mountMask * (25f + ridge * 125f);
            return bumps * (1f - hillMask) + hills + mountains;
        }

        static void BuildTerrain()
        {
            const int res = 257;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(TerrainSize, MaxHeight, TerrainSize);
            var h = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = (x / (float)(res - 1) - 0.5f) * TerrainSize;
                    float wz = (z / (float)(res - 1) - 0.5f) * TerrainSize;
                    h[z, x] = Mathf.Clamp01((HeightFunc(wx, wz) + Base) / MaxHeight);
                }
            data.SetHeights(0, 0, h);

            if (BuiltTheme == ArenaTheme.Volcano) { VolcanoLayers(data); FinishTerrain(data); return; }

            // Doku katmanları: çimen, toprak patika, kaya (dik yamaçlar ve dağlar)
            string g = TexName("grass2", "grass"), p = TexName("path", "dirt"), c = TexName("cliff", "rock");
            var grass = Layer(g, new Color(0.32f, 0.42f, 0.18f), new Color(0.24f, 0.34f, 0.12f), 5f);
            var path = Layer(p, new Color(0.45f, 0.4f, 0.3f), new Color(0.36f, 0.31f, 0.23f), 6f);
            var cliff = Layer(c, new Color(0.45f, 0.43f, 0.4f), new Color(0.33f, 0.32f, 0.3f), 14f);
            data.terrainLayers = new[] { grass, path, cliff };
            Debug.Log($"[OYUN] Zemin dokuları: {grass.diffuseTexture.name}, {path.diffuseTexture.name}, {cliff.diffuseTexture.name}; normal: {(grass.normalMapTexture != null)}; shader: {(Shader.Find("Universal Render Pipeline/Terrain/Lit") != null)}");

            int ares = 256;
            data.alphamapResolution = ares;
            var alpha = new float[ares, ares, 3];
            for (int z = 0; z < ares; z++)
                for (int x = 0; x < ares; x++)
                {
                    float nx = x / (float)(ares - 1), nz = z / (float)(ares - 1);
                    float wx = (nx - 0.5f) * TerrainSize, wz = (nz - 0.5f) * TerrainSize;
                    float steep = data.GetSteepness(nx, nz);
                    float height = HeightFunc(wx, wz);
                    // Kaya: dik yerler ve yüksek dağlar
                    float rock = Mathf.Clamp01((steep - 24f) / 12f) + Mathf.Clamp01((height - 70f) / 30f);
                    // Patika: iki doğma noktası arasında kıvrılan toprak yol + çimende yer yer toprak lekeleri
                    float curve = wx + Mathf.Sin(wz * 0.09f) * 3.5f;
                    float trail = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 3.2f, Mathf.Abs(curve)))) * (Mathf.Abs(wz) < Radius + 4f ? 1f : 0f);
                    float patch = Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.07f + 3f, wz * 0.07f + 7f) - 0.66f) * 3f);
                    float dirt = Mathf.Clamp01(Mathf.Max(trail * (0.75f + Mathf.PerlinNoise(wx * 0.4f, wz * 0.4f) * 0.25f), patch));
                    rock = Mathf.Clamp01(rock);
                    float grassW = Mathf.Clamp01(1f - rock - dirt);
                    float sum = grassW + dirt + rock + 0.0001f;
                    alpha[z, x, 0] = grassW / sum;
                    alpha[z, x, 1] = dirt / sum;
                    alpha[z, x, 2] = rock / sum;
                }
            data.SetAlphamaps(0, 0, alpha);
            FinishTerrain(data);
        }

        static void FinishTerrain(TerrainData data)
        {
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(root);
            go.transform.position = new Vector3(-TerrainSize / 2f, -Base, -TerrainSize / 2f);
            terrain = go.GetComponent<Terrain>();
            terrain.heightmapPixelError = 6f;
            terrain.basemapDistance = 90f;
            terrain.drawInstanced = false; // true iken derlenmiş oyunda normal haritası üretilmiyor, zemin karanlık kalıyordu
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tmat = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (tmat != null) terrain.materialTemplate = new Material(tmat);
        }

        static TerrainLayer Layer(string name, Color a, Color b, float tile)
        {
            var layer = new TerrainLayer { diffuseTexture = LoadOr(name, a, b), tileSize = new Vector2(tile, tile) };
            var n = Resources.Load<Texture2D>("Oyun/Textures/" + name + "_nor");
            if (n != null) { layer.normalMapTexture = n; layer.normalScale = 1f; }
            layer.smoothness = 0.05f;
            return layer;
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

        // ---------------- Sınır ----------------

        static void BuildBoundary()
        {
            // Görünmez duvar (tepelere tırmanıp kaçılmasın)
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
        }

        // ---------------- Modeller ----------------

        /// <summary>
        /// Model listesinden birini koyar ve en büyük boyutunu 'size' metreye ölçekler.
        /// Liste boşsa null döner (çağıran kodla üretilen kayaya düşer).
        /// </summary>
        static GameObject SpawnModel(GameObject[] models, int index, Vector3 pos, float size, bool collider, float yaw, bool byHeight = false, int lod = 0)
        {
            if (models == null || models.Length == 0) return null;
            var prefab = models[Mathf.Abs(index) % models.Length];
            var go = Object.Instantiate(prefab, pos, Quaternion.Euler(0, yaw, 0), root);
            KeepLod(go, lod);
            var b = MeasureBounds(go);
            float current = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (current > 0.001f) go.transform.localScale *= size / current;
            // Modelin dibini zemine oturt
            b = MeasureBounds(go);
            go.transform.position += Vector3.up * (pos.y - b.min.y);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.allowOcclusionWhenDynamic = true;
            if (collider)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            go.isStatic = true;
            return go;
        }

        /// <summary>
        /// Poly Haven modellerinde LOD0 film kalitesinde (ağaç başı milyonlarca üçgen). Sadece istenen detay seviyesini
        /// bırakır (yoksa en yakınını), diğerlerini siler. LODGroup varsa ondan, yoksa isimdeki "_LODn" ekinden bulur.
        /// </summary>
        static void KeepLod(GameObject go, int want)
        {
            var group = go.GetComponentInChildren<LODGroup>();
            if (group != null)
            {
                var lods = group.GetLODs();
                if (lods.Length > 0)
                {
                    int keep = Mathf.Clamp(want, 0, lods.Length - 1);
                    var keepSet = new HashSet<Renderer>(lods[keep].renderers);
                    for (int i = 0; i < lods.Length; i++)
                        if (i != keep)
                            foreach (var r in lods[i].renderers)
                                if (r != null && !keepSet.Contains(r)) Object.DestroyImmediate(r.gameObject);
                }
                Object.DestroyImmediate(group);
                return;
            }
            var all = go.GetComponentsInChildren<Renderer>(true);
            int maxLevel = -1;
            var levels = new int[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                levels[i] = LodLevel(all[i].name);
                maxLevel = Mathf.Max(maxLevel, levels[i]);
            }
            if (maxLevel < 0) return;
            // İstenen seviye yoksa ona en yakın olanı seç
            int best = -1;
            for (int i = 0; i < all.Length; i++)
                if (levels[i] >= 0 && (best < 0 || Mathf.Abs(levels[i] - want) < Mathf.Abs(best - want))) best = levels[i];
            for (int i = 0; i < all.Length; i++)
                if (levels[i] >= 0 && levels[i] != best && all[i] != null && all[i].gameObject != go)
                    Object.DestroyImmediate(all[i].gameObject);
        }

        static int LodLevel(string name)
        {
            int k = name.LastIndexOf("LOD", System.StringComparison.OrdinalIgnoreCase);
            if (k < 0 || k + 3 >= name.Length || !char.IsDigit(name[k + 3])) return -1;
            return name[k + 3] - '0';
        }

        static Bounds MeasureBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Ağaçlar: oyun alanının dışında, tepelerde ve vadi boyunca kümeler halinde.</summary>
        static void PlantTrees(System.Random rnd)
        {
            if (treeModels == null || treeModels.Length == 0) return;
            bool high = QualityManager.SavedHigh;
            int target = high ? 32 : 16;
            var placed = new List<Vector3>();
            int tries = 0;
            while (placed.Count < target && tries++ < target * 20)
            {
                // Kümeler: önce bir merkez, etrafına 2-5 ağaç
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = Radius + 9f + (float)rnd.NextDouble() * 120f;
                Vector3 center = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                int n = rnd.Next(2, 6);
                for (int k = 0; k < n && placed.Count < target; k++)
                {
                    Vector3 p = center + new Vector3((float)rnd.NextDouble() * 10f - 5f, 0, (float)rnd.NextDouble() * 10f - 5f);
                    if (p.magnitude < Radius + 7f) continue;          // oyun alanında ağaç yok (nişanı kapatmasın)
                    float nx = (p.x + TerrainSize / 2f) / TerrainSize, nz = (p.z + TerrainSize / 2f) / TerrainSize;
                    if (terrain.terrainData.GetSteepness(nx, nz) > 28f) continue;
                    if (HeightFunc(p.x, p.z) > 75f) continue;        // dağ zirvelerinde ağaç yok
                    bool tooClose = false;
                    foreach (var q in placed) if ((q - p).sqrMagnitude < 9f) { tooClose = true; break; }
                    if (tooClose) continue;
                    p.y = HeightAt(p) - 0.2f;
                    float height = 7f + (float)rnd.NextDouble() * 6f;
                    var t = SpawnModel(treeModels, rnd.Next(0, 1000), p, height, false, (float)rnd.NextDouble() * 360f, byHeight: true, lod: high ? 2 : 3);
                    // Ağaçlar gölge atmaz (zayıf kartlarda en büyük yük buydu)
                    if (t != null)
                        foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    placed.Add(p);
                }
            }
        }

        // ---------------- Işık ----------------

        static void SetupLighting()
        {
            bool volcano = BuiltTheme == ArenaTheme.Volcano;
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            // Öğleden sonra güneşi: uzun gölgeler, sıcak ışık
            sun.transform.rotation = volcano ? Quaternion.Euler(18f, -65f, 0f) : Quaternion.Euler(32f, -40f, 0f);
            sun.color = volcano ? new Color(1f, 0.55f, 0.35f) : new Color(1f, 0.88f, 0.72f);
            sun.intensity = volcano ? 1.1f : 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;

            // Gökyüzü: Resources/Oyun/Sky içinde HDRI varsa onu, yoksa prosedürel gökyüzü
            var hdri = Resources.Load<Texture>("Oyun/Sky");
            Material sky = null;
            if (hdri is Cubemap cube && Shader.Find("Skybox/Cubemap") != null)
            {
                sky = new Material(Shader.Find("Skybox/Cubemap"));
                sky.SetTexture("_Tex", cube);
                sky.SetFloat("_Exposure", volcano ? 0.55f : 1.0f);
                if (volcano) sky.SetColor("_Tint", new Color(0.62f, 0.38f, 0.3f));
            }
            else if (hdri != null && Shader.Find("Skybox/Panoramic") != null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic"));
                sky.SetTexture("_MainTex", hdri);
                sky.SetFloat("_Exposure", volcano ? 0.55f : 1.0f);
                if (volcano) sky.SetColor("_Tint", new Color(0.62f, 0.38f, 0.3f));
            }
            else if (Shader.Find("Skybox/Procedural") != null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_AtmosphereThickness", 1.1f);
                sky.SetColor("_SkyTint", volcano ? new Color(0.55f, 0.25f, 0.15f) : new Color(0.55f, 0.6f, 0.75f));
                sky.SetColor("_GroundColor", new Color(0.25f, 0.23f, 0.22f));
                sky.SetFloat("_Exposure", 1.2f);
            }
            if (sky != null)
            {
                RenderSettings.skybox = sky;
                RenderSettings.sun = sun;
            }
            // Ortam ışığı elle verilir: gökyüzünden hesaplama (Skybox + UpdateEnvironment) derlenmiş oyunda
            // siyah çıkabiliyor ve zemin karanlık görünüyordu. Gökten mavi, ufuktan sıcak, yerden koyu ışık.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.ambientSkyColor = volcano ? new Color(0.42f, 0.26f, 0.22f) : new Color(0.62f, 0.7f, 0.86f);
            RenderSettings.ambientEquatorColor = volcano ? new Color(0.5f, 0.27f, 0.16f) : new Color(0.58f, 0.56f, 0.5f);
            RenderSettings.ambientGroundColor = volcano ? new Color(0.2f, 0.1f, 0.07f) : new Color(0.25f, 0.23f, 0.18f);
            DynamicGI.UpdateEnvironment();
            Debug.Log($"[OYUN] Işık: güneş={sun.intensity:0.00} renk={sun.color} gölge={sun.shadows} ortam={RenderSettings.ambientMode} sis={RenderSettings.fogDensity:0.0000} gökyüzü={(sky != null ? sky.shader.name : "yok")}");

            // Hava perspektifi: uzaktaki dağlar maviye ve soluğa döner
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = volcano ? new Color(0.3f, 0.17f, 0.12f) : new Color(0.66f, 0.73f, 0.82f);
            RenderSettings.fogDensity = volcano ? 0.005f : 0.0042f;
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
