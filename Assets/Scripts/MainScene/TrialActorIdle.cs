using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class TrialActorIdle : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [SerializeField, Min(.01f)] float frameSeconds = .27f;
    [SerializeField, Min(0)] float standingFootInsetPixels = 1f, idleFootInsetPixels = 1f;

    SpriteRenderer body;
    Sprite standing;
    Vector3 position, scale, foot;
    float started;
    int frame = -1;

    void OnEnable()
    {
        if (frames == null || frames.Length == 0) return;
        body = GetComponent<SpriteRenderer>();
        standing = body.sprite;
        position = transform.position;
        scale = transform.localScale;
        foot = new Vector3(body.bounds.center.x, body.bounds.min.y + standingFootInsetPixels * scale.y / standing.pixelsPerUnit, position.z);
        started = Time.unscaledTime;
        frame = -1;
        Update();
    }

    void Update()
    {
        if (!body) return;
        int next = Mathf.FloorToInt((Time.unscaledTime - started) / frameSeconds) % frames.Length;
        if (next == frame) return;
        frame = next;
        body.sprite = frames[frame];
        transform.localScale = scale * (body.sprite.pixelsPerUnit / standing.pixelsPerUnit);
        transform.position = position;
        Vector3 currentFoot = new Vector3(body.bounds.center.x,
            body.bounds.min.y + idleFootInsetPixels * scale.y / standing.pixelsPerUnit, position.z);
        transform.position += foot - currentFoot;
        var aligned = transform.position;
        aligned.x = Mathf.Round(aligned.x * 100) / 100;
        aligned.y = Mathf.Round(aligned.y * 100) / 100;
        transform.position = aligned;
    }

    void OnDisable()
    {
        if (!body) return;
        body.sprite = standing;
        transform.position = position;
        transform.localScale = scale;
        body = null;
    }
}
