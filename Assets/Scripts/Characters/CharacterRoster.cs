namespace Oyun
{
    /// <summary>Dört karakterin yetenek listesi. Denge değerleri tamamen ilk tahmin.</summary>
    public static class CharacterRoster
    {
        public static SkillDef[] SkillsFor(Element e) => e switch
        {
            Element.Fire => new[]
            {
                new SkillDef { Name = "Ateş Topu", Kind = SkillKind.Projectile, Damage = 55, Cooldown = 0.6f, Speed = 18, Radius = 0.45f, Range = 14, Status = StatusKind.Burn, Duration = 3, Power = 10 },
                new SkillDef { Name = "Alev Halkası", Kind = SkillKind.SelfBurst, Damage = 110, Cooldown = 6, Radius = 4, Range = 3.5f, Status = StatusKind.Knockback, Power = 9 },
                new SkillDef { Name = "Meteor", Kind = SkillKind.TargetArea, Damage = 230, Cooldown = 12, Radius = 3, Range = 16, Delay = 1.0f, Status = StatusKind.Burn, Duration = 3, Power = 15, IsUltimate = true },
            },
            Element.Water => new[]
            {
                new SkillDef { Name = "Su Mermisi", Kind = SkillKind.Projectile, Damage = 48, Cooldown = 0.6f, Speed = 17, Radius = 0.45f, Range = 14, Status = StatusKind.Slow, Duration = 2, Power = 0.6f },
                new SkillDef { Name = "Gelgit Dalgası", Kind = SkillKind.Cone, Damage = 120, Cooldown = 7, Radius = 7, Range = 6.5f, Power = 14, Status = StatusKind.Knockback },
                new SkillDef { Name = "Şifa Pınarı", Kind = SkillKind.Heal, Damage = 0, Cooldown = 14, Power = 260, Range = 999, IsUltimate = true },
            },
            Element.Earth => new[]
            {
                new SkillDef { Name = "Kaya Fırlat", Kind = SkillKind.Projectile, Damage = 80, Cooldown = 0.9f, Speed = 13, Radius = 0.6f, Range = 13 },
                new SkillDef { Name = "Deprem", Kind = SkillKind.SelfBurst, Damage = 90, Cooldown = 8, Radius = 5, Range = 4.5f, Status = StatusKind.Stun, Duration = 1.2f },
                new SkillDef { Name = "Taş Kalkan", Kind = SkillKind.Shield, Damage = 0, Cooldown = 12, Duration = 4, Power = 0.5f, Range = 999, IsUltimate = true },
            },
            _ => new[]
            {
                new SkillDef { Name = "Rüzgar Bıçağı", Kind = SkillKind.Projectile, Damage = 38, Cooldown = 0.45f, Speed = 26, Radius = 0.4f, Range = 15 },
                new SkillDef { Name = "Rüzgar Atılımı", Kind = SkillKind.Dash, Damage = 40, Cooldown = 4, Speed = 28, Duration = 0.25f, Radius = 1.2f, Range = 999 },
                new SkillDef { Name = "Kasırga", Kind = SkillKind.TargetArea, Damage = 170, Cooldown = 11, Radius = 3.5f, Range = 15, Delay = 0.5f, Duration = 2.0f, Power = 7, Status = StatusKind.Pull, IsUltimate = true },
            },
        };

        public const float MaxHealth = 1000f;

        public static float MoveSpeed(Element e) => e switch
        {
            Element.Air => 7.2f,
            Element.Earth => 5.4f,
            _ => 6.2f,
        };

        /// <summary>Kaya (toprak) tanktır: aldığı tüm hasar biraz azalır.</summary>
        public static float Armor(Element e) => e == Element.Earth ? 0.85f : 1f;
    }
}
