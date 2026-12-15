using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class GameOverMenu : MonoBehaviour
{
    [SerializeField] TMP_Text message;
    [SerializeField] RectTransform yes, no;
    [SerializeField] GameObject yesCursor, noCursor;
    [SerializeField] AudioSource menuAudio;
    [SerializeField] AudioClip moveSound, selectSound;
    [SerializeField, Range(0, 1)] float moveVolume = .192f, selectVolume = .272f;
    [SerializeField] string titleScene = "TitleMenu";
    [SerializeField, Min(.01f)] float fadeSeconds = .35f;

    Action retry, beforeExit;
    bool yesSelected;
    int firstInputFrame = int.MaxValue;

    public static GameOverMenu Open(Action retry, string detail = null, Action beforeExit = null)
    {
        var prefab = Resources.Load<GameObject>("UI/GameOverMenu");
        if (!prefab || !prefab.TryGetComponent<GameOverMenu>(out var view))
        {
            Debug.LogError("Missing shared GameOverMenu prefab.");
            return null;
        }

        var menu = Instantiate(view);
        menu.retry = retry;
        menu.beforeExit = beforeExit;
        menu.message.text = detail;
        menu.message.gameObject.SetActive(!string.IsNullOrEmpty(detail));
        menu.SetSelection(true);
        return menu;
    }

    public void EnableChoices() => firstInputFrame = Time.frameCount + 1;

    public void Close()
    {
        enabled = false;
        GetComponent<Canvas>().enabled = false;
        Destroy(gameObject, selectSound ? selectSound.length : 0f);
    }

    void Update()
    {
        if (Time.frameCount < firstInputFrame) return;

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            Vector2 position = mouse.position.ReadValue();
            if (RectTransformUtility.RectangleContainsScreenPoint(yes, position))
                Submit(true);
            else if (RectTransformUtility.RectangleContainsScreenPoint(no, position))
                Submit(false);
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        bool left = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame;
        bool right = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
        if (left != right && left != yesSelected)
        {
            SetSelection(left);
            menuAudio.PlayOneShot(moveSound, moveVolume);
        }

        if (InteractionInput.ConfirmPressed(keyboard)) Submit(yesSelected);
    }

    void SetSelection(bool chooseYes)
    {
        yesSelected = chooseYes;
        yesCursor.SetActive(chooseYes);
        noCursor.SetActive(!chooseYes);
    }

    void Submit(bool chooseYes)
    {
        firstInputFrame = int.MaxValue;
        SetSelection(chooseYes);
        menuAudio.PlayOneShot(selectSound, selectVolume);
        beforeExit?.Invoke();
        if (chooseYes)
            retry?.Invoke();
        else
            SceneFadeTransition.Load(titleScene, fadeSeconds);
    }
}
