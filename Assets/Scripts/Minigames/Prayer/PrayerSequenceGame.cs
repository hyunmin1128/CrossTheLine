using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    public sealed class PrayerSequenceGame : MonoBehaviour
    {
        [System.Serializable]
        public class Verse
        {
            [TextArea(1, 3)] public string words;
            [Tooltip("Optional recording for this line only. Leave empty for silent reading.")]
            public AudioClip voice;
        }

        [System.Serializable]
        public class Round
        {
            public Sprite sky;
            public int first;
            [Range(2, 3)] public int count = 2;
            public int extra = -1;
        }

        [System.Serializable]
        public class Prompts
        {
            public string reading = "Read the lines in order";
            public string memorize = "Remember the order";
            public string choose = "Choose the clouds in prayer order";
            public string firstLine = "Choose the first line";
            public string wrong = "Try again. Watch the glowing cloud.";
            public string nextLine = "Which line comes next?";
            public string success = "Well done";
            public string continuation = "  >  . . .";
        }

        public Prompts prompts = new Prompts();
        public Sprite cloudSprite;
        public Color verseColor = new Color32(27, 49, 90, 255);
        public Color selectedColor = new Color32(125, 77, 19, 255);
        public Color glowColor = new Color32(255, 215, 112, 255);
        public Vector2 topCloud = new Vector2(0, 100);
        public Vector2 bottomCloud = new Vector2(0, -33);
        [Min(0)] public float solvedSeconds = 1.1f;
        [Min(.1f)] public float fadeSeconds = 2f;
        public Verse[] verses;
        public Round[] rounds;
        public AudioClip fullPrayer;
        AudioSource narration;
        [Min(.5f)] public float readingSeconds = 3;
        [Min(0)] public float hintDelay = 12;
        [Header("Sky")]
        public Image sky, fade;
        public Sprite endingSky;
        [Min(0)] public float skyBlendSeconds = 1.25f;
        [Min(.2f)] public float descentSeconds = 1.55f;
        Vector2 restingPosition;
        public GameObject welcome, puzzle, ending;
        public Button begin, review, replay, restart, next;
        public Text titleText, helpText, endingTitle;
        public Text roundLabel, instruction, answer, subtitle;
        public Image[] progressDiamonds;
        public Color reachedColor = new Color32(255, 211, 109, 255);
        public Color upcomingColor = new Color32(91, 131, 169, 255);
        public Button[] clouds;
        public Text[] labels;
        public Image[] highlights;

        public string nextSceneName;

        enum Phase { Title, Reading, Choosing, Solved, Recital, Finished }
        Phase phase;
        int round, filled;
        readonly int[] options = new int[3];
        readonly Vector2[] home = new Vector2[3];
        float hintAt;
        Round Current => rounds[round];

        Sprite titleSky;
        Coroutine skyBlend;

        void Awake()
        {
            titleSky = sky.sprite;
            restingPosition = subtitle.rectTransform.parent.GetComponent<RectTransform>().anchoredPosition;
            begin.onClick.AddListener(Begin);
            review.onClick.AddListener(Review);
            replay.onClick.AddListener(Recite);
            restart.onClick.AddListener(Title);
            next.onClick.AddListener(Continue);
            for (int i = 0; i < clouds.Length; i++)
            {
                int index = i;
                if (cloudSprite)
                {
                    clouds[i].image.sprite = cloudSprite;
                    highlights[i].sprite = cloudSprite;
                }
                // Tint the artwork below its text, keeping the ink on the same pixel grid.
                var tint = highlights[i].rectTransform;
                tint.SetParent(clouds[i].transform, false);
                tint.SetAsFirstSibling();
                tint.sizeDelta = clouds[i].image.rectTransform.sizeDelta;
                tint.anchoredPosition = Vector2.zero;
                highlights[i].color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * .55f);
                home[i] = clouds[i].image.rectTransform.anchoredPosition;
                clouds[i].onClick.AddListener(() => Choose(index));
                clouds[i].GetComponent<PrayerCloudDrag>().dropped = () => Choose(index);
            }
            Title();
        }

        void Title()
        {
            StopAllCoroutines();
            skyBlend = null;
            if (narration) narration.Stop();
            sky.sprite = titleSky;
            phase = Phase.Title;
            welcome.SetActive(true);
            puzzle.SetActive(false);
            ending.SetActive(false);
            fade.color = Color.clear;
        }

        public string ConfigurationIssue()
        {
            if (verses == null || verses.Length == 0 || rounds == null || rounds.Length == 0)
                return "Add verses and rounds before playing.";
            for (int i = 0; i < verses.Length; i++)
                if (string.IsNullOrWhiteSpace(verses[i].words)) return $"Verse {i} is empty.";
            for (int i = 0; i < rounds.Length; i++)
            {
                var r = rounds[i];
                if (r.count < 2 || r.count > 3 || r.first < 0 || r.first > verses.Length - r.count)
                    return $"Round {i + 1}: check First and Count.";
                if (r.count == 2 && (r.extra < -1 || r.extra >= verses.Length ||
                    (r.extra >= r.first && r.extra < r.first + r.count)))
                    return $"Round {i + 1}: set Extra to -1 or a different verse index.";
            }
            return null;
        }

        void Begin()
        {
            if (phase != Phase.Title) return;
            string issue = ConfigurationIssue();
            if (issue != null)
            {
                Debug.LogError(issue, this);
                return;
            }
            welcome.SetActive(false);
            puzzle.SetActive(true);
            round = 0;
            StartRound();
        }

        void StartRound()
        {
            filled = 0;
            roundLabel.text = $"{round + 1} / {rounds.Length}";
            bool showDiamonds = progressDiamonds != null && progressDiamonds.Length == rounds.Length;
            roundLabel.enabled = !showDiamonds;
            if (progressDiamonds != null)
            {
                for (int i = 0; i < progressDiamonds.Length; i++)
                {
                    var diamond = progressDiamonds[i];
                    diamond.enabled = showDiamonds;
                    diamond.color = i <= round ? reachedColor : upcomingColor;
                }
            }
            var previous = sky.sprite;
            if (skyBlend != null) StopCoroutine(skyBlend);
            fade.color = Color.clear;
            sky.sprite = Current.sky ? Current.sky : titleSky;
            if (previous && previous != sky.sprite && skyBlendSeconds > 0)
                skyBlend = StartCoroutine(BlendSky(previous));
            ShowSequence(false);
        }

        IEnumerator BlendSky(Sprite previous)
        {
            fade.sprite = previous;
            for (float t = 0; t < skyBlendSeconds; t += Time.unscaledDeltaTime)
            {
                fade.color = new Color(1, 1, 1, Mathf.SmoothStep(1, 0, t / skyBlendSeconds));
                yield return null;
            }
            fade.color = Color.clear;
        }

        void Review()
        {
            if (phase == Phase.Choosing) ShowSequence(true);
        }

        void ShowSequence(bool repeat)
        {
            phase = Phase.Reading;
            review.interactable = false;
            DisplayAnswer();
            StartCoroutine(Read(repeat));
        }

        void ShowCloud(int slot, int verse, bool interactive)
        {
            var button = clouds[slot];
            button.gameObject.SetActive(verse >= 0);
            button.interactable = interactive;
            Vector2 pos = home[slot];
            if (Current.count == 2 && (!interactive || Current.extra < 0))
                pos = slot == 0 ? topCloud : bottomCloud;
            button.image.rectTransform.anchoredPosition = pos;
            labels[slot].color = verseColor;
            highlights[slot].enabled = false;
            labels[slot].text = verse >= 0 ? verses[verse].words : "";
        }

        IEnumerator Read(bool repeat)
        {
            instruction.text = prompts.reading;
            answer.text = prompts.memorize;
            for (int i = 0; i < 3; i++)
                ShowCloud(i, i < Current.count ? Current.first + i : -1, false);
            for (int i = 0; i < Current.count; i++)
            {
                highlights[i].enabled = true;
                yield return ShowVerse(Current.first + i);
                highlights[i].enabled = false;
            }
            if (!repeat)
            {
                for (int i = 0; i < 3; i++)
                    options[i] = i < Current.count ? Current.first + i : Current.extra;
                int available = Current.count == 2 && Current.extra < 0 ? 2 : 3;
                for (int i = available - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (options[i], options[j]) = (options[j], options[i]);
                }
                if (available == 3 && options[0] == Current.first && options[1] == Current.first + 1)
                    (options[1], options[2]) = (options[2], options[1]);
            }
            for (int i = 0; i < 3; i++) ShowCloud(i, options[i], true);
            for (int i = 0; i < 3; i++)
                if (options[i] >= Current.first && options[i] < Current.first + filled) Mark(i);
            phase = Phase.Choosing;
            DisplayAnswer();
            instruction.text = prompts.choose;
            review.interactable = true;
            hintAt = Time.unscaledTime + hintDelay;
        }

        IEnumerator ShowVerse(int line)
        {
            var clip = verses[line].voice;
            if (!clip)
            {
                yield return new WaitForSecondsRealtime(readingSeconds);
                yield break;
            }

            PlayVoice(clip);
            while (narration.isPlaying) yield return null;
        }

        void PlayVoice(AudioClip clip)
        {
            if (!narration)
            {
                narration = gameObject.AddComponent<AudioSource>();
                narration.playOnAwake = false;
            }
            narration.clip = clip;
            narration.Play();
        }

        void DisplayAnswer()
        {
            answer.text = filled == 0 ? prompts.firstLine : verses[Current.first + filled - 1].words;
            if (filled > 0 && filled < Current.count) answer.text += prompts.continuation;
        }

        void Mark(int i)
        {
            clouds[i].interactable = false;
            labels[i].color = selectedColor;
            labels[i].text = (options[i] - Current.first + 1) + ".  " + verses[options[i]].words;
            highlights[i].enabled = true;
        }

        void Choose(int i)
        {
            if (phase != Phase.Choosing || !clouds[i].interactable || options[i] < 0) return;
            if (options[i] != Current.first + filled)
            {
                instruction.text = prompts.wrong;
                Hint();
                return;
            }
            filled++;
            Mark(i);
            DisplayAnswer();
            instruction.text = prompts.nextLine;
            hintAt = Time.unscaledTime + hintDelay;
            if (filled < Current.count) return;
            phase = Phase.Solved;
            instruction.text = prompts.success;
            review.interactable = false;
            StartCoroutine(Advance());
        }

        void Hint()
        {
            int index = System.Array.IndexOf(options, Current.first + filled);
            highlights[index].enabled = true;
            hintAt = float.PositiveInfinity;
        }

        IEnumerator Advance()
        {
            yield return new WaitForSecondsRealtime(solvedSeconds);
            if (++round == rounds.Length)
            {
                Recite();
                yield break;
            }
            StartRound();
        }

        Text[] recitalLines;

        void PrepareRecital()
        {
            if (recitalLines == null)
            {
                recitalLines = new Text[verses.Length];
                float step = subtitle.rectTransform.rect.height / verses.Length;
                for (int i = 0; i < verses.Length; i++)
                {
                    var row = Instantiate(subtitle, subtitle.transform.parent);
                    row.name = $"Prayer line {i + 1}";
                    row.rectTransform.sizeDelta = new Vector2(subtitle.rectTransform.rect.width, step);
                    row.rectTransform.anchoredPosition += Vector2.up * ((verses.Length - 1) * .5f - i) * step;
                    row.text = verses[i].words;
                    row.gameObject.SetActive(true);
                    recitalLines[i] = row;
                }
                subtitle.gameObject.SetActive(false);
            }
            foreach (var row in recitalLines) row.canvasRenderer.SetAlpha(0);
        }

        void RevealLine(int index)
        {
            recitalLines[index].CrossFadeAlpha(1, .28f, true);
        }

        void Recite()
        {
            if (skyBlend != null) StopCoroutine(skyBlend);
            skyBlend = null;
            phase = Phase.Recital;
            puzzle.SetActive(false);
            ending.SetActive(true);
            next.gameObject.SetActive(false);
            replay.gameObject.SetActive(false);
            restart.gameObject.SetActive(false);
            PrepareRecital();
            StartCoroutine(Ending());
        }

        IEnumerator OpenSky()
        {
            var paper = (RectTransform)subtitle.transform.parent;
            var start = new Vector2(restingPosition.x, (((RectTransform)ending.transform).rect.height + paper.rect.height) * .5f + 6);
            paper.anchoredPosition = start;
            fade.sprite = endingSky ? endingSky : sky.sprite;
            float blend = Mathf.Max(.1f, fadeSeconds);
            if (fade.color.a < 1f)
            {
                for (float t = 0; t < blend; t += Time.unscaledDeltaTime)
                {
                    fade.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, t / blend));
                    yield return null;
                }
            }
            fade.color = Color.white;

            float drop = Mathf.Max(.2f, descentSeconds);
            for (float t = 0; t < drop; t += Time.unscaledDeltaTime)
            {
                paper.anchoredPosition = Vector2.Lerp(start, restingPosition, Mathf.SmoothStep(0, 1, t / drop));
                yield return null;
            }
            paper.anchoredPosition = restingPosition;
        }

        IEnumerator Ending()
        {

            yield return OpenSky();
            // The verse files are consecutive cuts of the original recording.
            float duration = 0f;
            foreach (var verse in verses)
            {
                if (!verse.voice) { duration = 0f; break; }
                duration += verse.voice.length;
            }
            if (fullPrayer && duration > 0 && Mathf.Abs(duration - fullPrayer.length) < .15f)
            {
                PlayVoice(fullPrayer);
                int line = 0;
                float boundary = verses[0].voice.length;
                RevealLine(0);
                while (narration.isPlaying)
                {
                    while (line + 1 < verses.Length && narration.time >= boundary)
                    {
                        line++;
                        RevealLine(line);
                        boundary += verses[line].voice.length;
                    }
                    yield return null;
                }
            }
            else
            {
                for (int i = 0; i < verses.Length; i++)
                {
                    RevealLine(i);
                    yield return ShowVerse(i);
                }
            }
            phase = Phase.Finished;
            replay.gameObject.SetActive(true);
            restart.gameObject.SetActive(true);
            next.gameObject.SetActive(!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName));
            if (!next.gameObject.activeSelf)
            {
                var slot = ((RectTransform)next.transform).anchoredPosition;
                ((RectTransform)replay.transform).anchoredPosition = new Vector2(-slot.x * .5f, slot.y);
                ((RectTransform)restart.transform).anchoredPosition = new Vector2(slot.x * .5f, slot.y);
            }
        }

        void Continue()
        {
            if (phase == Phase.Finished && !string.IsNullOrWhiteSpace(nextSceneName))
                UnityEngine.SceneManagement.SceneManager.LoadScene(nextSceneName);
        }

        void Update()
        {
            if (phase == Phase.Choosing && Time.unscaledTime >= hintAt) Hint();
            var k = Keyboard.current;
            if (k == null) return;
            if (phase == Phase.Title && k.enterKey.wasPressedThisFrame) Begin();
            else if (phase == Phase.Choosing)
            {
                if (k.rKey.wasPressedThisFrame) Review();
                else if (k.digit1Key.wasPressedThisFrame) Choose(0);
                else if (k.digit2Key.wasPressedThisFrame) Choose(1);
                else if (k.digit3Key.wasPressedThisFrame) Choose(2);
            }
        }
    }
}
