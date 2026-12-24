using System.Collections;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class SimonSwordStaging : MonoBehaviour
{
    [System.Serializable]
    struct Pose
    {
        public Sprite frame;
        [Min(.01f)] public float seconds;
    }

    [SerializeField] Pose[] drawPoses;
    [SerializeField] Pose[] swordPoses;

    SpriteRenderer actor;
    PixelSpriteMotion idle;
    Sprite normalFrame;
    bool restoreIdle;
    Coroutine swordAnimation;
    public bool IsSheathing { get; private set; }

    void Awake()
    {
        actor = GetComponent<SpriteRenderer>();
        idle = GetComponent<PixelSpriteMotion>();
    }

    public void DrawSword()
    {
        if (swordAnimation != null) return;
        normalFrame = actor.sprite;
        restoreIdle = idle && idle.enabled;
        if (idle) idle.enabled = false;
        swordAnimation = StartCoroutine(PlaySword());
    }

    public void ReturnToNormal()
    {
        if (swordAnimation == null) return;
        StopCoroutine(swordAnimation);
        RestorePose();
    }

    public void SheatheSword()
    {
        if (swordAnimation == null || IsSheathing) return;
        StopCoroutine(swordAnimation);
        IsSheathing = true;
        swordAnimation = StartCoroutine(PlaySheathing());
    }

    void RestorePose()
    {
        swordAnimation = null;
        IsSheathing = false;
        actor.sprite = normalFrame;
        if (idle && restoreIdle) idle.enabled = true;
    }

    void OnDisable() => ReturnToNormal();

    IEnumerator PlaySheathing()
    {
        for (int i = drawPoses.Length - 1; i >= 0; i--)
        {
            actor.sprite = drawPoses[i].frame;
            yield return new WaitForSeconds(drawPoses[i].seconds);
        }
        RestorePose();
    }

    IEnumerator PlaySword()
    {
        foreach (var pose in drawPoses)
        {
            actor.sprite = pose.frame;
            yield return new WaitForSeconds(pose.seconds);
        }

        while (true)
            foreach (var pose in swordPoses)
            {
                actor.sprite = pose.frame;
                yield return new WaitForSeconds(pose.seconds);
            }
    }
}
