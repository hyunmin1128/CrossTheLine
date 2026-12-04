using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    public sealed class MinigameStartScreen : MonoBehaviour
    {
        [SerializeField] Button startButton;
        [SerializeField] Image animatedImage;
        [SerializeField] Sprite[] animationFrames;
        [SerializeField, Min(1)] float framesPerSecond = 8;

        public static void Install(string resourcePath, ref GameObject introduction, ref Button button)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (!prefab || !prefab.TryGetComponent<MinigameStartScreen>(out _)) return;

            var screen = Instantiate(prefab, introduction.transform.parent).GetComponent<MinigameStartScreen>();
            screen.transform.SetAsLastSibling();
            introduction.SetActive(false);
            introduction = screen.gameObject;
            button = screen.startButton;
        }

        void Update()
        {
            if (animationFrames.Length == 0) return;
            int frame = Mathf.FloorToInt(Time.unscaledTime * framesPerSecond) % animationFrames.Length;
            animatedImage.sprite = animationFrames[frame];
        }
    }
}
