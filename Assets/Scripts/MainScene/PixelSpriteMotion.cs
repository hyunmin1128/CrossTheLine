using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class PixelSpriteMotion : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [SerializeField, Min(1)] float framesPerSecond = 8;
    [SerializeField, Min(0)] float verticalTravel;
    [SerializeField, Min(.01f)] float bobPeriod = 1.5f;
    [SerializeField, Min(0)] float bobPixelSize;
    [SerializeField] Transform linkedArtwork;
    [SerializeField] Vector2Int[] linkedPixelOffsets;
    SpriteRenderer artwork;
    Vector3 restingPosition;
    Vector3 linkedRestingPosition;
    float enabledAt;
    int displayedFrame;

    void Awake()
    {
        artwork = GetComponent<SpriteRenderer>();
        restingPosition = transform.localPosition;
        if (linkedArtwork)
            linkedRestingPosition = linkedArtwork.localPosition;
    }

    void OnEnable()
    {
        enabledAt = Time.time;
        displayedFrame = -1;
        Update();
    }

    void Update()
    {
        float elapsed = Time.time - enabledAt;
        if (frames is { Length: > 0 })
        {
            int frame = Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length;
            if (frame != displayedFrame)
            {
                artwork.sprite = frames[frame];
                displayedFrame = frame;
                if (linkedArtwork && linkedPixelOffsets?.Length == frames.Length)
                {
                    Vector2 pixels = linkedPixelOffsets[frame];
                    Vector3 offset = Vector3.Scale(pixels, transform.localScale) / artwork.sprite.pixelsPerUnit;
                    linkedArtwork.localPosition = linkedRestingPosition + offset;
                }
            }
        }

        if (verticalTravel > 0)
        {
            float phase = Mathf.Repeat(elapsed, bobPeriod) / bobPeriod;
            float height = verticalTravel * (1 - Mathf.Cos(phase * 2 * Mathf.PI)) * .5f;
            if (bobPixelSize > 0)
                height = Mathf.Round(height / bobPixelSize) * bobPixelSize;
            transform.localPosition = restingPosition + Vector3.up * height;
        }
    }
}
