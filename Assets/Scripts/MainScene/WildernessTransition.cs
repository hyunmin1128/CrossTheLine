using System.Collections;
using TMPro;
using UnityEngine;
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
    public Sprite[] collapseFrames;
    [Min(.01f)] public float collapseFrameSeconds = .1f;
    [Min(0)] public float collapseHoldSeconds = .4f;
    [Min(.01f)] public float fadeSeconds = 1.2f;
    [Min(.01f)] public float captionFadeSeconds = .7f;
    [Min(0)] public float secondCaptionDelay = 1.2f;
    [Min(0)] public float readingSeconds = 4;
    public bool IsPlaying { get; private set; }
    public string Phase { get; private set; } = "Waiting";
    void Awake()
    {
        black.alpha = 0;
        firstCaption.alpha = secondCaption.alpha = 0;
        black.gameObject.SetActive(false);
    }
    void Update()
    {
        if (!IsPlaying && player && player.transform.position.x >= transform.position.x &&
            (!requireBaptism || john && john.DialogueCompleted) && (!player.dialogueUI || !player.dialogueUI.IsOpen)) Begin();
    }
    public void Begin()
    {
        if (IsPlaying) return;
        if (!Application.CanStreamedLevelBeLoaded(nextScene)) { Debug.LogError("Wilderness scene is missing from Build Settings: " + nextScene, this); return; }
        IsPlaying = true;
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
        yield return Fade(captionFadeSeconds, t => firstCaption.alpha = t);
        yield return new WaitForSecondsRealtime(secondCaptionDelay);
        yield return Fade(captionFadeSeconds, t => secondCaption.alpha = t);
        Debug.Log("[WildernessTransition] Both captions visible.");
        yield return new WaitForSecondsRealtime(readingSeconds);
        yield return Fade(captionFadeSeconds, t => { firstCaption.alpha = secondCaption.alpha = 1 - t; });
        Phase = "Loading";
        // The existing persistent overlay keeps the destination covered until it can fade in.
        SceneFadeTransition.Load(nextScene, fadeSeconds);
    }
    static IEnumerator Fade(float duration, System.Action<float> apply)
    {
        for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime) { apply(Mathf.SmoothStep(0,1,elapsed/duration)); yield return null; }
        apply(1);
    }
}
