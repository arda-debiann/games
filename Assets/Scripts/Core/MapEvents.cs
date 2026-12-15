using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Harita olayları. Raunt sırasında ~20 sn'de bir, aynı anda tek olay.
    /// Hepsinde 3 sn önce uyarı (yerde halka + ekranda yazı + ses), olay en fazla 5 sn sürer.
    /// Adil olsun diye olaylar arenanın merkezine göre ayna simetrik iki noktada birden olur.
    /// Vadi: yıldırım, taş sütunlar, güçlü rüzgar. Volkan: lav püskürmesi, düşen kayalar, geçici lav alanları.
    /// </summary>
    public class MapEvents : MonoBehaviour
    {
        public const float WarnTime = 3f;

        struct Danger { public Vector3 c; public float r, until; }
        static readonly List<Danger> dangers = new List<Danger>();

        /// <summary>Hud'a uyarı yazısı (başlık, renk).</summary>
        public static event System.Action<string, Color> Warning;

        float timer;
        bool running;
        int lastKind = -1;
        Coroutine current;

        public static MapEvents Create()
        {
            var go = new GameObject("MapEvents");
            return go.AddComponent<MapEvents>();
        }

        /// <summary>Raunt başında çağrılır.</summary>
        public void Begin()
        {
            StopEvents();
            running = true;
            timer = Random.Range(18f, 24f);
        }

        /// <summary>Raunt bitince / maçtan çıkınca.</summary>
        public void StopEvents()
        {
            running = false;
            if (current != null) StopCoroutine(current);
            current = null;
            StopAllCoroutines();
            dangers.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        }

        /// <summary>Botlar için: bu nokta yakında tehlikeli olacak / şu an tehlikeli mi?</summary>
        public static bool IsDangerous(Vector3 p, out Vector3 center, out float radius)
        {
            float now = Time.time;
            for (int i = dangers.Count - 1; i >= 0; i--)
            {
                var d = dangers[i];
                if (d.until < now) { dangers.RemoveAt(i); continue; }
                Vector3 diff = p - d.c; diff.y = 0;
                if (diff.sqrMagnitude < (d.r + 1f) * (d.r + 1f)) { center = d.c; radius = d.r; return true; }
            }
            center = Vector3.zero; radius = 0f;
            return false;
        }

        static void AddDanger(Vector3 c, float r, float seconds) => dangers.Add(new Danger { c = c, r = r, until = Time.time + seconds });

        void Update()
        {
            if (!running || current != null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            int kind;
            do kind = Random.Range(0, 3); while (kind == lastKind);
            lastKind = kind;
            bool volcano = ArenaBuilder.BuiltTheme == ArenaTheme.Volcano;
            current = StartCoroutine(Run(volcano, kind));
        }

        IEnumerator Run(bool volcano, int kind)
        {
            IEnumerator e;
            if (volcano)
                e = kind switch { 0 => LavaEruption(), 1 => FallingRocks(), _ => LavaZones() };
            else
                e = kind switch { 0 => Lightning(), 1 => StonePillars(), _ => StrongWind() };
            yield return e;
            current = null;
            timer = Random.Range(17f, 24f);
        }

        // ---------- Yardımcılar ----------

        /// <summary>Arenada rastgele bir nokta ve merkeze göre aynası (iki takıma eşit).</summary>
        static void MirroredPair(float minR, float maxR, out Vector3 a, out Vector3 b)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float d = Random.Range(minR, maxR);
            a = new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
            b = -a;
            a.y = SkillExecutor.GroundHeight(a);
            b.y = SkillExecutor.GroundHeight(b);
        }

        void Warn(string title, Color c, Vector3[] spots, float r)
        {
            Warning?.Invoke(title, c);
            Sfx.Play2D("warning", 0.55f);
            foreach (var p in spots)
            {
                var tg = VfxFactory.Telegraph(ElementFor(title), p, r, WarnTime + 0.2f);
                if (tg != null) { tg.transform.SetParent(transform, true); Destroy(tg, WarnTime + 0.2f); }
                AddDanger(p, r, WarnTime + 1.2f);
            }
        }

        static Element ElementFor(string title) =>
            title.Contains("RÜZGAR") ? Element.Air : title.Contains("YILDIRIM") ? Element.Air :
            title.Contains("LAV") ? Element.Fire : Element.Earth;

        static void HitIn(Vector3 c, float r, float dmg, StatusKind status = StatusKind.None, float dur = 0f, float power = 0f)
        {
            foreach (var f in Fighter.All.ToArray())
            {
                if (f.IsDead) continue;
                Vector3 d = f.transform.position - c; d.y = 0;
                if (d.sqrMagnitude > (r + 0.3f) * (r + 0.3f)) continue;
                f.TakeHit(dmg, null);
                if (status != StatusKind.None) f.ApplyStatus(status, dur, power, c, null);
            }
        }

        // ---------- RÜZGARLI VADİ ----------

        /// <summary>Yıldırım: 2 çift (4 nokta) yere yıldırım düşer. 120 hasar + kısa sersemletme.</summary>
        IEnumerator Lightning()
        {
            const float r = 2.6f;
            MirroredPair(4f, 14f, out var a, out var b);
            MirroredPair(8f, 22f, out var c, out var d);
            var spots = new[] { a, b, c, d };
            Warn("YILDIRIM FIRTINASI!", new Color(0.75f, 0.85f, 1f), spots, r);
            yield return new WaitForSeconds(WarnTime);
            foreach (var p in spots)
            {
                Bolt(p);
                HitIn(p, r, 120f, StatusKind.Stun, 0.5f, 0f);
                yield return new WaitForSeconds(0.12f);
            }
            Sfx.Play2D("thunder", 0.8f);
            CameraShake.Shake(0.3f, 0.3f);
            yield return new WaitForSeconds(1f);
        }

        void Bolt(Vector3 p)
        {
            var go = new GameObject("Bolt");
            go.transform.SetParent(transform, false);
            go.transform.position = p;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = VfxFactory.ParticleMaterial(true);
            lr.widthMultiplier = 0.35f;
            lr.startColor = lr.endColor = new Color(2.2f, 2.4f, 3f, 1f);
            const int n = 9;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)(n - 1);
                Vector3 jitter = i == 0 || i == n - 1 ? Vector3.zero : new Vector3(Random.Range(-0.9f, 0.9f), 0, Random.Range(-0.9f, 0.9f));
                lr.SetPosition(i, p + Vector3.up * (26f * (1f - k)) + jitter);
            }
            Destroy(go, 0.18f);
            VfxFactory.Burst(Element.Air, p + Vector3.up * 0.2f, 2.2f, big: true);
            VfxFactory.GroundMark(Element.Fire, p, 1.4f);
            VfxFactory.FlashLight(Element.Air, p + Vector3.up * 3f, 14f, 0.25f);
        }

        /// <summary>Taş sütunlar: 3 çift noktada yerden sütun fırlar (değen havaya uçar), 5 sn siper olarak kalır.</summary>
        IEnumerator StonePillars()
        {
            const float r = 1.8f;
            var spots = new List<Vector3>();
            for (int i = 0; i < 3; i++)
            {
                MirroredPair(5f + i * 5f, 9f + i * 5f, out var a, out var b);
                spots.Add(a); spots.Add(b);
            }
            Warn("TAŞ SÜTUNLAR YÜKSELİYOR!", new Color(0.85f, 0.7f, 0.45f), spots.ToArray(), r);
            Sfx.Play2D("rumble", 0.6f);
            CameraShake.Shake(WarnTime, 0.05f);
            yield return new WaitForSeconds(WarnTime);
            var mat = Mats.Textured("rock", new Color(0.42f, 0.36f, 0.3f), 1f, 0.15f);
            var root = new GameObject("EventPillars");
            root.transform.SetParent(transform, false);
            int v = 0;
            foreach (var p in spots)
            {
                var rock = RockMesh.Spawn(root.transform, p, new Vector3(1.8f, 3.4f, 1.8f), mat, 11 + v++);
                rock.AddComponent<RiseFromGround>().Setup(3.4f, 0.2f, 5f);
                VfxFactory.Burst(Element.Earth, p + Vector3.up * 0.2f, 1.6f, big: false);
                HitIn(p, r, 80f, StatusKind.Knockup, 0f, 8f);
            }
            Sfx.Play2D("rock_hit", 0.7f);
            CameraShake.Shake(0.35f, 0.35f);
            yield return new WaitForSeconds(5f);
            Destroy(root, 1f);
        }

        /// <summary>Güçlü rüzgar: 5 sn boyunca herkes aynı yöne itilir (hasar yok). Uçurum yok, sadece konum bozar.</summary>
        IEnumerator StrongWind()
        {
            float ang = Random.Range(0f, 360f);
            Vector3 dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
            Warning?.Invoke("GÜÇLÜ RÜZGAR GELİYOR!", new Color(0.8f, 1f, 0.85f));
            Sfx.Play2D("warning", 0.5f);
            // Rüzgarın geleceği yönü gösteren çizgiler
            var streaks = Streaks(dir, WarnTime + 5f);
            yield return new WaitForSeconds(WarnTime);
            Sfx.Play2D("wind_hit", 0.8f);
            float t = 0f;
            while (t < 5f)
            {
                foreach (var f in Fighter.All)
                    if (!f.IsDead) f.Push(dir, 1.1f);
                t += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            if (streaks != null) VfxFactory.DetachAndFade(streaks);
        }

        GameObject Streaks(Vector3 dir, float life)
        {
            var ps = VfxFactory.Make("WindStreaks", Vector3.up * 2f - dir * 30f, transform, additive: true);
            ps.transform.rotation = Quaternion.LookRotation(dir);
            var m = ps.main;
            m.loop = true; m.duration = life;
            m.startLifetime = 2.2f; m.startSpeed = new ParticleSystem.MinMaxCurve(24f, 34f);
            m.startSize3D = true;
            m.startSizeX = 0.08f; m.startSizeY = 0.08f; m.startSizeZ = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            m.startColor = new Color(1f, 1f, 1f, 0.35f);
            var em = ps.emission; em.rateOverTime = VfxFactory.N(70);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 6f, 1f);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch; rend.velocityScale = 0.12f; rend.lengthScale = 2f;
            ps.Play();
            Destroy(ps.gameObject, life + 2.5f);
            return ps.gameObject;
        }

        // ---------- VOLKAN KALDERASI ----------

        /// <summary>Lav püskürmesi: bir çift noktadan lav fışkırır: 150 hasar + yanma.</summary>
        IEnumerator LavaEruption()
        {
            const float r = 3.2f;
            MirroredPair(5f, 16f, out var a, out var b);
            var spots = new[] { a, b };
            Warn("LAV PÜSKÜRMESİ!", new Color(1f, 0.45f, 0.1f), spots, r);
            Sfx.Play2D("rumble", 0.7f);
            CameraShake.Shake(WarnTime, 0.06f);
            yield return new WaitForSeconds(WarnTime);
            foreach (var p in spots)
            {
                VfxFactory.Pillar(Element.Fire, p, r, 1.2f);
                VfxFactory.Burst(Element.Fire, p + Vector3.up * 0.3f, r, big: true);
                VfxFactory.GroundMark(Element.Fire, p, r);
                HitIn(p, r, 150f, StatusKind.Burn, 2f, 10f);
            }
            Sfx.Play2D("explosion", 0.8f);
            CameraShake.Shake(0.4f, 0.4f);
            yield return new WaitForSeconds(1.5f);
        }

        /// <summary>Düşen kayalar: 3 çift noktaya gökten kaya düşer: 100 hasar + kısa sersemletme.</summary>
        IEnumerator FallingRocks()
        {
            const float r = 2f;
            var spots = new List<Vector3>();
            for (int i = 0; i < 3; i++)
            {
                MirroredPair(3f + i * 6f, 8f + i * 6f, out var a, out var b);
                spots.Add(a); spots.Add(b);
            }
            Warn("KAYALAR DÜŞÜYOR!", new Color(0.9f, 0.6f, 0.35f), spots.ToArray(), r);
            yield return new WaitForSeconds(WarnTime - 0.8f);
            foreach (var p in spots) VfxFactory.FallingMeteor(Element.Earth, p, 0.8f);
            yield return new WaitForSeconds(0.8f);
            foreach (var p in spots)
            {
                VfxFactory.Burst(Element.Earth, p + Vector3.up * 0.2f, 2f, big: true);
                VfxFactory.GroundMark(Element.Earth, p, 1.6f);
                HitIn(p, r, 100f, StatusKind.Stun, 0.6f, 0f);
            }
            Sfx.Play2D("rock_hit", 0.8f);
            CameraShake.Shake(0.35f, 0.4f);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Geçici lav alanları: bir çift lav gölü açılır, 5 sn içinde duran yanar (0.5 sn'de 25).</summary>
        IEnumerator LavaZones()
        {
            const float r = 3.5f, life = 5f;
            MirroredPair(6f, 16f, out var a, out var b);
            var spots = new[] { a, b };
            Warn("LAV ALANLARI AÇILIYOR!", new Color(1f, 0.35f, 0.05f), spots, r);
            yield return new WaitForSeconds(WarnTime);
            foreach (var p in spots)
            {
                var fl = VfxFactory.GroundFlames(p, r, life);
                if (fl != null) fl.transform.SetParent(transform, true);
                AddDanger(p, r, life);
                VfxFactory.GroundMark(Element.Fire, p, r);
            }
            Sfx.Play2D("explosion", 0.5f);
            float t = 0f;
            while (t < life)
            {
                foreach (var p in spots) HitIn(p, r, 25f);
                t += 0.5f;
                yield return new WaitForSeconds(0.5f);
            }
        }
    }
}
