using UnityEngine;

namespace Oyun
{
    /// <summary>Vuruşta karakterin üstünde yükselen hasar sayısı (dünya uzayında TextMesh, ek paket gerektirmez).</summary>
    public class DamagePopup : MonoBehaviour
    {
        float t;
        TextMesh text;
        Color color;

        public static void Spawn(Vector3 pos, float amount, bool strong)
        {
            var go = new GameObject("DamagePopup");
            go.transform.position = pos + new Vector3(Random.Range(-0.4f, 0.4f), 0, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = Mathf.RoundToInt(amount).ToString() + (strong ? "!" : "");
            tm.characterSize = strong ? 0.13f : 0.1f;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.font = Ui.DefaultFont;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            var p = go.AddComponent<DamagePopup>();
            p.text = tm;
            p.color = strong ? new Color(1f, 0.85f, 0.2f) : Color.white;
            tm.color = p.color;
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            transform.position += Vector3.up * (1.5f * Time.deltaTime);
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            var c = color; c.a = 1f - Mathf.Clamp01((t - 0.4f) / 0.4f);
            text.color = c;
            if (t > 0.8f) Destroy(gameObject);
        }
    }
}
