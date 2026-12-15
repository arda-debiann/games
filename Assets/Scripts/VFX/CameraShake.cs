using UnityEngine;

namespace Oyun
{
    /// <summary>Büyük vuruşlarda kamerayı kısa süre sarsar. CameraRig üzerindeki kamera çocuğuna eklenir.</summary>
    public class CameraShake : MonoBehaviour
    {
        static CameraShake instance;
        float timer, strength;
        Vector3 basePos;

        void Awake() { instance = this; basePos = transform.localPosition; }

        public static void Shake(float duration, float amount)
        {
            if (instance == null) return;
            instance.timer = Mathf.Max(instance.timer, duration);
            instance.strength = Mathf.Max(instance.strength, amount);
        }

        void LateUpdate()
        {
            if (timer > 0f)
            {
                timer -= Time.deltaTime;
                transform.localPosition = basePos + Random.insideUnitSphere * strength * Mathf.Clamp01(timer * 4f);
                if (timer <= 0f) strength = 0f;
            }
            else transform.localPosition = basePos;
        }
    }
}
