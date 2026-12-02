using UnityEngine.InputSystem;

public static class InteractionInput
{
    public static bool ConfirmPressed(Keyboard keyboard) => keyboard != null &&
        (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
         keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);

    public static bool ConfirmHeld(Keyboard keyboard) => keyboard != null &&
        (keyboard.eKey.isPressed || keyboard.spaceKey.isPressed ||
         keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed);
}
