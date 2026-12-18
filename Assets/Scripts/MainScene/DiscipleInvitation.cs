using System.Collections;
using UnityEngine;

public sealed class DiscipleInvitation : MonoBehaviour
{
    [System.Serializable]
    struct Arrival
    {
        public SpriteRenderer sprite;
        public HomeInteractable conversation;
    }

    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] SpriteRenderer andrew;
    [SerializeField] Arrival peter, philip;
    [SerializeField, Min(.01f)] float fadeSeconds = .65f;

    void Awake()
    {
        Hide(peter);
        Hide(philip);
    }

    public void TurnAndrew() => andrew.flipX = !andrew.flipX;

    public void DismissSpeechBubbles()
    {
        andrew.GetComponentInParent<HomeInteractable>().DismissSpeechBubble();
        peter.conversation.DismissSpeechBubble();
        philip.conversation.DismissSpeechBubble();
    }

    public void RevealPeter() => StartCoroutine(Reveal(peter));
    public void RevealPhilip() => StartCoroutine(Reveal(philip));

    static void Hide(Arrival arrival)
    {
        var color = arrival.sprite.color;
        color.a = 0;
        arrival.sprite.color = color;
        arrival.conversation.SetNearby(false, true);
        arrival.conversation.enabled = false;
    }

    IEnumerator Reveal(Arrival arrival)
    {
        dialogue.SetSuspended(true);
        var color = arrival.sprite.color;
        float started = Time.unscaledTime;
        while (Time.unscaledTime - started < fadeSeconds)
        {
            color.a = Mathf.SmoothStep(0, 1, (Time.unscaledTime - started) / fadeSeconds);
            arrival.sprite.color = color;
            yield return null;
        }
        color.a = 1;
        arrival.sprite.color = color;
        arrival.conversation.enabled = true;
        dialogue.ResumeAfterEvent();
    }
}
