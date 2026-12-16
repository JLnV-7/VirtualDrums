using UnityEngine;

/// <summary>
/// Coloca cada pad 3D en el punto del mundo que se ve debajo del centro de su zona 2D,
/// y lo escala para que su ancho aparente coincida con el de la zona.
/// Cada pad conserva su altura (Y) original.
/// </summary>
public class PadWorldMapper : MonoBehaviour
{
    [SerializeField] private DrumZones zones;
    [SerializeField] private Camera cam;

    [Tooltip("Qué fracción del ancho de la zona ocupa el pad (1 = todo el ancho)")]
    [SerializeField, Range(0.3f, 1f)] private float fill = 0.8f;

    [Tooltip("Diámetro del mesh del pad con escala 1 (el cilindro de Unity mide 1). " +
             "Asume que los pads no tienen un padre con escala distinta de 1.")]
    [SerializeField] private float baseDiameter = 1f;

    [Tooltip("Distancia máxima de proyección desde la cámara")]
    [SerializeField] private float maxDistance = 30f;

    private Rect[] cachedAreas;
    private Vector3 cachedCamPosition;
    private Quaternion cachedCamRotation;
    private float cachedFov;
    private bool warned;

    private void Start()
    {
        if (cam == null) cam = Camera.main;
        if (zones == null) zones = FindFirstObjectByType<DrumZones>();

        if (cam == null || zones == null)
        {
            Debug.LogWarning("PadWorldMapper: falta la cámara o DrumZones.");
            enabled = false;
            return;
        }

        Apply();
    }

    private void LateUpdate()
    {
        if (HasChanged()) Apply();
    }

    private bool HasChanged()
    {
        var list = zones.Zones;
        if (cachedAreas == null || cachedAreas.Length != list.Count) return true;

        for (int i = 0; i < list.Count; i++)
        {
            if (cachedAreas[i] != list[i].area) return true;
        }

        Transform t = cam.transform;
        return t.position != cachedCamPosition
            || t.rotation != cachedCamRotation
            || !Mathf.Approximately(cam.fieldOfView, cachedFov);
    }

    private void Apply()
    {
        var list = zones.Zones;

        for (int i = 0; i < list.Count; i++)
        {
            DrumZones.Zone z = list[i];
            if (z.pad == null) continue;

            // Plano horizontal a la altura actual del pad
            var plane = new Plane(Vector3.up, z.pad.transform.position);

            Vector2 c = z.area.center;
            if (!TryProject(plane, c.x, c.y, out Vector3 center))
            {
                WarnOnce(z.name);
                continue;
            }

            // Ancho del pad: distancia en el plano entre el borde izquierdo y derecho de la zona
            float diameter = -1f;
            if (TryProject(plane, z.area.xMin, c.y, out Vector3 left) &&
                TryProject(plane, z.area.xMax, c.y, out Vector3 right))
            {
                diameter = Vector3.Distance(left, right) * fill / Mathf.Max(0.0001f, baseDiameter);
            }

            z.pad.MoveTo(center);

            if (diameter > 0.01f)
            {
                Vector3 s = z.pad.transform.localScale;
                s.x = diameter;
                s.z = diameter;
                z.pad.transform.localScale = s;
            }
        }

        CacheState(list);
    }

    private bool TryProject(Plane plane, float nx, float ny, out Vector3 point)
    {
        // Las zonas tienen Y hacia abajo; el viewport de Unity tiene Y hacia arriba
        Ray ray = cam.ViewportPointToRay(new Vector3(nx, 1f - ny, 0f));

        if (plane.Raycast(ray, out float dist) && dist <= maxDistance)
        {
            point = ray.GetPoint(dist);
            return true;
        }

        point = default;
        return false;
    }

    private void WarnOnce(string zoneName)
    {
        if (warned) return;
        warned = true;
        Debug.LogWarning($"PadWorldMapper: no pude ubicar el pad de '{zoneName}'. " +
                         "Inclinar la cámara más hacia abajo o subirla suele resolverlo.");
    }

    private void CacheState(System.Collections.Generic.IReadOnlyList<DrumZones.Zone> list)
    {
        if (cachedAreas == null || cachedAreas.Length != list.Count)
            cachedAreas = new Rect[list.Count];

        for (int i = 0; i < list.Count; i++)
            cachedAreas[i] = list[i].area;

        cachedCamPosition = cam.transform.position;
        cachedCamRotation = cam.transform.rotation;
        cachedFov = cam.fieldOfView;
    }
}
