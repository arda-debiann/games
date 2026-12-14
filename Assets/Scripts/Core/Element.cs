using UnityEngine;

namespace Oyun
{
    /// <summary>Oyundaki dört element.</summary>
    public enum Element { Fire, Water, Earth, Air }

    /// <summary>Element isimleri, renkleri ve üstünlük kuralları.</summary>
    public static class ElementInfo
    {
        public const float AdvantageMultiplier = 1.25f;    // güçlü olduğu elemente +%25
        public const float DisadvantageMultiplier = 0.85f; // zayıf olduğu elemente -%15

        public static string ElementName(Element e) => e switch
        {
            Element.Fire => "Ateş",
            Element.Water => "Su",
            Element.Earth => "Toprak",
            _ => "Hava",
        };

        public static string HeroName(Element e) => e switch
        {
            Element.Fire => "Kor",
            Element.Water => "Dalga",
            Element.Earth => "Kaya",
            _ => "Esinti",
        };

        /// <summary>Ana renk (karakter gövdesi, arayüz).</summary>
        public static Color MainColor(Element e) => e switch
        {
            Element.Fire => new Color(1f, 0.38f, 0.08f),
            Element.Water => new Color(0.15f, 0.55f, 1f),
            Element.Earth => new Color(0.55f, 0.38f, 0.2f),
            _ => new Color(0.75f, 0.95f, 0.95f),
        };

        /// <summary>Efektlerin parlak (HDR) rengi. 1'den büyük değerler bloom ile parlar.</summary>
        public static Color GlowColor(Element e) => e switch
        {
            Element.Fire => new Color(4f, 1.3f, 0.25f),
            Element.Water => new Color(0.4f, 1.6f, 4f),
            Element.Earth => new Color(1.6f, 1.05f, 0.45f),
            _ => new Color(1.8f, 2.6f, 2.6f),
        };

        /// <summary>Su > Ateş > Hava > Toprak > Su</summary>
        public static Element Beats(Element e) => e switch
        {
            Element.Water => Element.Fire,
            Element.Fire => Element.Air,
            Element.Air => Element.Earth,
            _ => Element.Water,
        };

        public static float DamageMultiplier(Element attacker, Element defender)
        {
            if (Beats(attacker) == defender) return AdvantageMultiplier;
            if (Beats(defender) == attacker) return DisadvantageMultiplier;
            return 1f;
        }
    }
}
