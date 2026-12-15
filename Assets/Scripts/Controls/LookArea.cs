using UnityEngine;
using UnityEngine.EventSystems;

namespace Oyun
{
    /// <summary>Ekranın sağ yarısı: parmağı kaydırınca kamera döner. Birden çok parmağı ayırt eder.</summary>
    public class LookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float Sensitivity = 0.16f; // derece / piksel (1080p referans)
        Vector2 accumulated;
        int pointerId = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId == int.MinValue) pointerId = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            float scale = 1080f / Mathf.Max(1, Screen.height);
            accumulated += e.delta * scale * Sensitivity;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) pointerId = int.MinValue;
        }

        /// <summary>Son okumadan beri biriken bakış hareketi (derece).</summary>
        public Vector2 Consume()
        {
            var v = accumulated;
            accumulated = Vector2.zero;
            return v;
        }
    }
}
