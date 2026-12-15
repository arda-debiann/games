using System.Collections;
using UnityEngine;

namespace Oyun
{
    /// <summary>Önce yerde uyarı halkası çıkar, kısa süre sonra vurur (Meteor, Kasırga).</summary>
    public class DelayedArea : MonoBehaviour
    {
        public static void Spawn(Fighter caster, SkillDef s, Vector3 pos)
        {
            var go = new GameObject("Area_" + s.Name);
            go.transform.position = pos;
            go.AddComponent<DelayedArea>().StartCoroutine(Run(go, caster, s, pos));
        }

        static IEnumerator Run(GameObject go, Fighter caster, SkillDef s, Vector3 pos)
        {
            var ring = VfxFactory.Telegraph(caster.Element, pos, s.Radius, s.Delay);
            if (caster.Element == Element.Fire)
                VfxFactory.FallingMeteor(caster.Element, pos, s.Delay);

            yield return new WaitForSeconds(s.Delay);
            if (ring != null) Destroy(ring);
            if (caster == null) { Destroy(go); yield break; }

            if (s.Status == StatusKind.Pull)
            {
                // Kasırga: süre boyunca içeri çeker ve parça parça hasar verir
                VfxFactory.Tornado(caster.Element, pos, s.Radius, s.Duration);
                ElementCombos.Register(caster, caster.Element, pos, s.Radius, s.Duration + 1f);
                int ticks = 5;
                for (int i = 0; i < ticks; i++)
                {
                    foreach (var f in Fighter.All)
                    {
                        if (f.Team == caster.Team || f.IsDead) continue;
                        Vector3 d = f.transform.position - pos; d.y = 0;
                        if (d.magnitude > s.Radius + 1.5f) continue;
                        f.TakeHit(s.Damage / ticks, caster);
                        f.ApplyStatus(StatusKind.Pull, 0f, s.Power, pos, caster);
                    }
                    yield return new WaitForSeconds(s.Duration / ticks);
                }
            }
            else
            {
                if (caster.Element == Element.Water) VfxFactory.Pillar(caster.Element, pos, s.Radius, 1.2f);   // yerden fışkıran su sütunu
                if (caster.Element == Element.Earth) GroundHazards.SpikeRing(pos, s.Radius, 2f);               // dev sivri kayalar
                VfxFactory.Burst(caster.Element, pos + Vector3.up * 0.2f, s.Radius, big: true);
                CameraShake.Shake(0.45f, 0.4f);
                SkillExecutor.HitArea(caster, s, pos, s.Radius, pos);
                if (caster.Element == Element.Fire) GroundHazards.FireZone(caster, pos, s.Radius * 0.85f, 4f, 15f); // meteorun düştüğü yer yanar
            }
            Destroy(go);
        }
    }
}
