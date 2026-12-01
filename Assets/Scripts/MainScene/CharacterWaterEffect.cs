using UnityEngine;

[DefaultExecutionOrder(500)]
public class CharacterWaterEffect : MonoBehaviour
{
    public SpriteRenderer character;
    public SpriteRenderer ripple;
    public Material waterMaterial;
    public Vector2 offset;
    public int sortingOffset = 1;
    [Min(1)] public int pixelsPerUnit = 16;
    public Sprite[] frames;
    [Min(0)] public float feetSubmergedDepth = .25f;
    [Min(.01f)] public float fullRippleDepth = 1.4f;
    [Min(0)] public float framesPerSecond = 10;
    float animationTime;
    bool wasMovingAtFullDepth;
    Vector3 previousPosition;

    public bool IsInWater { get; private set; }

    void OnEnable()
    {
        previousPosition = transform.position;
        animationTime = 0;
        wasMovingAtFullDepth = false;
        if (ripple) ripple.enabled = false;
    }

    void LateUpdate()
    {
        if (!character || !ripple || !waterMaterial)
        {
            IsInWater = false;
            if (ripple) ripple.enabled = false;
            return;
        }
        var bounds = waterMaterial.GetVector("_WaterBounds");
        float surface = waterMaterial.GetFloat("_SurfaceY");
        var characterBounds = character.bounds;
        float x = characterBounds.center.x;
        float depth = surface - characterBounds.min.y;
        IsInWater = character.enabled && character.gameObject.activeInHierarchy &&
            x >= bounds.x && x <= bounds.y && depth > 0;

        var position = transform.position;
        bool moving = ((Vector2)(position - previousPosition)).sqrMagnitude > .000001f;
        previousPosition = position;
        ripple.enabled = IsInWater && depth >= feetSubmergedDepth;
        if (!ripple.enabled)
        {
            wasMovingAtFullDepth = false;
            return;
        }

        if (frames != null && frames.Length > 0)
        {
            int last = frames.Length - 1;
            float fullDepth = Mathf.Max(feetSubmergedDepth + .01f, fullRippleDepth);
            float progress = Mathf.InverseLerp(feetSubmergedDepth, fullDepth, depth);
            int frame = Mathf.FloorToInt(progress * last);

            bool movingAtFullDepth = progress >= 1 && moving && framesPerSecond > 0;
            if (movingAtFullDepth)
            {
                animationTime = wasMovingAtFullDepth
                    ? Mathf.Repeat(animationTime + Time.deltaTime, frames.Length / framesPerSecond)
                    : last / framesPerSecond;
                frame = Mathf.Min(last, Mathf.FloorToInt(animationTime * framesPerSecond + .0001f));
            }
            wasMovingAtFullDepth = movingAtFullDepth;
            ripple.sprite = frames[frame];
        }
        ripple.sortingLayerID = character.sortingLayerID;
        ripple.sortingOrder = character.sortingOrder + sortingOffset;
        float grid = Mathf.Max(1, pixelsPerUnit);
        var surfaceAnchor = new Vector3(bounds.x + Mathf.Round((x + offset.x - bounds.x) * grid) / grid,
                surface + Mathf.Round(offset.y * grid) / grid, character.transform.position.z);
        var center = ripple.sprite ? ripple.sprite.bounds.center : Vector3.zero;
        var scale = ripple.transform.lossyScale;
        ripple.transform.position = surfaceAnchor - new Vector3(center.x * scale.x, center.y * scale.y, 0);
    }
    void OnDisable() { IsInWater = false; if (ripple) ripple.enabled = false; }
}
