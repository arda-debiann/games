using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Maç akışı: mod + karakter seçimi → geri sayım → raunt (90 sn) → 3 rauntun en iyisi → sonuç ekranı.
    /// Modlar: 1v1, 2v2, 4v4. Şimdilik senin dışındaki herkes bot (çevrimdışı).
    /// Online PvP eklenince botların yerine ağdan gelen oyuncular konacak (Fighter aynı kalır, sadece kontrolcü değişir).
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public const float RoundTime = 90f;
        public const int WinsNeeded = 2;

        Hud hud;
        ThirdPersonCamera tpCamera;
        PlayerController playerController;
        QualityManager quality;
        Fighter player;
        readonly List<Fighter> teamA = new List<Fighter>(); // senin takımın (0)
        readonly List<Fighter> teamB = new List<Fighter>(); // rakip takım (1)
        int playerWins, enemyWins;
        float timeLeft;
        bool roundActive;
        Element lastChoice;
        int teamSize = 1;
        Transform spectating;
        MenuUi menu;
        float orbitAngle;
        bool paused;
        bool autoTest, forceWin;
        float powerTimer;
        int powerIndex;
        MapEvents mapEvents;
        static readonly Vector3[] PowerSpots = { new Vector3(0, 0, 6), new Vector3(0, 0, -6), new Vector3(8, 0, 13), new Vector3(-8, 0, -13) };

        void Start()
        {
            Sfx.Init();
            // Test için: "-oyunVolcano" / "-oyunValley" ile arena seçilebilir
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-oyunVolcano") >= 0) ArenaBuilder.Theme = ArenaTheme.Volcano;
            if (System.Array.IndexOf(args, "-oyunValley") >= 0) ArenaBuilder.Theme = ArenaTheme.Valley;
            ArenaBuilder.Build();
            tpCamera = ThirdPersonCamera.Setup();
            quality = QualityManager.Create(tpCamera.Cam);

            hud = Hud.Create();
            menu = MenuUi.Create(hud.GetComponent<Canvas>());
            menu.PlayPressed = () => { menu.Hide(); hud.ShowSelect(); };
            menu.ResumePressed = Resume;
            menu.QuitToMenuPressed = GoToMainMenu;
            menu.QualityToggled = () => { quality.Toggle(); hud.SetQualityLabel(quality.High); };
            menu.QualityIsHigh = () => quality.High;
            hud.BackToMenu = GoToMainMenu;
            hud.PausePressed = Pause;
            hud.CharacterChosen = StartMatch;
            hud.ModeChosen = size => teamSize = size;
            hud.ArenaPressed = () =>
            {
                ArenaBuilder.Theme = ArenaBuilder.Theme == ArenaTheme.Valley ? ArenaTheme.Volcano : ArenaTheme.Valley;
                ArenaBuilder.Build();
                hud.SetArenaLabel(ArenaBuilder.ThemeName(ArenaBuilder.Theme));
            };
            hud.PlayAgain = () => StartMatch(lastChoice);
            hud.ChangeCharacter = () => { Cleanup(); hud.ShowSelect(); };
            hud.JumpButton.Pressed = () => { if (player != null) player.Jump(); };
            hud.ToggleQuality = () => { quality.Toggle(); hud.SetQualityLabel(quality.High); };
            hud.SetQualityLabel(quality.High);
            GoToMainMenu();

            // Otomatik test: Unity "-oyunAutoTest" ile açılırsa menüyü atla, 4v4 maçı başlat, oyuncuyu da bot oynasın
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oyunAutoTest") >= 0)
            {
                autoTest = true;
                forceWin = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oyunForceWin") >= 0;
                teamSize = 4;
                menu.Hide();
                StartMatch(Element.Fire);
            }
            Fighter.AnySkillUsed += OnAnySkillUsed;
            Fighter.AnyHit += OnAnyHit;
            Fighter.AnyKill += OnAnyKill;
            ElementCombos.Triggered += OnCombo;
            MapEvents.Warning += OnMapWarning;
        }

        void OnDestroy()
        {
            Fighter.AnySkillUsed -= OnAnySkillUsed; Fighter.AnyHit -= OnAnyHit; Fighter.AnyKill -= OnAnyKill;
            ElementCombos.Triggered -= OnCombo;
            MapEvents.Warning -= OnMapWarning;
        }

        void OnAnyKill(Fighter killer, Fighter victim, int streak)
        {
            if (roundActive && streak >= 2) hud.ShowStreak(killer, streak);
        }

        void OnCombo(Fighter owner, ComboKind kind, Vector3 pos)
        {
            if (!roundActive) return;
            // Uzaktaki kombolar ekranı doldurmasın: senin takımın veya yakındaysa göster
            var cam = Camera.main;
            bool near = cam != null && (pos - cam.transform.position).sqrMagnitude < 40f * 40f;
            if (owner != null && (owner.Team == 0 || near))
                hud.ShowCombo(ElementCombos.Title(kind), ElementCombos.Recipe(kind), ElementCombos.ColorOf(kind));
        }

        void OnMapWarning(string text, Color c) { if (roundActive) hud.ShowEventWarning(text, c); }

        void StopWorldEffects()
        {
            if (mapEvents != null) mapEvents.StopEvents();
            ElementCombos.Clear();
            ComboZone.ReleaseAll();
        }

        void OnAnyHit(Fighter attacker, Fighter victim, float dmg)
        {
            // Senin vuruşların ve sana gelen vuruşlar daha duyulur
            bool mine = attacker == player || victim == player;
            // Öldürücü vuruşta kısacık donma: vuruş "oturur"
            if (attacker == player && victim.IsDead && roundActive) StartCoroutine(HitStop(0.09f));
            Sfx.Play(dmg >= 100f ? "crit" : "hit", victim.transform.position + Vector3.up, mine ? 0.9f : 0.45f);
            // Elemente özel çarpma sesi (ateş cızırtısı, su sıçraması, kaya, rüzgar); aynı anda çok çalarsa Sfx kendisi sınırlar
            string el = attacker.Element switch { Element.Fire => "fire_hit", Element.Water => "water_hit", Element.Earth => "rock_hit", _ => "wind_hit" };
            Sfx.Play(el, victim.transform.position + Vector3.up, (mine ? 0.55f : 0.25f) * (dmg >= 100f ? 1.3f : 1f));
        }

        static string CastSound(Element e) => e switch
        {
            Element.Fire => "fire_cast", Element.Water => "water_cast", Element.Earth => "earth_cast", _ => "air_cast",
        };

        void OnAnySkillUsed(Fighter f, int index)
        {
            var sk = f.Skills[index];
            float vol = f == player ? 0.7f : 0.4f;
            if (sk.Kind == SkillKind.Dash) Sfx.Play("dash", f.transform.position, vol);
            else Sfx.Play(CastSound(f.Element), f.transform.position + Vector3.up, index == 0 ? vol * 0.7f : vol);
            if (sk.IsUltimate) Sfx.Play("ult", f.transform.position, vol);
            // Özel yetenek ve ultide yeteneğin adı karakterin üstünde belirir (temel saldırıda değil, ekran dolmasın)
            // Kendi yazın ekranın ortasını kapatıyordu: sadece başkalarınınkini göster; atılmada yazı yok
            if (index == 0 || f.IsLocal || f.Skills[index].Kind == SkillKind.Dash) return;
            if (tpCamera != null && tpCamera.Target == f.transform) return; // izlenen arkadaşın yazısı da ekranı kapatmasın
            var cam = Camera.main;
            if (cam != null && (f.transform.position - cam.transform.position).sqrMagnitude > 45f * 45f) return;
            SkillCallout.Spawn(f, f.Skills[index].Name, f.Skills[index].IsUltimate);
        }

        void StartMatch(Element choice)
        {
            Cleanup();
            lastChoice = choice;

            // Takımlar: sen + (n-1) bot arkadaş, karşıda n bot. Aynı takımda mümkünse farklı elementler.
            player = SpawnFighter(choice, 0, GameSettings.PlayerName, true);
            teamA.Add(player);
            var usedA = new List<Element> { choice };
            for (int i = 1; i < teamSize; i++)
            {
                var e = PickElement(usedA);
                usedA.Add(e);
                teamA.Add(SpawnFighter(e, 0, ElementInfo.HeroName(e), false));
            }
            var usedB = new List<Element>();
            if (teamSize == 1) usedB.Add(choice); // 1v1'de bot senden farklı element alsın
            for (int i = 0; i < teamSize; i++)
            {
                var e = PickElement(usedB);
                usedB.Add(e);
                teamB.Add(SpawnFighter(e, 1, ElementInfo.HeroName(e), false));
            }

            if (!autoTest)
            {
                playerController = player.gameObject.AddComponent<PlayerController>();
                playerController.Fighter = player;
                playerController.Joystick = hud.Joystick;
                playerController.Look = hud.Look;
                playerController.Camera = tpCamera;
            }
            player.SkillUsed += (f, i) => hud.KickCrosshair(i == 0 ? 10f : 22f);
            for (int i = 0; i < hud.SkillButtons.Length; i++)
            {
                int idx = i;
                hud.SkillButtons[i].Pressed = () => player.TryUseSkill(idx);
            }

            foreach (var f in AllFighters())
            {
                if (f != player || autoTest)
                {
                    var bot = f.gameObject.AddComponent<BotBrain>();
                    bot.Fighter = f;
                    bot.Difficulty = GameSettings.BotSkill; // Ayarlar > Bot zorluğu
                }
                f.Died += OnDied;
            }

            playerWins = enemyWins = 0;
            hud.ShowBattle(player, teamA, teamB);
            StartCoroutine(RoundRoutine());
        }

        static Element PickElement(List<Element> used)
        {
            var free = new List<Element>();
            for (int i = 0; i < 4; i++) if (!used.Contains((Element)i)) free.Add((Element)i);
            return free.Count > 0 ? free[Random.Range(0, free.Count)] : (Element)Random.Range(0, 4);
        }

        IEnumerable<Fighter> AllFighters()
        {
            foreach (var f in teamA) yield return f;
            foreach (var f in teamB) yield return f;
        }

        Fighter SpawnFighter(Element e, int team, string displayName, bool local)
        {
            var go = new GameObject(ElementInfo.HeroName(e) + (local ? " (Oyuncu)" : team == 0 ? " (Bot dost)" : " (Bot rakip)"));
            go.AddComponent<CharacterController>();
            var f = go.AddComponent<Fighter>();
            f.DisplayName = displayName;
            f.IsLocal = local;
            f.Init(e, team);
            return f;
        }

        IEnumerator HitStop(float seconds)
        {
            if (paused) yield break;
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            if (!paused && Time.timeScale < 0.1f) Time.timeScale = 1f;
        }

        IEnumerator RoundRoutine()
        {
            roundActive = false;
            spectating = null;
            Vector3 centerA = ArenaBuilder.SpawnPoint(0), centerB = ArenaBuilder.SpawnPoint(1);
            for (int i = 0; i < teamA.Count; i++)
                teamA[i].ResetForRound(ArenaBuilder.SpawnPoint(0, i, teamA.Count), (centerB - centerA).normalized);
            for (int i = 0; i < teamB.Count; i++)
                teamB[i].ResetForRound(ArenaBuilder.SpawnPoint(1, i, teamB.Count), (centerA - centerB).normalized);
            SetCanAct(false);
            PowerUp.ClearAll();
            StopWorldEffects();
            if (mapEvents == null) mapEvents = MapEvents.Create();
            powerTimer = 12f;
            timeLeft = RoundTime;
            tpCamera.SnapBehind(player.transform);

            hud.Flash($"RAUNT {playerWins + enemyWins + 1}", 1.2f);
            yield return new WaitForSeconds(1.3f);
            for (int i = 3; i > 0; i--)
            {
                hud.Flash(i.ToString(), 0.9f);
                Sfx.Play2D("beep", 0.6f);
                yield return new WaitForSeconds(0.8f);
            }
            hud.Flash("SAVAŞ!", 0.8f);
            Sfx.Play2D("go", 0.7f);
            SetCanAct(true);
            roundActive = true;
            mapEvents.Begin();
        }

        void SetCanAct(bool on)
        {
            foreach (var f in AllFighters())
            {
                f.CanAct = on;
                if (!on) f.SetMoveInput(Vector3.zero);
            }
        }

        static int Alive(List<Fighter> team)
        {
            int n = 0;
            foreach (var f in team) if (!f.IsDead) n++;
            return n;
        }

        static float TeamHealth(List<Fighter> team)
        {
            float h = 0f;
            foreach (var f in team) h += f.Health;
            return h;
        }

        void GoToMainMenu()
        {
            Cleanup();
            paused = false;
            Time.timeScale = 1f;
            PlayerController.InputEnabled = true;
            hud.HideAll();
            menu.ShowMain();
        }

        void Pause()
        {
            if (player == null || paused) return;
            paused = true;
            Time.timeScale = 0f;
            PlayerController.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            menu.ShowPause();
        }

        void Resume()
        {
            if (!paused) return;
            paused = false;
            Time.timeScale = 1f;
            PlayerController.InputEnabled = true;
            menu.Hide();
        }

        /// <summary>Menüdeyken kamera arenanın etrafında yavaşça döner.</summary>
        void MenuOrbit()
        {
            orbitAngle += Time.unscaledDeltaTime * 4f;
            var rig = tpCamera.transform;
            tpCamera.Target = null;
            var rot = Quaternion.Euler(0f, orbitAngle, 0f);
            Vector3 pos = rot * new Vector3(0f, 0f, -44f);
            pos.y = Mathf.Max(ArenaBuilder.HeightAt(pos), 0f) + 11f;
            rig.position = pos;
            rig.rotation = Quaternion.LookRotation(new Vector3(0f, 2f, 0f) - pos);
            tpCamera.Cam.transform.localPosition = Vector3.zero;
            tpCamera.Cam.transform.localRotation = Quaternion.identity;
        }

        static bool PauseKey()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.pKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.P);
#else
            return false;
#endif
        }

        void Update()
        {
            if (player == null) { MenuOrbit(); return; }
            if (PauseKey()) { if (paused) Resume(); else Pause(); }
            if (paused) return;
            hud.UpdateBattle(player, teamA, teamB, timeLeft, playerWins, enemyWins);
            hud.SetCrosshairOnEnemy(playerController != null && playerController.Aimed != null && playerController.Aimed.Team != player.Team);
            // Telefonda temel saldırı düğmesini basılı tutunca seri atış
            if (roundActive && hud.SkillButtons[0].Held) player.TryUseSkill(0);
            UpdatePowerUps();

            // Sen öldüysen ve takımında yaşayan varsa kamera onu izler
            if (roundActive && player.IsDead && (spectating == null || spectating.GetComponent<Fighter>().IsDead))
            {
                foreach (var f in teamA)
                    if (!f.IsDead) { spectating = f.transform; tpCamera.Target = spectating; hud.SetSpectating(f.DisplayName); break; }
            }

            if (!roundActive) return;
            timeLeft -= Time.deltaTime;
            // Test: "-oyunForceWin" ile her raundun 25. saniyesinde rakipler elenir (zafer ekranını denemek için)
            if (forceWin && RoundTime - timeLeft > 25f)
                foreach (var e in teamB.ToArray())
                    for (int k = 0; k < 6 && !e.IsDead; k++) e.TakeHit(e.Health + 50f, null); // istatistiği şişirmesin
            if (timeLeft <= 0f)
                EndRound(TeamHealth(teamA) >= TeamHealth(teamB));
        }

        void OnDied(Fighter f)
        {
            if (!roundActive) return;
            Sfx.Play("death", f.transform.position, 0.7f);
            Sfx.Play(f.Element switch { Element.Fire => "fire_hit", Element.Water => "splash", Element.Earth => "rock_hit", _ => "wind_hit" }, f.transform.position, 0.8f);
            hud.ShowKill(f.LastAttacker, f, f.Team != player.Team);
            if (Alive(teamB) == 0) EndRound(true);
            else if (Alive(teamA) == 0) EndRound(false);
        }

        void EndRound(bool playerWon)
        {
            roundActive = false;
            SetCanAct(false);
            if (mapEvents != null) mapEvents.StopEvents();
            if (playerWon) playerWins++; else enemyWins++;
            StartCoroutine(AfterRound(playerWon));
        }

        IEnumerator AfterRound(bool playerWon)
        {
            hud.Flash(playerWon ? "RAUNDU KAZANDINIZ" : "RAUNDU KAYBETTİNİZ", 2f);
            Time.timeScale = 0.35f; // kısa ağır çekim: vuruş hissi
            yield return new WaitForSecondsRealtime(1.0f);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.0f);

            if (playerWins >= WinsNeeded || enemyWins >= WinsNeeded)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                bool won = playerWins > enemyWins;
                StopWorldEffects();
                hud.ShowResult(won, teamA, teamB);
                ShowcasePlayer(won);
                Sfx.Play2D(playerWins > enemyWins ? "win" : "lose", 0.7f);
            }
            else
                StartCoroutine(RoundRoutine());
        }

        /// <summary>Raunt sırasında her 20 saniyede bir, iki takıma eşit uzaklıkta bir çift güç küresi çıkar.</summary>
        void UpdatePowerUps()
        {
            if (!roundActive) return;
            powerTimer -= Time.deltaTime;
            if (powerTimer > 0f) return;
            powerTimer = 20f;
            var kind = (PowerUpKind)(powerIndex % 3);
            // Çiftler ayna simetrik: (0,6)/(0,-6) ya da (8,13)/(-8,-13)
            int pair = (powerIndex / 3) % 2;
            PowerUp.Spawn(kind, PowerSpots[pair * 2]);
            PowerUp.Spawn(kind, PowerSpots[pair * 2 + 1]);
            powerIndex++;
            hud.Flash(kind == PowerUpKind.Heal ? "ŞİFA KÜRESİ ÇIKTI" : kind == PowerUpKind.Power ? "GÜÇ KÜRESİ ÇIKTI" : "HIZ KÜRESİ ÇIKTI", 1.2f);
        }

        /// <summary>Sonuç ekranında kamera karakterine önden bakar; karakter zafer/yenilgi animasyonu yapar.</summary>
        void ShowcasePlayer(bool won)
        {
            if (player == null) return;
            // Her zaman kendi karakterini göster; öldüyse sadece görüntü olarak ayağa kalkar (istatistik değişmez)
            Fighter hero = player;
            CharacterVisual.HideOverhead = true;
            SkillCallout.ClearAll();
            PlayerController.InputEnabled = false;
            // Herkes öldüyse kendi karakterin ayağa kalkıp yenilgi pozunu verir (sadece görüntü; istatistik değişmez)
            if (hero.IsDead && hero.Visual != null) hero.Visual.SetDead(false);
            tpCamera.Showcase = true;
            tpCamera.Target = hero.transform;
            hero.transform.rotation = Quaternion.LookRotation(hero.Facing.sqrMagnitude > 0.01f ? hero.Facing : Vector3.forward);
            Vector3 fwd = hero.Facing; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            tpCamera.Yaw = Quaternion.LookRotation(-fwd).eulerAngles.y + 25f; // önden, hafif yandan
            tpCamera.Pitch = 6f;
            if (hero.Visual != null) hero.Visual.PlayEndPose(won);
            // takım arkadaşları da sevinsin / üzülsün
            foreach (var f in won ? teamA : teamB) if (f != hero && f.Visual != null) f.Visual.PlayEndPose(true);
        }

        void Cleanup()
        {
            if (tpCamera != null) tpCamera.Showcase = false;
            CharacterVisual.HideOverhead = false;
            SkillCallout.ClearAll();
            StopWorldEffects();
            PlayerController.InputEnabled = true;
            PowerUp.ClearAll();
            StopAllCoroutines();
            Time.timeScale = 1f;
            roundActive = false;
            foreach (var f in AllFighters()) if (f != null) Destroy(f.gameObject);
            teamA.Clear(); teamB.Clear();
            player = null;
            playerController = null;
            spectating = null;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            foreach (var a in FindObjectsByType<DelayedArea>(FindObjectsSortMode.None)) Destroy(a.gameObject);
            foreach (var h in FindObjectsByType<HazardRunner>(FindObjectsSortMode.None)) Destroy(h.gameObject);
        }
    }
}
