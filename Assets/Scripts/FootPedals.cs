using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class FootPedals : MonoBehaviour
{
    [Header("Pads de los pies (no necesitan zona)")]
    [Tooltip("Bombo: tecla Espacio")]
    [SerializeField] private DrumPad kickPad;

    [Tooltip("Pedal de hi-hat (opcional): tecla Shift izquierdo")]
    [SerializeField] private DrumPad hiHatPedalPad;

    [SerializeField, Range(0f, 1f)] private float kickIntensity = 0.9f;
    [SerializeField, Range(0f, 1f)] private float hiHatPedalIntensity = 0.6f;

    private void Update()
    {
        if (kickPad != null && KickPressed())
            kickPad.TriggerHit(kickIntensity);

        if (hiHatPedalPad != null && HiHatPedalPressed())
            hiHatPedalPad.TriggerHit(hiHatPedalIntensity);
    }

#if ENABLE_INPUT_SYSTEM
    private static bool KickPressed()
    {
        var kb = Keyboard.current;
        return kb != null && kb.spaceKey.wasPressedThisFrame;
    }

    private static bool HiHatPedalPressed()
    {
        var kb = Keyboard.current;
        return kb != null && kb.leftShiftKey.wasPressedThisFrame;
    }
#else
    private static bool KickPressed()
    {
        return Input.GetKeyDown(KeyCode.Space);
    }

    private static bool HiHatPedalPressed()
    {
        return Input.GetKeyDown(KeyCode.LeftShift);
    }
#endif
}
