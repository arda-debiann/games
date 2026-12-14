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

        float thinkTimer, strafeSign = 1f, strafeTimer;
        Vector3 moveDir;

        void Update()
        {
            if (Fighter == null || Fighter.IsDead) return;
            var enemy = Fighter.FindNearestEnemy();
            if (enemy == null) { Fighter.SetMoveInput(Vector3.zero); return; }

            Vector3 to = enemy.transform.position - transform.position; to.y = 0;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.forward;

            // Elemente göre tercih edilen mesafe
            float preferred = Fighter.Element == Element.Earth ? 5f : Fighter.Element == Element.Fire ? 7f : 9f;

            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f) { strafeSign = Random.value < 0.5f ? -1f : 1f; strafeTimer = Random.Range(0.8f, 2f); }

            Vector3 side = Vector3.Cross(Vector3.up, dir) * strafeSign;
            Vector3 approach = dist > preferred + 1.5f ? dir : dist < preferred - 1.5f ? -dir : Vector3.zero;
            moveDir = Vector3.Lerp(moveDir, (approach + side * 0.7f).normalized, Time.deltaTime * 4f);
            Fighter.SetMoveInput(moveDir);

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            thinkTimer = Mathf.Lerp(0.6f, 0.15f, Difficulty) + Random.Range(0f, 0.2f);

            // Önce ulti, sonra özel yetenek, sonra temel saldırı
            for (int i = 2; i >= 0; i--)
            {
                if (!Fighter.IsReady(i)) continue;
                var s = Fighter.Skills[i];
                bool useful = s.Kind switch
                {
                    SkillKind.Heal => Fighter.Health < Fighter.MaxHealth * 0.6f,
                    SkillKind.Shield => dist < 8f,
                    SkillKind.Dash => dist < 3f || dist > 11f,
                    _ => dist <= s.Range,
                };
                if (useful && Fighter.TryUseSkill(i)) break;
            }
        }
    }
}
