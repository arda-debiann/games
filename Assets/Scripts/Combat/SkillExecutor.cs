using UnityEngine;

namespace Oyun
{
    /// <summary>Yetenek türüne göre ne olacağını belirler. Yeni yetenek türü eklemek için buraya bir dal ekle.</summary>
    public static class SkillExecutor
    {
        public static void Execute(Fighter caster, SkillDef s, Fighter target)
        {
            Vector3 origin = caster.transform.position;
            Element el = caster.Element;
            // Ultiler kendi dosyasında (Ultimates.cs): her elementin özel ultisi
            if (s.IsUltimate) { Ultimates.Execute(caster, s); return; }

            switch (s.Kind)
            {
                case SkillKind.Projectile:
                {
                    Vector3 muzzle = caster.Muzzle;
                    Vector3 dir = caster.AimPoint - muzzle;
                    // Nişan noktası çok yakında veya arkadaysa düz ileri at
                    if (dir.sqrMagnitude < 1f || Vector3.Dot(dir, caster.Facing) < 0f) dir = caster.Facing;
                    Projectile.Launch(caster, s, muzzle, dir.normalized);
                    break;
                }

                case SkillKind.MultiShot:
                {
                    // Yelpaze: nişan yönünün etrafına eşit aralıklı mermiler
                    Vector3 muzzle = caster.Muzzle;
                    Vector3 dir = caster.AimPoint - muzzle;
                    if (dir.sqrMagnitude < 1f || Vector3.Dot(dir, caster.Facing) < 0f) dir = caster.Facing;
                    dir.Normalize();
                    int n = Mathf.Max(1, s.Count);
                    for (int i = 0; i < n; i++)
                    {
                        float angle = n == 1 ? 0f : Mathf.Lerp(-s.Spread * 0.5f, s.Spread * 0.5f, i / (float)(n - 1));
                        Projectile.Launch(caster, s, muzzle, Quaternion.AngleAxis(angle, Vector3.up) * dir);
                    }
                    break;
                }

                case SkillKind.Wall:
                {
                    // Nişan noktasına (menzil sınırlı) yerden duvar; duvar karaktere dönük, yana doğru uzanır
                    Vector3 pos = caster.AimPoint;
                    Vector3 flat = pos - origin; flat.y = 0;
                    // Bot rakibe nişan alır: duvarı rakibin üstüne değil, araya koysun
                    float dist = Mathf.Clamp(caster.IsLocal ? flat.magnitude : flat.magnitude * 0.5f, 3f, s.Range);
                    Vector3 dirW = flat.sqrMagnitude > 0.01f ? flat.normalized : caster.Facing;
                    pos = origin + dirW * dist;
                    pos.y = GroundHeight(pos);
                    GroundHazards.RockWall(pos, dirW, s.Radius, 2.8f, s.Duration);
                    ElementCombos.Register(caster, el, pos, 2.5f, 4f);
                    break;
                }

                case SkillKind.Leap:
                {
                    Vector3 pos = caster.AimPoint;
                    Vector3 flat = pos - origin; flat.y = 0;
                    if (flat.magnitude > s.Range) pos = origin + flat.normalized * s.Range;
                    if (flat.magnitude < 2f) pos = origin + caster.Facing * 4f;
                    pos.y = GroundHeight(pos);
                    VfxFactory.Burst(el, origin + Vector3.up * 0.1f, 1.2f, big: false);
                    caster.StartLeap(pos, s.Duration);
                    caster.StartCoroutine(LeapSlam(caster, s));
                    break;
                }

                case SkillKind.Hover:
                    caster.StartHover(s.Duration, s.Power);
                    VfxFactory.Burst(el, origin + Vector3.up * 0.1f, 2.5f, big: true);
                    VfxFactory.Aura(el, caster.transform, s.Duration, 1.2f);
                    break;

                case SkillKind.SelfBurst:
                    VfxFactory.Burst(el, origin + Vector3.up * 0.2f, s.Radius, big: true);
                    CameraShake.Shake(0.25f, 0.25f);
                    HitArea(caster, s, origin, s.Radius, origin);
                    if (el == Element.Fire) GroundHazards.FireZone(caster, origin, s.Radius * 0.8f, 3f, 12f); // yerde yanan halka kalır
                    if (el == Element.Earth) GroundHazards.SpikeRing(origin, s.Radius, 1.4f);                // yerden sivri kayalar fırlar
                    break;

                case SkillKind.TargetArea:
                {
                    // Nişangâhın gösterdiği yere düşer (menzil sınırı ile)
                    Vector3 pos = caster.AimPoint;
                    Vector3 flat = pos - origin; flat.y = 0;
                    if (flat.magnitude > s.Range) pos = origin + flat.normalized * s.Range;
                    pos.y = GroundHeight(pos);
                    DelayedArea.Spawn(caster, s, pos);
                    break;
                }

                case SkillKind.Cone:
                {
                    VfxFactory.Wave(el, origin + Vector3.up * 0.5f, caster.Facing, s.Radius);
                    ElementCombos.Register(caster, el, origin + caster.Facing * s.Radius * 0.5f, s.Radius * 0.6f);
                    foreach (var f in Fighter.All)
                    {
                        if (f.Team == caster.Team || f.IsDead) continue;
                        Vector3 to = f.transform.position - origin; to.y = 0;
                        if (to.magnitude > s.Radius) continue;
                        if (Vector3.Angle(caster.Facing, to) > 50f) continue;
                        f.TakeHit(s.Damage, caster);
                        f.Push(caster.Facing, s.Power);
                    }
                    break;
                }

                case SkillKind.Heal:
                    // Kendini ve yakındaki takım arkadaşlarını iyileştirir
                    foreach (var f in Fighter.All)
                    {
                        if (f.Team != caster.Team || f.IsDead) continue;
                        if (f != caster && (f.transform.position - origin).magnitude > Mathf.Max(1f, s.Radius)) continue;
                        f.Heal(s.Power, caster);
                        VfxFactory.Aura(el, f.transform, 1.5f, 1.4f);
                        var heal = VfxFactory.SpawnPrefab("Heal", f.transform.position, Quaternion.identity, f.transform, 3f);
                        if (heal == null) VfxFactory.Burst(el, f.transform.position + Vector3.up * 0.1f, 2f, big: false);
                    }
                    break;

                case SkillKind.Shield:
                    caster.StartShield(s.Duration, s.Power);
                    // Toprak: önüne yerden kaya duvar yükselir, mermileri keser
                    if (el == Element.Earth) GroundHazards.RockWall(origin + caster.Facing * 2.6f, caster.Facing, 4.5f, 2.6f, s.Duration + 1.5f);
                    VfxFactory.Burst(el, origin, 2.2f, big: false);
                    break;

                case SkillKind.Dash:
                    caster.StartDash(s.Speed, s.Duration);
                    VfxFactory.Trail(el, caster.transform, s.Duration + 0.2f);
                    // atılırken yanından geçtiği rakibe hafif hasar
                    caster.StartCoroutine(DashHits(caster, s));
                    if (el == Element.Fire) caster.StartCoroutine(FireTrail(caster, s.Duration + 0.1f)); // arkada yanan iz
                    break;
            }
        }

        /// <summary>Verilen noktanın altındaki zeminin yüksekliği (platform üstünde de doğru çalışsın diye).</summary>
        public static float GroundHeight(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 30f, p.z), Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponent<Fighter>() == null)
                return hit.point.y;
            return 0f;
        }

        static System.Collections.IEnumerator FireTrail(Fighter caster, float time)
        {
            float t = 0f;
            while (t < time && caster != null)
            {
                GroundHazards.FireZone(caster, caster.transform.position, 0.9f, 2.5f, 6f);
                yield return new WaitForSeconds(0.06f);
                t += 0.06f;
            }
        }

        static System.Collections.IEnumerator LeapSlam(Fighter caster, SkillDef s)
        {
            yield return new WaitForSeconds(s.Duration * 0.6f);
            float wait = 0f;
            while (caster != null && !caster.IsGrounded && wait < 1.5f) { wait += Time.deltaTime; yield return null; }
            if (caster == null || caster.IsDead) yield break;
            Vector3 p = caster.transform.position;
            VfxFactory.Burst(caster.Element, p + Vector3.up * 0.1f, s.Radius, big: true);
            GroundHazards.SpikeRing(p, s.Radius, 1.2f);
            CameraShake.Shake(0.35f, 0.45f);
            HitArea(caster, s, p, s.Radius, p);
        }

        static System.Collections.IEnumerator DashHits(Fighter caster, SkillDef s)
        {
            var hit = new System.Collections.Generic.HashSet<Fighter>();
            float t = 0f;
            while (t < s.Duration + 0.05f)
            {
                foreach (var f in Fighter.All)
                {
                    if (f.Team == caster.Team || f.IsDead || hit.Contains(f)) continue;
                    if ((f.transform.position - caster.transform.position).sqrMagnitude < (s.Radius + 0.5f) * (s.Radius + 0.5f))
                    {
                        hit.Add(f);
                        f.TakeHit(s.Damage, caster);
                    }
                }
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Bir alandaki tüm rakiplere hasar ve durum etkisi uygular.</summary>
        public static void HitArea(Fighter caster, SkillDef s, Vector3 center, float radius, Vector3 effectOrigin)
        {
            ElementCombos.Register(caster, caster.Element, center, radius);
            foreach (var f in Fighter.All)
            {
                if (f.Team == caster.Team || f.IsDead) continue;
                Vector3 d = f.transform.position - center; d.y = 0;
                if (d.magnitude > radius + 0.5f) continue;
                f.TakeHit(s.Damage, caster);
                if (s.Status != StatusKind.None) f.ApplyStatus(s.Status, s.Duration, s.Power, effectOrigin, caster);
            }
        }
    }
}
