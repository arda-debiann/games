using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Omuz üstü (third-person) kamera: karakterin arkasında ve hafif sağında durur.
    /// Bakış: telefonda ekranın sağ yarısında parmak kaydırma, bilgisayarda fare.
    /// Duvarın arkasına girince kamera öne yaklaşır (duvarın içinden görmez).
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public float Distance = 4.2f;
        public Vector3 Shoulder = new Vector3(0.75f, 1.65f, 0f); // sağ omuz
        public float MinPitch = -35f, MaxPitch = 60f;
        public float Yaw, Pitch = 10f;

        public Camera Cam { get; private set; }
        float recoil;
        float currentDistance;
        Fighter self;

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Collider[] overlaps = new Collider[8];
        Fighter targetFighter;
        float deathBlend;

        static bool PivotBlocked(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p, 0.3f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlaps[i].GetComponent<Fighter>() == null) return true;
            return false;
        }

        public static ThirdPersonCamera Setup()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 650f; // uzaktaki dağlar görünsün
            cam.clearFlags = CameraClearFlags.Skybox;

            var rig = new GameObject("CameraRig");
            cam.transform.SetParent(rig.transform, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            if (cam.GetComponent<CameraShake>() == null) cam.gameObject.AddComponent<CameraShake>();
            var tpc = rig.AddComponent<ThirdPersonCamera>();
            tpc.Cam = cam;
            rig.transform.position = new Vector3(0, 4, -10);
            return tpc;
        }

        /// <summary>Sonuç ekranı: karaktere yakından bakar (ölü olsa bile ölüm kamerasına geçmez).</summary>
        public bool Showcase { get => showcase; set { showcase = value; showFront = Vector3.zero; } }
        bool showcase;
        Vector3 showFront;

        public void SnapBehind(Transform target)
        {
            Target = target;
            self = target != null ? target.GetComponent<Fighter>() : null;
            if (target != null) Yaw = target.eulerAngles.y;
            Pitch = 8f;
            currentDistance = Distance;
        }

        public void AddLook(Vector2 deltaDegrees)
        {
            Yaw += deltaDegrees.x;
            Pitch = Mathf.Clamp(Pitch - deltaDegrees.y, MinPitch, MaxPitch);
        }

        /// <summary>Atış yapınca kamera hafif yukarı seker (geri tepme hissi).</summary>
        public void Kick(float amount) => recoil += amount;

        void LateUpdate()
        {
            if (Target == null) return;
            if (Showcase)
            {
                // Sonuç ekranı: karaktere önden bak, karakter ekranın sol tarafında kalsın (sağda istatistik paneli var)
                if (targetFighter == null || targetFighter.transform != Target) targetFighter = Target.GetComponent<Fighter>();
                Vector3 front = targetFighter != null && targetFighter.Visual != null ? targetFighter.Visual.BodyForward() : Target.forward;
                front.y = 0f;
                // Yön yumuşak değişsin (animasyon sallanınca kamera titremesin)
                showFront = showFront.sqrMagnitude < 0.01f ? front : Vector3.Slerp(showFront, front, Time.unscaledDeltaTime * 3f);
                front = showFront; front.y = 0f;
                if (front.sqrMagnitude < 0.01f) front = Vector3.forward;
                front.Normalize();
                Vector3 camRight = Vector3.Cross(Vector3.up, -front);
                Vector3 want = Target.position + front * 3.6f + Vector3.up * 1.6f - camRight * 0.4f;
                Vector3 look = Target.position + Vector3.up * 1.15f + camRight * 1.5f;
                transform.position = Vector3.Lerp(transform.position, want, Time.unscaledDeltaTime * 4f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - transform.position), Time.unscaledDeltaTime * 4f);
                return;
            }
            float r = recoil;
            recoil = Mathf.Lerp(recoil, 0f, Time.deltaTime * 12f);

            // Ölünce kamera yukarı ve geri çekilir (cesedin üstündeki kaya/ateş ekranı kapatmasın)
            if (targetFighter == null || targetFighter.transform != Target) targetFighter = Target.GetComponent<Fighter>();
            float deathK = !Showcase && targetFighter != null && targetFighter.IsDead ? 1f : 0f;
            deathBlend = Mathf.MoveTowards(deathBlend, deathK, Time.deltaTime * 1.5f);

            Quaternion rot = Quaternion.Euler(Mathf.Lerp(Pitch - r, 40f, deathBlend), Yaw, 0f);
            Vector3 pivot = Target.position + Vector3.up * (Shoulder.y + deathBlend * 2.5f) + rot * new Vector3(Shoulder.x * (1f - deathBlend), 0, 0);
            // Eksen noktası bir kayanın/duvarın içindeyse yukarı kaldır
            for (int k = 0; k < 8 && PivotBlocked(pivot); k++)
                pivot += Vector3.up * 0.5f;
            Vector3 back = rot * Vector3.back;

            // Kamera ile karakter arasına duvar girerse yaklaş
            float wanted = Distance + deathBlend * 4f;
            int n = Physics.SphereCastNonAlloc(pivot, 0.25f, back, hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.GetComponent<Fighter>() != null) continue;
                wanted = Mathf.Min(wanted, Mathf.Max(0.6f, hits[i].distance));
            }
            currentDistance = wanted < currentDistance ? wanted : Mathf.Lerp(currentDistance, wanted, Time.deltaTime * 6f);

            transform.position = pivot + back * currentDistance;
            transform.rotation = rot;
        }

        /// <summary>Ekranın ortasındaki nişangâhın dünyada gösterdiği nokta.</summary>
        public Vector3 AimPoint(out Fighter aimedFighter)
        {
            aimedFighter = null;
            var ray = new Ray(transform.position, transform.forward);
            int n = Physics.RaycastNonAlloc(ray, hits, 200f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 point = ray.origin + ray.direction * 80f;
            for (int i = 0; i < n; i++)
            {
                var f = hits[i].collider.GetComponent<Fighter>();
                if (f != null && f == self) continue;
                // kameranın arkasındaki karakterin önündeki engelleri sayma
                if (hits[i].distance < currentDistance * 0.5f) continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    point = hits[i].point;
                    aimedFighter = f;
                }
            }
            return point;
        }
    }
}
