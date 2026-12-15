using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Bir savaşçı: can, hareket, durum etkileri (yanma, yavaşlama, sersemleme, kalkan) ve yetenek bekleme süreleri.
    /// Oyuncu da bot da bu bileşeni kullanır; kontrolü PlayerInput veya BotBrain sağlar.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Fighter : MonoBehaviour
    {
        public static readonly List<Fighter> All = new List<Fighter>();

        public Element Element { get; private set; }
        public int Team { get; private set; }
        public SkillDef[] Skills { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth => CharacterRoster.MaxHealth;
        public bool IsDead => Health <= 0f;
        public bool IsStunned => stunTimer > 0f;
        public bool IsShielded => shieldTimer > 0f;
        public bool CanAct { get; set; } = true; // geri sayım sırasında kapalı
        public Vector3 Facing { get; private set; } = Vector3.forward;
        /// <summary>Kafanın üstünde görünen isim. Init'ten önce ayarlanır.</summary>
        public string DisplayName { get; set; } = "";
        /// <summary>Bu cihazda oynayan oyuncu mu? (Onun kafasında bar gösterilmez.)</summary>
        public bool IsLocal { get; set; }
        /// <summary>Son hasarı veren (öldüreni bulmak için).</summary>
        public Fighter LastAttacker { get; private set; }
        // Maç istatistikleri
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public float DamageDealt { get; set; }
        public float HealingDone { get; set; }
        public int SkillsUsed { get; set; }
        public int CombosTriggered { get; set; }
        /// <summary>Maç puanı: eleme +10, her 20 hasar +1, her 20 iyileştirme +1, kombinasyon +5.</summary>
        public float Score { get; set; }
        /// <summary>Ulti dolumu (0-100). Rakibe hasar verdikçe ve eleme yaptıkça dolar; ulti ancak 100'de kullanılır.</summary>
        public float UltCharge { get; private set; }
        public const float UltMax = 100f;
        public bool UltReady => UltCharge >= UltMax;
        /// <summary>Öldürme serisi: 5 saniye içinde yapılan art arda elemeler.</summary>
        public int Streak { get; private set; }
        float lastKillTime = -99f;
        /// <summary>Sis içinde: botlar uzaktan göremez, isim/can barı gizlenir.</summary>
        public float FogTimer { get; set; }
        public bool InFog => FogTimer > 0f;
        /// <summary>Herhangi bir eleme: (öldüren, ölen, öldürenin serisi).</summary>
        public static event Action<Fighter, Fighter, int> AnyKill;

        public void AddUlt(float amount)
        {
            if (IsDead && amount > 0f) return;
            UltCharge = Mathf.Clamp(UltCharge + amount, 0f, UltMax);
        }
        /// <summary>Güç küresi: verilen hasar +%35. Hız küresi: hareket +%35.</summary>
        public float PowerTimer { get; set; }
        public float HasteTimer { get; set; }

        /// <summary>Nişan alınan dünya noktası. Oyuncuda nişangâhın gösterdiği yer, botta rakibin gövdesi.</summary>
        public Vector3 AimPoint { get; set; }
        /// <summary>true ise karakter her zaman nişan yönüne bakar (omuz üstü nişancı kontrolü).</summary>
        public bool FaceAim { get; set; }
        /// <summary>Mermilerin çıktığı nokta (sağ el hizası).</summary>
        public Vector3 Muzzle => transform.position + Vector3.up * 1.35f + transform.right * 0.45f + Facing * 0.6f;

        /// <summary>Herhangi bir savaşçı hasar aldığında: (saldıran, hasar alan, miktar). Arayüzdeki vuruş işareti için.</summary>
        public static event Action<Fighter, Fighter, float> AnyHit;

        public event Action<Fighter, float> Damaged;
        public event Action<Fighter> Died;
        public event Action<Fighter, int> SkillUsed;
        /// <summary>Herhangi bir savaşçı yetenek kullandığında (ekranda yetenek adı için).</summary>
        public static event Action<Fighter, int> AnySkillUsed;

        CharacterController controller;
        float[] cooldowns = new float[CharacterRoster.SkillCount];
        Vector3 externalVelocity;   // itme / çekme / atılma
        float verticalVelocity;
        float slowTimer, slowFactor = 1f;
        float stunTimer;
        float burnTimer, burnDps; Fighter burnSource;
        float shieldTimer, shieldFactor = 1f;
        float dashTimer;
        float hoverTimer, hoverHeight;
        public bool IsHovering => hoverTimer > 0f;
        Vector3 moveInput;
        CharacterVisual visual;
        public CharacterVisual Visual => visual;

        public void Init(Element element, int team)
        {
            Element = element;
            Team = team;
            Skills = CharacterRoster.SkillsFor(element);
            cooldowns = new float[Skills.Length];
            Health = MaxHealth;
            controller = GetComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = new Vector3(0, 1f, 0);
            controller.stepOffset = 0.45f;
            controller.slopeLimit = 50f;
            visual = CharacterVisual.Build(this);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void ResetForRound(Vector3 position, Vector3 facing)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            Facing = facing;
            transform.rotation = Quaternion.LookRotation(facing);
            Health = MaxHealth;
            LastAttacker = null;
            for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = 0f;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            AimPoint = position + facing * 10f + Vector3.up;
            slowTimer = stunTimer = burnTimer = shieldTimer = dashTimer = hoverTimer = 0f;
            PowerTimer = HasteTimer = 0f;
            FogTimer = 0f;
            Streak = 0; lastKillTime = -99f;
            visual.SetShield(false);
            visual.SetDead(false);
        }

        /// <summary>Kontrolcü her kare yürüme yönünü buraya verir (y=0, uzunluk 0..1).</summary>
        public void SetMoveInput(Vector3 dir) => moveInput = Vector3.ClampMagnitude(new Vector3(dir.x, 0, dir.z), 1f);

        public float CooldownRemaining(int i) => cooldowns[i];
        public float CooldownFraction(int i)
        {
            float cd = Skills[i].Cooldown <= 0 ? 0 : Mathf.Clamp01(cooldowns[i] / Skills[i].Cooldown);
            return Skills[i].IsUltimate ? Mathf.Max(cd, 1f - UltCharge / UltMax) : cd;
        }
        public bool IsReady(int i) => cooldowns[i] <= 0f && (!Skills[i].IsUltimate || UltReady);

        /// <summary>Botun seçtiği hedef (yoksa en yakın rakip kullanılır).</summary>
        public Fighter PreferredTarget { get; set; }

        public Fighter FindNearestEnemy()
        {
            Fighter best = null;
            float bestDist = float.MaxValue;
            foreach (var f in All)
            {
                if (f == this || f.Team == Team || f.IsDead) continue;
                float d = (f.transform.position - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = f; }
            }
            return best;
        }

        public bool TryUseSkill(int index)
        {
            if (IsDead || !CanAct || IsStunned || index < 0 || index >= Skills.Length) return false;
            if (cooldowns[index] > 0f) return false;
            if (Skills[index].IsUltimate && !UltReady) return false;
            if (Skills[index].IsUltimate) UltCharge = 0f;
            SkillsUsed++;

            Vector3 to = AimPoint - transform.position;
            to.y = 0;
            if (to.sqrMagnitude > 0.01f) Facing = to.normalized;
            transform.rotation = Quaternion.LookRotation(Facing);

            cooldowns[index] = Skills[index].Cooldown;
            SkillExecutor.Execute(this, Skills[index], PreferredTarget != null && !PreferredTarget.IsDead && PreferredTarget.Team != Team ? PreferredTarget : FindNearestEnemy());
            visual.PlayCast(Skills[index]);
            SkillUsed?.Invoke(this, index);
            AnySkillUsed?.Invoke(this, index);
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = Mathf.Max(0f, cooldowns[i] - dt);
            TickStatus(dt);

            if (IsDead) return;

            Vector3 velocity = Vector3.zero;
            if (CanAct && !IsStunned && dashTimer <= 0f)
            {
                float speed = CharacterRoster.MoveSpeed(Element) * (slowTimer > 0 ? slowFactor : 1f) * (HasteTimer > 0f ? 1.35f : 1f);
                velocity = moveInput * speed;
                if (FaceAim)
                {
                    Vector3 aim = AimPoint - transform.position; aim.y = 0;
                    if (aim.sqrMagnitude > 0.25f)
                    {
                        Facing = aim.normalized;
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Facing), 20f * dt);
                    }
                }
                else if (moveInput.sqrMagnitude > 0.01f)
                {
                    Facing = moveInput.normalized;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Facing), 15f * dt);
                }
            }

            velocity += externalVelocity;
            float decay = dashTimer > 0f ? 0f : 6f;
            externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, decay * dt);
            dashTimer -= dt;

            if (hoverTimer > 0f)
            {
                // Süzülme: zeminden belli yükseklikte yavaşça dalgalanarak kal
                hoverTimer -= dt;
                float target = SkillExecutor.GroundHeight(transform.position) + hoverHeight + Mathf.Sin(Time.time * 2.5f) * 0.25f;
                verticalVelocity = Mathf.Clamp((target - transform.position.y) * 4f, -6f, 9f);
            }
            else if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
            else verticalVelocity -= 22f * dt;
            velocity.y = verticalVelocity;
            controller.Move(velocity * dt);
            bool canMove = CanAct && !IsStunned;
            visual.SetMotion(canMove ? moveInput.magnitude : 0f, controller.isGrounded, transform.InverseTransformDirection(moveInput));
        }

        void TickStatus(float dt)
        {
            slowTimer -= dt;
            if (stunTimer > 0f) { stunTimer -= dt; visual.SetStunned(stunTimer > 0f); }
            if (shieldTimer > 0f)
            {
                shieldTimer -= dt;
                if (shieldTimer <= 0f) { shieldFactor = 1f; visual.SetShield(false); }
            }
            if (PowerTimer > 0f) PowerTimer -= dt;
            if (FogTimer > 0f) FogTimer -= dt;
            if (Streak > 0 && Time.time - lastKillTime > 5f) Streak = 0; // 5 sn eleme yoksa seri biter
            if (HasteTimer > 0f) HasteTimer -= dt;
            if (burnTimer > 0f && !IsDead)
            {
                burnTimer -= dt;
                ApplyDamage(burnDps * dt, burnSource != null ? burnSource.Element : Element.Fire, null, false);
            }
        }

        // ---------- Hasar ve etkiler ----------

        public void TakeHit(float baseDamage, Fighter attacker)
        {
            ApplyDamage(baseDamage, attacker != null ? attacker.Element : Element, attacker, true);
        }

        void ApplyDamage(float baseDamage, Element sourceElement, Fighter attacker, bool showPopup)
        {
            if (IsDead || baseDamage <= 0f) return;
            float dmg = baseDamage * ElementInfo.DamageMultiplier(sourceElement, Element) * CharacterRoster.Armor(Element) * shieldFactor
                        * (attacker != null && attacker.PowerTimer > 0f ? 1.35f : 1f);
            Health = Mathf.Max(0f, Health - dmg);
            Damaged?.Invoke(this, dmg);
            if (attacker != null)
            {
                LastAttacker = attacker;
                attacker.DamageDealt += dmg;
                attacker.Score += dmg / 20f;
                attacker.AddUlt(dmg * 0.11f); // ~900 hasarda ulti dolar
                AnyHit?.Invoke(attacker, this, dmg);
            }
            if (showPopup)
            {
                visual.FlashHit(dmg >= 120f);
                DamagePopup.Spawn(transform.position + Vector3.up * 2.3f, dmg, ElementInfo.DamageMultiplier(sourceElement, Element) > 1f);
            }
            if (Health <= 0f) Die();
        }

        void Die()
        {
            Deaths++;
            Streak = 0;
            var killer = LastAttacker != null && LastAttacker != this && LastAttacker.Team != Team ? LastAttacker : null;
            if (killer != null)
            {
                killer.Kills++;
                killer.Score += 10f;
                killer.AddUlt(25f);
                killer.Streak = Time.time - killer.lastKillTime <= 5f ? killer.Streak + 1 : 1;
                killer.lastKillTime = Time.time;
            }
            externalVelocity = Vector3.zero;
            burnTimer = 0f;
            visual.SetDead(true);
            Died?.Invoke(this);
            if (killer != null) AnyKill?.Invoke(killer, this, killer.Streak);
        }

        public bool IsGrounded => controller != null && controller.isGrounded;

        public void Jump()
        {
            if (IsDead || !CanAct || IsStunned || !controller.isGrounded) return;
            verticalVelocity = 8.5f;
            Sfx.Play("jump", transform.position, IsLocal ? 0.5f : 0.25f);
        }

        public void Heal(float amount, Fighter source = null)
        {
            if (IsDead) return;
            float before = Health;
            Health = Mathf.Min(MaxHealth, Health + amount);
            float healed = Health - before;
            if (source != null && healed > 0f)
            {
                source.HealingDone += healed;
                source.Score += healed / 20f;
                source.AddUlt(healed * 0.05f);
            }
        }

        public void ApplyStatus(StatusKind status, float duration, float power, Vector3 from, Fighter source)
        {
            if (IsDead) return;
            switch (status)
            {
                case StatusKind.Burn:
                    if (burnTimer <= 0f) VfxFactory.Aura(source != null ? source.Element : Element.Fire, transform, duration, 0.6f);
                    burnTimer = duration; burnDps = power; burnSource = source;
                    break;
                case StatusKind.Slow:
                    slowTimer = duration; slowFactor = Mathf.Clamp(power, 0.1f, 1f);
                    break;
                case StatusKind.Stun:
                    stunTimer = Mathf.Max(stunTimer, duration);
                    visual.SetStunned(true);
                    break;
                case StatusKind.Knockback:
                    Push((transform.position - from), power);
                    break;
                case StatusKind.Pull:
                    Push((from - transform.position), power);
                    break;
                case StatusKind.Knockup:
                    hoverTimer = 0f;                 // havada süzülen de düşer
                    verticalVelocity = power;
                    stunTimer = Mathf.Max(stunTimer, 0.6f);
                    visual.SetStunned(true);
                    break;
            }
        }

        public void Push(Vector3 dir, float strength)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.001f) dir = -Facing;
            externalVelocity += dir.normalized * strength;
        }

        public void StartShield(float duration, float factor)
        {
            shieldTimer = duration;
            shieldFactor = factor;
            visual.SetShield(true);
        }

        /// <summary>Havaya yüksel ve 'duration' saniye boyunca 'height' metre yükseklikte süzül.</summary>
        public void StartHover(float duration, float height)
        {
            hoverTimer = duration;
            hoverHeight = height;
        }

        /// <summary>Hedef noktaya kavisli zıplama. 'time' saniye sonra iner.</summary>
        public void StartLeap(Vector3 target, float time)
        {
            hoverTimer = 0f;
            Vector3 flat = target - transform.position; flat.y = 0;
            externalVelocity = flat / time;
            dashTimer = time;
            float dy = target.y - transform.position.y;
            verticalVelocity = 22f * time * 0.5f + dy / time;
            if (flat.sqrMagnitude > 0.01f) { Facing = flat.normalized; transform.rotation = Quaternion.LookRotation(Facing); }
        }

        public void StartDash(float speed, float duration)
        {
            Vector3 dir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : Facing;
            externalVelocity = dir * speed;
            dashTimer = duration;
        }
    }
}
