using System.Collections;
using UnityEngine;

public sealed class FeedingConversationCamera : MonoBehaviour
{
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] GameObject andrew;
    [SerializeField, Min(0)] float panDistance = 1.25f;
    [SerializeField, Min(0)] float entranceDistance = 4.5f;
    [SerializeField, Min(.01f)] float panSeconds = .65f;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;

    public void RevealAndrew()
    {
        dialogue.SetSuspended(true);
        StartCoroutine(EnterFromLeft());
    }

    IEnumerator EnterFromLeft()
    {
        Vector3 cameraStart = transform.position;
        Vector3 cameraEnd = cameraStart + Vector3.left * panDistance;
        Transform actor = andrew.transform;
        Vector3 actorEnd = actor.position;
        Vector3 actorStart = actorEnd + Vector3.left * entranceDistance;
        actor.position = actorStart;
        andrew.SetActive(true);

        for (float elapsed = 0; elapsed < panSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0, 1, elapsed / panSeconds);
            transform.position = SnapX(Vector3.Lerp(cameraStart, cameraEnd, progress));
            actor.position = SnapX(Vector3.Lerp(actorStart, actorEnd, progress));
            yield return null;
        }

        transform.position = cameraEnd;
        actor.position = actorEnd;
        dialogue.ResumeAfterEvent();
    }

    Vector3 SnapX(Vector3 position)
    {
        position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
        return position;
    }
}
