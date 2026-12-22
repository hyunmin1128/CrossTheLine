using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class DiscipleBoatJourney : MonoBehaviour
{
    [System.Serializable]
    class ShoreStop
    {
        public Transform approachPoint;
        public HomeDialogueLine[] dialogue;
        public SpriteRenderer[] disciples;
    }

    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] HomeDialogueLine[] openingDialogue;
    [SerializeField] ShoreStop[] stops;
    [SerializeField] Transform boat;
    [SerializeField] Transform deck;
    [SerializeField] Transform cameraRig;
    [SerializeField] Transform bow;
    [SerializeField] Vector2 travelLimits;
    [SerializeField] Vector2 cameraLimits;
    [SerializeField, Min(.01f)] float artPixelSize = 1f / 16f;
    [SerializeField, Min(.01f)] float travelSpeed = 6.5f;
    [SerializeField] Transform johnSeat;
    [SerializeField] SpriteRenderer john;
    [SerializeField] Transform[] passengerSeats;
    [SerializeField, Min(.01f)] float boardingSeconds = .45f;
    [SerializeField, Min(0)] float boardingArc = .75f;
    [SerializeField] int speakingOrder = 40;
    [SerializeField] string nextScene;
    [SerializeField, Min(.01f)] float fadeSeconds = .7f;

    readonly Dictionary<string, SpriteRenderer> speakers = new();
    readonly List<SpriteRenderer> speakingHistory = new();
    SpriteRenderer jesus;
    SpriteRenderer currentSpeaker;
    SpriteDialogueOutline speakerOutline;
    int nextStop;
    int occupiedSeats;
    bool readyToSail;
    Transform[] shuffledSeats;

    IEnumerator Start()
    {
        foreach (SpriteRenderer passenger in deck.GetComponentsInChildren<SpriteRenderer>())
            speakers.Add(passenger.name, passenger);
        foreach (ShoreStop stop in stops)
            foreach (SpriteRenderer disciple in stop.disciples)
                speakers.Add(disciple.name, disciple);
        if (speakers.TryGetValue("James the Greater", out var james))
            speakers.Add("James", james);
        if (speakers.TryGetValue("Jesus", out jesus))
            jesus.sortingOrder = speakingOrder + 1;

        shuffledSeats = (Transform[])passengerSeats.Clone();
        for (int i = shuffledSeats.Length - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (shuffledSeats[i], shuffledSeats[other]) = (shuffledSeats[other], shuffledSeats[i]);
        }

        while (SceneFadeTransition.IsTransitioning) yield return null;
        yield return PlayDialogue(openingDialogue);
        readyToSail = true;
    }

    void Update()
    {
        if (!readyToSail) return;
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        float direction = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                        - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
        if (direction == 0) return;

        Vector3 position = boat.position;
        float targetX = Mathf.Clamp(position.x + direction * travelSpeed * Time.deltaTime, travelLimits.x, travelLimits.y);
        if (nextStop < stops.Length)
        {
            ShoreStop stop = stops[nextStop];
            float stopX = stop.approachPoint.position.x - (bow.position.x - position.x);
            if (direction > 0 && targetX >= stopX)
            {
                boat.position = new Vector3(stopX, position.y, position.z);
                readyToSail = false;
                StartCoroutine(Recruit(stop));
                return;
            }
        }
        boat.position = new Vector3(targetX, position.y, position.z);
    }

    void LateUpdate()
    {
        Vector3 position = cameraRig.position;
        float x = Mathf.Clamp(boat.position.x, cameraLimits.x, cameraLimits.y);
        cameraRig.position = new Vector3(Mathf.Round(x / artPixelSize) * artPixelSize, position.y, position.z);

        if (!dialogue.IsOpen || !dialogue.panel.activeInHierarchy || !currentSpeaker)
        {
            speakerOutline?.Hide();
            return;
        }

        speakerOutline ??= new SpriteDialogueOutline(transform, SpriteDialogueOutline.DefaultColor);
        speakerOutline.Show(currentSpeaker);
    }

    IEnumerator PlayDialogue(HomeDialogueLine[] lines)
    {
        dialogue.LineStarted += BringSpeakerForward;
        dialogue.Begin(lines);
        while (dialogue.IsOpen)
        {
            yield return null;
            if (InteractionInput.ConfirmPressed(Keyboard.current)) dialogue.Advance();
        }
        dialogue.LineStarted -= BringSpeakerForward;
        currentSpeaker = null;
    }

    void OnDisable()
    {
        if (dialogue) dialogue.LineStarted -= BringSpeakerForward;
        currentSpeaker = null;
        speakerOutline?.Hide();
    }

    void OnDestroy() => speakerOutline?.Dispose();

    void BringSpeakerForward(HomeDialogueLine line)
    {
        currentSpeaker = null;
        if (string.IsNullOrEmpty(line.speakerName) ||
            !speakers.TryGetValue(line.speakerName, out var speaker) || speaker == jesus)
            return;

        currentSpeaker = speaker;
        speakingHistory.Remove(speaker);
        speakingHistory.Insert(0, speaker);
        for (int i = 0; i < speakingHistory.Count; i++)
            speakingHistory[i].sortingOrder = speakingOrder - i;
    }

    IEnumerator Recruit(ShoreStop stop)
    {
        yield return PlayDialogue(stop.dialogue);
        foreach (SpriteRenderer disciple in stop.disciples)
        {
            Transform seat = disciple == john ? johnSeat : shuffledSeats[occupiedSeats++];
            yield return Board(disciple, seat);
        }
        nextStop++;
        if (nextStop == stops.Length && !string.IsNullOrEmpty(nextScene))
        {
            SceneFadeTransition.Load(nextScene, fadeSeconds);
            yield break;
        }
        readyToSail = true;
    }

    IEnumerator Board(SpriteRenderer disciple, Transform seat)
    {
        if (disciple.TryGetComponent(out PixelSpriteMotion idle)) idle.enabled = false;
        if (disciple.TryGetComponent(out SpriteFootAnchor footAnchor)) footAnchor.enabled = false;

        Transform actor = disciple.transform;
        Vector3 start = actor.position;
        float footOffset = disciple.bounds.min.y - start.y;
        disciple.flipX = false;
        for (float elapsed = 0; elapsed < boardingSeconds; elapsed += Time.deltaTime)
        {
            float progress = elapsed / boardingSeconds;
            Vector3 target = seat.position - Vector3.up * footOffset;
            actor.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, progress))
                           + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * boardingArc);
            yield return null;
        }
        actor.SetParent(seat, false);
        actor.localPosition = Vector3.down * footOffset;
    }
}
