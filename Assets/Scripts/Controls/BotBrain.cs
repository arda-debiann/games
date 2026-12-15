using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Bot yapay zekası:
    /// - Hedef seçer: yakın ve canı az olan rakibi tercih eder (bir süre aynı hedefe kilitlenir).
    /// - Tercih ettiği mesafede kalır, yan yan hareket eder, siperin etrafından dolaşır.
    /// - Üstüne gelen mermiyi görürse yana kaçar, zor botlar atılma ile kaçar.
    /// - Canı azalınca geri çekilir ve takım arkadaşına doğru gider.
    /// - Yetenekleri hazır ve işe yarıyorsa kullanır. Zorluk: Difficulty (0-1).
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        public Fighter Fighter;
        [Range(0f, 1f)] public float Difficulty = 0.5f;

        float thinkTimer, strafeSign = 1f, strafeTimer, jumpTimer = 2f, targetTimer, dodgeTimer, dodgeCheckTimer;
        Vector3 moveDir, aimError, dodgeDir;
        float aimErrorTimer;
        Fighter target;

        void Start() { if (Fighter != null) Fighter.FaceAim = true; }

        Fighter PickTarget()
        {
            Fighter best = null;
            float bestScore = float.MaxValue;
            foreach (var f in Fighter.All)
            {
                if (f == Fighter || f.Team == Fighter.Team || f.IsDead) continue;
                float d = Vector3.Distance(f.transform.position, transform.position);
                float hp = f.Health / Mathf.Max(1f, f.MaxHealth);
                if (f.InFog && d > 5f) d += 25f; // sisteki rakibi uzaktan göremez
                // Mesafe + can: canı az olan rakip daha cazip. Oyuncuya biraz öncelik.
                float score = d + hp * 14f * Difficulty - (f.IsLocal ? 2f : 0f);
                if (f == target) score -= 4f; // hedef değiştirmeyi zorlaştır
                if (score < bestScore) { bestScore = score; best = f; }
            }
            return best;
        }

        Fighter NearestAlly()
        {
            Fighter best = null; float bd = float.MaxValue;
            foreach (var f in Fighter.All)
            {
                if (f == Fighter || f.Team != Fighter.Team || f.IsDead) continue;
                float d = (f.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = f; }
            }
            return best;
        }

        /// <summary>Bana doğru gelen ve çarpacak bir mermi var mı? Varsa kaçış yönünü verir.</summary>
        bool IncomingProjectile(out Vector3 escape)
        {
            escape = Vector3.zero;
            Vector3 me = transform.position + Vector3.up * 1f;
            foreach (var p in Projectile.Active)
            {
                if (p == null || p.Owner == null || p.Owner.Team == Fighter.Team) continue;
                Vector3 rel = me - p.transform.position;
                float along = Vector3.Dot(rel, p.Direction);
                if (along < 0f || along > 14f) continue;          // arkada ya da çok uzakta
                Vector3 closest = p.transform.position + p.Direction * along;
                Vector3 miss = me - closest; miss.y = 0f;
                if (miss.magnitude > 1.6f) continue;              // ıskalayacak
                Vector3 side = Vector3.Cross(Vector3.up, p.Direction).normalized;
                escape = Vector3.Dot(miss, side) >= 0f ? side : -side;
                return true;
            }
            return false;
        }

        void Update()
        {
            if (Fighter == null || Fighter.IsDead) return;

            targetTimer -= Time.deltaTime;
            if (target == null || target.IsDead || targetTimer <= 0f)
            {
                target = PickTarget();
                targetTimer = Random.Range(1.2f, 2.5f);
            }
            var enemy = target;
            Fighter.PreferredTarget = enemy;
            if (enemy == null) { Fighter.SetMoveInput(Vector3.zero); return; }

            Vector3 to = enemy.transform.position - transform.position; to.y = 0;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.forward;

            // Nişan: rakibin gövdesine, zorluk düştükçe daha fazla sapma. Hareket edene biraz önden nişan alır.
            aimErrorTimer -= Time.deltaTime;
            if (aimErrorTimer <= 0f)
            {
                aimError = Random.insideUnitSphere * Mathf.Lerp(1.6f, 0.3f, Difficulty) * Mathf.Clamp(dist / 10f, 0.5f, 1.5f);
                aimErrorTimer = Random.Range(0.3f, 0.7f);
            }
            var cc = enemy.GetComponent<CharacterController>();
            Vector3 lead = cc != null ? cc.velocity * (dist / 18f) * Difficulty : Vector3.zero;
            lead.y = 0f;
            Fighter.AimPoint = enemy.transform.position + Vector3.up * 1.1f + lead + aimError;

            // Ara sıra zıpla (kaçamak)
            jumpTimer -= Time.deltaTime;
            if (jumpTimer <= 0f) { Fighter.Jump(); jumpTimer = Random.Range(2f, 5f); }

            float hpFrac = Fighter.Health / Mathf.Max(1f, Fighter.MaxHealth);
            float enemyFrac = enemy.Health / Mathf.Max(1f, enemy.MaxHealth);
            bool retreat = hpFrac < 0.3f && enemyFrac > hpFrac + 0.15f;

            // Elemente göre tercih edilen mesafe
            float preferred = Fighter.Element == Element.Earth ? 5f : Fighter.Element == Element.Fire ? 7f : 9f;
            if (retreat) preferred += 6f;

            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f) { strafeSign = Random.value < 0.5f ? -1f : 1f; strafeTimer = Random.Range(0.8f, 2f); }

            // Arada siper var mı?
            bool blocked = Physics.Linecast(Fighter.Muzzle, enemy.transform.position + Vector3.up * 1.1f, out var losHit, ~0, QueryTriggerInteraction.Ignore)
                           && losHit.collider.GetComponent<Fighter>() == null;

            // Mermiden kaçış (tepki süresi zorluğa bağlı)
            dodgeCheckTimer -= Time.deltaTime;
            if (dodgeCheckTimer <= 0f)
            {
                dodgeCheckTimer = Mathf.Lerp(0.45f, 0.1f, Difficulty);
                if (dodgeTimer <= 0f && Random.value < Mathf.Lerp(0.25f, 0.85f, Difficulty) && IncomingProjectile(out var esc))
                {
                    dodgeDir = esc; dodgeTimer = 0.45f;
                    // Zor bot: atılmayla kaç
                    if (Difficulty > 0.5f && Random.value < Difficulty * 0.4f)
                        for (int i = 0; i < Fighter.Skills.Length; i++)
                            if (Fighter.Skills[i].Kind == SkillKind.Dash && Fighter.IsReady(i))
                            {
                                Vector3 keep = Fighter.AimPoint;
                                Fighter.SetMoveInput(esc);
                                Fighter.TryUseSkill(i);
                                Fighter.AimPoint = keep;
                                break;
                            }
                }
            }

            Vector3 side = Vector3.Cross(Vector3.up, dir) * strafeSign;
            Vector3 approach = blocked && !retreat || dist > preferred + 1.5f ? dir : dist < preferred - 1.5f ? -dir : Vector3.zero;
            if (blocked && !retreat) side *= 1.6f; // siperin etrafından dolaş
            Vector3 wish = approach + side * 0.7f;
            if (retreat)
            {
                var ally = NearestAlly();
                if (ally != null)
                {
                    Vector3 toAlly = ally.transform.position - transform.position; toAlly.y = 0f;
                    if (toAlly.magnitude > 4f) wish += toAlly.normalized * 0.8f;
                }
            }
            if (dodgeTimer > 0f) { dodgeTimer -= Time.deltaTime; wish = dodgeDir * 1.5f + wish * 0.3f; }
            // Yakındaki güç küresine koş (şifa sadece canı azsa)
            PowerUp bestPu = null; float bestPd = 13f;
            foreach (var pu in PowerUp.All)
            {
                if (pu == null || (pu.Kind == PowerUpKind.Heal && hpFrac > 0.7f)) continue;
                float pd = Vector3.Distance(pu.transform.position, transform.position);
                if (pd < bestPd) { bestPd = pd; bestPu = pu; }
            }
            if (bestPu != null && dodgeTimer <= 0f)
            {
                Vector3 toPu = bestPu.transform.position - transform.position; toPu.y = 0f;
                wish = toPu.normalized * 1.4f + side * 0.2f;
            }

            // Lav gölünden uzak dur
            foreach (var pool in LavaPool.All)
            {
                Vector3 away = transform.position - pool.Center; away.y = 0f;
                float m = away.magnitude;
                if (m < pool.Radius + 2.5f) wish += (m > 0.01f ? away / m : Vector3.right) * (pool.Radius + 2.5f - m) * 1.2f;
            }
            // Harita olayı uyarısı veya zararlı kombo alanındaysa dışarı kaç
            if (MapEvents.IsDangerous(transform.position, out var dc, out var dr) || ComboZone.Harmful(transform.position, Fighter.Team, out dc, out dr))
            {
                Vector3 away = transform.position - dc; away.y = 0f;
                float m = away.magnitude;
                float react = Mathf.Lerp(0.5f, 1f, Difficulty);
                wish += (m > 0.01f ? away / m : side) * (dr + 1.5f - m) * 1.5f * react;
            }
            moveDir = Vector3.Lerp(moveDir, wish.sqrMagnitude > 0.001f ? wish.normalized : Vector3.zero, Time.deltaTime * 5f);
            Fighter.SetMoveInput(moveDir);

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            thinkTimer = Mathf.Lerp(0.6f, 0.15f, Difficulty) + Random.Range(0f, 0.2f);

            // Takımda canı azalan biri varsa şifa da işe yarar
            bool allyHurt = false;
            foreach (var f in Fighter.All)
                if (f.Team == Fighter.Team && !f.IsDead && f.Health < f.MaxHealth * 0.5f
                    && (f.transform.position - transform.position).sqrMagnitude < 81f) { allyHurt = true; break; }

            // Önce ulti, sonra özel yetenekler, sonra temel saldırı
            for (int i = Fighter.Skills.Length - 1; i >= 0; i--)
            {
                if (!Fighter.IsReady(i)) continue;
                var s = Fighter.Skills[i];
                bool useful = s.Kind switch
                {
                    SkillKind.Heal => hpFrac < 0.6f || allyHurt,
                    SkillKind.Shield => dist < 8f || retreat,
                    SkillKind.Dash => retreat ? dist < 9f : (dist < 3f || dist > 11f),
                    SkillKind.Projectile => dist <= s.Range && !blocked,
                    SkillKind.MultiShot => dist <= s.Range && !blocked,
                    SkillKind.Wall => dist > 5f && dist < 14f && (retreat || hpFrac < 0.75f) && Random.value < 0.35f,
                    SkillKind.Leap => !retreat && dist > 5f && dist <= s.Range,
                    SkillKind.Hover => (dist > 6f || retreat) && Random.value < 0.25f,
                    SkillKind.Cone => dist <= s.Range && !blocked,
                    _ => dist <= s.Range,
                };
                if (!useful) continue;
                if (s.Kind == SkillKind.Dash && retreat)
                {
                    Fighter.SetMoveInput(-dir); // kaçarken geriye atıl
                }
                if (Fighter.TryUseSkill(i)) break;
            }
        }
    }
}
