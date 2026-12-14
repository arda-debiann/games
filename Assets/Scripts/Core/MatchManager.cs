using System.Collections;
using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Maç akışı: karakter seçimi → geri sayım → raunt (90 sn) → 3 rauntun en iyisi → sonuç ekranı.
    /// Şimdilik rakip bot. Online PvP eklenince BotBrain yerine ağdan gelen oyuncu kullanılacak.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public const float RoundTime = 90f;
        public const int WinsNeeded = 2;

        Hud hud;
        ThirdPersonCamera tpCamera;
        PlayerController playerController;
        QualityManager quality;
        Fighter player, enemy;
        int playerWins, enemyWins;
        float timeLeft;
        bool roundActive;
        Element lastChoice;

        void Start()
        {
            ArenaBuilder.Build();
            tpCamera = ThirdPersonCamera.Setup();
            quality = QualityManager.Create(tpCamera.Cam);

            hud = Hud.Create();
            hud.CharacterChosen = StartMatch;
            hud.PlayAgain = () => StartMatch(lastChoice);
            hud.ChangeCharacter = () => { Cleanup(); hud.ShowSelect(); };
            hud.JumpButton.Pressed = () => { if (player != null) player.Jump(); };
            hud.ToggleQuality = () => { quality.Toggle(); hud.SetQualityLabel(quality.High); };
            hud.SetQualityLabel(quality.High);
            hud.ShowSelect();
        }

        void StartMatch(Element choice)
        {
            Cleanup();
            lastChoice = choice;

            // Bot, oyuncudan farklı rastgele bir element alır
            Element botElement;
            do { botElement = (Element)Random.Range(0, 4); } while (botElement == choice);

            player = SpawnFighter(choice, 0);
            enemy = SpawnFighter(botElement, 1);

            playerController = player.gameObject.AddComponent<PlayerController>();
            playerController.Fighter = player;
            playerController.Joystick = hud.Joystick;
            playerController.Look = hud.Look;
            playerController.Camera = tpCamera;
            player.SkillUsed += (f, i) => hud.KickCrosshair(i == 0 ? 10f : 22f);
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                hud.SkillButtons[i].Pressed = () => player.TryUseSkill(idx);
            }

            var bot = enemy.gameObject.AddComponent<BotBrain>();
            bot.Fighter = enemy;
            bot.Difficulty = 0.5f; // (tahmin) orta zorluk

            player.Died += OnDied;
            enemy.Died += OnDied;


            playerWins = enemyWins = 0;
            hud.ShowBattle(player, enemy);
            StartCoroutine(RoundRoutine());
        }

        Fighter SpawnFighter(Element e, int team)
        {
            var go = new GameObject(ElementInfo.HeroName(e) + (team == 0 ? " (Oyuncu)" : " (Bot)"));
            go.AddComponent<CharacterController>();
            var f = go.AddComponent<Fighter>();
            f.Init(e, team);
            return f;
        }

        IEnumerator RoundRoutine()
        {
            roundActive = false;
            Vector3 p0 = ArenaBuilder.SpawnPoint(0), p1 = ArenaBuilder.SpawnPoint(1);
            player.ResetForRound(p0, (p1 - p0).normalized);
            enemy.ResetForRound(p1, (p0 - p1).normalized);
            player.CanAct = enemy.CanAct = false;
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
            player.CanAct = enemy.CanAct = true;
            roundActive = true;
        }

        void Update()
        {
            if (player == null || enemy == null) return;
            hud.UpdateBattle(player, enemy, timeLeft, playerWins, enemyWins);
            hud.SetCrosshairOnEnemy(playerController != null && playerController.Aimed != null && playerController.Aimed.Team != player.Team);
            // Telefonda temel saldırı düğmesini basılı tutunca seri atış
            if (roundActive && hud.SkillButtons[0].Held) player.TryUseSkill(0);
            if (!roundActive) return;

            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
                EndRound(player.Health >= enemy.Health);
        }

        void OnDied(Fighter f)
        {
            hud.SetCrosshairOnEnemy(playerController != null && playerController.Aimed != null && playerController.Aimed.Team != player.Team);
            // Telefonda temel saldırı düğmesini basılı tutunca seri atış
            if (roundActive && hud.SkillButtons[0].Held) player.TryUseSkill(0);
            if (!roundActive) return;
            EndRound(f == enemy);
        }

        void EndRound(bool playerWon)
        {
            roundActive = false;
            player.CanAct = enemy.CanAct = false;
            player.SetMoveInput(Vector3.zero);
            if (playerWon) playerWins++; else enemyWins++;
            StartCoroutine(AfterRound(playerWon));
        }

        IEnumerator AfterRound(bool playerWon)
        {
            hud.Flash(playerWon ? "RAUNDU KAZANDIN" : "RAUNDU KAYBETTİN", 2f);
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
            if (player != null) Destroy(player.gameObject);
            if (enemy != null) Destroy(enemy.gameObject);
            player = enemy = null;
            playerController = null;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            foreach (var a in FindObjectsByType<DelayedArea>(FindObjectsSortMode.None)) Destroy(a.gameObject);
        }
    }
}
