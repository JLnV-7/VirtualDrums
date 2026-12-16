using UnityEngine;

/// <summary>
/// Hace que las zonas 2D salgan del kit 3D: cada zona es el rectángulo que ocupa en pantalla
/// su pad, visto desde la cámara del baterista. Opcionalmente encuadra la cámara para que
/// entre todo el kit.
/// Requiere DrumZones.Access.cs (propiedad Zones).
/// </summary>
public class KitZoneBinder : MonoBehaviour
{
    [SerializeField] private DrumZones zones;
    [SerializeField] private Camera cam;

    [Header("Encuadre automático")]
    [Tooltip("Apunta la cámara al kit y busca el FOV más cerrado en el que entra todo")]
    [SerializeField] private bool autoFrame = true;
    [SerializeField, Range(0f, 0.3f)] private float framingMargin = 0.06f;
    [SerializeField] private float minFov = 35f;
    [SerializeField] private float maxFov = 100f;

    [Header("Zonas")]
    [Tooltip("Qué parte del rectángulo proyectado se usa (menos = menos solapamiento entre pads vecinos)")]
    [SerializeField, Range(0.5f, 1f)] private float zoneShrink = 0.9f;

    private Vector3 cachedPosition;
    private Quaternion cachedRotation;
    private float cachedFov;
    private float cachedAspect;
    private bool hasCache;

    private void Start()
    {
        if (!ResolveRefs())
        {
            enabled = false;
            return;
        }
        Refresh(true);
    }

    private void LateUpdate()
    {
        if (!ResolveRefs()) return;

        bool aspectChanged = !Mathf.Approximately(cachedAspect, cam.aspect);
        if (!hasCache || aspectChanged || CameraChanged())
            Refresh(!hasCache || aspectChanged);
    }

    // Se puede usar en modo edición: click derecho en el componente
    [ContextMenu("Encuadrar y recalcular zonas")]
    private void RefreshNow()
    {
        if (ResolveRefs()) Refresh(true);
    }

    private bool ResolveRefs()
    {
        if (cam == null) cam = Camera.main;
        if (zones == null) zones = GetComponent<DrumZones>();
        return cam != null && zones != null;
    }

    private void Refresh(bool frame)
    {
        if (frame && autoFrame) Frame();
        Rebuild();
        CacheState();
    }

    private bool CameraChanged()
    {
        Transform t = cam.transform;
        return t.position != cachedPosition
            || t.rotation != cachedRotation
            || !Mathf.Approximately(cam.fieldOfView, cachedFov);
    }

    private void CacheState()
    {
        Transform t = cam.transform;
        cachedPosition = t.position;
        cachedRotation = t.rotation;
        cachedFov = cam.fieldOfView;
        cachedAspect = cam.aspect;
        hasCache = true;
    }

    private bool TryGetKitBounds(out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (var z in zones.Zones)
        {
            if (z.pad == null) continue;

            Renderer r = z.pad.GetComponent<Renderer>();
            if (r == null) continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }
        return found;
    }

    private void Frame()
    {
        if (!TryGetKitBounds(out Bounds b)) return;

        Transform t = cam.transform;
        Vector3 dir = b.center - t.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

        for (float f = minFov; f <= maxFov; f += 1f)
        {
            cam.fieldOfView = f;
            if (AllCornersVisible(b)) return;
        }
        cam.fieldOfView = maxFov;
    }

    private bool AllCornersVisible(Bounds b)
    {
        Vector3 min = b.min;
        Vector3 max = b.max;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);

            Vector3 v = cam.WorldToViewportPoint(corner);
            if (v.z <= 0f) return false;
            if (v.x < framingMargin || v.x > 1f - framingMargin) return false;
            if (v.y < framingMargin || v.y > 1f - framingMargin) return false;
        }
        return true;
    }

    private void Rebuild()
    {
        foreach (var z in zones.Zones)
        {
            if (z.pad == null) continue;

            Renderer r = z.pad.GetComponent<Renderer>();
            if (r == null) continue;

            if (!TryProjectBounds(r.bounds, out Rect rect)) continue;

            Vector2 c = rect.center;
            rect.width *= zoneShrink;
            rect.height *= zoneShrink;
            rect.center = c;

            z.area = rect;
        }
    }

    private bool TryProjectBounds(Bounds b, out Rect rect)
    {
        Vector3 min = b.min;
        Vector3 max = b.max;

        float xMin = float.MaxValue, xMax = float.MinValue;
        float yMin = float.MaxValue, yMax = float.MinValue;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);

            Vector3 v = cam.WorldToViewportPoint(corner);
            if (v.z <= 0f)
            {
                rect = default;
                return false;
            }

            xMin = Mathf.Min(xMin, v.x);
            xMax = Mathf.Max(xMax, v.x);
            yMin = Mathf.Min(yMin, v.y);
            yMax = Mathf.Max(yMax, v.y);
        }

        // El viewport de Unity tiene Y hacia arriba; las zonas, hacia abajo
        float top = Mathf.Clamp01(1f - yMax);
        float bottom = Mathf.Clamp01(1f - yMin);
        xMin = Mathf.Clamp01(xMin);
        xMax = Mathf.Clamp01(xMax);

        rect = new Rect(xMin, top, xMax - xMin, bottom - top);
        return rect.width > 0.001f && rect.height > 0.001f;
    }
}
