using System;
using System.Collections.Generic;
using UnityEngine;

public class DrumZones : MonoBehaviour
{
    [Serializable]
    public class Zone
    {
        public string name;
        [Tooltip("Rectángulo normalizado 0..1, Y hacia abajo (0 = arriba)")]
        public Rect area;
        public DrumPad pad;
        [NonSerialized] public double lastHitTime = -10;
    }

    [SerializeField] private HitDetector detector;
    [SerializeField] private List<Zone> zones = new List<Zone>();
    [SerializeField] private bool showOverlay = true;
    [SerializeField] private bool logHits = true;

    private void Reset()
    {
        string[] names = { "HiHat", "Snare", "Tom", "Crash" };
        zones.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            zones.Add(new Zone
            {
                name = names[i],
                area = new Rect(0.05f + i * 0.24f, 0.45f, 0.21f, 0.35f)
            });
        }
    }

    private void OnEnable()
    {
        if (detector != null) detector.OnHit += HandleHit;
    }

    private void OnDisable()
    {
        if (detector != null) detector.OnHit -= HandleHit;
    }

    private void HandleHit(HitEvent e)
    {
        foreach (var zone in zones)
        {
            if (!zone.area.Contains(e.Position)) continue;

            if (zone.pad != null) zone.pad.TriggerHit(e.Intensity);
            zone.lastHitTime = Time.unscaledTimeAsDouble;

            if (logHits)
                Debug.Log($"Golpe en {zone.name} | mano {e.HandId} | intensidad {e.Intensity:F2}");
            return; // una zona por golpe
        }

        if (logHits)
            Debug.Log($"Golpe en el aire (sin zona) en {e.Position} | intensidad {e.Intensity:F2}");
    }

    // Overlay de debug: zonas y cursor de la mano
    private void OnGUI()
    {
        if (!showOverlay) return;

        Color prev = GUI.color;

        foreach (var z in zones)
        {
            Rect r = new Rect(
                z.area.x * Screen.width,
                z.area.y * Screen.height,
                z.area.width * Screen.width,
                z.area.height * Screen.height);

            float flash = Mathf.Clamp01(1f - (float)((Time.unscaledTimeAsDouble - z.lastHitTime) / 0.15));
            GUI.color = new Color(0.2f + 0.8f * flash, 0.6f + 0.4f * flash, 1f, 0.15f + 0.45f * flash);
            GUI.DrawTexture(r, Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(r, " " + z.name);
        }

        if (detector != null)
        {
            for (int id = 0; id < 2; id++)
            {
                if (!detector.TryGetPosition(id, out Vector2 p)) continue;

                // Rojo = "armado" (viene bajando rápido), blanco = reposo
                GUI.color = detector.IsArmed(id) ? Color.red : Color.white;
                float size = 16f;
                GUI.DrawTexture(
                    new Rect(p.x * Screen.width - size / 2f, p.y * Screen.height - size / 2f, size, size),
                    Texture2D.whiteTexture);
            }
        }

        GUI.color = prev;
    }
}
