using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    public enum PowerUpKind { Heal, Power, Haste }

    /// <summary>
    /// Arenada belirli aralıklarla çıkan güç küreleri. Üstünden geçen alır:
    /// Şifa (yeşil): canın %35'i geri gelir. Güç (kırmızı): 8 sn %35 fazla hasar. Hız (mavi): 8 sn %35 hızlı koşu.
    /// </summary>
    public class PowerUp : MonoBehaviour
    {
        public static readonly List<PowerUp> All = new List<PowerUp>();
        public PowerUpKind Kind;
        const float BuffTime = 8f, PickRadius = 1.4f, Life = 25f;
        float age, baseY;
        Transform orb;
        GameObject mark;

        void OnDestroy() { if (mark != null) Destroy(mark); }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static Color ColorOf(PowerUpKind k) => k switch
        {
            PowerUpKind.Heal => new Color(0.3f, 1f, 0.45f),
            PowerUpKind.Power => new Color(1f, 0.3f, 0.2f),
            _ => new Color(0.35f, 0.7f, 1f),
        };

        public static string LabelOf(PowerUpKind k) => k switch
        {
            PowerUpKind.Heal => "+ CAN",
            PowerUpKind.Power => "GÜÇ!",
            _ => "HIZ!",
        };

        public static PowerUp Spawn(PowerUpKind kind, Vector3 pos)
        {
            pos.y = SkillExecutor.GroundHeight(pos) + 1.1f;
            var go = new GameObject("PowerUp_" + kind);
            go.transform.position = pos;
            var p = go.AddComponent<PowerUp>();
            p.Kind = kind;
            p.baseY = pos.y;

            var c = ColorOf(kind);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(go.transform, false);
            sphere.transform.localScale = Vector3.one * 0.55f;
            sphere.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.9f, c * 2.2f);
            sphere.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.orb = sphere.transform;

            // Dönen halka
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(sphere.transform, false);
            ring.transform.localScale = new Vector3(1.9f, 0.02f, 1.9f);
            ring.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            ring.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(c.r, c.g, c.b, 0.35f));

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point; light.color = c; light.range = 5f; light.intensity = 2f; light.shadows = LightShadows.None;

            // Yerde işaret halkası (uzaktan görünsün)
            p.mark = VfxFactory.Telegraph(kind == PowerUpKind.Heal ? Element.Earth : kind == PowerUpKind.Power ? Element.Fire : Element.Water,
                new Vector3(pos.x, pos.y - 1.05f, pos.z), 1.2f, Life);
            VfxFactory.Burst(kind == PowerUpKind.Power ? Element.Fire : kind == PowerUpKind.Heal ? Element.Earth : Element.Water, pos, 0.8f, big: false);
            Sfx.Play("ui_hover", pos, 0.6f);
            return p;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age > Life) { Destroy(gameObject); return; }
            var p = transform.position;
            p.y = baseY + Mathf.Sin(age * 2.4f) * 0.18f;
            transform.position = p;
            if (orb != null) orb.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
            // son 4 saniyede yanıp sönerek kaybolacağını göstersin
            if (orb != null) orb.gameObject.SetActive(age < Life - 4f || Mathf.Repeat(age * 6f, 1f) > 0.35f);

            foreach (var f in Fighter.All)
            {
                if (f == null || f.IsDead) continue;
                Vector3 d = f.transform.position + Vector3.up - transform.position;
                if (d.sqrMagnitude > PickRadius * PickRadius * 1.6f) continue;
                Apply(f);
                Destroy(gameObject);
                return;
            }
        }

        void Apply(Fighter f)
        {
            switch (Kind)
            {
                case PowerUpKind.Heal:
                    f.Heal(f.MaxHealth * 0.35f, f);
                    break;
                case PowerUpKind.Power:
                    f.PowerTimer = BuffTime;
                    VfxFactory.Aura(Element.Fire, f.transform, BuffTime, 0.9f);
                    break;
                case PowerUpKind.Haste:
                    f.HasteTimer = BuffTime;
                    VfxFactory.Trail(Element.Air, f.transform, BuffTime);
                    break;
            }
            var heal = Kind == PowerUpKind.Heal ? VfxFactory.SpawnPrefab("Heal", f.transform.position, Quaternion.identity, f.transform, 3f) : null;
            if (heal == null) VfxFactory.Burst(Kind == PowerUpKind.Power ? Element.Fire : Kind == PowerUpKind.Heal ? Element.Earth : Element.Air, f.transform.position + Vector3.up, 1.2f, big: false);
            SkillCallout.Spawn(f, LabelOf(Kind), false);
            Sfx.Play("ult", f.transform.position, 0.45f);
        }

        public static void ClearAll()
        {
            foreach (var p in All.ToArray()) if (p != null) Destroy(p.gameObject);
            All.Clear();
        }
    }
}
