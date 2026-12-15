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

        void Start()
        {
            ArenaBuilder.Build();
            tpCamera = ThirdPersonCamera.Setup();
            quality = QualityManager.Create(tpCamera.Cam);

            hud = Hud.Create();
            hud.CharacterChosen = StartMatch;
            hud.ModeChosen = size => teamSize = size;
            hud.PlayAgain = () => StartMatch(lastChoice);
            hud.ChangeCharacter = () => { Cleanup(); hud.ShowSelect(); };
            hud.JumpButton.Pressed = () => { if (player != null) player.Jump(); };
            hud.ToggleQuality = () => { quality.Toggle(); hud.SetQualityLabel(quality.High); };
            hud.SetQualityLabel(quality.High);
            hud.ShowSelect();
            Fighter.AnySkillUsed += OnAnySkillUsed;
        }

        void OnDestroy() => Fighter.AnySkillUsed -= OnAnySkillUsed;

        void OnAnySkillUsed(Fighter f, int index)
        {
            // Özel yetenek ve ultide yeteneğin adı karakterin üstünde belirir (temel saldırıda değil, ekran dolmasın)
            if (index == 0) return;
            SkillCallout.Spawn(f, f.Skills[index].Name, f.Skills[index].IsUltimate);
        }

        void StartMatch(Element choice)
        {
            Cleanup();
            lastChoice = choice;

            // Takımlar: sen + (n-1) bot arkadaş, karşıda n bot. Aynı takımda mümkünse farklı elementler.
            player = SpawnFighter(choice, 0, "SEN", true);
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

            playerController = player.gameObject.AddComponent<PlayerController>();
            playerController.Fighter = player;
            playerController.Joystick = hud.Joystick;
            playerController.Look = hud.Look;
            playerController.Camera = tpCamera;
            player.SkillUsed += (f, i) => hud.KickCrosshair(i == 0 ? 10f : 22f);
            for (int i = 0; i < hud.SkillButtons.Length; i++)
            {
                int idx = i;
                hud.SkillButtons[i].Pressed = () => player.TryUseSkill(idx);
            }

            foreach (var f in AllFighters())
            {
                if (f != player)
                {
                    var bot = f.gameObject.AddComponent<BotBrain>();
                    bot.Fighter = f;
                    bot.Difficulty = 0.5f; // (tahmin) orta zorluk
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
            timeLeft = RoundTime;
            tpCamera.SnapBehind(player.transform);

            hud.Flash($"RAUNT {playerWins + enemyWins + 1}", 1.2f);
            yield return new WaitForSeconds(1.3f);
            for (int i = 3; i > 0; i--)
            {
                hud.Flash(i.ToString(), 0.9f);
                yield return new WaitForSeconds(0.8f);
            }
            hud.Flash("SAVAŞ!", 0.8f);
            SetCanAct(true);
            roundActive = true;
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

        void Update()
        {
            if (player == null) return;
            hud.UpdateBattle(player, teamA, teamB, timeLeft, playerWins, enemyWins);
            hud.SetCrosshairOnEnemy(playerController != null && playerController.Aimed != null && playerController.Aimed.Team != player.Team);
            // Telefonda temel saldırı düğmesini basılı tutunca seri atış
            if (roundActive && hud.SkillButtons[0].Held) player.TryUseSkill(0);

            // Sen öldüysen ve takımında yaşayan varsa kamera onu izler
            if (roundActive && player.IsDead && (spectating == null || spectating.GetComponent<Fighter>().IsDead))
            {
                foreach (var f in teamA)
                    if (!f.IsDead) { spectating = f.transform; tpCamera.Target = spectating; hud.Flash("İZLİYORSUN: " + f.DisplayName, 1.2f); break; }
            }

            if (!roundActive) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
                EndRound(TeamHealth(teamA) >= TeamHealth(teamB));
        }

        void OnDied(Fighter f)
        {
            if (!roundActive) return;
            if (f.Team == 1 && f != null) hud.ShowKill(f.DisplayName, true);
            else if (f.Team == 0) hud.ShowKill(f.DisplayName, false);
            if (Alive(teamB) == 0) EndRound(true);
            else if (Alive(teamA) == 0) EndRound(false);
        }

        void EndRound(bool playerWon)
        {
            roundActive = false;
            SetCanAct(false);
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
                hud.ShowResult(playerWins > enemyWins);
            }
            else
                StartCoroutine(RoundRoutine());
        }

        void Cleanup()
        {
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
