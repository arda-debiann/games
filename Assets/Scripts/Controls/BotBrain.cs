using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Basit bot yapay zekası: tercih ettiği mesafede kalır, yan yan hareket eder (kaçamak),
    /// yetenekleri hazır ve menzildeyse kullanır. Zorluk: Reaction ve Accuracy ile ayarlanır.
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        public Fighter Fighter;
        [Range(0f, 1f)] public float Difficulty = 0.5f;

        float thinkTimer, strafeSign = 1f, strafeTimer, jumpTimer = 2f;
        Vector3 moveDir, aimError;
        float aimErrorTimer;

        void Start() { if (Fighter != null) Fighter.FaceAim = true; }

        void Update()
        {
            if (Fighter == null || Fighter.IsDead) return;
            var enemy = Fighter.FindNearestEnemy();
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

            // Elemente göre tercih edilen mesafe
            float preferred = Fighter.Element == Element.Earth ? 5f : Fighter.Element == Element.Fire ? 7f : 9f;

            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f) { strafeSign = Random.value < 0.5f ? -1f : 1f; strafeTimer = Random.Range(0.8f, 2f); }

            // Arada siper var mı?
            bool blocked = Physics.Linecast(Fighter.Muzzle, enemy.transform.position + Vector3.up * 1.1f, out var losHit, ~0, QueryTriggerInteraction.Ignore)
                           && losHit.collider.GetComponent<Fighter>() == null;

            Vector3 side = Vector3.Cross(Vector3.up, dir) * strafeSign;
            Vector3 approach = blocked || dist > preferred + 1.5f ? dir : dist < preferred - 1.5f ? -dir : Vector3.zero;
            if (blocked) side *= 1.6f; // siperin etrafından dolaş
            moveDir = Vector3.Lerp(moveDir, (approach + side * 0.7f).normalized, Time.deltaTime * 4f);
            Fighter.SetMoveInput(moveDir);

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            thinkTimer = Mathf.Lerp(0.6f, 0.15f, Difficulty) + Random.Range(0f, 0.2f);

            // Önce ulti, sonra özel yetenekler, sonra temel saldırı
            for (int i = Fighter.Skills.Length - 1; i >= 0; i--)
            {
                if (!Fighter.IsReady(i)) continue;
                var s = Fighter.Skills[i];
                bool useful = s.Kind switch
                {
                    SkillKind.Heal => Fighter.Health < Fighter.MaxHealth * 0.6f,
                    SkillKind.Shield => dist < 8f,
                    SkillKind.Dash => dist < 3f || dist > 11f,
                    SkillKind.Projectile => dist <= s.Range && !blocked,
                    SkillKind.MultiShot => dist <= s.Range && !blocked,
                    SkillKind.Wall => dist > 6f && dist < 14f && Fighter.Health < Fighter.MaxHealth * 0.75f && Random.value < 0.3f,
                    SkillKind.Leap => dist > 5f && dist <= s.Range,
                    SkillKind.Hover => dist > 6f && Random.value < 0.25f,
                    SkillKind.Cone => dist <= s.Range && !blocked,
                    _ => dist <= s.Range,
                };
                if (useful && Fighter.TryUseSkill(i)) break;
            }
        }
    }
}
