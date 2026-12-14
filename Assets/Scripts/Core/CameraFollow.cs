using UnityEngine;

namespace Oyun
{
    /// <summary>Yukarıdan eğik bakan kamera. Oyuncuyu ve rakibi birlikte görmeye çalışır.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform Target;
        public Transform Enemy;
        public Vector3 Offset = new Vector3(0, 15f, -11f);

        void LateUpdate()
        {
            if (Target == null) return;
            Vector3 focus = Target.position;
            float extra = 0f;
            if (Enemy != null)
            {
                focus = Vector3.Lerp(Target.position, Enemy.position, 0.3f);
                extra = Mathf.Clamp((Enemy.position - Target.position).magnitude - 8f, 0f, 10f) * 0.4f;
            }
            Vector3 desired = focus + Offset * (1f + extra / Offset.magnitude);
            transform.position = Vector3.Lerp(transform.position, desired, Time.deltaTime * 5f);
            transform.rotation = Quaternion.LookRotation(focus + Vector3.up - transform.position);
        }

        public static CameraFollow Setup()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.11f, 0.15f);
            cam.farClipPlane = 120f;

            var rig = new GameObject("CameraRig");
            cam.transform.SetParent(rig.transform, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            if (cam.GetComponent<CameraShake>() == null) cam.gameObject.AddComponent<CameraShake>();
            var follow = rig.AddComponent<CameraFollow>();
            rig.transform.position = new Vector3(0, 15, -19);
            return follow;
        }
    }
}
