using System.Collections;
using UnityEngine;

public sealed class StormBoatStaging : MonoBehaviour
{
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] StormBoatWeather weather;
    [SerializeField] SpriteRenderer[] disciples;
    [SerializeField] Transform[] restlessCrew;
    [SerializeField] SpriteRenderer peter;
    [SerializeField] SpriteRenderer james;
    [SerializeField] Transform peterWakeMark;
    [SerializeField] Sprite[] peterWalkFrames;
    [SerializeField] GameObject sleepingJesus;
    [SerializeField] SpriteRenderer wakingJesus;
    [SerializeField] Sprite[] wakeFrames;
    [SerializeField, Min(.01f)] float peterRushSeconds = .65f;
    [SerializeField, Min(.01f)] float wakeFrameSeconds = .16f;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;
    [SerializeField] int speakingOrder = 45;
    [SerializeField] Color32 speakerOutlineColor = SpriteDialogueOutline.DefaultColor;

    Vector3[] restingPositions;
    SpriteRenderer speaker;
    int originalSpeakerOrder;
    bool calmed;
    SpriteDialogueOutline speakerOutline;

    void Awake()
    {
        restingPositions = new Vector3[restlessCrew.Length];
        for (int i = 0; i < restlessCrew.Length; i++)
            restingPositions[i] = restlessCrew[i].localPosition;
    }

    void OnEnable() => dialogue.LineStarted += ShowSpeaker;

    void OnDisable()
    {
        dialogue.LineStarted -= ShowSpeaker;
        RestoreSpeakerOrder();
        speakerOutline?.Hide();
    }

    void OnDestroy() => speakerOutline?.Dispose();

    void LateUpdate()
    {
        if (!dialogue.IsOpen || !dialogue.panel.activeInHierarchy || speaker == wakingJesus)
        {
            speakerOutline?.Hide();
            return;
        }

        speakerOutline ??= new SpriteDialogueOutline(transform, speakerOutlineColor);
        speakerOutline.Show(speaker);
    }

    void Update()
    {
        if (calmed) return;
        for (int i = 0; i < restlessCrew.Length; i++)
        {
            float sway = Mathf.Sin(Time.time * (3.8f + i * .45f) + i * 1.7f);
            float pixels = Mathf.Round(sway * (1 + i % 3));
            restlessCrew[i].localPosition = restingPositions[i] + Vector3.right * (pixels / pixelsPerUnit);
        }
    }

    void ShowSpeaker(HomeDialogueLine line)
    {
        string name = line.speakerName == "James" ? "James the Greater" : line.speakerName;
        foreach (var disciple in disciples)
            if (disciple.name == name)
            {
                BringForward(disciple);
                return;
            }
        BringForward(wakingJesus);
    }

    void BringForward(SpriteRenderer actor)
    {
        RestoreSpeakerOrder();
        speaker = actor;
        originalSpeakerOrder = actor.sortingOrder;
        actor.sortingOrder = speakingOrder;
    }

    void RestoreSpeakerOrder()
    {
        if (speaker) speaker.sortingOrder = originalSpeakerOrder;
        speaker = null;
    }

    public void JamesLookAtJesus()
    {
        james.flipX = sleepingJesus.transform.position.x < james.transform.position.x;
    }

    public void RushPeter()
    {
        dialogue.SetSuspended(true);
        StartCoroutine(MovePeter());
    }

    IEnumerator MovePeter()
    {
        var idle = peter.GetComponent<PixelSpriteMotion>();
        idle.enabled = false;
        Vector3 idleScale = peter.transform.localScale;
        peter.transform.localScale = Vector3.one * (peterWalkFrames[0].pixelsPerUnit / pixelsPerUnit);
        peter.flipX = true;
        BringForward(peter);
        Transform feet = peter.transform.parent;
        Vector3 start = feet.localPosition;
        Vector3 target = feet.parent.InverseTransformPoint(peterWakeMark.position);
        for (float elapsed = 0; elapsed < peterRushSeconds; elapsed += Time.deltaTime)
        {
            float progress = elapsed / peterRushSeconds;
            Vector3 position = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, progress));
            position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
            position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
            feet.localPosition = position;
            int frame = Mathf.FloorToInt(elapsed * 12) % peterWalkFrames.Length;
            peter.sprite = peterWalkFrames[frame];
            yield return null;
        }
        feet.localPosition = target;
        peter.transform.localScale = idleScale;
        idle.enabled = true;
        dialogue.ResumeAfterEvent();
    }

    public void WakeJesus()
    {
        dialogue.SetSuspended(true);
        StartCoroutine(PlayWakeFrames());
    }

    IEnumerator PlayWakeFrames()
    {
        sleepingJesus.SetActive(false);
        wakingJesus.gameObject.SetActive(true);
        foreach (var frame in wakeFrames)
        {
            wakingJesus.sprite = frame;
            yield return new WaitForSeconds(wakeFrameSeconds);
        }
        dialogue.ResumeAfterEvent();
    }

    public void CalmCrew()
    {
        if (weather) weather.Calm();
        calmed = true;
        for (int i = 0; i < restlessCrew.Length; i++)
            restlessCrew[i].localPosition = restingPositions[i];
        foreach (var disciple in disciples)
            if (disciple.TryGetComponent(out PixelSpriteMotion idle)) idle.enabled = false;
    }

    public void WaitForCalm()
    {
        if (!weather || weather.IsCalm) return;
        dialogue.SetSuspended(true);
        StartCoroutine(ResumeWhenCalm());
    }

    IEnumerator ResumeWhenCalm()
    {
        while (weather && !weather.IsCalm) yield return null;
        dialogue.ResumeAfterEvent();
    }
}
