using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// "Volkan Kalderası" arenası: kül ve bazalt zeminli bir platform, çevresinde lav hendeği,
    /// arenanın içinde iki lav gölü (içine giren yanar), yerde parlayan lav çatlakları,
    /// uzakta duman tüten bir yanardağ, havada uçuşan kıvılcımlar ve kül.
    /// Hazır doku/model yoksa da kodla çalışır.
    /// </summary>
    public static partial class ArenaBuilder
    {
        static readonly Vector3 VolcanoPeak = new Vector3(-70f, 0f, 235f);
        const float VolcanoBase = 125f, VolcanoHeightMax = 150f, CraterRadius = 16f;

        // Lav gölleri: iki takım için ayna simetrik
        static readonly Vector3[] PoolCenters = { new Vector3(14f, 0, 7f), new Vector3(-14f, 0, -7f) };
        const float PoolRadius = 3.4f;

        static Material lavaMat;

        static float VolcanoHeight(float wx, float wz)
        {
            float d = Mathf.Sqrt(wx * wx + wz * wz);
            // Oyun alanı: hafif dalgalı, yer yer kabarık bazalt
            float bumps = (Mathf.PerlinNoise(wx * 0.06f + 40f, wz * 0.06f + 12f) - 0.5f) * 0.7f;
            // Lav gölleri için çukurlar
            float pools = 0f;
            foreach (var c in PoolCenters)
            {
                float pd = Mathf.Sqrt((wx - c.x) * (wx - c.x) + (wz - c.z) * (wz - c.z));
                pools -= (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PoolRadius * 0.5f, PoolRadius * 1.15f, pd))) * 1.1f;
            }
            // Arenayı saran lav hendeği (sınırın hemen dışında)
            float moat = -6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius + 5f, Radius + 9f, d))
                         * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius + 17f, Radius + 24f, d)));
            // Hendeğin ötesinde sivri bazalt kayalıklar
            float cliffMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Radius + 18f, Radius + 45f, d));
            float jag = 0f, amp = 1f, freq = 0.03f;
            for (int o = 0; o < 3; o++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * freq + 11f * o, wz * freq + 23f * o) * 2f - 1f);
                jag += n * n * amp; amp *= 0.5f; freq *= 2.2f;
            }
            float cliffs = cliffMask * (4f + jag * 22f);
            // Uzak sırtlar
            float farMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 280f, d));
            float far = farMask * (20f + Mathf.PerlinNoise(wx * 0.008f + 3f, wz * 0.008f + 9f) * 70f);
            // Yanardağ konisi ve krateri
            float vd = Mathf.Sqrt((wx - VolcanoPeak.x) * (wx - VolcanoPeak.x) + (wz - VolcanoPeak.z) * (wz - VolcanoPeak.z));
            float cone = Mathf.Pow(Mathf.Clamp01(1f - vd / VolcanoBase), 1.6f) * VolcanoHeightMax;
            float crater = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CraterRadius * 0.6f, CraterRadius * 1.3f, vd))) * 28f;
            float ridges = (Mathf.PerlinNoise(Mathf.Atan2(wz - VolcanoPeak.z, wx - VolcanoPeak.x) * 6f, vd * 0.05f) - 0.5f) * 10f * Mathf.Clamp01(cone / 40f);
            float volcano = cone - crater + ridges;

            float inner = 1f - cliffMask;
            return (bumps + pools) * inner + moat + cliffs + Mathf.Max(far, volcano);
        }

        static void VolcanoLayers(TerrainData data)
        {
            string ashName = TexName("path", "dirt"), scorchName = TexName("grass2", "grass"), rockName = TexName("cliff", "rock");
            var ash = Layer(ashName, new Color(0.24f, 0.22f, 0.21f), new Color(0.17f, 0.16f, 0.15f), 6f);
            var scorch = Layer(scorchName, new Color(0.3f, 0.14f, 0.08f), new Color(0.16f, 0.08f, 0.05f), 5f);
            var basalt = Layer(rockName, new Color(0.18f, 0.17f, 0.17f), new Color(0.1f, 0.1f, 0.11f), 12f);
            // Gerçek doku varsa renklerini volkana göre koyulaştır
            Tint(ash, new Color(0.48f, 0.44f, 0.42f));
            Tint(scorch, new Color(0.38f, 0.17f, 0.1f));
            Tint(basalt, new Color(0.34f, 0.32f, 0.33f));
            data.terrainLayers = new[] { ash, scorch, basalt };

            int ares = 256;
            data.alphamapResolution = ares;
            var alpha = new float[ares, ares, 3];
            for (int z = 0; z < ares; z++)
                for (int x = 0; x < ares; x++)
                {
                    float nx = x / (float)(ares - 1), nz = z / (float)(ares - 1);
                    float wx = (nx - 0.5f) * TerrainSize, wz = (nz - 0.5f) * TerrainSize;
                    float steep = data.GetSteepness(nx, nz);
                    float d = Mathf.Sqrt(wx * wx + wz * wz);
                    float rock = Mathf.Clamp01((steep - 20f) / 10f) + Mathf.Clamp01((d - Radius - 30f) / 25f) * 0.7f;
                    // Lavın yanında kavrulmuş zemin
                    float nearMoat = 1f - Mathf.Clamp01(Mathf.Abs(d - (Radius + 12f)) / 9f);
                    float nearPool = 0f;
                    foreach (var c in PoolCenters)
                    {
                        float pd = Mathf.Sqrt((wx - c.x) * (wx - c.x) + (wz - c.z) * (wz - c.z));
                        nearPool = Mathf.Max(nearPool, 1f - Mathf.Clamp01((pd - PoolRadius * 0.6f) / 4f));
                    }
                    float patches = Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.09f + 70f, wz * 0.09f + 30f) - 0.6f) * 3f);
                    float scorchW = Mathf.Clamp01(Mathf.Max(nearMoat, Mathf.Max(nearPool, patches)));
                    rock = Mathf.Clamp01(rock);
                    float ashW = Mathf.Clamp01(1f - rock - scorchW);
                    float sum = ashW + scorchW + rock + 0.0001f;
                    alpha[z, x, 0] = ashW / sum;
                    alpha[z, x, 1] = scorchW / sum;
                    alpha[z, x, 2] = rock / sum;
                }
            data.SetAlphamaps(0, 0, alpha);
        }

        static void Tint(TerrainLayer layer, Color c)
        {
            if (layer.diffuseTexture != null && !layer.diffuseTexture.name.EndsWith("_gen"))
                layer.diffuseRemapMax = new Vector4(c.r, c.g, c.b, 1f);
        }

        static Transform BuildVolcano(Material baseRockMat)
        {
            var rnd = new System.Random(11);
            // Kayalar koyu bazalt rengine boyanır (orijinal malzemelere dokunmadan)
            var rockMat = new Material(baseRockMat) { name = "Basalt" };
            rockMat.SetColor("_BaseColor", new Color(0.32f, 0.3f, 0.3f));
            int before = root.childCount;
            PlaceRocks(rnd, rockMat);
            var block = new MaterialPropertyBlock();
            for (int i = before; i < root.childCount; i++)
                foreach (var r in root.GetChild(i).GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial == rockMat) continue; // kodla üretilen kaya zaten bazalt
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.32f));
                    r.SetPropertyBlock(block);
                }

            lavaMat = LavaMaterial();

            // Hendek ve uzak lav: arazinin altında kalan büyük lav düzlemi; araziden aşağıda kalan her yerde görünür
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(sea.GetComponent<Collider>());
            sea.name = "LavaSea";
            sea.transform.SetParent(root);
            sea.transform.position = new Vector3(0, -2.2f, 0);
            sea.transform.localScale = new Vector3(40f, 1f, 40f);  // 400 m
            var seaMat = new Material(lavaMat);
            seaMat.SetTextureScale("_BaseMap", Vector2.one * 40f);
            sea.GetComponent<Renderer>().sharedMaterial = seaMat;
            sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sea.AddComponent<LavaFlow>().Speed = new Vector2(0.01f, 0.006f);

            // Lav gölleri (hasar verir)
            foreach (var c in PoolCenters)
            {
                var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(pool.GetComponent<Collider>());
                pool.name = "LavaPool";
                pool.transform.SetParent(root);
                pool.transform.position = new Vector3(c.x, -0.42f, c.z);
                pool.transform.localScale = new Vector3(PoolRadius * 2.1f, 0.02f, PoolRadius * 2.1f);
                var pm = new Material(lavaMat);
                pm.SetTextureScale("_BaseMap", Vector2.one * 1.5f);
                pool.GetComponent<Renderer>().sharedMaterial = pm;
                pool.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.AddComponent<LavaFlow>().Speed = new Vector2(0.03f, 0.02f);
                var lp = pool.AddComponent<LavaPool>();
                lp.Center = new Vector3(c.x, 0f, c.z);
                lp.Radius = PoolRadius * 0.85f;
                AddGlow(new Vector3(c.x, 1.2f, c.z), 11f, 2.2f);
                Bubbles(new Vector3(c.x, -0.3f, c.z), PoolRadius * 0.8f);
            }

            // Zeminde parlayan lav çatlakları (ayna simetrik, doğma noktalarından uzak)
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, dd = 5f + (float)rnd.NextDouble() * (Radius - 7f);
                Vector3 p = new Vector3(Mathf.Cos(a) * dd, 0, Mathf.Sin(a) * dd);
                if (Mathf.Abs(p.z) > 18f && Mathf.Abs(p.x) < 10f) continue;
                float yaw = (float)rnd.NextDouble() * 180f, len = 3f + (float)rnd.NextDouble() * 4f;
                Fissure(p, yaw, len);
                Fissure(-p, yaw + 180f, len);
            }

            // Yanardağ: kraterde lav, tepede duman sütunu ve kızıl parıltı
            Vector3 peak = VolcanoPeak; peak.y = HeightAt(peak);
            var craterLava = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(craterLava.GetComponent<Collider>());
            craterLava.transform.SetParent(root);
            craterLava.transform.position = peak + Vector3.up * 2f;
            craterLava.transform.localScale = new Vector3(CraterRadius * 2.4f, 0.05f, CraterRadius * 2.4f);
            craterLava.GetComponent<Renderer>().sharedMaterial = lavaMat;
            AddGlow(peak + Vector3.up * 25f, 140f, 6f);
            VolcanoSmoke(peak + Vector3.up * 5f);

            // Havada kıvılcımlar ve yağan kül
            Embers();
            Ash();

            BuildAltars(rockMat);
            SetupLighting();
            return root;
        }

        static void Fissure(Vector3 p, float yaw, float length)
        {
            p.y = HeightAt(p) + 0.03f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "LavaCrack";
            q.transform.SetParent(root);
            q.transform.position = p;
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = new Vector3(0.28f, length, 1f);
            var m = new Material(lavaMat);
            m.SetTextureScale("_BaseMap", new Vector2(0.3f, length * 0.4f));
            q.GetComponent<Renderer>().sharedMaterial = m;
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.AddComponent<LavaFlow>().Speed = new Vector2(0f, 0.05f);
        }

        static void AddGlow(Vector3 pos, float range, float intensity)
        {
            var l = new GameObject("LavaGlow").AddComponent<Light>();
            l.transform.SetParent(root);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.color = new Color(1f, 0.42f, 0.12f);
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.gameObject.AddComponent<LightFlicker>();
        }

        /// <summary>Kodla lav dokusu: parlak turuncu damarlar, aralarda koyu kabuk.</summary>
        static Material LavaMaterial()
        {
            const int s = 256;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "Lava_gen", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[s * s];
            var hot = new Color(1f, 0.55f, 0.08f); var white = new Color(1f, 0.9f, 0.5f); var crust = new Color(0.08f, 0.03f, 0.02f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // Döşenebilir gürültü: 4 köşeden harmanla
                    float u = x / (float)s, v = y / (float)s;
                    float n = Tileable(u, v, 6f) * 0.65f + Tileable(u, v, 14f) * 0.35f;
                    float veins = 1f - Mathf.Abs(Tileable(u + 0.3f, v + 0.7f, 5f) * 2f - 1f);
                    float heat = Mathf.Clamp01((veins - 0.55f) * 3f + (n - 0.5f) * 1.2f);
                    var c = Color.Lerp(crust, hot, heat);
                    c = Color.Lerp(c, white, Mathf.Clamp01((heat - 0.8f) * 4f));
                    px[y * s + x] = c;
                }
            t.SetPixels(px); t.Apply(true);

            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "Lava" };
            m.SetTexture("_BaseMap", t); m.SetTexture("_MainTex", t);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.55f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", t);
            m.SetColor("_EmissionColor", new Color(2.6f, 1.1f, 0.35f)); // HDR: bloom ile parlar
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        static float Tileable(float u, float v, float scale)
        {
            float a = Mathf.PerlinNoise(u * scale, v * scale);
            float b = Mathf.PerlinNoise((u - 1f) * scale, v * scale);
            float c = Mathf.PerlinNoise(u * scale, (v - 1f) * scale);
            float d = Mathf.PerlinNoise((u - 1f) * scale, (v - 1f) * scale);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static void Bubbles(Vector3 pos, float radius)
        {
            var ps = VfxFactory.Make("LavaBubbles", pos, root, additive: true);
            var m = ps.main;
            m.loop = true; m.duration = 2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.1f), new Color(1f, 0.8f, 0.3f));
            m.gravityModifier = 0.4f;
            var em = ps.emission; em.rateOverTime = VfxFactory.N(14f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0);
            VfxFactory.ColorOverLife(ps, Color.white, new Color(1f, 0.2f, 0f, 0f));
            ps.Play();
        }

        static void VolcanoSmoke(Vector3 pos)
        {
            var ps = VfxFactory.Make("VolcanoSmoke", pos, root, additive: false);
            var m = ps.main;
            m.loop = true; m.duration = 5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            m.startSize = new ParticleSystem.MinMaxCurve(18f, 34f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.13f, 0.12f, 0.8f), new Color(0.3f, 0.25f, 0.22f, 0.7f));
            m.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = VfxFactory.N(5f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = CraterRadius * 0.6f; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(3f, 5f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(1f, 2f);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            VfxFactory.ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0f));
            ps.Play();
            ps.Simulate(20f, true, false); // açılışta duman sütunu hazır olsun
            ps.Play();
        }

        static void Embers()
        {
            var ps = VfxFactory.Make("Embers", new Vector3(0, 0.5f, 0), root, additive: true);
            var m = ps.main;
            m.loop = true; m.duration = 4f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.75f, 0.25f));
            m.gravityModifier = -0.04f;
            m.maxParticles = 600;
            var em = ps.emission; em.rateOverTime = VfxFactory.N(60f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(Radius * 2.6f, 1f, Radius * 2.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f;
            VfxFactory.ColorOverLife(ps, Color.white, new Color(1f, 0.2f, 0f, 0f));
            ps.Play();
            ps.Simulate(6f, true, false);
            ps.Play();
        }

        static void Ash()
        {
            var ps = VfxFactory.Make("Ash", new Vector3(0, 14f, 0), root, additive: false);
            var m = ps.main;
            m.loop = true; m.duration = 4f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.33f, 0.32f, 0.8f), new Color(0.6f, 0.58f, 0.56f, 0.8f));
            m.gravityModifier = 0.02f;
            m.maxParticles = 500;
            var em = ps.emission; em.rateOverTime = VfxFactory.N(40f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(Radius * 2.6f, 1f, Radius * 2.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
            VfxFactory.ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0f));
            ps.Play();
            ps.Simulate(10f, true, false);
            ps.Play();
        }
    }

    /// <summary>Lav dokusunu yavaşça kaydırır ve parlaklığını hafifçe nabız gibi değiştirir.</summary>
    public class LavaFlow : MonoBehaviour
    {
        public Vector2 Speed = new Vector2(0.02f, 0.01f);
        Material mat; Color baseEmission; Vector2 offset; float phase;

        void Start()
        {
            var r = GetComponent<Renderer>();
            if (r == null) { enabled = false; return; }
            mat = r.material; // kendi kopyası
            baseEmission = mat.GetColor("_EmissionColor");
            phase = Random.value * 10f;
        }

        void Update()
        {
            offset += Speed * Time.deltaTime;
            mat.SetTextureOffset("_BaseMap", offset);
            float pulse = 0.85f + Mathf.Sin(Time.time * 1.3f + phase) * 0.1f + Mathf.PerlinNoise(Time.time * 0.7f, phase) * 0.15f;
            mat.SetColor("_EmissionColor", baseEmission * pulse);
        }
    }

    /// <summary>Lav ışığı titrer.</summary>
    public class LightFlicker : MonoBehaviour
    {
        Light l; float baseI, seed;
        void Start() { l = GetComponent<Light>(); baseI = l.intensity; seed = Random.value * 100f; }
        void Update() => l.intensity = baseI * (0.8f + Mathf.PerlinNoise(Time.time * 2.2f, seed) * 0.4f);
    }

    /// <summary>Lav gölü: içinde duran herkes (takım farkı yok) yanar. Botlar bundan kaçar.</summary>
    public class LavaPool : MonoBehaviour
    {
        public static readonly List<LavaPool> All = new List<LavaPool>();
        public Vector3 Center;
        public float Radius = 3f;
        const float DamagePerTick = 9f, Tick = 0.5f;
        float timer;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool Contains(Vector3 p, float margin = 0f)
        {
            Vector3 d = p - Center; d.y = 0f;
            return d.magnitude <= Radius + margin;
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Tick;
            foreach (var f in Fighter.All.ToArray())
            {
                if (f == null || f.IsDead || f.IsHovering) continue;
                if (!Contains(f.transform.position) || f.transform.position.y > Center.y + 1.2f) continue;
                f.TakeHit(DamagePerTick, null);
                VfxFactory.Burst(Element.Fire, f.transform.position + Vector3.up * 0.3f, 0.6f, big: false);
            }
        }
    }
}
