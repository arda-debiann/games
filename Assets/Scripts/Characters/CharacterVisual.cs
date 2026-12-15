using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// GEÇİCİ karakter görünümü: basit şekillerden yapılmış gövde + elemente özel sürekli efekt.
    /// Gerçek 3D model ve animasyonlar gelince sadece bu sınıf değişecek.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        Transform model;       // sallanma/eğilme için
        Animator animator;     // gerçek model varsa
        Transform realModel;
        int facingCheckFrames = 3; // model ters bakıyorsa ilk karelerde düzelt
        Fighter fighter;
        Transform hpBar, hpFill;
        float lastHp = -1f;
        bool grounded = true;
        Vector3 localMove;
        Transform shield;
        GameObject stunFx;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        float hitFlash, castPunch, runPhase;
        bool running, dead;
        float deadT;
        ParticleSystem bodyAura;   // sürekli hafif element aurası + koşarken iz
        float auraBoost;

        /// <summary>Sonuç ekranında kafa üstü isim ve can barları gizlenir.</summary>
        public static bool HideOverhead;

        public static CharacterVisual Build(Fighter f)
        {
            var v = f.gameObject.AddComponent<CharacterVisual>();
            v.Create(f);
            return v;
        }

        void Create(Fighter f)
        {
            fighter = f;
            Element e = f.Element;
            Color main = ElementInfo.MainColor(e);
            Color glow = ElementInfo.GlowColor(e);

            model = new GameObject("Model").transform;
            model.SetParent(transform, false);

            if (!f.IsLocal) BuildOverheadBar(f);
            if (TryLoadRealModel(f)) { CommonExtras(f); return; }

            // Gövde
            var body = Prim(PrimitiveType.Capsule, model, new Vector3(0, 1f, 0), new Vector3(0.8f, 0.75f, 0.8f));
            body.GetComponent<Renderer>().sharedMaterial = Mats.Lit(main * 0.8f, 0.45f, main * 0.25f);
            // Kafa
            var head = Prim(PrimitiveType.Sphere, model, new Vector3(0, 1.85f, 0), Vector3.one * 0.55f);
            head.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.85f, 0.75f, 0.65f), 0.3f);
            // Gözler (hangi yöne baktığı belli olsun)
            var eyeMat = Mats.Lit(Color.black, 0.8f, glow * 0.6f);
            Prim(PrimitiveType.Sphere, model, new Vector3(-0.12f, 1.9f, 0.24f), Vector3.one * 0.1f).GetComponent<Renderer>().sharedMaterial = eyeMat;
            Prim(PrimitiveType.Sphere, model, new Vector3(0.12f, 1.9f, 0.24f), Vector3.one * 0.1f).GetComponent<Renderer>().sharedMaterial = eyeMat;
            // Elinde parlayan element küresi
            var handMat = Mats.Lit(main, 0.9f, glow);
            var handL = Prim(PrimitiveType.Sphere, model, new Vector3(-0.55f, 1.05f, 0.25f), Vector3.one * 0.28f);
            var handR = Prim(PrimitiveType.Sphere, model, new Vector3(0.55f, 1.05f, 0.25f), Vector3.one * 0.28f);
            handL.GetComponent<Renderer>().sharedMaterial = handMat;
            handR.GetComponent<Renderer>().sharedMaterial = handMat;
            HandFx(e, handL.transform);
            HandFx(e, handR.transform);

            // Elemente özel süs
            switch (e)
            {
                case Element.Earth:
                    var rock = Mats.Lit(new Color(0.4f, 0.32f, 0.24f), 0.1f);
                    Prim(PrimitiveType.Cube, model, new Vector3(-0.45f, 1.5f, 0), new Vector3(0.35f, 0.3f, 0.45f)).GetComponent<Renderer>().sharedMaterial = rock;
                    Prim(PrimitiveType.Cube, model, new Vector3(0.45f, 1.5f, 0), new Vector3(0.35f, 0.3f, 0.45f)).GetComponent<Renderer>().sharedMaterial = rock;
                    break;
                case Element.Air:
                case Element.Water:
                    // Çevresinde dönen küçük küreler
                    var orbit = new GameObject("Orbit").transform;
                    orbit.SetParent(model, false);
                    orbit.localPosition = new Vector3(0, 1.1f, 0);
                    orbit.gameObject.AddComponent<Spinner>().speed = new Vector3(0, e == Element.Air ? 360 : 140, 0);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * Mathf.PI * 2f / 3f;
                        var o = Prim(PrimitiveType.Sphere, orbit, new Vector3(Mathf.Cos(a), Mathf.Sin(a * 2f) * 0.2f, Mathf.Sin(a)) * 0.85f, Vector3.one * 0.16f);
                        o.GetComponent<Renderer>().sharedMaterial = handMat;
                    }
                    break;
            }

            CommonExtras(f);
        }

        // ---------------- Gerçek model (Resources/Oyun/Characters) ----------------

        /// <summary>
        /// "OYUN > Karakter Modellerini Hazırla" menüsünün ürettiği prefabı yükler:
        /// önce elemente özel (Fire/Water/Earth/Air), yoksa ortak "Hero".
        /// </summary>
        bool TryLoadRealModel(Fighter f)
        {
            var prefab = Resources.Load<GameObject>("Oyun/Characters/" + f.Element);
            bool uniqueModel = prefab != null; // elemente özel model (Tripo kahramanı): kendi renkleri korunur
            if (prefab == null) prefab = Resources.Load<GameObject>("Oyun/Characters/Hero");
            if (prefab == null) return false;

            var inst = Instantiate(prefab, model);
            realModel = inst.transform;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Destroy(c);

            // Boyu elemente göre ~1.8-1.95 m olacak şekilde ölçekle (Kaya iri, Esinti ince)
            float wantH = f.Element == Element.Earth ? 1.95f : f.Element == Element.Air ? 1.8f : 1.86f;
            animator = inst.GetComponentInChildren<Animator>();
            float h = 0f;
            if (animator != null && animator.isHuman)
            {
                // Kemiklerden ölç: deri mesh sınırları ilk karede güvenilmez (bir karakter 2 kat büyük çıkıyordu)
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                if (head != null && footL != null && footR != null)
                    h = (head.position.y - Mathf.Min(footL.position.y, footR.position.y)) * 1.15f;
            }
            if (h < 0.3f)
            {
                var rends = inst.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    h = b.size.y;
                }
            }
            if (h > 0.01f) inst.transform.localScale *= wantH / h;
            if (animator != null) animator.applyRootMotion = false;

            // Elemente göre kıyafet tonu (hafif) ve ellere element efekti
            Color main = ElementInfo.MainColor(f.Element);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                foreach (var m in r.materials) // kopya malzeme (diğer karakterler etkilenmesin)
                {
                    // Her element kendi renginde görünsün (aynı model olsa da uzaktan ayırt edilsin)
                    if (!uniqueModel && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), main, 0.5f));
                    // Özel modelin kendi ışıyan dokusu varsa bozma; yoksa çok hafif element parıltısı
                    if (m.HasProperty("_EmissionColor") && !(uniqueModel && m.IsKeywordEnabled("_EMISSION")))
                    { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", ElementInfo.GlowColor(f.Element) * (uniqueModel ? 0.05f : 0.12f)); }
                }
            }
            Transform handL = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform handR = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (handL != null) HandFx(f.Element, handL);
            if (handR != null) HandFx(f.Element, handR);
            return true;
        }

        /// <summary>
        /// Bazı modeller (Blender'dan gelenler) ters yöne bakar. Animator'ün gövde yönünü karakterin yönüyle karşılaştırıp
        /// modeli 90°'lik adımlarla döndürür: karakter her zaman baktığı/nişan aldığı yöne dönük olur.
        /// </summary>
        /// <summary>Gövdenin gerçekte baktığı yön (omuzlardan). Animasyon karakteri döndürse bile doğru yönü verir.</summary>
        public Vector3 BodyForward()
        {
            if (animator != null && animator.isHuman)
            {
                var ls = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var rs = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (ls != null && rs != null)
                {
                    Vector3 body = Vector3.Cross(rs.position - ls.position, Vector3.up); body.y = 0f;
                    if (body.sqrMagnitude > 0.0001f) return body.normalized;
                }
            }
            return transform.forward;
        }

        void FixModelFacing()
        {
            if (realModel == null || animator == null || !animator.isHuman) return;
            // Omuzlardan gövde yönünü bul (bodyRotation OnAnimatorIK dışında okununca uyarı veriyor)
            var ls = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rs = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (ls == null || rs == null) return;
            Vector3 body = Vector3.Cross(rs.position - ls.position, Vector3.up);
            body.y = 0f;
            if (body.sqrMagnitude < 0.01f) return;
            float angle = Vector3.SignedAngle(body.normalized, transform.forward, Vector3.up);
            float snapped = Mathf.Round(angle / 90f) * 90f;
            if (Mathf.Abs(snapped) > 1f) realModel.Rotate(0f, snapped, 0f, Space.World);
        }

        /// <summary>Kafanın üstünde isim + can barı. Takım arkadaşı mavi, rakip kırmızı.</summary>
        void BuildOverheadBar(Fighter f)
        {
            bool ally = f.Team == 0;
            hpBar = new GameObject("HpBar").transform;
            hpBar.SetParent(transform, false);
            hpBar.localPosition = new Vector3(0, 2.45f, 0);
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(hpBar, false);
            bg.transform.localScale = new Vector3(1.3f, 0.13f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(0, 0, 0, 0.6f));
            var pivot = new GameObject("FillPivot").transform;
            pivot.SetParent(hpBar, false);
            pivot.localPosition = new Vector3(-0.62f, 0, -0.01f);
            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(fill.GetComponent<Collider>());
            fill.transform.SetParent(pivot, false);
            fill.transform.localPosition = new Vector3(0.62f, 0, 0);
            fill.transform.localScale = new Vector3(1.24f, 0.09f, 1f);
            var fillColor = ally ? new Color(0.25f, 0.7f, 1f, 0.95f) : new Color(0.95f, 0.2f, 0.15f, 0.95f);
            fill.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(fillColor);
            hpFill = pivot;
            foreach (var r in hpBar.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // İsim yazısı (barın hemen üstünde)
            var nameGo = new GameObject("Name");
            nameGo.transform.SetParent(hpBar, false);
            nameGo.transform.localPosition = new Vector3(0, 0.2f, 0);
            var tm = nameGo.AddComponent<TextMesh>();
            tm.text = string.IsNullOrEmpty(f.DisplayName) ? ElementInfo.HeroName(f.Element) : f.DisplayName;
            tm.font = Ui.DefaultFont;
            tm.fontSize = 48;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = ally ? new Color(0.65f, 0.88f, 1f) : new Color(1f, 0.6f, 0.55f);
            var mr = nameGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void CommonExtras(Fighter f)
        {
            // Takım halkası (ayak altında): sarı = sen, mavi = takım arkadaşın, kırmızı = rakip
            var ring = Prim(PrimitiveType.Cylinder, transform, new Vector3(0, 0.02f, 0), new Vector3(1.4f, 0.01f, 1.4f));
            var teamColor = f.IsLocal ? new Color(1f, 0.85f, 0.2f, 0.55f) : f.Team == 0 ? new Color(0.2f, 0.6f, 1f, 0.55f) : new Color(1f, 0.2f, 0.2f, 0.55f);
            ring.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(teamColor);

            // Kalkan: hazır efekt varsa ({Element}_Shield) onu, yoksa yarı saydam küre
            Color main = ElementInfo.MainColor(f.Element);
            var shieldFx = VfxFactory.SpawnPrefab(f.Element + "_Shield", transform.position, transform.rotation, transform, float.PositiveInfinity);
            if (shieldFx != null) shield = shieldFx.transform;
            else
            {
                shield = Prim(PrimitiveType.Sphere, transform, new Vector3(0, 1.1f, 0), Vector3.one * 2.6f).transform;
                var sc = main; sc.a = 0.3f;
                shield.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(sc);
            }
            shield.gameObject.SetActive(false);

            renderers = model.GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            BuildBodyAura(f.Element);
        }

        /// <summary>Element aura renkleri: Ateş turuncu/kırmızı, Su mavi/turkuaz, Toprak kahve/altın, Hava beyaz/açık yeşil.</summary>
        static void AuraColors(Element e, out Color a, out Color b)
        {
            switch (e)
            {
                case Element.Fire:  a = new Color(1.6f, 0.55f, 0.1f, 0.9f); b = new Color(1.3f, 0.15f, 0.05f, 0.8f); break;
                case Element.Water: a = new Color(0.25f, 0.6f, 1.6f, 0.8f); b = new Color(0.2f, 1.3f, 1.2f, 0.7f); break;
                case Element.Earth: a = new Color(0.55f, 0.38f, 0.2f, 0.85f); b = new Color(1.3f, 0.95f, 0.3f, 0.8f); break;
                default:            a = new Color(1.4f, 1.5f, 1.5f, 0.55f); b = new Color(0.7f, 1.5f, 0.85f, 0.55f); break;
            }
        }

        /// <summary>
        /// Karakterin etrafında sürekli hafif aura. Koşarken mesafeye göre iz bırakır (ateş kıvılcımı, su damlası,
        /// toprak tozu/taşçık, rüzgar çizgisi). Yetenek atınca kısa süre güçlenir. Düşük kalitede parçacık sayısı azalır.
        /// </summary>
        void BuildBodyAura(Element e)
        {
            var ps = new GameObject("BodyAura").AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.SetParent(transform, false);
            ps.transform.localPosition = new Vector3(0, 1f, 0);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = VfxFactory.ParticleMaterial(e != Element.Earth);
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AuraColors(e, out var ca, out var cb);
            var m = ps.main;
            m.loop = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = VfxFactory.Density < 1f ? 30 : 80;
            m.startColor = new ParticleSystem.MinMaxGradient(ca, cb);
            switch (e)
            {
                case Element.Fire:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.29f); m.gravityModifier = -0.5f; break;
                case Element.Water:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.23f); m.gravityModifier = 0.6f; break;
                case Element.Earth:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.32f); m.gravityModifier = 0.9f; break;
                default:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f); m.gravityModifier = -0.1f; break;
            }
            var em = ps.emission;
            em.rateOverTime = VfxFactory.N(10f);
            em.rateOverDistance = VfxFactory.N(e == Element.Air ? 7f : 6f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.55f; sh.radiusThickness = 0.3f;
            if (e == Element.Air)
            {
                // Rüzgar: gövdenin etrafında dönen çizgiler
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(4f);
                vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
                rend.renderMode = ParticleSystemRenderMode.Stretch; rend.velocityScale = 0.15f; rend.lengthScale = 2f;
            }
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            ps.Play();
            bodyAura = ps;
        }

        void TickAura(float dt)
        {
            if (bodyAura == null) return;
            bool show = !dead;
            if (bodyAura.isEmitting != show) { if (show) bodyAura.Play(); else bodyAura.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            if (auraBoost > 0f)
            {
                auraBoost -= dt;
                var em = bodyAura.emission;
                em.rateOverTime = auraBoost > 0f ? VfxFactory.N(50f) : VfxFactory.N(10f);
            }
        }

        static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        void HandFx(Element e, Transform hand)
        {
            var ps = new GameObject("HandFx").AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.SetParent(hand, false);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = VfxFactory.ParticleMaterial(e != Element.Earth);
            var m = ps.main;
            m.loop = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
            m.startColor = e == Element.Earth ? new Color(0.5f, 0.4f, 0.3f, 0.8f) : ElementInfo.GlowColor(e);
            m.gravityModifier = e == Element.Fire ? -0.4f : (e == Element.Water || e == Element.Earth ? 0.5f : 0f);
            var em = ps.emission; em.rateOverTime = Mathf.Max(2, Mathf.RoundToInt(14 * VfxFactory.Density));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.12f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            ps.Play();
        }

        System.Collections.Generic.HashSet<string> animParams;

        /// <summary>Animator'de bu parametre var mı? (Eski controller'da yeni parametreler yoksa uyarı basmasın.)</summary>
        bool Has(string p)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            if (animParams == null)
            {
                animParams = new System.Collections.Generic.HashSet<string>();
                foreach (var prm in animator.parameters) animParams.Add(prm.name);
            }
            return animParams.Contains(p);
        }

        public void SetMotion(float amount01, bool isGrounded, Vector3 localDir)
        {
            running = amount01 > 0.1f;
            grounded = isGrounded;
            localMove = localDir;
            if (animator != null)
            {
                animator.SetFloat("Speed", amount01, 0.1f, Time.deltaTime);
                animator.SetBool("Grounded", isGrounded || (fighter != null && fighter.IsHovering));
                // Yön: ileri koşu, yana kayma (strafe), geri
                if (Has("MoveX")) animator.SetFloat("MoveX", localDir.x, 0.12f, Time.deltaTime);
                if (Has("MoveZ")) animator.SetFloat("MoveZ", localDir.z, 0.12f, Time.deltaTime);
                if (Has("Flying")) animator.SetBool("Flying", fighter != null && fighter.IsHovering);
            }
        }

        /// <summary>
        /// Yeteneğe göre farklı animasyon: 0 tek el büyü (temel), 1 iki el büyü, 2 alan büyüsü (yere vurma),
        /// 3 büyü toplama (iyileşme, kalkan, ulti), atılmada yuvarlanma.
        /// </summary>
        public void PlayCast(SkillDef s = null)
        {
            castPunch = 1f;
            auraBoost = s != null && s.IsUltimate ? 1.2f : 0.5f;
            if (animator == null) return;
            if (s != null && s.Kind == SkillKind.Dash && Has("Roll")) { animator.SetTrigger("Roll"); return; }
            if (Has("Cast") && s != null)
                animator.SetInteger("Cast", CastVariant(s, fighter != null ? fighter.Element : Element.Fire));
            animator.SetTrigger("Attack");
        }

        /// <summary>
        /// Yeteneğe özel animasyon: 0 tek el atış, 1 iki el ileri (Ateş Topu yelpazesi, Dev Dalga), 2 yere alan büyüsü,
        /// 3 elleri gökyüzüne (Meteor), 4 kollar açılır (Alev Halkası, Kasırga), 5 yere tepme (Deprem, Yerin Uyanışı), 6 kendine büyü (kalkan/şifa).
        /// </summary>
        public static int CastVariant(SkillDef s, Element e)
        {
            if (s.IsUltimate)
                return e switch { Element.Fire => 3, Element.Water => 1, Element.Earth => 5, _ => 4 };
            return s.Kind switch
            {
                SkillKind.Projectile => 0,
                SkillKind.MultiShot or SkillKind.Cone => 1,
                SkillKind.SelfBurst => e == Element.Earth ? 5 : 4,
                SkillKind.Wall => e == Element.Earth ? 5 : 2,
                SkillKind.Leap => 2,
                SkillKind.TargetArea => e == Element.Fire ? 3 : 2,
                _ => 6,
            };
        }

        /// <summary>Maç sonu: kazanınca zafer, kaybedince yenilgi animasyonu (yoksa büyü pozu / hiçbir şey).</summary>
        public void PlayEndPose(bool won)
        {
            if (dead) return;
            castPunch = 1f;
            if (fighter != null) VfxFactory.Aura(fighter.Element, transform, 3f, 1.1f);
            if (animator == null) return;
            if (won)
            {
                if (Has("Victory")) { animator.SetTrigger("Victory"); return; }
                if (Has("Cast")) animator.SetInteger("Cast", 3);
                animator.SetTrigger("Attack");
            }
            else if (Has("Defeat")) animator.SetTrigger("Defeat");
        }

        public void FlashHit(bool heavy = false)
        {
            hitFlash = heavy ? 1.4f : 1f;
            if (animator == null) { castPunch = heavy ? -1.5f : -0.6f; return; } // basit modelde geriye sarsılma
            if (heavy && Has("HitHeavy")) animator.SetTrigger("HitHeavy");
            else animator.SetTrigger("Hit");
        }
        public void SetShield(bool on) { if (shield != null) shield.gameObject.SetActive(on); }

        public void SetStunned(bool on)
        {
            if (on && stunFx == null)
            {
                var ps = new GameObject("StunFx").AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.transform.SetParent(transform, false);
                ps.transform.localPosition = new Vector3(0, 2.4f, 0);
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = VfxFactory.ParticleMaterial(true);
                var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.startLifetime = 0.6f; m.startSpeed = 0f; m.startSize = 0.2f; m.startColor = new Color(3f, 2.6f, 0.6f);
                var em = ps.emission; em.rateOverTime = 15;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.radiusThickness = 0f; sh.rotation = new Vector3(90, 0, 0);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(5f);
                ps.Play();
                stunFx = ps.gameObject;
            }
            else if (!on && stunFx != null) { Destroy(stunFx); stunFx = null; }
        }

        public void SetDead(bool d)
        {
            if (fighter != null && d != dead)
            {
                Vector3 p = transform.position;
                if (d)
                {
                    // Elemente göre ölüm efekti: ateş kıvılcım patlaması, su sıçraması, toprak parçalanması, rüzgarla dağılma
                    VfxFactory.Burst(fighter.Element, p + Vector3.up * 1f, 2f, big: true);
                    VfxFactory.GroundMark(fighter.Element, p, 1.3f);
                }
                else
                    VfxFactory.Pillar(fighter.Element, p, 0.9f, 0.5f); // element enerjisiyle yeniden doğma
            }
            dead = d;
            if (animator != null) animator.SetBool("Dead", d);
            deadT = 0f;
            if (!d && model != null) model.localRotation = Quaternion.identity;
            if (d) { SetShield(false); SetStunned(false); }
        }

        void Update()
        {
            if (model == null) return;
            float dt = Time.deltaTime;
            TickAura(dt);

            // Rakibin kafasındaki can barı: kameraya dönük
            if (hpBar != null && fighter != null)
            {
                var cam = Camera.main;
                if (cam != null) hpBar.rotation = cam.transform.rotation;
                float k = fighter.Health / fighter.MaxHealth;
                if (!Mathf.Approximately(k, lastHp)) { lastHp = k; hpFill.localScale = new Vector3(Mathf.Max(0.001f, k), 1, 1); }
                hpBar.gameObject.SetActive(!dead && !HideOverhead && !(fighter.InFog && fighter.Team != 0)); // sisteki rakibin can barı görünmez
            }

            if (animator != null && facingCheckFrames > 0 && --facingCheckFrames == 0) FixModelFacing();

            if (animator != null)
            {
                // Gerçek modelde animasyonlar işi yapar; sadece vurulma parlaması ve öne eğilme kalsın
                castPunch = Mathf.MoveTowards(castPunch, 0f, dt * 5f);
                return;
            }

            if (dead)
            {
                deadT = Mathf.Min(1f, deadT + dt * 3f);
                model.localRotation = Quaternion.Euler(-85f * deadT, 0, 0);
                model.localPosition = Vector3.zero;
                return;
            }

            // Koşarken hafif zıplama, yetenek atınca öne eğilme
            runPhase += dt * (running ? 14f : 3f);
            float bob = running ? Mathf.Abs(Mathf.Sin(runPhase)) * 0.12f : Mathf.Sin(runPhase) * 0.03f;
            castPunch = Mathf.MoveTowards(castPunch, 0f, dt * 5f);
            model.localPosition = new Vector3(0, bob, castPunch * 0.15f);
            model.localRotation = Quaternion.Euler(castPunch * 12f + (running ? 8f : 0f), 0, 0);

            // Vurulunca kısa beyaz parlama
            if (hitFlash > 0f)
            {
                hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 6f);
                foreach (var r in renderers)
                {
                    if (r == null || r is ParticleSystemRenderer) continue;
                    if (hitFlash <= 0f) { r.SetPropertyBlock(null); continue; } // orijinal malzemeye dön
                    mpb.Clear();
                    mpb.SetColor("_EmissionColor", Color.white * hitFlash * 2f);
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
