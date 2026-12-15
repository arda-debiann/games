using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Özel yetenek veya ulti kullanılınca karakterin üstünde büyük harflerle yeteneğin adı belirir
    /// (ör. "METEOR"). Kim neyi kullandı, uzaktan da anlaşılsın.
    /// </summary>
    public class SkillCallout : MonoBehaviour
    {
        float t;
        TextMesh text;
        Color color;
        Transform follow;
        float baseScale;

        public static void Spawn(Fighter caster, string skillName, bool ultimate)
        {
            var go = new GameObject("SkillCallout");
            var tm = go.AddComponent<TextMesh>();
            tm.text = skillName.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            tm.font = Ui.DefaultFont;
            tm.fontSize = 64;
            tm.characterSize = ultimate ? 0.075f : 0.055f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.BoldAndItalic;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var c = go.AddComponent<SkillCallout>();
            c.text = tm;
            c.follow = caster.transform;
            c.color = Color.Lerp(ElementInfo.GlowColor(caster.Element), Color.white, 0.35f);
            c.baseScale = 1f;
            tm.color = c.color;
            go.transform.position = caster.transform.position + Vector3.up * 3.1f;
            go.transform.localScale = Vector3.one * 1.6f;
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            if (follow != null) transform.position = follow.position + Vector3.up * (3.1f + t * 0.5f);
            // Önce büyük "pat" diye çıkar, sonra normale iner
            transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, baseScale, Time.deltaTime * 12f);
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            var c = color; c.a = 1f - Mathf.Clamp01((t - 1.0f) / 0.4f);
            text.color = c;
            if (t > 1.4f) Destroy(gameObject);
        }
    }
}
