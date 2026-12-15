using UnityEngine;

namespace Oyun
{
    /// <summary>Vuruşta karakterin üstünde yükselen hasar sayısı (dünya uzayında TextMesh, ek paket gerektirmez).</summary>
    public class DamagePopup : MonoBehaviour
    {
        float t, amount;
        TextMesh text;
        Color color;
        bool strong;
        static readonly System.Collections.Generic.List<DamagePopup> active = new System.Collections.Generic.List<DamagePopup>();
        static readonly System.Collections.Generic.Stack<DamagePopup> free = new System.Collections.Generic.Stack<DamagePopup>();
        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        public static void Spawn(Vector3 pos, float amount, bool strong)
        {
            // Aynı yere kısa sürede gelen vuruşlar tek sayıda toplanır (sayılar üst üste yığılmasın)
            foreach (var o in active)
            {
                if (o == null || o.t > 0.45f) continue;
                Vector3 d = o.transform.position - pos; d.y = 0f;
                if (d.sqrMagnitude > 1.8f * 1.8f) continue;
                o.amount += amount;
                o.strong |= strong;
                o.t = 0f;
                o.text.text = Mathf.RoundToInt(o.amount).ToString() + (o.strong ? "!" : "");
                o.color = o.strong ? new Color(1f, 0.85f, 0.2f) : Color.white;
                o.transform.localScale = Vector3.one * 1.35f;
                return;
            }
            // Havuzdan al (her vuruşta yeni obje yaratıp silmek yerine)
            DamagePopup p = null;
            while (free.Count > 0 && p == null) p = free.Pop();
            TextMesh tm;
            if (p == null)
            {
                var go = new GameObject("DamagePopup");
                tm = go.AddComponent<TextMesh>();
                tm.fontSize = 64;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontStyle = FontStyle.Bold;
                tm.font = Ui.DefaultFont;
                go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
                p = go.AddComponent<DamagePopup>();
                p.text = tm;
            }
            tm = p.text;
            p.t = 0f;
            p.transform.position = pos + new Vector3(Random.Range(-0.4f, 0.4f), 0, 0);
            p.transform.localScale = Vector3.one;
            p.gameObject.SetActive(true);
            tm.text = Mathf.RoundToInt(amount).ToString() + (strong ? "!" : "");
            tm.characterSize = strong ? 0.13f : 0.1f;
            p.amount = amount;
            p.strong = strong;
            p.color = strong ? new Color(1f, 0.85f, 0.2f) : Color.white;
            tm.color = p.color;
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            transform.position += Vector3.up * (1.5f * Time.deltaTime);
            var cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
                // Uzaklık ne olursa olsun ekranda aynı (küçük) boyutta görünsün
                float dist = Vector3.Distance(cam.transform.position, transform.position);
                float target = Mathf.Clamp(dist / 10f, 0.45f, 2.2f);
                transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, target, Time.deltaTime * 14f);
            }
            var c = color; c.a = 1f - Mathf.Clamp01((t - 0.4f) / 0.4f);
            text.color = c;
            if (t > 0.8f) { gameObject.SetActive(false); free.Push(this); }
        }
    }
}
