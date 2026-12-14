using UnityEngine;

namespace Oyun
{
    /// <summary>Yetenek türüne göre ne olacağını belirler. Yeni yetenek türü eklemek için buraya bir dal ekle.</summary>
    public static class SkillExecutor
    {
        static readonly Vector3 CastHeight = new Vector3(0, 1.1f, 0);

        public static void Execute(Fighter caster, SkillDef s, Fighter target)
        {
            Vector3 origin = caster.transform.position;
            Element el = caster.Element;

            switch (s.Kind)
            {
                case SkillKind.Projectile:
                    Projectile.Launch(caster, s, origin + CastHeight + caster.Facing * 0.8f, caster.Facing);
                    break;

                case SkillKind.SelfBurst:
                    VfxFactory.Burst(el, origin + Vector3.up * 0.2f, s.Radius, big: true);
                    CameraShake.Shake(0.25f, 0.25f);
                    HitArea(caster, s, origin, s.Radius, origin);
                    break;

                case SkillKind.TargetArea:
                {
                    Vector3 pos = target != null ? target.transform.position : origin + caster.Facing * 6f;
                    pos.y = 0f;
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
