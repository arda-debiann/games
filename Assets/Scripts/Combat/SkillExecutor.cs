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
                    caster.Heal(s.Power);
                    VfxFactory.Aura(el, caster.transform, 1.5f, 1.4f);
                    VfxFactory.Burst(el, origin + Vector3.up * 0.1f, 2f, big: false);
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
