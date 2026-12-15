using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    public enum ComboKind { Firestorm, Mud, LavaCracks, Fog }

    /// <summary>
    /// ELEMENT KOMBİNASYONLARI. Alan etkili yetenekler yere bir "element izi" bırakır (birkaç saniye).
    /// Başka bir elementin yeteneği o izin üstüne düşerse kombinasyon oluşur:
    ///   Ateş + Rüzgar  = ATEŞ FIRTINASI: ateşin alanı %20 genişler, içi yanar
    ///   Su + Toprak    = ÇAMUR: 4 sn, içindeki rakipler %30 yavaşlar
    ///   Ateş + Toprak  = LAV ÇATLAKLARI: 4 sn, saniyede 40 hasar (can 1000 olduğu için 8 x 5)
    ///   Su + Rüzgar    = SİS: 4 sn, içindekiler uzaktan görünmez (isim/can barı gizli, botlar hedef alamaz)
    /// Kombinasyon, ikinci yeteneği kullananın takımı adına çalışır.
    /// </summary>
    public static class ElementCombos
    {
        struct Mark
        {
            public Element element;
            public Vector3 pos;
            public float radius, until;
        }

        static readonly List<Mark> marks = new List<Mark>(64);
        static float lastComboTime = -99f;

        /// <summary>(tetikleyen, tür, konum)</summary>
        public static event Action<Fighter, ComboKind, Vector3> Triggered;

        public static string Title(ComboKind k) => k switch
        {
            ComboKind.Firestorm => "ATEŞ FIRTINASI",
            ComboKind.Mud => "ÇAMUR",
            ComboKind.LavaCracks => "LAV ÇATLAKLARI",
            _ => "SİS",
        };

        public static string Recipe(ComboKind k) => k switch
        {
            ComboKind.Firestorm => "Ateş + Rüzgar",
            ComboKind.Mud => "Su + Toprak",
            ComboKind.LavaCracks => "Ateş + Toprak",
            _ => "Su + Rüzgar",
        };

        public static Color ColorOf(ComboKind k) => k switch
        {
            ComboKind.Firestorm => new Color(1f, 0.55f, 0.15f),
            ComboKind.Mud => new Color(0.6f, 0.42f, 0.25f),
            ComboKind.LavaCracks => new Color(1f, 0.3f, 0.1f),
            _ => new Color(0.75f, 0.85f, 0.95f),
        };

        static bool KindOf(Element a, Element b, out ComboKind kind)
        {
            kind = ComboKind.Fog;
            bool Has(Element x) => a == x || b == x;
            if (Has(Element.Fire) && Has(Element.Air)) { kind = ComboKind.Firestorm; return true; }
            if (Has(Element.Water) && Has(Element.Earth)) { kind = ComboKind.Mud; return true; }
            if (Has(Element.Fire) && Has(Element.Earth)) { kind = ComboKind.LavaCracks; return true; }
            if (Has(Element.Water) && Has(Element.Air)) { kind = ComboKind.Fog; return true; }
            return false;
        }

        public static void Clear()
        {
            marks.Clear();
            ComboZone.ReleaseAll();
            lastComboTime = -99f;
        }

        /// <summary>Bir yetenek yere/alana değdiğinde çağrılır.</summary>
        public static void Register(Fighter owner, Element element, Vector3 pos, float radius, float life = 3f)
        {
            if (owner == null) return;
            float now = Time.time;
            for (int i = marks.Count - 1; i >= 0; i--) if (marks[i].until < now) marks.RemoveAt(i);

            // Kombinasyon var mı? (çok sık olmasın: genel 1 sn bekleme + aynı yerde zaten bölge varsa yok)
            if (now - lastComboTime > 1f)
            {
                for (int i = marks.Count - 1; i >= 0; i--)
                {
                    var m = marks[i];
                    if (m.element == element || !KindOf(m.element, element, out var kind)) continue;
                    Vector3 d = m.pos - pos; d.y = 0f;
                    if (d.magnitude > m.radius + radius) continue;

                    Vector3 at; float r;
                    if (kind == ComboKind.Firestorm)
                    {
                        // Ateşin etki alanı %20 genişler
                        bool newIsFire = element == Element.Fire;
                        at = newIsFire ? pos : m.pos;
                        r = (newIsFire ? radius : m.radius) * 1.2f;
                    }
                    else
                    {
                        at = (m.pos + pos) * 0.5f;
                        r = Mathf.Max(m.radius, radius);
                    }
                    r = Mathf.Clamp(r, 2.2f, 7f);
                    if (ComboZone.ActiveNear(at, 3f)) continue;

                    marks.RemoveAt(i);
                    lastComboTime = now;
                    Fire(owner, kind, at, r);
                    return;
                }
            }

            // Aynı elementin yakın izi varsa yenile (ateş izi gibi sık çağrılar listeyi şişirmesin)
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                if (m.element != element) continue;
                Vector3 d = m.pos - pos; d.y = 0f;
                if (d.sqrMagnitude > 2.25f) continue;
                m.until = Mathf.Max(m.until, now + life);
                m.radius = Mathf.Max(m.radius, radius);
                marks[i] = m;
                return;
            }
            if (marks.Count >= 48) marks.RemoveAt(0);
            marks.Add(new Mark { element = element, pos = pos, radius = radius, until = now + life });
        }

        static void Fire(Fighter owner, ComboKind kind, Vector3 at, float r)
        {
            at.y = SkillExecutor.GroundHeight(at);
            owner.CombosTriggered++;
            owner.Score += 5f;
            ComboZone.Spawn(kind, owner, at, r, kind == ComboKind.Firestorm ? 3.5f : 4f);

            // Patlama: iki elementin efekti birden + ışık + ses
            Element a = kind == ComboKind.Mud ? Element.Water : kind == ComboKind.Fog ? Element.Water : Element.Fire;
            Element b = kind == ComboKind.Firestorm ? Element.Air : kind == ComboKind.Fog ? Element.Air : Element.Earth;
            VfxFactory.Burst(a, at + Vector3.up * 0.3f, r * 0.8f, big: true);
            VfxFactory.Burst(b, at + Vector3.up * 0.3f, r * 0.6f, big: VfxFactory.Density >= 1f);
            CameraShake.Shake(0.2f, 0.25f);
            Sfx.Play("combo", at + Vector3.up, 0.8f, 0.03f);
            Triggered?.Invoke(owner, kind, at);
        }
    }

    /// <summary>
    /// Kombinasyonun yerde kalan bölgesi. Havuzdan (pool) alınır ve geri verilir: her seferinde yeni obje yaratılmaz.
    /// </summary>
    public class ComboZone : MonoBehaviour
    {
        static readonly Stack<ComboZone> free = new Stack<ComboZone>();
        static readonly List<ComboZone> active = new List<ComboZone>();
        static readonly Dictionary<ComboKind, Material> discMats = new Dictionary<ComboKind, Material>();

        ComboKind kind;
        int team;
        Fighter owner;
        float radius, timeLeft, tick;
        ParticleSystem ps;
        Transform disc;

        public static bool ActiveNear(Vector3 p, float dist)
        {
            foreach (var z in active)
            {
                Vector3 d = z.transform.position - p; d.y = 0f;
                if (d.magnitude < dist + z.radius * 0.5f) return true;
            }
            return false;
        }

        /// <summary>Botlar için: bu nokta rakip takımın zararlı bir bölgesinin içinde mi?</summary>
        public static bool Harmful(Vector3 p, int myTeam, out Vector3 center, out float radius)
        {
            foreach (var z in active)
            {
                if (z.team == myTeam || z.kind == ComboKind.Fog) continue;
                Vector3 d = p - z.transform.position; d.y = 0f;
                if (d.magnitude < z.radius + 1.5f) { center = z.transform.position; radius = z.radius; return true; }
            }
            center = Vector3.zero; radius = 0f;
            return false;
        }

        public static void Spawn(ComboKind kind, Fighter owner, Vector3 pos, float radius, float duration)
        {
            ComboZone z = free.Count > 0 ? free.Pop() : Create();
            if (z == null) z = Create();
            z.kind = kind; z.owner = owner; z.team = owner.Team;
            z.radius = radius; z.timeLeft = duration; z.tick = 0f;
            z.transform.position = pos + Vector3.up * 0.04f;
            z.gameObject.SetActive(true);
            z.Configure();
            active.Add(z);
        }

        public static void ReleaseAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) if (active[i] != null) active[i].Release();
            active.Clear();
        }

        static ComboZone Create()
        {
            var go = new GameObject("ComboZone");
            var z = go.AddComponent<ComboZone>();
            var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(d.GetComponent<Collider>());
            d.name = "Disc";
            d.transform.SetParent(go.transform, false);
            d.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            z.disc = d.transform;
            z.ps = VfxFactory.Make("ComboFx", go.transform.position, go.transform, additive: true);
            var main = z.ps.main; main.simulationSpace = ParticleSystemSimulationSpace.Local;
            go.SetActive(false);
            return z;
        }

        static Material DiscMat(ComboKind k)
        {
            if (discMats.TryGetValue(k, out var m) && m != null) return m;
            var c = ElementCombos.ColorOf(k);
            m = Mats.Transparent(new Color(c.r, c.g, c.b, k == ComboKind.Fog ? 0.18f : 0.32f));
            discMats[k] = m;
            return m;
        }

        void Configure()
        {
            disc.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            disc.GetComponent<Renderer>().sharedMaterial = DiscMat(kind);

            bool additive = kind == ComboKind.Firestorm || kind == ComboKind.LavaCracks;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = VfxFactory.ParticleMaterial(additive);
            var m = ps.main;
            m.loop = true; m.duration = 1f;
            var em = ps.emission;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.9f; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = false;
            switch (kind)
            {
                case ComboKind.Firestorm:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.85f, 0.35f));
                    m.gravityModifier = -0.3f;
                    em.rateOverTime = VfxFactory.N(22f * radius);
                    vel.enabled = true; vel.orbitalY = new ParticleSystem.MinMaxCurve(2.5f); // dönen alev
                    break;
                case ComboKind.Mud:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.24f, 0.13f, 0.9f), new Color(0.5f, 0.36f, 0.2f, 0.9f));
                    m.gravityModifier = 0.6f;
                    em.rateOverTime = VfxFactory.N(10f * radius);
                    break;
                case ComboKind.LavaCracks:
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.25f, 0.05f), new Color(1f, 0.6f, 0.15f));
                    m.gravityModifier = -0.1f;
                    em.rateOverTime = VfxFactory.N(16f * radius);
                    break;
                default: // Sis
                    m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                    m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.9f, 0.95f, 0.55f), new Color(0.7f, 0.78f, 0.86f, 0.45f));
                    m.gravityModifier = -0.02f;
                    em.rateOverTime = VfxFactory.N(4.5f * radius);
                    sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = radius * 0.8f; sh.rotation = Vector3.zero;
                    break;
            }
            m.maxParticles = Mathf.Max(20, VfxFactory.N(kind == ComboKind.Fog ? 60 : 140));
            VfxFactory.ColorOverLife(ps, Color.white, new Color(1, 1, 1, 0f));
            ps.Play();
            if (kind == ComboKind.Fog) ps.Simulate(1.5f, true, false, true); // sis hemen dolsun
            if (kind == ComboKind.Fog) ps.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            timeLeft -= dt;
            // Son yarım saniyede sönerek kaybolsun
            if (timeLeft < 0.6f) { var em = ps.emission; em.enabled = false; }
            if (timeLeft <= -0.6f) { Release(); return; }
            if (timeLeft <= 0f) return;

            tick -= dt;
            if (tick > 0f) return;
            tick = 0.5f;
            Vector3 c = transform.position;
            var all = Fighter.All;
            for (int i = 0; i < all.Count; i++)
            {
                var f = all[i];
                if (f == null || f.IsDead) continue;
                Vector3 d = f.transform.position - c; d.y = 0f;
                if (d.magnitude > radius + 0.3f) continue;
                if (kind == ComboKind.Fog) { f.FogTimer = 0.7f; continue; }  // sis herkesi saklar
                if (f.Team == team) continue;
                var attacker = owner != null ? owner : null;
                switch (kind)
                {
                    case ComboKind.Firestorm: f.TakeHit(15f, attacker); break;   // saniyede 30
                    case ComboKind.LavaCracks: f.TakeHit(20f, attacker); break;  // saniyede 40
                    case ComboKind.Mud: f.ApplyStatus(StatusKind.Slow, 0.65f, 0.7f, c, attacker); break; // %30 yavaş
                }
            }
        }

        void Release()
        {
            var em = ps.emission; em.enabled = true;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
            active.Remove(this);
            if (!free.Contains(this)) free.Push(this);
        }
    }
}
