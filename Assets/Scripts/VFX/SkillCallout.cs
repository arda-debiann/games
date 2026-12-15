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
        float lift;   // aynı kişinin önceki yazısı yukarı kayar, üst üste binmesin
        static readonly System.Collections.Generic.List<SkillCallout> active = new System.Collections.Generic.List<SkillCallout>();

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        public static void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) if (active[i] != null) Destroy(active[i].gameObject);
            active.Clear();
        }

        public static void Spawn(Fighter caster, string skillName, bool ultimate)
        {
            if (CharacterVisual.HideOverhead) return;
            // Aynı kişinin eski yazısı: yukarı it ve hızla soldur; ikiden fazlasını sil
            int count = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var o = active[i];
                if (o == null || o.follow != caster.transform) continue;
                o.lift += 0.75f;
                o.t = Mathf.Max(o.t, 0.9f);
                if (++count >= 2) Destroy(o.gameObject);
            }
            var go = new GameObject("SkillCallout");
            var tm = go.AddComponent<TextMesh>();
            tm.text = skillName.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            tm.font = Ui.DefaultFont;
            tm.fontSize = 64;
            tm.characterSize = ultimate ? 0.048f : 0.04f;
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
            // İlk "pat" büyümesi de uzaklığa göre: yakındaki karakterde ekranı kaplamasın
            var cam0 = Camera.main;
            float k0 = cam0 != null ? Mathf.Clamp(Vector3.Distance(cam0.transform.position, go.transform.position) / 14f, 0.2f, 1.6f) : 1f;
            go.transform.localScale = Vector3.one * 1.15f * k0;
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            if (follow != null) transform.position = follow.position + Vector3.up * (3.1f + lift + t * 0.5f);
            // Önce büyük "pat" diye çıkar, sonra normale iner
            var cam = Camera.main;
            // Uzaklığa göre ölçek: ekranda hep aynı, makul boyutta kalsın (yakındaki yazı ekranı kaplamasın)
            float distK = cam != null ? Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / 14f, 0.2f, 1.6f) : 1f;
            transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, baseScale * distK, Time.deltaTime * 12f);
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
                // Ekran kenarında kesilmesin ve ekranın %30'undan geniş olmasın: gerçek yazı sınırlarına göre küçült/kaydır
                var mr = text.GetComponent<MeshRenderer>();
                Vector3 vp = cam.WorldToViewportPoint(transform.position);
                if (vp.z > 0f && mr != null)
                {
                    var b = mr.bounds;
                    Vector3 right = cam.transform.right * b.extents.magnitude;
                    float l = cam.WorldToViewportPoint(b.center - right).x, r = cam.WorldToViewportPoint(b.center + right).x;
                    float width = Mathf.Abs(r - l) * 0.85f; // extents çapraz: yaklaşık genişlik
                    if (width > 0.3f) { transform.localScale *= 0.3f / width; width = 0.3f; }
                    float half = width * 0.5f + 0.05f;
                    float cx = Mathf.Clamp(vp.x, half, 1f - half), cy = Mathf.Clamp(vp.y, 0.08f, 0.76f); // üstteki can barlarının altında kalsın
                    if (!Mathf.Approximately(cx, vp.x) || !Mathf.Approximately(cy, vp.y))
                        transform.position = cam.ViewportToWorldPoint(new Vector3(cx, cy, vp.z));
                }
            }
            var c = color; c.a = 0.9f * (1f - Mathf.Clamp01((t - 1.0f) / 0.4f));
            text.color = c;
            if (t > 1.4f) Destroy(gameObject);
        }
    }
}
