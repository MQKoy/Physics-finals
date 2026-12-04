using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public static class GameInput
{
#if ENABLE_INPUT_SYSTEM
    static Keyboard K => Keyboard.current;

    public static bool Left() => K != null && (K.aKey.wasPressedThisFrame || K.leftArrowKey.wasPressedThisFrame);
    public static bool Right() => K != null && (K.dKey.wasPressedThisFrame || K.rightArrowKey.wasPressedThisFrame);
    public static bool Confirm() => K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame);
    public static bool Back() => K != null && K.escapeKey.wasPressedThisFrame;
    public static bool Showcase() => K != null && K.vKey.wasPressedThisFrame;
    public static bool DebugToggle() => K != null && K.f1Key.wasPressedThisFrame;
    public static bool Number(int n)
    {
        if (K == null) return false;
        switch (n)
        {
            case 1: return K.digit1Key.wasPressedThisFrame;
            case 2: return K.digit2Key.wasPressedThisFrame;
            case 3: return K.digit3Key.wasPressedThisFrame;
        }
        return false;
    }
#else
    public static bool Left() => Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
    public static bool Right() => Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
    public static bool Confirm() => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
    public static bool Back() => Input.GetKeyDown(KeyCode.Escape);
    public static bool Showcase() => Input.GetKeyDown(KeyCode.V);
    public static bool DebugToggle() => Input.GetKeyDown(KeyCode.F1);
    public static bool Number(int n) => Input.GetKeyDown(KeyCode.Alpha0 + n);
#endif
}
