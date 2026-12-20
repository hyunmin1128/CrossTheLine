using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    [RequireComponent(typeof(Image))]
    [DefaultExecutionOrder(100)]
    public sealed class FastingWalkingImagePixelFit : MonoBehaviour
    {
        Image image;
        RectTransform rect;
        RectTransform parent;
        Vector2 originalAnchorMin, originalAnchorMax, originalSize, originalPosition;
        bool initialized;

        void LateUpdate()
        {
            if (!initialized)
            {
                image = GetComponent<Image>();
                rect = image.rectTransform;
                parent = rect.parent as RectTransform;
                if (!parent) return;
                originalAnchorMin = rect.anchorMin;
                originalAnchorMax = rect.anchorMax;
                originalSize = rect.sizeDelta;
                originalPosition = rect.anchoredPosition;
                rect.anchorMin = rect.anchorMax = (originalAnchorMin + originalAnchorMax) * .5f;
                rect.pivot = Vector2.one * .5f;
                image.preserveAspect = false;
                initialized = true;
            }

            Sprite sprite = image.sprite;
            if (!sprite) return;
            Vector2 slot = Vector2.Scale(parent.rect.size, originalAnchorMax - originalAnchorMin) + originalSize;
            // The source is a 32x32 canvas; every visible pixel uses the same integer enlargement.
            float scale = Mathf.Max(1, Mathf.Floor(Mathf.Min(slot.x, slot.y) / 32));
            Vector2 size = sprite.rect.size * scale;
            Vector2 origin = parent.rect.min + Vector2.Scale(parent.rect.size, rect.anchorMin);
            Vector2 desiredBottomLeft = origin + originalPosition - sprite.pivot * scale;
            Vector2 alignedBottomLeft = new Vector2(Mathf.Round(desiredBottomLeft.x), Mathf.Round(desiredBottomLeft.y));
            rect.sizeDelta = size;
            rect.anchoredPosition = alignedBottomLeft + size * .5f - origin;
        }
    }
}
