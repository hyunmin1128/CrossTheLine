using System.Collections;
using UnityEngine;

public class BaptismSequence : MonoBehaviour
{
    public JesusController player;
    public HomeDialogueUI dialogue;
    public Animator yohanAnimator;
    public Transform baptismSpot;
    public Sprite baptismSprite;
    public bool alignBaptismContact;
    public Vector2 johnHandInParent;
    public Vector2 jesusHeadInSprite;
    public ParticleSystem holyLight;
    public BaptismDove dove;
    [Min(0.5f)] public float duration = 3f;
    [Range(.1f, 1f)] public float armRaiseSpeed = .45f;
    public bool IsPlaying { get; private set; }
    Sprite originalSprite;
    Vector3 originalSpritePosition;
    bool originalAnimatorEnabled;
    bool originalFlip;
    int johnOrder; SpriteRenderer johnImage;
    float originalJohnSpeed;
    bool holdingBaptismPose;

    public void Play()
    {
        if (!IsPlaying) StartCoroutine(Perform());
    }
    IEnumerator Perform()
    {
        IsPlaying = true;
        dialogue.SetSuspended(true);
        player.SetMovementLocked(true);
        originalSprite = player.characterSprite.sprite;
        originalSpritePosition = player.characterSprite.transform.localPosition;
        originalAnimatorEnabled = player.animator.enabled;
        originalFlip = player.characterSprite.flipX;
        // Approach the ceremony position along the same ground-following path.
        while (Mathf.Abs(player.transform.position.x - baptismSpot.position.x) > 0.08f)
        {
            player.ScriptedMove = Mathf.Clamp((baptismSpot.position.x - player.transform.position.x) / Mathf.Max(0.01f, player.moveSpeed * Time.fixedDeltaTime), -1, 1);
            yield return null;
        }
        player.ScriptedMove = 0;
        player.animator.enabled = false;
        player.characterSprite.sprite = baptismSprite;
        player.characterSprite.flipX = false;
        // Align different sprite pivots at the feet rather than shifting the collider.
        float foot = originalSpritePosition.y + originalSprite.bounds.min.y;
        var pos = originalSpritePosition; pos.y = foot - baptismSprite.bounds.min.y;
        player.characterSprite.transform.localPosition = pos;
        johnImage = yohanAnimator.GetComponent<SpriteRenderer>();
        if(johnImage) { johnOrder=johnImage.sortingOrder; johnImage.sortingOrder=player.characterSprite.sortingOrder+2; }
        if (alignBaptismContact)
        {
            var johnParent = yohanAnimator.transform.parent;
            Vector3 hand = johnParent ? johnParent.TransformPoint(johnHandInParent) : (Vector3)johnHandInParent;
            var visual = player.characterSprite.transform;
            Vector3 head = visual.TransformPoint(jesusHeadInSprite);
            visual.position += new Vector3(hand.x - head.x, hand.y - head.y, 0);
        }
        originalJohnSpeed = yohanAnimator.speed;
        yohanAnimator.speed = armRaiseSpeed;
        yohanAnimator.Play("YohanBaptism", 0, 0);
        if (holyLight) holyLight.Play();
        float began = Time.time;
        if (dove) yield return dove.FlyAbove(player.characterSprite, Camera.main);
        float remaining = duration - (Time.time - began);
        if (remaining > 0) yield return new WaitForSeconds(remaining);
        Restore();
        dialogue.ResumeAfterEvent();
    }
    void LateUpdate()
    {
        if (!IsPlaying || !johnImage || holdingBaptismPose) return;
        var state = yohanAnimator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName("YohanBaptism") || state.normalizedTime < 1) return;
        yohanAnimator.Play(state.fullPathHash, 0, .9999f);
        yohanAnimator.Update(0);
        yohanAnimator.speed = 0;
        holdingBaptismPose = true;
    }
    void Restore()
    {
        if (!IsPlaying) return;
        if(johnImage)
        {
            johnImage.sortingOrder = johnOrder;
            yohanAnimator.speed = originalJohnSpeed;
            johnImage = null;
            holdingBaptismPose = false;
        }
        player.ScriptedMove = 0;
        player.characterSprite.sprite = originalSprite ? originalSprite : player.characterSprite.sprite;
        player.characterSprite.transform.localPosition = originalSpritePosition;
        player.characterSprite.flipX = originalFlip;
        player.animator.enabled = originalAnimatorEnabled;
        player.SetMovementLocked(false);
        if (yohanAnimator) yohanAnimator.Play("YohanIdle", 0, 0);
        if (dove) dove.Hide();
        if (holyLight) holyLight.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        IsPlaying = false;
    }
    void OnDisable() { StopAllCoroutines(); Restore(); if (dialogue && dialogue.IsSuspended) dialogue.Close(); }
}
