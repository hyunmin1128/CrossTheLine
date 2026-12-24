using System.Collections;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.Serialization;
using TMPro;

[System.Serializable]
public class HomeDialogueLine
{
    public UnityEngine.Events.UnityEvent onStarted = new UnityEngine.Events.UnityEvent();
    public UnityEngine.Events.UnityEvent onFinished = new UnityEngine.Events.UnityEvent();
    public Sprite portrait;
    public string speakerName;
    [Tooltip("Vertical offset for the speaker name on this line.")]
    public float speakerNameYOffset;
    public string localizationKey;
    [TextArea(3, 8)] public string content;

    public HomeDialogueLine WithContent(string value)
    {
        var line = (HomeDialogueLine)MemberwiseClone();
        line.content = value;
        return line;
    }
}

public class HomeDialogueUI : MonoBehaviour
{
    public const string DialogueTableName = "Dialogue";
    const string DefaultTextBlipPath = "Dialogue/TextBlip";
    // Insets in the DialogueUI sprite. The bottom of the parchment curves upward.
    const float PointerRightInset = 9f, PointerBottomInset = 18f;
    [Tooltip("Pause for interaction between sentences as well as dialogue entries.")]
    public bool splitSentences = true;
    public GameObject panel;
    public UnityEngine.UI.Image portraitImage;
    public TMP_Text speakerText;
    public TMP_Text dialogueText;
    public RectTransform continueArrow;
    [Min(1)] public int pointerScaleAt540p = 3;
    public HomeDialogueLine preview = new HomeDialogueLine();
    [Header("Portrait layout")]
    [SerializeField] Sprite defaultJesusPortrait;
    [Min(0)] public float noPortraitTextShift = 640;
    [SerializeField] bool portraitLayoutConfigured;
    [SerializeField] Vector2 speakerPortraitPosition, dialoguePortraitPosition;
    [SerializeField] Vector2 speakerPortraitSize, dialoguePortraitSize;
    public void CapturePortraitLayout()
    {
        if (!speakerText || !dialogueText) return;
        speakerPortraitPosition = speakerText.rectTransform.anchoredPosition;
        dialoguePortraitPosition = dialogueText.rectTransform.anchoredPosition;
        speakerPortraitSize = speakerText.rectTransform.sizeDelta;
        dialoguePortraitSize = dialogueText.rectTransform.sizeDelta;
        portraitLayoutConfigured = true;
    }
    public void RefreshPreview() => Apply(preview);
    [Min(0)] public float charactersPerSecond = 35;
    [Header("Continue Arrow")]
    [SerializeField, FormerlySerializedAs("arrowBlinkPeriod"), Min(.05f)] float arrowBobPeriod = 1f;
    [SerializeField, Min(0), Tooltip("포인터의 상하 이동 폭(말풍선 원본 픽셀)")] int arrowBobPixels = 2;
    [Header("Monologue")]
    public Texture2D bubbleTexture;
    [Min(.1f)] public float monologueFontSize = 8;
    [System.NonSerialized] public HomeSpeechBubble bubbleView;
    System.Action completed;
    public bool IsSuspended { get; private set; }
    public bool IsOpen { get; private set; }
    public event System.Action<HomeDialogueLine> LineStarted;
    [System.Serializable]
    struct SpeakerOutlineBinding
    {
        public string speakerName;
        public SpriteRenderer artwork;
    }

    [Header("World Speaker Outline")]
    [SerializeField] SpeakerOutlineBinding[] speakerOutlines;
    [SerializeField, Min(0), Tooltip("Optional draw order for the current speaker. Use 0 to retain the actor's normal order.")]
    int foregroundSpeakerOrder;
    SpeakerOutlineBinding currentSpeakerOutline;
    int previousSpeakerOrder;
    SpriteDialogueOutline worldOutline;
    UnityEngine.UI.Image dialogueBackground, pointerImage;
    PixelAlignedDialoguePanel pixelPanel;
    float arrowElapsed;
    bool wasComplete;
    HomeDialogueLine[] lines;
    Coroutine dialogueLoad;
    StringTable localizedTable, sourceTable;
    AudioClip textBlip;
    AudioSource blipSource;
    int blipCharacters;
    float nextBlipAt;
    int index;
    int page = 1;
    public bool CanAdvance => IsOpen && !IsSuspended && lines != null && (dialogueText.maxVisibleCharacters < CurrentPageEnd || page < dialogueText.textInfo.pageCount || index < lines.Length - 1);
    int CurrentPageEnd => dialogueText.textInfo.pageCount > 0 ? dialogueText.textInfo.pageInfo[Mathf.Clamp(page - 1, 0, dialogueText.textInfo.pageCount - 1)].lastCharacterIndex + 1 : dialogueText.textInfo.characterCount;
    float visible;
    void Awake()
    {
        if (panel)
        {
            dialogueBackground = panel.GetComponent<UnityEngine.UI.Image>();
            pixelPanel = panel.GetComponent<PixelAlignedDialoguePanel>();
        }
        if (continueArrow) pointerImage = continueArrow.GetComponent<UnityEngine.UI.Image>();
        if (dialogueText && !dialogueText.GetComponent<BitmapTextPixelScale>()) dialogueText.gameObject.AddComponent<BitmapTextPixelScale>();
        if (speakerText && !speakerText.GetComponent<BitmapTextPixelScale>()) speakerText.gameObject.AddComponent<BitmapTextPixelScale>();
        if (panel) panel.SetActive(false);
    }
    void OnValidate() { if (!Application.isPlaying && portraitLayoutConfigured && portraitImage && speakerText && dialogueText) Apply(preview); }
    void Apply(HomeDialogueLine line)
    {
        Sprite portrait = line.speakerName == "Jesus"
            ? (line.portrait ? line.portrait : defaultJesusPortrait)
            : null;
        if (portraitImage)
        {
            portraitImage.sprite = portrait;
            portraitImage.enabled = portrait;
            if (!portraitLayoutConfigured) CapturePortraitLayout();
            if (portraitLayoutConfigured)
            {
                float shift = portrait ? 0 : noPortraitTextShift;
                speakerText.rectTransform.anchoredPosition = speakerPortraitPosition +
                    new Vector2(-shift * (1 - speakerText.rectTransform.pivot.x), line.speakerNameYOffset);
                dialogueText.rectTransform.anchoredPosition = dialoguePortraitPosition + Vector2.left * (shift * (1 - dialogueText.rectTransform.pivot.x));
                speakerText.rectTransform.sizeDelta = speakerPortraitSize + Vector2.right * shift;
                dialogueText.rectTransform.sizeDelta = dialoguePortraitSize + Vector2.right * shift;
            }
        }
        if (speakerText)
            speakerText.text = Application.isPlaying && !string.IsNullOrEmpty(line.speakerName)
                ? LocalizedText("speaker." + line.speakerName.ToLowerInvariant(), line.speakerName)
                : line.speakerName;
        dialogueText.text = line.content;
    }
    public void Begin(HomeDialogueLine[] dialogue, System.Action onCompleted = null, AudioClip blip = null)
    {
        if (dialogue == null || dialogue.Length == 0) return;
        Close();
        completed = onCompleted;
        textBlip = blip ? blip : Resources.Load<AudioClip>(DefaultTextBlipPath);
        IsOpen = true;
        dialogueLoad = StartCoroutine(LoadDialogue(dialogue));
    }

    IEnumerator LoadDialogue(HomeDialogueLine[] dialogue)
    {
        localizedTable = sourceTable = null;
        if (LocalizationSettings.HasSettings)
        {
            var initialization = LocalizationSettings.InitializationOperation;
            if (!initialization.IsDone) yield return initialization;
            if (initialization.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
            {
                var current = LocalizationSettings.StringDatabase.GetTableAsync(DialogueTableName);
                if (!current.IsDone) yield return current;
                localizedTable = current.Result;
                var source = LocalizationSettings.ProjectLocale;
                if (source && (localizedTable == null || localizedTable.LocaleIdentifier != source.Identifier))
                {
                    var fallback = LocalizationSettings.StringDatabase.GetTableAsync(DialogueTableName, source);
                    if (!fallback.IsDone) yield return fallback;
                    sourceTable = fallback.Result;
                }
            }
        }

        var resolved = new HomeDialogueLine[dialogue.Length];
        for (int i = 0; i < dialogue.Length; i++)
        {
            var line = dialogue[i];
            resolved[i] = line.WithContent(LocalizedText(line.localizationKey, line.content));
        }
        lines = splitSentences ? SentenceLines(resolved) : resolved;
        index = 0;
        if (!IsSuspended) panel.SetActive(true);
        ShowLine();
    }

    public string LocalizedText(string key, string original)
    {
        if (string.IsNullOrEmpty(key)) return original;
        string value = localizedTable?.GetEntry(key)?.LocalizedValue;
        if (!string.IsNullOrEmpty(value)) return value;
        value = sourceTable?.GetEntry(key)?.LocalizedValue;
        return string.IsNullOrEmpty(value) ? original : value;
    }
    public static HomeDialogueLine[] SentenceLines(HomeDialogueLine[] dialogue)
    {
        var result = new System.Collections.Generic.List<HomeDialogueLine>();
        foreach (var line in dialogue)
        {
            var parts = System.Text.RegularExpressions.Regex.Split(line.content ?? "", @"(?<=[.!?])\s+(?=[A-Z""'])");
            for (int i = 0; i < parts.Length; i++)
                result.Add(new HomeDialogueLine { speakerName = line.speakerName, portrait = line.portrait, speakerNameYOffset = line.speakerNameYOffset,
                    content = parts[i], onStarted = i == 0 ? line.onStarted : null,
                    onFinished = i == parts.Length - 1 ? line.onFinished : null });
        }
        return result.ToArray();
    }
    void ShowLine()
    {
        HomeDialogueLine line = lines[index];
        Apply(line);
        page = 1;
        dialogueText.pageToDisplay = page;
        dialogueText.textWrappingMode = TextWrappingModes.Normal;
        dialogueText.overflowMode = TextOverflowModes.Page;
        if (bubbleView) bubbleView.Fit(dialogueText);
        visible = 0; arrowElapsed = 0; wasComplete = false;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();
        if (continueArrow) continueArrow.gameObject.SetActive(false);
        ResetTextBlip();
        RestoreSpeakerOrder();
        if (line.speakerName != "Jesus" && speakerOutlines != null)
            foreach (var binding in speakerOutlines)
                if (binding.speakerName == line.speakerName)
                {
                    currentSpeakerOutline = binding;
                    if (binding.artwork)
                    {
                        previousSpeakerOrder = binding.artwork.sortingOrder;
                        if (foregroundSpeakerOrder > 0 && foregroundSpeakerOrder > previousSpeakerOrder)
                            binding.artwork.sortingOrder = foregroundSpeakerOrder;
                    }
                    break;
                }
        LineStarted?.Invoke(line);
        line.onStarted?.Invoke();
    }
    void ResetTextBlip()
    {
        if (blipSource) blipSource.Stop();
        blipCharacters = 0;
        nextBlipAt = 0;
    }
    void PlayTextBlip(int first, int end)
    {
        if (!textBlip || charactersPerSecond <= 0 || first >= end) return;
        bool play = false;
        for (int i = first; i < end; i++)
        {
            var character = dialogueText.textInfo.characterInfo[i];
            if (character.isVisible && char.IsLetterOrDigit(character.character))
                play |= blipCharacters++ % 3 == 0;
        }
        if (!play || Time.unscaledTime < nextBlipAt || blipSource && blipSource.isPlaying) return;
        if (!blipSource)
        {
            blipSource = gameObject.AddComponent<AudioSource>();
            blipSource.playOnAwake = false;
            blipSource.spatialBlend = 0;
            blipSource.volume = .50f;
        }
        blipSource.clip = textBlip;
        blipSource.pitch = lines[index].speakerName switch
        {
            "Jesus" => .94f,
            "Mary" => 1.17f,
            "John" => 1.05f,
            "Carpenter" => .84f,
            _ => 1f
        };
        blipSource.Play();
        nextBlipAt = Time.unscaledTime + .075f;
    }
    public void Advance()
    {
        if (!IsOpen || IsSuspended || lines == null) return;
        dialogueText.ForceMeshUpdate();
        int end = CurrentPageEnd;
        if (dialogueText.maxVisibleCharacters < end)
        { ResetTextBlip(); visible = end; dialogueText.maxVisibleCharacters = end; return; }
        if (page < dialogueText.textInfo.pageCount)
        {
            ResetTextBlip();
            page++;
            dialogueText.pageToDisplay = page;
            visible = dialogueText.textInfo.pageInfo[page - 1].firstCharacterIndex;
            dialogueText.maxVisibleCharacters = (int)visible;
            arrowElapsed = 0; wasComplete = false;
            return;
        }
        lines[index].onFinished?.Invoke();
        if (IsOpen && !IsSuspended) NextLine();
    }
    void NextLine()
    {
        if (++index < lines.Length) ShowLine(); else { var callback = completed; Close(); callback?.Invoke(); }
    }
    public void SetSuspended(bool suspended)
    {
        if (suspended) ResetTextBlip();
        IsSuspended = suspended;
        panel.SetActive(!suspended && IsOpen && lines != null);
    }
    public void ResumeAfterEvent() { if (!IsOpen || !IsSuspended || lines == null) return; SetSuspended(false); NextLine(); }
    public void Close()
    {
        if (dialogueLoad != null) StopCoroutine(dialogueLoad);
        dialogueLoad = null;
        lines = null;
        ResetTextBlip();
        IsSuspended = false; completed = null; IsOpen = false;
        RestoreSpeakerOrder();
        if (panel) panel.SetActive(false);
    }
    void OnDisable()
    {
        ResetTextBlip();
        RestoreSpeakerOrder();
        worldOutline?.Hide();
    }

    void RestoreSpeakerOrder()
    {
        if (currentSpeakerOutline.artwork && foregroundSpeakerOrder > 0 && foregroundSpeakerOrder > previousSpeakerOrder)
            currentSpeakerOutline.artwork.sortingOrder = previousSpeakerOrder;
        currentSpeakerOutline = default;
    }

    void OnDestroy() => worldOutline?.Dispose();

    void LateUpdate()
    {
        if (!IsOpen || !panel.activeInHierarchy || !currentSpeakerOutline.artwork ||
            currentSpeakerOutline.artwork.maskInteraction != SpriteMaskInteraction.None)
        {
            worldOutline?.Hide();
            return;
        }

        worldOutline ??= new SpriteDialogueOutline(transform, SpriteDialogueOutline.DefaultColor);
        worldOutline.Show(currentSpeakerOutline.artwork);
    }

    void Update()
    {
        if (!IsOpen || IsSuspended || lines == null) return;
        int previousVisible = dialogueText.maxVisibleCharacters;
        visible = Mathf.Min(CurrentPageEnd, visible + (charactersPerSecond <= 0 ? 100000 : Time.unscaledDeltaTime * charactersPerSecond));
        dialogueText.maxVisibleCharacters = Mathf.FloorToInt(visible);
        dialogueText.ForceMeshUpdate();
        PlayTextBlip(previousVisible, dialogueText.maxVisibleCharacters);
        bool complete = dialogueText.maxVisibleCharacters >= CurrentPageEnd;
        if (complete && !wasComplete) arrowElapsed = 0;
        else if (complete) arrowElapsed += Time.unscaledDeltaTime;
        wasComplete = complete;
        if (bubbleView) return; // Wait for interaction; keep the final monologue visible.
        if (!continueArrow) return;
        continueArrow.gameObject.SetActive(complete && dialogueText.textInfo.characterCount > 0);
        if (continueArrow.gameObject.activeSelf) PositionContinueArrow();
    }

    void PositionContinueArrow()
    {
        if (!dialogueBackground || !dialogueBackground.sprite || !pointerImage || !pointerImage.sprite) return;
        Rect artwork = pixelPanel && pixelPanel.isActiveAndEnabled
            ? pixelPanel.GetArtworkRect()
            : PixelAlignedDialoguePanel.GetAspectRect(dialogueBackground);
        Vector2 sourcePixel = artwork.size / dialogueBackground.sprite.rect.size;
        float swing = (1f - Mathf.Cos(arrowElapsed * (2f * Mathf.PI / Mathf.Max(.05f, arrowBobPeriod)))) * .5f;
        float bob = Mathf.Round(swing * arrowBobPixels);
        Vector3 target = dialogueBackground.rectTransform.TransformPoint(new Vector2(
            artwork.xMax - PointerRightInset * sourcePixel.x, artwork.yMin + (PointerBottomInset + bob) * sourcePixel.y));

        var canvas = dialogueBackground.canvas;
        if (canvas && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            var scale = continueArrow.lossyScale;
            int pixelScale = Mathf.Max(1, Mathf.RoundToInt(pointerScaleAt540p * Screen.height / 540f));
            Vector2 size = pointerImage.sprite.rect.size * pixelScale;
            continueArrow.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)));
            continueArrow.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y / Mathf.Max(.001f, Mathf.Abs(scale.y)));
            target.x = Mathf.Floor(target.x);
            target.y = Mathf.Ceil(target.y);
        }
        Vector3 corner = continueArrow.TransformPoint(new Vector2(continueArrow.rect.xMax, continueArrow.rect.yMin));
        continueArrow.position += target - corner;
    }
}
