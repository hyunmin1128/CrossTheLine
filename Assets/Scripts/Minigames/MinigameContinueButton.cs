using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    [RequireComponent(typeof(Button))]
    public sealed class MinigameContinueButton : MonoBehaviour
    {
        [SerializeField, Tooltip("Name or build path of the next scene.")]
        string nextSceneName;

        Button button;

        void Awake() => button = GetComponent<Button>();

        void OnEnable()
        {
            button.interactable = CanContinue();
            button.onClick.AddListener(Continue);
        }

        void OnDisable() => button.onClick.RemoveListener(Continue);

        bool CanContinue() =>
            !string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName.Trim());

        void Continue()
        {
            if (!CanContinue() || SceneFadeTransition.IsTransitioning) return;
            button.interactable = false;
            SceneFadeTransition.Load(nextSceneName.Trim(), .35f);
        }
    }
}
