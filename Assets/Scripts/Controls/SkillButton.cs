using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Oyun
{
    /// <summary>Yetenek düğmesi. Basıldığı an yeteneği kullanır; üstündeki koyu dolgu bekleme süresini gösterir.</summary>
    public class SkillButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Image Icon;
        public Image Glyph;          // yetenek ikonu (beyaz şekil)
        public Text KeyHint;         // bilgisayarda tuş ipucu
        public Image CooldownFill;   // Filled tipinde
        public Text Label;
        public Text CooldownText;
        public Action Pressed;

        /// <summary>Parmak düğmenin üstünde mi (basılı tutunca seri atış için).</summary>
        public bool Held { get; private set; }

        public void OnPointerUp(PointerEventData e) => Held = false;
        void OnDisable() => Held = false;

        public void OnPointerDown(PointerEventData e)
        {
            Held = true;
            Pressed?.Invoke();
            transform.localScale = Vector3.one * 0.9f;
        }

        void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, Time.unscaledDeltaTime * 12f);
        }

        public void SetCooldown(float fraction, float remaining)
        {
            CooldownFill.fillAmount = fraction;
            CooldownText.text = remaining > 0.05f && remaining >= 1f ? Mathf.CeilToInt(remaining).ToString() : "";
        }
    }
}
