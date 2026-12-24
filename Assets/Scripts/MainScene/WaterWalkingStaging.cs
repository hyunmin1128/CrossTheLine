using System.Collections;
using UnityEngine;

public sealed class WaterWalkingStaging : MonoBehaviour
{
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] Transform[] crewSeats;
    [SerializeField] Transform[] fixedRightSeats = System.Array.Empty<Transform>();
    [SerializeField] SpriteRenderer peter, jesus, water;
    [SerializeField] SimonSwordStaging simonSword;
    [SerializeField] SpriteMask waterMask, lowerWaterMask;
    [SerializeField] StormBoatWeather weather;
    [SerializeField] int[] waveSurfacePixels;
    [SerializeField] Transform bow, waterStep, peterStop, firstApproach, revealPosition, rescuePosition;
    [SerializeField] Sprite[] peterWalkFrames, jesusWalkFrames;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;
    [SerializeField] int peterAdvanceOrder = 48;
    [SerializeField, Min(.01f)] float bowSeconds = .8f, stepSeconds = .65f, walkSeconds = .85f;
    [SerializeField, Min(.01f)] float approachSeconds = .95f, revealSeconds = .45f;
    [SerializeField, Min(.01f)] float sinkSeconds = .45f, reachSeconds = .55f, liftSeconds = .55f;
    [SerializeField, Min(0)] float sinkDepth = 2.25f;

    Sprite peterStanding, jesusStanding;
    Transform peterFeet, jesusFeet;
    bool peterOnWater;
    float peterDepth;
    const int SurfaceSampleSpacing = 8;

    void Awake()
    {
        var positions = new Vector3[crewSeats.Length];
        for (int i = 0; i < crewSeats.Length; i++) positions[i] = crewSeats[i].localPosition;
        System.Array.Sort(positions, (left, right) => left.x.CompareTo(right.x));
        for (int i = 0; i < fixedRightSeats.Length; i++) fixedRightSeats[i].localPosition = positions[^(i + 1)];
        for (int i = positions.Length - fixedRightSeats.Length - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (positions[i], positions[other]) = (positions[other], positions[i]);
        }
        int seat = 0;
        foreach (var crew in crewSeats)
        {
            if (System.Array.IndexOf(fixedRightSeats, crew) < 0) crew.localPosition = positions[seat++];
            var actor = crew.GetComponentInChildren<SpriteRenderer>();
            if (actor != peter) actor.flipX = Random.value < .5f;
        }
        peterFeet = peter.transform.parent;
        jesusFeet = jesus.transform.parent;
        peterStanding = peter.sprite;
        jesusStanding = jesus.sprite;
    }

    void LateUpdate()
    {
        if (jesusFeet.gameObject.activeInHierarchy) FollowWater(jesusFeet, 0);
        if (peterOnWater) FollowWater(peterFeet, peterDepth);
        if (waterMask.enabled)
        {
            waterMask.sprite = water.sprite;
            lowerWaterMask.sprite = water.sprite;
        }
    }

    void FollowWater(Transform actor, float depth)
    {
        Vector3 position = actor.position;
        float width = water.sprite.rect.width;
        float x = Mathf.Clamp(water.transform.InverseTransformPoint(position).x * pixelsPerUnit + width * .5f, 0, width - 1);
        float sample = x / SurfaceSampleSpacing;
        int index = Mathf.FloorToInt(sample);
        int samplesPerFrame = Mathf.CeilToInt(width / SurfaceSampleSpacing) + 1;
        int offset = weather.WaveFrame * samplesPerFrame + index;
        float height = Mathf.Round(Mathf.Lerp(waveSurfacePixels[offset], waveSurfacePixels[offset + 1], sample - index));
        position.y = water.transform.TransformPoint(Vector3.up * (height / pixelsPerUnit)).y - depth;
        actor.position = position;
    }

    public void ShowSilhouette() => Play(ShowAtEdge());
    public void ApproachAsSilhouette() => Play(Approach());
    public void RevealJesus() => Play(Reveal());
    public void PeterToBow() => Play(WalkToBow());
    public void PeterOnWater() => Play(WalkOnWater());
    public void PeterStopsOnWater() => Play(StopOnWater());
    public void PeterSinks() => Play(Sink());
    public void JesusRescuesPeter() => Play(Rescue());

    public void CrewLookRight()
    {
        foreach (var seat in crewSeats) seat.GetComponentInChildren<SpriteRenderer>().flipX = false;
    }

    void Play(IEnumerator action)
    {
        dialogue.SetSuspended(true);
        StartCoroutine(ResumeAfter(action));
    }

    IEnumerator ResumeAfter(IEnumerator action)
    {
        yield return action;
        dialogue.ResumeAfterEvent();
    }

    IEnumerator ShowAtEdge()
    {
        jesus.color = Color.black;
        jesusFeet.gameObject.SetActive(true);
        yield return new WaitForSeconds(.4f);
    }

    IEnumerator Approach()
    {
        yield return Move(jesus, jesusFeet, firstApproach.position, approachSeconds, jesusWalkFrames);
        SetFrame(jesus, jesusStanding);
    }

    IEnumerator Reveal()
    {
        yield return Move(jesus, jesusFeet, revealPosition.position, revealSeconds, jesusWalkFrames);
        SetFrame(jesus, jesusStanding);
        for (float elapsed = 0; elapsed < revealSeconds; elapsed += Time.deltaTime)
        {
            jesus.color = Color.Lerp(Color.black, Color.white, elapsed / revealSeconds);
            yield return null;
        }
        jesus.color = Color.white;
    }

    IEnumerator WalkToBow()
    {
        while (simonSword.IsSheathing) yield return null;
        peter.GetComponent<PixelSpriteMotion>().enabled = false;
        peter.flipX = false;
        peter.sortingOrder = peterAdvanceOrder;
        yield return Move(peter, peterFeet, peterFeet.parent.InverseTransformPoint(bow.position), bowSeconds, peterWalkFrames, true);
        SetFrame(peter, peterStanding);
    }

    IEnumerator WalkOnWater()
    {
        peterFeet.SetParent(transform, true);
        peterOnWater = true;
        yield return Move(peter, peterFeet, waterStep.position, stepSeconds, peterWalkFrames);
        Vector3 halfway = Vector3.Lerp(waterStep.position, peterStop.position, .5f);
        yield return Move(peter, peterFeet, halfway, walkSeconds * .5f, peterWalkFrames);
        SetFrame(peter, peterStanding);
    }

    IEnumerator StopOnWater()
    {
        yield return Move(peter, peterFeet, peterStop.position, walkSeconds * .5f, peterWalkFrames);
        SetFrame(peter, peterStanding);
        yield return new WaitForSeconds(.3f);
    }

    IEnumerator Sink()
    {
        waterMask.sprite = lowerWaterMask.sprite = water.sprite;
        waterMask.enabled = lowerWaterMask.enabled = true;
        peter.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        yield return ChangeDepth(sinkDepth, sinkSeconds);
    }

    IEnumerator Rescue()
    {
        yield return Move(jesus, jesusFeet, rescuePosition.position, reachSeconds, jesusWalkFrames);
        SetFrame(jesus, jesusStanding);
        yield return ChangeDepth(0, liftSeconds);
        peter.maskInteraction = SpriteMaskInteraction.None;
        waterMask.enabled = lowerWaterMask.enabled = false;
    }

    IEnumerator ChangeDepth(float target, float seconds)
    {
        float start = peterDepth;
        bool sinking = target > start;
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
        {
            float progress = elapsed / seconds;
            float depth = sinking ? Mathf.Lerp(start, target, progress * progress) : Mathf.SmoothStep(start, target, progress);
            peterDepth = Mathf.Round(depth * pixelsPerUnit) / pixelsPerUnit;
            yield return null;
        }
        peterDepth = target;
    }

    IEnumerator Move(SpriteRenderer actor, Transform feet, Vector3 target, float seconds, Sprite[] frames = null, bool local = false)
    {
        Vector3 start = local ? feet.localPosition : feet.position;
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
        {
            Position(Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / seconds)));
            if (frames is { Length: > 0 })
                SetFrame(actor, frames[Mathf.FloorToInt(elapsed * 10f) % frames.Length]);
            yield return null;
        }
        Position(target);

        void Position(Vector3 position)
        {
            position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
            position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
            if (local) feet.localPosition = position;
            else feet.position = position;
        }
    }

    void SetFrame(SpriteRenderer actor, Sprite frame)
    {
        actor.sprite = frame;
        actor.transform.localScale = Vector3.one * (frame.pixelsPerUnit / pixelsPerUnit);
    }
}
