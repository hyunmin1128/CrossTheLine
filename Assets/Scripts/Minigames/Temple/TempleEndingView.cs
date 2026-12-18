using System.Collections;
using TMPro;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleEndingView : MonoBehaviour
    {
        [SerializeField] TMP_Text elapsed, waves, people, animals;
        [SerializeField] TMP_Text cows, sheep, doves;
        [SerializeField, Min(0)] float revealSeconds = .35f;
        public bool Ready { get; private set; }

        public void Show(float duration, int wavesCleared, int totalWaves, int peopleExited, int[] animalsExited)
        {
            int seconds = Mathf.FloorToInt(duration);
            elapsed.SetText($"Time Elapsed   {seconds / 60:00}:{seconds % 60:00}");
            waves.SetText($"Waves Cleared   {wavesCleared} / {totalWaves}");
            people.SetText($"People Guided Out   {peopleExited}");
            animals.SetText($"Animals Guided Out   {animalsExited[0] + animalsExited[1] + animalsExited[2]}");
            cows.SetText(animalsExited[0].ToString());
            sheep.SetText(animalsExited[1].ToString());
            doves.SetText(animalsExited[2].ToString());
            gameObject.SetActive(true);
            Ready = false;
            var group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            StartCoroutine(Reveal(group));
        }

        IEnumerator Reveal(CanvasGroup group)
        {
            float elapsed = 0;
            while (elapsed < revealSeconds)
            {
                group.alpha = Mathf.SmoothStep(0, 1, elapsed / revealSeconds);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            group.alpha = 1;
            Ready = true;
        }
    }
}
