using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ArrivalDialogue : MonoBehaviour
{
    [SerializeField] HomeDialogueUI dialogue;
    [SerializeField] HomeDialogueLine[] lines;
    [SerializeField] GameObject dialogueArtwork;
    [SerializeField] GameObject idleArtwork;

    IEnumerator Start()
    {
        while (SceneFadeTransition.IsTransitioning) yield return null;
        if (dialogueArtwork) dialogueArtwork.SetActive(true);
        if (idleArtwork) idleArtwork.SetActive(false);
        dialogue.Begin(lines);
        while (dialogue.IsOpen)
        {
            yield return null;
            if (InteractionInput.ConfirmPressed(Keyboard.current)) dialogue.Advance();
        }
        if (dialogueArtwork) dialogueArtwork.SetActive(false);
        if (idleArtwork) idleArtwork.SetActive(true);
    }
}
