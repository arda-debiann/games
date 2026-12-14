using UnityEngine;
using UnityEngine.EventSystems;

namespace Oyun
{
    /// <summary>
    /// Ekranın sol yarısında parmağın değdiği yerde beliren sanal joystick.
    /// Value: x = sağ/sol, y = ileri/geri (-1..1).
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Background;
        public RectTransform Knob;
        public float Radius = 110f;

        public Vector2 Value { get; private set; }
        Vector2 restPos;
        RectTransform area;

        void Start()
        {
            area = (RectTransform)transform;
            restPos = Background.anchoredPosition;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)Background.parent, e.position, e.pressEventCamera, out var local))
                Background.localPosition = local;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Background, e.position, e.pressEventCamera, out var local)) return;
            Vector2 v = Vector2.ClampMagnitude(local, Radius);
            Knob.anchoredPosition = v;
            Value = v / Radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            Value = Vector2.zero;
            Knob.anchoredPosition = Vector2.zero;
            Background.anchoredPosition = restPos;
        }
    }
}
