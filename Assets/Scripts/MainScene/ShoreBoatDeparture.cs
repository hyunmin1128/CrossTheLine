using System.Collections;
using UnityEngine;

public sealed class ShoreBoatDeparture : MonoBehaviour
{
    [SerializeField] SpriteRenderer peter;
    [SerializeField] Transform shoreEdge;
    [SerializeField] Transform boatSeat;
    [SerializeField] Sprite[] walkFrames;
    [SerializeField, Min(.01f)] float walkSpeed = 5f;
    [SerializeField, Min(1)] float walkFramesPerSecond = 10f;
    [SerializeField, Min(.01f)] float boardingSeconds = .45f;
    [SerializeField, Min(0)] float boardingArc = .35f;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;
    [SerializeField] string nextScene = "MainScene7-1";
    [SerializeField, Min(.01f)] float fadeSeconds = .7f;

    public void BoardPeter() => StartCoroutine(Board());

    IEnumerator Board()
    {
        // The final dialogue event runs before the dialogue panel closes.
        yield return null;
        Transform feet = peter.transform.parent;
        Sprite standingFrame = peter.sprite;
        Vector3 standingScale = peter.transform.localScale;
        if (peter.TryGetComponent(out PixelSpriteMotion idle)) idle.enabled = false;
        peter.flipX = false;

        Vector3 start = feet.position;
        float walkSeconds = Vector3.Distance(start, shoreEdge.position) / walkSpeed;
        for (float elapsed = 0; elapsed < walkSeconds; elapsed += Time.deltaTime)
        {
            feet.position = Snap(Vector3.Lerp(start, shoreEdge.position, elapsed / walkSeconds));
            AnimateWalk(elapsed);
            yield return null;
        }

        for (float elapsed = 0; elapsed < boardingSeconds; elapsed += Time.deltaTime)
        {
            float progress = elapsed / boardingSeconds;
            var position = Vector3.Lerp(shoreEdge.position, boatSeat.position, progress);
            position.y += Mathf.Sin(progress * Mathf.PI) * boardingArc;
            feet.position = Snap(position);
            AnimateWalk(walkSeconds + elapsed);
            yield return null;
        }

        feet.SetParent(boatSeat, false);
        feet.localPosition = Vector3.zero;
        peter.transform.localScale = standingScale;
        peter.sprite = standingFrame;
        SceneFadeTransition.Load(nextScene, fadeSeconds);
    }

    void AnimateWalk(float elapsed)
    {
        int frame = Mathf.FloorToInt(elapsed * walkFramesPerSecond) % walkFrames.Length;
        peter.sprite = walkFrames[frame];
        peter.transform.localScale = Vector3.one * (peter.sprite.pixelsPerUnit / pixelsPerUnit);
    }

    Vector3 Snap(Vector3 position)
    {
        position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
        position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
        return position;
    }
}
