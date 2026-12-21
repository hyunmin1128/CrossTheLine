using UnityEngine;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;

public class HomeInteractable : MonoBehaviour
{
    public enum ActionType { Dialogue, LoadScene, DialogueThenLoadScene }
    public ActionType action;
    [SerializeField] bool startOnApproach;
    [TextArea(2, 4)]
    public string prompt = "[E]\nTalk";
    [SerializeField] LocalizedString localizedPrompt = new LocalizedString();
    public string sceneName = "MainScene1";
    public AudioClip sceneEnterSound;
    [Min(0)] public float sceneFadeSeconds;
    public HomeDialogueLine[] lines;
    public UnityEngine.Events.UnityEvent onDialogueStarted = new UnityEngine.Events.UnityEvent();
    public AudioClip textBlip;
    public HomeDialogueLine[] afterDialogue = { new HomeDialogueLine { content = "See you later." } };
    public Transform speechAnchor;
    public Vector3 bubbleOffset = new Vector3(0, 0.5f, 0);
    public bool DialogueCompleted { get; private set; }
    public bool StartsOnApproach => startOnApproach && !DialogueCompleted;
    public bool CanInteract => isActiveAndEnabled && !loading && (!DialogueCompleted || (monologue && monologue.CanAdvance));
    HomeDialogueUI activeDialogue;
    HomeDialogueUI monologue;
    public Transform floatingIcon;
    public TMP_Text promptText;
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.5f;
    Vector3 iconOrigin;
    bool loading;
    void Awake() { if (floatingIcon) iconOrigin = floatingIcon.localPosition; }
    void OnEnable()
    {
        ApplyPrompt(prompt);
        if (promptText && !localizedPrompt.IsEmpty) localizedPrompt.StringChanged += ApplyPrompt;
    }

    void ApplyPrompt(string value)
    {
        if (promptText) promptText.text = string.IsNullOrEmpty(value) ? prompt : value;
    }

    void Update()
    {
        if (floatingIcon) floatingIcon.position = (floatingIcon.parent ? floatingIcon.parent.TransformPoint(iconOrigin) : iconOrigin) + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
    }
    public void SetNearby(bool nearby, bool dialogueOpen)
    {
        if (floatingIcon) floatingIcon.gameObject.SetActive(!startOnApproach && CanInteract && !nearby && !dialogueOpen);
        if (promptText) promptText.gameObject.SetActive(!startOnApproach && CanInteract && !DialogueCompleted && nearby && !dialogueOpen);
    }
    public void Interact(HomeDialogueUI ui)
    {
        if (!CanInteract || (ui && ui.IsOpen)) return;
        if (DialogueCompleted && monologue) { monologue.Advance(); return; }
        if (action != ActionType.LoadScene)
        {
            if (ui && lines != null && lines.Length > 0)
            {
                activeDialogue = ui;
                onDialogueStarted?.Invoke();
                ui.Begin(lines, FinishDialogue, textBlip);
                SetNearby(false, true);
            }
        }
        else LoadDestination();
    }

    void LoadDestination()
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Scene is missing from Build Settings: " + sceneName, this);
            return;
        }
        loading = true;
        if (sceneEnterSound)
        {
            var audio = gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0;
            audio.PlayOneShot(sceneEnterSound);
        }
        if (sceneFadeSeconds > 0) SceneFadeTransition.Load(sceneName, sceneFadeSeconds);
        else SceneManager.LoadSceneAsync(sceneName);
    }
    void FinishDialogue()
    {
        DialogueCompleted = true;
        SetNearby(false, false);
        if (action == ActionType.DialogueThenLoadScene)
        {
            activeDialogue = null;
            LoadDestination();
            return;
        }
        if (activeDialogue && afterDialogue != null && afterDialogue.Length > 0)
        {
            var sprite = GetComponentInChildren<SpriteRenderer>();
            Vector3 anchor = speechAnchor ? speechAnchor.position : sprite ? new Vector3(sprite.bounds.center.x, sprite.bounds.max.y, transform.position.z) : transform.position;
            monologue = HomeSpeechBubble.Create(activeDialogue, transform, anchor + bubbleOffset);
            monologue.Begin(afterDialogue);
        }
        activeDialogue = null;
    }
    public void DismissSpeechBubble()
    {
        if (!monologue) return;
        monologue.Close();
        Destroy(monologue.gameObject);
        monologue = null;
    }

    void OnDisable()
    {
        localizedPrompt.StringChanged -= ApplyPrompt;
        if (activeDialogue) activeDialogue.Close();
        activeDialogue = null;
    }
}
