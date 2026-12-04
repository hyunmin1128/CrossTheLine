using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    public sealed class MinigameStartScreen : MonoBehaviour
    {
        [SerializeField] Image animatedImage;
        [SerializeField] Sprite[] animationFrames;
        [SerializeField, Min(1)] float framesPerSecond = 8;

        void Update()
        {
            if (animationFrames.Length == 0) return;
            int frame = Mathf.FloorToInt(Time.unscaledTime * framesPerSecond) % animationFrames.Length;
            animatedImage.sprite = animationFrames[frame];
        }
    }
}
