using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrossTheLine.Cana
{
    public sealed class CanaShopFlow : MonoBehaviour
    {
        public CanaShop shop;
        public CanaRound round;
        public CanvasGroup fade;
        public CanaResultsScreen resultsScreen;
        public string titleScene = "TitleMenu";
        public string clearScene = "MainScene3";
        public bool enableTestShortcuts;
        [Min(.01f)] public float fadeSeconds = .45f;
        [Min(.01f)] public float slideSeconds = .42f;
        [Min(1)] public float slideDistance = 12;
        public bool IsTransitioning { get; private set; }
        bool handledDefeat;
        GameOverMenu defeatMenu;
        float? previewTimeScale;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (!IsTransitioning && !shop.IsOpen && !round.Finished && keyboard != null &&
                (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame))
                round.ClearForTesting();

            if (round.Cleared && !IsTransitioning)
            {
                IsTransitioning = true;
                StartCoroutine(LeaveAfterClear());
                return;
            }
            if (enableTestShortcuts && !IsTransitioning && resultsScreen && keyboard != null &&
                (keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame))
            {
                IsTransitioning = true;
                StartCoroutine(PreviewResults());
                return;
            }
            if (enableTestShortcuts && !IsTransitioning && keyboard != null &&
                (!round.Finished || shop.IsOpen) &&
                (keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame))
                shop.upgrades.TestUnlocks = true;

            if (enableTestShortcuts && !IsTransitioning && !shop.IsOpen && !round.Finished && keyboard != null &&
                (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame))
                round.dissatisfaction.FailForTesting();
            if (handledDefeat || !round.dissatisfaction.IsGameOver) return;
            handledDefeat = true;
            CanaRunStats.Current.GameOvers++;
            IsTransitioning = true;
            StartCoroutine(ShowRetryPrompt());
        }

        IEnumerator LeaveAfterClear()
        {
            if (CanaAudio.Instance) CanaAudio.Instance.PlayAcrossScene(CanaSound.Clear);
            yield return new WaitForSecondsRealtime(.6f);
            if (resultsScreen)
            {
                yield return FadeTo(1);
                var stats = CanaRunStats.Current;
                resultsScreen.Show(stats, stats.MostMissed, false);
                yield return FadeTo(0);
                yield return new WaitUntil(() => InteractionInput.ConfirmPressed(Keyboard.current));
            }
            string destination = Application.CanStreamedLevelBeLoaded(clearScene) ? clearScene : titleScene;
            SceneSequenceLink.SkipAutomaticOnNextArrival(destination);
            float transitionSeconds = Mathf.Max(fadeSeconds, CrossTheLine.Minigames.MinigameFadeVoice.AtmosphereFadeOut);
            if (CanaAudio.Instance) CanaAudio.Instance.FadeMusic(transitionSeconds);
            SceneFadeTransition.Load(destination, transitionSeconds);
        }

        IEnumerator PreviewResults()
        {
            previewTimeScale = Time.timeScale;
            Time.timeScale = 0;
            CanaRunStats.Current.PausedForPreview = true;
            var sample = new CanaRunStats
            {
                GoldEarned = 18500, Servings = 176, Missed = 23, Dashes = 48,
                Teleports = 31, GameOvers = 2, Seconds = 1264
            };
            var actor = shop.inventory.spawner.impatientPrefab;
            var guest = new CanaRunStats.MissedGuest
            {
                Kind = CanaCustomerKind.Impatient, Count = 9,
                Idle = actor.idleAnimation, Sprite = actor.characterSprite.sprite
            };
            resultsScreen.Show(sample, guest, true);
            yield return null;
            yield return new WaitUntil(() => InteractionInput.ConfirmPressed(Keyboard.current));
            resultsScreen.gameObject.SetActive(false);
            yield return null;
            RestorePreviewTime();
            IsTransitioning = false;
        }

        void RestorePreviewTime()
        {
            if (!previewTimeScale.HasValue) return;
            Time.timeScale = previewTimeScale.Value;
            previewTimeScale = null;
            CanaRunStats.Current.PausedForPreview = false;
        }

        void OnDisable() => RestorePreviewTime();

        IEnumerator ShowRetryPrompt()
        {
            CanaAudio.Play(CanaSound.GameOver);
            round.HideResult = true;
            if (round.result) round.result.gameObject.SetActive(false);
            yield return FadeTo(1);
            defeatMenu = GameOverMenu.Open(() => StartCoroutine(ResolveRetry()));
            yield return FadeTo(0);
            if (defeatMenu) defeatMenu.EnableChoices();
        }

        IEnumerator ResolveRetry()
        {
            yield return FadeTo(1);
            if (defeatMenu) defeatMenu.Close();
            defeatMenu = null;
            shop.inventory.ClearRoundEffects();
            shop.player.ClearForShop();
            shop.inventory.spawner.ClearForShop();
            round.dissatisfaction.gauge.enabled = false;
            shop.OpenShop();
            shop.ShowFirstVisit();
            fade.alpha = .95f;
            CanaAudio.Play(CanaSound.StoreOpen);
            yield return FadeTo(0);
            IsTransitioning = false;
        }

        public void RestartRound()
        {
            if (IsTransitioning || !shop.IsOpen || shop.TutorialActive) return;
            IsTransitioning = true;
            StartCoroutine(SlideAndRestart());
        }

        IEnumerator SlideAndRestart()
        {
            bool reload = round.Finished;
            if (reload && CanaAudio.Instance) CanaAudio.Instance.PlayAcrossScene(CanaSound.StoreOpen);
            else CanaAudio.Play(CanaSound.StoreOpen);
            var visual = shop.visuals.transform;
            var start = visual.position;
            float duration = Mathf.Max(.01f, slideSeconds);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / duration;
                float distance = Mathf.Max(1f / 16, Mathf.Round(slideDistance * t * (2 - t) * 16) / 16);
                visual.position = start + Vector3.down * distance;
                yield return null;
            }
            visual.position = start + Vector3.down * slideDistance;
            yield return null;
            shop.CloseShop();
            visual.position = start;
            if (!reload)
            {
                IsTransitioning = false;
                yield break;
            }
            PlayerPrefs.Save();
            CanaShopTestReset.PreserveNextRound = true;
            SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        IEnumerator FadeTo(float target)
        {
            float from = fade.alpha;
            float duration = Mathf.Max(.01f, fadeSeconds);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                fade.alpha = Mathf.SmoothStep(from, target, elapsed / duration);
                yield return null;
            }
            fade.alpha = target;
        }
    }
}
