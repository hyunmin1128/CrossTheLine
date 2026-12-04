using TMPro;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleEndingView : MonoBehaviour
    {
        [SerializeField] TMP_Text elapsed, waves, people, animals;
        [SerializeField] TMP_Text cows, sheep, doves;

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
        }
    }
}
