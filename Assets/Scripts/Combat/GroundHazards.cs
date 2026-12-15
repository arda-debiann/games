using System.Collections;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Yerde kalan etkiler: ateşin yerde bıraktığı yanan iz ve topraktan yükselen kaya duvar/sivri kayalar.
    /// </summary>
    public static class GroundHazards
    {
        /// <summary>Yerde yanan alan: içinde duran rakiplere aralıklı hasar verir.</summary>
        public static void FireZone(Fighter caster, Vector3 pos, float radius, float duration, float damagePerTick)
        {
            pos.y = SkillExecutor.GroundHeight(pos);
            ElementCombos.Register(caster, Element.Fire, pos, radius, Mathf.Min(duration, 4f));
            VfxFactory.GroundFlames(pos, radius, duration);
            var go = new GameObject("FireZone");
            go.transform.position = pos;
            go.AddComponent<HazardRunner>().StartCoroutine(FireTicks(go, caster, pos, radius, duration, damagePerTick));
        }

        static IEnumerator FireTicks(GameObject go, Fighter caster, Vector3 pos, float radius, float duration, float dmg)
        {
            float t = 0f;
            while (t < duration)
            {
                yield return new WaitForSeconds(0.5f);
                t += 0.5f;
                if (caster == null) break;
                foreach (var f in Fighter.All.ToArray())
                {
                    if (f.Team == caster.Team || f.IsDead) continue;
                    Vector3 d = f.transform.position - pos; d.y = 0;
                    if (d.magnitude <= radius + 0.4f) f.TakeHit(dmg, caster);
                }
            }
            Object.Destroy(go);
        }

        /// <summary>Topraktan yükselen kaya duvar: mermileri durdurur, bir süre sonra yere geri gömülür.</summary>
        public static void RockWall(Vector3 center, Vector3 facing, float width, float height, float duration)
        {
            facing.y = 0;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            facing.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, facing);
            var root = new GameObject("RockWall");
            root.transform.position = center;
            var mat = Mats.Textured("rock", new Color(0.42f, 0.36f, 0.3f), 1f, 0.15f);
            int pieces = Mathf.Max(3, Mathf.RoundToInt(width / 1.1f));
            for (int i = 0; i < pieces; i++)
            {
                float k = pieces == 1 ? 0f : i / (float)(pieces - 1) - 0.5f;
                Vector3 p = center + side * (k * width) + facing * Random.Range(-0.2f, 0.2f);
                p.y = SkillExecutor.GroundHeight(p);
                float h = height * Random.Range(0.8f, 1.15f);
                var rock = RockMesh.Spawn(root.transform, p, new Vector3(1.4f, h, 1.2f), mat, i + 3);
                rock.AddComponent<RiseFromGround>().Setup(h, 0.18f + i * 0.03f, duration);
                VfxFactory.Burst(Element.Earth, p + Vector3.up * 0.2f, 0.8f, big: false);
            }
            CameraShake.Shake(0.2f, 0.2f);
            Object.Destroy(root, duration + 1.5f);
        }

        /// <summary>Etrafta halka şeklinde yerden fırlayan sivri kayalar (Deprem için görsel).</summary>
        public static void SpikeRing(Vector3 center, float radius, float duration)
        {
            var root = new GameObject("SpikeRing");
            root.transform.position = center;
            var mat = Mats.Textured("rock", new Color(0.42f, 0.36f, 0.3f), 1f, 0.15f);
            int count = Mathf.RoundToInt(radius * 3f);
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + Random.Range(-0.1f, 0.1f);
                float r = radius * Random.Range(0.55f, 0.95f);
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                p.y = SkillExecutor.GroundHeight(p);
                float h = Random.Range(1.0f, 2.0f);
                var rock = RockMesh.Spawn(root.transform, p, new Vector3(0.5f, h, 0.5f), mat, i, collider: false);
                rock.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 2.5f, Mathf.Sin(a)));
                rock.AddComponent<RiseFromGround>().Setup(h, 0.08f + (i % 3) * 0.03f, duration);
            }
            Object.Destroy(root, duration + 1.2f);
        }
    }

    /// <summary>Yerden yükselip süre bitince geri gömülen nesne.</summary>
    public class RiseFromGround : MonoBehaviour
    {
        Vector3 up, down;
        float riseTime, life, t;

        public void Setup(float height, float riseTime, float life)
        {
            up = transform.position;
            down = up - Vector3.up * (height + 0.3f);
            transform.position = down;
            this.riseTime = riseTime;
            this.life = life;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t < riseTime)
                transform.position = Vector3.Lerp(down, up, 1f - Mathf.Pow(1f - t / riseTime, 3f)); // hızlı fırla, yavaşla
            else if (t < life)
                transform.position = up;
            else
                transform.position = Vector3.Lerp(up, down, Mathf.Clamp01((t - life) / 0.8f));
        }
    }

    /// <summary>Coroutine çalıştırmak için boş bileşen.</summary>
    public class HazardRunner : MonoBehaviour { }
}
