using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class KingdomTrialSequence : MonoBehaviour
{
    [System.Serializable]
    struct TransformationFrame
    {
        public Sprite sprite;
        [Min(.01f)] public float seconds;
    }

    [SerializeField] Transform nearView, wideView, arrivalStart, arrivalEnd;
    [SerializeField] SpriteRenderer jesus, satan;
    [SerializeField] Sprite angelPose;
    [SerializeField] Sprite[] armFrames;
    [SerializeField] Material unlitSprite;
    [SerializeField, Min(.01f)] float descentSeconds = 1.4f, angelReturnSeconds = .8f;
    [SerializeField, Min(.01f)] float zoomSeconds = .85f, armFirstHoldSeconds = 3f, armFrameSeconds = .18f;
    [Header("Transformation")]
    [SerializeField] SpriteRenderer monster;
    [SerializeField] TransformationFrame[] transformationFrames;
    [SerializeField] Sprite monsterFinal;
    [Header("Dialogue")]
    public HomeDialogueLine[] opening, offer, refusal, rest;

    public SpriteRenderer Satan => satan;
    Coroutine armMotion;
    Sprite armBase;
    readonly Sprite[] cutSprites = new Sprite[3];

    public void FrameNear(Camera view) => SetFrame(view, nearView, 320, 180);

    public IEnumerator Arrive()
    {
        jesus.gameObject.SetActive(false);
        var party = new GameObject("Jesus Angel Arrival").transform;
        party.SetParent(transform, false);
        party.position = arrivalStart.position;
        var center = AngelCut(party, 0, "Jesus", 11, 27, angelPose.rect.height);
        var left = AngelCut(party, 1, "Left Angel", 0, 7, 10);
        var right = AngelCut(party, 2, "Right Angel", 41, 7, 10);
        Vector3 leftHome = left.position, rightHome = right.position;
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < descentSeconds)
        {
            float progress = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - start) / descentSeconds);
            party.position = Vector3.Lerp(arrivalStart.position, arrivalEnd.position, progress);
            yield return null;
        }
        party.position = arrivalEnd.position;
        jesus.gameObject.SetActive(true);
        center.gameObject.SetActive(false);

        Vector3 leftFrom = left.position, rightFrom = right.position;
        start = Time.unscaledTime;
        while (Time.unscaledTime - start < angelReturnSeconds)
        {
            float progress = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - start) / angelReturnSeconds);
            left.position = Vector3.Lerp(leftFrom, leftHome, progress);
            right.position = Vector3.Lerp(rightFrom, rightHome, progress);
            yield return null;
        }
        left.position = leftHome;
        right.position = rightHome;
        yield return null;
        Destroy(party.gameObject);
    }

    Transform AngelCut(Transform parent, int index, string objectName, int startX, int width, float height)
    {
        Rect original = angelPose.rect;
        var cut = new Rect(original.x + startX, original.yMax - height, width, height);
        var sprite = Sprite.Create(angelPose.texture, cut, Vector2.one * .5f, angelPose.pixelsPerUnit,
            0, SpriteMeshType.FullRect);
        cutSprites[index] = sprite;
        var actor = new GameObject(objectName).AddComponent<SpriteRenderer>();
        actor.transform.SetParent(parent, false);
        actor.transform.localPosition = (cut.center - original.min - angelPose.pivot) / angelPose.pixelsPerUnit;
        actor.sprite = sprite;
        actor.sharedMaterial = unlitSprite;
        actor.sortingOrder = jesus.sortingOrder;
        return actor.transform;
    }

    public IEnumerator Zoom(Camera view, bool wide)
    {
        var pixels = view.GetComponent<PixelPerfectCamera>();
        Vector3 from = view.transform.position;
        var target = wide ? wideView : nearView;
        float fromSize = (wide ? 180 : 270) / (2f * pixels.assetsPPU);
        float toSize = (wide ? 270 : 180) / (2f * pixels.assetsPPU);
        pixels.enabled = false;
        float screenAspect = (float)Screen.width / Screen.height;
        const float shotAspect = 16f / 9f;
        float width = Mathf.Min(1f, shotAspect / screenAspect);
        float height = Mathf.Min(1f, screenAspect / shotAspect);
        view.rect = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        view.aspect = shotAspect;
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < zoomSeconds)
        {
            float progress = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - start) / zoomSeconds);
            view.transform.position = Vector3.Lerp(from, target.position, progress);
            view.orthographicSize = Mathf.Lerp(fromSize, toSize, progress);
            yield return null;
        }
        view.rect = new Rect(0, 0, 1, 1);
        view.ResetAspect();
        SetFrame(view, target, wide ? 480 : 320, wide ? 270 : 180);
        pixels.enabled = true;
    }

    static void SetFrame(Camera view, Transform target, int width, int height)
    {
        var pixels = view.GetComponent<PixelPerfectCamera>();
        pixels.refResolutionX = width;
        pixels.refResolutionY = height;
        view.transform.position = target.position;
    }

    public IEnumerator PresentKingdoms()
    {
        satan.GetComponent<TrialActorIdle>().enabled = false;
        armBase = satan.sprite;
        satan.sprite = armFrames[0];
        yield return new WaitForSecondsRealtime(armFirstHoldSeconds);
        armMotion = StartCoroutine(MoveArm());
    }

    IEnumerator MoveArm()
    {
        int index = 1;
        while (true)
        {
            satan.sprite = armFrames[index];
            yield return new WaitForSecondsRealtime(armFrameSeconds);
            index = (index + 1) % armFrames.Length;
        }
    }

    public void ResumeIdle()
    {
        StopArmMotion();
        if (armBase) satan.sprite = armBase;
        satan.GetComponent<TrialActorIdle>().enabled = true;
    }

    public IEnumerator PlayTransformation()
    {
        StopArmMotion();
        satan.enabled = false;
        monster.gameObject.SetActive(true);
        foreach (var frame in transformationFrames)
        {
            monster.sprite = frame.sprite;
            yield return new WaitForSecondsRealtime(frame.seconds);
        }
        monster.sprite = monsterFinal;
    }

    void StopArmMotion()
    {
        if (armMotion != null) StopCoroutine(armMotion);
        armMotion = null;
    }

    void OnDestroy()
    {
        foreach (var cut in cutSprites)
            if (cut) Destroy(cut);
    }
}
