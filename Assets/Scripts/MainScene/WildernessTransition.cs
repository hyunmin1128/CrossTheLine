using System.Collections;
using CrossTheLine.Minigames;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// A horizontal crossing point works with the scene's sloped ground without a visible marker.
public sealed class WildernessTransition : MonoBehaviour
{
    public JesusController player;
    public HomeInteractable john;
    public bool requireBaptism = true;
    public string nextScene = "Minigame1";
    public CanvasGroup black;
    public TMP_Text firstCaption, secondCaption;
    [SerializeField] WildernessSkyCycle skyCycle;
    [SerializeField] Transform doveGuideStart;
    [SerializeField] BaptismDove guideDove;
    [Header("Tired Effect")]
    public Sprite tiredEffectSprite;
    [Min(0)] public float tiredLeadDistance = 15f;
    [Min(0)] public float tiredSeconds = 3f;
    [Min(0)] public float tiredEffectHeadGap = .2f;
    [Range(.1f, 1f)] public float tiredSpeedScale = .5f;
    [Header("Collapse")]
    public Sprite[] collapseFrames;
    [Min(.01f)] public float collapseFrameSeconds = .1f;
    [Min(0)] public float collapseHoldSeconds = .4f;
    [Min(.01f)] public float fadeSeconds = 1.2f;
    [Min(.01f)] public float captionFadeSeconds = .7f;
    [Min(0)] public float secondCaptionDelay = 1.2f;
    [Min(0)] public float readingSeconds = 4;
    public AudioClip interludeNarration;
    public HomeDialogueLine[] wildernessMonologue;
    public bool IsPlaying { get; private set; }
    public string Phase { get; private set; } = "Waiting";
    SpriteRenderer tiredEffect;
    AudioSource narrationAudio;
    float tiredUntil;
    bool isTired;
    bool walkingThroughCycles;
    bool doveStartedGuiding;
    void Awake()
    {
        black.alpha = 0;
        firstCaption.alpha = secondCaption.alpha = 0;
        black.gameObject.SetActive(false);
    }
    void Update()
    {
        if (IsPlaying || !player || requireBaptism && (!john || !john.DialogueCompleted) ||
            player.dialogueUI && player.dialogueUI.IsOpen) return;

        float distance = transform.position.x - player.transform.position.x;
        if (!doveStartedGuiding && !player.MovementLocked && guideDove && doveGuideStart &&
            player.transform.position.x >= doveGuideStart.position.x)
        {
            doveStartedGuiding = true;
            guideDove.StartGuiding(Camera.main, player.transform);
        }
        if (!player.MovementLocked && skyCycle && player.transform.position.x >= skyCycle.transform.position.x)
        {
            if (!walkingThroughCycles)
            {
                walkingThroughCycles = true;
                Phase = "Walking";
                player.SetForwardOnly(true);
            }
            float skyStart = skyCycle.transform.position.x;
            float skyEnd = transform.position.x - tiredLeadDistance;
            // Leave the final walk and collapse under the last sky color.
            if (skyEnd <= skyStart) skyEnd = transform.position.x;
            skyCycle.SetProgress(Mathf.InverseLerp(skyStart, skyEnd, player.transform.position.x));
        }
        if (!isTired && !player.MovementLocked && tiredEffectSprite && player.characterSprite &&
            player.characterSprite.sprite && tiredSeconds > 0 && distance <= tiredLeadDistance)
            StartTiredEffect();

        if (distance <= 0 && !player.MovementLocked && (!isTired || Time.unscaledTime >= tiredUntil)) Begin();
    }
    void StartTiredEffect()
    {
        isTired = true;
        tiredUntil = Time.unscaledTime + tiredSeconds;
        Phase = "Tired";
        player.SetForwardOnly(true, tiredSpeedScale);

        var visual = player.characterSprite;
        var effectObject = new GameObject("TiredEffect");
        effectObject.transform.SetParent(player.transform, false);
        tiredEffect = effectObject.AddComponent<SpriteRenderer>();
        tiredEffect.sprite = tiredEffectSprite;
        tiredEffect.sharedMaterial = visual.sharedMaterial;
        tiredEffect.sortingLayerID = visual.sortingLayerID;
        tiredEffect.sortingOrder = visual.sortingOrder + 1;
        float scale = tiredEffectSprite.pixelsPerUnit / visual.sprite.pixelsPerUnit;
        effectObject.transform.localScale = Vector3.one * scale;
        LateUpdate();
    }
    void LateUpdate()
    {
        if (!tiredEffect || !tiredEffect.enabled || !player || !player.characterSprite) return;
        Bounds head = player.characterSprite.bounds;
        Bounds effect = tiredEffect.bounds;
        tiredEffect.transform.position += new Vector3(head.center.x - effect.center.x,
            head.max.y + tiredEffectHeadGap - effect.min.y, head.center.z - effect.center.z);
    }
    void OnDisable()
    {
        if (tiredEffect) Destroy(tiredEffect.gameObject);
        if (narrationAudio) narrationAudio.Stop();
        if ((isTired || walkingThroughCycles) && player) player.SetForwardOnly(false);
        if (skyCycle) skyCycle.ResetView();
        if (doveStartedGuiding && guideDove) guideDove.Hide();
        isTired = false;
        walkingThroughCycles = false;
        doveStartedGuiding = false;
    }
    public void Begin()
    {
        if (IsPlaying) return;
        if (!Application.CanStreamedLevelBeLoaded(nextScene)) { Debug.LogError("Wilderness scene is missing from Build Settings: " + nextScene, this); return; }
        IsPlaying = true;
        if (guideDove) guideDove.FinishGuiding();
        if (tiredEffect) tiredEffect.enabled = false;
        player.ScriptedMove = 0;
        player.SetMovementLocked(true);
        StartCoroutine(Perform());
    }
    IEnumerator Perform()
    {
        if (collapseFrames != null && collapseFrames.Length > 0 && player.characterSprite)
        {
            Phase = "Collapsing";
            var sprite = player.characterSprite;
            float footY = sprite.bounds.min.y;
            if (player.animator) player.animator.enabled = false;
            foreach (var frame in collapseFrames)
            {
                if (!frame) continue;
                sprite.sprite = frame;
                sprite.transform.position += Vector3.up * (footY - sprite.bounds.min.y);
                yield return new WaitForSecondsRealtime(collapseFrameSeconds);
            }
            if (collapseHoldSeconds > 0)
                yield return new WaitForSecondsRealtime(collapseHoldSeconds);
        }
        black.gameObject.SetActive(true);
        Phase = "FadingOut";
        Debug.Log("[WildernessTransition] Crossing reached; fading out.");
        yield return Fade(fadeSeconds, t => black.alpha = t);
        Phase = "Captions";
        if (interludeNarration)
        {
            narrationAudio = gameObject.AddComponent<AudioSource>();
            narrationAudio.playOnAwake = false;
            narrationAudio.spatialBlend = 0;
            narrationAudio.clip = interludeNarration;
            narrationAudio.Play();
        }
        yield return Fade(captionFadeSeconds, t => firstCaption.alpha = t);
        yield return new WaitForSecondsRealtime(secondCaptionDelay);
        yield return Fade(captionFadeSeconds, t => secondCaption.alpha = t);
        Debug.Log("[WildernessTransition] Both captions visible.");
        yield return new WaitForSecondsRealtime(readingSeconds);
        while (narrationAudio && narrationAudio.isPlaying) yield return null;
        yield return Fade(captionFadeSeconds, t => { firstCaption.alpha = secondCaption.alpha = 1 - t; });
        if (wildernessMonologue != null && wildernessMonologue.Length > 0 && player.dialogueUI)
            yield return PlayMonologue(player.dialogueUI);
        Phase = "Loading";
        // The existing persistent overlay keeps the destination covered until it can fade in.
        SceneFadeTransition.Load(nextScene, fadeSeconds);
    }
    IEnumerator PlayMonologue(HomeDialogueUI dialogue)
    {
        Phase = "Monologue";
        var dialogueCanvas = dialogue.GetComponentInParent<Canvas>().rootCanvas;
        var blackoutCanvas = black.GetComponentInParent<Canvas>().rootCanvas;
        var panel = (RectTransform)dialogue.panel.transform;
        Vector2 anchorMin = panel.anchorMin, anchorMax = panel.anchorMax;
        Vector2 pivot = panel.pivot, position = panel.anchoredPosition;
        int previousOrder = dialogueCanvas.sortingOrder;
        dialogueCanvas.sortingOrder = Mathf.Max(previousOrder, blackoutCanvas.sortingOrder + 1);
        panel.anchorMin = new Vector2(anchorMin.x, 0);
        panel.anchorMax = new Vector2(anchorMax.x, 0);
        panel.pivot = new Vector2(pivot.x, 0);
        panel.anchoredPosition = new Vector2(position.x, Mathf.Abs(position.y));
        bool finished = false;
        try
        {
            dialogue.Begin(wildernessMonologue, () => finished = true);
            while (dialogue.IsOpen)
            {
                yield return null;
                if (InteractionInput.ConfirmPressed(Keyboard.current)) dialogue.Advance();
            }
        }
        finally
        {
            panel.anchorMin = anchorMin;
            panel.anchorMax = anchorMax;
            panel.pivot = pivot;
            panel.anchoredPosition = position;
            dialogueCanvas.sortingOrder = previousOrder;
        }
        if (finished) FastingTopDownGame.BeginOnArrival(nextScene);
    }
    static IEnumerator Fade(float duration, System.Action<float> apply)
    {
        for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime) { apply(Mathf.SmoothStep(0,1,elapsed/duration)); yield return null; }
        apply(1);
    }
}
