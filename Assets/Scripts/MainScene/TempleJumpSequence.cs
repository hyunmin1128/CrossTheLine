using System.Collections;
using UnityEngine;

public sealed class TempleJumpSequence : MonoBehaviour
{
    [SerializeField] SpriteRenderer jesus;
    [SerializeField] Sprite[] jumpFrames;
    [SerializeField] Sprite angelPose;
    [SerializeField] Transform fallEnd, riseEnd;
    [SerializeField] Transform upperRightView;

    [Header("Jump preparation")]
    [SerializeField, Min(.01f)] float preparationFrameSeconds = .06f;
    [SerializeField, Min(.01f)] float crouchSeconds = .22f;
    [SerializeField, Min(.01f)] float releaseFrameSeconds = .035f;

    [Header("Flight")]
    [SerializeField, Min(.01f)] float launchSeconds = .20f, fallSeconds = .84f, riseSeconds = 2.8f;
    [SerializeField, Min(0)] float jumpHeight = .24f;
    [SerializeField, Range(0, 1)] float launchShare = .60f;

    [Header("Camera")]
    [SerializeField, Min(.01f)] float jumpPanSeconds = .62f;

    public IEnumerator PlayFall(Camera view, bool panIntoJump)
    {
        if (jesus.TryGetComponent<TrialActorIdle>(out var idle)) idle.enabled = false;
        if (panIntoJump)
            StartCoroutine(PanIntoJump(view));
        else
            view.transform.position = upperRightView.position;
        // The standing cut includes a transparent pixel below the feet.
        float standingFootInset = 1f / jesus.sprite.pixelsPerUnit;
        SetPose(jumpFrames[0]);
        jesus.transform.position += Vector3.up * standingFootInset;
        const int crouchFrame = 2;
        const int firstReleaseFrame = crouchFrame + 1;
        for (int i = 0; i <= crouchFrame; i++)
        {
            jesus.sprite = jumpFrames[i];
            yield return new WaitForSecondsRealtime(i == crouchFrame ? crouchSeconds : preparationFrameSeconds);
        }

        Vector3 from = Feet();
        Vector3 to = fallEnd.position;
        float apex = from.y + jumpHeight;
        float flightSeconds = launchSeconds + fallSeconds;
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < flightSeconds; elapsed = Time.unscaledTime - start)
        {
            int frame = firstReleaseFrame + Mathf.FloorToInt(elapsed / releaseFrameSeconds);
            jesus.sprite = jumpFrames[Mathf.Min(frame, jumpFrames.Length - 1)];
            float remainingPush = 1f - Mathf.Clamp01(elapsed / launchSeconds);
            float push = 1f - remainingPush * remainingPush;
            float drop = Mathf.Clamp01((elapsed - launchSeconds) / fallSeconds);
            float height = Mathf.Lerp(from.y, apex, push) + (to.y - apex) * drop * drop;
            float travel = Mathf.Lerp(elapsed / flightSeconds, push, launchShare);
            MoveFeet(new Vector3(Mathf.Lerp(from.x, to.x, travel), height, from.z));
            yield return null;
        }
        MoveFeet(to);
    }

    IEnumerator PanIntoJump(Camera view)
    {
        Vector3 from = view.transform.position;
        Vector3 to = upperRightView.position;
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < jumpPanSeconds; elapsed = Time.unscaledTime - start)
        {
            view.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / jumpPanSeconds));
            yield return null;
        }
        view.transform.position = to;
    }

    public IEnumerator PlayRise()
    {
        SetPose(angelPose);
        Vector3 from = Feet();
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < riseSeconds; elapsed = Time.unscaledTime - start)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / riseSeconds);
            MoveFeet(Vector3.Lerp(from, riseEnd.position, progress));
            yield return null;
        }
        MoveFeet(riseEnd.position);
    }

    void SetPose(Sprite sprite)
    {
        Vector3 feet = Feet();
        jesus.sprite = sprite;
        MoveFeet(feet);
    }

    Vector3 Feet() => new Vector3(jesus.bounds.center.x, jesus.bounds.min.y, jesus.transform.position.z);
    void MoveFeet(Vector3 position) => jesus.transform.position += position - Feet();
}
