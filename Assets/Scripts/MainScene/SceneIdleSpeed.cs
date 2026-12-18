using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class SceneIdleSpeed : MonoBehaviour
{
    [SerializeField, Min(.01f)] float playbackSpeed = .5f;

    void Awake() => GetComponent<Animator>().speed = playbackSpeed;
}
