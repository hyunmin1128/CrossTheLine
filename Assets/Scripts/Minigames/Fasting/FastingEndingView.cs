using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    public sealed class FastingEndingView : MonoBehaviour
    {
        [SerializeField] TMP_Text elapsedText, prayerText, hitsText, mostHitText, mostHitCountText;
        [SerializeField] Image obstacleImage, walker;
        [SerializeField] Sprite[] walkFrames;
        [SerializeField, Min(1)] float walkFramesPerSecond = 8;

        [Header("Continue")]
        [SerializeField] Button continueButton;
        [SerializeField, Tooltip("Name or build path of the scene to load after the clear screen.")]
        string nextSceneName;

        public void ContinueToNextScene()
        {
            if (!CanContinue() || SceneFadeTransition.IsTransitioning) return;
            continueButton.interactable = false;
            SceneFadeTransition.Load(nextSceneName.Trim(), .35f);
        }

        bool CanContinue() =>
            !string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName.Trim());

        public void Show(FastingTopDownGame game, Sprite obstacle, FastingTopDownHazard.Kind obstacleKind, int count)
        {
            int seconds = Mathf.FloorToInt(game.Elapsed);
            elapsedText.SetText($"Time elapsed  {seconds / 60:00}:{seconds % 60:00}");
            prayerText.SetText($"Time spent praying  {game.DirectPrayerSeconds:0.0}s");
            hitsText.SetText($"Obstacle hits  {game.DamageHitCount}");
            mostHitText.SetText(count > 0 ? ObstacleLabel(obstacleKind) : game.DamageHitCount == 0 ? "Perfect!" : string.Empty);
            mostHitCountText.SetText(count > 0 ? $"x{count}" : string.Empty);
            obstacleImage.sprite = obstacle;
            obstacleImage.enabled = count > 0 && obstacle;
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                label.font = JourneyRuntimeFonts.Resolve(label.font);
        }

        static string ObstacleLabel(FastingTopDownHazard.Kind kind) => kind switch
        {
            FastingTopDownHazard.Kind.Rock => "Rolling rock",
            FastingTopDownHazard.Kind.Sand => "Sandstorm",
            FastingTopDownHazard.Kind.Cactus => "Cactus",
            FastingTopDownHazard.Kind.Quicksand => "Quicksand",
            FastingTopDownHazard.Kind.Bat => "Bat",
            FastingTopDownHazard.Kind.Collapse => "Falling rocks",
            FastingTopDownHazard.Kind.Crack => "Fissure",
            FastingTopDownHazard.Kind.Tomb => "Skull tomb",
            FastingTopDownHazard.Kind.Wall => "Wall",
            FastingTopDownHazard.Kind.Poison => "Poisoned well",
            FastingTopDownHazard.Kind.Fire => "Lava vent",
            FastingTopDownHazard.Kind.Thorns => "Thornbush",
            FastingTopDownHazard.Kind.Pillar => "Flame pillar",
            FastingTopDownHazard.Kind.Reaper => "Reaper",
            _ => "Obstacle"
        };

        void OnEnable()
        {
            if (continueButton) continueButton.interactable = CanContinue();
            if (walkFrames.Length > 0) walker.sprite = walkFrames[0];
        }

        void Update()
        {
            if (walkFrames.Length > 0)
                walker.sprite = walkFrames[Mathf.FloorToInt(Time.unscaledTime * walkFramesPerSecond) % walkFrames.Length];
        }
    }
}
