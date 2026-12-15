namespace Oyun
{
    /// <summary>Dört karakterin yetenek listesi. Denge değerleri tamamen ilk tahmin.</summary>
    public static class CharacterRoster
    {
        // Sıra her karakterde aynı: 0 temel saldırı, 1 ve 2 özel yetenek, 3 kaçış/hareket, 4 ulti.
        public const int SkillCount = 5;

        public static SkillDef[] SkillsFor(Element e) => e switch
        {
            Element.Fire => new[]
            {
                new SkillDef { Name = "Ateş Topu", Kind = SkillKind.Projectile, Damage = 55, Cooldown = 0.6f, Speed = 18, Radius = 0.45f, Range = 14, Status = StatusKind.Burn, Duration = 3, Power = 10, Description = "Yere düşerse kısa süre yanar" },
                new SkillDef { Name = "Ateş Hançerleri", Kind = SkillKind.MultiShot, Damage = 38, Cooldown = 4, Speed = 24, Radius = 0.3f, Range = 13, Count = 5, Spread = 28, Description = "Yelpaze gibi 5 alev hançeri" },
                new SkillDef { Name = "Alev Halkası", Kind = SkillKind.SelfBurst, Damage = 110, Cooldown = 7, Radius = 4, Range = 3.5f, Status = StatusKind.Knockback, Power = 9, Description = "Çevreni patlatır, yer yanar" },
                new SkillDef { Name = "Alev Atılımı", Kind = SkillKind.Dash, Damage = 30, Cooldown = 5, Speed = 26, Duration = 0.25f, Radius = 1.1f, Range = 999, Description = "Arkanda yanan iz bırakır" },
                new SkillDef { Name = "Meteor Yağmuru", Kind = SkillKind.TargetArea, Damage = 300, Cooldown = 1, Radius = 8, Range = 18, Delay = 1.2f, IsUltimate = true, Description = "ULTİ: 8 m alana meteor yağmuru (3 dalga x 100)" },
            },
            Element.Water => new[]
            {
                new SkillDef { Name = "Su Mermisi", Kind = SkillKind.Projectile, Damage = 48, Cooldown = 0.6f, Speed = 17, Radius = 0.45f, Range = 14, Status = StatusKind.Slow, Duration = 2, Power = 0.6f, Description = "Vurduğunu yavaşlatır" },
                new SkillDef { Name = "Gelgit Dalgası", Kind = SkillKind.Cone, Damage = 120, Cooldown = 7, Radius = 7, Range = 6.5f, Power = 14, Status = StatusKind.Knockback, Description = "Önündekileri savurur" },
                new SkillDef { Name = "Su Sütunu", Kind = SkillKind.TargetArea, Damage = 130, Cooldown = 8, Radius = 2.2f, Range = 15, Delay = 0.45f, Status = StatusKind.Knockup, Power = 11, Description = "Yerden fışkırır, havaya fırlatır" },
                new SkillDef { Name = "Akıntı", Kind = SkillKind.Dash, Damage = 25, Cooldown = 4.5f, Speed = 24, Duration = 0.3f, Radius = 1.2f, Range = 999, Description = "Su gibi kayarak kaç" },
                new SkillDef { Name = "Dev Dalga", Kind = SkillKind.Cone, Damage = 200, Cooldown = 1, Radius = 16, Range = 14, Duration = 2, Power = 0.5f, IsUltimate = true, Description = "ULTİ: dev dalga, 2 sn yavaşlatır, değdiği dostları iyileştirir" },
            },
            Element.Earth => new[]
            {
                new SkillDef { Name = "Kaya Fırlat", Kind = SkillKind.Projectile, Damage = 80, Cooldown = 0.9f, Speed = 13, Radius = 0.6f, Range = 13, Description = "Yerden kopan ağır kaya" },
                new SkillDef { Name = "Deprem", Kind = SkillKind.SelfBurst, Damage = 90, Cooldown = 8, Radius = 5, Range = 4.5f, Status = StatusKind.Stun, Duration = 1.2f, Description = "Sivri kayalar, sersemletir" },
                new SkillDef { Name = "Kaya Duvarı", Kind = SkillKind.Wall, Damage = 0, Cooldown = 9, Radius = 5f, Range = 14, Duration = 6, Description = "Nişan aldığın yere siper duvar" },
                new SkillDef { Name = "Toprak Sıçrayışı", Kind = SkillKind.Leap, Damage = 100, Cooldown = 7, Radius = 3f, Range = 13, Duration = 0.7f, Status = StatusKind.Knockback, Power = 8, Description = "Zıpla ve yere çakıl" },
                new SkillDef { Name = "Yerin Uyanışı", Kind = SkillKind.TargetArea, Damage = 250, Cooldown = 1, Radius = 5, Range = 15, Delay = 0.8f, Status = StatusKind.Knockup, Power = 9, IsUltimate = true, Description = "ULTİ: yerden dev kaya sütunları fırlar" },
            },
            _ => new[]
            {
                new SkillDef { Name = "Rüzgar Bıçağı", Kind = SkillKind.Projectile, Damage = 38, Cooldown = 0.45f, Speed = 26, Radius = 0.4f, Range = 15, Description = "Çok hızlı, seri atış" },
                new SkillDef { Name = "Hava Patlaması", Kind = SkillKind.Cone, Damage = 70, Cooldown = 6, Radius = 6, Range = 5.5f, Power = 20, Status = StatusKind.Knockback, Description = "Rakipleri uzağa savurur" },
                new SkillDef { Name = "Yükselen Akım", Kind = SkillKind.Hover, Damage = 0, Cooldown = 10, Duration = 4f, Power = 4f, Range = 999, Description = "Havalan ve yukarıdan saldır" },
                new SkillDef { Name = "Rüzgar Atılımı", Kind = SkillKind.Dash, Damage = 40, Cooldown = 3.5f, Speed = 30, Duration = 0.25f, Radius = 1.2f, Range = 999, Description = "Çok hızlı atılma" },
                new SkillDef { Name = "Büyük Kasırga", Kind = SkillKind.TargetArea, Damage = 175, Cooldown = 1, Radius = 5, Range = 15, Delay = 0.6f, Duration = 2.5f, Power = 9, Status = StatusKind.Pull, IsUltimate = true, Description = "ULTİ: rakipleri merkeze çeker ve parçalar" },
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
