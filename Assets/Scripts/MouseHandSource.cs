using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MouseHandSource : MonoBehaviour
{
    [SerializeField] private HitDetector detector;
    [SerializeField] private int handId = 0;

    private void Update()
    {
        if (detector == null) return;
        if (!TryGetMousePixels(out Vector2 px)) return;

        // Normalizado, con Y hacia abajo (como MediaPipe)
        float x = Mathf.Clamp01(px.x / Screen.width);
        float y = 1f - Mathf.Clamp01(px.y / Screen.height);

        detector.Feed(new HandSample(handId, new Vector2(x, y), Time.unscaledTimeAsDouble));
    }

#if ENABLE_INPUT_SYSTEM
    private bool TryGetMousePixels(out Vector2 px)
    {
        var mouse = Mouse.current;
        if (mouse == null) { px = default; return false; }
        px = mouse.position.ReadValue();
        return true;
    }
#else
    private bool TryGetMousePixels(out Vector2 px)
    {
        px = Input.mousePosition;
        return true;
    }
#endif
}
