using UnityEngine;

namespace Oyun
{
    /// <summary>Düz giden mermi (ateş topu, su mermisi, kaya, rüzgar bıçağı).</summary>
    public class Projectile : MonoBehaviour
    {
        Fighter owner;
        SkillDef skill;
        Vector3 dir;
        float life = 2.5f;
        Transform vfx;
        float riseTimer;           // Toprak: kaya önce yerden kalkar, sonra fırlar
        Vector3 riseFrom, riseTo;
        const float RiseTime = 0.16f;

        /// <summary>Uçuştaki mermiler (botlar bunlardan kaçmaya çalışır).</summary>
        public static readonly System.Collections.Generic.List<Projectile> Active = new System.Collections.Generic.List<Projectile>();
        public Fighter Owner => owner;
        public Vector3 Direction => dir;
        public float Speed => skill != null ? skill.Speed : 0f;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public static void Launch(Fighter owner, SkillDef skill, Vector3 pos, Vector3 dir)
        {
            var go = new GameObject("Projectile_" + skill.Name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir);
            var p = go.AddComponent<Projectile>();
            p.owner = owner;
            p.skill = skill;
            p.dir = dir.normalized;
            p.vfx = VfxFactory.ProjectileBody(owner.Element, go.transform, skill.Radius).transform;
            if (owner.Element == Element.Earth)
            {
                // Kaya yerden kopar: önce zeminde toz, sonra el hizasına yükselir
                p.riseTo = pos;
                p.riseFrom = new Vector3(pos.x, SkillExecutor.GroundHeight(pos) - 0.4f, pos.z);
                p.riseTimer = RiseTime;
                go.transform.position = p.riseFrom;
                VfxFactory.Burst(Element.Earth, new Vector3(pos.x, p.riseFrom.y + 0.4f, pos.z), 0.7f, big: false);
            }
            else
            {
                VfxFactory.Burst(owner.Element, pos, 0.5f, big: false); // namlu parlaması
            }
        }

        void Update()
        {
            if (owner == null) { Destroy(gameObject); return; }
            if (riseTimer > 0f)
            {
                riseTimer -= Time.deltaTime;
                float k = 1f - Mathf.Clamp01(riseTimer / RiseTime);
                transform.position = Vector3.Lerp(riseFrom, riseTo, 1f - (1f - k) * (1f - k));
                if (riseTimer > 0f) return;
                // yükselirken nişan hedefi değişmiş olabilir: yönü tazele
                Vector3 d = owner.AimPoint - transform.position;
                if (d.sqrMagnitude > 1f && Vector3.Dot(d, dir) > 0f) dir = d.normalized;
            }
            float step = skill.Speed * Time.deltaTime;
            Vector3 next = transform.position + dir * step;

            // Duvar / sütun çarpması
            if (Physics.SphereCast(transform.position, skill.Radius * 0.5f, dir, out RaycastHit hit, step, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponent<Fighter>() == null)
            {
                Explode(hit.point);
                return;
            }

            transform.position = next;

            foreach (var f in Fighter.All)
            {
                if (f.Team == owner.Team || f.IsDead) continue;
                Vector3 center = f.transform.position + Vector3.up;
                if ((center - transform.position).sqrMagnitude <= (skill.Radius + 0.6f) * (skill.Radius + 0.6f))
                {
                    f.TakeHit(skill.Damage, owner);
                    if (skill.Status != StatusKind.None)
                        f.ApplyStatus(skill.Status, skill.Duration, skill.Power, transform.position - dir, owner);
                    else
                        f.Push(dir, 2.5f); // her vuruşta küçük sarsıntı hissi
                    Explode(transform.position);
                    return;
                }
            }

            life -= Time.deltaTime;
            if (life <= 0f) Explode(transform.position);
        }

        void Explode(Vector3 at)
        {
            Sfx.Play(owner.Element == Element.Water ? "splash" : owner.Element == Element.Earth ? "rock_hit" : owner.Element == Element.Air ? "wind_hit" : "explosion", at, 0.25f, 0.15f);
            VfxFactory.Burst(owner.Element, at, skill.Radius * 2f, big: false);
            // Yere yakın patlayan mermi de element izi bırakır (kombinasyon için)
            if (at.y - SkillExecutor.GroundHeight(at) < 2f) ElementCombos.Register(owner, owner.Element, at, Mathf.Max(1.3f, skill.Radius * 2.5f), 1.5f);
            // Ateş topu yere yakın patlarsa yerde kısa süre yanan iz bırakır
            if (owner.Element == Element.Fire && skill.Kind == SkillKind.Projectile && at.y - SkillExecutor.GroundHeight(at) < 1.2f)
                GroundHazards.FireZone(owner, at, 0.9f, 1.6f, 4f);
            if (vfx != null) VfxFactory.DetachAndFade(vfx.gameObject);
            Destroy(gameObject);
        }
    }
}
