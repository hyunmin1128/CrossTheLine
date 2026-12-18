using System.Collections;
using UnityEngine;

public sealed class TempleEntranceTransition : MonoBehaviour
{
    [SerializeField] JesusController player;
    [SerializeField] HomeInteractable servant;
    [SerializeField] string nextScene = "Minigame3";
    [SerializeField, Min(.01f)] float fadeSeconds = .55f;
    bool entering;

    void Awake()
    {
        player.ScriptedMove = 0;
        player.SetMovementLocked(true);
    }

    IEnumerator Start()
    {
        while (SceneFadeTransition.IsTransitioning) yield return null;
        player.SetMovementLocked(false);
        servant.Interact(player.dialogueUI);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (entering || !servant.DialogueCompleted || other.GetComponentInParent<JesusController>() != player)
            return;
        if (!Application.CanStreamedLevelBeLoaded(nextScene)) return;

        entering = true;
        player.ScriptedMove = 0;
        player.SetMovementLocked(true);
        SceneFadeTransition.Load(nextScene, fadeSeconds);
    }
}
