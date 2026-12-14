using UnityEngine;
using UnityEngine.InputSystem;
using CrossTheLine;
using CrossTheLine.Minigames;

// Completion observers keep scene routing separate from each game's rules.
public sealed class SceneSequenceLink : MonoBehaviour
{
    public enum Completion { Automatic, Cutscene, Fasting }
    public Completion condition;
    public string nextScene;
    public NativityCutscene cutscene;
    public FastingTopDownGame fasting;
    [Tooltip("Automatically load the next scene after the fasting minigame ends.")]
    [SerializeField] bool advanceAfterFasting;
    [Tooltip("Wait for E, Space, or Enter on the fasting results screen.")]
    [SerializeField] bool confirmAfterFasting;
    [Min(0)] public float completionDelay = 1.5f;
    [Min(.01f)] public float fadeSeconds = .7f;
    public bool TransitionStarted { get; private set; }
    static string skipAutomaticScene;
    float elapsed;

    public static void SkipAutomaticOnNextArrival(string scene) => skipAutomaticScene = scene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearArrivalOverride() => skipAutomaticScene = null;

    void Awake()
    {
        if (condition != Completion.Automatic || gameObject.scene.name != skipAutomaticScene) return;
        skipAutomaticScene = null;
        enabled = false;
    }

    void Update()
    {
        bool waitForConfirm = condition == Completion.Fasting && confirmAfterFasting;
        bool ready = condition == Completion.Automatic ||
            condition == Completion.Cutscene && cutscene && cutscene.IsComplete ||
            condition == Completion.Fasting && (advanceAfterFasting || waitForConfirm) && fasting && fasting.Complete;
        if (!ready) { elapsed = 0; return; }
        if (TransitionStarted) return;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < completionDelay) return;
        if (waitForConfirm && !InteractionInput.ConfirmPressed(Keyboard.current)) return;
        if (!Application.CanStreamedLevelBeLoaded(nextScene)) { Debug.LogError("Scene sequence target is missing: " + nextScene,this); enabled=false; return; }
        TransitionStarted = true;
        Debug.Log("[SceneSequence] " + gameObject.scene.name + " -> " + nextScene);
        SceneFadeTransition.Load(nextScene,fadeSeconds);
    }
}
