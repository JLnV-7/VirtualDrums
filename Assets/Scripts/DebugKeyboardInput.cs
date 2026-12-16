using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[Serializable]
public struct PadKeyBinding
{
    public string padId;
#if ENABLE_INPUT_SYSTEM
    public Key key;
#else
    public KeyCode key;
#endif
    [Range(0f, 1f)] public float intensity;
}

public class DebugKeyboardInput : MonoBehaviour
{
    public event Action<string, float> OnPadHit;

    [Header("Test Modifiers")]
    [SerializeField, Range(0f, 1f)] private float softHitScale = 0.35f;

    [Header("Key Bindings")]
    [SerializeField] private PadKeyBinding[] bindings = new PadKeyBinding[]
    {
#if ENABLE_INPUT_SYSTEM
        new PadKeyBinding { padId = "HiHat", key = Key.D, intensity = 1f },
        new PadKeyBinding { padId = "Snare", key = Key.F, intensity = 1f },
        new PadKeyBinding { padId = "Tom",   key = Key.J, intensity = 1f },
        new PadKeyBinding { padId = "Crash", key = Key.K, intensity = 1f },
#else
        new PadKeyBinding { padId = "HiHat", key = KeyCode.D, intensity = 1f },
        new PadKeyBinding { padId = "Snare", key = KeyCode.F, intensity = 1f },
        new PadKeyBinding { padId = "Tom",   key = KeyCode.J, intensity = 1f },
        new PadKeyBinding { padId = "Crash", key = KeyCode.K, intensity = 1f },
#endif
    };

    private void OnEnable()
    {
        OnPadHit += DrumPad.HandlePadHit;
    }

    private void OnDisable()
    {
        OnPadHit -= DrumPad.HandlePadHit;
    }

    private void Update()
    {
        if (bindings == null) return;

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        float scale = keyboard.shiftKey.isPressed ? softHitScale : 1f;

        for (int i = 0; i < bindings.Length; i++)
        {
            if (keyboard[bindings[i].key].wasPressedThisFrame)
            {
                OnPadHit?.Invoke(bindings[i].padId, bindings[i].intensity * scale);
            }
        }
#else
        float scale = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? softHitScale : 1f;

        for (int i = 0; i < bindings.Length; i++)
        {
            if (Input.GetKeyDown(bindings[i].key))
            {
                OnPadHit?.Invoke(bindings[i].padId, bindings[i].intensity * scale);
            }
        }
#endif
    }
}
