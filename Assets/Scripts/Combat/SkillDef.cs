namespace Oyun
{
    public enum SkillKind
    {
        Projectile,  // mermi fırlatır
        SelfBurst,   // karakterin çevresinde patlama
        TargetArea,  // rakibin bulunduğu yere gecikmeli alan saldırısı (meteor, kasırga)
        Cone,        // önüne geniş dalga
        Heal,        // can yenileme
        Shield,      // hasar azaltma
        Dash,        // hızlı atılma
    }

    public enum StatusKind { None, Burn, Slow, Stun, Knockback, Pull }

    /// <summary>Bir yeteneğin tüm ayarları. Dengeleme için değerleri CharacterRoster'dan değiştir.</summary>
    [System.Serializable]
    public class SkillDef
    {
        public string Name;
        public SkillKind Kind;
        public float Damage;
        public float Cooldown;
        public float Range = 12f;     // bot ne zaman kullanacağına karar verirken bakar
        public float Radius = 1f;     // alan büyüklüğü / mermi çarpışma yarıçapı
        public float Speed = 15f;     // mermi veya atılma hızı
        public float Delay;           // TargetArea için düşme gecikmesi
        public float Duration;        // etki süresi (yanma, yavaşlama, kalkan...)
        public float Power;           // itme gücü, yavaşlatma oranı vb.
        public StatusKind Status;
        public bool IsUltimate;
    }
}
