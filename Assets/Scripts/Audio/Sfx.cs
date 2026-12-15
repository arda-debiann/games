using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Oyunun bütün sesleri. Hiç ses dosyası gerektirmez: sesler oyun açılınca kodla sentezlenir
    /// (gürültü + filtre + zarf). Resources/Oyun/Audio/{isim} altında gerçek bir ses dosyası varsa onu tercih eder,
    /// yani ileride daha iyi sesler bulunursa sadece klasöre koymak yeterli.
    ///
    /// İsimler: fire_cast, water_cast, earth_cast, air_cast, explosion, splash, rock_hit, wind_hit, hit, crit,
    /// jump, dash, ult, death, ui_click, ui_hover, beep, go, win, lose, wind_loop
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        static Sfx instance;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource ambient;
        int next;

        /// <summary>Ana ses seviyesi (0..1), ayarlardan.</summary>
        public static float Volume
        {
            get => PlayerPrefs.GetFloat("oyun_volume", 0.8f);
            set { PlayerPrefs.SetFloat("oyun_volume", Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
        }

        public static void Init()
        {
            if (instance != null) return;
            var go = new GameObject("Sfx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Sfx>();
            AudioListener.volume = Volume;
            for (int i = 0; i < 24; i++)
            {
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 6f;
                src.maxDistance = 70f;
                src.dopplerLevel = 0f;
                instance.pool.Add(src);
            }
            // Rüzgar ortam sesi (arenada sürekli, hafif)
            instance.ambient = go.AddComponent<AudioSource>();
            instance.ambient.clip = Get("wind_loop");
            instance.ambient.loop = true;
            instance.ambient.volume = 0.22f;
            instance.ambient.spatialBlend = 0f;
            instance.ambient.Play();
        }

        /// <summary>Konumsuz (arayüz) ses.</summary>
        public static void Play2D(string name, float volume = 1f, float pitch = 1f)
        {
            if (instance == null) Init();
            var src = instance.NextSource();
            src.transform.localPosition = Vector3.zero;
            src.spatialBlend = 0f;
            src.pitch = pitch;
            src.PlayOneShot(Get(name), volume);
        }

        /// <summary>Dünyada bir noktadan gelen ses (uzaklaştıkça kısılır). Her çalışta perde biraz değişir, tekrar hissi azalır.
        /// Konumlu sesler hazır havuzdan çalınır (her seste yeni obje yaratılmaz). Aynı ses 50 ms içinde
        /// en fazla 2 kez çalar: 8 kişilik kavgada sesler üst üste binip cızırdamasın.</summary>
        public static void Play(string name, Vector3 pos, float volume = 1f, float pitchVariation = 0.08f)
        {
            if (instance == null) Init();
            var clip = Get(name);
            if (clip == null) return;
            float now = Time.unscaledTime;
            if (instance.lastPlay.TryGetValue(name, out var lp) && now - lp.time < 0.05f)
            {
                if (lp.count >= 2) return;
                instance.lastPlay[name] = (lp.time, lp.count + 1);
            }
            else instance.lastPlay[name] = (now, 1);
            var s = instance.NextSpatial();
            s.transform.position = pos;
            s.Stop();
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            s.Play();
        }

        readonly Dictionary<string, (float time, int count)> lastPlay = new Dictionary<string, (float, int)>();
        readonly List<AudioSource> spatial = new List<AudioSource>();
        int nextSpatial;

        AudioSource NextSpatial()
        {
            if (spatial.Count < 32)
            {
                var go = new GameObject("Sfx3D_" + spatial.Count);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0.85f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 6f; src.maxDistance = 70f;
                src.dopplerLevel = 0f;
                spatial.Add(src);
                return src;
            }
            // Boşta olanı bul; yoksa en eskisini kullan
            for (int i = 0; i < spatial.Count; i++)
            {
                int k = (nextSpatial + i) % spatial.Count;
                if (!spatial[k].isPlaying) { nextSpatial = (k + 1) % spatial.Count; return spatial[k]; }
            }
            var s = spatial[nextSpatial];
            nextSpatial = (nextSpatial + 1) % spatial.Count;
            return s;
        }

        AudioSource NextSource()
        {
            var s = pool[next];
            next = (next + 1) % pool.Count;
            return s;
        }

        public static AudioClip Get(string name)
        {
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            c = Resources.Load<AudioClip>("Oyun/Audio/" + name) ?? Synth(name);
            clips[name] = c;
            return c;
        }

        // ---------------- Sentez ----------------

        static AudioClip Synth(string name)
        {
            var rnd = new System.Random(name.GetHashCode());
            float[] d;
            switch (name)
            {
                case "fire_cast":   d = Whoosh(rnd, 0.32f, 900f, 250f, 0.9f, crackle: 0.35f); break;
                case "water_cast":  d = Mix(Whoosh(rnd, 0.28f, 1400f, 500f, 0.6f), Bubbles(rnd, 0.28f, 6, 500f, 1400f, 0.45f)); break;
                case "earth_cast":  d = Mix(Thump(0.35f, 70f, 40f, 1f), Whoosh(rnd, 0.3f, 500f, 200f, 0.35f, crackle: 0.5f)); break;
                case "air_cast":    d = Whoosh(rnd, 0.25f, 3200f, 1200f, 0.75f); break;
                case "explosion":   d = Mix(Boom(rnd, 1.3f, 1f), Thump(0.5f, 55f, 30f, 0.9f)); break;
                case "splash":      d = Mix(Noise(rnd, 0.6f, 2500f, 0.012f, 0.8f), Bubbles(rnd, 0.6f, 10, 400f, 1600f, 0.4f)); break;
                case "rock_hit":    d = Mix(Thump(0.4f, 90f, 45f, 1f), Noise(rnd, 0.35f, 1800f, 0.03f, 0.6f, crackle: 0.6f)); break;
                case "wind_hit":    d = Whoosh(rnd, 0.35f, 2500f, 600f, 0.8f); break;
                case "hit":         d = Mix(Thump(0.14f, 160f, 80f, 0.9f), Noise(rnd, 0.08f, 4000f, 0.004f, 0.6f)); break;
                case "crit":        d = Mix(Mix(Thump(0.18f, 140f, 70f, 0.9f), Noise(rnd, 0.1f, 5000f, 0.005f, 0.6f)), Tone(0.25f, 1320f, 1320f, 0.25f)); break;
                case "jump":        d = Whoosh(rnd, 0.22f, 1200f, 2200f, 0.4f); break;
                case "dash":        d = Whoosh(rnd, 0.3f, 600f, 2800f, 0.7f); break;
                case "ult":         d = Mix(Tone(0.9f, 160f, 640f, 0.35f), Whoosh(rnd, 0.9f, 400f, 2400f, 0.5f)); break;
                case "death":       d = Mix(Tone(0.8f, 300f, 70f, 0.45f), Noise(rnd, 0.6f, 800f, 0.1f, 0.3f)); break;
                case "ui_click":    d = Tone(0.06f, 1100f, 900f, 0.5f); break;
                case "ui_hover":    d = Tone(0.04f, 1500f, 1500f, 0.2f); break;
                case "beep":        d = Tone(0.18f, 880f, 880f, 0.5f); break;
                case "go":          d = Mix(Tone(0.45f, 1320f, 1320f, 0.45f), Tone(0.45f, 660f, 660f, 0.3f)); break;
                case "win":         d = Arpeggio(new[] { 523f, 659f, 784f, 1046f }, 0.16f, 0.45f); break;
                case "lose":        d = Arpeggio(new[] { 392f, 330f, 262f, 196f }, 0.2f, 0.4f); break;
                case "wind_loop":   d = WindLoop(rnd, 6f); break;
                // Oynanış güncellemesi sesleri
                case "fire_hit":    d = Mix(Noise(rnd, 0.35f, 3500f, 0.06f, 0.7f, crackle: 0.9f), Thump(0.2f, 120f, 60f, 0.5f)); break;
                case "water_hit":   d = Mix(Noise(rnd, 0.3f, 2200f, 0.03f, 0.6f), Bubbles(rnd, 0.3f, 5, 600f, 1500f, 0.35f)); break;
                case "combo":       d = Mix(Arpeggio(new[] { 660f, 880f, 1320f }, 0.07f, 0.35f), Whoosh(rnd, 0.4f, 600f, 3000f, 0.4f)); break;
                case "streak":      d = Mix(Arpeggio(new[] { 523f, 784f, 1046f, 1568f }, 0.08f, 0.4f), Boom(rnd, 0.5f, 0.35f)); break;
                case "thunder":     d = Mix(Noise(rnd, 1.4f, 3000f, 0.25f, 0.9f, crackle: 0.8f), Boom(rnd, 1.6f, 0.9f)); break;
                case "warning":     d = Mix(Tone(0.22f, 740f, 740f, 0.35f), Tone(0.5f, 520f, 520f, 0.3f)); break;
                case "rumble":      d = Mix(Thump(1.6f, 45f, 30f, 0.8f), Noise(rnd, 1.6f, 300f, 0.4f, 0.5f)); break;
                default:            d = Tone(0.1f, 600f, 600f, 0.3f); break;
            }
            var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        static float[] Buf(float seconds) => new float[Mathf.Max(1, (int)(seconds * Rate))];

        /// <summary>İki sesi üst üste koy (uzun olanın boyunda).</summary>
        static float[] Mix(float[] a, float[] b)
        {
            var r = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < r.Length; i++)
                r[i] = Mathf.Clamp((i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f), -1f, 1f);
            return r;
        }

        /// <summary>Filtrelenmiş gürültü: kesim frekansı başlangıçtan bitişe kayar (hışırtı / fırlatma sesi).</summary>
        static float[] Whoosh(System.Random rnd, float sec, float f0, float f1, float vol, float crackle = 0f)
        {
            var d = Buf(sec);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                float fc = Mathf.Lerp(f0, f1, t);
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / Rate);
                float n = (float)rnd.NextDouble() * 2f - 1f;
                lp += a * (n - lp); lp2 += a * (lp - lp2);
                float band = lp - lp2 * 0.6f;                 // kaba bant geçiren
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f)); // yumuşak giriş-çıkış
                float c = crackle > 0f && rnd.NextDouble() < 0.004 ? ((float)rnd.NextDouble() - 0.5f) * crackle * 2f : 0f;
                d[i] = (band * 3f + c) * env * vol;
            }
            return d;
        }

        /// <summary>Kısa gürültü patlaması, üstel sönümle.</summary>
        static float[] Noise(System.Random rnd, float sec, float cutoff, float decay, float vol, float crackle = 0f)
        {
            var d = Buf(sec);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate), lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)rnd.NextDouble() * 2f - 1f;
                lp += a * (n - lp);
                float c = crackle > 0f && rnd.NextDouble() < 0.01 ? ((float)rnd.NextDouble() - 0.5f) * crackle : 0f;
                d[i] = (lp * 2.2f + c) * Mathf.Exp(-t / Mathf.Max(0.001f, decay * 8f)) * vol;
            }
            return d;
        }

        /// <summary>Derin vuruş: frekansı düşen sinüs (darbe, yer sarsıntısı).</summary>
        static float[] Thump(float sec, float f0, float f1, float vol)
        {
            var d = Buf(sec);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                float f = Mathf.Lerp(f0, f1, t);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 6f) * vol;
            }
            return d;
        }

        /// <summary>Patlama: alçak geçirgen gürültü, hızlı atak, uzun kuyruk.</summary>
        static float[] Boom(System.Random rnd, float sec, float vol)
        {
            var d = Buf(sec);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                float fc = Mathf.Lerp(1800f, 150f, Mathf.Sqrt(t));
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / Rate);
                float n = (float)rnd.NextDouble() * 2f - 1f;
                lp += a * (n - lp); lp2 += a * (lp - lp2);
                float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 4.5f);
                d[i] = Mathf.Clamp(lp2 * 5f * env * vol, -1f, 1f);
            }
            return d;
        }

        static float[] Bubbles(System.Random rnd, float sec, int count, float fMin, float fMax, float vol)
        {
            var d = Buf(sec);
            for (int b = 0; b < count; b++)
            {
                int start = rnd.Next(0, Mathf.Max(1, d.Length - Rate / 20));
                float f = fMin + (float)rnd.NextDouble() * (fMax - fMin);
                int len = Rate / 25;
                float phase = 0f;
                for (int i = 0; i < len && start + i < d.Length; i++)
                {
                    float t = i / (float)len;
                    phase += 2f * Mathf.PI * f * (1f + t * 0.8f) / Rate; // kabarcık: perde yükselir
                    d[start + i] += Mathf.Sin(phase) * (1f - t) * vol;
                }
            }
            return d;
        }

        static float[] Tone(float sec, float f0, float f1, float vol)
        {
            var d = Buf(sec);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / Rate;
                float env = Mathf.Min(1f, t * 40f) * (1f - t);
                d[i] = (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f) * env * vol;
            }
            return d;
        }

        static float[] Arpeggio(float[] notes, float noteSec, float vol)
        {
            var d = Buf(noteSec * notes.Length + 0.3f);
            for (int n = 0; n < notes.Length; n++)
            {
                var tone = Tone(noteSec + 0.3f, notes[n], notes[n], vol);
                int off = (int)(n * noteSec * Rate);
                for (int i = 0; i < tone.Length && off + i < d.Length; i++) d[off + i] += tone[i];
            }
            return d;
        }

        /// <summary>Döngüsel rüzgar: yavaşça dalgalanan filtreli gürültü; başı ve sonu birbirine yumuşak bağlanır.</summary>
        static float[] WindLoop(System.Random rnd, float sec)
        {
            var d = Buf(sec);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                float gust = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f * 2f) * Mathf.Sin(t * Mathf.PI * 2f * 3f + 1f);
                float fc = 300f + 500f * gust;
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / Rate);
                float n = (float)rnd.NextDouble() * 2f - 1f;
                lp += a * (n - lp); lp2 += a * (lp - lp2);
                d[i] = lp2 * 4f * gust;
            }
            int fade = Rate / 2;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[d.Length - fade + i] * (1f - k);
            }
            System.Array.Resize(ref d, d.Length - fade);
            return d;
        }
    }
}
