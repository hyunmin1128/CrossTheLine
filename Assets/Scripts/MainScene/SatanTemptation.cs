using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public sealed class SatanTemptation : MonoBehaviour
{
    enum Phase { Arrival, Dialogue, Choosing, Sequence, Complete }
    enum Trial { Bread, Temple, Kingdom }

    [Header("First trial")]
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] HomeDialogueLine[] satanLines;
    [SerializeField] HomeDialogueLine[] jesusReply;
    [SerializeField] GameObject stones, bread;
    [SerializeField, Min(0)] float dialogueDelay = 1f;

    [Header("Second trial")]
    [SerializeField] GameObject firstTrialView, secondTrialView;
    [SerializeField] HomeDialogueLine[] secondSatanLines, secondJesusReply;
    [SerializeField] TMP_Text trustChoiceText, rejectChoiceText;
    [SerializeField] string trustChoice = "Trust the angels.", rejectChoice = "Do not trust the angels.";
    [SerializeField] Camera trialCamera;
    [SerializeField] Transform cliffTopView, cliffBottomView;
    [SerializeField, Min(.01f)] float trialFadeSeconds = .55f, descentSeconds = 3.2f;
    [SerializeField, Min(0)] float topHoldSeconds = .45f, bottomHoldSeconds = .4f;
    [SerializeField] TempleJumpSequence templeJump;
    [SerializeField] CanvasGroup finalBlack;

    [Header("Third trial")]
    [SerializeField] KingdomTrialSequence kingdom;
    [SerializeField] string worshipChoice = "Worship Satan (Hidden Ending Route)";
    [SerializeField] string refuseWorshipChoice = "Refuse to worship Satan";
    [SerializeField, Min(0)] float monsterHoldSeconds = 2f;
    [SerializeField, Min(0)] float completionBlackHoldSeconds = 3f;
    [SerializeField] string nextScene = "MainScene2";

    [Header("Satan Vanish")]
    [SerializeField] SpriteRenderer firstSatan, secondSatan;
    [SerializeField] Sprite[] vanishFrames;
    [SerializeField, Min(.01f)] float vanishFrameSeconds = .17f, vanishFadeSeconds = .9f;

    [Header("Choices")]
    [SerializeField] GameObject choices;
    [SerializeField] CanvasGroup dialoguePanelFade;
    [FormerlySerializedAs("turnToBreadHighlight")]
    [SerializeField] GameObject turnToBreadPointer;
    [FormerlySerializedAs("endureHungerHighlight")]
    [SerializeField] GameObject endureHungerPointer;
    [SerializeField, Min(0)] float choiceFadeSeconds = .35f;
    [SerializeField, Min(0)] float snapDelay = 1f;
    [SerializeField, Min(0)] float breadRevealSeconds = .9f;

    [Header("Game over")]
    [SerializeField, TextArea] string temptationFailureMessage = "You gave in to Satan's <color=#E34B4B>temptation</color>.";
    [SerializeField, Min(.01f)] float retryFadeSeconds = .35f;

    [Header("Audio")]
    [SerializeField] AudioSource menuAudio, sceneAudio;
    [SerializeField] AudioClip moveSound, selectSound, fingerSnap, evilLaugh;
    [SerializeField, Range(0, 1)] float moveVolume = .192f, selectVolume = .272f, snapVolume = .65f, laughVolume = .65f;
    [SerializeField, Min(0)] float snapStartSeconds;
    [SerializeField, Min(.01f)] float snapCueSeconds = .25f;
    [SerializeField, Min(.01f)] float laughSeconds = 3f;
    [SerializeField, Min(.01f)] float laughFadeInSeconds = .3f, laughFadeOutSeconds = .55f;
    [SerializeField, Min(.01f)] float laughExitFadeSeconds = .15f;

    Phase phase;
    bool resistTemptation;
    Trial trial;
    Coroutine laughPlayback;
    IEnumerator Start()
    {
        choices.SetActive(false);
        stones.SetActive(true);
        bread.SetActive(false);
        firstTrialView.SetActive(true);
        secondTrialView.SetActive(false);
        if (kingdom) kingdom.gameObject.SetActive(false);
        if (fingerSnap) fingerSnap.LoadAudioData();
        if (evilLaugh) evilLaugh.LoadAudioData();
        while (SceneFadeTransition.IsTransitioning) yield return null;
        yield return new WaitForSecondsRealtime(dialogueDelay);
        phase = Phase.Dialogue;
        dialogue.Begin(satanLines, ShowChoices);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        bool confirm = InteractionInput.ConfirmPressed(keyboard);
        switch (phase)
        {
            case Phase.Dialogue:
                if (confirm) dialogue.Advance();
                break;
            case Phase.Choosing:
                ReadChoice(keyboard, confirm);
                break;
        }
    }

    void ShowChoices()
    {
        (string key, string accept, string reject) = trial switch
        {
            Trial.Temple => ("satan.temple", trustChoice, rejectChoice),
            Trial.Kingdom => ("satan.kingdom", worshipChoice, refuseWorshipChoice),
            _ => ("satan.bread", trustChoiceText.text, rejectChoiceText.text)
        };
        trustChoiceText.text = dialogue.LocalizedText(key + ".choice.accept", accept);
        rejectChoiceText.text = dialogue.LocalizedText(key + ".choice.reject", reject);
        SetChoice(false);
        dialoguePanelFade.alpha = 1f;
        dialogue.speakerText.enabled = false;
        dialogue.dialogueText.enabled = false;
        trustChoiceText.fontSizeMax = rejectChoiceText.fontSizeMax = dialogue.dialogueText.fontSize;
        if (dialogue.continueArrow) dialogue.continueArrow.gameObject.SetActive(false);
        choices.SetActive(true);
        dialogue.panel.SetActive(true);
        phase = Phase.Choosing;
    }

    void SetChoice(bool resist)
    {
        resistTemptation = resist;
        turnToBreadPointer.SetActive(!resist);
        endureHungerPointer.SetActive(resist);
    }

    void ReadChoice(Keyboard keyboard, bool confirm)
    {
        bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
        bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame;
        if (up != down && down != resistTemptation)
        {
            SetChoice(down);
            menuAudio.PlayOneShot(moveSound, moveVolume);
        }
        if (!confirm) return;

        menuAudio.PlayOneShot(selectSound, selectVolume);
        if (trial == Trial.Kingdom)
        {
            HideChoices();
            phase = Phase.Sequence;
            if (resistTemptation) StartCoroutine(RejectKingdoms());
            else StartCoroutine(SubmitToKingdoms());
            return;
        }

        if (resistTemptation)
        {
            HideChoices();
            phase = Phase.Dialogue;
            dialogue.Begin(trial == Trial.Temple ? secondJesusReply : jesusReply, FinishCorrectChoice);
            return;
        }
        phase = Phase.Sequence;
        if (trial == Trial.Temple)
        {
            HideChoices();
            if (templeJump)
                StartCoroutine(PlayTempleJump(false));
            else
                ShowFailure();
        }
        else
            StartCoroutine(TurnStonesToBread());
    }

    void FinishCorrectChoice()
    {
        phase = Phase.Sequence;
        StartCoroutine(ResolveCorrectChoice());
    }

    IEnumerator ResolveCorrectChoice()
    {
        yield return VanishSatan(trial == Trial.Temple ? secondSatan : firstSatan);
        if (trial == Trial.Bread)
        {
            yield return RevealCliff();
        }
        else if (templeJump && (kingdom || finalBlack))
            yield return PlayTempleJump(true);
        else
            phase = Phase.Complete;
    }

    IEnumerator VanishSatan(SpriteRenderer satan, float standingFootInset = 1f)
    {
        if (!satan || vanishFrames == null || vanishFrames.Length == 0) yield break;
        if (satan.TryGetComponent<TrialActorIdle>(out var idle)) idle.enabled = false;
        var position = satan.transform.position;
        // The standing cut has one transparent pixel below the visible feet.
        Vector2 standingFoot = new Vector2(satan.bounds.center.x, satan.bounds.min.y + standingFootInset / satan.sprite.pixelsPerUnit);
        satan.sprite = vanishFrames[0];
        satan.transform.position = position + (Vector3)(standingFoot - new Vector2(satan.bounds.center.x, satan.bounds.min.y));
        foreach (var frame in vanishFrames)
        {
            satan.sprite = frame;
            yield return new WaitForSecondsRealtime(vanishFrameSeconds);
        }

        Color original = satan.color;
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < vanishFadeSeconds; elapsed = Time.unscaledTime - start)
        {
            var tint = original;
            tint.a *= Mathf.SmoothStep(1f, 0f, elapsed / vanishFadeSeconds);
            satan.color = tint;
            yield return null;
        }
        satan.enabled = false;
    }

    IEnumerator PlayTempleJump(bool rise)
    {
        yield return templeJump.PlayFall(trialCamera, panIntoJump: rise);
        if (!rise)
        {
            ShowFailure();
            yield break;
        }

        yield return templeJump.PlayRise();
        if (kingdom)
        {
            yield return EnterKingdom();
            yield break;
        }
        finalBlack.gameObject.SetActive(true);
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < trialFadeSeconds; elapsed = Time.unscaledTime - start)
        {
            finalBlack.alpha = Mathf.SmoothStep(0f, 1f, elapsed / trialFadeSeconds);
            yield return null;
        }
        finalBlack.alpha = 1f;
        phase = Phase.Complete;
    }

    IEnumerator EnterKingdom()
    {
        SceneFadeTransition.FadeToView(() =>
        {
            trial = Trial.Kingdom;
            secondTrialView.SetActive(false);
            kingdom.gameObject.SetActive(true);
            kingdom.FrameNear(trialCamera);
        }, trialFadeSeconds);
        while (SceneFadeTransition.IsTransitioning) yield return null;
        yield return kingdom.Arrive();
        phase = Phase.Dialogue;
        dialogue.Begin(kingdom.opening, () => StartCoroutine(RevealKingdoms()));
    }

    IEnumerator RevealKingdoms()
    {
        phase = Phase.Sequence;
        yield return kingdom.Zoom(trialCamera, true);
        yield return kingdom.PresentKingdoms();
        phase = Phase.Dialogue;
        dialogue.Begin(kingdom.offer, ShowChoices);
    }

    IEnumerator RejectKingdoms()
    {
        yield return kingdom.Zoom(trialCamera, false);
        kingdom.ResumeIdle();
        phase = Phase.Dialogue;
        dialogue.Begin(kingdom.refusal, () => StartCoroutine(EndKingdomTrial()));
    }

    IEnumerator SubmitToKingdoms()
    {
        yield return kingdom.PlayTransformation();
        if (evilLaugh) laughPlayback = StartCoroutine(PlayLaugh());
        yield return new WaitForSecondsRealtime(monsterHoldSeconds);
        SceneFadeTransition.FadeToView(() =>
        {
            kingdom.gameObject.SetActive(false);
            ShowFailure(playLaugh: false);
        }, trialFadeSeconds);
    }

    IEnumerator EndKingdomTrial()
    {
        phase = Phase.Sequence;
        yield return VanishSatan(kingdom.Satan, 0);
        phase = Phase.Dialogue;
        dialogue.Begin(kingdom.rest, () =>
        {
            phase = Phase.Complete;
            SceneSequenceLink.SkipAutomaticOnNextArrival(nextScene);
            SceneFadeTransition.Load(nextScene, trialFadeSeconds, completionBlackHoldSeconds);
        });
    }

    IEnumerator RevealCliff()
    {
        while (SceneFadeTransition.IsTransitioning) yield return null;
        SceneFadeTransition.FadeToView(() =>
        {
            trial = Trial.Temple;
            firstTrialView.SetActive(false);
            secondTrialView.SetActive(true);
            trialCamera.transform.position = cliffTopView.position;
        }, trialFadeSeconds);
        while (SceneFadeTransition.IsTransitioning) yield return null;

        yield return new WaitForSecondsRealtime(topHoldSeconds);
        yield return MoveCamera(cliffTopView.position, cliffBottomView.position, descentSeconds);
        yield return new WaitForSecondsRealtime(bottomHoldSeconds);
        yield return MoveCamera(cliffBottomView.position, cliffTopView.position, descentSeconds * .5f);

        phase = Phase.Dialogue;
        dialogue.Begin(secondSatanLines, ShowChoices);
    }

    IEnumerator MoveCamera(Vector3 from, Vector3 to, float duration)
    {
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < duration; elapsed = Time.unscaledTime - start)
        {
            trialCamera.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        trialCamera.transform.position = to;
    }

    IEnumerator TurnStonesToBread()
    {
        float selectedAt = Time.unscaledTime;
        for (float elapsed = 0; elapsed < choiceFadeSeconds; elapsed = Time.unscaledTime - selectedAt)
        {
            dialoguePanelFade.alpha = Mathf.SmoothStep(1f, 0f, elapsed / choiceFadeSeconds);
            yield return null;
        }
        HideChoices();
        while (Time.unscaledTime - selectedAt < snapDelay) yield return null;

        if (fingerSnap)
        {
            sceneAudio.clip = fingerSnap;
            sceneAudio.volume = snapVolume;
            sceneAudio.timeSamples = Mathf.Clamp(Mathf.RoundToInt(snapStartSeconds * fingerSnap.frequency), 0, fingerSnap.samples - 1);
            double cueTime = AudioSettings.dspTime + .035;
            sceneAudio.PlayScheduled(cueTime);
            sceneAudio.SetScheduledEndTime(cueTime + snapCueSeconds);
        }
        stones.SetActive(false);
        bread.SetActive(true);
        yield return new WaitForSecondsRealtime(breadRevealSeconds);

        ShowFailure();
    }

    void ShowFailure(bool playLaugh = true)
    {
        var menu = GameOverMenu.Open(Retry, temptationFailureMessage, FadeLaughForExit);
        if (menu) menu.EnableChoices();
        if (playLaugh && evilLaugh) laughPlayback = StartCoroutine(PlayLaugh());
    }

    void HideChoices()
    {
        dialogue.panel.SetActive(false);
        choices.SetActive(false);
        dialoguePanelFade.alpha = 1f;
        dialogue.speakerText.enabled = true;
        dialogue.dialogueText.enabled = true;
    }

    IEnumerator PlayLaugh()
    {
        float duration = Mathf.Min(laughSeconds, evilLaugh.length);
        sceneAudio.clip = evilLaugh;
        sceneAudio.time = 0f;
        sceneAudio.volume = 0f;
        sceneAudio.Play();
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float envelope = Mathf.Min(elapsed / laughFadeInSeconds, (duration - elapsed) / laughFadeOutSeconds);
            sceneAudio.volume = laughVolume * Mathf.SmoothStep(0f, 1f, envelope);
            yield return null;
        }
        sceneAudio.Stop();
        sceneAudio.volume = 0f;
        laughPlayback = null;
    }

    void FadeLaughForExit()
    {
        if (laughPlayback == null) return;
        StopCoroutine(laughPlayback);
        laughPlayback = null;
        StartCoroutine(FadeOutLaugh());
    }

    IEnumerator FadeOutLaugh()
    {
        float gain = sceneAudio.volume;
        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < laughExitFadeSeconds; elapsed = Time.unscaledTime - start)
        {
            sceneAudio.volume = Mathf.Lerp(gain, 0f, elapsed / laughExitFadeSeconds);
            yield return null;
        }
        sceneAudio.Stop();
        sceneAudio.volume = 0f;
    }

    void Retry()
    {
        phase = Phase.Arrival;
        SceneFadeTransition.Load(gameObject.scene.name, retryFadeSeconds);
    }
}
