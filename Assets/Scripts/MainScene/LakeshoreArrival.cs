using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class LakeshoreArrival : MonoBehaviour
{
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] JesusController player;
    [SerializeField] SpriteRenderer[] boatDisciples;
    [SerializeField] int speakingOrder = 40;
    [SerializeField] Transform boatSeat;
    [SerializeField] Transform landingPoint;
    [SerializeField] Transform cameraRig;
    [SerializeField] Transform crowdView;
    [SerializeField] Vector2 cameraLimits = new(10, 30);
    [SerializeField, Min(1)] int pixelsPerUnit = 16;
    [SerializeField, Min(.01f)] float panOutSeconds = 1.65f;
    [SerializeField, Min(0)] float crowdHoldSeconds = 1.1f;
    [SerializeField, Min(.01f)] float panBackSeconds = 1.1f;
    [SerializeField, Min(.01f)] float disembarkSeconds = .7f;
    [SerializeField, Min(0)] float disembarkArc = .3f;
    [SerializeField] string nextScene = "MainScene6-1";
    [SerializeField, Min(.01f)] float fadeSeconds = .7f;

    SpriteDialogueOutline speakerOutline;
    SpriteRenderer speaker;
    int speakerRestingOrder;
    bool onBoat = true;
    bool readyToDisembark;
    bool onShore;

    void Awake()
    {
        player.enabled = false;
        player.GetComponent<Rigidbody2D>().simulated = false;
        player.animator.enabled = false;
        player.transform.position = boatSeat.position;
        player.characterSprite.sortingOrder = speakingOrder + 1;
    }

    void OnEnable() => dialogue.LineStarted += SetSpeaker;

    void OnDisable()
    {
        dialogue.LineStarted -= SetSpeaker;
        RestoreSpeaker();
    }

    void OnDestroy() => speakerOutline?.Dispose();

    void Update()
    {
        var keyboard = Keyboard.current;
        if (readyToDisembark && !dialogue.IsOpen && keyboard != null &&
            (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed))
        {
            readyToDisembark = false;
            StartCoroutine(Disembark());
        }
    }

    void LateUpdate()
    {
        if (onBoat) player.transform.position = boatSeat.position;
        if (onShore) SetCameraX(Mathf.Clamp(player.transform.position.x, cameraLimits.x, cameraLimits.y));

        if (speaker && dialogue.IsOpen && dialogue.panel.activeInHierarchy)
        {
            speakerOutline ??= new SpriteDialogueOutline(transform, SpriteDialogueOutline.DefaultColor);
            speakerOutline.Show(speaker);
        }
        else speakerOutline?.Hide();
    }

    void SetSpeaker(HomeDialogueLine line)
    {
        RestoreSpeaker();
        foreach (var disciple in boatDisciples)
        {
            if (disciple.name != line.speakerName) continue;
            speaker = disciple;
            speakerRestingOrder = speaker.sortingOrder;
            speaker.sortingOrder = speakingOrder;
            break;
        }
    }

    void RestoreSpeaker()
    {
        if (speaker) speaker.sortingOrder = speakerRestingOrder;
        speaker = null;
        speakerOutline?.Hide();
    }

    public void PreviewCrowd()
    {
        dialogue.SetSuspended(true);
        StartCoroutine(PanToCrowd());
    }

    public void EnableDisembarking() => readyToDisembark = true;

    IEnumerator PanToCrowd()
    {
        float openingX = cameraRig.position.x;
        yield return Pan(openingX, crowdView.position.x, panOutSeconds);
        if (crowdHoldSeconds > 0) yield return new WaitForSeconds(crowdHoldSeconds);
        yield return Pan(crowdView.position.x, openingX, panBackSeconds);
        dialogue.ResumeAfterEvent();
    }

    IEnumerator Pan(float from, float to, float seconds)
    {
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
        {
            SetCameraX(Mathf.SmoothStep(from, to, elapsed / seconds));
            yield return null;
        }
        SetCameraX(to);
    }

    void SetCameraX(float x)
    {
        Vector3 position = cameraRig.position;
        position.x = Mathf.Round(x * pixelsPerUnit) / pixelsPerUnit;
        cameraRig.position = position;
    }

    IEnumerator Disembark()
    {
        onBoat = false;
        onShore = true;
        Vector3 start = player.transform.position;
        Vector3 end = landingPoint.position;
        player.characterSprite.flipX = false;
        player.animator.enabled = true;
        player.animator.SetBool("IsWalking", true);
        for (float elapsed = 0; elapsed < disembarkSeconds; elapsed += Time.deltaTime)
        {
            float progress = elapsed / disembarkSeconds;
            Vector3 step = Vector3.Lerp(start, end, progress);
            step.y += Mathf.Sin(progress * Mathf.PI) * disembarkArc;
            player.transform.position = step;
            yield return null;
        }

        player.transform.position = end;
        player.animator.SetBool("IsWalking", false);
        SceneFadeTransition.Load(nextScene, fadeSeconds);
    }
}
