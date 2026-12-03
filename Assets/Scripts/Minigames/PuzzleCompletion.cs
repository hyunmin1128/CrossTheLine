using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossTheLine.Minigames
{
    public sealed class PuzzleCompletion : MonoBehaviour
    {
        [SerializeField] TMP_FontAsset silverFont;
        [SerializeField] AudioClip clearSound;
        [SerializeField] string nextScene;
        [SerializeField] bool slidingPlaceholder;
        [SerializeField, Min(.01f)] float fadeSeconds = .25f;
        [SerializeField, Min(.01f)] float growSeconds = .55f;

        AudioSource clearAudio;
        RectTransform screen;
        bool shown;
        bool ready;
        bool leaving;

        public static bool ClearPressed => Keyboard.current != null &&
            (Keyboard.current.digit0Key.wasPressedThisFrame || Keyboard.current.numpad0Key.wasPressedThisFrame);

        void Awake()
        {
            clearAudio = gameObject.AddComponent<AudioSource>();
            clearAudio.playOnAwake = false;
            clearAudio.spatialBlend = 0;
            clearAudio.clip = clearSound;
            clearAudio.volume = .42f;
            if (clearSound && clearSound.loadState == AudioDataLoadState.Unloaded)
                clearSound.LoadAudioData();

            if (slidingPlaceholder)
                CreateScreen("Sliding puzzle\nSpace to continue");
        }

        void Update()
        {
            if (slidingPlaceholder && !shown && ClearPressed)
            {
                Destroy(screen.gameObject);
                Show(null);
            }

            Keyboard keyboard = Keyboard.current;
            if (leaving || !(ready || slidingPlaceholder && !shown) || keyboard == null)
                return;
            if (!keyboard.eKey.wasPressedThisFrame && !keyboard.spaceKey.wasPressedThisFrame &&
                !keyboard.enterKey.wasPressedThisFrame && !keyboard.numpadEnterKey.wasPressedThisFrame)
                return;

            leaving = true;
            SceneFadeTransition.Load(nextScene, .35f);
        }

        public void Show(Sprite artwork)
        {
            if (shown)
                return;

            shown = true;
            var prompt = CreateScreen("Space to continue");
            RectTransform picture = null;
            if (artwork)
            {
                picture = MakeRect(screen, "Completed Artwork", new Vector2(720, 420), new Vector2(0, 25));
                var image = picture.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.sprite = artwork;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }

            var cover = MakeRect(screen, "Black Fade", Vector2.zero, Vector2.zero);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            var black = cover.gameObject.AddComponent<UnityEngine.UI.Image>();
            black.color = Color.black;
            prompt.gameObject.SetActive(false);
            if (clearSound)
                clearAudio.Play();
            StartCoroutine(Animate(black, picture, prompt));
        }

        TextMeshProUGUI CreateScreen(string text)
        {
            var root = new GameObject("Puzzle Completion Screen", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            screen = (RectTransform)root.transform;
            screen.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

            var background = MakeRect(screen, "Black Background", Vector2.zero, Vector2.zero);
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.gameObject.AddComponent<UnityEngine.UI.Image>().color = Color.black;

            var label = MakeRect(screen, "Continue", new Vector2(480, 70), new Vector2(0, slidingPlaceholder && !shown ? 0 : -231))
                .gameObject.AddComponent<TextMeshProUGUI>();
            label.font = silverFont;
            label.fontSize = 30;
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return label;
        }

        IEnumerator Animate(UnityEngine.UI.Image black, RectTransform picture, TextMeshProUGUI prompt)
        {
            if (picture)
                picture.localScale = Vector3.one * .55f;
            yield return null;

            float duration = Mathf.Max(fadeSeconds, growSeconds);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                black.color = new Color(0, 0, 0, 1 - Mathf.Clamp01(elapsed / fadeSeconds));
                if (picture)
                {
                    float progress = Mathf.Clamp01(elapsed / growSeconds);
                    picture.localScale = Vector3.one * Mathf.SmoothStep(.55f, 1, progress);
                }
                yield return null;
            }
            black.gameObject.SetActive(false);
            if (picture)
                picture.localScale = Vector3.one;
            prompt.gameObject.SetActive(true);
            ready = true;
        }

        static RectTransform MakeRect(Transform parent, string name, Vector2 size, Vector2 position)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
