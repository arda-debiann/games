using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// GEÇİCİ efektler: hepsi kodla üretilen parçacık sistemleri. Hazır çizim/doku gerektirmez.
    /// İleride gerçek efekt prefabları geldiğinde bu sınıfın içi değiştirilir, oyunun geri kalanı aynı kalır.
    /// Mobil için parçacık sayıları düşük tutuldu.
    /// </summary>
    public static class VfxFactory
    {
        static Material additiveMat, alphaMat;
        static Texture2D softDot;

        /// <summary>Düşük kalite modunda parçacık sayısı yarıya iner.</summary>
        public static float Density = 1f;

        // ---------------- Malzemeler ----------------

        static Texture2D SoftDot()
        {
            if (softDot != null) return softDot;
            const int size = 64;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            softDot.SetPixels(px);
            softDot.Apply();
            return softDot;
        }

        public static Material ParticleMaterial(bool additive)
        {
            if (additive && additiveMat != null) return additiveMat;
            if (!additive && alphaMat != null) return alphaMat;

            Material m;
            var urp = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urp != null)
            {
                m = new Material(urp);
                m.SetFloat("_Surface", 1f);                 // Transparent
                m.SetFloat("_Blend", additive ? 2f : 0f);   // 2 = Additive, 0 = Alpha
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetTexture("_BaseMap", SoftDot());
            }
            else
            {
                // URP yoksa bile pembe görünmesin
                m = new Material(Shader.Find("Sprites/Default"));
                m.mainTexture = SoftDot();
            }
            m.name = additive ? "VFX_Additive" : "VFX_Alpha";
            if (additive) additiveMat = m; else alphaMat = m;
            return m;
        }

        // ---------------- Hazır efekt prefabları (Asset Store paketlerinden) ----------------

        static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();

        /// <summary>
        /// Assets/Resources/Oyun/VFX/ içinde bu isimde prefab varsa onu kullanırız. İsimler:
        /// {Element}_Projectile, {Element}_Impact, {Element}_Explosion, {Element}_Aura, {Element}_Shield,
        /// Air_Tornado, MagicCircle, Heal. Element: Fire, Water, Earth, Air. Yoksa kodla üretilen efekte düşer.
        /// </summary>
        public static GameObject LoadPrefab(string name)
        {
            if (prefabCache.TryGetValue(name, out var p)) return p;
            p = Resources.Load<GameObject>("Oyun/VFX/" + name);
            prefabCache[name] = p;
            return p;
        }

        static readonly List<Light> activeLights = new List<Light>();

        public static GameObject SpawnPrefab(string name, Vector3 pos, Quaternion rot, Transform parent, float lifetime, float scale = 1f)
        {
            var prefab = LoadPrefab(name);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, pos, rot, parent);
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (Density < 1f)
            {
                // Düşük kalite: hazır efektlerdeki nokta ışıkları kapalı, parçacık sayısı azaltılmış
                foreach (var l in go.GetComponentsInChildren<Light>()) l.enabled = false;
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
                {
                    var m = ps.main; m.maxParticles = Mathf.Max(4, Mathf.RoundToInt(m.maxParticles * Density));
                    var em = ps.emission; em.rateOverTimeMultiplier *= Density; 
                }
            }
            else
            {
                // Yüksek kalitede bile aynı anda en fazla 8 efekt ışığı
                activeLights.RemoveAll(x => x == null);
                foreach (var l in go.GetComponentsInChildren<Light>())
                {
                    if (activeLights.Count >= 8) l.enabled = false;
                    else activeLights.Add(l);
                }
            }
            if (!float.IsInfinity(lifetime) && lifetime > 0f) Object.Destroy(go, lifetime);
            return go;
        }

        // ---------------- Temel yapıcı ----------------

        public static ParticleSystem Make(string name, Vector3 pos, Transform parent, bool additive = true)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial(additive);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.rateOverTime = 0;
            return ps;
        }

        public static int N(float count) => Mathf.Max(1, Mathf.RoundToInt(count * Density));

        static Gradient Fade(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        public static void ColorOverLife(ParticleSystem ps, Color a, Color b)
        {
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(a, b);
        }

        public static void Shrink(ParticleSystem ps)
        {
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        }

        static Color Smoke(Element e) => e switch
        {
            Element.Fire => new Color(0.25f, 0.2f, 0.18f, 0.6f),
            Element.Water => new Color(0.75f, 0.9f, 1f, 0.5f),
            Element.Earth => new Color(0.45f, 0.35f, 0.25f, 0.7f),
            _ => new Color(0.9f, 1f, 1f, 0.4f),
        };

        static Color Secondary(Element e) => e switch
        {
            Element.Fire => new Color(3f, 0.4f, 0.05f),
            Element.Water => new Color(0.9f, 1.8f, 2.5f),
            Element.Earth => new Color(0.6f, 0.45f, 0.25f),
            _ => new Color(1.2f, 1.6f, 1.6f),
        };

        // ---------------- Efektler ----------------

        /// <summary>Mermi gövdesi: parlak çekirdek + iz bırakan parçacıklar.</summary>
        public static GameObject ProjectileBody(Element e, Transform parent, float radius)
        {
            var custom = SpawnPrefab(e + "_Projectile", parent.position, parent.rotation, parent, float.PositiveInfinity, Mathf.Max(0.6f, radius * 2f));
            if (custom != null) return custom;

            var root = new GameObject("ProjectileVFX");
            root.transform.SetParent(parent, false);

            // Parlak çekirdek
            var core = Make("Core", parent.position, root.transform);
            var m = core.main;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.loop = true; m.startLifetime = 0.15f; m.startSpeed = 0f;
            m.startSize = radius * 2.6f; m.startColor = ElementInfo.GlowColor(e);
            var em = core.emission; em.rateOverTime = 40;
            core.Play();

            // İz
            var trail = Make("Trail", parent.position, root.transform, additive: e != Element.Earth);
            m = trail.main;
            m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.8f, radius * 1.8f);
            m.startColor = e == Element.Earth ? Smoke(e) : (Color)Secondary(e);
            em = trail.emission; em.rateOverTime = N(e == Element.Air ? 70 : 45);
            var sh = trail.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius * 0.5f;
            ColorOverLife(trail, Color.white, new Color(1, 1, 1, 0.3f));
            Shrink(trail);
            trail.Play();

            // Kaya için görünür taş gövdesi
            if (e == Element.Earth)
            {
                var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(rock.GetComponent<Collider>());
                rock.transform.SetParent(root.transform, false);
                rock.transform.localScale = new Vector3(1.1f, 0.9f, 1f) * radius * 2f;
                rock.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.42f, 0.32f, 0.22f), 0.1f);
                rock.AddComponent<Spinner>().speed = new Vector3(540, 120, 0);
            }
            // Hava için bıçak şeklinde uzun parlama
            if (e == Element.Air)
            {
                var r = core.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0f; r.lengthScale = 3f;
            }

            // Mermi ışığı (mobilde pahalı olduğundan sadece yüksek kalitede)
            if (Density >= 1f)
            {
                var light = root.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = ElementInfo.MainColor(e);
                light.range = 4f; light.intensity = 2f;
                light.shadows = LightShadows.None;
            }
            return root;
        }

        /// <summary>Patlama: parlak parlama + kıvılcımlar + duman. big=true ise yerde halka dalgası da çıkar.</summary>
        public static void Burst(Element e, Vector3 pos, float radius, bool big)
        {
            if (big) GroundMark(e, pos, radius * 0.7f);
            if (big) Sfx.Play(e == Element.Water ? "splash" : e == Element.Earth ? "rock_hit" : e == Element.Air ? "wind_hit" : "explosion", pos, Mathf.Clamp(radius * 0.25f, 0.5f, 1f));
            var custom = SpawnPrefab(e + (big ? "_Explosion" : "_Impact"), pos, Quaternion.identity, null, 3f, Mathf.Max(0.5f, radius * (big ? 0.5f : 0.8f)));
            if (custom != null)
            {
                if (big) { FlashLight(e, pos + Vector3.up, radius * 2.5f, 0.35f); }
                return;
            }
            var root = new GameObject("Burst_" + e);
            root.transform.position = pos;

            var flash = Make("Flash", pos, root.transform);
            var m = flash.main;
            m.loop = false; m.duration = 0.2f; m.startLifetime = 0.18f; m.startSpeed = 0;
            m.startSize = radius * 2.2f; m.startColor = ElementInfo.GlowColor(e);
            flash.emission.SetBursts(new[] { new ParticleSystem.Burst(0, 1) });
            ColorOverLife(flash, Color.white, Color.white);
            flash.Play();

            var sparks = Make("Sparks", pos, root.transform, additive: e != Element.Earth);
            m = sparks.main;
            m.loop = false; m.duration = 0.3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(radius * 2f, radius * 5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f) ;
            m.startColor = e == Element.Earth ? new Color(0.5f, 0.38f, 0.25f) : (Color)Secondary(e);
            m.gravityModifier = e == Element.Earth || e == Element.Water ? 1.5f : 0.2f;
            sparks.emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)N(big ? 45 : 16)) });
            var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.2f; sh.rotation = new Vector3(-90, 0, 0);
            Shrink(sparks);
            sparks.Play();

            var smoke = Make("Smoke", pos, root.transform, additive: false);
            m = smoke.main;
            m.loop = false; m.duration = 0.3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, radius * 1.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.6f, radius * 1.2f);
            m.startColor = Smoke(e);
            smoke.emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)N(big ? 14 : 5)) });
            sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius * 0.3f;
            ColorOverLife(smoke, Color.white, Color.white);
            var sol = smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.4f));
            smoke.Play();

            if (big)
            {
                var ring = Make("Ring", pos, root.transform);
                m = ring.main;
                m.loop = false; m.duration = 0.2f; m.startLifetime = 0.45f;
                m.startSpeed = radius * 2.2f; m.startSize = 0.6f; m.startColor = ElementInfo.GlowColor(e);
                ring.emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)N(60)) });
                sh = ring.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.3f; sh.rotation = new Vector3(90, 0, 0);
                Shrink(ring);
                ring.Play();
                FlashLight(e, pos + Vector3.up, radius * 2.5f, 0.35f);
            }

            Object.Destroy(root, 2f);
        }

        /// <summary>Yerde yanan alev alanı (ateşin yerde bıraktığı iz). Hazır efekt varsa Fire_Ground prefabını kullanır.</summary>
        public static GameObject GroundFlames(Vector3 pos, float radius, float duration)
        {
            var custom = SpawnPrefab("Fire_Ground", pos, Quaternion.identity, null, duration + 1f, Mathf.Max(0.4f, radius * 0.6f));
            if (custom != null) return custom;

            var ps = Make("GroundFlames", pos + Vector3.up * 0.05f, null, additive: true);
            var m = ps.main;
            m.loop = true; m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f + radius * 0.12f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.85f, 0.3f));
            m.gravityModifier = -0.25f;
            var em = ps.emission; em.rateOverTime = N(18f * radius * radius + 10f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0);
            ColorOverLife(ps, Color.white, new Color(1f, 0.3f, 0.05f, 0f));
            Shrink(ps);
            ps.Play();
            ps.gameObject.AddComponent<StopAfter>().time = duration;
            if (radius >= 2f) FlashLight(Element.Fire, pos + Vector3.up * 0.6f, radius * 2.5f, Mathf.Min(duration, 1.5f));
            return ps.gameObject;
        }

        /// <summary>Yerden yukarı fışkıran sütun (Su Sütunu). Hazır efekt varsa {Element}_Pillar prefabı.</summary>
        public static void Pillar(Element e, Vector3 pos, float radius, float duration)
        {
            if (SpawnPrefab(e + "_Pillar", pos, Quaternion.identity, null, duration + 1f, radius) != null) return;
            var ps = Make("Pillar", pos, null, additive: e != Element.Earth);
            var m = ps.main;
            m.loop = false; m.duration = duration * 0.6f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(9f, 15f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            m.startColor = ElementInfo.GlowColor(e) * 0.8f;
            m.gravityModifier = 1.2f;
            var em = ps.emission; em.rateOverTime = N(220f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.55f; sh.rotation = new Vector3(-90, 0, 0);
            ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0f));
            ps.Play();
            Object.Destroy(ps.gameObject, duration + 1.5f);
            FlashLight(e, pos + Vector3.up * 2f, radius * 3f, 0.5f);
        }

        /// <summary>Patlamanın yerde bıraktığı iz (yanık, ıslaklık, çatlak toprak); birkaç saniyede solar.</summary>
        public static void GroundMark(Element e, Vector3 pos, float radius)
        {
            if (Density < 1f || e == Element.Air) return;
            float y = SkillExecutor.GroundHeight(pos);
            if (pos.y - y > 2f) return; // havada patladıysa iz yok
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "GroundMark";
            q.transform.position = new Vector3(pos.x, y + 0.04f, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            q.transform.localScale = Vector3.one * radius * 2.4f;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = ParticleMaterial(false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color c = e switch
            {
                Element.Fire => new Color(0.06f, 0.04f, 0.03f, 0.85f),
                Element.Water => new Color(0.05f, 0.09f, 0.12f, 0.55f),
                _ => new Color(0.18f, 0.13f, 0.08f, 0.8f),
            };
            q.AddComponent<FadeMark>().Init(c, 7f);
        }

        /// <summary>Su dalgası: önüne doğru yayılan koni.</summary>
        public static void Wave(Element e, Vector3 pos, Vector3 dir, float length)
        {
            var ps = Make("Wave", pos, null, additive: true);
            ps.transform.rotation = Quaternion.LookRotation(dir);
            var m = ps.main;
            m.loop = false; m.duration = 0.25f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(length * 1.6f, length * 2.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1f);
            m.startColor = ElementInfo.GlowColor(e) * 0.6f;
            m.gravityModifier = 0.6f;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)N(80)) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 45f; sh.radius = 0.4f;
            ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0.5f));
            ps.Play();
            Object.Destroy(ps.gameObject, 1.5f);
        }

        /// <summary>Karakterin çevresinde süreli parıltı (yanma, iyileşme).</summary>
        public static void Aura(Element e, Transform target, float duration, float radius)
        {
            var custom = SpawnPrefab(e + "_Aura", target.position, target.rotation, target, duration, Mathf.Max(0.4f, radius));
            if (custom != null) return;
            var ps = Make("Aura", target.position, target);
            ps.transform.localPosition = Vector3.up * 0.9f;
            var m = ps.main;
            m.loop = true; m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            m.startColor = ElementInfo.GlowColor(e);
            m.gravityModifier = -0.3f;
            var em = ps.emission; em.rateOverTime = N(25);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            Shrink(ps);
            ps.Play();
            if (!float.IsInfinity(duration)) Object.Destroy(ps.gameObject, duration);
        }

        /// <summary>Atılma izi.</summary>
        public static void Trail(Element e, Transform target, float duration)
        {
            var ps = Make("DashTrail", target.position, target);
            ps.transform.localPosition = Vector3.up;
            var m = ps.main;
            m.loop = true; m.startLifetime = 0.35f; m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            m.startColor = ElementInfo.GlowColor(e) * 0.7f;
            var em = ps.emission; em.rateOverTime = N(90);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.5f;
            ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0));
            Shrink(ps);
            ps.Play();
            target.GetComponent<MonoBehaviour>().StartCoroutine(StopLater(ps, duration));
        }

        static System.Collections.IEnumerator StopLater(ParticleSystem ps, float t)
        {
            yield return new WaitForSeconds(t);
            if (ps == null) yield break;
            DetachAndFade(ps.gameObject);
        }

        /// <summary>Yerde "buraya düşecek" uyarı halkası.</summary>
        public static GameObject Telegraph(Element e, Vector3 pos, float radius, float duration)
        {
            var custom = SpawnPrefab("MagicCircle", pos + Vector3.up * 0.05f, Quaternion.identity, null, duration + 0.5f, radius / 2f);
            if (custom != null) return custom;
            var ps = Make("Telegraph", pos + Vector3.up * 0.05f, null);
            var m = ps.main;
            m.loop = true; m.startLifetime = 0.5f; m.startSpeed = 0f;
            m.startSize = 0.35f; m.startColor = ElementInfo.GlowColor(e) * 0.5f;
            var em = ps.emission; em.rateOverTime = N(120);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.radiusThickness = 0f; sh.rotation = new Vector3(90, 0, 0);
            ps.Play();

            // İçi dolan yarı saydam disk
            var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(disk.GetComponent<Collider>());
            disk.transform.SetParent(ps.transform, false);
            disk.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            var c = ElementInfo.MainColor(e); c.a = 0.25f;
            disk.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(c);
            disk.AddComponent<GrowIn>().duration = duration;
            return ps.gameObject;
        }

        /// <summary>Gökten düşen meteor görseli.</summary>
        public static void FallingMeteor(Element e, Vector3 target, float duration)
        {
            var go = new GameObject("Meteor");
            go.transform.position = target + new Vector3(-4f, 14f, -2f);
            ProjectileBody(e, go.transform, 1.1f);
            go.AddComponent<MoveTo>().Init(target, duration);
        }

        /// <summary>Kasırga: dönen hortum.</summary>
        public static void Tornado(Element e, Vector3 pos, float radius, float duration)
        {
            var custom = SpawnPrefab("Air_Tornado", pos, Quaternion.identity, null, duration + 1f, radius / 2f);
            if (custom != null) return;
            var root = new GameObject("Tornado");
            root.transform.position = pos;

            var ps = Make("Funnel", pos, root.transform, additive: true);
            var m = ps.main;
            m.loop = true; m.duration = duration;
            m.startLifetime = 1.0f; m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            m.startColor = ElementInfo.GlowColor(e) * 0.45f;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.rateOverTime = N(110);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.35f; sh.rotation = new Vector3(90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(6f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.9f);
            vel.y = new ParticleSystem.MinMaxCurve(5f);
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0.3f));
            ps.Play();

            var dust = Make("Dust", pos, root.transform, additive: false);
            m = dust.main;
            m.loop = true; m.startLifetime = 0.8f; m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); m.startColor = Smoke(Element.Earth);
            em = dust.emission; em.rateOverTime = N(25);
            sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(90, 0, 0);
            ColorOverLife(dust, Color.white, Color.white);
            dust.Play();

            root.AddComponent<StopAfter>().time = duration;
        }

        /// <summary>Kısa süreli parlama ışığı.</summary>
        public static void FlashLight(Element e, Vector3 pos, float range, float time)
        {
            if (Density < 1f) return;
            var go = new GameObject("FlashLight");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = ElementInfo.MainColor(e); l.range = range; l.intensity = 6f;
            l.shadows = LightShadows.None;
            go.AddComponent<LightFade>().time = time;
        }

        /// <summary>Mermi yok olunca izi aniden kaybolmasın: parçacıkları serbest bırak, sönünce sil.</summary>
        public static void DetachAndFade(GameObject vfx)
        {
            vfx.transform.SetParent(null, true);
            foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var l in vfx.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var r in vfx.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            Object.Destroy(vfx, 1.2f);
        }
    }

    // ---- Küçük yardımcı bileşenler ----

    public class Spinner : MonoBehaviour
    {
        public Vector3 speed;
        void Update() => transform.Rotate(speed * Time.deltaTime, Space.Self);
    }

    public class GrowIn : MonoBehaviour
    {
        public float duration = 1f;
        Vector3 full; float t;
        void Start() { full = transform.localScale; transform.localScale = new Vector3(0, full.y, 0); }
        void Update() { t += Time.deltaTime; float k = Mathf.Clamp01(t / duration); transform.localScale = new Vector3(full.x * k, full.y, full.z * k); }
    }

    public class MoveTo : MonoBehaviour
    {
        Vector3 from, to; float duration, t;
        public void Init(Vector3 target, float d) { from = transform.position; to = target; duration = Mathf.Max(0.05f, d); }
        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.position = Vector3.Lerp(from, to, k * k);
            if (k >= 1f)
            {
                foreach (Transform c in transform) VfxFactory.DetachAndFade(c.gameObject);
                Destroy(gameObject);
            }
        }
    }

    public class StopAfter : MonoBehaviour
    {
        public float time = 1f;
        void Update()
        {
            time -= Time.deltaTime;
            if (time > 0f) return;
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, 1.5f);
            enabled = false;
        }
    }

    public class LightFade : MonoBehaviour
    {
        public float time = 0.3f;
        Light l; float start, t;
        void Start() { l = GetComponent<Light>(); start = l.intensity; }
        void Update() { t += Time.deltaTime; l.intensity = Mathf.Lerp(start, 0, t / time); if (t >= time) Destroy(gameObject); }
    }

    /// <summary>Yerdeki izi yavaşça soldurur.</summary>
    public class FadeMark : MonoBehaviour
    {
        Color color; float life, t;
        MaterialPropertyBlock mpb; Renderer r;
        public void Init(Color c, float seconds)
        {
            color = c; life = seconds;
            r = GetComponent<Renderer>();
            mpb = new MaterialPropertyBlock();
            Apply(c);
        }
        void Apply(Color c)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }
        void Update()
        {
            t += Time.deltaTime;
            var c = color; c.a *= 1f - Mathf.Clamp01((t - life * 0.6f) / (life * 0.4f));
            Apply(c);
            if (t >= life) Destroy(gameObject);
        }
    }
}
