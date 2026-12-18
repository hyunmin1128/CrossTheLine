using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneFadeTransition : MonoBehaviour
{
    static SceneFadeTransition active;
    public static bool IsTransitioning => active != null;
    CanvasGroup group;
    string destination, queuedScene;
    float queuedDuration, queuedBlackHold;

    public static void Load(string scene, float duration, float blackHoldSeconds = 0)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError("Scene is missing from Build Settings: " + scene);
            return;
        }
        if (active)
        {
            if (active.destination != scene)
            {
                active.queuedScene = scene;
                active.queuedDuration = duration;
                active.queuedBlackHold = blackHoldSeconds;
            }
            return;
        }
        BeginTransition(scene, null, duration, blackHoldSeconds);
    }

    public static void FadeToView(System.Action switchView, float duration)
    {
        if (switchView != null && !active)
            BeginTransition(null, switchView, duration, 0);
    }

    static void BeginTransition(string scene, System.Action switchView, float duration, float blackHoldSeconds)
    {
        var root = new GameObject("SceneFadeTransition", typeof(Canvas), typeof(CanvasGroup), typeof(UnityEngine.UI.GraphicRaycaster));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var black = new GameObject("Black", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        black.transform.SetParent(root.transform, false);
        var rect = (RectTransform)black.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        black.GetComponent<UnityEngine.UI.Image>().color = Color.black;
        active = root.AddComponent<SceneFadeTransition>();
        active.destination = scene;
        active.group = root.GetComponent<CanvasGroup>();
        active.group.alpha = 0;
        active.StartCoroutine(active.Transition(switchView, Mathf.Max(0.01f, duration), blackHoldSeconds));
    }

    IEnumerator Transition(System.Action switchView, float duration, float blackHoldSeconds)
    {
        yield return Fade(0, 1, duration);
        if (blackHoldSeconds > 0) yield return new WaitForSecondsRealtime(blackHoldSeconds);
        if (switchView == null)
            yield return SceneManager.LoadSceneAsync(destination);
        else
            switchView();
        // Keep the first rendered frame of the new scene covered.
        yield return null;
        if (switchView == null) Debug.Log("[DesertJourney] Loaded " + destination + "; fading in.");
        yield return Fade(1, 0, duration);
        Debug.Log("[DesertJourney] Fade-in complete.");
        active = null;
        Destroy(gameObject);
        if (!string.IsNullOrEmpty(queuedScene)) Load(queuedScene, queuedDuration, queuedBlackHold);
    }

    IEnumerator Fade(float from, float to, float duration)
    {
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        group.alpha = to;
    }
    void OnDestroy() { if (active == this) active = null; }
}
