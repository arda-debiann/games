using System;
using UnityEngine;
using UnityEngine.UI;

namespace Oyun
{
    /// <summary>Oyun içi arayüz: can barları, süre, joystick, yetenek düğmeleri, karakter seçimi ve sonuç ekranı.</summary>
    public class Hud : MonoBehaviour
    {
        public VirtualJoystick Joystick { get; private set; }
        public LookArea Look { get; private set; }
        public SkillButton JumpButton { get; private set; }
        public readonly SkillButton[] SkillButtons = new SkillButton[CharacterRoster.SkillCount];

        RectTransform crosshair;
        Image[] crossLines = new Image[4];
        Image hitMarker;
        float crossSpread, hitMarkerTimer;
        Fighter trackedPlayer;

        Canvas canvas;
        RectTransform battleRoot, selectRoot, resultRoot;
        Image playerHp, enemyHp, playerHpLag, enemyHpLag;
        Text playerName, enemyName, timerText, scoreText, bigText, resultText, qualityLabel, comboText, killText;
        float bigTextTimer, comboTimer, killTimer;
        int combo;
        Text feedText;
        readonly Text[] statCols = new Text[4];
        readonly System.Collections.Generic.List<(string text, float time)> killFeed = new System.Collections.Generic.List<(string, float)>();
        Image damageEdge;
        float damageFlash;
        readonly System.Collections.Generic.List<Image> allyDots = new System.Collections.Generic.List<Image>();
        readonly System.Collections.Generic.List<Image> enemyDots = new System.Collections.Generic.List<Image>();
        readonly Button[] modeButtons = new Button[3];
        static readonly int[] ModeSizes = { 1, 2, 4 };

        public Action<Element> CharacterChosen;
        public Action<int> ModeChosen;
        public Action ArenaPressed;
        Text spectateText;
        float skillAlpha = 1f;

        /// <summary>Ölünce altta küçük "İzliyorsun: X" yazısı (ekranın ortasını kapatmaz). Boş = gizle.</summary>
        public void SetSpectating(string name) { if (spectateText != null) spectateText.text = string.IsNullOrEmpty(name) ? "" : "İZLİYORSUN: " + name; }
        /// <summary>Dokunmatik ekran var mı? Yoksa (bilgisayar) joystick ve zıplama düğmesi gizlenir.</summary>
        public static bool TouchMode =>
#if ENABLE_INPUT_SYSTEM
            Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
#else
            Application.isMobilePlatform || Input.touchSupported;
#endif
        Button arenaButton;

        public void SetArenaLabel(string name)
        {
            var t = arenaButton != null ? arenaButton.GetComponentInChildren<Text>() : null;
            if (t != null) t.text = "Arena: " + name + "  ›";
        }
        public Action PlayAgain;
        public Action ChangeCharacter;
        public Action ToggleQuality;
        public Action BackToMenu;
        public Action PausePressed;

        public static Hud Create()
        {
            var canvas = Ui.CreateCanvas();
            var hud = canvas.gameObject.AddComponent<Hud>();
            hud.canvas = canvas;
            hud.Build();
            return hud;
        }

        void Build()
        {
            var root = canvas.transform;
            battleRoot = Ui.Stretch("Battle", root);
            BuildLookArea();
            BuildTopBar();
            BuildJoystick();
            BuildCrosshair();
            BuildSkillButtons();
            bigText = Ui.Text("BigText", battleRoot, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1200, 200), "", 130);
            bigText.fontStyle = FontStyle.Bold;

            // Hasar alınca ekran kenarı kırmızı yanıp söner
            damageEdge = Ui.Image("DamageEdge", battleRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2400, 1400), new Color(0.9f, 0.05f, 0.02f, 0f), Ui.Vignette);
            damageEdge.raycastTarget = false;
            damageEdge.transform.SetAsFirstSibling();

            // Arka arkaya vuruş sayacı (videodaki gibi büyük sayı)
            comboText = Ui.Text("Combo", battleRoot, new Vector2(0.5f, 0.5f), new Vector2(330, 120), new Vector2(400, 160), "", 96);
            comboText.fontStyle = FontStyle.BoldAndItalic;
            comboText.color = new Color(1f, 0.85f, 0.25f);
            // Kim elendi yazısı
            spectateText = Ui.Text("Spectate", battleRoot, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(900, 50), "", 30);
            spectateText.color = new Color(0.8f, 0.9f, 1f, 0.9f);
            killText = Ui.Text("Kill", battleRoot, new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(900, 50), "", 34);
            feedText = Ui.Text("Feed", battleRoot, new Vector2(1, 1), new Vector2(-260, -260), new Vector2(460, 200), "", 28, TextAnchor.UpperRight);
            feedText.supportRichText = true;

            var q = Ui.Button("Quality", root, new Vector2(1, 1), new Vector2(-120, -150), new Vector2(200, 70), "", new Color(0, 0, 0, 0.45f), () => ToggleQuality?.Invoke(), 28);
            qualityLabel = q.GetComponentInChildren<Text>();
            q.gameObject.SetActive(false); // kalite artık Ayarlar menüsünde
            // Duraklatma düğmesi (telefonda Esc yok)
            Ui.Button("Pause", battleRoot, new Vector2(0.5f, 1f), new Vector2(-200, -60), new Vector2(90, 80), "II", new Color(0, 0, 0, 0.45f), () => PausePressed?.Invoke(), 40);

            BuildSelect();
            BuildResult();
        }

        void BuildTopBar()
        {
            Bar(new Vector2(0, 1), new Vector2(380, -60), out playerHp, out playerHpLag, out playerName, false);
            Bar(new Vector2(1, 1), new Vector2(-380, -60), out enemyHp, out enemyHpLag, out enemyName, true);
            timerText = Ui.Text("Timer", battleRoot, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(200, 80), "90", 64);
            scoreText = Ui.Text("Score", battleRoot, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(300, 50), "0 - 0", 36);
        }

        /// <summary>Can barlarının altında takımdaki herkes için bir nokta: dolu = hayatta, sönük = elendi.</summary>
        void BuildTeamDots(int allies, int enemies)
        {
            foreach (var d in allyDots) Destroy(d.gameObject);
            foreach (var d in enemyDots) Destroy(d.gameObject);
            allyDots.Clear(); enemyDots.Clear();
            if (allies <= 1 && enemies <= 1) return;
            for (int i = 0; i < allies; i++)
                allyDots.Add(Ui.Image("Ally" + i, battleRoot, new Vector2(0, 1), new Vector2(90 + i * 44, -165), new Vector2(32, 32), new Color(0.3f, 0.7f, 1f), Ui.Circle));
            for (int i = 0; i < enemies; i++)
                enemyDots.Add(Ui.Image("Enemy" + i, battleRoot, new Vector2(1, 1), new Vector2(-90 - i * 44, -165), new Vector2(32, 32), new Color(1f, 0.3f, 0.25f), Ui.Circle));
            foreach (var d in allyDots) d.raycastTarget = false;
            foreach (var d in enemyDots) d.raycastTarget = false;
        }

        void Bar(Vector2 anchor, Vector2 pos, out Image fill, out Image lag, out Text label, bool rightSide)
        {
            var bg = Ui.Image("HpBg", battleRoot, anchor, pos, new Vector2(620, 44), new Color(0, 0, 0, 0.6f));
            lag = Ui.Image("HpLag", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(610, 34), new Color(1f, 0.9f, 0.9f, 0.8f));
            fill = Ui.Image("Hp", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(610, 34), Color.green);
            foreach (var img in new[] { lag, fill })
            {
                img.sprite = Ui.White; // Filled tipi ancak bir sprite ile çalışır
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = rightSide ? 1 : 0;
            }
            label = Ui.Text("Name", bg.transform, new Vector2(rightSide ? 1 : 0, 0), new Vector2(rightSide ? -10 : 10, -30), new Vector2(600, 40), "", 34,
                rightSide ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            label.rectTransform.pivot = new Vector2(rightSide ? 1 : 0, 0.5f);
        }

        void BuildJoystick()
        {
            // Ekranın sol yarısı dokunma alanı
            var area = Ui.Image("JoystickArea", battleRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            var rt = area.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(0.4f, 0.7f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var bg = Ui.Image("Base", rt, Vector2.zero, new Vector2(260, 260), new Vector2(260, 260), new Color(1, 1, 1, 0.18f), Ui.Circle);
            bg.raycastTarget = false;
            var knob = Ui.Image("Knob", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120), new Color(1, 1, 1, 0.6f), Ui.Circle);
            knob.raycastTarget = false;

            Joystick = area.gameObject.AddComponent<VirtualJoystick>();
            Joystick.Background = bg.rectTransform;
            Joystick.Knob = knob.rectTransform;
            if (!TouchMode) bg.transform.localScale = Vector3.zero; // bilgisayarda joystick görünmesin (WASD var)
        }

        void BuildLookArea()
        {
            var area = Ui.Image("LookArea", battleRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            var rt = area.rectTransform;
            rt.anchorMin = new Vector2(0.4f, 0f); rt.anchorMax = new Vector2(1f, 0.85f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Look = area.gameObject.AddComponent<LookArea>();
        }

        void BuildCrosshair()
        {
            crosshair = Ui.Rect("Crosshair", battleRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80, 80));
            var dot = Ui.Image("Dot", crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8), Color.white, Ui.Circle);
            dot.raycastTarget = false;
            Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            for (int i = 0; i < 4; i++)
            {
                var size = i < 2 ? new Vector2(4, 18) : new Vector2(18, 4);
                crossLines[i] = Ui.Image("Line" + i, crosshair, new Vector2(0.5f, 0.5f), dirs[i] * 16, size, new Color(1, 1, 1, 0.9f));
                crossLines[i].raycastTarget = false;
                crossLines[i].gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);
            }
            // Vuruş işareti (X şeklinde): mermi rakibe değince görünür
            var hm = Ui.Rect("HitMarker", crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            hitMarker = Ui.Image("A", hm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 46), Color.white);
            var b = Ui.Image("B", hitMarker.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 46), Color.white);
            hitMarker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            b.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            hitMarker.raycastTarget = b.raycastTarget = false;
            hitMarker.gameObject.SetActive(false);
            Fighter.AnyHit += OnAnyHit;
        }

        void OnDestroy() => Fighter.AnyHit -= OnAnyHit;

        void OnAnyHit(Fighter attacker, Fighter victim, float dmg)
        {
            if (victim == trackedPlayer) damageFlash = Mathf.Min(0.75f, damageFlash + 0.25f + dmg / 400f);
            if (attacker != trackedPlayer || hitMarker == null) return;
            hitMarkerTimer = 0.18f;
            hitMarker.color = victim.IsDead ? new Color(1f, 0.25f, 0.2f) : Color.white;
            // 1.5 sn içinde gelen her vuruş sayacı artırır
            combo = comboTimer > 0f ? combo + 1 : 1;
            comboTimer = 1.5f;
            if (combo >= 2)
            {
                comboText.text = combo.ToString();
                comboText.transform.localScale = Vector3.one * 1.5f;
            }
        }

        /// <summary>Öldürme listesi (sağ üstte): "Kor » Kaya". Rakip elendiyse sarı, takımından biri elendiyse kırmızı.</summary>
        public void ShowKill(Fighter killer, Fighter victim, bool enemyDied)
        {
            string k = killer != null ? Colored(killer) : "?";
            string line = $"{k}  <color=#ffffffaa>»</color>  {Colored(victim)}";
            killFeed.Insert(0, (line, 5f));
            if (killFeed.Count > 4) killFeed.RemoveAt(killFeed.Count - 1);
            RefreshFeed();
            if (killer == trackedPlayer)
            {
                killText.text = "RAKİBİ ELEDİN!";
                killText.color = new Color(1f, 0.85f, 0.3f);
                killTimer = 2f;
            }
            else if (victim == trackedPlayer)
            {
                killText.text = "ELENDİN";
                killText.color = new Color(1f, 0.4f, 0.35f);
                killTimer = 2f;
            }
        }

        /// <summary>Takım rengiyle isim: senin takımın mavi, rakip kırmızı, sen sarı.</summary>
        static string TeamName(Fighter f)
        {
            string c = f.IsLocal ? "#ffd24d" : f.Team == 0 ? "#7fc4ff" : "#ff7a6e";
            string el = ElementInfo.ElementName(f.Element);
            return $"<color={c}>{f.DisplayName}</color> <size=21><color=#ffffff99>{el}{(f.Team == 0 ? "" : " • rakip")}</color></size>";
        }

        static string Colored(Fighter f)
        {
            var c = ElementInfo.MainColor(f.Element);
            c = Color.Lerp(c, Color.white, 0.3f);
            return $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{f.DisplayName}</color>";
        }

        void RefreshFeed()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in killFeed) sb.AppendLine(e.text);
            feedText.text = sb.ToString();
        }

        /// <summary>Atış yapınca nişangâh açılır.</summary>
        public void KickCrosshair(float amount) => crossSpread = Mathf.Min(crossSpread + amount, 30f);

        /// <summary>Nişangâh rakibin üstündeyse kırmızı olur.</summary>
        public void SetCrosshairOnEnemy(bool on)
        {
            var c = on ? new Color(1f, 0.3f, 0.25f, 0.95f) : new Color(1, 1, 1, 0.9f);
            foreach (var l in crossLines) l.color = c;
        }

        void BuildSkillButtons()
        {
            // 0 temel (büyük), 1-2 özel, 3 kaçış, 4 ulti
            Vector2[] pos = { new Vector2(-230, 240), new Vector2(-460, 130), new Vector2(-480, 320), new Vector2(-390, 500), new Vector2(-200, 480) };
            float[] size = { 220, 150, 150, 125, 170 };
            for (int i = 0; i < SkillButtons.Length; i++)
            {
                var icon = Ui.Image("Skill" + (i + 1), battleRoot, new Vector2(1, 0), pos[i], Vector2.one * size[i], Color.white, Ui.Circle);
                var ring = Ui.Image("Ring", icon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (size[i] + 12), new Color(1, 1, 1, 0.35f), Ui.Circle);
                ring.transform.SetAsFirstSibling();
                ring.raycastTarget = false;
                var cd = Ui.Image("Cooldown", icon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size[i], new Color(0, 0, 0, 0.65f), Ui.Circle);
                cd.type = Image.Type.Filled;
                cd.fillMethod = Image.FillMethod.Radial360;
                cd.fillOrigin = (int)Image.Origin360.Top;
                cd.fillClockwise = false;
                cd.fillAmount = 0;
                cd.raycastTarget = false;
                var label = Ui.Text("Name", icon.transform, new Vector2(0.5f, 0), new Vector2(0, -22), new Vector2(300, 40), "", 28);
                var glyph = Ui.Image("Glyph", icon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size[i] * 0.58f, new Color(1, 1, 1, 0.95f));
                glyph.raycastTarget = false;
                glyph.preserveAspect = true;
                cd.transform.SetAsLastSibling();
                var cdText = Ui.Text("CdText", icon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 100), "", 64);
                string[] keys = { "Sol tık", "E", "R", "Shift", "Q" };
                var keyHint = Ui.Text("Key", icon.transform, new Vector2(0.5f, 1f), new Vector2(0, 14), new Vector2(200, 30), i < keys.Length ? keys[i] : "", 22);
                keyHint.color = new Color(1, 1, 1, 0.7f);
#if UNITY_ANDROID || UNITY_IOS
                keyHint.gameObject.SetActive(false);
#endif

                var b = icon.gameObject.AddComponent<SkillButton>();
                b.Icon = icon; b.CooldownFill = cd; b.Label = label; b.CooldownText = cdText; b.Glyph = glyph; b.KeyHint = keyHint;
                SkillButtons[i] = b;
            }

            // Zıplama düğmesi
            var j = Ui.Image("Jump", battleRoot, new Vector2(1, 0), new Vector2(-650, 210), Vector2.one * 115, new Color(1, 1, 1, 0.55f), Ui.Circle);
            Ui.Text("Label", j.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120), "▲", 56);
            var jcd = Ui.Image("Cooldown", j.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 120, new Color(0, 0, 0, 0), Ui.Circle);
            jcd.type = Image.Type.Filled; jcd.raycastTarget = false;
            JumpButton = j.gameObject.AddComponent<SkillButton>();
            if (!TouchMode) j.transform.localScale = Vector3.zero; // bilgisayarda zıplama Space tuşu
            JumpButton.Icon = j; JumpButton.CooldownFill = jcd;
            JumpButton.Label = Ui.Text("Name", j.transform, new Vector2(0.5f, 0), new Vector2(0, -20), new Vector2(200, 40), "Zıpla", 26);
            JumpButton.CooldownText = Ui.Text("Cd", j.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), "", 10);
        }

        void BuildSelect()
        {
            var bg = Ui.Image("Select", canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.03f, 0.03f, 0.07f, 0.88f));
            selectRoot = bg.rectTransform;
            selectRoot.anchorMin = Vector2.zero; selectRoot.anchorMax = Vector2.one; selectRoot.offsetMin = selectRoot.offsetMax = Vector2.zero;

            Ui.Text("Title", selectRoot, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1600, 120), "ELEMENTİNİ SEÇ", 84).fontStyle = FontStyle.Bold;

            // Mod seçimi: 1v1 / 2v2 / 4v4 (botlara karşı)
            for (int i = 0; i < 3; i++)
            {
                int size = ModeSizes[i];
                int idx = i;
                modeButtons[i] = Ui.Button("Mode" + size, selectRoot, new Vector2(0.5f, 1), new Vector2((i - 1) * 250f, -200), new Vector2(220, 80),
                    $"{size} v {size}", new Color(0.2f, 0.2f, 0.28f), () => { ModeChosen?.Invoke(size); HighlightMode(idx); }, 40);
            }
            HighlightMode(0);
            // Arena seçimi (sağ üst): tıklayınca sıradaki arena yüklenir
            arenaButton = Ui.Button("Arena", selectRoot, new Vector2(1f, 1f), new Vector2(-260, -90), new Vector2(440, 80), "",
                new Color(0.45f, 0.18f, 0.08f, 0.95f), () => ArenaPressed?.Invoke(), 32);
            SetArenaLabel(ArenaBuilder.ThemeName(ArenaBuilder.Theme));
            Ui.Button("BackMenu", selectRoot, new Vector2(0f, 1f), new Vector2(150, -90), new Vector2(220, 80), "‹ Menü", new Color(0.12f, 0.14f, 0.22f, 0.92f), () => BackToMenu?.Invoke(), 36);

            var elements = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air };
            for (int i = 0; i < 4; i++)
            {
                Element e = elements[i];
                float x = (i - 1.5f) * 430f;
                var card = Ui.Button("Card_" + e, selectRoot, new Vector2(0.5f, 0.5f), new Vector2(x, -40), new Vector2(400, 620), "",
                    ElementInfo.MainColor(e) * 0.55f + new Color(0, 0, 0, 0.45f), () => CharacterChosen?.Invoke(e));
                var t = card.transform;
                Ui.Image("Orb", t, new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(160, 160), ElementInfo.MainColor(e), Ui.Circle).raycastTarget = false;
                Ui.Text("Hero", t, new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(380, 70), ElementInfo.HeroName(e), 60).fontStyle = FontStyle.Bold;
                Ui.Text("Elem", t, new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(380, 50), ElementInfo.ElementName(e), 38);
                var skills = CharacterRoster.SkillsFor(e);
                string list = "";
                foreach (var s in skills) list += "• " + s.Name + "\n";
                list += "\nGüçlü: " + ElementInfo.ElementName(ElementInfo.Beats(e));
                Ui.Text("Skills", t, new Vector2(0.5f, 0), new Vector2(0, 165), new Vector2(370, 300), list, 27);
            }
        }

        void HighlightMode(int index)
        {
            for (int i = 0; i < modeButtons.Length; i++)
                if (modeButtons[i] != null)
                    modeButtons[i].targetGraphic.color = i == index ? new Color(0.95f, 0.6f, 0.15f) : new Color(0.2f, 0.2f, 0.28f);
        }

        void BuildResult()
        {
            var bg = Ui.Image("Result", canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.75f));
            resultRoot = bg.rectTransform;
            resultRoot.anchorMin = Vector2.zero; resultRoot.anchorMax = Vector2.one; resultRoot.offsetMin = resultRoot.offsetMax = Vector2.zero;
            resultText = Ui.Text("Text", resultRoot, new Vector2(0.5f, 0.5f), new Vector2(0, 420), new Vector2(1600, 160), "", 100);
            resultText.fontStyle = FontStyle.Bold;
            // İstatistik tablosu: her sütun ayrı yazı (hizalı dursun)
            float[] colX = { -330f, 150f, 330f, 510f };
            float[] colW = { 620f, 180f, 180f, 200f };
            for (int i = 0; i < 4; i++)
            {
                statCols[i] = Ui.Text("StatCol" + i, resultRoot, new Vector2(0.5f, 0.5f), new Vector2(colX[i], 130), new Vector2(colW[i], 400), "", 27,
                    i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperCenter);
                statCols[i].supportRichText = true;
            }
            Ui.Button("Again", resultRoot, new Vector2(0.5f, 0.5f), new Vector2(-260, -170), new Vector2(460, 120), "Tekrar Oyna", new Color(0.2f, 0.6f, 0.3f), () => PlayAgain?.Invoke(), 46);
            Ui.Button("Change", resultRoot, new Vector2(0.5f, 0.5f), new Vector2(260, -170), new Vector2(460, 120), "Karakter Değiştir", new Color(0.25f, 0.35f, 0.7f), () => ChangeCharacter?.Invoke(), 46);
            Ui.Button("Menu", resultRoot, new Vector2(0.5f, 0.5f), new Vector2(0, -320), new Vector2(460, 100), "Ana Menü", new Color(0.12f, 0.14f, 0.22f, 0.92f), () => BackToMenu?.Invoke(), 42);
            resultRoot.gameObject.SetActive(false);
        }

        // ---------- Dışarıdan çağrılanlar ----------

        public void HideAll()
        {
            selectRoot.gameObject.SetActive(false);
            resultRoot.gameObject.SetActive(false);
            battleRoot.gameObject.SetActive(false);
        }

        public void ShowSelect()
        {
            selectRoot.gameObject.SetActive(true);
            resultRoot.gameObject.SetActive(false);
            battleRoot.gameObject.SetActive(false);
        }

        public void ShowBattle(Fighter player, System.Collections.Generic.List<Fighter> allies, System.Collections.Generic.List<Fighter> enemies)
        {
            var enemy = enemies[0];
            selectRoot.gameObject.SetActive(false);
            resultRoot.gameObject.SetActive(false);
            battleRoot.gameObject.SetActive(true);
            trackedPlayer = player;
            playerName.text = $"{ElementInfo.HeroName(player.Element)} ({ElementInfo.ElementName(player.Element)})  SEN";
            enemyName.text = enemies.Count == 1
                ? $"BOT  {ElementInfo.HeroName(enemy.Element)} ({ElementInfo.ElementName(enemy.Element)})"
                : $"RAKİP TAKIM ({enemies.Count} kişi)";
            BuildTeamDots(allies.Count, enemies.Count);
            combo = 0; comboTimer = 0f; comboText.text = ""; killText.text = "";
            killFeed.Clear(); feedText.text = "";
            for (int i = 0; i < SkillButtons.Length; i++)
            {
                SkillButtons[i].Icon.color = Color.Lerp(ElementInfo.MainColor(player.Element), Color.white, player.Skills[i].IsUltimate ? 0.0f : i == 3 ? 0.55f : 0.25f);
                SkillButtons[i].Label.text = player.Skills[i].Name;
                if (SkillButtons[i].Glyph != null) SkillButtons[i].Glyph.sprite = SkillIcons.For(player.Skills[i]);
            }
        }

        public void ShowResult(bool playerWon, System.Collections.Generic.List<Fighter> allies, System.Collections.Generic.List<Fighter> enemies)
        {
            resultRoot.gameObject.SetActive(true);
            bigText.text = ""; bigTextTimer = 0f; killText.text = ""; // raunt yazısı sonuç ekranının arkasında kalmasın
            // Maç istatistikleri ve en iyi oyuncu (MVP)
            Fighter mvp = null; float best = -1f;
            var cols = new System.Text.StringBuilder[4];
            for (int i = 0; i < 4; i++) cols[i] = new System.Text.StringBuilder();
            cols[0].AppendLine("<b>OYUNCU</b>"); cols[1].AppendLine("<b>ELEME</b>"); cols[2].AppendLine("<b>ÖLÜM</b>"); cols[3].AppendLine("<b>HASAR</b>");
            foreach (var list in new[] { allies, enemies })
                foreach (var f in list)
                {
                    float score = f.DamageDealt + f.Kills * 300f;
                    if (score > best) { best = score; mvp = f; }
                    cols[0].AppendLine(TeamName(f));
                    cols[1].AppendLine(f.Kills.ToString());
                    cols[2].AppendLine(f.Deaths.ToString());
                    cols[3].AppendLine(Mathf.RoundToInt(f.DamageDealt).ToString());
                }
            if (mvp != null) cols[0].AppendLine($"\n<color=#ffd24d><b>MVP: {mvp.DisplayName}</b></color> {(mvp.Team == 0 ? "(senin takımın)" : "(rakip takım)")}");
            for (int i = 0; i < 4; i++) statCols[i].text = cols[i].ToString();
            resultText.text = playerWon ? "ZAFER!" : "YENİLDİN";
            resultText.color = playerWon ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.35f);
        }

        public void SetQualityLabel(bool high) => qualityLabel.text = high ? "Kalite: Yüksek" : "Kalite: Düşük";

        public void Flash(string text, float seconds)
        {
            bigText.text = text;
            bigTextTimer = seconds;
            bigText.transform.localScale = Vector3.one * 1.4f;
        }

        public void UpdateBattle(Fighter player, System.Collections.Generic.List<Fighter> allies, System.Collections.Generic.List<Fighter> enemies, float timeLeft, int playerWins, int enemyWins)
        {
            SetHp(playerHp, playerHpLag, player.Health / player.MaxHealth);
            // Ölüyken yetenek düğmeleri soluk
            float wantAlpha = player.IsDead ? 0.25f : 1f;
            if (!Mathf.Approximately(skillAlpha, wantAlpha))
            {
                skillAlpha = Mathf.MoveTowards(skillAlpha, wantAlpha, Time.unscaledDeltaTime * 4f);
                foreach (var b in new System.Collections.Generic.List<SkillButton>(SkillButtons) { JumpButton })
                {
                    if (b == null) continue;
                    var cg = b.GetComponent<CanvasGroup>();
                    if (cg == null) cg = b.gameObject.AddComponent<CanvasGroup>();
                    cg.alpha = skillAlpha;
                }
            }
            if (!player.IsDead && spectateText != null && spectateText.text.Length > 0) spectateText.text = "";
            // Sağdaki bar: rakip takımın toplam canı
            float sum = 0f, max = 0f;
            foreach (var e in enemies) { sum += e.Health; max += e.MaxHealth; }
            SetHp(enemyHp, enemyHpLag, max > 0f ? sum / max : 0f);
            for (int i = 0; i < allyDots.Count && i < allies.Count; i++) allyDots[i].color = allies[i].IsDead ? new Color(0.3f, 0.3f, 0.3f, 0.6f) : new Color(0.3f, 0.7f, 1f);
            for (int i = 0; i < enemyDots.Count && i < enemies.Count; i++) enemyDots[i].color = enemies[i].IsDead ? new Color(0.3f, 0.3f, 0.3f, 0.6f) : new Color(1f, 0.3f, 0.25f);
            timerText.text = Mathf.CeilToInt(Mathf.Max(0, timeLeft)).ToString();
            scoreText.text = $"{playerWins} - {enemyWins}";
            for (int i = 0; i < SkillButtons.Length; i++)
                SkillButtons[i].SetCooldown(player.CooldownFraction(i), player.CooldownRemaining(i));
        }

        static void SetHp(Image fill, Image lag, float k)
        {
            fill.fillAmount = k;
            fill.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.25f, 0.9f, 0.3f), k);
            // Arkadaki açık renk bar yavaşça iner: alınan hasar gözle görülür
            lag.fillAmount = Mathf.MoveTowards(lag.fillAmount, k, Time.deltaTime * 0.5f);
            if (lag.fillAmount < k) lag.fillAmount = k;
        }

        void Update()
        {
            if (crosshair != null)
            {
                crossSpread = Mathf.Lerp(crossSpread, 0f, Time.deltaTime * 10f);
                Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                for (int i = 0; i < 4; i++) crossLines[i].rectTransform.anchoredPosition = dirs[i] * (16 + crossSpread);
                if (hitMarkerTimer > 0f)
                {
                    hitMarkerTimer -= Time.deltaTime;
                    hitMarker.gameObject.SetActive(hitMarkerTimer > 0f);
                }
            }

            if (damageEdge != null)
            {
                damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 1.2f);
                // Can azken kenarda hafif kırmızılık kalır
                float low = trackedPlayer != null && !trackedPlayer.IsDead ? Mathf.Clamp01(0.3f - trackedPlayer.Health / trackedPlayer.MaxHealth) * 1.2f : 0f;
                var c = damageEdge.color; c.a = Mathf.Max(damageFlash, low * (0.75f + 0.25f * Mathf.Sin(Time.time * 6f)));
                damageEdge.color = c;
            }
            if (comboTimer > 0f)
            {
                comboTimer -= Time.deltaTime;
                comboText.transform.localScale = Vector3.Lerp(comboText.transform.localScale, Vector3.one, Time.deltaTime * 12f);
                if (comboTimer <= 0f) { comboText.text = ""; combo = 0; }
            }
            if (killFeed.Count > 0)
            {
                bool changed = false;
                for (int i = killFeed.Count - 1; i >= 0; i--)
                {
                    var e = killFeed[i]; e.time -= Time.deltaTime; killFeed[i] = e;
                    if (e.time <= 0f) { killFeed.RemoveAt(i); changed = true; }
                }
                if (changed) RefreshFeed();
            }
            if (killTimer > 0f)
            {
                killTimer -= Time.deltaTime;
                if (killTimer <= 0f) killText.text = "";
            }

            if (bigTextTimer > 0f)
            {
                bigTextTimer -= Time.deltaTime;
                bigText.transform.localScale = Vector3.Lerp(bigText.transform.localScale, Vector3.one, Time.deltaTime * 10f);
                if (bigTextTimer <= 0f) bigText.text = "";
            }
        }
    }
}
