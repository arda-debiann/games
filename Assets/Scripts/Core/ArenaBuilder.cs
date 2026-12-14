using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// GEÇİCİ arena: yuvarlak taş zemin, çevre duvarı, siper olarak sütunlar, ışık ve elemente göre renkli köşe ateşleri.
    /// Gerçek arena modeli gelince bu sınıf yerine sahneye yerleştirilmiş model kullanılabilir.
    /// </summary>
    public static class ArenaBuilder
    {
        public const float Radius = 13f;

        public static Transform Build()
        {
            var root = new GameObject("Arena").transform;

            // Zemin
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "Ground";
            ground.transform.SetParent(root);
            ground.transform.localScale = new Vector3(Radius * 2f, 0.5f, Radius * 2f);
            ground.transform.position = new Vector3(0, -0.5f, 0);
            ground.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.32f, 0.31f, 0.33f), 0.25f);

            // İç halka deseni (zeminde hafif renk farkı)
            var inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(inner.GetComponent<Collider>());
            inner.transform.SetParent(root);
            inner.transform.localScale = new Vector3(8f, 0.02f, 8f);
            inner.transform.position = new Vector3(0, 0.005f, 0);
            inner.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.38f, 0.36f, 0.34f), 0.4f);

            // Dış zemin (arenanın dışı boş görünmesin)
            var outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(outer.GetComponent<Collider>());
            outer.transform.SetParent(root);
            outer.transform.localScale = Vector3.one * 12f;
            outer.transform.position = new Vector3(0, -0.6f, 0);
            outer.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.12f, 0.14f, 0.12f), 0.1f);

            // Çevre duvarı: halka şeklinde dizilmiş bloklar
            var wallMat = Mats.Lit(new Color(0.45f, 0.42f, 0.4f), 0.15f);
            int segments = 36;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = "Wall";
                w.transform.SetParent(root);
                w.transform.position = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Radius + 0.4f) + Vector3.up * 0.6f;
                w.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                w.transform.localScale = new Vector3(Radius * 2f * Mathf.PI / segments + 0.1f, 1.2f + (i % 3) * 0.25f, 0.8f);
                w.GetComponent<Renderer>().sharedMaterial = wallMat;
            }

            // Siper sütunları
            var pillarMat = Mats.Lit(new Color(0.5f, 0.47f, 0.43f), 0.2f);
            Vector3[] pillars = { new Vector3(5, 0, 5), new Vector3(-5, 0, -5), new Vector3(-6, 0, 4), new Vector3(6, 0, -4) };
            foreach (var p in pillars)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = "Pillar";
                c.transform.SetParent(root);
                c.transform.position = p + Vector3.up * 1.5f;
                c.transform.localScale = new Vector3(1.4f, 1.5f, 1.4f);
                c.GetComponent<Renderer>().sharedMaterial = pillarMat;
            }

            // Dört köşede element meşaleleri (dekor)
            var els = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air };
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Radius - 0.8f);
                var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stand.transform.SetParent(root);
                stand.transform.position = pos + Vector3.up * 0.6f;
                stand.transform.localScale = new Vector3(0.5f, 0.6f, 0.5f);
                stand.GetComponent<Renderer>().sharedMaterial = wallMat;
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(root);
                orb.transform.position = pos + Vector3.up * 1.45f;
                orb.transform.localScale = Vector3.one * 0.5f;
                orb.GetComponent<Renderer>().sharedMaterial = Mats.Lit(ElementInfo.MainColor(els[i]), 0.9f, ElementInfo.GlowColor(els[i]));
                VfxFactory.Aura(els[i], orb.transform, float.PositiveInfinity, 0.25f);
            }

            SetupLighting();
            return root;
        }

        static void SetupLighting()
        {
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun.color = new Color(1f, 0.94f, 0.85f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Hard; // mobil için yumuşak gölge kapalı

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.33f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.13f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.1f, 0.11f, 0.15f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 70f;
        }

        public static Vector3 SpawnPoint(int team) => team == 0 ? new Vector3(0, 0, -8) : new Vector3(0, 0, 8);
    }
}
