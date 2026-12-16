using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum HotKey
{
    C,
    R,
    Escape
}

public static class InputCompat
{
#if ENABLE_INPUT_SYSTEM
    public static bool Pressed(HotKey key)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;

        switch (key)
        {
            case HotKey.C: return kb.cKey.wasPressedThisFrame;
            case HotKey.R: return kb.rKey.wasPressedThisFrame;
            case HotKey.Escape: return kb.escapeKey.wasPressedThisFrame;
            default: return false;
        }
    }
#else
    public static bool Pressed(HotKey key)
    {
        switch (key)
        {
            case HotKey.C: return Input.GetKeyDown(KeyCode.C);
            case HotKey.R: return Input.GetKeyDown(KeyCode.R);
            case HotKey.Escape: return Input.GetKeyDown(KeyCode.Escape);
            default: return false;
        }
    }
#endif
}
