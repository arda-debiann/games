using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Her elementin özel ultisi. Ult barı 100 dolunca kullanılır (Fighter.UltCharge).
    /// Hepsinde önce yerde uyarı (telegraph) çıkar: rakip kaçabilsin diye (counter'lanabilir).
    /// </summary>
    public static class Ultimates
    {
        public static event System.Action<Fighter, SkillDef> UltCast;

        public static void Execute(Fighter caster, SkillDef s)
        {
            Element el = caster.Element;
            Vector3 origin = caster.transform.position;
            VfxFactory.Aura(el, caster.transform, 1.2f, 1.6f);
            VfxFactory.Burst(el, origin + Vector3.up * 0.2f, 2.5f, big: true);
            VfxFactory.FlashLight(el, origin + Vector3.up * 2f, 10f, 0.6f);
            Sfx.Play("ult", origin, 1f, 0.02f);
            CameraShake.Shake(0.2f, 0.2f);
            UltCast?.Invoke(caster, s);

            switch (el)
            {
                case Element.Fire:  caster.StartCoroutine(MeteorRain(caster, s, TargetPoint(caster, s))); break;
                case Element.Water: caster.StartCoroutine(GreatWave(caster, s)); break;
                case Element.Earth: caster.StartCoroutine(EarthAwakening(caster, s, TargetPoint(caster, s))); break;
                default:            caster.StartCoroutine(GreatTornado(caster, s, TargetPoint(caster, s))); break;
            }
        }

        static Vector3 TargetPoint(Fighter caster, SkillDef s)
        {
            Vector3 origin = caster.transform.position;
            Vector3 pos = caster.AimPoint;
            Vector3 flat = pos - origin; flat.y = 0;
            if (flat.magnitude > s.Range) pos = origin + flat.normalized * s.Range;
            if (flat.magnitude < 1f) pos = origin + caster.Facing * Mathf.Min(6f, s.Range);
            pos.y = SkillExecutor.GroundHeight(pos);
            return pos;
        }

        static void Ring(GameObject ring, float life) { if (ring != null) Object.Destroy(ring, life); }

        static bool InRadius(Fighter f, Vector3 c, float r)
        {
            Vector3 d = f.transform.position - c; d.y = 0;
            return d.sqrMagnitude <= (r + 0.4f) * (r + 0.4f);
        }

        // ---------- ATEŞ: Meteor Yağmuru ----------
        // 8 m alan, 1.2 sn uyarı, ardından 3 dalga meteor (her dalga 1/3 hasar) => toplam 60 (x5 = 300)
        static IEnumerator MeteorRain(Fighter caster, SkillDef s, Vector3 c)
        {
            float delay = Mathf.Max(0.8f, s.Delay);
            Ring(VfxFactory.Telegraph(Element.Fire, c, s.Radius, delay + 1.1f), delay + 1.1f);
            Sfx.Play("warning", c, 0.8f, 0f);
            // ilk meteorlar uyarı biterken yere varsın
            int perWave = VfxFactory.Density < 1f ? 2 : 4;
            const int waves = 3;
            float fall = 0.7f;
            yield return new WaitForSeconds(Mathf.Max(0f, delay - fall));
            for (int w = 0; w < waves; w++)
            {
                var points = new List<Vector3>();
                for (int i = 0; i < perWave; i++)
                {
                    Vector2 r = Random.insideUnitCircle * (s.Radius * 0.75f);
                    Vector3 p = c + new Vector3(r.x, 0, r.y);
                    p.y = SkillExecutor.GroundHeight(p);
                    points.Add(p);
                    VfxFactory.FallingMeteor(Element.Fire, p, fall);
                }
                yield return new WaitForSeconds(fall);
                if (caster == null) yield break;
                foreach (var p in points)
                {
                    VfxFactory.Burst(Element.Fire, p + Vector3.up * 0.2f, 2.2f, big: true);
                    VfxFactory.GroundMark(Element.Fire, p, 1.6f);
                }
                Sfx.Play("explosion", c, 1f);
                CameraShake.Shake(0.3f, 0.35f);
                foreach (var f in Fighter.All.ToArray())
                {
                    if (f.Team == caster.Team || f.IsDead || !InRadius(f, c, s.Radius)) continue;
                    f.TakeHit(s.Damage / waves, caster);
                }
                if (w == waves - 1)
                {
                    GroundHazards.FireZone(caster, c, s.Radius * 0.45f, 3f, 8f);
                    ElementCombos.Register(caster, Element.Fire, c, s.Radius, 3f);
                }
                yield return new WaitForSeconds(0.38f);
            }
        }

        // ---------- SU: Dev Dalga ----------
        // Önüne 16 m ilerleyen dev dalga; değdiği rakibe 40 (x5=200) hasar + 2 sn yavaşlatma + itme,
        // değdiği takım arkadaşını biraz iyileştirir. Kenara kaçarak veya zıplayarak kaçılabilir (7 m genişlik).
        static IEnumerator GreatWave(Fighter caster, SkillDef s)
        {
            Vector3 origin = caster.transform.position;
            Vector3 dir = caster.Facing; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            float length = s.Radius, halfWidth = 3.5f, travel = 0.8f;
            var hit = new HashSet<Fighter>();
            Sfx.Play("splash", origin, 1f);
            float t = 0f, nextFx = 0f;
            while (t < travel)
            {
                t += Time.deltaTime;
                float front = Mathf.Lerp(1f, length, t / travel);
                if (t >= nextFx)
                {
                    nextFx += 0.12f;
                    Vector3 fp = origin + dir * front;
                    fp.y = SkillExecutor.GroundHeight(fp) + 0.3f;
                    VfxFactory.Wave(Element.Water, fp - dir * 1.5f, dir, 3f);
                    if (VfxFactory.Density >= 1f) VfxFactory.Burst(Element.Water, fp, 1.6f, big: false);
                }
                if (caster == null) yield break;
                foreach (var f in Fighter.All.ToArray())
                {
                    if (f.IsDead || f == caster || hit.Contains(f)) continue;
                    Vector3 to = f.transform.position - origin; to.y = 0;
                    float along = Vector3.Dot(to, dir);
                    if (along < -0.5f || along > front) continue;
                    if (Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, dir))) > halfWidth) continue;
                    hit.Add(f);
                    if (f.Team == caster.Team)
                    {
                        f.Heal(100f, caster);
                        VfxFactory.Aura(Element.Water, f.transform, 1.2f, 1.2f);
                    }
                    else
                    {
                        f.TakeHit(s.Damage, caster);
                        f.ApplyStatus(StatusKind.Slow, s.Duration, Mathf.Clamp(s.Power, 0.3f, 0.9f), origin, caster);
                        f.Push(dir, 7f);
                        Sfx.Play("splash", f.transform.position, 0.7f);
                    }
                }
                yield return null;
            }
            ElementCombos.Register(caster, Element.Water, origin + dir * length * 0.6f, 4f, 3f);
            CameraShake.Shake(0.25f, 0.25f);
        }

        // ---------- TOPRAK: Yerin Uyanışı ----------
        // 0.8 sn uyarı, sonra alanın içinden kaya sütunlar fırlar: 50 (x5=250) hasar + havaya fırlatma.
        static IEnumerator EarthAwakening(Fighter caster, SkillDef s, Vector3 c)
        {
            Ring(VfxFactory.Telegraph(Element.Earth, c, s.Radius, s.Delay + 0.3f), s.Delay + 0.3f);
            Sfx.Play("rumble", c, 0.9f, 0f);
            CameraShake.Shake(s.Delay, 0.08f);
            yield return new WaitForSeconds(s.Delay);
            if (caster == null) yield break;

            var root = new GameObject("YerinUyanisi");
            root.transform.position = c;
            var mat = Mats.Textured("rock", new Color(0.42f, 0.36f, 0.3f), 1f, 0.15f);
            int ring = VfxFactory.Density < 1f ? 4 : 6;
            for (int i = -1; i < ring; i++)
            {
                Vector3 p = c;
                if (i >= 0)
                {
                    float a = i * Mathf.PI * 2f / ring + 0.3f;
                    p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * s.Radius * 0.65f;
                }
                p.y = SkillExecutor.GroundHeight(p);
                float h = i < 0 ? 3.6f : Random.Range(2.2f, 3.0f);
                var rock = RockMesh.Spawn(root.transform, p, new Vector3(1.3f, h, 1.3f), mat, i + 7, collider: i >= 0);
                rock.transform.rotation = Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
                rock.AddComponent<RiseFromGround>().Setup(h, 0.12f + (i + 1) * 0.02f, 3f);
                VfxFactory.Burst(Element.Earth, p + Vector3.up * 0.2f, 1.2f, big: false);
            }
            GroundHazards.SpikeRing(c, s.Radius, 1.6f);
            VfxFactory.Pillar(Element.Earth, c, s.Radius * 0.6f, 0.8f);
            VfxFactory.GroundMark(Element.Earth, c, s.Radius);
            Sfx.Play("rock_hit", c, 1f);
            Sfx.Play("explosion", c, 0.7f);
            CameraShake.Shake(0.45f, 0.5f);
            foreach (var f in Fighter.All.ToArray())
            {
                if (f.Team == caster.Team || f.IsDead || !InRadius(f, c, s.Radius)) continue;
                f.TakeHit(s.Damage, caster);
                f.ApplyStatus(StatusKind.Knockup, 0.6f, s.Power, c, caster);
            }
            ElementCombos.Register(caster, Element.Earth, c, s.Radius, 3.5f);
            Object.Destroy(root, 5f);
        }

        // ---------- HAVA: Büyük Kasırga ----------
        // 0.6 sn uyarı, 2.5 sn boyunca alandakileri merkeze çeker; 5 vuruşta toplam 35 (x5=175).
        // Kenardan koşarak / atılarak kaçılabilir.
        static IEnumerator GreatTornado(Fighter caster, SkillDef s, Vector3 c)
        {
            Ring(VfxFactory.Telegraph(Element.Air, c, s.Radius, s.Delay + 0.2f), s.Delay + 0.2f);
            Sfx.Play("warning", c, 0.7f, 0f);
            yield return new WaitForSeconds(s.Delay);
            if (caster == null) yield break;
            float dur = Mathf.Max(1f, s.Duration);
            VfxFactory.Tornado(Element.Air, c, s.Radius, dur);
            Sfx.Play("wind_hit", c, 1f);
            ElementCombos.Register(caster, Element.Air, c, s.Radius, dur + 1f);
            const int ticks = 5;
            float pullRadius = s.Radius * 1.5f;
            for (int k = 0; k < ticks; k++)
            {
                if (caster == null) yield break;
                foreach (var f in Fighter.All.ToArray())
                {
                    if (f.Team == caster.Team || f.IsDead || !InRadius(f, c, pullRadius)) continue;
                    f.ApplyStatus(StatusKind.Pull, 0f, s.Power * 0.6f, c, caster);
                    if (InRadius(f, c, s.Radius)) f.TakeHit(s.Damage / ticks, caster);
                }
                if (k % 2 == 0) Sfx.Play("wind_hit", c, 0.6f);
                yield return new WaitForSeconds(dur / ticks);
            }
        }
    }
}
