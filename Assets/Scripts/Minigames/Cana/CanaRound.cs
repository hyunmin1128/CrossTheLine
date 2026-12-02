using TMPro;
using UnityEngine;

namespace CrossTheLine.Cana
{
    public sealed class CanaRound : MonoBehaviour
    {
        public CanaDissatisfaction dissatisfaction;
        public TextMeshPro timer;
        public TextMeshPro result;
        [Min(1)] public float duration = 600;
        [SerializeField] private float elapsed;
        [SerializeField] private bool cleared;
        public float Elapsed => elapsed;
        public bool Cleared => cleared;
        internal bool HideResult { get; set; }
        public bool Finished => cleared || dissatisfaction.IsGameOver;

        internal void ClearForTesting()
        {
            if (Finished) return;
            elapsed = duration;
            cleared = true;
        }

        private void Update()
        {
            if (!cleared && !CanaRunStats.Current.PausedForPreview)
                CanaRunStats.Current.Seconds += Time.unscaledDeltaTime;
            if (!Finished)
            {
                elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
                if (elapsed >= duration) cleared = true;
            }
            int seconds = Mathf.CeilToInt(Mathf.Max(0, duration - elapsed));
            timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            result.gameObject.SetActive(Finished && !HideResult);
            if (Finished) result.text = cleared ? "CLEAR" : "GAME OVER";
        }
    }
}
