using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(10020)]
public sealed class BaptismDove : MonoBehaviour
{
    public enum FlightPhase { Hidden, Arriving, Hovering, Departing }
    public SpriteRenderer image;
    public Animator animator;
    [Min(.05f)] public float arrivalSeconds = .8f;
    [Min(0)] public float hoverSeconds = 1.2f;
    [Min(.05f)] public float departureSeconds = .8f;
    [Min(0)] public float heightAboveHead = .75f;
    [Min(0)] public float hoverBobHeight = .0625f;
    [Min(.05f)] public float hoverBobPeriod = .6f;
    [Min(0)] public float animationSpeed = 1;
    public int pixelsPerUnit = 16;
    [Header("Wilderness Guide")]
    [SerializeField] Vector2 guideViewportPosition = new(.82f, .72f);
    [SerializeField, Min(0)] int guideBobPixels = 3;
    [SerializeField, Min(.05f)] float guideBobPeriod = 1f;
    [SerializeField, Range(.1f, 1f)] float guideAnimationSpeed = .65f;
    [SerializeField, Min(0)] float guideStopDelay = .2f;
    [SerializeField, Range(0, .25f)] float guideWaitOffset = .095f;
    [SerializeField, Min(.05f)] float guideShiftSeconds = .25f;
    [SerializeField, Min(.05f)] float guideReturnSeconds = .75f;
    public FlightPhase Phase { get; private set; }
    Camera guideView;
    Transform guidePlayer;
    Vector3 guideDepartureStart, guideDepartureEnd;
    float guidePhaseStarted;
    float guideLastPlayerX, guideLastMovedAt, guideWaitBlend;

    Vector3 Above(SpriteRenderer target) => new Vector3(target.bounds.center.x, target.bounds.max.y + heightAboveHead, 0);
    void Position(Vector3 p)
    {
        float grid = Mathf.Max(1, pixelsPerUnit);
        p.x = Mathf.Round(p.x * grid) / grid;
        p.y = Mathf.Round(p.y * grid) / grid;
        transform.position = p;
    }
    void SetPhase(FlightPhase phase)
    {
        Phase = phase;
        Debug.Log("[Baptism Dove] " + phase);
    }
    void StartFlight()
    {
        gameObject.SetActive(true);
        image.enabled = true;
        animator.enabled = true;
        animator.speed = animationSpeed;
        animator.Play(0, 0, 0);
    }

    public IEnumerator FlyAbove(SpriteRenderer target, Camera view)
    {
        StartFlight();
        Vector3 hover = Above(target);
        float top = view ? view.ViewportToWorldPoint(new Vector3(.5f, 1, Mathf.Abs(view.transform.position.z))).y : hover.y + 4;
        float offscreen = Mathf.Max(top, hover.y) + 1.5f;
        Vector3 start = new Vector3(hover.x + 3, offscreen, 0);
        Position(start);
        SetPhase(FlightPhase.Arriving);
        for (float t = 0; t < arrivalSeconds; t += Time.deltaTime)
        {
            hover = Above(target);
            float u = Mathf.SmoothStep(0, 1, t / arrivalSeconds);
            Position(Vector3.Lerp(start, hover, u));
            yield return null;
        }
        SetPhase(FlightPhase.Hovering);
        for (float t = 0; t < hoverSeconds; t += Time.deltaTime)
        {
            Position(Above(target) + Vector3.up * (Mathf.Sin(t * Mathf.PI * 2 / hoverBobPeriod) * hoverBobHeight));
            yield return null;
        }
        start = transform.position;
        Vector3 end = new Vector3(start.x - 3, offscreen, 0);
        SetPhase(FlightPhase.Departing);
        for (float t = 0; t < departureSeconds; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / departureSeconds);
            Position(Vector3.Lerp(start, end, u * u));
            yield return null;
        }
        Position(end);
        Hide();
    }

    public void StartGuiding(Camera view, Transform player)
    {
        if (!view || !player) return;
        StartFlight();
        animator.speed = animationSpeed * guideAnimationSpeed;
        guideView = view;
        guidePlayer = player;
        guideWaitBlend = 0;
        guidePhaseStarted = Time.time;
        SetPhase(FlightPhase.Arriving);
        LateUpdate();
    }

    public void FinishGuiding()
    {
        if (!guideView || Phase == FlightPhase.Departing) return;
        guideDepartureStart = transform.position;
        guideDepartureEnd = GuidePoint(new Vector2(guideViewportPosition.x, 1.2f)) + Vector3.right * 1.5f;
        guidePhaseStarted = Time.time;
        SetPhase(FlightPhase.Departing);
    }

    void LateUpdate()
    {
        if (!guideView || !guidePlayer) return;

        float elapsed = Time.time - guidePhaseStarted;
        if (Phase == FlightPhase.Arriving)
        {
            Vector3 above = GuidePoint(new Vector2(guideViewportPosition.x, 1.2f));
            Position(Vector3.Lerp(above, GuidePoint(guideViewportPosition), Mathf.SmoothStep(0, 1, elapsed / arrivalSeconds)));
            if (elapsed >= arrivalSeconds)
            {
                guideLastPlayerX = guidePlayer.position.x;
                guideLastMovedAt = Time.time;
                guidePhaseStarted = Time.time;
                SetPhase(FlightPhase.Hovering);
            }
        }
        else if (Phase == FlightPhase.Hovering)
        {
            Vector3 hover = GuideHoverPosition();
            float bob = (1 - Mathf.Cos(elapsed * 2 * Mathf.PI / guideBobPeriod)) * .5f;
            Position(hover + Vector3.up * (bob * guideBobPixels / Mathf.Max(1, pixelsPerUnit)));
        }
        else if (Phase == FlightPhase.Departing)
        {
            float progress = Mathf.Clamp01(elapsed / departureSeconds);
            Position(Vector3.Lerp(guideDepartureStart, guideDepartureEnd, progress * progress));
            if (progress >= 1) Hide();
        }
    }

    Vector3 GuidePoint(Vector2 position) =>
        guideView.ViewportToWorldPoint(new Vector3(position.x, position.y, -guideView.transform.position.z));

    Vector3 GuideHoverPosition()
    {
        float playerX = guidePlayer.position.x;
        if (Mathf.Abs(playerX - guideLastPlayerX) > .001f)
            guideLastMovedAt = Time.time;
        guideLastPlayerX = playerX;

        bool waiting = Time.time - guideLastMovedAt >= guideStopDelay;
        float shiftSeconds = waiting ? guideShiftSeconds : guideReturnSeconds;
        guideWaitBlend = Mathf.MoveTowards(guideWaitBlend, waiting ? 1 : 0, Time.deltaTime / shiftSeconds);
        Vector2 viewport = guideViewportPosition;
        viewport.x -= Mathf.SmoothStep(0, guideWaitOffset, guideWaitBlend);
        return GuidePoint(viewport);
    }

    public void Hide()
    {
        guideView = null;
        guidePlayer = null;
        if (image) image.enabled = false;
        if (animator) animator.enabled = false;
        if (Phase != FlightPhase.Hidden) SetPhase(FlightPhase.Hidden);
        gameObject.SetActive(false);
    }
}
