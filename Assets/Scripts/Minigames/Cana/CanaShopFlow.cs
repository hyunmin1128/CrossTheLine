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
        public GameObject retryPrompt;
        public GameObject yesHighlight, noHighlight;
        public CanaResultsScreen resultsScreen;
        public string titleScene = "TitleMenu";
        public string clearScene = "MainScene3";
        public bool enableTestShopShortcut;
        [Min(.01f)] public float fadeSeconds = .45f;
        [Min(.01f)] public float slideSeconds = .42f;
        [Min(1)] public float slideDistance = 12;
        public bool IsTransitioning { get; private set; }
        bool handledDefeat;
        bool choosingRetry;
        bool retryYes;
        float? previewTimeScale;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (enableTestShopShortcut && !IsTransitioning && resultsScreen && keyboard != null &&
                (keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame))
            {
                IsTransitioning = true;
                StartCoroutine(PreviewResults());
                return;
            }
            if (enableTestShopShortcut && !IsTransitioning && keyboard != null &&
                (!round.Finished || shop.IsOpen) &&
                (keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame))
                shop.upgrades.TestUnlocks = true;

            if (enableTestShopShortcut && !IsTransitioning && !shop.IsOpen && !round.Finished && keyboard != null)
            {
                if (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame)
                    round.dissatisfaction.FailForTesting();
                else if (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame)
                    round.ClearForTesting();
            }
            if (round.Cleared && !IsTransitioning)
            {
                IsTransitioning = true;
                StartCoroutine(LeaveAfterClear());
                return;
            }
            if (choosingRetry)
            {
                ReadRetryInput();
                return;
            }
            if (handledDefeat) return;
            if (!round.dissatisfaction.IsGameOver)
            {
                if (enableTestShopShortcut && !IsTransitioning && keyboard?.tabKey.wasPressedThisFrame == true)
                {
                    if (shop.IsOpen) RestartRound();
                    else
                    {
                        shop.OpenShop();
                        CanaAudio.Play(CanaSound.StoreOpen);
                    }
                }
                return;
            }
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
            SceneSequenceLink.SkipAutomaticOnNextArrival(clearScene);
            SceneFadeTransition.Load(clearScene, fadeSeconds);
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
            yield return FadeTo(1);
            round.HideResult = true;
            if (round.result) round.result.gameObject.SetActive(false);
            retryPrompt.SetActive(true);
            SelectRetry(true);
            yield return FadeTo(0);
            choosingRetry = true;
        }

        void ReadRetryInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool left = keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame;
            bool right = keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;
            if (left != right && retryYes != left)
            {
                SelectRetry(left);
                CanaAudio.Play(CanaSound.Pop);
            }
            if (!InteractionInput.ConfirmPressed(keyboard)) return;
            choosingRetry = false;
            StartCoroutine(ResolveRetry());
        }

        void SelectRetry(bool yes)
        {
            retryYes = yes;
            yesHighlight.SetActive(yes);
            noHighlight.SetActive(!yes);
        }

        IEnumerator ResolveRetry()
        {
            yield return FadeTo(1);
            if (!retryYes)
            {
                yield return SceneManager.LoadSceneAsync(titleScene);
                yield break;
            }
            retryPrompt.SetActive(false);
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
